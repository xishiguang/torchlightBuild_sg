# 目录结构 / 技能 / 装备 / 装备词缀数据

从 AGENTS.md 拆出的数据结构与数据来源规则；修改数据或装备/技能库前阅读。

## 2. 目录结构

> **本机工作位置（2026-12-27 起）**：所有 TorchlightBuild 相关内容以后只在本机 `D:\Game\GameMaker` 下操作和处理，不再向桌面输出，也不使用旧的 `C:\Users\admin\apps\torchlightBuild_sg` 工作副本。
> - 程序：`D:\Game\GameMaker\TorchlightBuild.App.exe`
> - 源码：`D:\Game\GameMaker\源码\TorchlightBuild_sg`
> - 分类页面 / 工作档案 / 界面预览：`D:\Game\GameMaker\分类`
> - 构建与发布记录：`D:\Game\GameMaker\构建`

```
torchlightBuild_sg/
├─ AGENTS.md                         # 本文件（开发规则，最高优先级）
├─ README.md
├─ 计算模板/法系纠缠（T2）.json               # 标准验证 BD 模板（见 1.1 节，新功能验证与计划默认基线）
├─ TorchlightBuild.sln
├─ docs/                          # 工作档案分类页（分类.md）与每日档案（工作档案/YYYY-MM-DD.md）
├─ src/
│  ├─ TorchlightBuild.Core/          # 核心：模型 + 计算（无 UI 依赖）
│  │  ├─ BuildState.cs               # 角色可调输入（INotifyPropertyChanged）
│  │  ├─ GameConstants.cs            # 基础常数表（规则见第 6 节）
│  │  ├─ StatKeys.cs                 # 属性键常量（“同名”判定依据）
│  │  ├─ Results.cs                  # BuildResult / SurvivalResult / DamageResult
│  │  ├─ Calculation/                # BuildCalculator / SurvivalCalculator / DamageCalculator / 公式与怪物表
│  │  ├─ Affix/                      # ★ 词条库（见第 5 节）
│  │  ├─ Memories/                   # ★ 追忆（见第 8 节）
│  │  ├─ Items/BuildAffixList.cs     # 计算页词缀总览收集器
│  │  ├─ Items/AffixCatalog.cs       # 词缀库页词缀总览 + 搜索（见 8.5）
│  │  ├─ Heroes/                     # ★ 英雄与英雄特性（见第 7 节；SageTraitRules.cs = 药香师数值与计算规则，见 7.12）
│  │  ├─ Talents/                    # ★ 天赋板与天赋树（6「……之神」+ 24 进阶板；TalentTree / TalentAllocation 见 7.7）+ 天赋词缀库 TalentAffixDefinition / TalentAffixLibrary
│  │  ├─ Skills/                     # ★ 技能库（主动 214 / 辅助 468 / 被动 55）+ SkillLoadout + SkillSupportRules（辅助兼容，见第 10 节）
│  │  ├─ Equipment/                  # ★ 装备物品库（基础装备 + 基础词条，见第 11 节）与装备词缀库（打造词缀库：前缀 / 后缀全 T 阶 + 基础词缀 + 侵蚀基底，见第 12 节）
│  │  ├─ Divinities/                 # ★ 神格：DivinitySlateDatabase / 24 格棋盘 / 6 类非传奇 / 7 传奇 / 190 核心 / 复制结算；NetherKingDivinity* 词缀库与 3 孔位装载（见 7.11）
│  │  ├─ Prisms/                     # ★ 异度棱镜 / 逆像：范围形状、词缀 / 特殊核心、3 孔位实例、装载与校准、天赋板规则上下文（见 7.8）
│  │  ├─ PactSpirits/                # ★ 契灵与命运：PactSpiritDefinition / Database / Loadout / PactContractNodeDefinition；DestinyDefinition / Database / DestinyRules（见 7.10）
│  │  └─ Data/heroes.json, memories.json, talents.json, skills.json, equipments.json, equipment_affixes.json, nether_kings_divinity.json, divinity_slates.json, ethereal_prism.json, pactspirits.json, destinies.json, memory_revival.json  # 内嵌资源（tlidb 抓取）
│  └─ TorchlightBuild.App/           # WPF 界面
│     ├─ MainWindow.xaml             # 顶栏（品牌 + Tab）+ 内容区 + 状态栏
│     ├─ Themes/                     # Colors / Art（矢量图标 / 魔纹底 / 光效）/ Controls / Templates
│     ├─ Services/AssetImages.cs     # 头像 / 特性图标 / 追忆图标 / 天赋板头像 / 天赋节点与核心图标 / 技能图标（pack URI 资源，带缓存）
│     ├─ Assets/Heroes/              # 英雄头像 PNG + Traits/ 特性图标 PNG（脚本生成）
│     ├─ Assets/Memories/            # 追忆图标 PNG（脚本生成）
│     ├─ Assets/Talents/             # 天赋板头像 PNG（30 张）+ Nodes/ 节点图标（121 张）+ Core/ 核心天赋图标（132 张），脚本生成
│     ├─ Assets/Skills/              # 技能图标 PNG（脚本生成，695 张）
│     ├─ Assets/Prisms/              # 异度棱镜 / 逆像图标 PNG（25 张，脚本生成）
│     ├─ Assets/Pactspirits/         # 契灵图标 PNG（116×192，脚本生成；当前 179 张，2 个 CDN 缺图）
│     ├─ Assets/Destinies/           # 命运图标 PNG（128×128，脚本生成）
│     ├─ Assets/DivinitySlates/      # 神格石板图标 PNG（36 张底材形状 + 7 张传奇石板，脚本生成）
│     ├─ ViewModels/                 # MainViewModel、各页签 VM
│     └─ Views/                      # CharacterView / EquipmentView / SkillView / TalentView / DivinitySlatesView / PactSpiritView / AffixLibraryView / CalculatorView / PlaceholderView
├─ tools/fetch_tlidb_heroes.py       # 抓取 tlidb 英雄数据 → heroes.json + PNG 图标
├─ tools/fetch_tlidb_memories.py     # 抓取 tlidb 追忆数据 → memories.json + PNG 图标
├─ tools/fetch_tlidb_talents.py      # 抓取 tlidb 天赋板数据 → talents.json + 天赋板头像 PNG
├─ tools/fetch_tlidb_talent_trees.py # 解析 tlidb 天赋板详情页 SVG 天赋树 → talents.json(tree) + 节点 / 核心图标 PNG（支持 --offline）
├─ tools/fetch_tlidb_skills.py       # 抓取 tlidb 技能数据 → skills.json（主动 / 辅助 / 被动，见第 10 节）
├─ tools/fetch_tlidb_skill_icons.py  # 下载 skills.json 里的 iconUrl → Assets/Skills/*.png（64px 量化 PNG）
├─ tools/fetch_tlidb_equipments.py   # 抓取 tlidb Craft 页 → equipments.json（38 种装备类型的基础装备 + 基础词条，见第 11 节）
├─ tools/fetch_tlidb_equipment_affixes.py # 抓取 tlidb 38 个装备详情页「打造」页签 → equipment_affixes.json（装备词缀库，见第 12 节）
├─ tools/fetch_tlidb_nether_kings_divinity.py # 抓取 tlidb 冥王的神格页 → nether_kings_divinity.json + Assets/Divinities/*.png
├─ tools/fetch_tlidb_divinity_slates.py # 抓取 tlidb 神格石板页 / 6 类详情 / 7 传奇详情 → divinity_slates.json + Assets/DivinitySlates/*.png
├─ tools/fetch_tlidb_ethereal_prism.py # 抓取 tlidb 异度棱镜 / 范围页 / 校准帮助手册 / 22 个特殊核心页 → ethereal_prism.json + Assets/Prisms/*.png
├─ tools/fetch_tlidb_pactspirits.py # 抓取 tlidb 契灵列表与 114 条战斗契灵详情 → pactspirits.json + Assets/Pactspirits/*.png（支持 --offline）
├─ tools/fetch_tlidb_destinies.py # 抓取 tlidb 命运列表与帮助手册 → destinies.json + Assets/Destinies/*.png（支持 --offline）
└─ tests/TorchlightBuild.Core.Tests/ # xUnit 测试（公式 + 词条库 + 英雄特性 + 追忆 + 词缀总览 + 天赋板 + 天赋树与加点 + 技能库 + 装备物品库 + 装备词缀库 + 冥王神格 + 异度棱镜 + 契灵 / 命运）
```


## 10. 技能库（主动 / 辅助 / 被动）

> 数据来源：[tlidb.com/cn/Active_Skill](https://tlidb.com/cn/Active_Skill)、[Support_Skill](https://tlidb.com/cn/Support_Skill)、[Passive_Skill](https://tlidb.com/cn/Passive_Skill)、[Magnificent_Support_Skill](https://tlidb.com/cn/Magnificent_Support_Skill)、[Noble_Support_Skill](https://tlidb.com/cn/Noble_Support_Skill) 的列表页与全部技能详情页；辅助兼容规则补充自 [TLI Companion](https://tlicompanion.com/data) 实测的 `skill-stones` / `supports` 表（底层为 tli-dps-calc 数据）。
> 抓取脚本：`tools/fetch_tlidb_skills.py`（带缓存 `tools/.cache/skills/`，支持 `--offline`）→ `skills.json`；`tools/fetch_tli_skill_compat.py` 写入 `gameTags` / `supportNeeds` / `supportExcludes` / `boundSkillId`（缓存 `tools/.cache/tli_skill_compat/`，支持 `--offline`）；`tools/fetch_tlidb_skill_icons.py` 下载 695 张图标。刷新顺序：tlidb 技能 → TLI 兼容 → 图标 → `dotnet test`。
> 规则调整必须同步本节、Core 代码注释与 `SkillDatabaseTests` / `SkillSupportRulesTests` / `SkillLoadoutTests`。

### 10.1 三个技能库与数量

| 技能库 | `SkillKind` | 类型标签 | 数量 | 收录等级 | tlidb 列表页 |
| --- | --- | --- | --- | --- | --- |
| 主动技能库 `SkillDatabase.ActiveSkills` | `Active` | `主动` | 214 | 1 ~ 21 | Active_Skill |
| 辅助技能库 `SkillDatabase.SupportSkills` | `Support` | `辅助` | 468 = 普通 155 + 华贵 148 + 崇高 165 | 1 ~ 40 | Support_Skill + Magnificent_Support_Skill + Noble_Support_Skill |
| 被动技能库 `SkillDatabase.PassiveSkills` | `Passive` | `被动` | 55 | 1 ~ 40 | Passive_Skill |

- `SkillDatabase.AllSkills` = 主动 → 辅助 → 被动（各自保持 tlidb 列表页顺序；华贵 / 崇高附加在普通辅助之后），共 **737 个**；`id`（tlidb slug，如 `Leap_Attack` / `Multiple_Projectiles` / `Fearless` / `Focused_Shot_Aspire_Magnificent`）全局唯一。
- **等级范围**：主动技能收录 **1 ~ 21 级**（`SkillRules.ActiveMaxLevel = 21`；页面 22 ~ 40 级不收录）；辅助 / 被动收录 **1 ~ 40 级**（`SupportMaxLevel = 40`、`PassiveMaxLevel = 40`）。
- **固定描述技能**：页面没有可用等级成长表的技能不提供逐级数值，`levels` 为空数组（`HasLevels == false`）——主动 11 个（`Defensive_Buffer`、`Charging_Warcry`、`Summon_Grim_Phantom`、`Thundercloud_Surge`、`Gold_Rush`、`Withering_Payback`、`Vendetta`、`Endless_Vendetta`、`Stasis_Vault`、`Supreme_Descent`、`Selves_of_All_Realms`）、普通辅助 3 个（`Cost_Conversion`、`Resilient`、`Thrive_in_Adversity`）、华贵 / 崇高专属辅助 313 个（页面「成长 /3」为 Tier / name 档位表，不映射 1 ~ 40 级）、被动 0 个；说明保存在 `simpleText` / `detailsText`。
- `SupportType`：`Normal` 155 / `Magnificent` 148 / `Noble` 165；专属辅助均无等级成长。

### 10.2 标签与辅助兼容规则（必须遵守）

- 每个技能的 `Tags` = **页面列表页的原生标签**（保持页面顺序、去重）+ **类型标签**（主动 / 辅助 / 被动；`SkillRules.ActiveTag` / `SupportTag` / `PassiveTag`）；每个技能必须恰好带一次自己的类型标签。全部技能合并后仍是 46 种页面标签。
- 查询：`HasTag` / `FindByTag`（主动 → 辅助 → 被动顺序；`FindByTag("主动")` = 214、`FindByTag("辅助")` = 468、`FindByTag("被动")` = 55、`FindByTag("法术")` = 147、`FindByTag("召唤")` = 31、`FindByTag("投射物")` = 63、`FindByTag("光环")` = 48）。
- **兼容字段（TLI 实测）**：`GameTags` 是主动 / 被动技能的游戏数值标签；`SupportNeeds` 是辅助可连接的需求标签组（OR 组、组内全部标签 AND）；`SupportExcludes` 是排除组（任一组全部命中即不可辅助）。
- **可辅助判定（`SkillSupportRules.CanSupport`）**：目标必须为主动 / 被动、辅助必须为 `Support`；先判断 `BoundSkillId`（非空时只允许该唯一目标技能）；否则若 `SupportNeeds` 与目标 `GameTags` 均有数据，要求至少命中一个 needs 组且不命中任何 excludes 组；数据缺失时回退为「辅助页面原生标签（去掉类型标签）全部出现在目标 Tags 中」。
- **华贵 / 崇高专属辅助**：`supportType` 记录来源；名称前缀（「：」前）能对应唯一主动 / 被动技能时写入 `boundSkillId`（当前 305 个），例如 `Focused_Shot_Aspire_Magnificent` → `Focused_Shot`、`Summon_Thunder_Magus_Lightning_Ward_Magnificent` → 被动 `Summon_Thunder_Magus`；另 8 个「智械 / 模组化」专属辅助没有单个技能前缀，继续使用 TLI needs 规则。
- **未强制规则**：华贵 / 崇高的第 3 / 第 5 固定辅助栏位限制（TLI `permittedSlots`）与 `addsTags` / `removesTags` 暂未参与装配；技能页当前所有辅助槽仍按能量列显示。

### 10.3 数据结构（`Core/Skills/`）

- `Skill`（`Skill.cs`）：`Id`、`Name`、`Kind`、`KindTag`、`MaxLevel`、`Tags`、`IconUrl`、`SimpleText`、`DetailsText`、`Stats`、`PrimaryAttributes`、`Levels`、`HasLevels`、`WeaponRestriction`、`MinionSkills`；新增 `SupportType`、`IsMagnificentSupport` / `IsNobleSupport` / `IsSpecialSupport`、`GameTags`、`SupportNeeds`、`SupportExcludes`、`BoundSkillId` / `HasBoundSkill`。
- `Stats` / `Levels` 结构不变；`Levels` 对专属辅助为空；`TextAt(level)` 对固定描述技能回退到 `DetailsText` / `SimpleText`。
- `SkillSupportRules`：集中实现 `CanSupport(target, support)`（needs OR-of-AND、excludes、boundSkillId、标签回退）。
- `SkillLoadout`：主动 5 行 + 被动 4 行、每行 1 主技能 + 5 辅助槽；`SetSupport` 除类型 / 同组去重外，在主技能存在且不兼容时抛 `ArgumentException`；`SetSkill` 切换非空主技能时保留兼容辅助、清理不兼容辅助；`SetSkill(null)` 清空本行辅助；`SetSupport` 不强制第 3 / 第 5 槽位限制。
- `SkillDatabase`：`Default` / `FromJson` / `Find` / `ByKind` / `FindByTag`；来源新增 `MagnificentSupportSource` / `NobleSupportSource`；加载时写入 `SupportType` / `GameTags` / `SupportNeeds` / `SupportExcludes` / `BoundSkillId`。
- 图标：`Skill.IconFileName` 取 `IconUrl` 末段换 `.png`，`tools/fetch_tlidb_skill_icons.py` 生成 695 张 64px PNG 到 `App/Assets/Skills/`。
- **能量**：主动行辅助槽 `0 / 10 / 15 / 50 / 100`，被动行 `10 / 10 / 15 / 50 / 100`；上限 = 430 + 角色等级。
- **测试**：`SkillDatabaseTests`（214 / 468 / 55、普通/华贵/崇高计数、737 总数、固定描述 316 个辅助、标签计数、来源）、`SkillSupportRulesTests`（需求/排除组、专属绑定、loadout 拒绝与切换清理）、`SkillLoadoutTests`（类型、同组去重、能量、兼容切换）、`SkillSearchTests` 等；合计 **894 项**。


## 11. 装备物品库（基础装备与基础词条）

> 数据来源：[tlidb.com/cn/Craft](https://tlidb.com/cn/Craft) 的「词缀」页签主表（列 = 词缀效果 / 来源 / 类型）。
> 刷新：`python tools/fetch_tlidb_equipments.py`（带缓存 `tools/.cache/Craft.html`，支持 `--offline`）→ 产出 `Core/Data/equipments.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.equipments.json`，约 223 KB）。
> 规则调整必须同步本节、Core 注释与 `EquipmentDatabaseTests`。

### 11.1 收录范围

- 本次只构建 **38 种装备类型** 的基础装备（11 个分类，顺序固定）：
  - 单手（10）：爪 / 匕首 / 单手剑 / 单手锤 / 单手斧 / 法杖 / 灵杖 / 魔杖 / 手杖 / 手枪；
  - 双手（9）：双手剑 / 双手锤 / 双手斧 / 锡杖 / 武杖 / 弓 / 弩 / 火枪 / 火炮；
  - 头部（3）：力量头部 / 敏捷头部 / 智慧头部；胸甲（3）：力量胸甲 / 敏捷胸甲 / 智慧胸甲；
  - 手套（3）：力量手套 / 敏捷手套 / 智慧手套；鞋子（3）：力量鞋子 / 敏捷鞋子 / 智慧鞋子；
  - 盾牌（3）：力量盾牌 / 敏捷盾牌 / 智慧盾牌；
  - 项链 / 戒指 / 灵戒 / 腰带（各 1）。
- 只读取 Craft 页主表中 **类型 = 基础词缀** 的行（「读取物品的基础词条，形成基础装备」）：每个装备类型形成一件「基础装备」= 装备类型 + 该类型全部基础词条（保持页面顺序）。
- **不收录**：侵蚀基底、初阶 / 进阶 / 至臻前后缀、传奇装备词缀（如「飞鸟」「混乱终焉」等）、序列词缀，以及追忆 / 神格 / 魂烛 / 追随者等其他表；通用词条库（`AffixSeedData`，占位示例）与追忆词缀库（`memories.json`）保持原样。

### 11.2 数据结构（`Core/Equipment/`）

| 文件 | 职责 |
| --- | --- |
| `EquipmentCategory.cs` | `EquipmentCategory` 11 个分类枚举 + `EquipmentCategories`（`All` / `DisplayName` / `TryParse`） |
| `EquipmentAffixRange.cs` | 基础词条的一个数值项：`Min` / `Max` / `Percent`、`HasRange`、`ValueAt(ratio)`、`FormatNumber` |
| `EquipmentBaseAffix.cs` | 一条基础词条：`Id`（`equipment.{装备id}.base.{modifierId}`）、`ModifierId`（tlidb `data-modifier-id`）、`Tier`（0 / 1 / 2，`TierLabel` = T0 / T1 / T2）、`Text` / `Lines`、`Ranges`、`HasNumeric` / `HasRange` |
| `EquipmentDefinition.cs` | 一件基础装备：`Id`（英文名小写连字符，如 `claw` / `str-helmet`）、`Name`、`EnglishName`、`Category`、`BaseAffixes`、`FindBaseAffix(modifierId)` |
| `EquipmentDatabase.cs` | 读取内嵌 `Data/equipments.json`：`Default` / `FromJson` / `LoadEmbedded`、`Equipments` / `Categories` / `AllBaseAffixes`、`Find` / `FindByName` / `ByCategory` / `FindBaseAffix` / `FindBaseAffixByModifierId` |
| `EquipmentLoadout.cs` | 装备页三栏数据：`EquipmentInstance`（`InstanceId` + `Definition`、备注名 `RemarkName` / `HasRemarkName` / `SetRemarkName`、`DefaultDisplayName` 原名、`DisplayName` 优先备注名）与 `EquipmentLoadout`（`SlotCount = 10`、`SlotNames`、`CategoriesForSlot` / `IsCategoryAllowed` 部位兼容、`Library` 装备库、`Add` / `Remove` / `ClearLibrary`、`GetEquipped` / `EquippedCount` / `CandidatesForSlot`、`Equip`（同槽原装备退回装备库）/ `EquipAuto`（优先空槽再替换）/ `Unequip`） |

- 共 **38 件基础装备、785 条基础词条**（与 tlidb Craft 页主表各类型的「基础词缀」行数一致）：爪 20 / 匕首 20 / 单手剑 20 / 单手锤 20 / 单手斧 20 / 法杖 19 / 灵杖 18 / 魔杖 18 / 手杖 19 / 手枪 19 / 双手剑 23 / 双手锤 24 / 双手斧 23 / 锡杖 21 / 武杖 23 / 弓 23 / 弩 22 / 火枪 22 / 火炮 23 / 力量头部 22 / 敏捷头部 24 / 智慧头部 21 / 力量胸甲 20 / 敏捷胸甲 22 / 智慧胸甲 20 / 力量手套 18 / 敏捷手套 21 / 智慧手套 18 / 力量鞋子 18 / 敏捷鞋子 21 / 智慧鞋子 18 / 力量盾牌 17 / 敏捷盾牌 17 / 智慧盾牌 17 / 项链 25 / 戒指 28 / 灵戒 24 / 腰带 17。
- 英文名与装备 id 取自 tlidb 英文站 Craft 页（按 modifier-id 集合与中文页一一对应）：爪 = Claw、法杖 = Wand、灵杖 = Rod、魔杖 = Scepter、手杖 = Cane、锡杖 = Tin Staff、武杖 = Cudgel、火炮 = Fire Cannon、力量头部 = STR Helmet、灵戒 = Spirit Ring 等。
- **档位**：tlidb 原始档位 `tier0 / tier1 / tier2` → `Tier` 0 / 1 / 2（`TierLabel` = T0 / T1 / T2；全库分布 tier0 188 · tier1 193 · tier2 404）。基础词条每条只出现一次，不是同一词条的多个档位区间（与 `AffixDefinition` 的 5 个 t 阶不同）。
- **文本**：`Text` 为纯文本（去标签、保留 `<e>` 链接文字、`<br/>` → `\n`、`&ndash;` 统一为 ASCII `-`），`Lines` 为按行拆分结果；全库 56 条多行词条（如双手剑「暴击幸运\n(-50--40)% 暴击值」）。
- **数值项**：每个 `<span class="text-mod">` 解析为一个 `EquipmentAffixRange`：`+(20-24)%` → `Min` 20 / `Max` 24 / `Percent` true；`+(54-74)` → `Min` 54 / `Max` 74 / `Percent` false；`(-50--40)%` → 负区间；固定值（`+1`、`10`、`+100%`）`Min = Max`、`HasRange` false；`Percent` = 该 text-mod 之后紧跟 `%`。全库 923 个数值项（其中 457 个百分比、726 个波动区间）；29 条纯文本词条（如「免疫冰结」）`Ranges` 为空。
- **接入现状**：基础装备（38 件 / 785 条基础词条）已用于装备页「新增打造装备」的基底选择并进入装备实例与计算页「装备」来源词缀列表（文本解析链路参与计算）；基础词缀已进入「词缀库」页（装备词缀 2534 条，见 8.5）。**尚未完成**：基础词条尚未映射到 `StatKeys` / `AffixKind` / `AffixValueType`（未折算为 `AffixLibrary` 可聚合词条）；侵蚀基底与装备赋能尚未在装备页完整接入 / 折算待后续。


## 12. 装备词缀库（打造词缀库：前缀 / 后缀全 T 阶 + 基础词缀 + 侵蚀基底）

> 数据来源：[tlidb.com/cn/STR_Shield#力量盾牌打造](https://tlidb.com/cn/STR_Shield#力量盾牌打造) 这类 **装备类型详情页「打造」页签**（38 个装备类型页，清单与 `fetch_tlidb_equipments.CATEGORIES` 共用；页面 slug = 英文名把空格换成下划线，如 `STR_Shield`）。
> 刷新：`python tools/fetch_tlidb_equipment_affixes.py`（缓存 `tools/.cache/equip/<slug>.html`，支持 `--offline`）→ 产出 `Core/Data/equipment_affixes.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.equipment_affixes.json`，约 3.8 MB）。
> 规则调整必须同步本节、Core 注释与 `EquipmentAffixDatabaseTests`。

### 12.1 数据来源与收录范围

- 每个装备类型详情页的「打造」页签包含四类词缀：
  - **前缀 / 后缀**（两张表，列 = T / Modifier / Lv / Wt / Library）：每条词缀是一个 **T 阶阶梯**（T0+ → T0 → T1 … T7；页面默认只显示 T1，勾选 **Show All** 才显示全部 T 阶——HTML 中全部行都在，脚本直接读取全部 `data-tier` 行）；`Library` 列 = **词缀库**：初阶词缀 / 进阶词缀 / 至臻词缀。
  - **基础词缀**（卡片）：单档基础词缀（档位取 tier class：T0 / T1 / T2），没有词缀库与 Lv / Wt；与第 11 节 `equipments.json` 的 `baseAffixes` 完全一致（同 id / modifierId / tier / text / ranges）。
  - **侵蚀基底**（卡片）：单档侵蚀基底词缀（T0），没有词缀库与 Lv / Wt。
- 38 个装备类型 × 四类词缀 = **2534 条词缀、10868 个 T 阶**：
  - 前缀 713 条（5049 阶）· 后缀 684 条（4682 阶）· 基础词缀 785 条（785 阶）· 侵蚀基底 352 条（352 阶）；
  - 按词缀库：初阶词缀 520 条（4351 阶）· 进阶词缀 455 条（3336 阶）· 至臻词缀 422 条（2044 阶）；
  - T 阶分布（前缀 / 后缀）：T0+ 1396 · T0 1396 · T1 1389 · T2 1286 · T3 1044 · T4 868 · T5 804 · T6 803 · T7 745；词缀族档位数分布：9 档 744 · 8 档 59 · 6 档 65 · 5 档 177 · 4 档 241 · 3 档 103 · 2 档 7 · 1 档 1。
- **不收录**：传奇装备 / 已侵蚀传奇装备页签、装备赋能（能量核心）表；基础词缀与侵蚀基底只在各自卡片中收录一次。

### 12.2 词缀族（一个词缀 = 若干 T 阶）的归并规则

tlidb 打造页的两张表把同一词缀的各个 T 阶按顺序逐行列出（T 阶不重复），但 `modifierId` 编号不总是规整（例如 0+ 档的编号前段与 T0~T3 不同、低 T 阶文本会少一行「额外 +X% 伤害」）。脚本按**页面顺序**把相邻行归并成词缀族：

- 下一行 **T 阶未在当前族出现**，且（**文本模板相同** 或 **modifierId 前段相同**（`modifierId[:-2]`，tlidb 编号末 2 位为 T 阶编码：80 = 0+、00 = 0、01~07 = 1~7））→ 并入当前族；
- 否则另起一族（例如同一模板在页面上重复列出两组时，T 阶会重新从 0+ 开始）。
- 校验：族内 T 阶必须严格由好到差、不重复；同一族的 `Library` 必须一致（否则抛错）。

特殊情形（均有测试）：
- `0+` 与 `T0~T3` 的 `modifierId` 前段不同（如匕首 后缀「护盾返还」：0+ = `140081780`，0~3 = `140080904`~`140080907`）→ 按模板相同并入同一族；
- 低 T 阶文本少了「额外 +X% 伤害」一行（如戒指 至臻前缀「坚韧祝福层数上限」：T0+ / T0 带额外伤害、T1 不带）→ 按 `modifierId` 前段相同并入同一族；
- 只有 T0+ / T0 两档、没有 T1 的词缀（如戒指 后缀「对冰封的敌人额外 #% 伤害」）；
- 只有 T0 ~ T7、没有 T0+ 的词缀（力量手套 初阶前缀「最大魔力」`140722900`~`140722907`）；
- tlidb 页面上同模板重复列出的 7 组词缀族（力量 / 敏捷 / 智慧胸甲 初阶后缀「生命返还与护盾返还」、敏捷手套 初阶前缀「最大魔力」、力量 / 敏捷 / 智慧鞋子 进阶后缀「攻击与施法速度 / 召唤物攻击与施法速度」）→ 按页面原样保留为两条，id 用各自首档 modifierId 区分（其中一条没有 T1，所以 Craft 页只列了另一条）。

### 12.3 数据结构（`Core/Equipment/`）

| 文件 | 职责 |
| --- | --- |
| `EquipmentAffixEnums.cs` | `EquipmentAffixCategory`（Prefix / Suffix / Base / CorrosionBase）+ `EquipmentAffixCategories`（`All` / `DisplayName` / `IsCraftable` / `TryParse`）；`EquipmentAffixLibraryKind`（Basic / Advanced / Pinnacle）+ `EquipmentAffixLibraryKinds`（`All` / `DisplayName` / `TryParse`） |
| `EquipmentAffixTier.cs` | 一个 T 阶：`Tier`（`0+`、`0`~`7`；基础词缀 / 侵蚀基底为 `0`~`2`）、`TierLabel`（`T0+` 等）、`ModifierId`、`Text` / `Lines`、`Ranges`（复用 `EquipmentAffixRange`）、`Level`（Lv）、`Weight`（Wt）、`HasNumeric` / `HasRange` |
| `EquipmentAffixDefinition.cs` | 一条词缀（词缀族）：`Id`、`Category`、`Library`（`EquipmentAffixLibraryKind?`，前缀 / 后缀非空、基础词缀 / 侵蚀基底为 `null`）、`Template`、`Tiers`（由好到差）、`BestTier` / `TierAt` / `FindTier` |
| `EquipmentAffixSet.cs` | 一个装备类型的词缀库：`Id` / `Name` / `Category` / `Slug` / `SourceUrl`、`Prefixes` / `Suffixes` / `BaseAffixes` / `CorrosionBaseAffixes` / `AllAffixes`（前缀 → 后缀 → 基础词缀 → 侵蚀基底）、`ByCategory` / `ByLibrary` / `PoolOf(category, library)` |
| `EquipmentAffixDatabase.cs` | 读取内嵌 `Data/equipment_affixes.json`：`Default` / `FromJson` / `LoadEmbedded`、`Equipments` / `AllAffixes` / `Find` / `FindByName` / `FindAffix` / `FindByModifierId` / `ByCategory` / `ByLibrary` |

- **id 约定**：词缀 id = `equipment.{装备id}.{prefix|suffix|base|corrosion}.{首档 modifierId}`（基础词缀与第 11 节 `equipments.json` 的基础词条 id 相同）；`modifierId` 全库唯一（10868 个）。
- **字段**：`template` 把文本里的数值项替换为 `#`（百分比保留 `%`）、`<br/>` 换成 ` / `，取最好档（首行）的文本，如 `# 最大生命`、`#% 攻击与施法速度 / #% 召唤物攻击与施法速度`；`text` 为纯文本（`<br/>` → `\n`、`–` 统一为 ASCII `-`）；`ranges` 与第 11 节同口径（`min` / `max` / `percent`，固定值 min = max）。
- 全库 13367 个数值项（百分比 7945 个、波动区间 11393 个）；纯文本 T 阶 53 条（基础词缀 29 · 侵蚀基底 22 · 前缀 1「拥有战意」· 后缀 1「可以获得纽带」）。
- **Lv / Wt**：前缀 / 后缀每个 T 阶带 tlidb 的 Lv（1 ~ 100，3 条「加剧效果」至臻后缀 T0+ 为 1000）与 Wt（0 ~ 6250；T0+ 恒为 0）；基础词缀 / 侵蚀基底没有该列，`level = weight = 0`。
- **校验**：`FromJson` 校验装备 id / 名称 / 分类、词缀 id / 模板 / 词缀库（前缀 / 后缀必须为已知词缀库；基础词缀 / 侵蚀基底不得带词缀库）、T 阶标签不重复、modifierId / text 非空、数值项 min ≤ max、level / weight 非负；装备 id / 名称、词缀 id、modifierId 重复抛 `ArgumentException`。
- **与第 11 节的关系**：基础词缀与 `EquipmentDatabase` 的 `BaseAffixes` 逐条一致（同 id / modifierId / tier / text / ranges）；装备 id / 名称 / 分类 / 顺序与 `EquipmentDatabase.Equipments` 一致。
- **接入现状**：词缀库 2534 条（前缀 713 / 后缀 684 全 T 阶 + 基础词缀 785 + 侵蚀基底 352）已进入「词缀库」页（装备词缀来源，见 8.5）；装备页打造弹窗支持选择前缀 / 后缀（默认 T1，可按词缀库筛选 / 搜索 / 查看全部 T 阶，选择档位与 roll）并写入装备实例，装备词条进入计算页「装备」来源词缀列表（文本解析链路参与计算）；传奇装备词缀 1670 条（固定 1437 + 占位文本候选 233）单独收录于「词缀库」传奇装备来源并进入计算页（T1 普通 / T0 侵蚀两档）。**尚未完成**：词缀尚未映射到 `StatKeys` / `AffixKind`（未折算为 `AffixLibrary` 可聚合词条）；侵蚀基底与装备赋能尚未接入装备页打造 / 未收录。
