using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class EquipmentBaseDatabaseTests
{
    private static readonly EquipmentDatabase TypeDb = EquipmentDatabase.Default;
    private static readonly EquipmentBaseDatabase BaseDb = EquipmentBaseDatabase.Default;
    private static readonly EquipmentAffixDatabase AffixDb = EquipmentAffixDatabase.Default;

    [Fact]
    public void Base_Database_Loads_627_Specific_Bases_With_Inherent_Affixes_And_Valid_Type_Links()
    {
        Assert.Equal(627, BaseDb.Count);
        Assert.Equal(627, BaseDb.Bases.Select(b => b.Id).Distinct().Count());

        foreach (EquipmentBaseDefinition b in BaseDb.Bases)
        {
            EquipmentDefinition? type = TypeDb.Find(b.TypeId);
            Assert.NotNull(type);
            Assert.Equal(type!.Category, b.Category);
            Assert.True(b.RequiredLevel > 0);
            Assert.True(AffixDb.Find(b.TypeId) is not null);
            Assert.All(b.InherentAffixes, a => Assert.False(string.IsNullOrWhiteSpace(a.Text)));
        }

        EquipmentBaseDefinition? silence = BaseDb.FindByName("寂夜破空之爪");
        Assert.NotNull(silence);
        Assert.Equal("claw", silence!.TypeId);
        Assert.Equal(EquipmentCategory.OneHand, silence.Category);
        Assert.Equal(86, silence.RequiredLevel);
        Assert.Contains(silence.InherentAffixes, a => a.Text.Contains("178 - 178 物理伤害"));
        Assert.Contains(silence.InherentAffixes, a => a.Text.Contains("攻击速度"));
        Assert.Contains(silence.InherentAffixes, a => a.Text.Contains("暴击值"));

        EquipmentBaseDefinition? hunter = BaseDb.FindByName("猎龙者利爪");
        Assert.NotNull(hunter);
        Assert.Equal(84, hunter!.RequiredLevel);
        Assert.Contains(hunter.InherentAffixes, a => a.Text.Contains("154 - 154 物理伤害"));

        // 两个同类型基底的固有词条不同，但词缀库同为爪词缀库
        Assert.NotEqual(silence.InherentAffixes[0].Text, hunter.InherentAffixes[0].Text);
        Assert.Equal(silence.TypeId, hunter.TypeId);
    }

    [Fact]
    public void Instance_Uses_Specific_Base_Inherent_And_Allows_Up_To_Two_Base_Affixes()
    {
        var loadout = new EquipmentLoadout(TypeDb);
        EquipmentBaseDefinition silence = BaseDb.FindByName("寂夜破空之爪")!;
        EquipmentInstance instance = loadout.AddBase(silence.Id, 100);

        Assert.Equal("寂夜破空之爪", instance.Base.Name);
        Assert.Equal(silence.InherentAffixes, instance.InherentAffixes);
        Assert.Equal(silence.TypeId, instance.Definition.Id);

        EquipmentAffixSet set = instance.AffixSet!;
        Assert.True(instance.SetBaseAffix(0, set.BaseAffixes[0]));
        Assert.True(instance.SetBaseAffix(1, set.BaseAffixes[1]));
        Assert.False(instance.SetBaseAffix(2, set.BaseAffixes[2]));
        Assert.False(instance.SetBaseAffix(-1, set.BaseAffixes[0]));
        Assert.False(instance.SetBaseAffix(0, set.Prefixes[0]));
        Assert.Equal(2, instance.BaseAffixCount);

        Assert.True(instance.ClearBaseAffix(1));
        Assert.Null(instance.BaseAffixes[1]);
        Assert.Equal(1, instance.BaseAffixCount);
        Assert.False(instance.ClearBaseAffix(2));

        // 指定具体基底 id 新增时校验基底与类型一致
        Assert.Throws<ArgumentException>(() => loadout.Add("dagger", 100, silence.Id));
    }

    [Fact]
    public void Pinnacle_And_Advanced_Over_Limits_Are_Detected_And_Block_Save()
    {
        EquipmentBaseDefinition silence = BaseDb.FindByName("寂夜破空之爪")!;
        EquipmentAffixSet set = AffixDb.Find(silence.TypeId)!;
        var pinnacles = set.Prefixes.Where(a => a.Library == EquipmentAffixLibraryKind.Pinnacle)
            .Take(3)
            .ToList();
        var advanced = set.Suffixes.Where(a => a.Library == EquipmentAffixLibraryKind.Advanced)
            .Take(3)
            .ToList();
        Assert.Equal(3, pinnacles.Count);
        Assert.Equal(3, advanced.Count);

        var loadout = new EquipmentLoadout(TypeDb);
        EquipmentInstance draft = loadout.CreateDraft(silence, 100);
        Assert.True(draft.CanSave);

        // 2 条至臻合法；第 3 条至臻超限 → 不允许保存装备
        draft.SetPrefix(0, pinnacles[0]);
        draft.SetPrefix(1, pinnacles[1]);
        Assert.True(draft.CanSave);
        draft.SetPrefix(2, pinnacles[2]);
        Assert.Equal(3, draft.PinnacleCount);
        Assert.False(draft.CanSave);
        Assert.Contains(draft.ValidateCraftLimits(), e => e.Contains("至臻词缀最多 2 条"));
        Assert.False(loadout.TryCommitNewDraft(draft, out EquipmentInstance? rejected));
        Assert.Null(rejected);
        Assert.Empty(loadout.Library);

        // 减少到 2 条至臻后可存，再测试进阶超限
        draft.ClearPrefix(2);
        draft.SetSuffix(0, advanced[0]);
        draft.SetSuffix(1, advanced[1]);
        Assert.Equal(2, draft.PinnacleCount);
        Assert.Equal(2, draft.AdvancedCount);
        Assert.True(draft.CanSave);

        draft.SetSuffix(2, advanced[2]);
        Assert.Equal(3, draft.AdvancedCount);
        Assert.False(draft.CanSave);
        Assert.False(loadout.TryCommitNewDraft(draft, out _));

        // 草稿本身体外可带 3 条超限词缀，但 CopyCraftFrom / 保存入口必须拦住超限草稿
        Assert.True(loadout.TryCommitNewDraft(ValidDraft(loadout, silence), out EquipmentInstance? saved));
        Assert.NotNull(saved);
        Assert.Equal("寂夜破空之爪", saved!.Base.Name);
        Assert.False(loadout.TrySaveDraftTo(saved.InstanceId, draft)); // draft 进阶 3 条超限
        Assert.Equal(0, saved.PrefixCount); // 原实例未被改动
    }

    [Fact]
    public void Draft_Editing_Is_Isolated_And_Saves_Only_When_Requested()
    {
        var loadout = new EquipmentLoadout(TypeDb);
        EquipmentBaseDefinition hunter = BaseDb.FindByName("猎龙者利爪")!;
        EquipmentAffixSet set = AffixDb.Find(hunter.TypeId)!;

        EquipmentInstance draft = loadout.CreateDraft(hunter.Id, 80);
        Assert.False(draft.IsPriceless);
        Assert.Equal("猎龙者利爪", draft.DisplayName);
        Assert.False(draft.SetBaseAffix(0, set.BaseAffixes[0])); // 非珍品不可选基础词条
        Assert.False(draft.SetBaseAffix(1, set.BaseAffixes[1]));
        draft.SetPrefix(0, set.Prefixes[0]);
        Assert.Empty(loadout.Library); // 草稿阶段未入库

        Assert.True(loadout.TryCommitNewDraft(draft, out EquipmentInstance? saved));
        Assert.Single(loadout.Library);
        Assert.Equal("猎龙者利爪", saved!.Base.Name);
        Assert.Equal(80, saved.ItemLevel);
        Assert.Equal(0, saved.BaseAffixCount);
        Assert.Equal(1, saved.PrefixCount);

        // 修改独立草稿副本但不保存：原实例不变
        EquipmentInstance editCopy = saved.CreateCopy("draft-edit");
        editCopy.ClearBaseAffix(0);
        editCopy.ClearBaseAffix(1);
        editCopy.ClearPrefix(0);
        editCopy.SetItemLevel(50);
        Assert.Equal(0, saved.BaseAffixCount);
        Assert.Equal(1, saved.PrefixCount);
        Assert.Equal(80, saved.ItemLevel);

        // 点保存后写回原实例
        Assert.True(loadout.TrySaveDraftTo(saved.InstanceId, editCopy));
        Assert.Equal(0, saved.BaseAffixCount);
        Assert.Equal(0, saved.PrefixCount);
        Assert.Equal(50, saved.ItemLevel);

        // 基底下不匹配的草稿不能写回
        EquipmentInstance otherBaseDraft = loadout.CreateDraft("silence-piercing-claw", 100);
        Assert.False(loadout.TrySaveDraftTo(saved.InstanceId, otherBaseDraft));
        Assert.Equal("猎龙者利爪", saved.Base.Name);
    }

    private static EquipmentInstance ValidDraft(EquipmentLoadout loadout, EquipmentBaseDefinition baseDefinition)
        => loadout.CreateDraft(baseDefinition, 100);
}
