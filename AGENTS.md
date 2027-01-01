# AGENTS.md — TorchlightBuild_sg 开发规则与设计约定

> 本文件是开发规则索引。动手前先读本文件；涉及具体机制、数据或 UI 设计时，再按索引阅读 `docs/agents/` 对应文档。
> 规则若有变更，必须同步更新对应文档、代码注释与单元测试。

## 文档索引

| 文档 | 内容 |
| --- | --- |
| [`docs/agents/core-rules.md`](docs/agents/core-rules.md) | 词条库设计、基础数值与公式、英雄特性、追忆 |
| [`docs/agents/ui-conventions.md`](docs/agents/ui-conventions.md) | 界面约定与各页签设计 |
| [`docs/agents/data-libraries.md`](docs/agents/data-libraries.md) | 目录结构、技能库、装备物品库、装备词缀库 |
| [`docs/agents/mechanics.md`](docs/agents/mechanics.md) | 各机制设计、专项口径、历史补丁与验收记录 |
| [`docs/计算页玩家菜单配置.md`](docs/计算页玩家菜单配置.md) | 计算页玩家菜单（分类）与行（指标）配置基线：21 个菜单 / 172 行、同名行复用、新增行口径、未实现占位与旧行移除清单；调整菜单 / 行前先改本文档 |
| [`docs/当前进度.md`](docs/当前进度.md) | 当前进度 |
| [`docs/功能现状.md`](docs/功能现状.md) | 各页签功能现状 |
| [`docs/数据与抓取工具.md`](docs/数据与抓取工具.md) | 数据文件与 tlidb 抓取脚本 |
| [`docs/未实现词缀清单.md`](docs/未实现词缀清单.md) | 未实现词缀清单 |

## 项目说明





## 1. 项目定位

- **是什么**：游戏《火炬之光：无限》的 BD 模拟器（Windows 桌面端），用来计算角色的**生存**与**伤害**。
- **技术栈**：C# / .NET 8。`TorchlightBuild.Core` 为纯 .NET 类库（模型与计算，不依赖 UI）；`TorchlightBuild.App` 为 WPF（`net8.0-windows`），纯 MVVM，**不引入任何第三方 MVVM 包**；单元测试用 xUnit。
- **语言**：所有面向用户的文本、注释、文档使用**简体中文**；代码标识符用英文。
- **界面目标用户（硬性规则，2026-12-27 用户确认）**：成品只要求玩过《火炬之光：无限》的玩家能理解。直接使用游戏内术语、图标、分类与惯例（如“神格石板 / 传奇中型天赋 / 神之谱系 / 洗练”），**不要为了“没玩过游戏的人也能看懂”而添加新手教程、白话解释、额外教学布局或降低信息密度**；UI 复杂度与信息组织以懂游戏的玩家为准。

- **英雄特性检视约定（2026-12-28 用户确认）**：用户发出 `检视XXX英雄特性` 时，表示需要先检查该英雄特性的当前实现、完整理解其运作机制并给出一份可量化的实现方案。流程：先查 tlidb 对应英雄页 / 相关机制页 / `heroes.json` 与现有代码；把每个节点拆成可计算公式、边界条件与未决问题；能自行查证的先查证，仍无法确定的再询问用户；方案需覆盖该英雄专属的追忆复苏词缀；实现后必须补测试、更新文档并同步记录。**“最近”在本规则库中统一指 4 秒内**（`SeethingSilhouetteTraitCalculator.RecentWindowSeconds = 4.0`）。
- **Bilibili 视频检索辅助规则（2026-12-28 用户确认，纳入英雄特性检索底层算法）**：当解读 tlidb / 编年史后仍**无法完全理解**英雄特性运作逻辑时，可访问 `bilibili.com`，用英雄简称（如 `枪2`、`狂2`、`月1`、`时空2`）为关键词、**按时间排序**搜索相关介绍视频，从结果中选择**播放量相对最高的不超过 5 个**视频，尝试解读其内容以辅助理解。该手段只是编年史的辅助：如果已经能完全理解，或只是缺少某些核心规则需要确认，仍应**直接询问用户**，不得为了凑视频而浪费算力。

### 1.1 标准验证 BD 模板：`计算模板/全T2月1.json`（2026-12-29 用户确认，硬性规则）

> 用户要求：「把计算模板里的全T2月1.json 写到核心MD规则里，后续各类新功能验证和计划可用这个模板」。

- **定位**：`计算模板/全T2月1.json` 是本仓库**标准基准 BD 模板**（已纳入 git 版本控制，`formatVersion: 1`，通过 `BuildDataTransfer` 导出格式）。后续各类**新功能验证、机制回归检查、未生效词条排查、改动影响面评估与开发计划制定**，默认以该模板作为基准 BD，不要只在空的默认 `BuildState` 上做验证。
- **模板内容速览**（详细数值以 JSON 文件本身为准）：
  - 英雄：神谕者·希雅「众神之伟智」（`heroId = Wisdom_of_The_Gods`，俗称月1），Lv.95，已选特性 `1100031 / 1100032 / 1100033`；含追忆与 0 号槽基础特性追忆配置。
  - 装备：9 件入库、10 个槽位穿戴齐全（全 T2 打造词缀）。
  - 技能：主技能 0 号位 **五彩魔矢**（`Chromatic_Shot`，Lv.20，辅助：法术集中 / 散射 / 憎恨 / 多重纠缠 / 法术纠缠）；1 号秘源释放、2 号疾速幻影、3 号瞄准、4 号胆怯；被动 4 组光环（精准投射 / 法术增幅 / 能量壁垒 / 冰霜领域，均挂节流 + 光环增幅）。
  - 天赋：4 个天赋板槽位已选好并加点。
  - 神格石板 / 契灵：已放置多块神格石板（含部分已选词缀）与 3 只契灵（Starcatcher / Dreamweaver / Iron_Lion，升阶 3）；异度棱镜为空（`prisms: []`）。
  - 配置项默认勾选状态：聚能祝福 **已勾选 5 层**、坚韧祝福已勾选 4 层、灵动祝福已勾选 4 层、**神赐已开启且本次消耗聚能 5 层**（满层聚能 → 众神之伟智 / 无暇预言相关效果默认能触发）；伤害幸运 / 特别幸运未勾选；怪物冰结已勾选、麻痹未勾选（层数 10）、护甲 27273、抗性 30%；近身作战已勾选。
- **加载方式**（仓库根目录相对路径 `计算模板/全T2月1.json`）：
  - **Core 测试 / 计算脚本**（不依赖 UI）：`BuildDataTransfer.ImportJson(state, File.ReadAllText(jsonPath))`。单元测试运行目录在 `bin/...` 下，需向上定位仓库根目录或使用绝对路径；导入后按正常链路触发 `AffixStatCalculator` / `DpsCalculator` 等计算。
  - **App / ViewModel 层验证（含真实 WPF 窗口冒烟）**：`MainViewModel.ImportFromJson(File.ReadAllText(jsonPath))`（内部调用 `BuildDataTransfer.Import`，并自动 `ReloadFromState` 刷新角色 / 装备 / 技能 / 天赋 / 神格 / 契灵各 VM 与恢复计算页激活态；若单独用 `BuildDataTransfer.ImportJson` 改 `BuildState`，需自行调用对应 VM 的 `ReloadFromState`）。
- **使用纪律**：
  - 验证或规划新功能前，先导入模板跑出**改动前基线**（核心 DPS、关键生存指标、相关属性行与词缀明细），改动后用同一模板跑改动后结果对比差异，并解释每个差异来源；涉及特定分支（如幸运、麻痹、非主技能、棱镜、不同英雄特性）时可在导入后的 `BuildState` 内存副本上调整参数再测。
  - 模板数值随公式迭代会变化，**不要把某次历史 DPS 当成永久固定常数写死断言**；写单元测试断言时优先断言相对关系、区间或显式设定配置后的值。
  - **未经用户明确要求，不得覆盖或手改 `计算模板/全T2月1.json`**；试验用变体请另存到 `tools/.cache/` 等 gitignored 临时目录。若模板数据引用的技能 / 词缀 ID 未来失效，`BuildDataTransfer` 会跳过并记入 `BuildImportSummary.Warnings`，验证时应检查警告列表不为非预期项。


## 3. 构建 / 运行 / 测试

```bash
dotnet build TorchlightBuild.sln
dotnet test  tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
dotnet run --project src/TorchlightBuild.App
```

提交前必须 `dotnet build` 零错误、`dotnet test` 全部通过。改动只需**本地 `git commit`**，不需要每次修改后都推送到 GitHub（除非用户明确要求）。

打包：在 `D:\Game\GameMaker\源码\TorchlightBuild_sg` 下执行 `dotnet publish src/TorchlightBuild.App/TorchlightBuild.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "D:\Game\GameMaker\构建\publish"`，然后把 `D:\Game\GameMaker\构建\publish\TorchlightBuild.App.exe` 复制覆盖为 `D:\Game\GameMaker\TorchlightBuild.App.exe`（固定名，不再向桌面输出）。如需留档，可在 `D:\Game\GameMaker\构建\历史版本\` 另存带时间戳的副本。


## 9. 开发约定

- **整合开发分支**：`0.1.0相关改动`（已合并 `origin/main` 与线上 `feature/ethereal-prism`、`feature/nether-kings-divinity`、`feature/ui-art-refresh`）；后续开发统一在此分支进行，不再直接在 `main` / 旧 feature 分支上提交；开始新任务前先 `git fetch` 并确认是否同步 `origin/main`，合并前运行完整构建与测试。
- 不新增 NuGet 包（xUnit 测试包除外）；不引入 MVVM / DI 框架；`TorchlightBuild.Core` 不得引用 WPF。
- 数值计算只写在 `Core`，界面只做绑定与展示；新增计算必须配单元测试。
- 修改词条规则、公式、系数、种子数据 → 同步更新 `AGENTS.md` 与本文件提到的测试；`dotnet test` 通过后再提交。
- 不得把示例 / 占位数值表述为游戏真实数值；不确定的数据要明确标注“占位 / 待校准”。
- **新功能验证与计划默认基线模板**：使用 `计算模板/全T2月1.json`（导入方式与纪律见 **1.1 节**），先跑改动前基线再对比改动后结果。
- **界面字体颜色（硬性规则）**：界面基底为黑色，任何文字都必须使用白色 / 浅色字体（`Brush.TextPrimary` = `#ECEFF6` 或 `#FFFFFF`），**禁止默认黑色字体**。尤其是「词缀选择的 roll 值」—— 下拉框选中值（`RollComboBoxStyle` 模板里的 `TextBlock`）与下拉项（`ComboBox.ItemTemplate` 里的 `TextBlock`）都必须显式写 `Foreground="#FFFFFF"`（不要依赖继承，`ContentPresenter` / 自定义 `DataTemplate` 内的 `TextBlock` 不写 `Foreground` 会落到默认黑字，在黑色基底上看不见）。新增任何控件模板 / 下拉框 / 列表项时同样遵守。
- **中文输入法（硬性规则）**：需要中文输入的搜索框 / 文本框**禁止用 `Text="{Binding ..., UpdateSourceTrigger=PropertyChanged}"` 双向绑定做实时过滤**（WPF + 微软拼音在输入法组合期间会被绑定回写打断，表现无法输入中文或丢字）。统一做法：`TextBox` 不绑 `Text`，在 code-behind 的 `TextChanged` 里把文本推给 ViewModel（如 `CharacterView.HeroQueryBox` → `HeroQuery`），输入法组合交给 `TextBox` 原生处理，只在字符提交后触发过滤。

## 10. 2026-12-31 配置页 / 技能页 / 装备页修复

- **装备页弹窗**：装备编辑弹窗各悬浮层（缝合传奇、高塔序列、腰带调香）绑定 `IsXxxDialogOpen` 时统一附加 `FallbackValue=Collapsed, TargetNullValue=Collapsed`，避免 `AffixEditor` 为空时默认 `Visible` 导致进入装备页即弹出调香词条弹窗。
- **技能页快捷等级**：头部能量徽章左侧新增「全部技能 20 级 / 21 级」按钮，`SkillLoadout.SetAllLevels(level)` 统一设置全部已装配技能（主动/被动主技能 + 辅助槽），空槽位不动，各项各自夹到 `1 ~ MaxLevel`（主动 21，被动/辅助 40）。
- **配置页**：
  - 迅法幻身默认 5 层，从配置页移除输入框；`BuildState.ExcitementStacks` 默认 5，旧档导入缺字段时也默认 5。标准模板 `全T2月1.json` 未保存该字段，基准 DPS 随默认 5 层 × 2.6% 额外法术伤害变化。
  - 偏斜 / 强硬：层数输入框右侧显示当前最大层数上限（`DeflectionMaxCapText` / `FortitudeMaxCapText`，随词缀刷新）；允许填写超过上限的层数（偏斜 0~99、强硬 0~20），两者减伤各自封顶 90%；贡献显示在「击中减伤」行（`StatusHitReduction`），实际折算由 `CalculatorComputation` 应用到击中承伤因子。
  - 怪物被冰结 / 怪物被冰封在同一个配置框内。
  - 法术迸发「每秒迸发触发次数」仅在 `SpellBurstCalculator.Resolve(list).CapStacks > 0`（法术迸发层数不为 0）时显示。
  - 新增「移动和距离」三选一（停止移动 / 正在移动 / 近处作战），`BuildState.MovementMode` 同步 `IsStationary` / `IsNearEnemyCombat` 并随 BD 往返。
  - 删除原「资源与纽带」配置框，已封印魔力 / 已封印生命 / 拥有纽带 / 纽带层数并入「状态」卡；新增「召唤物状态」（统御值 / 最近释放魔灵 / 最近释放智械）与「消耗」（最近消耗魔力 / 最近消耗生命）；新增 `BuildState.RecentLifeConsumed`，上述配置均纳入 `BuildDataTransfer` 配置快照导出导入。
- **验证**：新增 `ConfigAndSkillQuickFixTests` 5 项；离屏 WPF 冒烟确认装备页 4 个悬浮层默认全部 Collapsed、配置页新输入框与三选一显示正常、技能页快捷按钮存在且无绑定错误；全量 **1199 项**测试通过，Debug / Release 构建 0 警告 0 错误。

## 11. 2027-01-01 配置页与装备页调整

- **配置页（ConfigView / ConfigViewModel）**
  - 删除「已封印魔力 / 已封印生命」输入框（计算页已有）；原「封印与纽带」框整体移除，「拥有纽带 / 纽带层数」移入「召唤物状态」框。
  - 压缩小框高度：`BlessingBlockStyle` 内边距 `11,8`、间距 `0,0,0,7`，子框 `Padding=11,8 / Margin=0,6,0,0`；`ConfigNumberBoxStyle` 固定 `Height=21`、`Padding=3,0`，输入框高度与 13 号字体一致。
  - 「移动和距离」改为多选（停止移动 / 正在移动 / 近处作战三个独立 CheckBox）：`BuildState` 新增 `IsMoving`（随配置快照导出导入）；界面直接读写 `IsStationary / IsMoving / IsNearEnemyCombat`；保留单值 `MovementMode` 兼容旧逻辑。
- **装备页**
  - 双手武器占用：武器1装备双手武器时「武器2」槽整槽禁用（`IsBlockedByTwoHandRule` 对任何分类返回 true，`CandidatesForSlot` 为空，`Equip` 时自动卸下武器2原装备含盾牌），行 VM 新增 `IsSelectionEnabled` 绑定 ComboBox `IsEnabled`。
  - 新增渴瘾装备弹窗：点击肢体卡片直接以默认物品等级 100 创建草稿并进入打造；删除底部摘要与「取消 / 确认肢体」按钮及 `ConfirmVoraxCommand`。
  - 排序与对齐：选择缝合传奇弹窗改为 `UniformGrid Columns=3` 对齐排列；传奇装备列表与可缝合传奇列表均按 `RequiredLevel` 倒序（打造基底列表原已倒序）。
  - 缝合传奇逻辑：选定缝合传奇后其词缀直接进入前缀 / 后缀可选词缀池（`EquipmentAffixDefinition.ForStitchedLegendary(affix, category)` 同时提供 T0 侵蚀档与 T1 普通档，默认 T1），选词缀时可对单条传奇词缀选择 T1 / T0；移除原「缝合传奇筛选」胶囊与「词缀等级选择弹窗」；同一传奇词缀不分档位跨槽去重。
- **测试**：`TwoHand_In_Weapon1_Blocks_All_Items_In_Weapon2`、`Vorax_Stitched_Affix_Is_Single_Line_With_T1_And_T0_Selectable`、`MovementSelection_IsMultiSelect_AndRoundTrips` 新增/更新；`BenchmarkETests` 按用户 00:00 重新导出的模板（聚能自动满 9 层 / 坚韧 2 层 / 天赋调整，DPS 2,031,001,703.81）更新基准。全量 **1201 项**测试通过，Debug / Release 0 警告 0 错误；离屏 WPF 冒烟 0 绑定错误。已本地提交（未 push）、未发布 EXE。

## 12. 2027-01-01 契灵等级（1~6 级）与外环属性

- **规则**：契灵分 1~6 级（默认 6 级），不同等级外环属性不同；外环属性取 tlidb 详情页「升阶奖励」表该等级的累计生效行。加入契灵时可在选择弹窗选等级，默认 6 级；重新打开已有契灵弹窗会回显当前等级并可改等级。
- **数据**：`tools/fetch_tlidb_pactspirits.py` 新增解析「升阶奖励」表并写入 `pactspirits.json` 的 `levelEffects`（114 条战斗契灵均为 6 级，各 1~6 级 `lines`）；同步更新 `NOTE` / `rules`。
- **Core**：
  - 新增 `PactSpiritLevelRules`（MinLevel=1 / MaxLevel=6 / DefaultLevel=6 / Clamp / DisplayName）与 `PactSpiritLevelEffect`；`PactSpiritDefinition` 新增 `LevelEffects`、`GetLevelEffectLines(level)`（无等级数据时回退外环节点 / 进攻强化）。
  - `PactSpiritSlot.AscensionRank`（0~3）替换为 `Level`（1~6，默认 6，setter 夹取）；`PactSpiritLoadout.SetBattle(slot, spirit, level?)` 支持加入时指定等级，同一契灵可仅改等级。
  - `BuildAffixList` 外环词条改为按 `slot.Level` 取累计外环属性（不再拆分升阶奖励 1/2/3 档）；`EffectiveAffixExporter` 不生效区改为列出非当前等级的外环差异行，概况显示「契灵等级 X/6」。
  - `BuildDataTransfer` 快照新增 `level`（默认 6）；旧档 `ascensionRank` 仅兼容导入（0/1/2/3 → 1/2/4/6 级），不再导出。
- **App**：`PactSpiritViewModel` 新增 `BattleLevelOptions`（6 个等级胶囊）与 `SelectedBattleLevel`（默认 6），选择弹窗详情显示当前等级外环属性并实时预览；槽位卡片副标题 / 提示 / 外环节点效果文本按当前等级显示，「已生效增益」与规则文案同步。
- **测试**：新增 `Battle_Pactspirits_Have_Six_Levels_With_Distinct_Outer_Effects`；更新 `PactSpiritAffixes_EnterAffixListOnceWithoutDuplication_AndBoostDps`（1 级 / 默认 6 级）、`PactSpiritAndDestiny_RoundTripThroughJson_PreservesAffixesAndDps`（3 级往返）、`ExportWorkbook_IncludesIneffectiveEntries...`（1 级非当前等级外环行）；`BenchmarkETests` 基准按 6 级外环新数据更新：`2,096,379,800.43`（无亢奋 `1,855,203,363.21`，铁铸雄狮 6 级含「+14% 投射物速度」经狂风天赋折算）。全量 **1202 项**测试通过；离屏 WPF 冒烟验证默认 6 级、选 1 级加入、回显并改 6 级、0 绑定错误。

## 13. 2027-01-01 契灵页只显示战斗契灵盘

- `PactSpiritView.xaml` 移除「契约板 / 掉落契灵」子页签切换行与掉落契灵页面，页面直接展示战斗契灵盘（默认 `IsBoardTab` 不变）；`PactSpiritViewModel` 中与掉落契灵相关的数据 / 筛选 / 属性保留未删（后续可恢复）。
- 验证：Debug 构建 0 警告 0 错误，全量 1202 测试通过；离屏冒烟确认无页签切换按钮、掉落列表不显示、0 绑定错误。

## 14. 2027-01-01 契灵词缀状态层数按最大层数结算

- **规则**：契灵来源词缀中的状态层数统一按最大层数结算（如「最多叠加 N 层 / 上限 N 次」「最多 +X%」封顶、`每拥有 1 层 <状态>` 按最大层数、「层数达到上限时」条件视为满足），并换算为等效的满层数值后参与计算；界面显示仍保留原始词缀文本。
- **Core**：
  - `PactSpiritAffixTextNormalizer`（`Calculation/`）：`BaseMaxStacks` 内置状态最大层数（女武神颂 4、忏悔 4、兰心 5、镜影 3、猫用兴奋剂 3、夜羽纠缠 2、鱿型大爆发 1），`ResolveMaxStacks` 叠加同组「+N <状态>层数上限」，`Apply` 逐行改写为满层等效文本。
  - `BuildAffixLine` 新增可选 `CalculationText` 与 `EffectiveCalculationText`（空则回退 `Text`）；`BuildPactSpiritGroups` 在生成契灵分组前调用 `Apply`，仅契灵分组改写。
  - 计算层约 25 个文件（`AffixStatCalculator`、`BasicFlatDamageCalculator`、`MonsterMitigationCalculator`、`DotDamageCalculator`、`ResistanceCalculator`、`RecoveryCalculator` 等）解析读取统一改为 `line.EffectiveCalculationText`；展示用途仍用 `Text`。
- **测试**：新增 `PactSpiritStackAffixTests` 4 项（改写规则、星捕手施法/移动速度满层、织梦者元素穿透满层、女武神颂/镜影元素伤害与抗性满层）；`BenchmarkETests` 基准更新：`2,775,903,828.73`（无亢奋 `2,456,552,060.83`，`GenericIncreasePercent` 829.5 / `ElementBonusPercent` 226 不变）。
- **验证**：Debug / Release 构建 0 警告 0 错误，全量 **1206 项**测试通过。已本地提交（未 push）、未发布 EXE。

## 15. 2027-01-01 计算页调整 / 移动速度显示 / 精密同名规则 / 封印转化

- **计算页行移动**：光环效果、魔力封印补偿、技能效果持续时间、冷却回复速度、灵药技能效果、充能点数上限 6 行从「其他」分组移到增益模式「增益」菜单（`CalculatorViewModel.BuildBuffItems()` 固定包含；`其他` 分组不再包含）；删除「是否显示无关属性」开关（`IsShowingIrrelevantStats` / `CalculatorView.xaml` CheckBox / `OutputRowVisibility.ShouldShow*`），`BuildHitItems()` 所有行默认显示。
- **移动速度显示**：`FormatMoveSpeedDisplay` 百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%（如 `0%（6.5米/秒）`）；ToolTip / 明细副文案同步。
- **精密同名规则**：新增 `Skills/SkillNameRules.cs`（按名称去「精密 」前缀比较，不能按 id 前缀）。`AuraEffectBonus.MatchesSkillName` 改为精密同名（普通与精密同名技能共享同一套专属光环效果，同时装备两者都生效；原 A5 精密优先作废）；`ManaSealCalculator` 专属补偿标签改用 `LabelReferencesSkill`；`SkillSupportRules.CanSupport` 绑定目标兼容精密同名。
- **封印转化**：`ManaSealCalculator.SupportCompRegex` 兼容「被辅助技能额外 -X% 魔力封印补偿」（额外在数值前）并按额外乘区计入；`convertToLife` 将被动技能魔力封印转按最大生命结算生命封印（`ReservedMana` 归 0）；技能页选辅助 / 清空辅助 / 改辅助等级补 `NotifySkillsChanged()`；计算页被动封印采集改用 `SkillLevelResolver` 有效等级。
- **测试**：新增 `SkillNameRulesTests`(5)、`ManaSealConversionTests`(5)，更新 `AuraEffectBonusTests`、`OutputRowVisibilityTests`；全量 **1215 项**通过，Release 构建 0 警告 0 错误。已本地提交（未 push）、未发布 EXE。

## 16. 2027-01-01 魔灵技能模式 / 统御值与召唤物数量 / 强硬层数上限 / 移动类词缀

- **魔灵技能模式（Core / App）**
  - 新增 `Calculation/MagusSkillMode.cs`：`MagusSkillMode { Normal, Enhanced, Ultimate }` + `MagusSkillModeRules.DisplayName`（普通 / 强化 / 终极）与 `SkillTag`（基础技能 / 强化技能 / 终极技能）。
  - `SummonMinionDatabase` 新增 `IsMagus`（Minion 标签含「魔灵」）与 `FindSkill(mode)`（按标签取对应技能；普通缺失回退 `PrimarySkill`，强化 / 终极缺失返回 null 由调用方回退基础技能）。
  - `SummonDamageCalculator.Calculate` 新增 `MagusSkillMode magusMode = Normal`：魔灵按模式取对应技能的倍率与速度（基础点伤不变），非魔灵恒为普通；`魔灵强化技能伤害和强化技能造成的异常伤害` 词缀只在强化模式计入，`魔灵终极技能伤害和终极技能造成的异常伤害` 只在终极模式计入，通用 `魔灵技能伤害` 仍全部模式计入；`SummonSkillMultiplier` 行文本 / 公式提示显示当前模式。
  - 计算页 `CalculatorViewModel`：技能模式下拉按技能类型切换选项（投射物技能：1 个投射物 / 所有投射物；魔灵技能：普通 / 强化 / 终极），`ShowSkillModeSelector` 控制显隐；`CalculatorComputationInput` 新增 `MagusSkillMode`；`CalculatorView.xaml` 技能模式列改绑 `ShowSkillModeSelector`。
- **统御值阈值与召唤物数量词缀（Core / App）**
  - `至少拥有 N 点统御值时，智械召唤物额外 +X% 伤害`（仅智械）与 `至少拥有 N 点统御值时，召唤物额外 +X% 伤害`（全部召唤物）：阈值区间取上限，`统御值 ≥ 阈值` 时 X% 进额外乘区（在原有智械统御基础增伤 `1 + 3% × 统御值` 之外独立相乘）。
  - `具有 N 个召唤物时，额外 +X% 召唤物伤害`（阈值区间取上限，`召唤物数量 ≥ 阈值` 生效）；`每拥有一个召唤物，额外 +X% 召唤物伤害，最多 N 层`（层数 = min(召唤物数量, N)，默认 6 层）。两者均进额外乘区，贡献标签「召唤物数量」/「召唤物数量 ×N 层」。
  - 配置页「召唤物状态」新增「召唤物数量」输入框：`BuildState.SummonCount`（0~99，默认 0）、`ConfigViewModel.SummonCountText`、`BuildDataTransfer` 配置快照字段 `summonCount`，`CalculatorComputationInput.SummonCount` 传入召唤物计算。
- **强硬层数上限**：`CalcAffixStatRow.FortitudeCap`（列入 `IsSpecialStatRow`），由 `AdditionalStatCalculator` 统计 `+(N) 强硬层数上限`（区间取上限、天赋按点数放大）并按「基础 3 + 词缀合计」生成行；计算页生存分组新增「强硬层数上限」行（位于偏斜层数上限后），`CalculatorViewModel.DetailStatKind.FortitudeCap` 同步映射。
- **移动类词缀（Core，勾选配置即生效、忽略移动距离条件）**
  - 新增 `Calculation/MovementAffixCalculator.cs`（`MovementAffixEffects` / `Evaluate(list, isStationary, isMoving, selectedSkill)`）；仅在配置页勾选「停止移动」/「正在移动」时生效，否则返回 `None`：
    - 静止时触发瞄准（静止 + 文本含「瞄准」）：按触发等级（区间取上限）读取 `Aim` 技能文本；投射物 / 射线技能额外 +X% 伤害与异常伤害乘入对应乘区并乘入额外乘区，同时 `-Y% 攻击和施法速度` 对所有技能作为速度惩罚计入。
    - 开始移动时触发迅疾之风（正在移动 + 文本含「迅疾之风」）：读取 `Brisk_Wind` 文本 → `+N 闪避值` 与 `+X% 移动速度 × 上限层数` 注入闪避 / 移动速度行。
    - 移动时触发石肤术（正在移动 + 文本含「石肤术」）：读取 `Stoneskin` 文本 → 按「吸收 X% 受到的伤害」得到承伤系数 `1 − X%`（70% → ×0.30），乘入击中承伤因子。
    - `每移动 M 米，获得 N 层偏斜`（正在移动）直接增加 N 层偏斜（不计算移动距离、不区分间隔）；`移动时，每秒回复 X% 护盾`（正在移动）计入每秒护盾回复行 `最大护盾 × X%` 并追加明细贡献。
  - 管线：`CalculatorComputationInput` 新增 `IsMoving`，`Compute` 统一评估后传入 `AffixStatCalculator`（合成贡献）、`DpsCalculator`、`DotDamageCalculator`、`RecoveryCalculator`、偏斜 / 石肤术承伤；`RecoveryCalculator` 新增 `movement` 参数。
- **无需实现（`docs/词缀库/无需实现.json` 追加 7 条，共 193 条）**：`#% 几率造成双倍创伤伤害`（十字弩腐蚀 1 条）、`收割时，获得一层折磨`（力 / 敏 / 智手套腐蚀 3 条）、`#% 几率避免法术伤害`（力 / 敏 / 智靴子前缀 3 条）。
- **词缀审计**：`tools/affix_audit/Program.cs` 新增 `isMoving / summonCount / magusMode` 上下文输入及 5 组上下文（`p2-summon-construct-count`、`p2-summon-magus-enhanced`、`p2-summon-magus-ultimate`、`p2-move-stationary` / `p2-move-stationary-dot`、`p2-move-moving`），共 102 组；重跑后已实现 **5081** / 未实现 **372** / 无需实现 **193**（合计 5646）。
- **测试**：新增 `MagusModeAndMovementAffixTests`（9 项：魔灵三模式倍率与速度、强化 / 终极词缀按模式生效、统御阈值、召唤物数量阈值与每召唤物叠层、召唤物数量夹取与快照往返、强硬层数上限行、移动类词缀按勾选生效与组合计算接入）；全量 **1224 项**通过，Release 构建 0 警告 0 错误。已本地提交（未 push）、未发布 EXE。

## 17. 2027-01-01 新状态（入定 / 王权 / 樊笼）与新增词缀 / 未实现清单同义统一

- **三个新状态**（配置页可勾选并按层数配置，默认勾选满层；计算层 `LayerStateSnapshot` 缺省 `None`）：`Calculation/LayerStateCalculator.cs`。
  - 入定：每层连续攻击伤害递增 +10%（与「连续攻击伤害递增」同池），每层额外 -5% 受到伤害（加算 `1 − 0.05×层`），上限 5 层。
  - 王权：每层额外 +1% 引导技能伤害（仅「引导」标签技能），每层额外 -1% 受到伤害（加算），上限 10 层；词缀来源不自动改层数，配置页层数直接生效。
  - 樊笼：每层额外 +14% 冰冷伤害、额外 -7% 受到的持续伤害，**每层独立乘区叠乘**（`1.14^层` / `0.93^层`），上限 4 层。
  - `BuildState` 6 字段 + `BuildDataTransfer` 快照 6 可空字段 + `ConfigView.xaml` / `ConfigViewModel` 配置块。
- **新增词缀口径**（`LegendaryAffixResolver` 读技能文本，区间取上限）：等级型诅咒（炽热 / 蚀骨之寒 / 胆怯）、烈焰充能、狂猛战吼（仅挥斩，常驻满层）、技能范围→投射物速度（纳入狂风口径）与投射物速度→普通伤害（同狂风取值但进普通增伤池）、点燃扩散额外点燃伤害、闪避阈值暴击值、未拥有屏障额外护甲、地面技能持续时间加算、地面蓄能回复速度锁定、智械淘汰独立乘区、装备鞋子 / 灵药技能「伤害和召唤物伤害」共享短语、火焰渗透 / 烧灼被点燃敌人四系抗性 -30%（用户确认）、被点燃敌人火焰抗性 +N、轰炸元素抗性 -N% 满层、法术迸发充能速度换算额外击中伤害、来自被诅咒敌人伤害额外 -N%、苦痛纠缠诅咒计入诅咒源、[结界] 已封印魔力 / 生命护盾文本解析、属性阈值附加点伤统一按阈值判定、「暴击值和暴击伤害」同时计入暴击值与暴击伤害、「你和周围友军移动速度」计入移动速度行。
- **未实现清单同义统一**：重跑 `tools/affix_audit`（112 组上下文）与 `gen_affix_status.py`：已实现 **5150** / 未实现 **222** / 无需实现 **274**（合计 5646）；`无需实现.json` 274 条。
- **测试**：新增 `NewStateAndAffixTests` 17 项；全量 **1241 项**通过，Release 构建 0 警告 0 错误。已本地提交（未 push）、未发布 EXE。

## 18. 2027-01-01 技能模式：连携 / 破击 / 法术三模式

- **口径**（用户原文见 `docs/agents/mechanics.md` 第 68 节）：连携 = 平均（起手1 + 起手2 + 终结三段全中倍率平均）/ 终结（仅终结段），全中累加；破击 = 普通（面板倍率）/ 破击（消耗蓄能增益 + 满层全中）；法术 = 普通（不计纠缠 / 迸发词缀）/ 纠缠（视为纠缠法术，计入纠缠词条与纠缠数量增伤）/ 迸发（计入迸发额外增伤与配置页迸发频率，施法速度不再计入）。旧逻辑删除：仅装备「法术纠缠」辅助不再自动视为纠缠；任何技能不再按旧「法术迸发理论收益」计入伤害。
- **Core**：新增 `Calculation/SkillModeRules.cs`（`ComboSkillMode` / `BreakSkillMode` / `SpellSkillMode` 枚举、`SkillModeRules` 标签判定与显示名、`ComboSkillProfile` / `ComboSkillResolver` 三段文本解析、`BreakSkillProfile` / `BreakSkillResolver` 按技能 ID 解析 6 个破击技能）；`CalculatorComputationInput` 末尾新增 `ComboSkillMode / BreakSkillMode / SpellSkillMode`；`BasicFlatDamageCalculator.Calculate` 新增 `modeMultiplier / modeNote`（连携解析值为等效绝对倍率，`CalculatorComputation` 换算为相对面板倍率的因子后乘入，最终基础点伤倍率即等效倍率）；`DpsCalculator.Calculate` 新增 `spellSkillMode / spellBurstCapStacks / spellBurstExtraFactor / skillModeNormalDamagePct / skillModeNote`（破击蓄能增伤进普通增伤池；迸发模式速度改为配置页每秒迸发触发次数、`SpeedKind = "迸发频率"`、元素额外乘区 × `层数 × 专有乘区`）；`AffixStatCalculator` 删除旧全局迸发理论收益注入。`isTangleSkill = clock || (IsSpellSkill && SpellSkillMode == Tangle)`。
- **App**：`SkillModeOption` 扩展五维度记录 + `Build(projectile, magus, combo, break, spell)` 单维度沿用原显示名、多维度笛卡尔积组合显示名用「 · 」连接；`CalculatorViewModel` 新增 `IsComboSkill / IsBreakSkill / IsSpellSkill`，`ShowSkillModeSelector` 任一维度适用且非增益模式时显示，`SelectedSkillMode` 切换重算并透传三模式；`BuildMergedDamageBonusResult` 的 `isTangleSkill` 同步改为模式判定；配置页迸发频率说明与计算页下拉 ToolTip 更新。
- **验证**：新增 `SkillModeTests`（9 个测试方法 / 17 个用例），`TangleSystemDamageTests` / `SpellBurstCalculatorTests` / `BenchmarkETests` 按新口径更新；`tools/affix_audit` 的 `Ctx` 新增 `SpellSkillMode`（`p1-tangle-supported` 使用 `SpellSkillMode.Tangle`），重跑审计维持 已实现 5150 / 未实现 222 / 无需实现 274；全量 **1268 项**测试通过，Release 构建 0 警告 0 错误；临时控制台核验选项组合（五彩魔矢 6 项、灰烬之锤 4 项、流焰炎蛇引 6 项、单标签 2 / 3 项、无维度 0 项）。

## 19. 2027-01-01 条件词缀配置开关 / 条件机制词缀实现 / 无需实现批量登记

- **用户口径**（追问确认）：条件类词缀→新增配置项开关/层数；触发技能类→统一登记「无需实现」；英雄限定追忆复苏（16 条）→留在未实现清单不豁免；非战斗机制类→查计算页使用了哪些词缀，使用到的实现，未使用的登记「无需实现」。
- **新增 8 个条件配置项（Core → App 全链路）**：`BuildState` 新增 `IsLifeNotFull / IsManaNotFull / IsShieldNotFull / IsSpellBurstCharging / RecentExcitationSkillCast / IsLifeOrShieldAtLeastHalf / RecentCoreSkillCast / NearbyEnemyCount`（0~99，默认 1）；`BuildDataTransfer` 导出快照 + `ApplyConfiguration` + `CharacterSnapshot` DTO 同步；配置页新增「条件」区块（7 个勾选 + 「周围敌人数量」文本框，`ConfigViewModel` 绑定与 `OnStateChanged` 刷新、`ConfigView.xaml` 绑定）；`CalculatorViewModel` 透传 `CalculatorComputationInput` 末尾 8 个可空默认参数（`IsManaNotFull` 已入配置链路，暂未接入具体词缀）。
- **条件/机制词缀实现（Core）**：
  - `RecoveryCalculator`：新增 `RegenContext` 与 `CollectConditionalRegen`——坚韧祝福每 N 秒回复 X%（折算每秒）、已损生命/护盾回复（已损池 ×80%）、法术迸发充能时护盾回复、每秒失去/消耗生命与护盾（固定 + 百分比，`拥有战意时` 需战意）、屏障状态护盾返还、生命未满/移动时/迸发充能时自然回复开关、`最近未使用过核心技能` 返还间隔、连携终结技生命/护盾返还；`Collected` 新增 7 个字段分别并入生命/魔力/护盾回复合计。
  - `SummonDamageCalculator`：条件分句不再一律跳过——条件含「生命或护盾」/「聚能祝福（至少 N 层）」/「激发」分别按开关、祝福阈值、最近释放激发判定，支持召唤物额外伤害与召唤物暴击值/暴击伤害（`TryApplyConditionalSummonClause`）。
  - `DotDamageCalculator`：每有 1 个敌人 +X% 加剧效果（区间均值 × 敌人数，封顶上限）、每 1 点迷踪值 +X% 加剧效果 / 持续伤害 / 额外持续伤害、屏障时 +X% 持续伤害、每拥有 1 层任意祝福 +X% 收割回复速度（封顶层数）、收割回复速度固定为默认值的 X%；新增 `InjectPercentRow`。
  - `AffixStatCalculator`：非满护盾时 +N% 攻击、施法和移动速度展开为三条速度分段（`AppendNonFullShieldSpeedSegments`）；额外施加 N 层麻痹、连携终结技增幅；`AdditionalStatCalculator` 引导上限预筛改「引导」修复「+4 引导上限」。
- **词缀审计**：`tools/affix_audit/Program.cs` 的 `Ctx` 新增 8 个条件参数并新增 13 组 `p3-*` 上下文（生命未满、移动回复、迸发充能、屏障回复、返还间隔、迷踪持续、周围敌人加剧、屏障持续、召唤物条件、聚能阈值、每层祝福收割、非满护盾速度），共 **126 组**；重跑结果：已实现 **5187** / 未实现 **40** / 无需实现 **419**（合计 5646）。
- **无需实现登记（`docs/词缀库/无需实现.json` +145 条，共 419 条）**：触发技能/技能替换（黑洞、震撼大地、爆炎术、烈焰释放、黑暗之门、闪电链、电火花、冰环术、寒霜地面、秘源释放、屏障爆裂、真火之焚、公牛之怒、寒冰盾等）、侵蚀（first-aember 6 条）、事件触发（命中/击败/闪避/受击/消耗/濒危/叠加层数）、机制类传奇特效（震慑、闪避上限、抹灭强化、日冕、欲求无厌、逐条机制）、「拥有 N 级技能」光环类、计算页无指标项（祝福/战意/瞄准持续时间、统御值、生长值、护盾充能速度、战吼范围、射线条数、体型、防护技能效果、地面蓄能/技能等级、纠缠时间/暴击值、哨卫索敌等）、技能槽位/栏位条件（戒指槽位、未安装槽位、enamor 栏位回复）。
- **剩余未实现 40 条**：英雄限定追忆复苏 16 条（按口径保留）+ 计算页可做但待后续的条件/数值型 24 条（战意数值、移速固定/阈值、暴击值转召唤物、只装备一个戒指、坚韧上限承伤、召唤物附加腐蚀、技能范围→范围伤害、固定战意值、灵药层数、腐蚀加成→恶化伤害、过激进化论光环转化）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/ConditionalAffixTests.cs`（21 项：条件开关开/关、祝福/战意/迷踪/屏障/敌人数量/层数上限、区间均值、开关展开分期等）；全量 **1289 项**通过，Release 构建 0 警告 0 错误；本次未提交（本轮收尾提交）。
