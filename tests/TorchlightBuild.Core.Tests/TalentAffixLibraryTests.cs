using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 天赋词缀库：30 块天赋板的全部天赋点（天赋树节点 882 + 核心天赋 132）派生为天赋词缀（TalentAffixLibrary）。
/// 校验数量 / 类型、顺序、字段映射（板名 / 类型 / 门槛 / 上限 / 效果文本 / 备注行 / 额外词条判定）与查询。
/// </summary>
public class TalentAffixLibraryTests
{
    private static readonly TalentDatabase Db = TalentDatabase.Default;
    private static readonly TalentAffixLibrary Library = TalentAffixLibrary.Default;

    private static TalentAffixDefinition Affix(string boardId, string nodeId)
        => Library.Find($"talent.{boardId}.{nodeId}")!;

    // ---------- 数据完整性 ----------

    [Fact]
    public void Library_MatchesTalentDatabase_CountsAndKinds()
    {
        Assert.Same(Db.Affixes, Library);
        Assert.Equal(1014, Library.Count);
        Assert.Equal(1014, Library.All.Count);
        Assert.Equal(1014, Library.All.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());

        // 类型分布：小型 395 · 中型 285 · 传奇中型 202 · 核心天赋 132
        Assert.Equal(395, Library.ByKind(TalentAffixKind.Small).Count);
        Assert.Equal(285, Library.ByKind(TalentAffixKind.Medium).Count);
        Assert.Equal(202, Library.ByKind(TalentAffixKind.Legendary).Count);
        Assert.Equal(132, Library.ByKind(TalentAffixKind.Core).Count);
        Assert.Equal(1014, TalentAffixKinds.All.Sum(k => Library.ByKind(k).Count));

        // 与 TalentDatabase 的节点 / 核心天赋一一对应（每个天赋点一条词缀）
        int nodeCount = Db.Boards.Sum(b => b.Tree.Nodes.Count);
        int coreCount = Db.Boards.Sum(b => b.Tree.CoreNodes.Count);
        Assert.Equal(882, nodeCount);
        Assert.Equal(132, coreCount);
        Assert.Equal(nodeCount + coreCount, Library.Count);
        Assert.Equal(30, Db.Boards.Count);
        Assert.All(Db.Boards, board => Assert.Equal(board.Tree.Nodes.Count + board.Tree.CoreNodes.Count, Library.ByBoard(board.Id).Count));

        Assert.All(Library.All, affix =>
        {
            Assert.StartsWith($"talent.{affix.BoardId}.{affix.NodeId}", affix.Id);
            Assert.Equal($"talent.{affix.BoardId}.{affix.NodeId}", affix.Id);
            Assert.False(string.IsNullOrWhiteSpace(affix.BoardName));
            Assert.False(string.IsNullOrWhiteSpace(affix.Name));
            Assert.False(string.IsNullOrWhiteSpace(affix.Text));
            Assert.NotEmpty(affix.Lines);
            Assert.NotEmpty(affix.EffectLines);
            Assert.Equal(3, affix.Tags.Count);
        });
    }

    [Fact]
    public void Library_OrdersByBoardThenNodesThenCoreTalents()
    {
        // 天赋板顺序：6 块「……之神」→ 24 块进阶板；板内先天赋树节点（按列、行），再核心天赋（按门槛、组内序号）
        Assert.Equal(Db.Boards.Select(b => b.Id), Library.All.Select(a => a.BoardId).Distinct());

        foreach (TalentBoard board in Db.Boards)
        {
            Assert.Equal(
                board.Tree.Nodes.Select(n => $"talent.{board.Id}.{n.Id}")
                    .Concat(board.Tree.CoreNodes.Select(c => $"talent.{board.Id}.{c.Id}")),
                Library.ByBoard(board.Id).Select(a => a.Id));
        }

        // 巨力之神：26 个天赋树节点在前，6 个核心天赋在后
        Assert.Equal("talent.God_of_Might.n-0-2", Library.All[0].Id);
        Assert.Equal("talent.God_of_Might.n-6-4", Library.All[25].Id);
        Assert.Equal("talent.God_of_Might.c-12-0", Library.All[26].Id);
        Assert.Equal("talent.God_of_Might.c-24-2", Library.All[31].Id);

        // 最后一块板「巧匠」的最后一条词缀
        Assert.Equal("talent.Artisan.c-24-3", Library.All[^1].Id);
    }

    // ---------- 字段映射 ----------

    [Fact]
    public void Affix_MapsNodeAndCoreFields()
    {
        // 小型天赋：巨力之神 n-2-0，2 行效果，上限 3 点，门槛 6（第 2 列）
        TalentAffixDefinition small = Affix("God_of_Might", "n-2-0");
        Assert.Equal("talent.God_of_Might.n-2-0", small.Id);
        Assert.Equal("God_of_Might", small.BoardId);
        Assert.Equal("巨力之神", small.BoardName);
        Assert.True(small.BoardIsGod);
        Assert.Equal("n-2-0", small.NodeId);
        Assert.Equal("小型天赋", small.Name);
        Assert.Equal(TalentAffixKind.Small, small.Kind);
        Assert.Equal("小型天赋", small.KindName);
        Assert.Equal(6, small.RequiredPoints);
        Assert.Equal(3, small.MaxPoints);
        Assert.Equal("+10% 攻击暴击值\n+3% 暴击伤害", small.Text);
        Assert.Equal(new[] { "+10% 攻击暴击值", "+3% 暴击伤害" }, small.Lines);
        Assert.Equal(new[] { "+10% 攻击暴击值", "+3% 暴击伤害" }, small.EffectLines);
        Assert.Equal("巨力之神 · 小型天赋", small.Category);
        Assert.Equal(new[] { "天赋", "巨力之神", "小型天赋" }, small.Tags);
        Assert.False(small.IsExtra);

        // 传奇中型天赋：巨力之神 n-5-2，上限 1 点，门槛 15（第 5 列），带「（神格生效上限：1）」备注行
        TalentAffixDefinition legendary = Affix("God_of_Might", "n-5-2");
        Assert.Equal(TalentAffixKind.Legendary, legendary.Kind);
        Assert.Equal("传奇中型天赋", legendary.KindName);
        Assert.Equal(1, legendary.MaxPoints);
        Assert.Equal(15, legendary.RequiredPoints);
        Assert.Equal("+1 坚韧祝福层数上限\n（神格生效上限：1）", legendary.Text);
        Assert.Equal(new[] { "+1 坚韧祝福层数上限", "（神格生效上限：1）" }, legendary.Lines);
        Assert.Equal(new[] { "+1 坚韧祝福层数上限" }, legendary.EffectLines);
        Assert.Equal("巨力之神 · 传奇中型天赋", legendary.Category);
        Assert.Equal(new[] { "天赋", "巨力之神", "传奇中型天赋" }, legendary.Tags);

        // 核心天赋：巨力之神 c-12-0「淘汰」，12 点门槛，名称 = 核心天赋专名
        TalentAffixDefinition core = Affix("God_of_Might", "c-12-0");
        Assert.Equal("淘汰", core.Name);
        Assert.Equal(TalentAffixKind.Core, core.Kind);
        Assert.Equal("核心天赋", core.KindName);
        Assert.Equal(12, core.RequiredPoints);
        Assert.Equal(1, core.MaxPoints);
        Assert.Equal("攻击击中时，淘汰生命值低于 18% 的敌人\n（神格生效上限：1）", core.Text);
        Assert.Equal(new[] { "攻击击中时，淘汰生命值低于 18% 的敌人" }, core.EffectLines);
        Assert.Equal("巨力之神 · 核心天赋", core.Category);
        Assert.Equal(new[] { "天赋", "巨力之神", "核心天赋" }, core.Tags);

        // 核心天赋：巨力之神 c-24-0「势大力沉」，24 点门槛，3 行效果 + 备注行
        TalentAffixDefinition heavy = Affix("God_of_Might", "c-24-0");
        Assert.Equal("势大力沉", heavy.Name);
        Assert.Equal(24, heavy.RequiredPoints);
        Assert.Equal(
            new[] { "-10% 攻击速度", "额外 +30% 攻击伤害", "额外 +30% 攻击造成的异常伤害" },
            heavy.EffectLines);
        Assert.True(heavy.IsExtra);

        // 进阶板：勇者（非「……之神」）的节点
        TalentAffixDefinition brave = Affix("The_Brave", "n-0-0");
        Assert.Equal("勇者", brave.BoardName);
        Assert.False(brave.BoardIsGod);
        Assert.StartsWith("勇者 · ", brave.Category);
        Assert.Equal(new[] { "天赋", "勇者", brave.KindName }, brave.Tags);
    }

    [Fact]
    public void Affix_EffectLines_ExcludeOnlyFullyParenthesizedNoteLines()
    {
        // 全库 242 个天赋点带「（神格生效上限：1）」备注行；没有「整行都是备注」的天赋点
        int withNote = Library.All.Count(a => a.Lines.Any(l => l == "（神格生效上限：1）"));
        Assert.Equal(242, withNote);
        Assert.All(Library.All, affix =>
        {
            Assert.NotEmpty(affix.EffectLines);
            Assert.All(affix.EffectLines, line => Assert.False(TalentAffixDefinition.IsNoteLine(line)));
            Assert.Equal(affix.Lines.Count(l => !TalentAffixDefinition.IsNoteLine(l)), affix.EffectLines.Count);
        });

        // 以「（叠乘）」结尾的效果行不是备注行（行首不是括号），仍算效果词条
        TalentAffixDefinition stacking = Affix("Warlock", "c-24-2");
        Assert.Equal(3, stacking.Lines.Count);
        Assert.Equal(
            new[]
            {
                "造成伤害时，敌人每有一种异常状态，额外 +12% 击中伤害（叠乘）",
                "召唤物造成伤害时，敌人每有一种异常状态，额外 +12% 击中伤害（叠乘）",
            },
            stacking.EffectLines);
        Assert.Equal("（神格生效上限：1）", stacking.Lines[^1]);

        Assert.True(TalentAffixDefinition.IsNoteLine("（神格生效上限：1）"));
        Assert.True(TalentAffixDefinition.IsNoteLine(" （神格生效上限：1） "));
        Assert.False(TalentAffixDefinition.IsNoteLine("（叠乘）不是整行"));
        Assert.False(TalentAffixDefinition.IsNoteLine("攻击击中时（叠乘）"));
        Assert.False(TalentAffixDefinition.IsNoteLine("（"));
        Assert.False(TalentAffixDefinition.IsNoteLine(string.Empty));
    }

    [Fact]
    public void Affix_IsExtra_OnlyForExtraAffixWording()
    {
        // 全库 141 个天赋点的文本含「额外 +N / 额外 N%」的额外词条写法
        Assert.Equal(141, Library.All.Count(a => a.IsExtra));

        Assert.True(Affix("God_of_Might", "c-24-0").IsExtra);   // 额外 +30% 攻击伤害
        Assert.False(Affix("God_of_Might", "c-12-0").IsExtra);  // 攻击击中时，淘汰生命值低于 18% 的敌人
        Assert.False(Affix("God_of_Might", "n-2-0").IsExtra);

        // 普通「额外」用法不算额外词条
        Assert.False(Affix("Warlord", "n-6-4").IsExtra);        // 额外造成 1 层点燃
        Assert.False(Affix("Warlock", "c-24-0").IsExtra);       // 你可以施加 1 个额外诅咒
        Assert.False(Affix("Elementalist", "n-5-0").IsExtra);   // 每有 +1 额外引导层数上限，+6% 伤害
    }

    // ---------- 查询与枚举 ----------

    [Fact]
    public void Queries_Find_ByBoard_ByKind()
    {
        Assert.Same(Affix("God_of_Might", "n-2-0"), Library.Find("talent.God_of_Might.n-2-0"));
        Assert.Same(Affix("God_of_Might", "c-12-0"), Library.Find("talent.God_of_Might.c-12-0"));
        Assert.Null(Library.Find("talent.God_of_Might.nope"));
        Assert.Null(Library.Find("God_of_Might.n-2-0"));
        Assert.Null(Library.Find(string.Empty));

        Assert.Equal(32, Library.ByBoard("God_of_Might").Count); // 26 节点 + 6 核心
        Assert.Equal(36, Library.ByBoard("The_Brave").Count);    // 32 节点 + 4 核心
        Assert.Empty(Library.ByBoard("不存在"));
        Assert.Empty(Library.ByBoard(string.Empty));

        Assert.Equal(395, Library.ByKind(TalentAffixKind.Small).Count);
        Assert.Equal(132, Library.ByKind(TalentAffixKind.Core).Count);
        Assert.All(Library.ByKind(TalentAffixKind.Core), a => Assert.Equal(1, a.MaxPoints));
        Assert.All(Library.ByKind(TalentAffixKind.Legendary), a => Assert.Equal(1, a.MaxPoints));
        Assert.All(Library.ByKind(TalentAffixKind.Small), a => Assert.Equal(3, a.MaxPoints));
        Assert.All(Library.ByKind(TalentAffixKind.Medium), a => Assert.Equal(3, a.MaxPoints));
    }

    [Fact]
    public void TalentAffixKinds_DisplayNamesAndParse()
    {
        Assert.Equal(
            new[] { "小型天赋", "中型天赋", "传奇中型天赋", "核心天赋" },
            TalentAffixKinds.All.Select(k => k.DisplayName()));

        foreach (TalentAffixKind kind in TalentAffixKinds.All)
        {
            Assert.True(TalentAffixKinds.TryParse(" " + kind.DisplayName() + " ", out TalentAffixKind parsed));
            Assert.Equal(kind, parsed);
        }

        Assert.False(TalentAffixKinds.TryParse("大型天赋", out _));
        Assert.False(TalentAffixKinds.TryParse(null, out _));
        Assert.False(TalentAffixKinds.TryParse(string.Empty, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TalentAffixKind)99).DisplayName());

        Assert.Equal(TalentAffixKind.Small, TalentAffixKinds.FromNodeKind(TalentNodeKind.Small));
        Assert.Equal(TalentAffixKind.Medium, TalentAffixKinds.FromNodeKind(TalentNodeKind.Medium));
        Assert.Equal(TalentAffixKind.Legendary, TalentAffixKinds.FromNodeKind(TalentNodeKind.Legendary));
        Assert.Throws<ArgumentOutOfRangeException>(() => TalentAffixKinds.FromNodeKind((TalentNodeKind)99));
    }

    // ---------- 构造与校验 ----------

    [Fact]
    public void FromBoards_SkipsEmptyDescriptions_AndLibraryValidatesDuplicates()
    {
        var node = new TalentTreeNode("n-0-0", "小型天赋", TalentNodeKind.Small, 3, 0, 0, 0, "icon.png", "+9% 伤害");
        var emptyNode = new TalentTreeNode("n-0-1", "小型天赋", TalentNodeKind.Small, 3, 0, 1, 0, "icon.png", "  ");
        var tree = new TalentTree(new[] { node, emptyNode }, null, null);
        var board = new TalentBoard("Test_Board", "测试板", true, "Test_Board", "测试板", "might", string.Empty, string.Empty, string.Empty,
            Array.Empty<string>(), string.Empty, "avatar.png", tree);

        TalentAffixLibrary library = TalentAffixLibrary.FromBoards(new[] { board });
        TalentAffixDefinition affix = Assert.Single(library.All);
        Assert.Equal("talent.Test_Board.n-0-0", affix.Id);
        Assert.Equal("测试板", affix.BoardName);
        Assert.Equal("+9% 伤害", affix.Text);
        Assert.Equal("测试板 · 小型天赋", affix.Category);

        // 重复 id 与 null 元素
        Assert.Contains("天赋词缀 id 重复", Assert.Throws<ArgumentException>(() => new TalentAffixLibrary(new[] { affix, affix })).Message);
        Assert.Throws<ArgumentException>(() => new TalentAffixLibrary(new TalentAffixDefinition[] { null! }));
    }

    [Fact]
    public void TalentAffixDefinition_ValidatesArguments()
    {
        static TalentAffixDefinition Create(
            string id = "talent.x.n-0-0", string boardId = "x", string boardName = "板", string nodeId = "n-0-0",
            string name = "小型天赋", int requiredPoints = 0, int maxPoints = 3, string text = "+9% 伤害")
            => new(id, boardId, boardName, true, nodeId, name, TalentAffixKind.Small, requiredPoints, maxPoints, text);

        Assert.Equal("talent.x.n-0-0", Create().Id);
        Assert.Equal("小型天赋（talent.x.n-0-0）", Create().ToString());

        Assert.Throws<ArgumentException>(() => Create(id: " "));
        Assert.Throws<ArgumentException>(() => Create(boardId: ""));
        Assert.Throws<ArgumentException>(() => Create(boardName: " "));
        Assert.Throws<ArgumentException>(() => Create(nodeId: ""));
        Assert.Throws<ArgumentException>(() => Create(name: ""));
        Assert.Throws<ArgumentException>(() => Create(text: "  "));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(requiredPoints: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(maxPoints: 0));
    }
}
