using System.Text.RegularExpressions;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页性能优化（roll 文本缓存 / 预计算区间跨度 / 纯快照计算重载）与原实现的等价性回归测试。
/// </summary>
public class CalculatorOptimizationTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    // 优化前 EquipmentAffixTier.TextForValues 的原始参考实现（逐区间动态编译 Regex）
    private static string LegacyEquipmentTextForValues(string text, IReadOnlyList<EquipmentAffixRange> ranges, IReadOnlyList<double>? rollValues)
    {
        if (ranges.Count == 0 || !ranges.Any(r => r.HasRange))
        {
            return text;
        }

        string current = text;
        for (int i = 0; i < ranges.Count; i++)
        {
            EquipmentAffixRange range = ranges[i];
            if (!range.HasRange)
            {
                continue;
            }

            double value = rollValues is not null && i < rollValues.Count ? rollValues[i] : range.Max;
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                value = range.Max;
            }

            value = Math.Clamp(value, range.Min, range.Max);
            string pattern = @"\(\s*" + Regex.Escape(EquipmentAffixRange.FormatNumber(range.Min)) + @"\s*[-~]\s*"
                + Regex.Escape(EquipmentAffixRange.FormatNumber(range.Max)) + @"\s*\)";
            current = new Regex(pattern, RegexOptions.None, RegexTimeout).Replace(current, EquipmentAffixRange.FormatNumber(value), 1);
        }

        return current;
    }

    // 优化前 MemoryAffixTier.TextForValue 的原始参考实现
    private static string LegacyMemoryTextForValue(MemoryAffixTier tier, double value)
    {
        if (!tier.HasRange)
        {
            return tier.Text;
        }

        string rolled = MemoryAffixTier.FormatNumber(value);
        string rangePattern = @"\(\s*" + Regex.Escape(MemoryAffixTier.FormatNumber(tier.Min!.Value)) + @"\s*[-~]\s*"
            + Regex.Escape(MemoryAffixTier.FormatNumber(tier.Max!.Value)) + @"\s*\)";
        if (Regex.IsMatch(tier.Text, rangePattern, RegexOptions.None, RegexTimeout))
        {
            return Regex.Replace(tier.Text, rangePattern, rolled, RegexOptions.None, RegexTimeout);
        }

        string raw = MemoryAffixTier.FormatNumber(tier.Min.Value);
        int index = tier.Text.IndexOf(raw, StringComparison.Ordinal);
        return index < 0 ? tier.Text : string.Concat(tier.Text.AsSpan(0, index), rolled, tier.Text.AsSpan(index + raw.Length));
    }

    [Fact]
    public void EquipmentTier_TextForValues_MatchesLegacyReferenceOnSyntheticEdgeCases()
    {
        var cases = new (string Text, EquipmentAffixRange[] Ranges)[]
        {
            ("+(2-4) 力量 +(5-10)% 暴击伤害", new[] { new EquipmentAffixRange(2, 4, false), new EquipmentAffixRange(5, 10, true) }),
            // 两个区间 min/max 完全相同：按出现顺序分别替换
            ("+(2-4) 与 +(2-4) 以及固定 (10-10)", new[] { new EquipmentAffixRange(2, 4, false), new EquipmentAffixRange(2, 4, false) }),
            // 固定区间穿插在波动区间之前/之后：rollValues 按 Ranges 下标寻址
            ("+(10) 固定 +(1-3) 波动1 +(20) 固定 +(4-6) 波动2", new[]
            {
                new EquipmentAffixRange(10, 10, false),
                new EquipmentAffixRange(1, 3, false),
                new EquipmentAffixRange(20, 20, false),
                new EquipmentAffixRange(4, 6, false),
            }),
            // 负区间、小数区间、波浪号与多余空格
            ("(-20--10)% 与 ( 3.5 ~ 7.25 )", new[]
            {
                new EquipmentAffixRange(-20, -10, true),
                new EquipmentAffixRange(3.5, 7.25, false),
            }),
            // 文本里出现区间但 Ranges 未声明或顺序与文本不同
            ("(5-8) 在前，(1-2) 在后", new[] { new EquipmentAffixRange(1, 2, false), new EquipmentAffixRange(5, 8, false) }),
        };

        var rollSets = new List<IReadOnlyList<double>?>
        {
            null,
            Array.Empty<double>(),
            new double[] { double.NaN, double.PositiveInfinity, -999, 999, double.NegativeInfinity },
            new double[] { 0, 1, 2, 3, 4, 5, 6 },
            new double[] { 2.5, -11.25, 5.55, 7.25 },
        };

        foreach ((string text, EquipmentAffixRange[] ranges) in cases)
        {
            var tier = new EquipmentAffixTier("1", "test_mod", text, ranges);
            foreach (IReadOnlyList<double>? rolls in rollSets)
            {
                Assert.Equal(LegacyEquipmentTextForValues(text, ranges, rolls), tier.TextForValues(rolls));
            }
        }
    }

    [Fact]
    public void EquipmentTier_TextForValues_AllDatabaseTiersMatchLegacyReference()
    {
        var rollSets = new[] { null, new double[] { 0 }, new double[] { 9999, -9999, 1.2345, double.NaN, double.NegativeInfinity } };
        int checkedCount = 0;

        foreach (EquipmentAffixDefinition def in EquipmentAffixDatabase.Default.AllAffixes)
        {
            foreach (EquipmentAffixTier tier in def.Tiers)
            {
                checkedCount++;
                foreach (IReadOnlyList<double>? rolls in rollSets)
                {
                    Assert.Equal(LegacyEquipmentTextForValues(tier.Text, tier.Ranges, rolls), tier.TextForValues(rolls));
                }
            }
        }

        Assert.True(checkedCount > 100);
    }

    [Fact]
    public void MemoryTier_TextForValue_AllDatabaseTiersMatchLegacyReference()
    {
        double[] offsets = { 0, 0.37, 1.0, 0.6, 123.4, -50 };
        int checkedCount = 0;

        foreach (MemoryDefinition memory in MemoryDatabase.Default.Memories)
        {
            foreach (MemoryAffixDefinition affix in memory.Affixes)
            {
                foreach (MemoryAffixTier tier in affix.Tiers)
                {
                    checkedCount++;
                    foreach (double offset in offsets)
                    {
                        double value = tier.Min.HasValue ? tier.Min.Value + offset : offset;
                        Assert.Equal(LegacyMemoryTextForValue(tier, value), tier.TextForValue(value));
                    }
                }
            }
        }

        // 显式覆盖「文本不含括号区间但 Min 存在」时的兜底替换分支
        var fallbackTier = new MemoryAffixTier("1", "+3.5 额外加成", 3.5, 7, 0, 0);
        Assert.Equal("+1.75 额外加成", fallbackTier.TextForValue(1.75));
        Assert.Equal("+1.75 额外加成", LegacyMemoryTextForValue(fallbackTier, 1.75));

        Assert.True(checkedCount > 500);
    }

    [Fact]
    public void DisplayText_CachesPerImmutableInstance_AndChangesOnWithRoll()
    {
        EquipmentAffixDefinition def = EquipmentAffixDatabase.Default.AllAffixes
            .First(d => d.Tiers.Any(t => t.HasRange));
        EquipmentAffixTier tier = def.Tiers.First(t => t.HasRange);
        EquipmentAffixRange range = tier.Ranges.First(r => r.HasRange);
        double mid = (range.Min + range.Max) / 2.0;
        var choice = new EquipmentAffixChoice(def, tier, new double[] { mid });

        string first = choice.DisplayText;
        Assert.Same(first, choice.DisplayText);
        Assert.Equal(tier.TextForValues(new double[] { mid }), first);

        EquipmentAffixChoice changed = choice.WithRollValues(new double[] { range.Max });
        Assert.Equal(tier.TextForValues(new double[] { range.Max }), changed.DisplayText);
        Assert.Equal(first, choice.DisplayText);
    }

    [Fact]
    public void LegendaryAffixLines_CacheInvalidatesWhenRollOrChoiceChanges()
    {
        LegendaryEquipmentDatabase db = LegendaryEquipmentDatabase.Default;
        var loadout = new EquipmentLoadout();
        EquipmentInstance? instance = null;
        int entryIndex = -1, rangeIndex = -1;

        static LegendaryAffixDefinition? ResolveAffix(EquipmentInstance inst, int e)
        {
            LegendaryEquipmentEntry entry = inst.Legendary!.Entries[e];
            if (entry.Affix is not null)
            {
                return entry.Affix;
            }

            return entry.HasChoiceOptions ? entry.ChoiceOptions[inst.LegendaryEntryChoiceIndexAt(e)] : null;
        }

        foreach (LegendaryEquipmentDefinition legendary in db.Items)
        {
            var temp = new EquipmentLoadout().AddLegendary(legendary);
            for (int e = 0; e < legendary.Entries.Count; e++)
            {
                LegendaryAffixDefinition? affix = ResolveAffix(temp, e);
                if (affix is null)
                {
                    continue;
                }

                IReadOnlyList<EquipmentAffixRange> ranges = (affix.FindTier(temp.LegendaryEntryTierAt(e)) ?? affix.T1).Ranges;
                for (int r = 0; r < ranges.Count; r++)
                {
                    if (ranges[r].HasRange)
                    {
                        entryIndex = e;
                        rangeIndex = r;
                        break;
                    }
                }

                if (entryIndex >= 0)
                {
                    instance = temp;
                    break;
                }
            }

            if (instance is not null)
            {
                break;
            }
        }

        Assert.NotNull(instance);
        IReadOnlyList<string> cachedFirst = instance!.LegendaryAffixLines;
        string[] snapshotFirst = cachedFirst.ToArray();
        Assert.Same(cachedFirst, instance.LegendaryAffixLines);
        Assert.False(string.IsNullOrWhiteSpace(snapshotFirst[entryIndex]));

        LegendaryAffixDefinition targetAffix = ResolveAffix(instance, entryIndex)!;
        EquipmentAffixRange targetRange = (targetAffix.FindTier(instance.LegendaryEntryTierAt(entryIndex)) ?? targetAffix.T1).Ranges[rangeIndex];
        double newRoll = targetRange.Min + (targetRange.Max - targetRange.Min) * 0.37;
        Assert.True(instance.SetLegendaryEntryRoll(entryIndex, rangeIndex, newRoll));

        Assert.NotSame(cachedFirst, instance.LegendaryAffixLines);
        Assert.NotEqual(snapshotFirst, instance.LegendaryAffixLines.ToArray());
        Assert.Same(instance.LegendaryAffixLines, instance.LegendaryAffixLines);
    }

    [Fact]
    public void PureOverloads_MatchStateOverloads_AndComputationBundleMatches()
    {
        var state = new BuildState { Level = 95, EnemyLevel = 88, Strength = 120, Intelligence = 80, Dexterity = 60 };
        // 装备一把武器并放入技能栏，覆盖武器局部快照与技能倍率
        EquipmentDefinition weaponDef = EquipmentDatabase.Default.Equipments.First(d =>
            EquipmentLoadout.IsWeaponCategory(d.Category));
        EquipmentInstance weapon = state.Equipment.Add(weaponDef.Id);
        Assert.True(state.Equipment.Equip(weapon.InstanceId, EquipmentLoadout.Weapon1Slot));

        Skill? spell = SkillDatabase.Default.ActiveSkills.FirstOrDefault(s => !OutputRowVisibility.IsAttackSkill(s))
            ?? SkillDatabase.Default.ActiveSkills.First();
        Skill? attack = SkillDatabase.Default.ActiveSkills.FirstOrDefault(s => OutputRowVisibility.IsAttackSkill(s))
            ?? SkillDatabase.Default.ActiveSkills.First();

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        foreach (Skill skill in new[] { spell, attack })
        {
            const int skillLevel = 10;
            AttackWeaponSnapshot? weaponSnapshot = AttackWeaponSnapshot.Capture(BasicFlatDamageCalculator.SelectAttackWeapon(state));
            IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> expectedStats =
                AffixStatCalculator.Calculate(state, list, skill, skillLevel);
            IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> pureStats =
                AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, skill, skillLevel, weapon: weaponSnapshot);
            Assert.Equal(expectedStats.Count, pureStats.Count);
            foreach (CalcAffixStatRow row in Enum.GetValues<CalcAffixStatRow>().Where(r => !AffixStatCalculator.IsSpecialStatRow(r)))
            {
                Assert.Equal(expectedStats[row].ResultValue, pureStats[row].ResultValue);
                Assert.Equal(expectedStats[row].ValueText, pureStats[row].ValueText);
            }

            BasicFlatDamageResult expectedFlat = BasicFlatDamageCalculator.Calculate(state, list, skill, skillLevel);
            BasicFlatDamageResult pureFlat = BasicFlatDamageCalculator.Calculate(
                list, skill, skillLevel, AttackWeaponSnapshot.Capture(BasicFlatDamageCalculator.SelectAttackWeapon(state)));
            for (int i = 0; i < expectedFlat.Elements.Count; i++)
            {
                Assert.Equal(expectedFlat.Elements[i].FinalValue, pureFlat.Elements[i].FinalValue);
            }

            CalculatorComputationResult bundle = CalculatorComputation.Compute(new CalculatorComputationInput(
                list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
                skill.Id, 0, skill, skillLevel, AttackWeaponSnapshot.Capture(BasicFlatDamageCalculator.SelectAttackWeapon(state))));

            Assert.Equal(expectedStats[CalcAffixStatRow.Armor].ResultValue, bundle.StatResults[CalcAffixStatRow.Armor].ResultValue);
            Assert.Equal(LifeCalculator.Calculate(state.Level, list).RoundedMaxLife, bundle.Life.RoundedMaxLife);
            Assert.Equal(ShieldCalculator.Calculate(state.Level, list).RoundedMaxShield, bundle.Shield.RoundedMaxShield);
            Assert.Equal(ManaCalculator.Calculate(state.Level, list).RoundedMaxMana, bundle.Mana.RoundedMaxMana);
            for (int i = 0; i < bundle.Resistances.Items.Count; i++)
            {
                Assert.Equal(ResistanceCalculator.Calculate(state.Level, list).Items[i].EffectiveValue,
                    bundle.Resistances.Items[i].EffectiveValue);
            }
        }
    }
}
