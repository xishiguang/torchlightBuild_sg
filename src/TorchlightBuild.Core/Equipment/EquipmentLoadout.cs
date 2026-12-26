using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一件加入装备库（或已穿戴）的装备实例：引用 <see cref="Definition"/>，并带有本次实例的唯一 id
/// （同一基础装备可以在装备库中存在多件，靠 <see cref="InstanceId"/> 区分）。
/// </summary>
public sealed class EquipmentInstance
{
    public EquipmentInstance(string instanceId, EquipmentDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("装备实例 id 不能为空。", nameof(instanceId));
        }

        ArgumentNullException.ThrowIfNull(definition);
        InstanceId = instanceId;
        Definition = definition;
    }

    /// <summary>实例唯一 id（由 <see cref="EquipmentLoadout"/> 按序号生成，如 <c>e1</c>、<c>e2</c>）。</summary>
    public string InstanceId { get; }

    /// <summary>对应的装备物品库定义（装备类型 + 基础词条）。</summary>
    public EquipmentDefinition Definition { get; }

    public override string ToString() => $"{Definition.Name}（{InstanceId}）";
}

/// <summary>
/// 装备页装配数据：左侧 10 个已装备槽位 + 中间装备库（由右侧「装备新增」加入）。
/// <para>
/// 已装备槽位：武器1 / 武器2 / 头盔 / 胸甲 / 手套 / 鞋子 / 项链 / 戒指1 / 戒指2 / 腰带。
/// 装备在「装备库」与「已装备槽位」之间移动：把装备库中的物品装备到槽位时，若该槽位已有装备，
/// 原装备会被换回装备库；卸下（选择「无」）也会把装备放回装备库。
/// </para>
/// </summary>
public sealed class EquipmentLoadout
{
    public const int Weapon1Slot = 0;
    public const int Weapon2Slot = 1;
    public const int HelmetSlot = 2;
    public const int ChestSlot = 3;
    public const int GlovesSlot = 4;
    public const int BootsSlot = 5;
    public const int NecklaceSlot = 6;
    public const int Ring1Slot = 7;
    public const int Ring2Slot = 8;
    public const int BeltSlot = 9;

    /// <summary>已装备槽位数量（10）。</summary>
    public const int SlotCount = 10;

    private static readonly string[] SlotNamesArray =
    {
        "武器1", "武器2", "头盔", "胸甲", "手套", "鞋子", "项链", "戒指1", "戒指2", "腰带",
    };

    private static readonly EquipmentCategory[][] SlotCategoriesArray =
    {
        new[] { EquipmentCategory.OneHand, EquipmentCategory.TwoHand },
        new[] { EquipmentCategory.OneHand, EquipmentCategory.TwoHand, EquipmentCategory.Shield },
        new[] { EquipmentCategory.Head },
        new[] { EquipmentCategory.Chest },
        new[] { EquipmentCategory.Gloves },
        new[] { EquipmentCategory.Boots },
        new[] { EquipmentCategory.Necklace },
        new[] { EquipmentCategory.Ring, EquipmentCategory.SpiritRing },
        new[] { EquipmentCategory.Ring, EquipmentCategory.SpiritRing },
        new[] { EquipmentCategory.Belt },
    };

    private readonly EquipmentDatabase _database;
    private readonly List<EquipmentInstance> _library = new();
    private readonly EquipmentInstance?[] _equipped = new EquipmentInstance[SlotCount];
    private int _nextSequence;

    public EquipmentLoadout(EquipmentDatabase? database = null)
    {
        _database = database ?? EquipmentDatabase.Default;
    }

    /// <summary>10 个槽位的显示名（顺序与槽位索引一致）。</summary>
    public static IReadOnlyList<string> SlotNames { get; } = new ReadOnlyCollection<string>(SlotNamesArray);

    /// <summary>中间装备库中的物品（按加入顺序）。</summary>
    public IReadOnlyList<EquipmentInstance> Library => _library;

    /// <summary>槽位显示名。</summary>
    public static string SlotName(int slot)
    {
        ValidateSlot(slot);
        return SlotNamesArray[slot];
    }

    /// <summary>某槽位可放入的装备分类。</summary>
    public static IReadOnlyList<EquipmentCategory> CategoriesForSlot(int slot)
    {
        ValidateSlot(slot);
        return new ReadOnlyCollection<EquipmentCategory>(SlotCategoriesArray[slot]);
    }

    /// <summary>判断某分类能否放入指定槽位。</summary>
    public static bool IsCategoryAllowed(int slot, EquipmentCategory category)
    {
        ValidateSlot(slot);
        return SlotCategoriesArray[slot].Contains(category);
    }

    /// <summary>获取某槽位已装备的物品；未装备返回 <c>null</c>。</summary>
    public EquipmentInstance? GetEquipped(int slot)
    {
        ValidateSlot(slot);
        return _equipped[slot];
    }

    /// <summary>已穿戴的装备件数（0 ~ 10）。</summary>
    public int EquippedCount => _equipped.Count(e => e is not null);

    /// <summary>按装备物品库 id 新增一件装备到中间装备库（允许同名多件），返回新实例。</summary>
    public EquipmentInstance Add(string equipmentId)
    {
        EquipmentDefinition definition = _database.Find(equipmentId)
            ?? throw new ArgumentException($"装备物品库中不存在装备：{equipmentId}", nameof(equipmentId));

        var instance = new EquipmentInstance($"e{++_nextSequence}", definition);
        _library.Add(instance);
        return instance;
    }

    /// <summary>从装备库移除一件物品（不影响已穿戴在其他槽位的物品）；不存在返回 <c>false</c>。</summary>
    public bool Remove(string instanceId)
    {
        int index = FindLibraryIndex(instanceId);
        if (index < 0)
        {
            return false;
        }

        _library.RemoveAt(index);
        return true;
    }

    /// <summary>清空装备库（已穿戴的装备不受影响）。</summary>
    public void ClearLibrary() => _library.Clear();

    /// <summary>装备库中可放入指定槽位的候选物品。</summary>
    public IReadOnlyList<EquipmentInstance> CandidatesForSlot(int slot)
    {
        ValidateSlot(slot);
        return _library.Where(i => IsCategoryAllowed(slot, i.Definition.Category)).ToList();
    }

    /// <summary>
    /// 把装备库中的指定实例装备到某槽位：原槽位物品（若有）换回装备库。
    /// 实例不在装备库、或分类与该槽位不匹配时返回 <c>false</c>（不改变任何状态）。
    /// </summary>
    public bool Equip(string instanceId, int slot)
    {
        ValidateSlot(slot);
        int index = FindLibraryIndex(instanceId);
        if (index < 0)
        {
            return false;
        }

        EquipmentInstance item = _library[index];
        if (!IsCategoryAllowed(slot, item.Definition.Category))
        {
            return false;
        }

        _library.RemoveAt(index);
        EquipmentInstance? previous = _equipped[slot];
        if (previous is not null)
        {
            _library.Insert(Math.Min(index, _library.Count), previous);
        }

        _equipped[slot] = item;
        return true;
    }

    /// <summary>自动装备：优先放入第一个可兼容的空槽位，若兼容槽位都已满则替换第一个兼容槽位。</summary>
    public bool EquipAuto(string instanceId)
    {
        int libraryIndex = FindLibraryIndex(instanceId);
        if (libraryIndex < 0)
        {
            return false;
        }

        EquipmentCategory category = _library[libraryIndex].Definition.Category;
        int firstCompatible = -1;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (!IsCategoryAllowed(slot, category))
            {
                continue;
            }

            if (_equipped[slot] is null)
            {
                return Equip(instanceId, slot);
            }

            if (firstCompatible < 0)
            {
                firstCompatible = slot;
            }
        }

        return firstCompatible >= 0 && Equip(instanceId, firstCompatible);
    }

    /// <summary>卸下某槽位的装备并放回装备库；槽位为空返回 <c>null</c>。</summary>
    public EquipmentInstance? Unequip(int slot)
    {
        ValidateSlot(slot);
        EquipmentInstance? item = _equipped[slot];
        if (item is null)
        {
            return null;
        }

        _equipped[slot] = null;
        _library.Add(item);
        return item;
    }

    private int FindLibraryIndex(string? instanceId)
        => string.IsNullOrEmpty(instanceId)
            ? -1
            : _library.FindIndex(i => string.Equals(i.InstanceId, instanceId, StringComparison.Ordinal));

    private static void ValidateSlot(int slot)
    {
        if (slot < 0 || slot >= SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"装备槽位索引必须在 0 ~ {SlotCount - 1} 之间。");
        }
    }
}
