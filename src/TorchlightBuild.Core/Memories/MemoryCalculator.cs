using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆汇总：把三个追忆槽位上已选的词条按「普通词条同名相加」累加为 <see cref="MemorySummary"/>，
/// 并统计追忆提供的英雄特性等级加成（追忆等级 30 / 50 级各 +1，另加词条上的「英雄特性等级」固定值）。
/// <list type="bullet">
///   <item>基础词条：数值取追忆当前稀有度对应的档位（<see cref="MemoryAffixDefinition.TierIndexForRarity"/>，稀有 / 卓越 / 至臻三档），再按品质比例取值；</item>
///   <item>固有 / 随机词条：数值取所选档位（默认按该档上限满值，<see cref="MemoryAffixRef.Ratio"/> = 1）；</item>
///   <item>纯文本词缀（免疫、连携说明等）不参与数值计算，只保留展示；</item>
///   <item>未接入计算的属性（召唤物、格挡、技能范围、元素抗性上限、各类元素技能伤害等）暂不进入汇总。</item>
/// </list>
/// </summary>
public static class MemoryCalculator
{
    public static MemorySummary Summarize(MemoryLoadout? loadout)
    {
        if (loadout is null)
        {
            return MemorySummary.Empty;
        }

        double strength = 0, dexterity = 0, intelligence = 0;
        double lifeFlat = 0, lifeInc = 0;
        double esFlat = 0, esInc = 0;
        double armorFlat = 0, armorInc = 0;
        double evasionFlat = 0, evasionInc = 0;
        double damageInc = 0, attackDamageInc = 0, spellDamageInc = 0, dotDamageInc = 0;
        double attackSpeedInc = 0, castSpeedInc = 0, movementSpeedInc = 0;
        double critValueInc = 0, attackCritValueInc = 0, spellCritValueInc = 0;
        double critDamageFlat = 0, attackCritDamageFlat = 0, spellCritDamageFlat = 0;
        double traitLevelFlat = 0;
        int traitLevelFromLevel = 0;
        int originTraitBonus = 0, disciplineTraitBonus = 0, progressTraitBonus = 0;
        int baseTraitBonus = 0;
        int equipped = 0;
        int numericAffixes = 0;

        foreach (MemoryState memory in loadout.AllWithBaseTrait)
        {
            bool isBaseTraitMemory = ReferenceEquals(memory, loadout.BaseTraitMemory);
            if (!isBaseTraitMemory)
            {
                traitLevelFromLevel += memory.TraitLevelBonusFromLevel;
            }

            if (memory.HasAnyAffix || memory.TraitLevelBonusFromLevel > 0)
            {
                equipped++;
            }

            double memoryTraitFlat = 0;
            foreach (MemoryAffixRef affix in memory.AllAffixes)
            {
                MemoryAffixDefinition definition = affix.Definition;
                if (!definition.Numeric)
                {
                    continue; // 纯文本词缀（免疫 / 连携说明等）不参与数值
                }

                double value = memory.EffectiveAffixValue(affix);
                bool percent = definition.ValueType == AffixValueType.Percent;
                numericAffixes++;

                // 额外词条（相乘）暂未出现在追忆词缀中；若后续导入，按“更多伤害”处理前的普通相加占位。
                switch (definition.Stat)
                {
                    case StatKeys.Strength:
                        strength += value;
                        break;
                    case StatKeys.Dexterity:
                        dexterity += value;
                        break;
                    case StatKeys.Intelligence:
                        intelligence += value;
                        break;

                    case StatKeys.MaxLife:
                        if (percent)
                        {
                            lifeInc += value;
                        }
                        else
                        {
                            lifeFlat += value;
                        }

                        break;
                    case StatKeys.MaxEnergyShield:
                        if (percent)
                        {
                            esInc += value;
                        }
                        else
                        {
                            esFlat += value;
                        }

                        break;
                    case StatKeys.Armor:
                        if (percent)
                        {
                            armorInc += value;
                        }
                        else
                        {
                            armorFlat += value;
                        }

                        break;
                    case StatKeys.Evasion:
                        if (percent)
                        {
                            evasionInc += value;
                        }
                        else
                        {
                            evasionFlat += value;
                        }

                        break;

                    case StatKeys.Damage:
                        damageInc += value;
                        break;
                    case StatKeys.AttackDamage:
                        attackDamageInc += value;
                        break;
                    case StatKeys.SpellDamage:
                        spellDamageInc += value;
                        break;
                    case StatKeys.DotDamage:
                        dotDamageInc += value;
                        break;

                    case StatKeys.AttackSpeed:
                        attackSpeedInc += value;
                        break;
                    case StatKeys.CastSpeed:
                        castSpeedInc += value;
                        break;
                    case StatKeys.AttackAndCastSpeed:
                        attackSpeedInc += value;
                        castSpeedInc += value;
                        break;
                    case StatKeys.MovementSpeed:
                        movementSpeedInc += value;
                        break;

                    case StatKeys.CritValue:
                        critValueInc += value;
                        break;
                    case StatKeys.AttackCritValue:
                        attackCritValueInc += value;
                        break;
                    case StatKeys.SpellCritValue:
                        spellCritValueInc += value;
                        break;
                    case StatKeys.CritDamage:
                        critDamageFlat += value;
                        break;
                    case StatKeys.AttackCritDamage:
                        attackCritDamageFlat += value;
                        break;
                    case StatKeys.SpellCritDamage:
                        spellCritDamageFlat += value;
                        break;

                    case StatKeys.TraitLevel:
                        memoryTraitFlat += value;
                        break;

                    default:
                        numericAffixes--;
                        break; // 其他属性已计入数值条数之外（未接入计算）
                }
            }

            int memoryTraitBonus = memory.TraitLevelBonusFromLevel + (int)Math.Round(memoryTraitFlat, MidpointRounding.AwayFromZero);
            if (isBaseTraitMemory)
            {
                baseTraitBonus = memoryTraitBonus;
            }
            else
            {
                traitLevelFlat += memoryTraitFlat;
                switch (memory.Kind)
                {
                    case MemoryKind.Origin:
                        originTraitBonus = memoryTraitBonus;
                        break;
                    case MemoryKind.Discipline:
                        disciplineTraitBonus = memoryTraitBonus;
                        break;
                    case MemoryKind.Progress:
                        progressTraitBonus = memoryTraitBonus;
                        break;
                }
            }
        }

        return new MemorySummary
        {
            EquippedMemories = equipped,
            NumericAffixCount = numericAffixes,
            Strength = strength,
            Dexterity = dexterity,
            Intelligence = intelligence,
            LifeFlat = lifeFlat,
            LifeIncreasedPercent = lifeInc,
            EnergyShieldFlat = esFlat,
            EnergyShieldIncreasedPercent = esInc,
            ArmorFlat = armorFlat,
            ArmorIncreasedPercent = armorInc,
            EvasionFlat = evasionFlat,
            EvasionIncreasedPercent = evasionInc,
            DamageIncreasedPercent = damageInc,
            AttackDamageIncreasedPercent = attackDamageInc,
            SpellDamageIncreasedPercent = spellDamageInc,
            DotDamageIncreasedPercent = dotDamageInc,
            AttackSpeedIncreasedPercent = attackSpeedInc,
            CastSpeedIncreasedPercent = castSpeedInc,
            MovementSpeedIncreasedPercent = movementSpeedInc,
            CritValueIncreasedPercent = critValueInc,
            AttackCritValueIncreasedPercent = attackCritValueInc,
            SpellCritValueIncreasedPercent = spellCritValueInc,
            CritDamageFlatPercent = critDamageFlat,
            AttackCritDamageFlatPercent = attackCritDamageFlat,
            SpellCritDamageFlatPercent = spellCritDamageFlat,
            TraitLevelFlat = traitLevelFlat,
            TraitLevelFromMemoryLevel = traitLevelFromLevel,
            OriginTraitLevelBonus = originTraitBonus,
            DisciplineTraitLevelBonus = disciplineTraitBonus,
            ProgressTraitLevelBonus = progressTraitBonus,
            BaseTraitLevelBonus = baseTraitBonus,
        };
    }
}
