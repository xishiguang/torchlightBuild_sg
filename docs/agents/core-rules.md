# 核心规则：词条库 / 基础公式 / 英雄与追忆

从 AGENTS.md 拆出的核心设计规则；实现相关功能前阅读对应小节。

## 5. 词条库设计（核心规则，必须遵守）

### 5.1 一切数值由词条构成

- 整个模拟器的数值计算由**词条**构成：**追忆、装备、天赋、神格、天命、宠物**等所有物品都由一组词条组成。
- **所有导入的词条都必须进入词条库 `AffixLibrary`**（唯一入口：`Add` / `Import`）。`id` 全局唯一；批量 `Import` 先整体校验再写入，任一条不合法则整批不落库。
- 界面给物品设置词条时，**必须**用 `AffixLibrary.FindEligible(容器标签)` 按标签过滤，不允许绕过标签规则直接取全部词条。

### 5.2 两种词条：普通词条同名相加，额外词条相乘

| 类型 | `AffixKind` | 数值类型 | 聚合方式 |
| --- | --- | --- | --- |
| 普通词条 | `Normal` | `Flat` 固定值 | 同一属性键的数值**相加** → `StatTotal.FlatBonus` |
| 普通词条 | `Normal` | `Percent` 百分比（单位：百分点） | 同一属性键的百分点**相加** → `StatTotal.IncreasedPercentSum` |
| 额外词条 | `Extra` | 只能是 `Percent`（构造时强制校验） | 同一属性键每个额外词条贡献 `(1 + 数值%)`，彼此**相乘** → `StatTotal.ExtraMultiplier` |

- **“同名”的判定依据是归属属性键 `Stat`**（不是显示名）。属性键相同即视为同名，无论显示名或来源是否不同。
- 最终值公式（`StatTotal.Apply`）：

```
最终值 = (基础值 + FlatBonus) × (1 + IncreasedPercentSum / 100) × ExtraMultiplier
其中 ExtraMultiplier = Π (1 + 额外词条数值 / 100)
```

- 属性键常量在 `StatKeys`；导入词条出现新属性时，在 `StatKeys` 追加常量即可（聚合逻辑不需要改）。
- 实现入口：`AffixAggregator.Aggregate(IEnumerable<RolledAffix>) → AffixTotals`；`AffixTotals.Apply(stat, baseValue)` 得到最终值。

### 5.3 数值波动与 t 阶

- 词条数值是有波动的：每个词条在**每个 t 阶**都定义一个闭区间 `[Min, Max]`（`AffixRange`）。
- 当前共 **5 个 t 阶**，品质由高到低：**`t0+` > `t0` > `t1` > `t2` > `t3`**（枚举 `AffixTier`，显示名用 `DisplayName()`）。
- 强制校验：`AffixDefinition` 构造时必须为 5 档**全部**提供区间（缺档、多档直接抛 `ArgumentException`）；区间必须有限且 `Min ≤ Max`。
- 词条实例 `RolledAffix` = 定义 + t 阶 + 落点数值；数值必须落在该 t 阶区间内，否则抛 `ArgumentOutOfRangeException`。
- 掷值方式：`definition.Roll(tier, Random)` 随机落点；`definition.RollAt(tier, 0~1)` 按比例落点（0 = 下限，1 = 上限，便于测试与“品质滑条”）。
- 约定：高阶的区间不得低于低阶（由种子数据测试保证；导入的新词条也应满足）。
- t 阶枚举目前固定 5 档；如需新增档位，改 `AffixTier` + `AffixTiers.All`，并同步全部测试与种子数据。

### 5.4 标签体系与过滤规则

标签（`AffixTags`）分为两组（`AffixTagGroup`），一个词条**可以同时拥有多个标签（可跨组）**：

| 分组 | 标签 |
| --- | --- |
| `Source` 来源 | `追忆` `装备` `天赋` `神格` `天命` `宠物` |
| `EquipmentSlot` 装备位置 | `匕首` `法杖` `单手剑` `单手斧` `单手锤` `双手剑` `双手斧` `双手锤` `弓` `盾`（起始示例集，可扩展） |

- 标签必须先在 `AffixTags` 注册（新位置用 `AffixTags.Register(AffixTagGroup.EquipmentSlot, "新位置")`）；词条定义若使用未注册标签会在构造时报错。
- **匹配规则（`AffixDefinition.IsEligibleFor(容器标签)`）**：按分组逐组判断——
  - 若词条在该分组声明了标签 **且** 容器在该分组也声明了标签 → 两组标签**必须有交集**；
  - 任一方在该分组没有声明标签 → 该分组**不构成限制**（通用词条不写位置标签即可通用于全部位置）。
- 示例（容器 = 法杖，标签 `{装备, 法杖}`）：

| 词条标签 | 能否放入法杖 | 原因 |
| --- | --- | --- |
| `{装备}` | ✅ | 通用装备词条，未声明位置，不受位置分组限制 |
| `{装备, 法杖}` | ✅ | 来源命中“装备”，位置命中“法杖” |
| `{装备, 匕首}` | ❌ | 位置分组无交集 |
| `{追忆}` | ❌ | 来源分组无交集 |
| `{追忆, 法杖}` | ❌ | 来源分组无交集（但可放入容器 `{追忆}`） |

- 查询接口（`AffixLibrary`）：`FindEligible(容器标签)`（界面过滤入口）、`FindByTag`、`FindByStat`、`FindByKind`、`Find(id)`。

### 5.5 代码位置

| 文件（`src/TorchlightBuild.Core/Affix/`） | 职责 |
| --- | --- |
| `AffixTier.cs` | `AffixTier` 5 档枚举 + `AffixTiers.All` / `DisplayName()` |
| `AffixKind.cs` | `AffixKind`（Normal/Extra）、`AffixValueType`（Flat/Percent） |
| `AffixRange.cs` | 数值区间 `[Min, Max]`，校验、`Roll(Random)`、`RollAt(ratio)` |
| `AffixTags.cs` | `AffixTagGroup` + 标签注册表 `AffixTags` |
| `AffixDefinition.cs` | 词条定义（含 5 档区间）+ 校验 + `IsEligibleFor` 标签匹配 |
| `RolledAffix.cs` | 词条实例（定义 + t 阶 + 落点值） |
| `AffixTotals.cs` | `StatTotal` / `AffixTotals` 聚合结果与 `Apply` 公式 |
| `AffixAggregator.cs` | 聚合器：普通相加、额外相乘 |
| `AffixLibrary.cs` | 词条库：`Add` / `Import` / `Find*` / `FindEligible` |
| `AffixSeedData.cs` | 内置示例词条（占位数值，非游戏真实数值） |
| `../StatKeys.cs` | 属性键常量（“同名”判定依据） |

### 5.6 种子数据

- `AffixSeedData.CreateDefinitions()` 提供 13 条**示例**词条，覆盖全部 6 个来源标签、匕首 / 法杖两个位置标签，以及普通 / 额外两种类型；`AffixLibrary.CreateWithSeedData()` 构造带种子数据的库。
- 这些数值是**占位示例**，不是游戏真实数值；接入真实数据时整体替换，或构造空库后用 `Import` 导入（保持 5 档结构）。


## 6. 基础数值与公式（生存 / 伤害 / 机动）

> 规则来源：游戏帮助手册 / tlidb 编年史（生命、护盾、护甲、闪避、抵抗、返还、暴击、力量/敏捷/智慧、移动速度页）。
> 实现位于 `src/TorchlightBuild.Core/Calculation/`；常数集中在 `GameConstants`，改常数必须同步更新本节与测试。
> 单位约定：`BuildState` 中带 `Percent` 的输入一律是“百分点”（75 表示 75%），计算层内部换算为小数。

### 6.1 输入（`BuildState`）

| 分组 | 字段 | 说明 |
| --- | --- | --- |
| 角色 | `Level` / `Strength` / `Dexterity` / `Intelligence` | 等级 1 起；三维只参与「关联属性加伤」（不再提供生命 / 护盾） |
| 技能 | `DamageKind` / `SkillAttributes` / `SkillBaseDamage` / `BaseSpeed` | 点伤类型（攻击/法术/持续点伤）、主属性（可多选）、基础点伤、基础速度 |
| 技能 | `IncreasedDamagePercent` / `MoreDamagePercent` / `SpeedIncreasedPercent` | 增伤（加算）、更多伤害（独立乘区）、速度提高 |
| 暴击 | `BaseCritValue` / `AddedCritValue` / `CritValueIncreasedPercent` / `CritDamagePercent` | 基础暴击值默认 500、固定加成、暴击值提高%、暴击伤害默认 150% |
| 机动 | `MovementSpeedIncreasedPercent` | 移动速度提高 |
| 防御 | `Armor` / `Evasion` / 四系 `*ResistancePercent` / `ResistanceCapBonusPercent` | 护甲（初始 0）、额外闪避值（等级自带 +2/级）、四系抗性、抗性上限提高 |
| 资源 | `LifeFlatBonus` / `LifeIncreasedPercent` / `EnergyShieldFlatBonus` / `EnergyShieldIncreasedPercent` | 额外生命 / 护盾、生命 / 护盾提高% |
| 环境 | `EnemyLevel` | 护甲公式与怪物命中查表用（默认 90） |

**天赋点（写死）**：`TalentPoints = 等级 − 1 + 16`（1 级 16、90 级 105；等级下限 1），实现为 `GameConstants.TalentPointsForLevel(int)` 与 `BuildState.TalentPoints`，等级变化时同步发出 `PropertyChanged(nameof(TalentPoints))`。4 个天赋板槽位共享该总池（`BuildState.Talents` = `TalentLoadout`），每加 1 点消耗 1 点；等级下降时天赋页按全局加点顺序 LIFO 撤回超出点数的加点。天赋点本身不直接参与生存 / 伤害计算；已加点天赋节点的效果经计算页词缀列表（「天赋」来源）参与计算。

> 界面输入现状：角色页「角色等级」可编辑；技能页可装配主动 / 被动 / 辅助技能并调整主技能与辅助技能等级（见 7.6）；点伤类型 / 关联属性 / 基础数值等旧字段仍保留在 `BuildState` 与 `SkillViewModel` 中，但不再由界面手动编辑，伤害改为按所选技能数据与实际等级读取。力量 / 敏捷 / 智慧已不在角色页手动编辑，改由追忆等词条的属性加成经 `AffixTotals` 提供（`BuildState.Strength/Dexterity/Intelligence` 字段仍保留供计算）。
> 物品 / 词条接入后由 `AffixTotals` 汇总填入同一批字段，计算层不变。

### 6.2 伤害（`DamageCalculator`）

**三类点伤**

| 类型 `DamageKind` | 基础点伤 | 基础暴击值 | 基础速度 | 暴击 | 速度结算 |
| --- | --- | --- | --- | --- | --- |
| 攻击 `Attack` | 武器基础点伤 | 武器基础暴击值 | 武器基础攻速 | ✅ | 乘攻击速度 |
| 法术 `Spell` | 技能基础点伤 | 技能基础暴击值（默认 500） | 技能基础施法速度 | ✅ | 乘施法速度 |
| 持续点伤 `DamageOverTime` | 每秒基础持续点伤 | — | — | ❌ 不暴击 | ❌ 不乘速度 |

**公式**
1. 属性乘区 = `1 + 0.5% × Σ(技能主属性点数)`；主属性 = `SkillAttributes` 勾选的属性，多主属性**先叠加点数再计算**；未勾选时为 1（来源：力量/敏捷/智慧页「每 1 点额外增加 0.5% 主属性包含该属性的技能的伤害」）。
2. 暴击前伤害 = `基础点伤 × 属性乘区 × (1 + 增伤% / 100) × (1 + 更多伤害% / 100)`。
3. 最终暴击值 = `(基础暴击值 + 固定暴击值加成) × (1 + 暴击值提高% / 100)`；实际暴击率 = `clamp(最终暴击值 / 10000, 0, 1)`（100 暴击值 = 1% 暴击率，500 → 5%；等价口述公式「基础暴击率 + 暴击值提高 / 10000」）。
4. 暴击伤害 = `max(暴击伤害% / 100, 1)`，默认 150%（1.5 倍）；暴击期望乘区 = `1 + 暴击率 × (暴击伤害 − 1)`。
5. 攻击 / 法术：速度 = `基础速度 × (1 + 速度提高% / 100)`；输出间隔 = `1 ÷ 速度`；期望单次命中 = `暴击前伤害 × 暴击期望乘区`；预期 DPS = `期望单次命中 × 速度`。
6. 持续点伤：暴击率 = 0、暴击期望乘区 = 1、速度 = 0；`ExpectedHit` 语义为「每秒伤害 = 暴击前伤害」，预期 DPS = 该值。
7. 移动速度 = `6.5 × (1 + 移动速度提高% / 100)` 米/秒（`BuildCalculator.MovementSpeed`，结果在 `BuildResult.Character.MovementSpeed`）。

边界：负的增伤 / 更多伤害 / 速度提高 / 基础点伤 / 基础速度按 0 处理；暴击值提高下限 −100%；暴击率上限 100%。

**计算页「基础点伤」5 行（`BasicFlatDamageCalculator`）**
- 「输出」分组顶部新增 5 行（`DetailStatKind.BasePhysicalDamage / BaseFireDamage / BaseColdDamage / BaseLightningDamage / BaseErosionDamage`）：`基础物理点伤`、`基础火焰点伤`、`基础冰霜点伤`、`基础闪电点伤`、`基础腐蚀点伤`；**某元素基础点伤计算结果为 0 时该行不显示**（不强制显示 0 点伤行，不进入 `CalcAffixStatRow` 的 24 行集合）。
- 计算只取**当前所选主动技能**（`CalculatorViewModel.SelectedSkill`，手动下拉切换技能时即时重算）：标签含「攻击」为攻击技能，否则按法术技能处理；未选择技能时 5 行全为 0 隐藏。
- **法术技能**：`基础点伤 = 技能面板基础点伤 + 法术附加点伤 × 技能面板伤害倍率`。面板基础点伤取 `skill.TextAt(level)` 首条 `造成 min-max (法术)X伤害` 固定数值击中区间（均值 `(min+max)/2`，忽略持续伤害与 `N% 基础伤害` 文本）归入对应元素；法术附加点伤 = 词缀列表中非局部、非召唤的「法术附加」+「攻击和法术附加」区间均值合计（天赋按徽标 `n/m 点` 投入点数放大）；伤害倍率优先 `DamageSummaryAt(level)`，回退 `Stat("伤害倍率")`，再缺省 100%。
- **攻击技能**：`基础点伤 =（武器基础伤害 + 攻击附加点伤）× 技能面板伤害倍率`。武器优先 `Weapon1Slot`（分类为单手/双手），武器1为空回退 `Weapon2Slot`；武器基础伤害 =（`weapon.Base.InherentAffixes` 物理区间均值 + 武器局部 `该装备附加` 物理均值）× `max(0, 1 + 局部该装备物理伤害%合计/100)` + 武器局部非物理附加均值（传奇武器同样取 `Base` 固有 + `LegendaryAffixLines` 局部行）；攻击附加点伤 = 「攻击附加」+「攻击和法术附加」均值合计（不含「该装备」局部、`基础点燃` 异常点伤与召唤物/魔灵/智械分句）。
- **输出伤害转化**：只统计词缀列表中**不含「受到」**的 `X% A伤害转化为 B伤害`（及 `全部…转化`，区间取均值，乘天赋投入点数）与**当前技能描述自身的转换**（`该技能 N% …` / `该技能全部…`）。带「受到」的属于怪物对你的承伤转换，绝不计入；排除召唤物/魔灵/智械/宠物/哨卫、`被辅助技能` 归属（技能描述自身除外）、`无法转化` 与同元素转换。同一源元素转化比例相加，`S > 100%` 时所有目标按比例缩放（未转化剩余 `max(0, 1-S)`），**只转换一次不连锁**。`BuildAffixList` 中独行者光环等「传奇词缀」不受影响。
- **转换后双加成**：转换后的点伤同时享受来源元素与目标元素普通伤害加成；明细第 4 卡副文本与公式说明列出流入份额及两类增伤（普通元素增伤排除 `受到`、`转化`、`持续` 与 `额外`），并给出加成后参考伤害 `Σ 份额 × (1 + (来源增伤% + 目标增伤% 或 本元素增伤%)/100)`。行显示值仍为未乘增伤的基础点伤。
- 明细弹窗沿用四卡（面板/武器基础 → 附加点伤均值 → 伤害倍率与转换前后 → 最终基础点伤）与来源列表（含技能描述/武器局部非词缀列表来源行 `BasicFlatSourceRow`、附加点伤、相关转化与元素增伤词缀）。

**计算页「双倍几率」与「额外伤害加成」（`AffixStatCalculator`）**
- 「输出」分组在「额外伤害加成」下方新增「双倍几率」行（`CalcAffixStatRow.DoubleDamageChance`），显示 `min(100%, 词缀百分点合计)%`。
- 匹配词缀文本：`+N% 几率造成双倍伤害`（含 `+(a-b)%` 区间取上限并乘天赋点数）与 `+N% 双倍伤害几率`；排除召唤物/魔灵/智械分句，以及带「上限」的转化分句与「四倍」溢出换算分句。
- **独立乘区与上限**：双倍几率本身是概率（百分点相加、最大 100%），其伤害独立乘区 = `1 + 双倍几率% ÷ 100`（最高 ×2）。
- **计入额外伤害加成**：`额外伤害加成` = `[Π(1 + 各额外伤害词缀%/100) × (1 + 有效双倍几率%/100) − 1] × 100%`；双倍几率以汇总项进入额外伤害加成明细（徽标「双倍几率」），折算增益最大 **+100%**；额外伤害正则排除标签含「双倍伤害」的词缀以免重复计入；`CoreOutput` 不变。


### 6.3 生存（`SurvivalCalculator`）

**生命与护盾**
- 最大生命 = `(50 + 13 × (等级 − 1) + 额外生命) × (1 + 生命提高% / 100)`；1 级 50，90 级 1207。
- 最大护盾 = `额外护盾 × (1 + 护盾提高% / 100)`；玩家初始无护盾。
  - **计算页护盾专项口径（`ShieldCalculator`）**：最终护盾 = `基础值合计 × (1 + 普通百分比合计/100) × 额外乘区`；基础值合计 = 基础 0 + 全局固定护盾 + 各装备自身护盾（每件装备「该装备护盾」固定与%局部结算，不进全局百分比）；`防御值%` 固定计入普通百分比；带「额外」的护盾百分比（`ShieldAffixKind.Extra`）计入独立额外乘区，明细第三卡「额外合计」显示净增益（紫色「额外」徽标），不再混入百分比合计。
  - **「额外」百分比统一判定（`ExtraKeywordMatcher`，生命/魔力/护盾/属性/`AffixStatCalculator` 共用）**：① 数字/区间前紧接「额外」（`额外 +20% …` / `对生命造成额外 (46-51)% 伤害` / `被辅助技能额外 16.5% 伤害`）；② % 后标签以「额外」开头（施法速度正则支持 `+8% 额外施法速度`）；③ 同一分句内 `额外 +A% X、+B% Y` 的后续并列项共享「额外」（跨逗号/分号/冒号/斜杠不共享）。2026-12-27 起 `额外 +N% 防御值` 与其他「额外」一样进独立额外乘区（护甲 / 闪避 / 护盾共用，原「防御值始终进普通百分比」的例外已取消，见第 14 节）。`CombinePoolContributions` 同步保留 Extra 分类。
- 护盾是防御属性，**受击时先于生命结算**；有效生命池 = 最大生命 + 最大护盾。
- 护盾充能：未受伤害 **2 秒**后开始（不含受伤缓冲）；每秒充能 **20% 最大护盾**；最大护盾为 0 或已满时不能充能。当前只输出延迟与每秒充能量，不模拟计时。
- 返还：击中时立即返还已损失生命 / 护盾的一部分；生命返还与护盾返还上限均为 **30%**（`LifeRegainCap = 最大生命 × 30%`、`ShieldRegainCap = 最大护盾 × 30%`），间隔 **0.5 秒**且两者独立；不模拟实际回收量（取决于击中伤害）。
- **每秒回复三行**：计算页「生存」分组在生命 / 护盾 / 魔力之后新增「每秒生命回复」「每秒魔力回复」「每秒护盾回复」，公式、词缀范围、常数与验证见第 46 节（`RecoveryCalculator`）。

**护甲**
- 作用于击中、间接和反射伤害（当前 EHP 只按击中归类）；玩家初始 0，下限 0。
- 玩家护甲减伤率 = `护甲 / (0.9 × 护甲 + 3000 + 300 × Min(敌人等级, 90))`。
- 对非物理伤害，护甲减伤率只生效 **60%**：`Min(原始减伤率 × 60%, 80%)`。
- 护甲减伤上限 **80%**（物理与非物理分别封顶）。
- 怪物护甲减伤率 = `怪物护甲 / (0.9 × 怪物护甲 + 30000)`，怪物护甲 0 ~ 27273。
- **占位假设**：tlidb 未公开逐级怪物护甲表，`EnemyTable.ArmorAt(level)` 按 1 级 0 → 90 级 27273 线性插值，待真实数据校准。
- **计算页「护甲」行显示**：`护甲值（物理减伤%/非物理减伤%）`（如 `80000（80%/65%）`），减伤按 `ArmorFormula.PlayerReduction(最终护甲, _state.EnemyLevel)` 计算，非物理先乘 `ArmorNonPhysicalEffectiveness`（60%）后物理与非物理均封顶 `ArmorDamageReductionCap`（80%）；仅覆盖行 `ValueText`（不改 `ResultValue` 与明细四卡），Tooltip 说明括号含义与敌人等级。

**抗性**
- 四系：火焰、冰冷、闪电、腐蚀；玩家基础 0。
- 基础上限 **60%**，可由「抗性上限提高」提升，最高 **90%**；有效抗性 = `Min(抗性, 上限)`；负抗性不封底（按原值，伤害放大）。

**闪避**
- 针对击中；被闪避的击中不造成伤害及后续效果；对怪物造成的击中不会被闪避。
- 闪避值 = `2 × (等级 − 1) + 额外闪避值`，下限 0；1 级 0。
- 闪避率 = `1 − (敌人命中 × 1.15) / (敌人命中 + 0.5 × 闪避值^0.75)`，上限 **75%**。
- 对法术伤害，闪避值额外降低 **40%**（用 `闪避值 × 0.6` 代入同一公式）。
- 敌人命中值：按 tlidb Monster 表的等级查表（1 级 130、6 级 180、…、90 级 680；分段常数，见 `EnemyTable.HitBreakpoints`），上限 680。
- **计算页「闪避」行显示**：`闪避值（攻击闪避率%/对法术闪避率%）`（如 `5000（45.2%/32.1%）`），以该行最终闪避值 `ResultValue` 代入 `EvasionFormula.Chance`（法术侧用 `闪避值 × (1 − EvasionSpellPenalty)`），敌人命中取 `EnemyTable.HitRatingAt(_state.EnemyLevel)`；仅覆盖行 `ValueText` 与 Tooltip，明细四卡与 `ResultValue` 不变。

**等效生命（EHP）**
- 物理击中 = `生命池 / ((1 − 攻击闪避率) × (1 − 护甲物理减伤))`。
- 元素法术 = `生命池 / ((1 − 法术闪避率) × (1 − 护甲非物理减伤) × (1 − 四系平均有效抗性))`。
- 持续伤害 = `生命池 / (1 − 四系平均有效抗性)`（持续伤害不吃闪避与护甲）。

**承伤（一次性致死伤害 = 十类一击致死线平均值，`SurvivalValueCalculator`）**

> 计算页「核心」分组原「生存」行已删除，改为 **「承伤」** 行（位于「秒伤」之后）：显示 **一次性受到多少伤害时角色会死亡** = `AverageLethalDamage =（X1 + … + X10）÷ 10`，其中每类伤害（十类 = 物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续，**含 5 类持续伤害**）的一击致死线 `X_T = 有效生命池（最终生命 + 最终护盾）÷ 该类承伤系数 D_T`（即 `SurvivalDamageTypeResult.EffectiveLifePool`：怪物一次性造成 X_T 点该类型（减伤前）伤害时承受 X_T × D_T = 有效生命池，角色死亡）；任一类完全免疫（D_T ≤ 0，X_T = +∞）时平均值记为 +∞（界面显示 `∞`）；数值四舍五入取整、越大越耐打。点击查看「承伤 · 一次性致死伤害明细」（四卡：有效生命池 / 平均承伤系数 / 平均减伤率 / 承伤（一次性致死伤害），含两行五列小方块列出十类伤害各自的一击致死线 X_T）。`SurvivalValueResult.AverageDamageTakenPercent`（受到怪物十类伤害的平均值 =（D1 + … + D10）÷ 10 × 100%）与 `SurvivalValuePercent`（等效平均减伤率 = 100% − 该值）仍保留在结果中。敌人等级固定按最大 **90** 计；防御值只影响护甲 / 闪避 / 护盾数值，不直接进入减伤公式。

**通用中间量**
- 护甲原始减伤率：`R_护甲 = A / (0.9 × A + 3000 + 300 × Min(敌人等级, 90)) = A / (0.9A + 30000)`（`A` = 最终护甲值，已含防御值%加成）。
- 物理护甲减伤：`P_物 = Min(80%, R_护甲)`；非物理护甲减伤：`P_非物 = Min(80%, 60% × R_护甲)`（先乘 60% 再封顶 80%）。
- 抗性减伤：抗性多少就是减伤多少，最高 **90%**，`R_抗(t) = Min(90%, t抗性词缀合计)`（负抗性不封底按实际放大承伤；此处取抗性词缀合计 `ValueTotal`，不套四抗行的 60% 默认上限）。
- 三类减伤各自独立乘算，同类多条词缀也相乘（取负向承伤词缀，百分点乘天赋投入点数）：
  - `M_减伤 = Π(1 − r_i)`：标签严格为「受到的伤害」的负向词缀（不含击中/持续/类型限定）；
  - `M_击中 = Π(1 − r_j)`：标签为「受到的击中伤害 / 受到击中伤害」的负向词缀；
  - `M_持续 = Π(1 − r_k)`：标签为「受到的持续伤害」的负向词缀。

**单位伤害基础结算系数 `K(t, form)`**（t = 物理/火焰/冰霜/闪电/腐蚀，form = 击中/持续）

| 形式 | t = 物理 | t = 非物理（火/冰/电/腐蚀） |
| --- | --- | --- |
| 击中 | `(1 − P_物) × M_减伤 × M_击中` | `(1 − P_非物) × (1 − R_抗(t)/100) × M_减伤 × M_击中` |
| 持续 | `M_减伤 × M_持续` | `(1 − R_抗(t)/100) × M_减伤 × M_持续` |

**承伤转换规则**（词缀形如 `X% 受到的 A 伤害转化为 B 伤害`）
1. 只统计带「受到」二字的承伤转换词缀；不带「受到」的属于输出转换、「该技能…」属于技能输出转换，均不计入生存值。
2. 源展开与形式保留：源不带击中/持续限定时同时作用于该类型的击中与持续；「物理和元素」源展开为物理 + 火焰 + 冰霜 + 闪电，「元素」= 火/冰/电（不含物理/腐蚀），并列类型（如「冰冷和闪电」）按列表展开；转换只换元素类型，**保留原击中/持续形式**（减伤乘区也仍按原形式取 `M_击中` 或 `M_持续`）。目标为「随机元素伤害」时该部分均分给火焰/冰霜/闪电各 `1/3`。
3. 比例相加与缩放：同一源元素类型的所有转换比例**直接相加**得 `S`；`S ≤ 100%` 时未转换比例 `p0 = 1 − S`，`S > 100%` 时所有目标比例乘以 `1/S` 等比缩放、`p0 = 0`。
4. 只转换一次，不连锁：只对原始十类伤害各做一次分流，分流到目标类型后的部分不再触发目标类型的转换词缀。

**十类承伤与生存值**
- 对十类中每一类 `T = (t_A, form_A)`，其承伤系数 `D_T = p0 × K(t_A, form_A) + Σ [ p_i × K(U_i, form_A) ]`。
- 平均承伤系数 `D_平均 = (D1 + … + D10) / 10`；**核心「承伤」行 = 十类一击致死线的平均值 = `(X1 + … + X10) ÷ 10`**，其中 `X_T = 有效生命池 ÷ D_T`（`SurvivalValueResult.AverageLethalDamage`，`Types.Average(t => t.EffectiveLifePool)`；任一类 D_T ≤ 0 → X_T = +∞ → 承伤 = +∞）；`AverageDamageTakenPercent = D_平均 × 100%`（受到怪物十类伤害的平均值）与 `SurvivalValuePercent = (1 − D_平均) × 100%`（等效平均减伤率，数学上等价于十类减伤率的算术平均）保留在结果中但不再作为行显示。
- 承伤明细弹窗四卡：`有效生命池`（最终生命 + 最终护盾）/ `平均承伤系数`（`D_平均`）/ `平均减伤率`（`SurvivalValuePercent`，副文案注明击中 / 持续平均减伤）/ `承伤（一次性致死伤害）`（`AverageLethalDamage`，四舍五入取整，`+∞` 显示 `∞`）；四卡下方用 **两行五列小方块**（`UniformGrid Columns=5 Rows=2`，第一行 5 类击中、第二行 5 类持续，`SurvivalEhpTiles` / `SurvivalEhpTileViewModel`）展示十类伤害各自的**一击致死线 X_T**，**方块内只显示类型名称与致死伤害数值**（不显示减伤率/公式，悬停 ToolTip 可见结算详情）；下方列表只列关联的护甲、四抗、三类减伤与承伤转换词缀来源（不再重复列十类伤害行）。非承伤明细打开时 `SurvivalEhpTiles` 清空、方块区隐藏（`HasSurvivalEhpTiles`）。
- **每类伤害有效生命池**（`SurvivalDamageTypeResult.EffectiveLifePool`，`Calculate` 第 4 参传入 `有效生命池 = 最终生命 + 最终护盾`）：`EHP_T = 有效生命池 ÷ D_T`（`D_T` 已含承伤转换分流后的实际承伤，故对原始类型 T 的伤害直接除以 `D_T` 即该类型下的等效生命池）；`D_T ≤ 0` 时记为 `+∞`（界面显示 `∞`），其余四舍五入取整显示。

> 尚未纳入：格挡幸运 / 额外格挡伤害、几率避免伤害、受伤缓冲、屏障、临时生命、冰结与麻痹之外的异常状态等；护甲减伤穿透与抗性 / 元素穿透已接入。

### 6.4 代码位置

| 文件 | 职责 |
| --- | --- |
| `GameConstants.cs` | 全部基础常数（生命 50/13、护盾 2 秒/20%、护甲公式系数与上限、暴击 500/150、抗性 60/90、闪避公式系数、返还 30%/0.5 秒等） |
| `Calculation/DamageKind.cs` / `GameAttribute.cs` | 点伤类型枚举 / 主属性 `[Flags]` 枚举与显示名 |
| `Calculation/EnemyTable.cs` | 怪物命中值分段表 + 怪物护甲（占位线性） |
| `Calculation/CombatFormulas.cs` | `ArmorFormula`（玩家 / 怪物）、`EvasionFormula` |
| `Calculation/DamageCalculator.cs` | 三类点伤、属性、暴击、速度 |
| `Calculation/SurvivalCalculator.cs` | 生命 / 护盾 / 护甲 / 抗性 / 闪避 / 充能 / 返还 / EHP |
| `Calculation/BuildCalculator.cs` | 汇总入口 + 移动速度 |
| `Results.cs` | `BuildResult` / `SurvivalResult` / `DamageResult` / `CharacterResult` |
| `BuildState.cs` | 全部可调输入（含语义注释） |


## 7. 英雄与英雄特性（角色页）

> 各英雄特性的当前实现状态见 [英雄特性实现进度](docs/工作档案/英雄特性实现进度.md)；计算 / 复核前先查进度表，避免重复工作。

> 界面规则：**角色页上排 2 : 3 —— 左角色选择 + 大图 + 等级，右追忆选择（含追忆属性）；下排整行 = 所有英雄统一的英雄特性（左节点图 + 右当前特性详情）**。英雄特性面板格式统一，但 `IsTree` 机制与选点规则保持不变。
> 数据与规则若要调整，必须同步更新本节、Core 代码注释与 `HeroTraitSelectionTests` / `HeroDatabaseTests`。

### 7.1 数据来源与刷新

- 数据来自 [tlidb.com/cn/Hero](https://tlidb.com/cn/Hero) 及 28 个英雄特性详情页（站方注明为测试期数据，可能随版本变动）。
- 抓取脚本：`tools/fetch_tlidb_heroes.py`（仅用标准库 + Pillow + curl；带磁盘缓存 `tools/.cache/`，已 gitignore）。
  - 产出 `src/TorchlightBuild.Core/Data/heroes.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.heroes.json`）；
  - 产出 `src/TorchlightBuild.App/Assets/Heroes/<slug>.png`（192×192 量化 PNG 头像；站方 CDN 拒绝的头像回退用基础特性图标）与 `Assets/Heroes/Traits/<traitId>.png`（112×112 特性图标）。
  - 刷新：`python tools/fetch_tlidb_heroes.py` → `dotnet test` → 检查种子数据测试是否仍通过。
- `heroes.json` 字段：`id`（页面 slug）、`name`（角色名）、`traitName`（流派名）、`description`、`recommendedSkill`、`portrait`、`isTree`、`treeViewBox`、`treeEdges`（`[父id, 子id]`）、`traits[]`（`id / name / requiredLevel / category? / icon / x / y / r / tiers[{level, lines[]}]`）。`category` 为人工维护的大 / 小特性分类（`major` / `minor`，缺省 = 未分类），抓取脚本中的 `TRAIT_CATEGORY_OVERRIDES` 会在刷新时保留。
- 数据细节：
  - 每个特性带 1~N 档 `tiers` 文本（**不要写死 5 档**：创想鬼才的分支特性数据到 6 档，基础特性仍为 5 档）；
  - 以 `〔仅服务端〕` 开头的行是 tlidb 标注的 `server_affix`，原样保留展示；
  - 树状英雄的节点带坐标（与 `treeViewBox` 同一坐标系）与半径，连线来自页面 SVG；
  - 创想鬼才（`Creative_Genius`）的特性按大 / 小特性分类：**大特性** 灵感狂潮（820011，45）、思维领域（820021，60）、危机创造（820022，60）、思想风暴（820031，75）；**小特性** 超音速协议（820041，45）、超防护模组（820042，45）、妙手巧得定律（820051，60）、妙想熵增法则（820052，60）、妙想自动程式（820053，60）、多元耦合方程（820061，75）、超载共鸣猜想（820062，75）、应急灵感投递（820063，75）。原 75 级「灵光跃迁」（820032）不在大 / 小特性清单内，已从数据移除（抓取脚本 `EXCLUDED_TRAITS` 同步跳过）。

### 7.2 模型（`src/TorchlightBuild.Core/Heroes/`）

| 文件 | 职责 |
| --- | --- |
| `Hero.cs` | 一个英雄：角色名 + 特性流派 + 全部特性 + 树边 + `ChoiceGroups`（按「需求等级 + 特性分类」分组，不含基础特性；普通英雄每个需求等级 1 组，创想鬼才同等级分大特性 / 小特性两组）+ `HasTraitCategories` + 特性 ↔ 追忆映射（`MemoryKindForRequiredLevel` / `MemoryKindForTrait`：45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进，基础特性为 null） |
| `HeroTrait.cs` | 特性：`RequiredLevel`、`Category`（`HeroTraitCategory`：None / Major / Minor）、`IsBase`（需求等级 ≤ 1）、`Tiers`、`MaxTier`、`TierAt(rank)` / `LinesAt(rank)`（取 ≤ rank 的最高档，低于最低档取最低档） |
| `HeroTraitCategory.cs` | `HeroTraitCategory` 枚举（None / Major / Minor）与 `HeroTraitCategoryRules`：`DisplayName()`（大特性 / 小特性）、`Key()`（major / minor）、`Parse(string?)`（JSON 解析，大小写与空白忽略） |
| `HeroTraitTier.cs` | 一个特性等级的文字行 |
| `HeroTreeEdge.cs` | `HeroTreeEdge`（父→子）+ `HeroTraitGroup`（互斥组：`RequiredLevel`、`Category`、`IsCategorized`、`IsForced` = 唯一候选） |
| `HeroDatabase.cs` | 内嵌 JSON 加载（`Default`）、`FromJson`、`Find(id)`、`TreeHeroes` |
| `HeroTraitSnapshot.cs` | 供后台计算线程使用的不可变英雄 / 特性 / 怒气 / 暴气快照（`BuildState.CaptureHeroTraitSnapshot`） |
| `AngerTraitCalculator.cs` | 狂人1·怒火 6 个特性节点的数值规则；输出每点怒气增伤 / 移速 / 暴击值、暴气双倍、爆裂倍率、范围 / 冷却等派生值与贡献明细 |
| `HeroTraitSelection.cs` | **规则核心**：`Select` / `Deselect` / `Toggle` / `SelectDefaults` / `SetCharacterLevel` / `RefreshMemories` / `Reset` / `GetState` / `ActiveTraits` / `PointsUsed` / `PointsTotal`（树状 = 携带追忆数；非树状 = 已激活分组数）/ `CarriedMemoryCount` / `ActivatedCount` / `ChoiceCount`；分组按「需求等级 + 分类」定位；构造时可传 `isMemoryCarried`（默认三个追忆都携带） |

`HeroTraitState`：`Base` 默认激活（需求等级 1）、`Selected` 已点亮、`Available` 可选、`LevelLocked` 等级不足、`PrerequisiteLocked` 前置未点亮、`PointsExhausted` 特性点用完（树状）、`MemoryLocked` 未携带对应追忆、该需求等级组未激活（非树状）。

### 7.3 选择规则（必须遵守）

特性分两种（**机制一律以 `Hero.IsTree` 判断**，不要按角色名硬编码）：树状特性与非树状特性。基础特性（需求等级 1）在任何英雄上都是**默认激活**、不占特性点。

- **树状特性（`IsTree == true`，数据里共 3 个）**：
  - 汐语 赛琳娜 · 与深海共舞（`Dance_of_the_Deep`）、时空见证者 尤加 · 最终之人（`The_Ultimate_One`）、神谕者 希雅 · 众神之伟智（`Wisdom_of_The_Gods`）；注意赛琳娜另有普通机制英雄「与海潮同歌」（`Sing_with_the_Tide`）。
  - **特性天赋点 = 携带的追忆数量**：每携带一个追忆（1 本源的追忆 / 2 守己的追忆 / 3 奋进的追忆）特性天赋点 +1（`HeroTraitSelection.PointsTotal = CarriedMemoryCount`，最多 3 点；`MemoryLoadout.IsCarried` / `CarriedCount` → `BuildState.IsMemoryCarried` / `CarriedMemoryCount`，三个开放槽位当前固定各携带 1 件 → 3 点）。
  - 根节点（需求等级 1）默认激活；其余每个节点消耗 1 点；点亮前要求**所有父节点**（`TreeEdges` 的 parent）已生效；
  - 取消节点会**级联取消其所有已点亮后代**（`Deselect` / `Toggle`）；
  - `GetState` 判定顺序：`Base → Selected → LevelLocked → PrerequisiteLocked → PointsExhausted → Available`；
  - 携带追忆减少导致点数不足时，`RefreshMemories()` 从**最深的叶子节点**开始裁剪已选节点（前置链保持完整）；
  - 节点能否点亮只看角色等级 / 前置 / 特性点；对应追忆**不限制选点**，只决定该节点的特性等级（见下）。
- **非树状特性（`IsTree == false`，25 个）**：
  - **按「需求等级 + 特性分类」分组互斥**（`HeroTraitGroup`）：普通英雄每个需求等级 1 组（45 / 60 / 75）；**创想鬼才（`Creative_Genius`）每个需求等级分大特性组与小特性组 —— 同等级大特性可选 1 个、小特性可选 1 个（互不排斥，可同时生效），即 45 / 60 / 75 各 2 组、共 6 组**；同组内选新特性直接替换该组已选项、不额外消耗容量；`Deselect` 可取消多候选组的选择（唯一候选组不可取消）；
  - 需求等级 1 的基础特性**默认激活**（`HeroTraitState.Base`，不占容量、不可取消）；
  - 其余分组**由对应等级的追忆激活**：45 级组 ↔ 本源的追忆、60 级组 ↔ 守己的追忆、75 级组 ↔ 奋进的追忆（`Hero.MemoryKindForTrait`；同等级大 / 小特性共用该追忆）。未携带对应追忆时组内特性为 `MemoryLocked`、不可选（`IsGroupActivated`）；追忆携带状态变化后调用 `RefreshMemories()` 清理失效已选项并补选唯一候选组；
  - 组内只有 1 个候选（`HeroTraitGroup.IsForced`，如创想鬼才 45 大特性「灵感狂潮」、75 大特性「思想风暴」）且该组已激活（追忆已携带）、角色等级足够时**自动选中且不可取消**（`Reset` / `SetCharacterLevel` / `RefreshMemories` 会补选）；
  - 角色等级 < 需求等级时不可选（`LevelLocked`）；`PointsTotal`：树状 = 携带追忆数（≤ 3），非树状 = 已由追忆激活的分组数（普通英雄 ≤ 3，创想鬼才 ≤ 6，即每个激活分组可各选 1 个）；界面按「已激活（基础 + 各组已选）/ 选择总数」计数（`ActivatedCount` / `ChoiceCount`：普通英雄 4，创想鬼才 7）。
  - **创想鬼才分组清单（2027-01-01 用户确认）**：大特性 = 45 灵感狂潮；60 思维领域 / 危机创造；75 思想风暴。小特性 = 45 超音速协议 / 超防护模组；60 妙手巧得定律 / 妙想熵增法则 / 妙想自动程式；75 多元耦合方程 / 超载共鸣猜想 / 应急灵感投递。原 75 级「灵光跃迁」不在清单内，已移除。
- **默认选择（`SelectDefaults`，`CharacterViewModel.LoadHero` 载入英雄时调用）**：每个尚未选择的分组自动选中该组**第一个可激活**的特性（普通英雄 45 / 60 / 75 各 1 个；创想鬼才每个等级的大特性组与小特性组各 1 个，共 6 个；等级 / 追忆不满足的组跳过）；树状英雄基础特性默认激活后，按特性定义顺序依次点亮第一个可点亮节点直到特性点用完。
- **角色等级**：`BuildState.Level` 是唯一等级来源；**默认 100，范围限定 1 ~ 100，超出（或输入非数字）重置为 100**（`BuildState.MinCharacterLevel / MaxCharacterLevel / DefaultCharacterLevel`；输入框经 `CharacterViewModel.LevelText` 校验并回写显示；setter 内同样做范围校验）；等级变化时界面调用 `selection.SetCharacterLevel(level)`，自动清理失效选择（树状连带后代）并补选唯一候选组。
- **特性等级（由对应追忆决定，界面不再手动选择；树状与非树状同一套映射）**：按需求等级对应 —— **45 级特性 ↔ 本源的追忆、60 级特性 ↔ 守己的追忆、75 级特性 ↔ 奋进的追忆**（`Hero.MemoryKindForRequiredLevel` / `MemoryKindForTrait`）；**每个追忆只影响对应那一档特性**（本源的追忆只影响 45 级特性、守己的追忆只影响 60 级特性、奋进的追忆只影响 75 级特性；树状英雄即 45 / 60 / 75 级节点）。基础特性不对应 1 / 2 / 3 号追忆；其等级由追忆复苏开启的基础特性追忆（0 号槽）决定（未启用时为 1 级），达到 5 级触发基础特性的「人造月亮」额外效果。每个特性的等级 = **基础 1 级 + 对应追忆提供的加成**：强化到 30 级 +1、50 级再 +1（`MemoryRules.TraitLevelBonusFromLevel`），再加上该追忆词条「英雄特性等级」固定值（`MemoryState.TraitLevelFlat`，如固有词条 +2）；单个追忆总加成 `MemoryState.TraitLevelBonus`，特性等级 `1 + MemorySummary.TraitLevelBonusFor(kind)`（`MemoryLoadout.TraitLevelFor` / `BuildState.TraitLevelForMemory`；未携带对应追忆时加成为 0），界面按该特性 `MaxTier` 截断（`CharacterViewModel.TraitRankFor`）。特性等级只影响显示哪一档 `tiers` 文本，不影响选点。

### 7.4 与 BuildState / 计算页的衔接

- **英雄特性数值接入（2026-12-27，狂人1·怒火为第一个）**：
  - `BuildAffixLine.IncludeInCalculation` 默认 true；英雄特性文本行设为 false。生命 / 护盾 / 魔力 / 抗性 / 基础点伤 / 通用词缀 / 祝福 / 生存等所有通用词缀解析循环都会跳过特性文本，避免把怒火规则重新当成普通词缀解析。
  - `BuildState` 新增 `Rage`（0 ~ 100，默认 100）、`IsBerserk`（默认 true）、`CaptureHeroTraitSnapshot()`；`BuildState.TraitRankFor` 的基础特性等级改为 `1 + Memories.BaseTraitLevelBonus`（上限为该特性 `MaxTier`）。`CharacterViewModel.LoadHero` 继续用 `HeroTraitSelection` 选择器；界面在选点 / 取消 / 换英雄 / 改等级 / 追忆编辑后调用 `State.NotifyHeroTraitsChanged()`。
  - `AngerTraitCalculator` 计算怒火：每点怒气额外 +0.22% 伤害 / +0.1% 移速（暴气 2 倍）、怒不可遏每点怒气 +0.3–1.1% 暴击值、顾此失彼非爆裂 -80% / 爆裂 +66–110%、尽情挥发攻速加成 70–110% 作用于爆裂冷却、暴怒原罪爆裂范围 +200% 与每 +2% 技能范围 +1% 爆裂伤害（上限 40–90%）、义愤填膺怒气回充与爆裂消耗、基础特性按角色等级每级 +2.9–3.7% 爆裂伤害、人造月亮每 10 怒 +1.5% 爆裂冷却回复。怒火特性文本不再参与通用解析，数值通过 `AngerTraitCalculator.BuildContributions` 并入对应计算行。
  - `SpecialSkillDefinition` / `SpecialSkillDatabase` / `BurstSkillCalculator`：爆裂作为特殊技能（不占技能栏位），基础等级 20；340% 武器伤害、3 米范围、双持取两把武器平均；标签 攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷；每 +1 技能等级额外 +10% 伤害（叠乘）；`SkillLevelResolver` 汇总「全部技能等级」、主动 / 被动 / 辅助类型与匹配标签的「XX技能等级」；超过 20 级部分按 21~30 级每级 ×1.10、31 级起每级 ×1.08 叠乘（沿用同一技能等级体系）。计算页不再单列「特殊技能」下拉：选择狂人1（`SpecialSkillDatabase.ForHero("Anger")`）时爆裂默认并入「选择技能」选项（`CalculatorSkillOptionViewModel.SpecialSkill`，行号 -1、面板等级 20）；选中后输出区增加爆裂技能等级 / 单次期望伤害 / 冷却 / 触发频率 / 范围加成 / DPS / 怒气收支行，主「秒伤」按爆裂 DPS（单次期望伤害 × 触发频率）显示，数值可点击查看特性 / 技能来源（见第 22 节）。
  - `MemoryLoadout.BaseTraitMemory`：追忆复苏后的 0 号基础特性追忆槽（**仅当三个英雄追忆之一带有「基础特性新增基础特性槽位」复苏词缀时显示并启用**，`MemoryLoadout.HasBaseTraitSlotRevivalAffix` / `SyncBaseTraitMemory`；无该词缀时自动关闭，基础特性 1 级）。该槽可为 Origin 追忆，基础词条与随机词条数值按 `MemoryRules.ArtificialMoonValueScale = 0.4` 缩放，固有词条不缩放；其 `TraitLevelBonus` 计入基础特性等级（至臻 50 级 +2 + 固有「英雄特性等级 +2」= +4 → 基础特性 Lv.5，触发人造月亮）。追忆属性汇总 / BD 导出导入均包含该槽。
  - **追忆复苏「英雄的多谋」→ 爆裂术（2027-01-02）**：追忆复苏 `500200100`（英雄特性限定：狂人·雷恩|怒火）装配后，`HeroTraitSnapshot.SelectedRevivalAffixId` 命中 `SpecialSkillDatabase.HeroMultiSchemeRevivalId`，计算页「选择技能」里的「爆裂」替换为「爆裂术」（`SpecialSkillDatabase.ForHero(heroId, revivalAffixId)`，不再同时出现两项；`CalculatorViewModel.ResolveSkillSelection` 传入复苏 id）。爆裂术口径：面板固定 `1166-1944` 点法术物理伤害（均值 1555，不吃武器）、伤害效用 `288%`（仅作用于法术 / 攻击和法术附加点伤，由 `BasicFlatDamageCalculator.SkillPanelFlatPattern` 解析）、基础等级 20、每 +1 技能等级额外 +10%（叠乘）、标签「法术、物理、触发、范围、力量、敏捷」；取法术伤害 / 法术暴击、力量 + 敏捷属性、通用 / 额外增伤与怒火特性增伤；允许激活法术迸发，按「法术迸发层数上限 × 迸发专有增伤乘区」计入额外乘区；由「击中」触发（不限主技能是攻击还是法术，按主技能每秒击中频率与 1 ÷ 冷却取小），基础特性「使用近战技能生成怒气」改为「使用技能时生成怒气」。输出区爆裂专属 7 行与秒伤明细同步改名为「爆裂术…」。
  - **尚未接入**：守己 / 奋进的人造月亮「特殊追忆槽位」、完整怒气时间轴 / 暴气持续时间模拟、爆裂档位硬编码、怪物护甲与抗性减伤后的爆裂最终伤害（当前爆裂 / 爆裂术 DPS 为快照期望值）。
  - 测试：`HeroTraitParsingTests`（特性文本不落入通用解析）、`AngerTraitTests`（怒火 6 节点数值、暴气 2 倍、怒气收支、第四追忆基础特性 Lv5、人造月亮、爆裂 340% / 双持平均 / 技能等级叠乘 / BD 导出导入）、`BuildDataTransferTests` 等；当前全量 894 项。
- `BuildState` 新增：`SelectedHeroId`、`HeroTraits`（`HeroTraitSelection?`），以及按追忆查询携带状态 / 特性等级的 `IsMemoryCarried(kind)` / `CarriedMemoryCount` / `MemoryTraitLevelBonusFor(kind)` / `TraitLevelForMemory(kind)`（已移除手动 `HeroTraitRank`）；配置相关新增 `IsDivineGiftEnabled`（默认 `true`，神赐默认常驻）与 `DivineGiftConsumedFocusStacks`（本次神赐消耗聚能祝福层数，下限 0），均变更时发出 `ConfigurationPropertyName`。`CharacterViewModel.LoadHero` 用 `new HeroTraitSelection(hero, level, state.IsMemoryCarried)` 创建选择器后立即调用 `_selection.SelectDefaults()`；界面在选点 / 取消 / 换英雄 / 改等级后调用 `State.NotifyHeroTraitsChanged()`，追忆编辑后调用 `selection.RefreshMemories()`。
- **英雄特性已开始接入计算**（2026-12-27，详见第 14 节）：新增 `HeroTraitSnapshot`（捕获当前生效特性 / 等级 / 传奇中型天赋数 / 神赐配置）与 `HeroTraitEffectBuilder` / `HeroTraitEffects` 专属解析，`BuildAffixListBuilder` 的「角色 · 特性」分组（`IsHeroTraitGroup`）在所有通用词缀解析中跳过（不再被通用正则误算），特性贡献经 `AffixStatCalculator.MergeTraitContributions` 与 `CalculatorComputation.Compute` 注入护甲 / 闪避 / 护盾 / 额外伤害 / 伤害加成 / 技能范围 / 技能效果持续时间 / 神赐冷却回复速度 / 双倍几率等行。当前已实现流派：**神谕者 希雅 · 众神之伟智**（1100001 ~ 1100033）；狂人 雷恩 · 怒火（310001 ~ 310032）、狂人 雷恩 · 怒影（320001 ~ 320032）、圣枪 卡里诺 · 荣光游侠（600001 ~ 600032）、圣枪 卡里诺 · 至暗掠影（610001 ~ 610032）、圣枪 卡里诺 · 战火狂徒（620001 ~ 620032）、猫眼 艾瑞卡 · 疾风追猎（700001 ~ 700032）与时空见证者 尤加 · 时空流逝（1310001 ~ 1310032）也已接入，其余 19 个英雄的特性仍未折算。
- **狂人2·怒影**（`Seething_Silhouette`，2026-12-28）：新增 `SeethingSilhouetteTraitCalculator` / `SeethingSpiritCalculator` 与 `HeroTraitSnapshot` 扩展字段（已损生命、暴气持续秒数、最近 4 秒获得怒气；复苏词缀 id 从 `MemoryLoadout.RevivedMemory` 采集）。
  - 基础：有效怒气 = 暴气时 2 × 当前怒气；每 5 点有效怒气 +1% 攻击速度（按满 5 点取整）；Lv.5 人造月亮每 5 点有效怒气 +1% 双倍伤害几率；暴气 +20% 移速、+45% 技能范围、额外 +10~34% 伤害；怒气收支按当前快照估算。
  - 45/60/75：献身仪典（缴械、灵体始终存在、灵体额外 +20~40%）、盛怒之下（灵体持续 1/1.5/2 秒、-30% 灵体攻速、无自然耗怒、近战耗怒减半、玩家额外 +40~68%）、歇斯底里（已损生命攻击伤害、受击/耗血回怒）、孕育挥发（灵体施法回怒、双倍伤害翻倍、0.03 秒间隔）、分裂之形（最大生命额外 -15~+5%、每 40 最大生命怒气获取、返还无需击中标记）、斗气化形（最近 4 秒每 25 怒气 +5% 伤害最多 4~8 层、5 秒后解除缴械与 +40% 怒气获取）。
  - **愠怒之灵完全继承玩家本体**：以当前主技能 `DpsResult` 为基础，复制本体的属性 / 武器 / 技能 / 辅助 / 技能等级 / 暴击 / 双倍几率；再应用来源专属乘区（献身灵体增伤、盛怒灵体攻速与覆盖率、玩家自身增伤 / 缴械）。玩家本体、灵体与合计 DPS 均输出为独立行（`SeethingPlayerDps` / `SeethingSpiritDps` / `SeethingTotalDps`），另有覆盖率、灵体攻速与怒气收支行；`CalculatorComputationResult.Seething` 返回结果。
  - 专属追忆复苏：`MemoryLoadout` / `MemoryRevivalDatabase` 的 83 条追忆复苏词缀系统中，狂人·怒影的两条英雄专属词缀 `500200400 目击星坠的荒原`（灵体改为远程攻击投射物技能、+15 怒气/次、+1 投射物 / +1 弹射 / +1 穿透 / +11% 尺寸 / 33% 返回）与 `500200300 先古憎恶`（灵体每次施法消耗 30% 当前生命、触发歇斯底里回怒、2 秒内灵体攻击使玩家受击伤害额外 +3%/次，最多 30%）进入 Seething 计算。三个英雄追忆中最多一件装配且最多生效一条，由追忆编辑弹窗选择；`HeroTraitSnapshot.SelectedRevivalAffixId` 从 `Memories.RevivedMemory?.RevivalAffix?.Id` 采集，BD 导出 / 导入同步 `MemorySlotSnapshot.RevivalAffixId`。其中 `先古憎恶` 的护盾 / 生命返还间隔加成当前仅记录规则，尚未做返还间隔数值模拟；星坠荒原的弹射 / 穿透 / 返回为多目标效果，单目标 DPS 当前仅通过 +1 投射物与攻击频率计入，其余效果在明细中列示。
  - 界面：角色页怒影增加已损生命、暴气已持续、最近 4 秒获得怒气；专属追忆复苏词缀由追忆编辑弹窗选择；计算页显示基础秒伤、怒影玩家 / 灵体 / 合计秒伤、覆盖率与怒气收支；爆裂默认并入选择技能（仅狂人1）。`HeroImplementation` 已标记 `Seething_Silhouette` 为已完成。
  - 测试：`SeethingSilhouetteTraitTests.cs`（基础双倍怒气、Lv5 人造月亮、献身 / 盛怒、歇斯底里、孕育挥发、分裂之形、斗气化形、星坠荒原、先古憎恶、星坠荒原 + 盛怒、已损生命 DPS 与 BD 导出导入）；`HeroTraitParsingTests` 增加怒影文本不落入通用解析的断言；`HeroImplementationTests` 更新为七特性已完成；当前全量 894 项。

### 7.5 角色页界面约定

- 整体：角色页根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 520`），页面铺满视口、不产生外层滚动；列宽 `1* / 16 / 2*`、行高 `2* / 14 / 3*`。上排左角色卡、右追忆卡；下排英雄特性卡 `Grid.ColumnSpan=3` 横跨整行。
- **上排左侧：角色选择 + 大图 + 等级**（单张卡片，图片区 `*` 拉伸、信息区 `Auto`）：
  - 角色大图：整张图片即「更换角色」按钮（`HeroImageButtonStyle`，点击执行 `OpenHeroPickerCommand`；悬停时蒙一层暗色；左上角「更换角色 ▾」提示胶囊、右上机制角标、底部渐变上的角色名与特性名；头像 `Uniform`，`MaxWidth = 280`，底部留 42 给名称渐变，不再设 `MinHeight`）。**无左右切换按钮**；
  - 底部信息：英雄描述（单行截断 `TextTrimming=CharacterEllipsis`，悬停 ToolTip 看全文）、角色等级输入框（绑定 `CharacterViewModel.LevelText` → 写入 `BuildState.Level`）。**已删除「推荐核心技能」字样与数值**。力量 / 敏捷 / 智慧不在界面编辑（`BuildState` 字段保留供计算层使用）。
- **追忆与追忆属性**（上排右侧卡片）：标题 +「槽位 0 – 3」/「槽位 1 – 3」角标 + 右上「追忆复苏」按钮；4 个槽位固定横向等分（`MemorySlotViewModel`，`CharacterViewModel.MemorySlots`）—— 槽位 0 为「基础特性追忆」，平时以 `Visibility.Hidden` 隐藏但预留位置，带有「基础特性新增基础特性槽位」词缀时显示并可编辑（基础 / 随机词缀数值按 `ArtificialMoonValueScale = 0.4` 缩放）；槽位 1 / 2 / 3 分别显示 本源的追忆 / 守己的追忆 / 奋进的追忆 的图标、名称与两行状态（默认「至臻 · 50 级」「对应特性 +2」）；**槽位底色 / 边框 / 文字随追忆稀有度变化**。下方「追忆属性」来自原左栏，已合并进此卡：标题 + 数量角标（`MemoryAttributeCountText`）+ `WrapPanel` 胶囊列表（`MemoryAttributes`，`MemoryAttributeListBuilder.Build`，按属性键 + 数值类型同名相加，无词条时显示「尚未装配任何追忆词条」）+ 可见滚动；空出左栏空间全部交给英雄特性。
- **选择英雄特性弹窗**（`IsHeroPickerOpen` 控制显隐的居中全页遮罩，`Grid.RowSpan=3`，角色页 `Panel.ZIndex = 70`）：弹窗框 `Border` `VerticalAlignment=Stretch`、`Margin=0,16`，**占满页面上下**（不再限制 800×620 / MaxHeight=620，列表 `ScrollViewer` 去掉 `MaxHeight=500`）；标题居中「选择英雄特性」+ 右上角 `×`；搜索框（`HeroQuery`，`TextChanged` 推给 VM，不使用 `Text` 双向绑定，避免中文输入法组合被打断）+ 右侧统计；主体按角色行分组（`HeroRows` / `FilteredHeroRows`，`HeroPickRowViewModel`），每行最多 3 张卡片（`HeroOptionViewModel`，方形头像 + 简称序号如「枪 II」「冰 I」+ 金色特性流派名）；当前特性绿色边框 + ✓；无匹配提示 `HasNoHeroMatch`；点卡片切换角色并关闭弹窗（`OnHeroOptionSelected`）。**选定后自动关闭，未选定点击遮罩不关闭（仍由 `CloseHeroPickerCommand` / × 关闭）。**
- **英雄特性卡片**（下排整行，所有英雄统一为「左节点图 + 右当前特性详情」）：头部 = 标题 + `PointsText` 徽标（树状「特性点 已用 / 携带追忆数」；非树状「已激活 X / 选择总数」：普通英雄 4，创想鬼才 7）+ `MechanicHint`；详情按当前查看特性（`_focusedTrait`）计算，界面显示 `TreeDetail.RequiredText / LevelText / StateText / Lines`；右栏 `380` 宽，下方 `TraitInteractionHint` 说明当前机制操作。内容区不再区分两套模板：**底图 = 蓝色渐变（`#1F2F5A → #182446 → #111931`）+ 以基础特性节点为恒星的星系星图**；旧的三列中央徽章与固定左侧星图已移除；连线与节点统一使用树状英雄的 `TreeEdges` / `TreeNodes`（连线 3px，选中路径 `Brush.Accent`；节点使用 `TreeTraitButtonStyle`，圆形图标、基础特性金色边框、节点选中 ✓、锁定压暗）。
  - **星系底图（所有英雄）**：`BuildTraitBackdrop` 在 `BuildTree` / `BuildGroups` 末尾按基础特性节点中心与直径重建 `TraitBackdropEllipses` / `TraitBackdropDots` / `TraitBackdropStars`：三层椭圆星轨（170×150 / -26°、250×176 / -24°、350×250 / -18°）、两条大弧线（880×520 / -10°、1040×620 / -6°）、紫 / 蓝 / 金径向光晕；星点与金色星芒按画布归一化位置铺满（避免与画布尺寸绑定）；全部元素 `IsHitTestVisible = False`，位于连线与节点之后，仅作装饰，不影响点击与文字可读性。
  - **树状英雄（`IsTree == true`，3 个）**：`BuildTree` 按 `treeViewBox` 与节点坐标生成画布（`TreeCanvasWidth = 760`，高度按比例），节点半径来自数据、按 Viewbox 等比缩放；点击已点亮节点=取消（级联取消后代），点击可选节点=点亮（消耗 1 点，特性点 = 每携带一个追忆 +1），点击灰色/锁定节点=只查看详情并说明原因；详情状态文本与等级构成按树状规则显示。原有 `HeroTraitSelection` 选择逻辑未改。
  - **非树状英雄（`IsTree == false`，25 个）**：`BuildGroups` 生成统一节点图。普通英雄设计画布 `1020 × 540`：底部中心为基础特性根节点（直径 112）；三个需求等级组 45 / 60 / 75 的分支标签（`TraitColumnViewModel`，`GroupLabel` 90 × 44，显示「45级 / 本源」「60级 / 守己」「75级 / 奋进」，`HasSelection` 高亮）位于 y=300、x=180/510/840；候选节点按组人数在以标签为圆心、半径 135 的扇形上分布（`ChoiceFanAngles`，1 人 90°，2 → 50/130°，3 → 40/90/140°，4 → 30/70/110/150°，5 → 20/55/90/125/160°；候选直径 76）。**创想鬼才（`HasTraitCategories == true`）**设计画布 `1040 × 580`：基础特性根节点在左侧 `(104, 285)`；三列需求等级 45 / 60 / 75 位于 x = 320 / 610 / 900，每列上下两行 —— 上行**大特性组**标签 y = 140（候选朝上扇形展开：1 个正上偏移 96；2 个左右 ±62 / 上移 88），下行**小特性组**标签 y = 410（候选朝下展开：2 个左右 ±62 / 下移 88；3 个角度 42° / 90° / 138°、半径 104）；组标签 `RequiredLevelText` 显示「45级 · 大特性 / 小特性」，第二行仍为追忆简称（同等级大 / 小共用本源 / 守己 / 奋进）。根→组标签、组标签→候选均画 `TreeEdges`，连线键为 `group:{等级}`（普通）或 `group:{等级}:major|minor`（大 / 小特性），`IsEdgeActive` 按「需求等级 + 分类」是否有选中项 / 该候选是否选中高亮。**点击逻辑仍走 `HeroTraitSelection`：同组（同等级同分类）互斥、点击同组其他特性替换、已激活可取消、唯一候选自动生效且不可取消、基础特性不可选；同等级大特性与小特性可同时各选 1 个。** 点击节点会把 `_focusedTrait` 设为该特性并在右侧显示详情；非树状详情 `RequiredText` 附带「本源 / 守己 / 奋进追忆 · [大特性 / 小特性 ]N 选 1（或唯一候选）」，状态文本按组内选中情况说明替换 / 取消 / 追忆未携带。旧 `TraitColumns` 仍作为组标签数据源保留（候选 `TraitOptions` / `TraitLinks` 不再渲染）。
  - **右侧详情**：`TreeDetail` 复用树状详情 VM（图标、名称、`RequiredText`、`LevelText`、`StateText`、当前特性等级效果行）；非树状状态文案按模式区分，不改变选点判定。`TraitNodeViewModel.IsTreeHero` 用于节点 Tooltip 的状态说明（仅文案，不影响规则）。
  - **画布缩放**：树状仍按 `TreeCanvasDefaultWidth = 760` / viewBox 比例；非树状普通英雄设计画布 `1020 × 540`，创想鬼才 `1040 × 580`；界面统一用 `Viewbox`（`Stretch = Uniform`）等比缩放完整显示，不滚动。
- 28 个英雄由 `HeroDatabase.Default.Heroes` 驱动，界面不硬编码英雄名单。

### 7.6 技能页界面约定

- 参照游戏技能页重做（用户提供截图）并美化样式；已接入技能库（第 10 节）：点击槽位打开技能选择弹窗，选定结果存入 `SkillLoadout`。**主技能与辅助技能等级可调**（主动主技能 1 ~ 21、被动主技能 1 ~ 40、辅助 1 ~ 40，默认 Lv.20，按 `SkillRules.MaxLevel` 截断）；计算页按「实际等级 = 面板等级 + 词缀技能等级加成」（第 17 节）读取所选主动技能及挂载辅助的文本与伤害倍率，技能数值与等级已参与伤害 / 生存计算；被动栏的激发 / 光环技能效果行进入词缀列表（光环技能按实际光环效果放大，第 19 节）。节点解锁阈值（0 / 10 / 15 / 50 / 100）仍按参考截图固定为样式状态，未与能量 / 等级联动。
- **分组与去重规则**：**同一行技能为一组**（主动 5 组 + 被动 4 组），**一组技能中不能出现相同的辅助技能**。`SkillLoadout.SetSupport` 在同组其他槽位已放入同一辅助技能时抛 `ArgumentException`（同一槽位重复设置同一技能不算冲突；不同行 / 主动与被动行之间允许重复）；`SkillLoadout.IsSupportInRow(isPassive, row, supportId, exceptSlot)` 供界面判断。选择弹窗打开某个辅助槽时，本组其他槽位已用的辅助技能卡片置灰并显示「本组已用」角标（`SkillPickerItemViewModel.IsUnavailable`），点击无效，ToolTip 说明不可重复。
- **辅助标签筛选（大前提）**：主技能存在时，选择辅助技能弹窗只列出 `SkillSupportRules.CanSupport(主技能, 辅助)` 为真的辅助（TLI 实测 `supportNeeds` OR 组 / 组内 AND + `supportExcludes`；华贵 / 崇高专属辅助以 `boundSkillId` 绑定唯一目标技能）；标签胶囊计数与“共 N 个技能”基于筛后集合。切换主技能时 `SkillLoadout.SetSkill` 清除本行不再兼容的辅助，`SkillViewModel.SyncRowSupportsFromLoadout` 同步辅助槽 UI 与能量；清空主技能仍清空整行。若本行尚无主技能，弹窗先显示全部辅助，选定主技能后再按规则清理不兼容项。
- **能量规则**：右上角能量徽章显示 `已用/上限`（`SkillViewModel.EnergyText`，如 `0/520`）。**上限 = 430 + 角色等级**（`GameConstants.BaseSkillEnergy = 430`、`GameConstants.SkillEnergyCapacityForLevel(level)`，等级低于 1 按 1 处理；90 级 520、100 级 530）；**已用能量 = 已装配的辅助技能按所在槽位累加**（`SkillLoadout.EnergyUsed`、`SkillLoadout.SupportEnergyCost(isPassive, slot)` / `SupportEnergyCosts(isPassive)`）：主动行辅助槽 `0 / 10 / 15 / 50 / 100`，被动行辅助槽 `10 / 10 / 15 / 50 / 100`；空槽不计，放入 / 替换 / 清空辅助技能及角色等级变化（`BuildState.Level`）时刷新。能量徽章 ToolTip（`EnergyToolTip`）列出两套耗能表与当前计算式，徽章右侧小字 `EnergyCapacityHint` 如「上限 = 430 + 等级 90」。
- 根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 630`），整页一张圆角卡片（`CornerRadius = 14`，边框 `#283A50`）：深蓝 → 紫红纵向渐变；左上蓝 / 左下红 / 右上淡金径向光晕（`IsHitTestVisible = False`）；最上层是技能选择弹窗遮罩（`Panel.ZIndex = 70`）。
- 结构：
  - 顶部栏（高 42）：左侧双色饰条（蓝 → 紫 → 红，`TitleAccentFill`）+ 标题「技能装配」+ 副标题「同一行技能为一组，组内不能重复使用相同的辅助技能」；右侧能量徽章（金色闪电圆底 +「能量」+ `EnergyText`（Bahnschrift 数字 19 粗体金色）+ 分隔线 + `EnergyCapacityHint`；蓝底金边圆角 13，ToolTip = `EnergyToolTip`）。
  - 两块面板高 `5*` 与 `4*`（中间间距 4）：主动面板（蓝色调，圆角 12，标题「主动技能」+「5 组」胶囊 + 列头耗能胶囊 `ActiveColumnHeaders`）与被动面板（红色调，标题「被动技能」+「4 组」胶囊 + 列头 `PassiveColumnHeaders`）。列头胶囊（`ActiveHeaderPillStyle` / `PassiveHeaderPillStyle`，高 21、圆角 10.5、金色小闪电 + 白字）ToolTip「该列辅助槽耗能 N」。
  - 列宽：`212`（组号 28 + 主技能六边形 72 + 技能名）+ 5 × `*`（辅助技能槽列）；面板标题行与行模板共用相同列宽。
  - 组卡片（`SkillRowTemplate`）：每行一张圆角 9 卡片（`Margin = 0,1`，主动 `ActiveCardFill` 蓝底 `#2E5E8FAA` 边 / 被动 `PassiveCardFill` 红底 `#309E5B66` 边，由 `DataTemplate.Triggers` 按 `IsPassive` 切换）+ 组号（`SkillSlotRowViewModel.RowNumberText`：01 ~ 05 / 01 ~ 04，主动蓝字 `#7FD3F2` / 被动红字 `#E89797`）+ 主技能按钮（`SkillPlusButtonStyle`：主动蓝色加号 / 被动红色加号 / 已选技能三套 Canvas，按 `IsPassive`、`HasSkill`、`ShowSkillFallback` 用 `DataTrigger` / `MultiDataTrigger` 切换；六边形 50 × 56；已选后中央 34 × 34 技能图标，缺失图标用技能名首字占位）+ 技能名（`SelectedSkillName`，12px SemiBold 浅白，换行最多两行）+ 贯穿横线（`Height = 2`，从六边形中心 x = 64 向右渐隐，主动 `ActiveRowLine` 蓝 / 被动 `PassiveRowLine` 红）+ 5 个辅助技能槽（`UniformGrid` 等分列）。
- 辅助技能槽节点（`SkillNodeViewModel`，`SkillNodeTemplate`）：**样式与主技能同配色但小一号**，使用专用 `SkillSupportButtonStyle`（外层 `Grid` 40 × 45 内放 `Viewbox` 等比缩放同一套 50 × 56 六边形画布 → 实际六边形 40 × 44.8、内部图标 34 × 0.8 ≈ 27，主技能保持 `SkillPlusButtonStyle` 50 × 56 不变；主动蓝 `ActivePlusFill` / `#5AC9FF` / `GlowBluePlus`、被动红 `PassivePlusFill` / `#FF5A5A` / `GlowRedPlus`；空槽加号、已选显示图标 + 浅色描边、缺失图标首字占位）；**无锁定图标、青色解锁星点与高亮外框**（`IsHighlighted` 仅作状态记录）。`SkillNodeViewModel` 提供模板绑定别名 `IsPassive` / `HasSkill` / `SkillBrush` / `ShowSkillFallback` / `SkillFallbackText`。
  - 左键点击任意辅助技能槽位：打开「选择辅助技能」弹窗，**实际落点 `ResolveSupportTargetNode` = 从被点击槽位向左（列号 0..clicked.Column，能耗不高于被点槽位）找最左侧的空辅助槽；左侧（含自身）无空槽才落到被点击槽位本身**（`_pickerTargetNode`，打开弹窗时即计算并同步高亮，`IsUnavailable` 的 `exceptSlot`、`IsCurrent`、落点写入、`HasPickerSelection` 与弹窗「清空该槽」均以该实际落点槽位为准）。
  - **右键快速清空**：主技能六边形按钮与辅助技能槽按钮分别挂 `PreviewMouseRightButtonUp`（`OnMainSkillSlotRightClick` / `OnSupportSlotRightClick`，处理后 `e.Handled = true`）→ 调 `SkillViewModel.ClearMainSkillSlot(row)` / `ClearSupportSlot(node)`。
- 选择弹窗（`SkillView.xaml` 内 `Panel.ZIndex = 70` 的遮罩 + 居中卡片，宽 `880`、`MaxHeight = 700`，与角色页英雄弹窗同风格）：
  - 标题栏居中显示 `PickerTitle`（选择主动技能 / 选择被动技能 / 选择辅助技能）+ 右上角关闭；选择辅助技能时标题下显示 `PickerHintText`「已按当前主动 / 被动技能『X』筛选可用辅助技能；同一行不能重复辅助技能；左侧有空的低耗能槽位时自动优先填入最左侧空槽」（未选主技能时提示选择后筛选；`HasPickerHint` 控制显示）；
  - 搜索框 `PickerQueryBox` 按名称或标签过滤（空格或全角空格分隔多关键词需全部命中，不区分大小写；命中名称或任意标签）；**不使用双向 Text 绑定**，改为 `TextChanged` 推送（`SkillView.xaml.cs` `OnPickerQueryTextChanged`），打开弹窗时清空（遵守中文输入法硬性规则）；搜索框右侧「清空该槽」按钮仅在当前槽位已有技能时显示（`HasPickerSelection`），再右侧为统计文案（`PickerSummaryText`：无筛选时 `共 N 个技能`，有搜索词或已选标签时 `匹配 N / 总数 个技能`）；
  - **标签筛选栏**（搜索框下方 `PickerTags`）：按当前弹窗大类（主动 / 辅助 / 被动）经 `SkillSearch.NativeTagCounts` 生成**原生标签**（排除类型标签「主动 / 辅助 / 被动」，按该类技能数降序、同名按字典序排列，`SkillTagCount(Tag, Count)`）；胶囊为 `ToggleButton`（`SkillTagPillStyle`），`IsChecked` 双向绑定 `SkillPickerTagViewModel.IsSelected`，点击切换选中（深蓝 `#1E4C78` 底 + `#5CC8F0` 边白字），再次点击取消；**多个标签之间为 AND（需同时带全部已选标签），并与搜索框关键词叠加过滤**（`SkillSearch.Matches`，标签精确 `HasTag`、关键词模糊包含匹配名称或标签）；「清除标签」按钮（`ClearPickerTagsCommand`）仅在 `HasSelectedPickerTags` 时显示；标签容器 `ScrollViewer` 高上限 92（约 3 行），弹窗 `MaxHeight = 700`；
  - 技能卡片（`SkillPickerItemStyle`，268 × 68，`WrapPanel` 每行 3 张）：44 × 44 图标（缺失图标用首字占位）+ 名称 + 原生标签（去类型标签，最多 4 个，金色小字）+ 当前已选技能的绿色边框与右上角 ✓（`IsCurrent`）+ 本组已用辅助技能的暗底暗边、内容透明度 0.55 与右上角「本组已用」金色角标（`IsUnavailable`，`UnavailableBadgeText`）；空结果时显示「没有匹配的技能，换个关键词试试。」；
  - 点击可用卡片：写入 `SkillLoadout`（辅助技能写入实际落点 `target.Column`）并刷新槽位与能量、关闭弹窗；点击不可用卡片无效（`OnPickerItemSelected` 先判断 `IsUnavailable`，`SetSupport` 内部也会拒绝同组重复）；
  - **主技能清空 vs 切换规则**（Core 层 `SkillLoadout.SetSkill(isPassive, row, skillId)` 同样保证）：`skillId` 非 null（左键选择 / **直接切换主技能**）→ **保留该行已装配的辅助技能**；`skillId` 为 **null（清空主动 / 被动主技能，含右键快捷清空与弹窗「清空该槽」）→ 连带清空该行全部 5 个辅助技能槽并刷新能量**。辅助技能清空（右键辅助槽或辅助弹窗「清空该槽」）只清对应槽位。
- 数据（`SkillViewModel`）：`ActiveSkillRows`（5 组）/ `PassiveSkillRows`（4 组，`SkillSlotRowViewModel`）+ `ActiveColumnHeaders`（0 / 10 / 15 / 50 / 100）/ `PassiveColumnHeaders`（10 / 10 / 15 / 50 / 100）+ 能量属性 `EnergyUsed` / `EnergyCapacity` / `EnergyText` / `EnergyCapacityHint` / `EnergyToolTip`；节点底层状态行分布按参考截图写死 —— 主动 5 行：`U U F F F`、`U F F P P`、`U F F P P`、`U F F F F`、`U U F F F`；被动 4 行：`F F F P P`、`F F F P P`、`F F F F P`、`F F F P P`（U=Unlocked、F=LockedFrame、P=LockedPlain；高亮单独用 `IsHighlighted`，初始主动第 3 行第 2 列）。技能数据库首次打开弹窗时才加载（`SkillDatabase.Default` 懒加载）。
- 原「主技能占位配置」表单（点伤类型、关联属性、基础数值、规则说明）已从界面移除，但 `SkillViewModel` 的原成员与 `BuildState` 字段保留未删。

### 7.7 天赋页界面约定

- 数据来源：[tlidb.com/cn/Talent](https://tlidb.com/cn/Talent)「Profession」列表（30 块天赋板，**排除「新神」「冥王」**）与 30 个天赋板详情页内嵌 SVG 天赋树；抓取脚本 `tools/fetch_tlidb_talents.py`（带缓存 `tools/.cache/`）→ 产出 `src/TorchlightBuild.Core/Data/talents.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.talents.json`）与 `src/TorchlightBuild.App/Assets/Talents/talent_*.png`（30 张 110×110 头像）。天赋树由 `tools/fetch_tlidb_talent_trees.py` 解析同一批缓存页面（`tools/.cache/talent_trees/`，支持 `--offline` 约 2 秒）后写入每块板的 `tree` 字段（`nodes` / `edges` / `coreTalents`），并下载生成 `App/Assets/Talents/Nodes/*.png`（121 张去重节点图标，64px 黑色字形）与 `App/Assets/Talents/Core/*.png`（132 张核心天赋图标，96px）；解析时校验 viewBox、列坐标、节点类型 / 最大点数 / 门槛、前置唯一且在更左列、核心天赋分组（基础板 6 个 = 12 点×3 + 24 点×3；进阶板 4 个 = 24 点×4）。刷新：`python tools/fetch_tlidb_talents.py` → `python tools/fetch_tlidb_talent_trees.py` → `dotnet test`。
- **选择规则（`Core/Talents/TalentRules` / `TalentDatabase`，必须遵守）**：玩家共有 **4 个天赋板槽位**（`SlotCount = 4`）；**1 号槽位只能选择 6 块「……之神」基础天赋板**（巨力之神 / 狩猎之神 / 知识之神 / 征战之神 / 欺诈之神 / 机械之神）；**2 ~ 4 号槽位只能从 24 块进阶天赋板中选择**（`GodSlot = 1`、`AdvancedPerGod = 4`；每块「……之神」对应 4 块进阶板 —— 传承 / 侍者，进阶板沿用所属之神的主题色）。`TalentDatabase.BoardsForSlot(int slotNumber)`（槽位 1 ~ 4，越界抛 `ArgumentOutOfRangeException`）是唯一取候选池的入口；`Gods`（6）/ `AdvancedBoards`（24）/ `ChildrenOf(godId)`（4）。`TalentViewModel.OnBoardSelected` 同时校验「1 号槽位只能选基础板、其余槽位只能选进阶板」，不匹配则忽略。
- **数据模型（`Core/Talents/`）**：
  - `TalentBoard`（`Id` = tlidb slug、`Name`、`IsGod`、`GodId` / `GodName`、`Theme`（might / hunting / knowledge / war / deception / machines）、`Relation`（传承 / 侍者）、`Summary`、`PrimaryAttribute`、`Tags`、`Flavor`、`Avatar`、`Tree`、`Children`）；`TalentDatabase`（`Default` / `FromJson` / `Find` / `BoardsForSlot` / `ChildrenOf`）。
  - `TalentTree`（`Nodes` / `Edges` / `CoreNodes` / `CoreThresholds` / `FindNode` / `FindCore` / `CoreGroup(threshold)` / `DependentsOf(nodeId)`）；`TalentTreeNode`（`Id` 形如 `n-列-行`、`Name`、`Kind`（Small / Medium / Legendary）、`MaxPoints`（3 / 1）、`Column` 0~6、`Row` 0~4、`RequiredPoints` = `Column × 3`、`Icon`、`Description`、`PrerequisiteId`（小型天赋为 `null`，中 / 传奇必有一个且在更左列））；`TalentCoreNode`（`Id` 形如 `c-12-0`、`Name`、`RequiredPoints` 12 / 24、`Order` 组内序号 0 起、`Icon`、`Description`）；`TalentTreeEdge(PrerequisiteId, NodeId)`；`TalentTreeRules`（7 列 × 5 行、每列门槛 0 / 3 / 6 / 9 / 12 / 15 / 18、核心天赋每组 3 ~ 4 个、类型名 小型天赋 / 中型天赋 / 传奇中型天赋）。构造 `TalentTree` 时校验 id 唯一、前置存在且在更左列、给定连线与前置关系一致、核心组 3 ~ 4 个且序号连续。
  - 加点状态：`TalentBoardAllocation`（单块板：`Spent` 本板已投入点数、`PointsOf(nodeId)`、`IsPrerequisiteActive(node)`、`SelectedCoreFor(threshold)`、`IsCoreSelected(coreId)`、`CanAllocate(nodeId, remainingPoints)` 返回 `TalentAllocateBlock { None, Maxed, NoPoints, BoardPoints, Prerequisite }`、`TryAllocate`、`CanDeallocate(nodeId, out reason)`、`TryDeallocate`、`TrySelectCore`、`TryDeselectCore`、`Reset`）；`TalentLoadout`（4 槽位：`GetSlot` / `SetBoard` / `ClearBoard` / `ResetSlot` / `TotalSpent` / `Remaining(totalPoints)` / `TryAllocate(slot, nodeId, totalPoints)` / `TryDeallocate(slot, nodeId)` / `TrySelectCore` / `TryDeselectCore` / `TrimToTotal(totalPoints)` / `ResetAll`；内部 `_history` 记录全局加点顺序）。`BuildState.Talents` 暴露该 `TalentLoadout`，`BuildState.NotifyTalentsChanged()` 通知刷新。
- **天赋树规则（必须遵守）**：
  - 天赋点：4 块板共享总池 = `等级 − 1 + 16`（`BuildState.TalentPoints`）；每给节点加 1 点消耗 1 点；核心天赋**不消耗**天赋点。
  - 节点可加点 ⇔ 未加满（`MaxPoints`）+ 剩余总点数 > 0 + 本板已投入点数 ≥ 节点 `RequiredPoints`（列门槛 0 / 3 / 6 / 9 / 12 / 15 / 18）+ 前置条件满足：**中型天赋必须前置小型天赋加满（3/3，`RequiredPrerequisitePoints`）才可点**（未点满时返回 `TalentAllocateBlock.Prerequisite`，ToolTip「需先点满前置小型天赋（N/3）才可以点中型天赋」）；传奇中型天赋与前置至少 1 点（小型天赋无前置，视为满足）。
  - 减点合法性：减点后剩余点数若低于任一已加点后续节点的前置需求（中型天赋要求前置保持满点、其余要求保持 ≥ 1 点，减到 0 时同理），必须先取消依赖它的后续天赋；减点后本板点数不能跌破其他仍投入点数的节点的门槛；节点减点后仍有剩余点数时也不能跌破它自己的列门槛（减到 0 时只需校验其他节点）。
  - 核心天赋：本板已投入点数达到门槛（基础板 12 / 24；进阶板仅 24）后可任选该组 1 个，同组互斥（直接替换），可随时切换 / 取消；本板点数因减点跌破门槛时自动清空该组选择。门槛标签：基础板 12 点组 3 个、24 点组 3 个；进阶板 24 点组 4 个。
  - 等级下降：`TalentViewModel` 监听 `BuildState.TalentPoints` 调 `TalentLoadout.TrimToTotal`，按全局加点顺序 LIFO 撤回最近投入的点数（核心天赋随门槛不足自动清空），保证状态始终合法。
- **页面状态**：左侧「总览 + 4 个天赋板槽位」；右侧按当前槽位状态二选一（`ShowPicker` / `ShowBoardTree`）：
  - **空槽位 → 选择界面（1 ~ 4 号槽位样式一致）**：顶部说明 `PickerHeaderText`（1 号槽位「为 1 号天赋板选择「……之神」天赋板（只能从 6 块「……之神」中选择）」；2 ~ 4 号槽位「为 N 号天赋板选择进阶天赋板」）；下方 6 列（`PickerColumns`，`TalentPickerColumnViewModel`，按所属之神分组，列头 = 神头像 + 主题亮色神名）—— **1 号槽位每列只有该「……之神」1 张卡**（`GodBoards`，卡片副标题 `CardSubtitle` =「基础天赋板 · 主要属性」）；**2 ~ 4 号槽位每列 4 张进阶板卡片**（`TalentAdvancedCardStyle`，78 高：圆形徽记头像 + 名称 + 流派标签 + 传承 / 侍者），悬停主题亮色描边；点击装入当前槽位；底部同一条提示「选择任意一个天赋板」（已移除旧版旗幡界面 `TalentBannerButtonStyle`）；
  - **已选槽位 → 该天赋板的真实天赋树**：顶部为当前天赋板头像（`ActiveAvatarBrush`，也是背景虚化立绘）+「{天赋板名} · 当前天赋板已加 N 点天赋」（`AddedPointsText`）+「重选」（`ReselectCommand`：清空当前槽位天赋板与加点，回到选择界面）+「清空」（`ClearCommand`：仅重置当前天赋板加点、保留天赋板）+ 右侧操作提示「左键节点加点（+1）· 右键节点减 1 点 · 点击顶部核心天赋选择 / 取消」；下方 `Viewbox` 等比缩放 `Canvas 960 × 628`（布局常量 `TalentLayout`）：顶部 0 / 3 / 6 / 9 / 12 / 15 / 18 刻度（`TrackLabels` 白圆点 + 黑数字 30×30，x = 128 + 128 × 列号，y = 124）+ 当前板点数进度光带（`TrackMarkerLeft`）；核心天赋：基础板 12 点组（中心 x = 138 / 488，3 个，间距 74）与 24 点组（中心 x = 488 / 838，3 个），进阶板仅 24 点组 4 个（中心 x = 488，间距 74），图标 64px、顶部 y = 30、门槛金色标签在上方（y = 6，`CoreLabels`）；节点 7 列 × 5 行（圆心 x = 128 + 128 × 列号、y = 180 + 96 × 行，节点直径 64，图标为黑色字形 PNG）；连线 `Line` 端点距节点圆心 32（灰 `#7F8949`，两端都已投点时金色 `#FFE9A3` + 发光）。节点按钮（`TalentNodeButtonStyle`）：左键 `AddCommand` 加 1 点、`MouseBinding RightClick` → `RemoveCommand` 减 1 点；**没有投入点数的节点置灰**（灰色圆盘 `GrayFill #4A5261` / 描边 `GrayStroke #7C8698`、图标 `IconOpacity = 0.55`、`NodeOpacity` 可加 0.85 / 不可加 0.55）；已投点按类型着色（小型白 / 中型蓝紫 `#9393E0` 边 `#3939ED` / 传奇中型金 `#E6D371` 边金）并显示外光环（`AllocatedRing`）；右下角黑暗底金字角标 `BadgeText` **始终显示「已投入 / 可点次数」**（未投入为 `0/3`、`0/1`，已投入 `1/3`、`3/3`）；悬停环写在按钮 `ControlTemplate` 内（`IsMouseOver` 触发器），不使用跨模板 `RelativeSource` 绑定。核心天赋按钮（`TalentCoreButtonStyle`）：达门槛可点选、同组替换、再点一次取消；**未选中的核心天赋一律置灰**（`DisplayIcon` 未选中时取灰度图 `AssetImages.TalentCoreIconGray`，`IconOpacity` 达标未选 0.8 / 未达标 0.45），选中后显示金色 `CoreSelectedRing` + 彩色原图；点击核心天赋经 `TrySelectCore` / `TryDeselectCore` 写入当前槽位。每次加点 / 减点 / 选核心后 `TalentViewModel.RebuildTree()` 重建全部节点 / 连线 / 核心与刻度进度。
- 左侧总览条：「总览」+ 金黄色 `TalentPointsText`（「天赋点 已用/总」，如「天赋点 24/105」，ToolTip 说明公式 等级 − 1 + 16）；4 个槽位（`TalentSlotViewModel`，`TalentSlotButtonStyle`）：未选择时居中显示「+」；已选择时显示该天赋板圆形头像（`Board.AvatarBrush`）+ 名称，边框 / 底色取主题色；当前槽位选中态 = 白色 1.8 描边 + 蓝白外发光（`TalentBoardGlow`）。点击槽位切换高亮：空槽位显示对应选择界面，已选槽位显示其天赋树。（旧版「新神的造像」占位按钮已删除。）
- 主题配色（`TalentThemePalette`，App 端，按 `Theme` 键取）：巨力 金 `#E3A83F` / 狩猎 绿 `#78BE45` / 知识 蓝 `#4E90EA` / 征战 红 `#D64C3E` / 欺诈 紫 `#B65CDD` / 机械 青 `#3FB4C6`，各带亮色与深色。
- 根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 560`），整页一张圆角背景卡（`CornerRadius = 14`，深蓝渐变 `#111C30 → #0B1424 → #080E18`）；右侧叠加蓝色径向辉光与（已选后）虚化的天赋板头像立绘（`Opacity = 0.16`，`BlurEffect Radius = 58`，`IsHitTestVisible = False`）。
- **天赋词缀库（`Core/Talents/TalentAffixDefinition.cs`、`TalentAffixLibrary.cs`）**：把 30 块天赋板的全部天赋点（天赋树节点 882 = 小型 395 / 中型 285 / 传奇中型 202，核心天赋 132）的效果文本派生为天赋词缀（不另存数据文件，直接来自 `talents.json` 的 `tree.nodes` / `tree.coreTalents` 的 `description`），挂在 `TalentDatabase.Affixes`（`TalentAffixLibrary.Default`）上：
  - 每个天赋点一条词缀：`Id` = `talent.{天赋板id}.{节点id}`（如 `talent.God_of_Might.n-2-0`、`talent.God_of_Might.c-12-0`）；`BoardId` / `BoardName` / `BoardIsGod`、`NodeId`、`Name`（节点为通用名 小型天赋 / 中型天赋 / 传奇中型天赋，核心天赋为专名如「淘汰」）、`Kind`（`TalentAffixKind`：Small / Medium / Legendary / Core，`TalentAffixKinds.DisplayName()` = 小型天赋 / 中型天赋 / 传奇中型天赋 / 核心天赋）、`RequiredPoints`（节点 = 列门槛 0 / 3 / … / 18；核心 = 12 / 24）、`MaxPoints`（节点 3 / 1；核心固定 1）、`Text`（description 原文，多行 `\n`）、`Lines`、`EffectLines`（去掉整行括号包裹的备注行「（神格生效上限：1）」后的效果词条行；全库 242 个天赋点带该备注行）、`Tags` = `{ 天赋, 天赋板名, 类型名 }`、`Category` = `{天赋板名} · {类型名}`、`IsExtra`（文本含「额外 +N / 额外 N%」写法，排除「额外造成 1 层」「额外诅咒」等普通用法；全库 141 条）。
  - 顺序：天赋板顺序（6 块「……之神」→ 24 块进阶板）→ 板内先天赋树节点（按列、行）→ 核心天赋（按门槛、组内序号）；没有效果文本（`description` 为空）的节点不产生词缀。
  - 查询：`TalentAffixLibrary.Default` / `FromBoards(boards)` / `All` / `Count` / `Find(id)` / `ByBoard(boardId)` / `ByKind(kind)`。
- **接入现状**：已加点天赋节点与核心天赋的效果文本经计算页「天赋」来源进入词缀列表（文本解析链路参与计算）；尚未折算为 `AffixLibrary` 可聚合词条（未映射到 `StatKeys` / `AffixKind`）；天赋词缀库已接入「词缀库」页（见 8.5）。

### 7.8 装备页界面约定

- 视图 `Views/EquipmentView.xaml`（`Templates.xaml` 映射 `EquipmentViewModel`），根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 620`），三栏列宽 `*` / 14 间距 / `*` / 14 间距 / `*`（各占约 1/3），每栏一张圆角卡片（`EquipPanelStyle`，背景 `#141923`、边框 `#2A3344`）。
- **左侧 1/3「已装备」**：10 张圆角行卡（`UniformGrid Rows="10" Columns="1"` 平分高度），每张卡内为槽位标签 pill + `ComboBox`；下拉框与下拉项使用 `EquipGearSlotComboBoxStyle`：22×32 装备图标（`Stretch=Uniform` 保持源图比例）、品质色名称、副标题「未装备」或「品质 · 类型」。槽位标签独立显示（武器1 / 武器2 / 头盔 / 胸甲 / 手套 / 鞋子 / 项链 / 戒指1 / 戒指2 / 腰带），选中项仍写入 `EquipmentLoadout`（`Equip` / `Unequip`），刷新时 `_isRefreshing` 防重入；页面不再显示穿戴规则说明。选项 = 「无」+ 当前槽位已装备实例 + 装备库中分类兼容该槽位的实例。
- **中间 1/3「装备库」**：`LibraryItems` 卡片（40×57 装备图标 + 名称 / 品质 / 类型 / 物品等级胶囊 + 实例序号 + 基础 / 前缀 / 后缀词缀摘要），底部按钮「移除」（`Loadout.Remove`）、「词缀」（`OpenAffixEditor` 打开词缀编辑弹窗）与「装备」（`Loadout.EquipAuto`：优先第一个兼容空槽，满则替换第一个兼容槽）；空库仅显示「装备库为空」，不显示操作说明。
- **右侧 1/3「装备打造」**：三个大按钮「新增打造装备」（基底 / 类型选择弹窗，卡片带图标）、「新增传奇装备」（传奇装备卡片带图标，选择后进入词缀阶级弹窗）与「新增渴瘾装备」（肢体卡片带图标）；`AddStatusText` 仅在发生操作反馈时显示，初始为空。弹窗内不再堆叠流程 / 保存规则等长段文字。
- **装备库卡片展开 / 收起**：每张卡片默认展开，头部左侧的箭头按钮（`LibraryExpandToggleStyle`，`ToggleExpandCommand` 切换 `IsExpanded` / `IsCollapsed`，箭头随 `IsExpanded` 旋转 90°）可单独收起。**收起后卡片只保留一行**：箭头 + 装备名称 + 四个功能按钮（「移除」、打造装备「词缀」/ 传奇装备「词缀阶级」、「备注」、金色「装备」）；分类胶囊、实例序号、词缀阶级胶囊、`前缀/后缀` 胶囊、词缀摘要与底部按钮行全部隐藏（`Visibility` 绑定 `IsExpanded`）。装备库标题行右侧按钮 `LibraryExpandAllText`（有任一展开时显示「全部收起」，全部收起时显示「全部展开」）/ `ToggleExpandAllLibraryCommand` 一键切换全部卡片。收起状态按 `InstanceId` 记在 `EquipmentViewModel._libraryCollapsed`，`RefreshAll`（装备 / 移除 / 卸下等）后保持；从装备库移除该实例时清掉记录。
- **装备备注名**：`EquipmentInstance` 新增 `RemarkName` / `HasRemarkName` / `SetRemarkName(string?)`（去首尾空白，空串 / `null` 清除；最多 `MaxRemarkNameLength = 20` 字符，超长或含换行 / 控制字符抛 `ArgumentException`）、`DefaultDisplayName`（原名，不含备注）；`DisplayName` **优先返回备注名**，未设置时返回 `DefaultDisplayName`。因此装备库卡片名称、已装备槽位下拉文本与 ToolTip、状态栏提示、词缀编辑 / 词缀阶级弹窗标题、词缀总览分组标题（`BuildAffixListBuilder` 的 `{槽位} · {DisplayName}`，武器局部词缀匹配同样以该名为准）与计算明细的来源都优先显示备注名，并在 ToolTip / 弹窗标题里附「原名：…」提示。备注名在 `CreateCopy` / `CopyCraftFrom`（保存草稿）中保留；导出 / 导入快照的 `EquipmentItemSnapshot.RemarkName` 同步保存，导入时非法备注名忽略并给出警告。编辑入口在装备库卡片的「词缀 / 词缀阶级」按钮右侧新增「备注」按钮（`OpenRemarkDialogCommand`，展开 / 收起卡片均可点击），点击后弹出备注名弹窗（`IsRemarkDialogOpen` / `RemarkDialogTitle` / `RemarkDialogOriginalNameText` / `RemarkDialogInput` / `MaxRemarkLength` / `RemarkDialogErrorText` / `ShowClearRemarkDialog`，输入框 MaxLength 20、打开自动聚焦、回车保存、Esc / 取消关闭、「清除」直接恢复原名）；保存后走 `RefreshAll` 并保留各卡片展开 / 收起状态；设置了备注名的卡片在名称旁显示 `原：{原名}`（仅展开时）。收起卡片仍只显示备注名（无备注时为原名）与四个功能按钮。
- **装备词缀库接入（`EquipmentAffixDatabase` / `equipment_affixes.json`，38 类装备词缀库）**：每件装备实例（`EquipmentInstance`）固定为 **基础词缀 1 条（装备底子自带 `BaseAffix`，默认取该装备 `AffixSet.BaseAffixes[0]`，可 `SetBaseAffix` 更换为该池内其他基础词缀）+ 3 个前缀槽（`Prefixes` 长度恒 3）+ 3 个后缀槽（`Suffixes` 长度恒 3）**；`SetPrefix(i, affix, tierLabel?)` / `SetSuffix` / `ClearPrefix` / `ClearSuffix` / `SetPrefixTier` / `SetSuffixTier` 均校验词缀必须属于该装备自身词缀库（`AffixSet`）且类别匹配（前缀不能放后缀、不能跨装备类型词缀池、槽位下标 0~2），`EquipmentAffixChoice` 保存所选词缀族 `Affix` 与当前 T 阶 `Tier`；实例在装备库与已装备槽位间移动时词缀保留。装备词缀暂未折算为 `AffixLibrary` 词条（顶部「词缀库」页签仍只展示追忆词缀 + 通用词条库）。
- **词缀编辑弹窗**（`EquipmentView` 根外层 `Grid` 上 `Panel.ZIndex = 70` 的遮罩层，`EquipmentViewModel.IsAffixEditorOpen` / `AffixEditor` / `CloseAffixEditorCommand`；VM 在 `EquipmentAffixEditorViewModel.cs`）：
  - 触发：右侧点「+ 新增」（`Loadout.Add` 后立即 `OpenAffixEditor` 自动打开）或中间卡片点「词缀」。
  - **槽位视图**（`ShowSlotsPanel`）：顶部基础词缀条（当前文本 + T 阶徽标 +「更换基础词缀」），下方左右两列「前缀 N/3」「后缀 N/3」各 3 张槽位卡（`EquipmentAffixSlotEditorRowViewModel`：已填显示词缀文本与 **T 阶下拉框**（黑底白字复用 `EquipSlotComboBoxStyle`，`DisplayText` 如 `T1 · Lv.86`，切换即 `SetPrefixTier`/`SetSuffixTier`）+「更换」+「清空」；空槽显示提示 +「+ 添加前缀/后缀」）。
  - **词缀选择视图**（`IsPickerOpen`）：标题 `PickerTitle` +「返回槽位」；打造词缀显示词缀库筛选胶囊（全部 / 初阶 / 进阶 / 至臻，`LibraryFilters`）+ 搜索框（`OnAffixPickerSearchTextChanged` 经 `TextChanged` 调 `SetSearchQuery`，不绑定 Text，支持空格分隔多关键词匹配模板或各 T 阶文本，搜索词在本次编辑会话内保留避免重开不同步）；词缀卡显示词缀库标签与 T 阶数（`MetaText`），点「选择」写入目标槽位并返回槽位视图；**新选前缀 / 后缀默认使用 T1 词缀**（Core `EquipmentAffixDefinition.DefaultTier`：前缀 / 后缀取 `FindTier("1")`，无 T1 时回退 `BestTier`；基础词缀取唯一档；`EquipmentLoadout.SetPrefix` / `SetSuffix` 不传 `tierLabel` 时也用 `DefaultTier`）。选择卡片展示默认档位数值主行（`DefaultTierBadgeText` + `DefaultTierText` + `DefaultTierMetaText` 蓝框卡）+ 模板行 `TemplateLineText` + **全部 T 阶数值明细**（`TierLines`：`EquipmentAffixTierLineViewModel` 显示 `TierLabel`、`Lv` 与完整 `Text` 数值，默认 T1 行绿色高亮），不再只显示 `#` 模板或截断预览，卡片外层不再挂 ToolTip 以免遮挡数值。
- **传奇装备逐条词缀阶级与 roll 值**（装备库传奇卡「词缀阶级」或加入装备库后自动打开弹窗 `IsLegendaryAffixTierDialogOpen` / `LegendaryEntryTierRows`）：每条真实词缀除 T1 普通 / T0 侵蚀下拉框外，当前档位含波动区间时显示 **roll 值下拉框组**（复用 `EquipmentAffixRollFieldViewModel` 与 `EquipRollComboBoxStyle`，每个波动区间一项 `LabelText`（如 `19-27%`）+ 下拉框，`RollFields` / `HasRollFields`，白字深底）；默认满值（Max），选 roll 即时调用 `EquipmentInstance.SetLegendaryEntryRoll(entryIndex, rangeIndex, value)`（钳制并吸附到可选 roll 值列表）写回并刷新主文本 `Text`（`LegendaryAffixTier.TextForValues` 把 `(min-max)` 替换为所选 roll，兼容 `(3.0-4.0)` 小数与 `(-20--10)` 负区间）；切换 T1/T0 档位时该词条 roll 重置为新档位满值；带候选词缀池的占位词条按所选候选显示档位与 roll 下拉框（当前 47 行占位文本全部带候选），仅无候选的纯占位文本无 roll 下拉框。实例以 `_legendaryEntryRollValues` 与 `_legendaryEntryTiers` 平行存储，提供 `LegendaryEntryRollValuesAt` / `SetLegendaryEntryRollValues`，`CreateCopy` / `CopyCraftFrom` 深拷贝保留；`LegendaryAffixLines` 输出按 roll 渲染后的具体数值文本，装备库摘要 / ToolTip、计算页词缀列表与数值计算同步使用所选 roll；BD 导出导入通过 `EquipmentItemSnapshot.LegendaryEntryRolls` 持久化（导入先恢复档位再恢复 roll，旧文件无该字段默认满值）。
- **传奇装备占位文本候选词缀（全库 47 行占位文本，每行均带候选池）**：
  - **抓取**（`tools/fetch_tlidb_legendary_equipment.py`）：38 个装备类型页只给出卡片上的固定词缀与占位文本；对 24 件含占位文本的传奇装备再抓取各自详情页（如 `https://tlidb.com/cn/Pentagram_Astrolabe`，缓存在 `tools/.cache/equip/legendary_detail/<slug>.html`）。详情页底部橙色标题（`card-header` style 含 `#ffc130`）的候选卡片：普通卡片为 T1 候选池，标题以「已侵蚀」结尾的为 T0 候选池；两两配对后按卡片标题（占位文本）挂到对应占位 entry 的 `choices`（`[{ id, t1, t0 }, ...]`，`id` = `legendary.{装备 id}.{T1 modifierId}`，两档字段同固定词缀：`modifierId` / `template` / `text` / `ranges`）。同标题多组按出现顺序与占位行一一配对（如森罗行迹 3 行 `2 / 3 / 5` 条），组数少于占位行数时共享第一组（如幻造奇美拉 3 行共享 65 条、泛泛倾心 4 行共享 29 条、伪神之蜕 4 行共享 6 条）；悼神两池 `6` 与 `24` 条共享其中 6 条（同一 `id` 内容必须一致）。全库 24 件装备 / 47 行占位文本 / 35 组候选池 → 去重 **233 条候选传奇词缀**（466 个 modifierId，与固定词缀的 id / modifierId 互不重叠）。脚本 `validate_choice_affixes` 校验同 id 内容一致与 modifierId 不冲突，并在 JSON 顶层写入 `choiceAffixCount`。
  - **数据模型**：`LegendaryEquipmentEntry.ChoiceOptions` / `HasChoiceOptions`（占位行 `IsPlaceholder` 仍为 true，`Placeholder` 保留原文）；`LegendaryEquipmentDefinition.ChoiceAffixes` / `ChoiceAffixCount`（按占位行顺序去重，多行共享只算一次）；`LegendaryEquipmentDatabase.AllChoiceAffixes` / `ChoiceAffixCount`。候选词缀**不进入 `Affixes` / `AffixCount` / `PlaceholderCount`**（不参与缝合传奇词缀槽），但和固定词缀一起登记到 `FindAffix` / `FindAffixByModifierId` 查询表；`FromJson` 中相同 `id` 的候选词缀跨行 / 跨池复用同一 `LegendaryAffixDefinition` 实例，内容不一致抛 `InvalidDataException`；候选构造校验 `ItemId` 等于所属装备 id。
  - **词缀库**：`AffixCatalogBuilder.Build` 在固定传奇词缀（1437 条）之后追加全部候选（233 条，原下标 5343；删除 13 条通用占位词条后现为下标 5330，与 `AllChoiceAffixes` 同序）；候选条目标签 = `[传奇装备, 装备类型名, 装备名, 随机词缀, ...所属占位文本（多个去重）]`，`Category` = 「装备类型 · 装备名」，两档 `T0 侵蚀 / T1 普通`，效果取 T0；词缀库「传奇装备」来源合计 **1670 条**。
  - **实例与界面**：占位文本行默认可选候选（`EquipmentLoadout` 的 `_legendaryEntryChoices`，默认下标 0；纯占位行无候选时保持 `-1`）；`LegendaryEntryChoiceIndexAt` / `LegendaryEntryChoiceModifierIdAt`（返回 T1 modifierId）/ `SetLegendaryEntryChoice`（切候选后数值 roll 重置为该候选当前档位满值），占位行同样支持 T1/T0 切换与数值 roll 下拉框（`LegendaryAffixLines` 输出所选候选按档位与 roll 渲染后的文本，`BuildAffixList` 中作为「传奇词缀」而非「占位文本」列出）；复制 / `CopyCraftFrom` 深拷贝保留；BD 导出导入通过 `EquipmentItemSnapshot.LegendaryEntryChoiceIds`（存 T1 modifierId，导入顺序：档位 → 候选 → 数值 roll，旧文件无该字段默认第一个候选）。装备页逐条档位弹窗的候选下拉标签为「候选」（宽 300，ToolTip 显示候选全文；`LegendaryEntryTierRows`）；传奇卡片摘要显示「共 N 个词条位（固定词缀 X 条 · 候选词缀 Y 条）」与「固定词缀 X 条 · 候选词缀 Y 条 · T1 / T0 可选」；装备库 / 词缀库计数自动包含候选。独行者之靴的 `<你拥有随机 20 级精密增伤光环>` 4 种精密光环（`56440311/21/31/41`）是其中一组候选，行为与其它候选一致。
- **装备图标**：`EquipmentBaseDefinition.IconFileName` / `LegendaryEquipmentDefinition.IconFileName` / `VoraxLimbDefinition.IconFileName` 由 `IconFileNaming.ToPngFileName(IconUrl)` 推导；`AssetImages.EquipmentBaseIcon` / `LegendaryEquipmentIcon` / `VoraxLimbIcon` / `EquipmentIcon(instance)` 从 `Assets/Equipment/Bases|Legendary|Vorax` 加载并缓存。所有图标保留原始宽高比，界面以 `Stretch="Uniform"` 等比缩放，不拉伸；全部 627 条基底、338 条传奇、10 条渴瘾肢体数据的 iconUrl 均已下载覆盖，见 `EquipmentIconMetadataTests`。
- **界面文案收敛约定**：面向火炬之光玩家，不把编年史抓取来源、设计规则、操作教程以长段文字铺在页面上；这类内容保留在 Core、README / AGENTS 与 tooltip。只保留装备名 / 词缀 / 数值 / 品质 / 状态 / 按钮等玩家选择与识别所需信息。
- 所有按钮 / 下拉项均为深底浅字（不出现黑底黑字）；Core 规则测试见 `EquipmentLoadoutTests`（含 3 项实例词缀槽位测试）。
- **装备词缀不冲突（用户口径，必须遵守）**：「词条不冲突，基础 / 固有 / 前缀 / 后缀 / 序列互不影响」——`EquipmentInstance.FindAffixOccupiedSlotLabel` / `IsAffixSelectedElsewhere` / `ValidateCraftLimits` 只在**同一 `EquipmentAffixCategory` 内**做同词缀去重（如两个前缀槽、两个基础词条槽），跨类别（基础词条 / 前缀 / 后缀 / 基底固有词条 / 高塔序列词缀）永不互相禁用或标「已选于…」；仅渴瘾装备「缝合传奇」来源词缀保留专有规则（同一条传奇词缀不论 T1/T0、前缀或后缀只可选一次）。此规则只针对装备打造页，追忆页 2 条固有之间 / 2 条随机之间各自同类型互斥、固有与随机互不影响（第 8.3 节）是独立游戏规则，不在此列。

### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（25 张 256px PNG）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132、传奇机制 42、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 保留安装位置 / 换物品清空词缀、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismCalibration.RollOptions(pool, random, count = 3, excludeId?)`：按权重无放回抽 3 个不同词缀；池内不足时回退整池。
- **校准与养成规则（UI 模拟，不扣材料库存）**：第 1 孔位范围（池 7，棱镜校尺-稀有，棱镜水平仪 I）、第 2 孔位稀有附加（池 132，棱镜校尺-稀有，水平仪 II）、第 3 孔位传奇机制（池 42，棱镜校尺-传奇，水平仪 III）。每次校准生成 3 个备选（`PrismCalibration.OptionCount`），点击一个写入；每次打开校准时可用水平仪刷新 1 次（`_calibrationRerollUsed`）；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials`。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中时无视前置；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)`；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：若某已加点天赋板在新规则下不合法则 `ResetSlot` 并提示；范围覆盖层 `PrismOverlays`、宿主节点以已安装棱镜的图标覆盖（`TalentNodeViewModel.PrismHostIcon` / `ShowsPrismIcon`，图标缺失时退回「镜」标记，同时隐藏原节点圆盘 / 图标 / 点数角标）、逆像映射目标「映」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：24 件棱镜 / 1 件逆像选择列表、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、校准 3 选 1 / 刷新 1 次 / 取消、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（数据库计数、形状锚点、物品 / 特殊核心映射、词缀池结构、校准、装载、范围上下文、额外加点、无视前置、逆像映射目标、状态通知）；契灵 / 命运测试见 `PactSpiritTests.cs` / `DestinyTests.cs`；合计 894 项测试。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；顶部「词缀库」页未收录棱镜 / 逆像词缀；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。

### 7.10 契灵 / 命运（契灵页）

- **数据来源 / 文件**：
  - `tools/fetch_tlidb_pactspirits.py` 从 [tlidb.com/cn/Pactspirit](https://tlidb.com/cn/Pactspirit) 列表页与 114 个战斗契灵详情页生成 `Core/Data/pactspirits.json`（内嵌资源 `TorchlightBuild.Core.Data.pactspirits.json`）、`App/Assets/Pactspirits/*.png` 与 `App/Assets/ContractNodes/*.png`。共 183 条 = 战斗 114（攻击 39 / 法术 18 / 召唤 15 / 生存 15 / 持续 12 / 火冰电腐蚀 / 灵药各 3）+ 掉落 69；稀有度各 61。战斗契灵详情页解析出 16 个契约盘节点（10 个增益：内环 6 / 中环 3 / 外环 1；1 个未定宿命槽位；5 个未定宿命解锁的命运槽位），节点图标 166 张（64×64）。掉落契灵只做数据录入，2 条未命名掉落契灵保留原页面缺名状态，2 个 CDN 403 图标使用占位。
  - `tools/fetch_tlidb_destinies.py` 从 [tlidb.com/cn/Destiny](https://tlidb.com/cn/Destiny) 并参考帮助手册 `Destiny_Type` / `Undetermined_Fate` 生成 `Core/Data/destinies.json` 与 `App/Assets/Destinies/*.png`。共 193 条 = 小型宿命 51 / 中型宿命 42 / 天命 46 / 双生天命 53 / 未定宿命 1；每个条目保留类别、效果行、安装 / 移除说明和图标。
  - 参考帮助手册：`Pactspirit`、`Drop_Pactspirit`、`Regular_Pactspirit_Setting`、`Destiny_Type`、`Undetermined_Fate`；SS7 官方说明：可同时结契 3 个掉落契灵 + 3 个战斗契灵；命运可替换已加点天赋点原本效果。
- **Core 模型（`Core/PactSpirits/`）**：
  - `PactSpiritDefinition` / `PactSpiritDatabase`：183 条、战斗 114、掉落 69，字段含类型、稀有度、图标、概述、`enhancementName` / `enhancementModifiers`、`ascensionRewards`、tlidb 来源、`enhancementId/level`、`ContractNodes` 及派生 `GainNodes` / `InnerNodes` / `MiddleNodes` / `OuterNode` / `FateSlots` / `UndeterminedFateSlot`；不再保留点数或契约点字段。
  - `PactContractNodeDefinition` / `PactContractNodeKind`：节点序号、等级、类型（Inner / Middle / Outer / FateSlot / UndeterminedFateSlot）、环名、名称、效果行、图标、dataId 与搜索文本；提供 `IsInnerNode` / `IsMiddleNode` / `IsOuterNode`。
  - `PactSpiritSlot` / `PactSpiritLoadout`：最多 3 个战斗槽位；槽位持有 `PactSpirit`、`NodeDestinies`（键为增益节点 Index；小型→内环、中型→中环，外环不可存）、`UndeterminedFate` 与固定 5 个 `ExtraFateSlots`；`ExtraMediumFateCount` / `ExtraFateSlotTotalCount` 用于界面计数。`SetBattle` 更换 / 清空契灵会清除该槽位全部命运。安装 / 移除方法：`InstallNodeDestiny` / `RemoveNodeDestiny` / `InstallUndeterminedFate` / `RemoveUndeterminedFate` / `InstallExtraDestiny` / `RemoveExtraDestiny` / `ClearDestinies`。`InstallUndeterminedFate` 只接收槽位与命运，不再接收数量；安装后固定得到 5 个额外槽位。
  - `DestinyDefinition` / `DestinyDatabase` / `DestinyCategory` / `DestinySlotGroup` / `DestinyRules`：小型资格 9、中型资格 4（天命与双生天命按中型计入）；`MaxExtraFateSlots = 5`、`MaxExtraMediumFates = 3`；未定宿命每战斗槽位 1（共 3）。小型命运只能进内环，中型命运（含天命 / 双生天命）只能进中环；外环永久生效不可替换。未定扩展槽位可装小型或中型，其中每个契灵最多 3 个中型；这些槽位不占小型 / 中型资格。双生天命在节点与扩展槽位中的总计数 ≥ 2 才激活。
- **规则（必须保持）**：
  - 选择战斗契灵后自动点亮其专属契约盘的 10 个增益节点；不维护点数预算，不提供手工节点名称 / 效果编辑。
  - 小型命运只能替换内环节点；中型命运（含天命 / 双生天命）只能替换中环节点；外环节点永久生效，不能被命运替换。
  - 安装命运只替换所安装内环 / 中环节点的效果；该契灵的外环节点、其它节点、基础属性（进攻强化 / 升阶奖励）与背景效果全部保留。卸载命运后该节点恢复原效果。
  - 安装资格：小型 9、中型 4；天命 / 双生天命计入中型资格；未定宿命槽位与扩展槽位不占小型 / 中型资格。替换节点上已有命运时先扣除旧命运资格，再检查新命运资格（替换同资格命运净数量不变）。
  - 每个战斗契灵 1 个未定宿命槽位（共 3 个），只能安装未定宿命；安装后固定预留 5 个额外命运槽位（界面在安装前也显示 5 个未解锁占位）。5 个槽位中最多 3 个可安装中型命运（含天命 / 双生天命），其余可安装小型命运；不再让用户选择数量或槽位类型。
  - 移除未定宿命会同时移除其 5 个扩展槽位上的全部命运；节点弹窗必须提示。
  - 双生天命需同时安装 2 个相同条目才激活，计数包含内环 / 中环节点与额外槽位；不足 2 个时界面显示「未激活」。
  - 安装 / 移除 / 更换契灵、命运后，卡片节点图标与副标签、顶部汇总、资格计数、增益下拉摘要与当前明细必须同步刷新；更换 / 清空战斗契灵会清除该槽位全部命运。
  - 增益明细区域默认收起（`IsGainDetailsExpanded = false`），下拉框本身始终占用一行；页脚规则与数据来源默认收起。这样在默认窗口/未最大化时顶部汇总、增益下拉与三张卡片仍然可见，无需为了查看增益类别或窗口内容而先最大化。
- **布局选择（必须保持）**：
  - 用户已明确：无需复刻游戏内三叶连线画布，解锁顺序也不影响本模拟器（默认点亮全部节点）。因此采用**三列等宽对称卡片**，每张卡片代表一个战斗契灵槽位，内部按「外环 / 中环 / 内环」分组并用固定 3 列排布内环节点（2 列×3 行数据顺序重排为 3 列×2 行，同一列上下为同类型节点）。
  - 每个契灵的未定宿命区位于其卡片内部（对应的「大框」）：未定宿命槽位 + 5 个固定扩展槽位，安装前显示未解锁占位。不要重新引入 Canvas、几何坐标、白色连线或 120° 旋转布局。
  - 卡片必须等宽、顶部对齐、内部留白一致，不互相挤压；所有节点按钮保持原来的圆形图标与 `Uniform` 图片比例。
- **UI（`Views/PactSpiritView.xaml` / `PactSpiritViewModel`）**：
  - 子页签只剩「契约板」「掉落契灵」。战斗契灵与命运已整合进契约板页，不再有独立「战斗契灵」「命运」页面，也不再保留「当前槽位」侧栏。
  - 顶部汇总卡显示切换说明、全局安装资格与汇总；下方三列卡片：头部为契灵头像 / 槽位 / 名称 / 稀有度类型 / 已安装命运数与「更换契灵」「清空」；空槽位显示「选择战斗契灵」大按钮。
  - 已选卡片：外环区（1 个，永久生效）、中环区（3 个，可替换中型天命）、内环区（6 个，可替换小型天命，3 列 × 2 行按同列配对）、未定宿命区（未定宿命槽位 + 槽位 1~5）。节点按钮直接显示真实图标；被命运替换时显示命运图标，下方副标签显示「对应命运名称」；未定宿命未安装时 5 个扩展槽位显示锁形占位与「未解锁」。
  - 节点弹窗：外环只显示效果与永久生效提示；内环节点显示「安装 / 更换小型命运」，中环节点显示「安装 / 更换中型命运」；已安装命运显示可移除；未定宿命槽位显示未定宿命图标 / 名称 / 效果与安装 / 移除按钮。未定宿命扩展槽位弹窗显示「安装命运 / 更换命运」，并提示额外槽位不占资格、最多 3 个中型。
  - 命运选择弹窗按目标动态筛选：内环节点只显示小型命运（全部 51 / 小型 51）；中环节点只显示中型范围（全部 141 = 中型 42 + 天命 46 + 双生天命 53）；额外槽位显示全部 192 条可安装命运（未定宿命通过槽位安装）。弹窗标题/提示说明当前替换类型；安装失败（如资格已满、额外槽位中型已满）在弹窗内显示原因。
  - 战斗契灵弹窗：名称 / 类型与稀有度多选标签 / 卡片列表 / 详情 + 「装备到此槽位」。类型与稀有度各一行独立标签，同组与跨组均支持多选、多个标签与搜索框关键词取交集；「全部」清空该组选择。掉落契灵页签稀有度标签也支持多选。图片、图标与文字保持原比例 / 完整可见，**搜索框与筛选标签必须分行布局，禁止使用 Margin 偏移把标签压到搜索框上**（2026-12-27 已修复一次该问题）。
  - 搜索框（战斗 / 命运 / 掉落）直接双向绑定 VM 的 Query，不再使用 code-behind 的 TextChanged 事件；打开新目标命运弹窗时清空 Query 并重建该目标的筛选胶囊。
  - 列表任意条目必须支持鼠标点击切换选中并刷新详情；`PactCatalogRowStyle` 的 `ListBoxItem` 必须保持 `Focusable=True`（只关闭 `FocusVisualStyle`），若设为 `False`，WPF 会把鼠标点击吞掉，表现为只能保留默认第一项（2026-12-27 已修复）。
  - 顶部汇总卡片的「已生效增益」区：一个 `ComboBox` 选择 **契灵增益 / 契约盘节点 / 命运增益**（选项显示当前摘要），右侧「展开明细 / 收起明细」按钮控制当前类的列表区域；列表使用 `PactGainGroupTemplate`，固定高度约 150 DIP 内滚动。默认收起明细以压缩页面高度。三类列表内容：**契灵增益**=基础 + 外环（「基础 + 外环永久生效」）、**契约盘节点**=内环 / 中环（被替换节点仍列原效果但标「已被「…」替换」并灰显）、**命运增益**=全部已安装命运（双生未激活标「未激活」；额外槽位 / 未定宿命标「生效（不占资格）」）。页面底部「规则与数据来源」按钮默认收起规则文本与来源。
  - 新增/调整样式：`PactGainComboBoxStyle` / `PactGainComboItemStyle` 为深蓝金边下拉框（显示 `SelectedItem.DisplayText`，下拉项带 Title + Summary）；`PactGainCategoryOptionViewModel` 保存三类选项及各自主摘要。
  - 图片：契灵原图 232×384 → 落地 116×192，命运原图 256×256 → 落地 128×128，节点图标 64×64；界面 `Image` 全部 `Uniform`；脚本不再强制正方形 resize。
- **测试**：`PactSpiritTests.cs`（183 / 114 / 69、类型 / 稀有度计数、已知条目与节点、三条战斗槽、全部战斗契灵 16 个真实节点 / 166 图标、内环 6 / 中环 3 / 外环 1 分组、掉落契灵无契约盘）；`DestinyTests.cs`（193 / 51 / 42 / 46 / 53 / 1、已知条目、小型→内环 / 中型→中环 / 外环不可替换、空槽与掉落契灵校验、小型 9 / 中型 4（含天命、双生天命）上限与已满替换、双生天命全局激活、未定宿命固定 5 槽位 / 中环外环不可装 / 扩展槽位最多 3 个中型且不占资格 / 小型可占满 5 槽 / 移除连带清除、更换 / 清空契灵清除命运）；`DivinitySlateTests.cs`（6 类 × 6 形状、930 条非传奇天赋与 135 条神格生效上限、27 条新神核心、190 核心 / 141 条上限、新神 36 条只进核心槽、7 传奇效果 / 图标 / 上限 / 形状、3 冥王、24 格棋盘与旋转 / 越界 / 重叠 / 移除）；合计 894 项。
- **接入现状**：已生效的契灵基础 / 强化 / 升华 / 外环 / 契约盘节点经计算页「契灵」来源、命运经「宿命」来源进入词缀列表（文本解析链路参与计算）；尚未折算为 `AffixLibrary` 可聚合词条；徽章 / 技能升级等尚未实现。

### 7.11 神格石板与冥王神格（神格页）

- **数据来源**：`tools/fetch_tlidb_divinity_slates.py` 从 tlidb `Divinity_Slate`（`ManualRule` / `烙印神格石板` / `Item#36` / `非传奇神格石板#1236` / `传奇神格石板#163` / `传奇装备#7`）、6 个非传奇类型详情页、7 个传奇石板详情页抓取；读取现有 `talents.json` 的核心 requiredPoints、`ethereal_prism.json` 特殊核心名；产出 `Core/Data/divinity_slates.json` + `App/Assets/DivinitySlates/*.png`。本轮按用户确认把 tlidb 非传奇面板中 27 条「中型天赋」（group 新神）改归核心专属：非传奇面板 930 条（不含新神）、核心 190 条（9 条新神核心 + 27 条改归，共 36 条新神核心）、`extraTalents` 27 条（皆 core）；总池 930 + 190 + 116 = 1236 不变。`coreLevel`：12 → 一级 18、24 → 二级 114、22 条棱镜特殊核心按二级（二级共 136）、新神 36 条 null。
- **规则（必须保持）**：
  - 基础：神格石板在【天赋-新神的造像】中装备；放棋盘黑格生效，占格由形状决定，必须完整在棋盘内且不重叠。非传奇全域 / 魔方大量掉落，传奇（除蛾火燎原之刻）仅魔方掉落，冥王仅守夜掉落。
  - 非传奇：6 类，每类 6 种四格形状 `L1..Z2`；天赋池六类合计小 395 / 中 285 / 传奇中型 250，共 930；135 条传奇中型带 Cap 1。新神 27 条**不属于**非传奇池，任何小型 / 中型 / 传奇中型槽都不能出现新神天赋。
  - 传奇：7 种，`EffectCap` 3 / 3 / 3 / 未标 / 1 / 未标 / 1；形状：星星蛾火 1 格、群星辉陨 2 格直线、神性一角 3 格折角、**寰空神隙 6 格直线**、神之谱系 7 格、众星归所 8 格、蛾火燎原之刻 1 格；核心只出现在「神之谱系」。
  - 槽位（`DivinitySlateAffixRules`）：非传奇 5 槽（按六神池）；群星辉陨 4（小 / 小 / 小或中 / 中）；神性一角 2（传奇中型）；神之谱系 4（小或中 / 小或中 / 中或一级核心 / 二级核心）；冥王 3（冥王天赋点）；**星星蛾火 1 个复制方向槽**（上 / 下 / 左 / 右）；**寰空神隙 1 个复制方向槽**（左 / 右，`CopyDirectionOptions` 限制）；**蛾火燎原之刻 / 众星归所 0 个手动槽**。
  - 新神核心（36 条）只能在神之谱系一级 / 二级核心槽：非核心槽拒绝 core；一级槽允许 CoreLevel 1 与 null，二级槽允许 CoreLevel 2 与 null。
  - 冥王：审判 / 侵染 / 放逐 3 种直接上棋盘；每名角色 1 枚，3 个可编辑孔位（116 条）；审判固定占 (1,1)/(1,4)/(4,1)/(4,4) 四个标记位置中的三个，默认缺左下，点击石板可切换缺格；侵染 3 格直线、放逐 3 格斜线，可旋转。
  - 复制规则（`DivinityCopyResolver`）：星星蛾火按选中方向复制相邻石板最后一条已选天赋；蛾火燎原自动复制所有相邻（8 向）石板的最后一条已选天赋；寰空神隙按选中左 / 右方向复制该侧相邻石板的中型 / 传奇中型 / 至臻冥王（无方向不复制）；众星归所复制相邻石板的中型天赋（不含传奇中型）。核心天赋不可复制（星星 / 蛾火最后一条若是核心则本次不复制；寰空 / 众星按种类过滤时排除 core）。复制出的词条仍按跨棋盘 Cap 计数：额度已满时保留复制条目（`IsCopied=true`）但 `IsEffective=false`，原因「神格生效上限为 N（已复制，但效果无效）」。当前基于各石板手动已选词条结算，不做二次递归复制。
  - 棋盘：`DivinityBoardLayout` 6×6 去四角，行 2 / 4 / 6 / 6 / 4 / 2（24 格）。
- **Core 模型（`Core/Divinities/`）**：
  - `DivinitySlateDatabase`：`Rules` / `Shapes`（6）/ `NonLegendaryTypes`（6）/ `NonLegendaryTalents`（930）/ `ExtraTalents`（27，皆 core）/ `CoreTalents`（190）/ `LegendarySlates`（7）/ `NetherKingTypes`（3）/ `NetherKingAffixCount`（116）/ 计数；`ExtraTalents` 通过 `BuildTalent(dto, Core)` 构建。
  - `DivinitySlateTalentDefinition`：`Kind` / `Text`（保留换行）/ `Cap` / `CoreLevel` / board / group / category / `IsExtra`；`DivinityLegendarySlateDefinition`：效果、图标、`Shape`、`EffectCap`、flavor。
  - `DivinitySlateShape` / `DivinitySlateShapeRotations` / `DivinityBoardLayout` / `DivinitySlateBoard`（`TryPlace`、`TryReplaceShape`、`CanMove`、`TryMove`、移除 / 清空 / 占用查询）；`DivinitySlateShape.RotationDegrees` 从 `_r1/_r2/_r3` 返回 90 / 180 / 270，供选择区预览图旋转。
  - `DivinityNetherSlateShapes`（审判标记位置 / 四选三 / 固定锚点 (1,1) / 默认缺左下；侵染 / 放逐图标旋转）。
  - `DivinitySlateAffixRules`（5 / 4 / 2 / 4 / 3 / 1 四向复制槽 / 1 左右复制槽 / 0 手动槽）。
  - `DivinityCopyDirection`（Up / Down / Left / Right，稳定 id 与文本；寰空神隙用 `LeftRight` 与 `SpaceRiftEffectText`）；`DivinityAffixReference`（词条 / 核心 / 冥王 / 方向统一引用）；`DivinityCopyResolver`（输入棋盘 + 各石板引用列表，返回手动 / 复制 / 是否生效 / 来源）。
  - `NetherKingDivinity*` 保留；词缀 `Cap` 从文本解析（7 条）。
- **UI**：
  - `DivinitySlatesViewModel` + `DivinitySlatesView` 是唯一入口；`DivinityHubViewModel` / `DivinityLibraryViewModel` / 旧 `DivinityViewModel` 与其 View 已删除，底层数据 / 词缀来源保留。
  - 左 528 × 528 棋盘 + 状态；右侧顶部新增「已装备词条」ComboBox（全部 / 非传奇 / 传奇 / 冥王）与「展开明细 / 收起明细」按钮。展开面板**替换右侧选择区**（不增加页面高度），显示提示与本轮所有已装备石板分组：标题 / 图标 / 形状、手动词条（含复制方向槽）与复制词条、来源、Cap 与无效状态；所有棋盘 / 词条 / 审判位置变化都会刷新。
  - 操作弹窗：原效果 / 描述、生效上限；本轮新增「已选词条」列表（含复制方向槽、手动词条、复制结果与「已复制但无效（上限 N）」）；有手动槽显示编辑，审判显示缺格按钮，复制类 0 槽只移除。
  - 词条编辑弹窗：候选按规则过滤；星星蛾火只有 4 个方向候选；搜索 / 清空 / 上限拦截；候选来自 930 非传奇、190 核心、116 冥王。
  - 新神 36 条只在核心候选池出现（神之谱系第 3 / 4 槽）；非传奇 / 传奇中型候选不再出现新神条目。
  - 复制结算当前不写 `BuildState` / 计算页；`NetherKingDivinityLoadout` 未与棋盘同步；冥王每名角色 1 枚。
- **测试**：`DivinitySlateTests.cs` 覆盖：6 类 / 6 形状 / 930 非传奇（395 / 285 / 250）/ Extra 27 core / 190 核心（新神 36、141 cap1、49 null、18/136/36 层级）、新神非核心槽拒绝、传奇效果 / 上限 / 形状、规则文本、24 格布局、放置 / 移除 / 大形状、冥王标记 / 缺左下 / 侵染两向 / 放逐两向 / 上限 7、槽位规则（含星星蛾火 1 方向、蛾火燎原等 0 槽、新神只进核心）、`TryReplaceShape`、形状选项预览角度（0 / 90 / 180 / 270 与 `_r1/_r2/_r3`）；新增复制结算测试（星星蛾火按方向 / 无方向；蛾火燎原全相邻 + 核心不可复制 + cap1 传奇中型复制无效；寰空神隙按选中左 / 右方向过滤 + 核心排除 + cap1 无效）；合计 894 项测试。

### 7.12 药香师｜赛琪特性数值与计算规则（计算页）

> 数值来源：[tlidb.com/cn/Licorice_Note](https://tlidb.com/cn/Licorice_Note)（已内嵌于 `Data/heroes.json` 的 1~5 级文本）；规则以用户确认为准。实现见 `Core/Heroes/SageTraitRules.cs`（`SageTraitSnapshot` / `SageTraitCalculator.CalculateFromSnapshot` / `BuildContributions`）、`Core/Calculation/HeroTraitEffects.cs`、`Core/Calculation/SurvivalValueCalculator.cs`、`App/ViewModels/SageTraitPanelViewModel.cs`、`App/Views/CalculatorView.xaml`；测试见 `SageTraitRulesTests.cs`、`SageTraitCalculationTests.cs`。

- **生效前置**：基础特性「甘草前调」（`1800001`）需技能页**第 2 主动技能栏位**（行号 1）配置带「灵药」标签的主动技能，否则该特性与全部药香药材不生效；
- **药材互斥**：伤害药材（锐叶草 / 双棘花 / 弥散孢子）、防御药材（韧苔 / 幽灵花蕊 / 变色藤）、辛味通窍盐功能药材（荚果壳 / 剑兰叶片 / 风滚草种籽）、复调甘草酊特殊药材（妖精的眼泪 / 雷龙的鳞片 / 石像鬼的犄角）**各选一项、同类互斥**；`SageTraitLoadout` 以四个单值枚举强制互斥；
- **灵药技能效果加成分流**：
  - 加成来源：甘草前调 Lv.5「人造月亮」+12%、野心家香氛 Lv.1~5 +18%~+30%（**一般视为常驻**）、不凋花蜜露（最大生命 / 最大魔力加成的 100%~180%，上限 +30%~+70%）、其他来源手动补充；
  - **受加成**：甘草前调的伤害药材与防御药材效果；
  - **不受加成**：辛味通窍盐功能药材的充能进度、复调甘草酊及其三种特殊药材效果；
- **辛味通窍盐**（`1800011`，45 级）：随机预备间隔 8/7/6/5/4 秒，激发 / 诅咒技能加成 200%~320%（上限分别 +40%~+160% / +30%~+110%）；**仅作用于该特性随机预备的那一个技能**，安装多个带「激发 / 诅咒」标签技能时同一时间仅 1 个受加成；
- **60 级互斥**：「长生不老药」（`1800021`）与「野心家香氛」（`1800022`）互斥，由 `HeroTraitSelection` 同需求等级组互斥保证；
- **接入核心计算**（`SageTraitSnapshot` 随 `HeroTraitSnapshot.Capture` 采集，由 `HeroTraitEffectBuilder` 合并进 `HeroTraitEffects`，与 UI 面板共用 `SageTraitCalculator.CalculateCore` 同一套数值）：
  - **核心输出 / 额外伤害加成**：甘草前调 · 锐叶草（暴击时额外伤害，受灵药技能效果加成）、弥散孢子（敌人额外受到的伤害，按单层计；受灵药技能效果加成）、长生不老药（按临时生命 / 魔力每 5% 一档折算，有上限）、复调甘草酊 · 妖精的眼泪（按最大护盾每 400 折算，有上限；不受灵药技能效果影响）、雷龙的鳞片（Lv.2 起额外增伤；不受灵药技能效果影响）；
  - **生存 - 减伤 / 生存值**：甘草前调 · 韧苔（按「存在任意召唤物」勾选开关生效，计算值受灵药技能效果加成且封顶 -60%，经 `HeroTraitEffects.DamageReduction` 同时进入「减伤」行与 `SurvivalValueCalculator` 的通用承伤乘区）；
  - **机制型不折算进静态行**：双棘花（收割两次概率）、幽灵花蕊 / 变色藤（承伤转化）、辛味通窍盐（随机预备技能）、石像鬼的犄角（格挡几率与反噬）、野心家香氛 / 不凋花蜜露（仅作为灵药技能效果加成来源参与药材数值缩放）；
  - 面板提供「存在召唤物」「临时生命 / 魔力 %」「最大护盾」三项派生输入与「已计入计算」摘要，改动即触发计算页刷新。
- **追忆复苏**：追忆复苏词条实际绑定已装备英雄追忆，不属于可直接获得的属性；基础特性槽位规则适用于所有英雄（见第 8 节）。

### 7.13 圣枪｜卡里诺「荣光游侠」（枪1）特性数值与计算规则（计算页）

> 数据来源：[tlidb.com/cn/Ranger_of_Glory](https://tlidb.com/cn/Ranger_of_Glory)、[Magic_Shot](https://tlidb.com/cn/Magic_Shot)、[Special_Ammo](https://tlidb.com/tw/Special_Ammo)；规则以用户确认为准。实现见 `Core/Heroes/RangerOfGloryTraitCalculator.cs`、`Core/Calculation/RangerOfGloryCalculator.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`；测试见 `RangerOfGloryTraitTests.cs`、`HeroTraitParsingTests.cs`。

- **基础特性「荣光游侠」（600001）**：投射物技能消耗弹药；每次消耗弹药额外 +35/42/49/56/63% 投射物伤害；+6 初始弹匣容量（用户确认基础为 0，实际总容量 **6 发**）；基础装填 0.6 秒；装填过程中无法使用投射物技能；攻击速度或施法速度加成的最大值的 150% 作用于装填速度；装填过程中 +45% 移动速度；总是尝试自动装填，装填可以打断。Lv.5 人造月亮：+20% 几率装填特殊弹药、+20% 魔术射击持续时间。
- **45 级「弹药专家」（600011）**：+2 特殊弹药槽位；+30% 几率装填特殊弹药；消耗特殊弹药时额外 +15/23/31/39/47% 该次投射物技能伤害；消耗特殊弹药时 50% 几率获得魔术射击，持续 4 秒，间隔 8 秒。
- **魔术射击**：期间每次使用 / 触发投射物技能消耗 3 枚弹药（枪1 的 60 级「倾泻」改为消耗弹匣全部弹药）；每颗弹药装填间隔为 1 帧 = 1/30 秒（用户 2027-01-02 纠正口径）；若消耗多枚特殊弹药，每枚分别获得对应辅助技能效果（须能辅助当前技能）与「消耗特殊弹药时」的特性加成。特殊弹药辅助按期望覆盖率纳入有效辅助体系参与计算。
- **60 级二选一**：倾泻（600021，魔术射击期间消耗全部弹匣；每消耗一枚特殊弹药额外 +5/8/11/14/17% 伤害）；裂风扳机（600022，攻击 / 施法速度增加或减少的 15/19/23/27/31% 作用于特殊弹药装填几率；特殊弹药按槽位顺序装填）。
- **75 级二选一**：永不停歇（600031，魔术射击期间每消耗一枚特殊弹药延长 0.04/0.05/0.06/0.08/0.1 秒）；有备无患（600032，+1 特殊弹药槽位，该槽位允许安装投射物专属华贵 / 崇高辅助；消耗特殊弹药时额外 +15/20/25/30/35% 该次投射物技能伤害）。
- **专属追忆复苏「皇家军火库」（500202800）**：每激活一个华贵辅助 +50% 投射物速度（上限 +150%）；每激活一个崇高辅助额外 +10% 投射物伤害（上限 +30%）。统计范围为**全部技能栏已装配**的华贵 / 崇高辅助（主动 + 被动全部辅助槽；用户确认原则上是全部）；只对投射物技能生效。
- **量化模型**：
  - 基础/特性最终 DPS = 本体基础秒伤 × 弹药基础额外伤害 ×（特殊弹药 45/75 额外伤害 × 60 倾泻额外伤害）× 皇家军火库额外伤害 × 有效射击覆盖率；非投射物技能不生成专项行。
  - 特殊弹药装填几率 = 45 级 30% + 基础 Lv.5 人造月亮 20% + 裂风扳机（攻击 / 施法速度加成 × 15~31%），按每枚弹药独立概率、上限 100%。
  - 装填时间 = 0.6 ÷（1 + 所选技能速度加成 × 150%）；每次装填 1 颗弹药，每颗装填间隔 = 装填时间 ÷ 6。普通射击装填间隔 ≤ 攻击间隔（魔术射击按每发 3 枚 × 1/30 秒 ≤ 攻击间隔）时可一直持续攻击；否则弹匣打空后须等按「每颗装填间隔 × 6」装满整匣才能继续攻击。有效射击覆盖率 = 可射击时间 ÷（可射击时间 + 整匣装填等待时间）。
  - 魔术射击期望覆盖率：消耗特殊弹药 50% 触发、间隔 8 秒、基础持续 4 秒（Lv.5 人造月亮 +20%）；永不停歇按每枚特殊弹药延长；若有效持续时间 ≥ 8 秒或延长速率 ≥ 1 秒/秒则按 100% 覆盖，否则按 `有效持续时间 ÷ (8 + 期望等待)` 估算。当前为期望模型，不模拟逐次触发时间轴。
  - 45 与 75 的特殊弹药额外伤害来自两个不同特性，分别叠乘；同一特性内每枚特殊弹药也分别叠乘（用户确认）。倾泻按魔术射击期间每枚特殊弹药分别叠乘。
  - 有效射击覆盖率 =（1 − 魔术射击覆盖率）× 普通射击可射击比例 + 魔术射击覆盖率；每发特殊弹药期望按普通 / 魔术射击的射击次数加权。
  - 计算页输出：`枪1·最终秒伤`、`枪1·特性倍率`、`特殊弹药装填几率`、`魔术射击覆盖率`、`装填时间`、`有效射击覆盖率`、`每发特殊弹药期望`、`追忆复苏·皇家军火库`；主行在枪1投射物技能生效时标为「基础秒伤」。
  - **特殊弹药辅助期望模型**（`RangerSpecialAmmoModel`）：仅当已配置辅助且槽位在特性解锁范围内时参与顺序装填循环（槽位 0 → 1 → 2 循环）；每枚特殊弹药命中某槽的概率 = 特殊弹药装填几率 ÷ 参与循环槽数，且须 `SkillSupportRules.CanSupport(所选技能, 槽位辅助)` 才生效；每次攻击的期望生效次数 = 该概率 ×（普通射击 1 枚 / 魔术射击 3 枚 / 倾泻整匣 6 枚，按普通与魔术射击时间占比加权）。`ToEffectiveSupports()` 将覆盖 >1 的条目拆为若干覆盖率 1 的条目加一个小数条目，使额外乘区按每枚叠乘、普通增伤按覆盖率线性累加，徽标显示「特殊弹药」。
- **已知边界**：魔术射击与特殊弹药辅助采用期望覆盖率而非逐次时间轴；未模拟装填被打断 / 手动装填操作；弹匣内具体排列按每枚独立概率与槽位顺序规则折算期望。

### 7.14 圣枪｜卡里诺「至暗掠影」（枪2）特性数值与计算规则（2026-12-28）

> 数据来源：[tlidb.com/cn/Lethal_Flash](https://tlidb.com/cn/Lethal_Flash)、[Deflection](https://tlidb.com/cn/Deflection)、[Fortitude](https://tlidb.com/tw/Fortitude) 与 2026-12-28 用户确认。实现见 `Core/Heroes/LethalFlashTraitCalculator.cs`、`Core/Calculation/LethalFlashCalculator.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`；配置项「角色状态」见 `BuildState.DeflectionStacks` / `FortitudeStacks`、`ConfigViewModel`、`ConfigView.xaml`；测试见 `LethalFlashTraitTests.cs`、`HeroTraitParsingTests.cs`。

- **基础特性「至暗掠影」（610001）**：投射物技能消耗弹药；+12 初始弹匣容量（用户确认总容量 **12 发**）；总是自动装填，装填 0.6 秒 / 每次 2 发；装填过程中可释放投射物技能但会打断装填；消耗弹药时额外 +50/57/65/73/82% 伤害；+2 投射物数量。Lv.5 人造月亮：核心技能被 **1 级散射辅助**（+2 投射物数量、额外 +7.4% 伤害，见 `SkillDatabase` 散射 Lv.1）。
- **45 级二选一**：
  - 衔尾恶蛇（610011）：投射物达到最大飞行距离后返回自身，再飞 75% 距离，可再次击中路径敌人；投射物伤害额外 -40/37.5/35/32.5/30%。按用户确认，**单体按去程 + 回程各命中一次**（2 次命中），两次都受该额外伤害惩罚。
  - 绝境迫近（610012）：投射物射程 -70%；远程攻击直射投射物额外 +46/53/60/69/77% 伤害（仅 `攻击 + 远程 + 直射 + 投射物` 标签技能）；释放投射物技能时获得 1 层强硬。
- **60 级「掠影弹匣」（610021）**：每 1% 投射物速度 +2/2.5/3/3.5/4% 装填速度；每 70% 投射物速度 +1 装填数量；消耗弹药时额外 +5/10/16/21/27% 伤害。投射物速度由 `AffixStatCalculator.CalculateProjectileSpeedPercent(list)` 从词缀列表解析（普通与额外乘区合并为净增益），当前不新增通用行，只在枪2专项行中显示。
- **75 级二选一**：
  - 掷地无声（610031）：投射物可向地面弹射，不能对已击中的敌人再次弹射；额外 +28/34/40/47/55% 投射物伤害；弹射后飞行距离固定 9 米；+1 弹射次数。单体不重复命中，因此 DPS 只计额外伤害与弹射次数展示。
  - 向影而生（610032）：拥有偏斜时额外 +32/38/44/50/56% 投射物伤害；没有偏斜时额外 -24/28/31/34/37% 受到的伤害。
- **专属追忆复苏「潜入夜色」（500202900）**：+2 偏斜上限；受击时不再消耗偏斜，但偏斜只持续 3 秒；拥有偏斜时额外 +20% 投射物伤害。当前按配置项输入当前偏斜层数判定，不模拟 3 秒逐次时间轴；`DeflectionMaxStacks` 仅作为展示（4 + 2）。
- **配置项「角色状态」**（2026-12-28 用户确认，不放在角色页）：在配置项左卡新增「偏斜 / 强硬」手动当前层数输入，供所有英雄的防御与枪2特性使用：
  - 偏斜：每层使受到的击中伤害额外 -6%，基础层数上限 4、最大上限 10；受击消耗全部层数；`DeflectionStacks` 0 ~ 10。
  - 强硬：每层使受到的击中伤害额外 -5%，持续 10 秒；基础上限 3 层（装备 / 天赋可提高）；`FortitudeStacks` 0 ~ 20。
  - `HeroTraitSnapshot` 捕获两值；`HeroTraitEffects.DamageReduction` 合并二者减伤；BD 导出导入写入 `CharacterSnapshot`。
- **自动装填循环模型**：装填时间 = 0.6 ÷（1 + 掠影弹匣装填速度%）；每次装填数量 = 2 + floor(max(0, 投射物速度%) ÷ 70)（需点选掠影弹匣）。若攻击间隔 ≥ 装填时间，有效射击覆盖率 = 100%；否则弹匣打空后按「装填时间 + 该批弹药射击时间」循环，有效射击覆盖率 = 装填数量 ÷（装填数量 + 装填时间 × 攻速）。不设手动装填；不模拟初始 12 发首轮弹匣与射击打断装填的逐次时间轴，按长期稳态计算。
- **最终倍率**：本体基础秒伤 × 消耗弹药额外伤害 × 掠影弹匣额外伤害 × 衔尾恶蛇（2 次命中 × 每次惩罚）或绝境迫近 × 掷地无声或向影而生 × 潜入夜色 × Lv.5 散射 × 有效射击覆盖率；非投射物技能不生成专项行。
- **输出行**：`枪2·最终秒伤`、`枪2·特性倍率`、`装填时间`、`每次装填数量`、`有效射击覆盖率`、`投射物速度`、`偏斜·强硬防御`、`追忆复苏·潜入夜色`；主行在枪2投射物技能生效时标为「基础秒伤」。投射物数量 +2（Lv.5 散射再 +2）进入通用「投射物数量」行并影响技能模式「所有投射物」。
- **已知边界**：特殊弹药辅助与逐次装填打断时间轴未展开；强硬 / 偏斜层数由配置项手动输入；Lv.5 散射按独立虚拟辅助处理（未检测是否已在技能上挂载同名散射辅助）；地面弹射仅计额外伤害与弹射次数，不模拟多目标弹射链。

### 7.15 圣枪｜卡里诺「战火狂徒」（枪3）特性数值、温度循环与格挡生存（2026-12-28）

> 数据来源：[tlidb.com/cn/Zealot_of_War](https://tlidb.com/cn/Zealot_of_War)、[Block](https://tlidb.com/cn/Block)、[Burning_Red](https://tlidb.com/cn/Burning_Red)、[Overheated](https://tlidb.com/cn/Overheated)、当前赛季 TapTap 枪3实测贴（33 / 36 层升温）与 2026-12-28 用户确认。Bilibili 公开视频页/API 仅用于读取公开标题、发布时间、播放量等元数据（搜索页验证码未绕过，未登录账号）；当前赛季机制以编年史和当前 TapTap 实测为准。实现见 `Core/Heroes/ZealotOfWarTraitCalculator.cs`、`Core/Calculation/ZealotOfWarCalculator.cs`、`BlockStats.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`、`ConfigViewModel`、`ConfigView.xaml`；测试见 `ZealotOfWarTraitTests.cs`、`HeroTraitParsingTests.cs`、`HeroImplementationTests.cs`。

- **基础特性「战火狂徒」（620001）**：投射物技能消耗弹药；+6 初始弹匣容量；基础装填 0.8 秒；+2 投射物数量；每有 +1 投射物数量或 +1 分裂数量，+3 弹匣容量（技能本身及其所连辅助提供的数量 / 分裂不计入）；额外 +20/26/32/38/38% 伤害；Lv.5 人造月亮 +50% 升温效果。弹匣容量 = `6 + 3 ×（2 基础 + 词缀列表非技能来源的投射物数量 + 分裂数量）`，默认 12 发。
- **45 级「焚尽荣光」（620011）**：允许空弹射击；有弹药时每消耗 1 发获得 1 层升温；空弹射击期间释放投射物技能获得过热；每层升温额外 +1.6/2/2.3/2.6/3% 投射物技能伤害与 0.1 投射物最大偏转角；过热持续 10 秒强制装填；装填结束失去所有升温与过热。升温满层按当前弹匣容量计（当前赛季 33 / 36 层实测与弹匣容量推导一致）。
- **60 级二选一**：
  - 止战之息（620021）：初始不再直接装填弹药、立即满层升温；进入过热后一直维持、不再强制装填；额外 +0/5/10/16/21% 伤害。实现对止战之息假设满层升温 + 持续过热、有效射击 100%；过热期间额外 +4% 受到伤害（编年史 Overheated）计入减伤贡献。
  - 极端温差（620022）：升温满层后不再过热、改为进入红温；红温持续 10 秒，期间不再获得过热也不装填，升温效果 ×2（编年史 Burning_Red + 当前实测），结束后立即装填；击败劲敌延长 3/4/5/5/5 秒并回复 3% 最大生命和护盾；额外 +0/5/5/10/16% 伤害。当前不模拟击败劲敌延长与回复。
- **75 级二选一**：
  - 狂战无止（620031）：每有 +1% 击退距离，额外 +0.2/0.3/0.4/0.5/0.6% 伤害、-0.1 投射物最大偏转角，最多 100 层；击退距离从装备 / 天赋 / 神格 / 追忆等词缀列表解析（`AffixStatCalculator.CalculateKnockbackDistancePercent`）。
  - 战火永燃（620032）：升温额外效果：每层升温 +0.4% 攻击和施法速度；额外 +0/5/10/16/21% 伤害。攻击速度加成当前作为 DPS 线性因子，不缩短温度循环周期。
- **专属追忆复苏「自缚枷锁」（500203000）**：停止移动后额外 +30% 升温效果，持续 8 秒；停止移动后 +20% 攻击和法术格挡率、+20% 格挡比例上限，持续 8 秒；移动时 -60% 元素抗性和腐蚀抗性上限。配置项「角色状态」新增「停止移动」复选框（`BuildState.IsStationary`，写入 BD 导出导入 / 快照）；格挡率、格挡比例上限已进入 `BlockCalculator`；移动时 -60% 元素和腐蚀抗性上限已并入抗性上限计算。
- **温度循环模型（自动长期期望）**：
  - 止战之息：满层升温等价有效层数 = 弹匣容量 × 升温效果倍率（Lv.5 人造月亮 ×1.5、自缚枷锁静止 ×1.3 叠乘），无红温、无装填停顿，有效射击 100%。
  - 极端温差：循环 = 弹匣打空时间（弹匣容量 ÷ 基础攻速）+ 红温 10 秒 + 装填 0.8 秒；红温覆盖 = 10 ÷ 周期；升温阶段取平均半层、红温阶段满层且升温效果 ×2，按时间加权得到有效升温层数；有效射击 =（打空 + 红温）÷ 周期。不模拟初始弹匣缺失、逐发时间轴、战火永燃对周期的加速、击败劲敌延长。
  - 未点 60 级时按满层过热 10 秒 + 0.8 秒强制装填估算。
  - 最终倍率 = 角色基础秒伤 ×（1 + 基础额外伤害%）×（1 + 60 额外伤害%）×（1 + 45 每层升温伤害% × 有效升温层数）×（1 + 75 战火永燃每层攻速% × 有效升温层数）×（1 + 75 额外伤害%）×（1 + 狂战无止击退伤害%）× 有效射击覆盖率；非投射物技能不产生枪3专项行。
- **输出行**：`枪3·最终秒伤`、`枪3·特性倍率`、`弹匣容量`、`升温与红温`、`有效射击覆盖率`、`击退距离与狂战无止`、`追忆复苏·自缚枷锁`；枪3投射物生效时主行改名「基础秒伤」。
- **格挡生存（编年史 Block）**：
  - 初始格挡率 0%，攻击 / 法术格挡率分别独立判定、各自上限 100%；初始格挡比例 30%，默认上限 60%，最高 80%。
  - 计算页「生存」新增「格挡」行：显示攻击 / 法术格挡率、格挡比例 / 上限；攻击格挡率 / 法术格挡率 / 攻击和法术格挡率 / 格挡比例 / 格挡比例上限均从词缀列表及当前可用追忆复苏词缀解析；条件「停止移动后」按配置项角色状态判定。
  - 格挡对「承伤」的近似：物理击中按攻击格挡期望 `1 - 攻击格挡率 × 格挡比例`，元素 / 冰 / 电 / 腐击中按法术格挡期望 `1 - 法术格挡率 × 格挡比例`，持续伤害不受格挡影响；不区分带攻击标签的元素击中，额外格挡伤害未收录。
- **已知边界**：枪3 温度循环使用长期时间加权近似，未模拟逐次装填打断、初始弹匣、击败劲敌延长与回复；战火永燃攻速不反向缩短周期；自缚枷锁的移动抗性上限 -60% 已并入抗性上限；格挡额外格挡伤害未建模；过热 +4% 承伤作为减伤贡献（负值）进入承伤计算。

### 7.16 猫眼｜艾瑞卡「疾风追猎」（猫1）与通用连续攻击底层（2026-12-28）

> 数据来源：[tlidb.com/cn/Wind_Stalker](https://tlidb.com/cn/Wind_Stalker)、[Multistrike](https://tlidb.com/cn/Multistrike)、[Multistrike_Count](https://tlidb.com/cn/Multistrike_Count)、[Stalker](https://tlidb.com/cn/Stalker)、[Mark](https://tlidb.com/cn/Mark)、[Hunting_Instinct](https://tlidb.com/cn/Hunting_Instinct)、[Cats_Night_Safari](https://tlidb.com/cn/Cats_Night_Safari) 与 2026-12-01 TapTap 连续攻击实测贴。实现见 `Core/Calculation/MultistrikeCalculator.cs`、`Core/Skills/GrantedSupportResolver.cs`、`Core/Heroes/WindStalkerTraitCalculator.cs`、`Core/Calculation/WindStalkerCalculator.cs`；UI 见 `CalculatorViewModel` 的通用「连续攻击」行与猫1专项行；测试见 `MultistrikeTests.cs`、`WindStalkerTraitTests.cs`、`HeroTraitParsingTests.cs`、`HeroImplementationTests.cs`。

- **连续攻击基础规则（所有英雄 / 攻击技能 / 辅助 / 词缀通用，2026-12-28 用户确认）**：
  - 连续攻击几率初始 0；超过 100% 的部分每 100% 必定额外再攻击一次，不足 100% 按几率追加一次；平均每轮攻击次数 = `1 + 几率/100`；连续攻击中不会再次触发连续攻击；正常消耗技能资源，资源不足 / 移动 / 使用其他非瞬时技能会中断；位移、引导、哨卫释放的技能无法连续攻击。
  - **最大连续攻击计数** = `ceil(几率/100) + 1 + 最大计数上限加成`；初始计数默认 1，按初始计数加成夹到最大计数；计数按初始计数 → 最大计数循环（初始计数=最大时固定最大计数）。
  - **连续攻击伤害递增**：第 N 次攻击按 `1 + 有效递增% × (N-1) / 100` 计算；有效递增 = 基础连续攻击伤害递增 ×（1 + 连续攻击伤害额外递增%）。
  - **连续攻击时默认 +20% 攻击速度**；另解析「连续攻击时，±X% 攻击速度」。
  - **自带辅助规则**：英雄特性 / 装备 / 传奇装备文本中“自带 / 被 N 级的 XX 辅助”视为已占用同名辅助；玩家不能同时手动连接同名辅助，手动同名辅助无效，不重复叠加（`GrantedSupportResolver` 统一解析，后续打造 / 传奇词缀同入口）。猫1「嬉戏」自带 10 级连续攻击辅助：+110% 几率、伤害递增 27%；手动再挂连续攻击辅助无效。
  - 通用计算行「连续攻击」显示几率、最大计数、平均每轮攻击次数、伤害倍率与明细来源；连续攻击期望已折入基础秒伤（攻击速度 +20% 与额外攻击次数 / 计数伤害递增）。
- **猫1 基础特性「疾风追猎」（700001）**：+26% 移动速度；每移动 1 米获得一层追猎；追猎持续期间连续攻击计数不会中断；额外 +0/5/10/15/20% 攻击伤害；Lv.5 人造月亮：追猎持续期间标记 +8 米内所有敌人、+30% 标记效果。追猎：每层连续攻击时额外 +13% 伤害，持续 4 秒，初始上限 3 层；猫眼视界达到最大连续攻击计数时最多 +3 层上限。**自动按满层估算**（基础上限 3；点猫眼视界按满层 6 层；用户确认实战基本可保持满层）。
- **45 级二选一**：游兴（700011）：移动速度增加或减少的 20/24/28/32/36% 同时作用于额外攻击伤害，最多 +30/36/42/48/54%；嬉戏（700012）：核心技能被 10 级连续攻击辅助，额外 +2/6/12/18/24% 攻击速度。
- **60 级二选一**：猫眼视界（700021）：达到最大连续攻击计数时 +1 追猎层数上限（最多 +3），额外 -4/2/8/14/20% 伤害；猫爪无影（700022）：达到最大连续攻击计数后 4 秒内连续攻击伤害额外递增 +27/34/41/48/55%。（自动按达到最大计数估算）
- **75 级二选一**：猫爪连弹（700031）：达到最大连续攻击计数时获得一层追猎；每有 3 层追猎 +1 初始连续攻击计数；额外 -18/-12/-6/0/+6% 伤害；猫猫俯冲（700032）：连续攻击时每有 +1% 移动速度，0.24/0.27/0.3/0.33/0.36% 概率使该次攻击造成相当于最大连续攻击计数的伤害。自动按满层追猎换算初始计数；猫猫俯冲按几率 ×（最大计数伤害因子 − 平均计数伤害因子）折算期望 DPS。
- **人造月亮标记（Lv.5）**：标记目标闪避 -20%、受到暴击伤害 +10%；+30% 标记效果后 -26% / +13%。用户确认计入 DPS：当前按目标受到暴击伤害 +13% 对暴击期望折算；敌方闪避 -26% 当前无命中 / 敌方闪避模型，仅显示。
- **专属追忆复苏「猫咪的彻夜游猎」（500203100）**：对劲敌造成伤害时获得一层游兴，间隔 1 秒；拥有 5 层游兴时获得狩猎本能：+1 连续攻击初始计数与最大计数上限，达到最大连续攻击计数的攻击额外 +15% 攻击伤害，持续 30 秒；狩猎本能期间无法获得游兴。自动按 5 秒启动（5 层 × 1 秒间隔）+ 30 秒持续循环，覆盖率 30 / 35 = 85.71%；狩猎本能期间 / 非期间两套连续攻击结果按覆盖率加权。
- **输出行**：通用「连续攻击」+ 猫1专项 `猫1·最终秒伤`、`猫1·特性倍率`、`追猎`、`游兴 / 嬉戏`、`60 级特性`、`75 级特性`、`追忆复苏·猫咪的彻夜游猎`；猫1 攻击技能生效时主行改名「基础秒伤」。
- **已知边界**：追猎 / 游兴 / 狩猎本能按长期自动期望（不模拟逐米移动、4 秒追猎衰减、切换目标）；猫猫俯冲按期望折算；标记的敌方闪避减益未并入命中；未实现猫猫灵影 / 哨卫连续攻击等其它英雄特性；连续攻击资源消耗与中断时间轴未展开；游兴按 5 秒启动估算（非 4 秒）。

### 7.17 英雄独立算法区与英雄独立变量配置（2026-12-28）

- **计算页布局（2026-12-28 用户确认）**：左侧计算树只保留常规 / 通用计算（核心、生存、击中、持续、召唤物、其他，以及通用「连续攻击」）；右侧「词缀列表」上方新增「英雄独立算法」卡片，只显示当前选定英雄的专项行，随英雄切换自动刷新；没有专项行的英雄不显示该卡片。
  - 当前接入：狂人1 爆裂行、狂人2 怒影行、枪1 荣光游侠行、枪2 至暗掠影行、枪3 战火狂徒行、猫1 疾风追猎行、月1 神赐冷却回复速度行；药香师保留既有独立面板。
  - `CalculatorViewModel.HeroAlgorithmStats` / `HasHeroAlgorithm` / `HeroAlgorithmTitle` 提供右侧数据；右侧卡片复用 `CalcStatLeafTemplate`，行明细仍走统一 `DetailStatKind` / `LinkedCalcRowMap`。
- **配置项·英雄独立变量**：配置项右列新增「英雄独立变量」卡片，按当前所选英雄只显示该英雄的独立变量，后续新英雄按同一入口扩展；没有独立变量的英雄显示提示。
  - 月1「众神之伟智」：原「神赐」区块从通用状态区迁入此卡片，显示「神赐生效」勾选框与「本次消耗聚能祝福」输入框；`BuildState.IsDivineGiftEnabled` / `DivineGiftConsumedFocusStacks` 继续共用。
  - 枪3「战火狂徒」：新增「手动热量」勾选框与「有效升温层数」输入（`BuildState.UseManualHeat` / `ManualHeatStacks`，0 ~ 200，写入 BD 导出导入与 `HeroTraitSnapshot`）；勾选后覆盖自动温度循环的有效升温层数参与 45 / 75 级升温伤害与战火永燃攻速，不改变温度循环 / 红温覆盖率；未勾选保持自动温度循环。
  - 猫1 追猎 / 游兴等目前按用户确认的自动满层与长期循环计算，暂不提供手动变量；后续若需要按同一英雄独立变量卡片扩展。
- **验证**：新增枪3 手动热量测试；当前全量 **894 项测试通过**。


## 8. 追忆（角色页）

> 数据来源：[tlidb.com/cn/Hero_Memories](https://tlidb.com/cn/Hero_Memories)（英雄追忆 / 基础属性 / 固有词缀 / 随机词缀）。刷新：`python tools/fetch_tlidb_memories.py`（带缓存 `tools/.cache/`）→ 产出 `Core/Data/memories.json`（内嵌资源）与 `App/Assets/Memories/memory_*.png`。**复苏词条不纳入**。
> 规则调整必须同步本节、Core 注释与 `MemoryTests` / `BuildAffixListTests`。

### 8.1 槽位与追忆种类

- 追忆槽位 0 ~ 3：槽位 0 为「基础特性新增基础特性槽位」复苏词缀解锁的基础特性追忆槽（**无该词缀时不显示，基础特性默认 1 级**；有该词缀时显示并可放入对应英雄追忆，基础 / 随机词缀数值按 `ArtificialMoonValueScale = 0.4` 缩放，基础特性等级随该槽追忆变化）；槽位 1 / 2 / 3 分别固定为 **本源的追忆**（Origin）/ **守己的追忆**（Discipline）/ **奋进的追忆**（Progress），一个槽位只能装对应的那一件追忆。
- 每个追忆固定 5 个词条位：**基础 1 + 固有 2 + 随机 2**。

### 8.2 稀有度与等级

- 稀有度只保留三档与颜色：**稀有（紫）/ 卓越（金）/ 至臻（红）**（普通、魔法已删除，`MemoryRarity` 不含 Common / Magic；`MemoryRarities.All` 只列出这三档）。
- **追忆等级与稀有度绑定且不可修改**：稀有 30 级、卓越 40 级、至臻 50 级（`MemoryRarities.MaxLevel`）；`MemoryState` 构造默认稀有 30 级，**角色页启动默认装配为至臻 50 级**（`MemoryDefaults.DefaultRarity = MemoryRarity.Pinnacle` / `DefaultLevel = 50`）。`MemoryState.Level => Rarity.MaxLevel()` 为只读派生属性，**没有 `SetLevel`**，`Level` 也没有 setter；`SetRarity` 只切换稀有度并自动同步等级与基础词条档位。编辑弹窗没有等级输入框，只读显示「30 级 / 40 级 / 50 级」。
- **特性等级**：追忆等级 30 级时该追忆提供的特性等级 +1、50 级再 +1（`MemoryRules.TraitLevelBonusFromLevel`，单件最多 +2；即稀有 / 卓越 +1、至臻 +2）；追忆词条「英雄特性等级」为固定值（如固有 +2，`MemoryState.TraitLevelFlat`），计入同一追忆。单个追忆总加成 `MemoryState.TraitLevelBonus = TraitLevelBonusFromLevel + TraitLevelFlat`。**特性等级按对应追忆计算：基础 1 级 + 对应追忆加成**，对应关系（按需求等级，树状与非树状通用）45 级特性 ↔ 本源、60 级 ↔ 守己、75 级 ↔ 奋进（`Hero.MemoryKindForRequiredLevel`；`MemorySummary.TraitLevelBonusFor(kind)` / `TraitLevelFor(kind)`；`BuildState.MemoryTraitLevelBonusFor(kind)` / `TraitLevelForMemory(kind)`，未携带时加成为 0），词条固定值只作用于所在追忆对应的特性；界面按特性 `MaxTier` 截断。槽位卡状态显示「稀有度 · N 级」「对应特性 +N」（总加成），编辑弹窗显示「对应特性等级 +N（追忆等级 30/40/50 级 +a、词条 +b）」，词缀总览副标题显示「稀有度（颜色）· N 级 · 特性等级 +X」。

### 8.3 词条与数值

- 词缀池来自 tlidb 原始数据：基础词条 5 条 / 固有词条 37 条 / 随机词条 36 条（每件追忆）；每条词缀带标签 `{ 追忆, 追忆名, 词条位 }`（词条位 = 基础词条 / 固有词条 / 随机词条），界面候选列表用 `MemoryDefinition.Eligible(slot)`（即按标签过滤，匹配规则同 5.4）。
- 基础词条（基础属性）为**三档，随追忆稀有度取值**（`MemoryAffixDefinition.ValueForRarity` / `TierIndexForRarity`，`MemoryRules.BaseTierIndexForRarity`；数据档位顺序由好到差 = 至臻 → 卓越 → 稀有）；界面档位徽标直接显示 `稀有 / 卓越 / 至臻`（`MemoryState.BaseAffixTierLabel`）。三档数值表（稀有 / 卓越 / 至臻）：
  - 本源的追忆：力量 / 敏捷 / 智慧 `70 / 90 / 110`；伤害 `84% / 108% / 132%`；召唤物伤害 `84% / 108% / 132%`；
  - 守己的追忆：最大生命 `257 / 330 / 403`；最大魔力 `140 / 180 / 220`；最大护盾 `408 / 525 / 642`；护甲值 `3700 / 4320 / 5280`；闪避值 `3700 / 4320 / 5280`；
  - 奋进的追忆：召唤物攻击速度 `28% / 36% / 44%`；召唤物施法速度 `28% / 36% / 44%`；攻击速度 `28% / 36% / 44%`；施法速度 `28% / 36% / 44%`；移动速度 `19% / 25% / 30%`。
- 固有词条档位 T1 ~ T3，随机词条档位 T0 ~ T3；界面选择时默认取该稀有度允许的最好档与满值品质（`ratio = 1`）。
- **稀有度限制最高 T 阶（2027-01-02 用户规则）**：同一条固有 / 随机词条可选的最好档位随追忆稀有度变化 —— **稀有最高 T2、卓越最高 T1、至臻最高 T0**（数字越小越好；稀有可选 T2 / T3，卓越可选 T1 ~ T3，至臻可选 T0 ~ T3；基础词条不受此限，仍按稀有度取「至臻 / 卓越 / 稀有」三档）。Core 规则：`MemoryRules.BestAllowedTierNumber(rarity)`（2 / 1 / 0）与 `BestAllowedTierLabel`（`T2` / `T1` / `T0`）；`MemoryAffixDefinition.FirstAllowedTierIndexForRarity` / `AllowedTierIndicesForRarity` / `ClampTierIndexForRarity` / `IsTierIndexAllowedForRarity`（按档位标签中的 T 数字定位最低允许下标，非数字标签不限制）；`MemoryState` 在三处统一按当前稀有度钳制档位并保留 `Ratio`：`SetInherent` / `SetRandom` 装配时、`SetAffixTier` 调档时（请求更靠前的档位会落回允许的最好档）、`SetRarity` 切换稀有度时（只把超标档位降到新上限，不会自动升档）。`BuildDataTransfer` 导入时同样钳制越界档位并写入警告（「档位 T0 超出卓越品质上限（最高 T1），已调整为 T1」）。App：`MemoryAffixSlotViewModel.HasTierSelection` 对固有与随机都生效，`TierOptions` 只列出 `Index >= FirstAllowedTierIndexForRarity(rarity)` 的档位；编辑弹窗顶部提示 `MemoryEditorViewModel.TierRuleHint`（「{稀有度}品质词缀最高 T1…」）；候选卡 `MemoryPickerCandidateViewModel` 按当前追忆稀有度默认取允许的最好档并展示徽标与说明。模板 `计算模板/法系纠缠（T2）.json` 三个追忆均为卓越 40 级，随机词缀档位为 T1（卓越上限）；T0 随机词缀模板的 DPS 相应按 T1 数值结算（`BenchmarkETests` 2598879975.53 / 零层亢奋 2299893783.66）。
- **同类互斥、固有与随机互不影响（2027-01-02 用户规则）**：同一追忆的 **2 条固有词缀之间**、**2 条随机词缀之间**各自不会出现两条相同类型（同名或同属性键）词缀，如「冰冷伤害」出现在随机 1 后随机 2 不可再选；**固有与随机之间互不影响**，随机词条可以选择与固有词条相同类型（同名 / 同属性键）的词缀（例如固有 1 为「技能范围」，随机 1 仍可选「技能范围」；反之亦然）。基础词条（1 条）不参与该互斥。核心层为 `MemoryState.IsSameAffixType` / `FindAffixOccupiedSlotLabel`（只在同一词条位类别内查找占用标签） / `IsAffixSelectedElsewhere`，`SetInherent` / `SetRandom` 同类冲突时抛异常，`BuildDataTransfer` 导入时跳过同类别重复项并记录警告、保留固有与随机的同类型组合；界面候选按装备页样式显示「已选于{槽位}」红色徽标并禁用点击（仅同类别占用时出现，见第 41 节）。
- **roll 值**：区间型档位（`tier.HasRange`，如 `+(2-4)% 火焰抗性上限`）可在 `tier.RollValues()` 中选择具体数值 —— 整数区间逐整数列举（2 / 3 / 4），非整数区间 10 等分；固定值（下限 = 上限）与纯文本词缀没有 roll 选择。`tier.RatioForValue(value)` 换算 `ratio`，`MemoryState.SetAffixRoll(slot, index, ratio)` 写回且只改数值 / 展示文本不改档位；`MemoryAffixRef.DisplayText = tier.TextForValue(Value)` 把区间替换为所选值（如 `+3% 火焰抗性上限`，负区间 `(-60--40)%` → `-50%`）；原始区间文本仍保留在 `MemoryAffixRef.Text`（词缀库页用）。界面：编辑弹窗每个词条位在 `HasRoll` 时显示 roll 下拉框（`MemoryAffixSlotViewModel.RollOptions` / `SelectedRoll`），默认上限。
- `BuildState.Memories` 默认即「三个槽位各一件稀有 30 级追忆」（`MemoryState` 构造默认 `MemoryRarity.Rare`、30 级；因此默认汇总 `TraitLevelFromMemoryLevel = 3`）；应用启动时由 `CharacterViewModel` 调用 `MemoryDefaults.Apply` 把三个开放槽位设为默认 **至臻 50 级**并为没有基础词条的槽位装上各自第一条基础属性（基础词条取至臻档）。修改追忆后调用 `BuildState.NotifyMemoriesChanged()`。
- 追忆汇总 `MemoryCalculator.Summarize` 已被 `DamageCalculator` / `SurvivalCalculator` 读取，但「计算」页当前**只展示词缀列表，不展示也不计算实际输出与生存**。
- **两个独立可选栏（不占用原本 5 个词条位，见 8.7）**：每件追忆在角色页编辑弹窗的词条位下方额外显示两条可选栏：①「追忆复苏词缀」（最多 1 条，来自 `MemoryRevivalDatabase`，仅作用于英雄追忆；**三个英雄追忆中仅一件可装配带复苏词缀的英雄追忆**，由 `MemoryLoadout.SetRevivalAffix` / `CanSetRevivalAffix` 保证，另一槽位已装时该栏禁用，基础特性追忆槽不可装配；带「英雄特性限定」的候选按当前英雄与基础特性过滤（`MemoryRevivalRules.IsUsableBy`，比较时忽略空白与间隔号：`狂人·雷恩` 与 `狂人 雷恩` 视为同一英雄），仅对应英雄可用；切换英雄与导入配置后自动移除不适用于当前英雄的已选复苏词缀）；②「+20% 基础属性加成」（`MemoryRules.BaseAttributeBonusPercent = 20` / `CanHaveBaseAttributeBonus`，**仅作用于带有追忆复苏词缀的那件英雄追忆**，且仅稀有 30 级 / 卓越 40 级可获得、至臻 50 级不适用；由 `MemoryState.CanHaveBaseAttributeBonus` 把「已装配复苏词缀」与稀有度一并作为门禁，清除 / 转移复苏词缀或切换至至臻时自动清除该加成，0 号基础特性槽不继承）。两者写入 `MemoryState.RevivalAffix` / `HasBaseAttributeBonus20`，**不计入 `AllAffixes` / `HasAnyAffix`**（不占原本 5 个词条位），也不被 `ClearAffixes()` 清除；其中 +20% 基础属性加成（`BaseAttributeBonusScale`，开启 ×1.2）**直接计入本件追忆基础（基底）词条的数值、展示文本与 `MemoryCalculator.Summarize` / `MemoryAttributeListBuilder` / `BuildAffixList`**，并与 0 号槽复苏倍率相乘叠加，复苏词缀本身不直接改变数值汇总；单元测试见 `MemoryOptionalSlotsTests`。

### 8.4 计算页词缀列表（三级展开）

- `BuildAffixListBuilder.Build(BuildState)` 收集各页签当前生效的全部词缀（含追忆未选择空位），按三级层次组织：
  1. **来源页签**（`BuildAffixList.Tabs` → `BuildAffixTab`，`TabLabel` 如「角色」「装备」；按物品出现顺序用 `GroupBy(SourceTab)` 归并）；
  2. **实际物品**（`BuildAffixTab.Groups` → `BuildAffixGroup`，如「追忆 1 · 本源的追忆」）；
  3. **物品上的词条**（`BuildAffixGroup.Lines` → `BuildAffixLine`；追忆为 5 个词条位：基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2，含未选择空位）。
- 当前共接入 8 个一级来源页签：**角色**（英雄特性 + 追忆 1/2/3）、**装备**（10 槽已穿戴装备）、**天赋**（4 槽天赋板已加点节点 + 核心天赋）、**技能**（激发 / 光环技能效果行）、**神格**（24 格棋盘已放置石板的生效词条含复制结算 + 传奇石板自带效果；状态在 `BuildState.DivinitySlates`，由 `DivinitySlatesViewModel` 共享）、**契灵**（战斗契灵基础 / 强化 / 升华 / 外环 / 未被命运替换的契约盘节点；状态在 `BuildState.PactSpiritLoadout`）、**宿命**（契灵契约盘已安装并生效的命运）、**异度棱镜**（已安装异度棱镜 / 逆像的基础效果与校准词缀；状态在 `BuildState.Prisms`）。「追随者」仍为占位面板，不列出。
- **英雄特性**（`BuildAffixListBuilder.BuildTraitGroup`，排在追忆之前）：把当前生效的特性（`HeroTraitSelection.ActiveTraits` = 基础特性 + 已点亮 / 已选中的特性）逐个做成一条词条——`SourceBadge = "特性"`、`ItemTitle = "英雄特性 · {英雄名}"`、副标题「树状特性 / 四选一特性 · 基础特性 + 已点亮 N 个 · 生效 M 个」、`AccentHex = #F6D58E`；每条词条 `SlotLabel` = 「基础」或「45 级 / 60 级 / 75 级」，`TierBadge = "Lv.{特性等级}"`（等级由 `BuildState.TraitRankFor(trait)` 计算：基础 1 级 + 对应追忆加成，不超过最高档），`Name = 特性名`，`Text = Trait.LinesAt(rank)` 按行拼接。未选择英雄（`HeroTraits == null`）或没有生效特性时不生成该分组；特性文本行 `IncludeInCalculation = false`，不落入通用词缀解析，由专属计算（怒火 / 众神之伟智 / 药香师）单独处理。
- **技能组文本按实际等级取**：`BuildSkillGroups` 以不含技能组的词缀列表为 basis，经 `SkillLevelResolver` 解析技能等级来源后按实际等级生成激发 / 光环技能效果行（过滤 `：` 标题、失去效果说明与脏消耗行），随后插回天赋之后、神格之前的原位置。
- `CalculatorViewModel` 订阅各页数据源变化后置脏，**仅当选中「计算」页时**才重建并计算（后台纯快照 `CalculatorComputation.Compute`，结果回 UI 线程一次性应用）；重建后保留页签与物品的展开 / 折叠状态（按 `TabLabel` 与 `(TabLabel, ItemTitle)` 记忆），所有节点默认展开。
- 界面（`CalculatorView`）：左侧两层嵌套的自定义 `Expander`（`AffixTabExpanderStyle` / `AffixItemExpanderStyle`，箭头折叠朝右、展开转向下）——第一级显示「页签 + 页签名 + 该页签统计」，第二级显示稀有度色条 + 物品名 + 副标题 + 词缀数，第三级为词条行（来源徽标 / 档位徽标 / 说明）；右侧为技能选择（实际等级；狂人1 时含爆裂）、计算模式与指标分组，任意指标可点开明细弹窗（四卡 + 逐元素表 + 词缀来源贡献）；各计算机制口径见第 14 ~ 19 节与 README。
- 后续页签接入物品模型时，在 `BuildAffixListBuilder` 为每个物品追加一个 `BuildAffixGroup`（`SourceTab` 填对应页签名）即可，一级页签分组与 UI 自动展开；`CalculatorViewModel.OnStateChanged` 同步订阅新增的 `BuildState` 变化通知。
- **药香师特性面板**（见 7.12）：「计算」页右栏在选中 `Licorice_Note` 时显示「药香师 · 甘草前调特性计算」卡片，提供四类药材互斥下拉框、其他灵药技能效果 / 最大魔力提高 / 存在召唤物 / 临时生命魔力 % / 最大护盾输入、生效前置状态、灵药技能效果加成来源、「已计入计算」摘要与逐特性 / 逐药材数值明细；由 `SageTraitPanelViewModel` 订阅 `BuildState.SageTraits` 与 `BuildState` 变化实时刷新。

### 8.5 词缀库页（全部已记录词缀 + 搜索）

- 顶栏右侧「词缀库」页签（位于「计算」左侧）**只读展示** `AffixCatalogBuilder.Build()` 汇总的全部词缀（**6 个真实来源共 5646 条**），**不参与计算**；**不收录无来源的通用占位词条**（`AffixSeedData` 13 条示例词条仅保留作单元测试夹具，不再进入词缀库页）：
  - 追忆词缀库（`MemoryDatabase.Default.Affixes`，234 条）：按追忆 本源 → 守己 → 奋进、词条位 基础 → 固有 → 随机排列；
  - 天赋词缀库（`TalentAffixLibrary.Default` = `TalentDatabase.Default.Affixes`，1014 条，见 7.7）：按天赋板顺序 → 板内天赋树节点（按列、行）→ 核心天赋排列；
  - 装备词缀库（`EquipmentAffixDatabase.Default`，2534 条，见第 12 节）：按 38 种装备类型顺序 → 前缀 → 后缀 → 基础词缀 → 侵蚀基底；`Category` = 「装备 · 装备类型」，类型标签 = 初阶 / 进阶 / 至臻前缀或后缀 / 基础词缀 / 侵蚀基底；
  - 高塔序列词缀库（`TowerSequenceAffixDatabase.Default`，111 条）：按序列顺序（中阶 → 高阶）→ 序列内页面顺序；展开面板标题为「序列信息」（序列 / 芯片 / 适用武器）；
  - 传奇装备库（`LegendaryEquipmentDatabase.Default`，1670 条 = 固定词缀 1437 + 占位文本候选词缀 233）：先按固定词缀顺序（38 种装备类型顺序 → 传奇装备卡片顺序 → 词缀顺序），再按装备顺序追加各装备占位文本行的候选词缀（同装备内按候选池首次出现顺序去重）；`Category` = 「装备类型 · 传奇装备名」，两档 `T0 侵蚀 / T1 普通`（T0 最好）；候选词缀标签额外带 `随机词缀` 与该候选所属占位文本（如 `[传奇装备, 项链, 五芒星盘, 随机词缀, <随机一条攻击或法术物理点伤>]`）；多行共享同一占位文本的装备（幻造奇美拉 / 泛泛倾心 / 伪神之蜕等）只列一次候选；
  - 追忆复苏词缀库（`MemoryRevivalDatabase.Default`，83 条，见 8.7）：按 tlidb 页面顺序追加在最后，**只作用于英雄追忆**，且**三个英雄追忆中仅一件可以装上带复苏词缀的英雄追忆、最多只生效一条**（`MemoryRevivalRules` / `MemoryLoadout.SetRevivalAffix`）；其中带「英雄特性限定」的词条**仅限对应英雄及基础特性生效并使用**。
- 每条词缀的展示字段（`AffixCatalogEntry`）：来源类别（如「本源的追忆 · 固有词条」「装备 · 法杖」「巨力之神 · 小型天赋」「特殊随机词缀 · 药香师·赛琪|甘草前调」「传奇装备 · 匕首 · 乱影」）、词缀名（额外词条带「额外」标记）、效果（追忆词缀取最好档文本 `TextAt(0)`；天赋词缀取完整效果文本，多行用 `\n`；装备 / 高塔序列 / 传奇装备取最好档或原始文本；追忆复苏词缀取去掉 `[名称]` 后的完整原文）、档位（追忆「40 档（1 最好）」、天赋「上限 3 点 / 上限 1 点」「12 点核心 / 24 点核心」、装备「N 档（T0+ 最好）」或「单档」、高塔序列「序列」、传奇装备「2 档（T0 侵蚀最好）」、追忆复苏 `T0 ~ T3`）；悬停提示 ID / 词缀库 / 类型 / 标签 / 档位。
- **档位数值展开**：每条 `AffixCatalogEntry.Tiers`（`AffixCatalogTier(Label, Text)`，由好到差）—— 追忆词缀：基础 3 档 `至臻 / 卓越 / 稀有`（如 `+110 力量`）、固有 `T1~T3`（单档为 `T1`）、随机 `T0~T3`；天赋词缀：该天赋点去掉整行备注「（神格生效上限：1）」后的 `EffectLines`（单条标「效果」、多条标「词条 1 / 词条 2 …」）；装备词缀：该词缀全部 T 阶（`T0+`、`T0`~`T7` 或基础 / 侵蚀基底的 `T0`~`T2`）；高塔序列：「序列信息」面板；传奇装备：`T0 侵蚀 / T1 普通`；追忆复苏词缀：`EffectLines` 逐行 + 末尾一条「生效规则」（`MemoryRevivalRules.RuleNoteFor`：通用为「仅作用于英雄追忆，最多只生效一条」，英雄限定词条追加「仅限{英雄|基础特性}生效并使用」，标签含「仅限对应英雄及基础特性生效并使用」）。界面每行包装为 `AffixLibraryRowViewModel`（`Rows`、`IsExpanded`、`ToggleCommand`、`Tiers`、`PanelTitle`），点击整行（无边框 `Button`，悬停高亮，左侧 `▸` 箭头展开时转为 `▾`）在行下方展开 `#131722` 面板，逐档显示标签胶囊 + 文本；面板标题（`AffixCatalogEntry.TierPanelTitle`）默认「档位数值（由好到差）」、天赋词缀与追忆复苏词缀为「效果词条」（`AffixCatalogBuilder.TalentTierPanelTitle`）、高塔序列为「序列信息」；搜索条件变化时行重新生成（展开状态重置）。
- 搜索：`AffixCatalogBuilder.Filter(entries, query)`，不区分大小写；空格分隔多个关键词时要求**全部命中**；命中范围 = 名称 / ID / 词缀库 / 来源 / 类型 / 效果 / 档位 / 标签；关键词为空（或全空白）返回全部。可按词缀库名（如「传奇装备」「高塔序列」「天赋词缀」「追忆复苏」）、类型名（如「核心天赋」）、天赋板名、核心天赋名或效果文本命中；追忆复苏词缀可按「追忆复苏」「英雄追忆」「最多只生效一条」「仅限对应英雄及基础特性生效并使用」「药香师·赛琪」或 modifier-id 命中。
- 后续词缀导入追忆词缀库 `MemoryAffixLibrary` 或新增真实来源词缀库时在 `AffixCatalogBuilder` 追加来源即可，UI 不改（天赋 / 装备 / 高塔序列 / 传奇装备 / 追忆复苏均按此追加，追忆复苏为第 6 个来源）；**明确禁止把无来源的 `AffixSeedData` 示例词条作为词缀库来源**。
- 界面：`AffixLibraryViewModel`（`Query` 变化即过滤，`Entries` / `SummaryText`（`共 N 条词缀（追忆 234 · 天赋 1014 · 装备 2534 · 高塔序列 111 · 传奇装备 1670 · 追忆复苏 83）`；有关键词时显示 `共 N 条 · 匹配 M 条`）/ `IsEmpty` / `EmptyHint`）+ `AffixLibraryView`（页头 + 统计 + 搜索框 + 词缀表，列：来源 / 词缀 / 效果 / 档位）；页头注明追忆复苏词条只作用于英雄追忆、三个英雄追忆中仅一件可装配且最多只生效一条，英雄限定词条仅限对应英雄及基础特性生效并使用。

### 8.6 代码位置

| 文件 | 职责 |
| --- | --- |
| `Memories/MemoryEnums.cs` | `MemoryKind` / `MemoryRarity`（仅 Rare / Excellent / Pinnacle）/ `MemoryAffixSlot`、`MemoryRules`（数量、上限、特性加成、等级→档位映射）、显示名与颜色、`MemoryRarities.MaxLevel`（稀有 30 / 卓越 40 / 至臻 50） |
| `Memories/MemoryAffixDefinition.cs`、`MemoryAffixTier.cs` | 追忆词缀定义（档位、`Eligible` 标签过滤、`TextAt` / `ValueAt` / `ValueForLevel`、roll：`RollValues` / `RatioForValue` / `TextForValue`） |
| `Memories/MemoryDefinition.cs`、`MemoryDatabase.cs` | 一件追忆（图标 + 三个词缀池）；内嵌 `Data/memories.json` 加载 |
| `Memories/MemoryState.cs`、`MemoryLoadout.cs`、`MemoryDefaults.cs` | 单件追忆的稀有度 / 只读等级（`Level => Rarity.MaxLevel()`，不可修改）/ 已选词条 / roll（`SetAffixRoll`）/ 两个独立可选栏（`RevivalAffix`、`HasBaseAttributeBonus20`，不占原本词条；`CanHaveBaseAttributeBonus` 限定 +20% 仅装配复苏词缀的稀有 / 卓越英雄追忆可用，`BaseAttributeBonusScale` ×1.2 直接计入基底词条数值与展示）；三槽位集合与「仅一件可装配复苏词缀」（`RevivedMemory` / `CanSetRevivalAffix` / `SetRevivalAffix`）、基础特性槽位解锁条件（`BaseTraitSlotRevivalSource` / `HasBaseTraitSlotRevivalAffix` / `SyncBaseTraitMemory`）；默认装配（至臻 50 级） |
| `Memories/MemoryAffixRef.cs`、`MemoryCalculator.cs` | 已选词缀（档位 + 品质比例）与汇总 |
| `Memories/MemoryRevivalAffixDefinition.cs`、`MemoryRevivalDatabase.cs` | 追忆复苏词缀定义与数据库（`MemoryRevivalRules`：只作用于英雄追忆、最多生效 1 条、角色最多安装 1 枚已复苏英雄追忆；`HeroLimitation` / `IsHeroSpecific` / `RuleNoteFor` / `IsUsableBy`：英雄限定词条仅限对应英雄及基础特性生效并使用） |
| `Items/BuildAffixList.cs` | 计算页词缀总览收集器 `BuildAffixListBuilder` |
| `Items/AffixCatalog.cs` | 词缀库页词缀总览 `AffixCatalogBuilder`（`Build` / `Filter`；六个真实来源：追忆 + 天赋 + 装备 + 高塔序列 + 传奇装备 + 追忆复苏，不含无来源通用示例词条） |
| `Talents/TalentAffixDefinition.cs`、`TalentAffixLibrary.cs` | 天赋词缀库：`TalentAffixKind` / `TalentAffixKinds`、`TalentAffixDefinition`（一个天赋点一条词缀）、`TalentAffixLibrary`（`Default` / `FromBoards` / `Find` / `ByBoard` / `ByKind`） |
| `App/ViewModels/AffixLibraryViewModel.cs`、`AffixLibraryRowViewModel.cs`、`App/Views/AffixLibraryView.xaml` | 词缀库页（搜索过滤 + 只读列表 + 点击行展开各档位数值） |
| `App/ViewModels/MemorySlotViewModel.cs`、`MemoryViewModels.cs` | 槽位卡、追忆编辑弹窗 VM、词缀选择器、roll 下拉选项 |
| `App/ViewModels/HeroPickViewModels.cs` | 选择英雄特性弹窗的行分组 `HeroPickRowViewModel` 与角色简称 / 特性官方顺序表 `HeroPickCatalog` |

### 8.7 追忆复苏词缀库（Memory_Revival，装配后参与计算）

> 数据来源：[tlidb.com/cn/Memory_Revival](https://tlidb.com/cn/Memory_Revival)（追忆复苏 Affix /83 + 追忆复苏 + 追忆复苏 - 帮助手册）。刷新：`python tools/fetch_tlidb_memory_revival.py`（缓存 `tools/.cache/equip/memory_revival.html`）→ 产出 `Core/Data/memory_revival.json`（内嵌资源）。**规则调整必须同步本节与脚本 `NOTE`。**

- **作用范围与上限（必须遵守）**：83 条追忆复苏词条**只会作用于英雄追忆，最多只生效一条**（`MemoryRevivalRules.TargetScope` / `MaxActiveAffixes = 1`；与帮助手册「角色最多安装一枚已复苏的英雄追忆」一致）；**三个英雄追忆（本源 / 守己 / 奋进）中仅一件可以装上带复苏词缀的英雄追忆**（`MemoryLoadout.RevivedMemory` / `CanSetRevivalAffix` / `SetRevivalAffix`，装配时自动清空其他槽位的复苏词缀；角色页编辑弹窗「复苏」栏在其他槽位已装时禁用）；其中 **37 条带「英雄特性限定：{英雄}|{基础特性}」的词条，仅限对应英雄及基础特性生效并使用**（`MemoryRevivalRules.IsUsableBy` / `RuleNoteFor`，其余 46 条无英雄限定）；名称比较忽略空白与间隔号（词缀写作 `狂人·雷恩`、英雄数据写作 `狂人 雷恩`），基础特性按 `Hero.TraitName` 比较（如「最终之人」）；切换英雄（`CharacterViewModel.LoadHero`）与导入配置（`BuildDataTransfer.Import`）时由 `MemoryLoadout.RemoveUnusableRevivalAffixes` 移除不适用于当前英雄的已选复苏词缀（导入时写入警告）；`HeroTraitSnapshot.SelectedRevivalAffixId` 仅输出对当前英雄可用的复苏词缀；37 条限定覆盖全部 28 个英雄形态（每个形态 1~3 条专属词缀）；同一英雄/基础特性下除这 2 条药香师专属词条外，其余 35 条不可用。已全部加入词缀库页（第 7 个来源「追忆复苏」，见 8.5），每条的标签与展开面板均注明对应规则；词缀库页只读展示，装配生效的词条由 `MemoryRevivalCalculator` 参与数值计算（见本节末）。
- **角色页独立可选栏（不占用原本词条，见 8.3）**：每件追忆的编辑弹窗新增「复苏」与「基础+」两个独立可选栏 —— 复苏栏从 83 条中按当前英雄/基础特性过滤候选、单条选择（三个英雄追忆中仅一件可装配，最多生效一条）；基础+栏用于**带有追忆复苏词缀的那件英雄追忆**在追忆复苏时概率获得的 `+20% 基础属性加成`（仅稀有 30 级 / 卓越 40 级，至臻 50 级不适用；无复苏词缀时禁用，清除或转移复苏词缀时自动清除）。两者均不计入原本 5 个词条位；其中「+20% 基础属性加成」直接按 ×1.2 计入本件追忆基础（基底）词条的数值、展示文本与汇总计算（与 0 号槽复苏减免叠加，见第 44 节），复苏词缀则仅作绑定状态、不直接改变数值汇总。
- **归属规则（必须遵守）**：追忆复苏词条虽然在 tlidb 上属于英雄特性相关内容，但实际绑定**已装备的英雄追忆**，因此**不属于可直接获得的属性**；属性来源判定、可直接获得属性汇总与词缀入库时，不得将其计为英雄特性直接提供的属性。
- **数量与分类**：共 **83 条** = **复苏词缀 36 条**（10 组 T1~T3 三档 + 3 组基础特性槽位 T1/T2 两档）+ **特殊随机词缀 47 条**（37 条带「英雄特性限定」的英雄专属词缀 + 10 条无英雄限定）。每条含 `id`（modifier-id）、`tier`、`type`、`source`、`lines`（逐行原文）。
- **复苏词缀 36 条**（组 → 三档数值）：全属性（`-20/-15/-10%` + `+(98–100)/(72–75)/(47–50)`）、召唤物伤害（每秒失去 `50/30/15` 生命与 `80/50/30` 护盾，生命或护盾 ≥50% 时额外 `+(24–25)/(18–20)/(13–15)%`）、核心攻击技能攻速与满层双倍伤害（+2%/+2%/+1% 攻速，第 4/6/6 次）、折磨收割回复与已损回复、每智慧法术暴击值（上限 `+(205–210)/(148–160)/(96–110)%`）、闪电伤害麻痹层数与麻痹效果、对冰结敌人暴击值、周围每敌人加剧效果（上限 +120%/+90%/+60%）、创伤状态护甲减伤穿透、腐蚀伤害加成转恶化伤害；以及 6 条「基础特性新增基础特性槽位」（本源 / 奋进 / 守己 × 卓越及以下 `-60–-55%`、稀有及以下 `-35–-30%`）。
- **特殊随机词缀 47 条**：10 条无英雄限定（3 条「人造月亮：本源/守己/奋进」基础特性新增特殊追忆槽位、至臻及以下、属性减少 60%、基础特性最高级获额外词缀；「第二意志的乱絮」；4 条「过激进化论」；「反作用力之虹」；「夜幕将至」）+ 37 条英雄专属（按「英雄特性限定：{英雄}|{基础特性}」标注）。**药香师｜赛琪｜甘草前调专属 2 条**：`[万灵药的副作用]`（药香瓶附加未选择的药材效果、已选药材及其效果不再生效、-50% 灵药技能效果）与 `[基础药理学抄本]`（额外 +80% 基础药香瓶附加的药材效果）。
- **基础特性槽位显示条件（适用于所有英雄）**：仅当常规三个英雄追忆（本源 / 守己 / 奋进）中带有「基础特性新增基础特性槽位」复苏词缀（6 条：`500101600` / `500101601` 本源、`500101700` / `500101701` 奋进、`500101800` / `500101801` 守己；不含「人造月亮」的「基础特性新增特殊追忆槽位」）时，才显示 0 号基础特性槽位与「追忆复苏」按钮并新增可放入词条对应英雄追忆的位置，基础特性等级随该追忆的特性等级变化；三个追忆都没有该词缀时**不显示**，基础特性默认 1 级。实现：`MemoryLoadout.BaseTraitSlotRevivalSource` / `HasBaseTraitSlotRevivalAffix` / `CanEnableBaseTraitMemory` / `SyncBaseTraitMemory`；角色页在编辑追忆（`CharacterViewModel.OnMemoryEdited`）、切换槽位与导入配置（`ReloadFromState`）时同步：**装上该词缀即自动启用 0 号槽（直接可点击放入 / 编辑追忆，无需额外点击「追忆复苏」按钮），失去该词缀即自动关闭并清空 0 号槽**；「追忆复苏」按钮作为手动开关保留（显隐仍由词缀决定）；槽位卡可见性由 `MemorySlotViewModel.IsVisible` / `Visibility` 控制：槽位区**固定 4 列**（`UniformGrid Columns="4"`），0 号槽平时以 `Visibility.Hidden` 隐藏但仍预留按钮位置，解锁时其余三个按钮不发生位移或宽度收缩。
- **0 号槽严格对应词缀描述**：`MemoryLoadout.MaxRarityForBaseTraitSlotAffix` / `BaseTraitSlotKindFor` / `ValueScaleForBaseTraitSlotAffix` 解析词缀档位与文本 —— **T1（卓越及以下品质）**仅可选「稀有 / 卓越」（隐藏「至臻」），基础与随机词缀数值 ×`0.4`（-60–-55%）；**T2（稀有及以下品质）**仅可选「稀有」（隐藏「卓越 / 至臻」），数值 ×`0.65`（-35–-30%）；追忆种类按词缀内的「本源 / 守己 / 奋进」切换（槽位卡定义、图标与编辑弹窗同步）。切换或失去词缀时 `SetBaseTraitMemoryEnabled` 自动钳制稀有度、重建对应种类并更新数值倍率；编辑弹窗稀有度选项按 `AllowedRarityHint` 显示上限说明并隐藏超出档位的按钮，同时禁止点选。
- **统一计算入口（`MemoryRevivalCalculator`，2027-01-02 全量接入）**：`CalculatorComputation.Compute` 按 `HeroTraitSnapshot.SelectedRevivalAffixId` 评估当前唯一生效词条，将可折算数值注入本轮 `BuildAffixList` 副本（来源「角色 · 追忆复苏 · {词条名}」，满 roll / 按计算页勾选折算），由既有属性、伤害、持续、祝福、召唤物等解析器结算并保留来源明细；专有乘区单独带入（爆裂 / 爆裂术的 `BurstRevivalModifier`、腐蚀加成转恶化伤害）。覆盖等级分 4 类：`FullyCalculated`（完全数值化）、`PartiallyCalculated`（静态数值折算 + 触发型机制说明）、`AlreadyHandledElsewhere`（已由英雄特性 / 0 号基础特性槽位 / 特殊技能等专用模块结算，避免重复计入）、`MechanismOnly`（纯机制改写，登记说明）。条件型按计算页对应勾选项生效（生命或护盾 ≥ 50%、怪物被冰结 / 创伤、最近释放核心技能、哨卫与引导除外），与工程其他条件词缀的「常驻生效」口径一致。
- **「震怒高吼」（`500200200`）与爆裂口径（用户口径，必须遵守）**：爆裂 / 爆裂术的期望伤害不乘暴击期望，触发频率只看爆裂本身冷却上限（`1 ÷ 有效冷却`）与追忆复苏额外触发，**不考虑主技能击中频率与暴击率**；「震怒高吼」的「额外触发一次爆裂（冷却 0.3 秒）」基础冷却与爆裂本体相同，**同样吃冷却回复加成**：`BurstRevivalModifier.ExtraTriggersPerCooldown = 1`，额外频率 = `1 ÷ 爆裂有效冷却`（例如冷却回复后有效冷却 0.215 秒 → +4.65 次/秒，而非固定 `1 ÷ 0.3 = 3.33 次/秒`）；「额外 -20% 爆裂伤害」按单次伤害 ×0.8 折算。
- **帮助手册规则**：追忆复苏随主线解锁，在主城【皎洁月弦·辛西娅】处复苏；分新月（初生）、弦月（盈亏、初生）、满月（盈亏、曜升、初生及初生：月相）；盈亏提升基础属性数值、曜升提升固有词缀等阶、初生额外添加一条复苏词缀（定向材料「月相」有概率定向添加）；各模块成功概率互不影响；可再次复苏并从初始状态重新随机，可选择保留复苏前或复苏后结果；有复苏次数上限，消耗随次数增加且达上限后不再增加；选择保留原结果同样消耗材料与次数；**角色最多安装一枚已复苏的英雄追忆**；满月复苏使用定向材料且未获得复苏词缀（月相）时，追忆变为绑定状态。

## 9. 技能武器要求与双持轮流攻击（用户口径 2027-01-02）

- **武器要求匹配**：`Skill.WeaponRestriction`（`skills.json` 的 `weaponRestriction`，41 种文本）必须与实际装备武器匹配，装备类型取 `EquipmentDefinition.Name`（如「单手剑」「双手斧」「弓」），由 `AttackWeaponSnapshot.Capture` 采集到快照的 `WeaponType` / `Category`。`WeaponRestrictionRules.Evaluate` 展开泛称：「剑」= 单手剑 + 双手剑、「斧」= 单手斧 + 双手斧、「锤」= 单手锤 + 双手锤、「枪」= 手枪 + 火枪、「炮」= 火炮、「远程武器」= 弓 + 弩 + 火枪 + 火炮 + 手枪，其余按装备类型精确匹配；「空手」为独立标记。「长杖」「杖」为多余分类（2027-01-02 删除，不展开）。
- **法术技能永远没有武器类别限制（用户口径 2027-01-02）**：带「法术」标签的技能（`Skill.IsSpellSkill`）不应有 `WeaponRestriction`；若数据中再次出现（例如抓取脚本重新生成 `skills.json` 带回官方错误），`WeaponRestrictionRules.Evaluate(..., isSpellSkill: true)` 直接判定为**官方失误**（`SkillWeaponRequirementResult.IsOfficialError = true` / `OfficialErrorNote`），**忽略该限制、不归零伤害**，并在计算页核心行「计算口径」提示中显示「官方失误：…」。已把唯一命中该情况的「月之黎明」（原 `限定法杖、长杖、手杖、魔杖、剑`）在 `skills.json` 中注释停用。
- **双持两把都要符合**：非「限定双持 …」的武器要求下，双持时主手与副手两把武器**都必须**属于允许类型；带「限定双持 …」时必须同时装备两把单手武器且均符合。未装备武器时仅允许集合含「空手」才可用。
- **技能仍可触发、伤害归零**：武器不符合时**不从可选技能列表移除**（`CanTrigger = true`），但没有可用的伤害触发机制（`HasDamageTrigger = false`），所选技能的基础点伤、核心「每次 / 每秒击中伤害」与秒伤全部归零（`CalculatorComputation.ZeroBasicFlat`、`DpsCalculator.NoDpsForWeaponRestriction`、`AddMenuConfigRows` 显示 `0` 并附原因提示）。位移技能本就不计算 DPS，保留原「位移技能不计算每秒伤害」口径。武器类型未知的旧快照跳过判定以保持兼容。
- **双持主副手轮流攻击**：`DualWieldAttackRules` + `AffixStatCalculator.CalcAttackSpeedRow` 实现：一轮 = 主手 1 次 + 副手 1 次，轮耗时 = 1/主手自身基础攻速 + 1/副手自身基础攻速，总攻击频率 = `2ab/(a+b)`（各自含局部「该装备攻击速度」后的调和平均 × 2）；每次命中基础点伤取主副手平均值（各占 50% 命中次数）。两把武器基础攻速相同时与旧「双持平均」一致。核心天赋「合力」或传奇「附加 N% 副手武器伤害至主手武器最终伤害」生效时副手不参与轮流攻击，仅按 N% 附加副手基础伤害，攻速只取主手。

## 10. 生命 / 护盾返还间隔额外加成叠乘（用户口径 2027-01-02）

- `RecoveryCalculator.CollectRegainInterval` 解析「额外 -N% 生命返还间隔 / 护盾返还间隔 / 返还间隔」，多条之间**按叠乘结算**：`间隔 = 0.5 × Π(1 + 额外% ÷ 100)`（下限由 `GameConstants.RegainIntervalMinSeconds` 保护）。例如「额外 -16%」与「额外 -50%」叠乘为 `0.5 × 0.84 × 0.5 = 0.21 秒`，等效 `-58%`，**不是**百分点加算的 `-66%`（后者会算出 0.17 秒）。「先古憎恶」同步到生命返还间隔的额外加成同样按叠乘。
- 明细贡献必须标为 `StatAffixContributionKind.Extra`（不是 `Percent`），使 `AffixContributionDetailViewModel.FromStatAffix` 设 `IsMultiplicativeValue = true`；`DetailContributionGroupViewModel` 对全为百分比的额外加成组显示叠乘等效百分比 `-58%`，并在 `SummaryHint` 中列出 `0.84 × 0.5 = ×0.42` 的叠乘过程；普通百分比仍按百分点相加。
- **「先古憎恶」同步的护盾返还间隔减益属于「生命返还间隔」子类来源**：`CustomLabel` 仍为「生命返还间隔」，与其他生命返还间隔条目同组一起叠乘（不另起「先古憎恶·生命返还间隔」分组），明细 `Text` 加「先古憎恶（护盾返还间隔同步至生命返还间隔）：」前缀标明来源；上限 -65% 由 `ResolveInterval` 控制。
- **「生命通道」核心天赋（24 点，用户口径 2027-01-02）**：「生命返还量翻倍」作用于**最终返还的生命值 ×2**（`lifeRegainPerSecond` 末尾乘 `lifeChannelFactor = 2`），**不是**把「生命返还」属性数值翻倍，因此不受「生命返还」属性 30% 封顶限制（先封顶 30%，再对最终返还量 ×2，等效 60%）。「生命返还仅在生命小于 50% 时生效」由 `RecoveryCalculator.Calculate` 的 `isLifeOrShieldAtLeastHalf` 参数控制（配置页勾选「生命或护盾≥50%」时不生效）。明细中作为独立项 `生命通道 · 最终返还量×2`（`StatAffixContributionKind.Extra`, `+100%` / `×2`）列示，并在 `PercentSubText` / `FormulaHint` 中注明「× 生命通道 2」。
- **已损失生命百分比（配置页可手动调整，2027-01-02 用户口径）**：生命返还与「每秒回复 (12-15)% 已损生命」折算时，已损失生命按**未封印生命的 50%** 估算（旧口径为最大生命 80%）。`BuildState.LostLifePercent`（0~100，默认 `GameConstants.DefaultLostLifePercent = 50`）→ 配置页「角色状态 · 已损失生命」输入框 `ConfigViewModel.LostLifePercentText` → `CalculatorComputationInput.LostLifePercent` → `RecoveryCalculator.Calculate(lostLifePercent)`，并随 BD 存档 `BuildDataTransfer.ConfigurationSnapshot.LostLifePercent` 读写。护盾返还与「每秒回复已损护盾」仍按最大护盾的 80%（`GameConstants.ShieldLostPoolRatio`）。明细 `PercentSubText` 显示「已损比例 {lostLifePercent}% × 未封印生命 {unreservedLife}」，公式提示与生命回复 tooltip 同步。
