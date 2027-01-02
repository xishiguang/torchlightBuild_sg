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
| [`docs/计算页设计.md`](docs/计算页设计.md) | 计算页设计文档：左侧计算菜单（分类）与行（指标）配置基线，21 个菜单 / 172 行、菜单显示条件（2027-01-01 按场景显示）、基础伤害行显隐（2027-01-01）、百分比显示口径（2027-01-01 去掉最基础的 100%）、同名行复用、新增行口径、未实现占位与旧行移除清单；调整菜单 / 行前先改本文档，后续计算页每次修改都须追加写入（含文末「变更记录」） |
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

### 1.1 标准验证 BD 模板：`计算模板/法系纠缠（T2）.json`（2026-12-29 用户确认，硬性规则）

> 用户要求：「把计算模板里的法系纠缠（T2）.json 写到核心MD规则里，后续各类新功能验证和计划可用这个模板」。

- **定位**：`计算模板/法系纠缠（T2）.json` 是本仓库**标准基准 BD 模板**（已纳入 git 版本控制，`formatVersion: 1`，通过 `BuildDataTransfer` 导出格式）。后续各类**新功能验证、机制回归检查、未生效词条排查、改动影响面评估与开发计划制定**，默认以该模板作为基准 BD，不要只在空的默认 `BuildState` 上做验证。
- **模板内容速览**（详细数值以 JSON 文件本身为准）：
  - 英雄：神谕者·希雅「众神之伟智」（`heroId = Wisdom_of_The_Gods`，俗称月1），Lv.95，已选特性 `1100031 / 1100032 / 1100033`；含追忆与 0 号槽基础特性追忆配置。
  - 装备：9 件入库、10 个槽位穿戴齐全（全 T2 打造词缀）。
  - 技能：主技能 0 号位 **五彩魔矢**（`Chromatic_Shot`，Lv.20，辅助：法术集中 / 散射 / 憎恨 / 多重纠缠 / 法术纠缠）；1 号秘源释放、2 号疾速幻影、3 号瞄准、4 号胆怯；被动 4 组光环（精准投射 / 法术增幅 / 能量壁垒 / 冰霜领域，均挂节流 + 光环增幅）。
  - 天赋：4 个天赋板槽位已选好并加点。
  - 神格石板 / 契灵：已放置多块神格石板（含部分已选词缀）与 3 只契灵（Starcatcher / Dreamweaver / Iron_Lion，升阶 3）；异度棱镜为空（`prisms: []`）。
  - 配置项默认勾选状态：聚能祝福 **已勾选 5 层**、坚韧祝福已勾选 4 层、灵动祝福已勾选 4 层、**神赐已开启且本次消耗聚能 5 层**（满层聚能 → 众神之伟智 / 无暇预言相关效果默认能触发）；伤害幸运 / 特别幸运未勾选；怪物冰结已勾选、麻痹未勾选（层数 10）、护甲 27273、抗性 30%；近身作战已勾选。
- **加载方式**（仓库根目录相对路径 `计算模板/法系纠缠（T2）.json`）：
  - **Core 测试 / 计算脚本**（不依赖 UI）：`BuildDataTransfer.ImportJson(state, File.ReadAllText(jsonPath))`。单元测试运行目录在 `bin/...` 下，需向上定位仓库根目录或使用绝对路径；导入后按正常链路触发 `AffixStatCalculator` / `DpsCalculator` 等计算。
  - **App / ViewModel 层验证（含真实 WPF 窗口冒烟）**：`MainViewModel.ImportFromJson(File.ReadAllText(jsonPath))`（内部调用 `BuildDataTransfer.Import`，并自动 `ReloadFromState` 刷新角色 / 装备 / 技能 / 天赋 / 神格 / 契灵各 VM 与恢复计算页激活态；若单独用 `BuildDataTransfer.ImportJson` 改 `BuildState`，需自行调用对应 VM 的 `ReloadFromState`）。
- **使用纪律**：
  - 验证或规划新功能前，先导入模板跑出**改动前基线**（核心 DPS、关键生存指标、相关属性行与词缀明细），改动后用同一模板跑改动后结果对比差异，并解释每个差异来源；涉及特定分支（如幸运、麻痹、非主技能、棱镜、不同英雄特性）时可在导入后的 `BuildState` 内存副本上调整参数再测。
  - 模板数值随公式迭代会变化，**不要把某次历史 DPS 当成永久固定常数写死断言**；写单元测试断言时优先断言相对关系、区间或显式设定配置后的值。
  - **未经用户明确要求，不得覆盖或手改 `计算模板/法系纠缠（T2）.json`**；试验用变体请另存到 `tools/.cache/` 等 gitignored 临时目录。若模板数据引用的技能 / 词缀 ID 未来失效，`BuildDataTransfer` 会跳过并记入 `BuildImportSummary.Warnings`，验证时应检查警告列表不为非预期项。


## 3. 构建 / 运行 / 测试

```bash
dotnet build TorchlightBuild.sln
dotnet test  tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
dotnet run --project src/TorchlightBuild.App
```

提交前必须 `dotnet build` 零错误、`dotnet test` 全部通过。改动只需**本地 `git commit`**，不需要每次修改后都推送到 GitHub（除非用户明确要求）；用户要求推送时按第 9 节「推送前必须合并 main」规则执行。

打包：在 `D:\Game\GameMaker\源码\TorchlightBuild_sg` 下执行 `dotnet publish src/TorchlightBuild.App/TorchlightBuild.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "D:\Game\GameMaker\构建\publish"`，然后把 `D:\Game\GameMaker\构建\publish\TorchlightBuild.App.exe` 复制覆盖为 `D:\Game\GameMaker\TorchlightBuild.App.exe`（固定名，不再向桌面输出）。如需留档，可在 `D:\Game\GameMaker\构建\历史版本\` 另存带时间戳的副本。


## 9. 开发约定

- **整合开发分支**：`0.1.0相关改动`（已合并 `origin/main` 与线上 `feature/ethereal-prism`、`feature/nether-kings-divinity`、`feature/ui-art-refresh`）；后续开发统一在此分支进行，不再直接在 `main` / 旧 feature 分支上提交；开始新任务前先 `git fetch` 并确认是否同步 `origin/main`，合并前运行完整构建与测试。
- **推送前必须合并 main（硬性规则）**：**任何分支**（不论 `main` 还是 feature / 开发分支）每次 `git push` 前，都必须先 `git fetch origin` 拉取 `origin/main` 最新代码并合并进当前分支（`git merge origin/main`）；出现冲突须先解决冲突，再重新 `dotnet build` 零错误、`dotnet test` 全部通过，才允许推送。**禁止未合并 `origin/main` 最新代码就直接推送**；合并后若当前分支不是 `main`，按用户要求推送对应分支，合并产生的提交与冲突解决结果一并提交。
- 不新增 NuGet 包（xUnit 测试包除外）；不引入 MVVM / DI 框架；`TorchlightBuild.Core` 不得引用 WPF。
- 数值计算只写在 `Core`，界面只做绑定与展示；新增计算必须配单元测试。
- 修改词条规则、公式、系数、种子数据 → 同步更新 `AGENTS.md` 与本文件提到的测试；`dotnet test` 通过后再提交。
- 不得把示例 / 占位数值表述为游戏真实数值；不确定的数据要明确标注“占位 / 待校准”。
- **新功能验证与计划默认基线模板**：使用 `计算模板/法系纠缠（T2）.json`（导入方式与纪律见 **1.1 节**），先跑改动前基线再对比改动后结果。
- **界面字体颜色（硬性规则）**：界面基底为黑色，任何文字都必须使用白色 / 浅色字体（`Brush.TextPrimary` = `#ECEFF6` 或 `#FFFFFF`），**禁止默认黑色字体**。尤其是「词缀选择的 roll 值」—— 下拉框选中值（`RollComboBoxStyle` 模板里的 `TextBlock`）与下拉项（`ComboBox.ItemTemplate` 里的 `TextBlock`）都必须显式写 `Foreground="#FFFFFF"`（不要依赖继承，`ContentPresenter` / 自定义 `DataTemplate` 内的 `TextBlock` 不写 `Foreground` 会落到默认黑字，在黑色基底上看不见）。新增任何控件模板 / 下拉框 / 列表项时同样遵守。
- **中文输入法（硬性规则）**：需要中文输入的搜索框 / 文本框**禁止用 `Text="{Binding ..., UpdateSourceTrigger=PropertyChanged}"` 双向绑定做实时过滤**（WPF + 微软拼音在输入法组合期间会被绑定回写打断，表现无法输入中文或丢字）。统一做法：`TextBox` 不绑 `Text`，在 code-behind 的 `TextChanged` 里把文本推给 ViewModel（如 `CharacterView.HeroQueryBox` → `HeroQuery`），输入法组合交给 `TextBox` 原生处理，只在字符提交后触发过滤。

## 10. 2026-12-31 配置页 / 技能页 / 装备页修复

- **装备页弹窗**：装备编辑弹窗各悬浮层（缝合传奇、高塔序列、腰带调香）绑定 `IsXxxDialogOpen` 时统一附加 `FallbackValue=Collapsed, TargetNullValue=Collapsed`，避免 `AffixEditor` 为空时默认 `Visible` 导致进入装备页即弹出调香词条弹窗。
- **技能页快捷等级**：头部能量徽章左侧新增「全部技能 20 级 / 21 级」按钮，`SkillLoadout.SetAllLevels(level)` 统一设置全部已装配技能（主动/被动主技能 + 辅助槽），空槽位不动，各项各自夹到 `1 ~ MaxLevel`（主动 21，被动/辅助 40）。
- **配置页**：
  - 迅法幻身默认 5 层，从配置页移除输入框；`BuildState.ExcitementStacks` 默认 5，旧档导入缺字段时也默认 5。标准模板 `法系纠缠（T2）.json` 未保存该字段，基准 DPS 随默认 5 层 × 2.6% 额外法术伤害变化。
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

## 20. 2027-01-01 计算页菜单按场景显示（显示关系写入配置文档）

- **用户要求**：计算页调整菜单显示，21 个菜单按场景显隐，且显示关系写入 `docs/计算页设计.md`；**后续对计算页的修改也要写入该文档**（已写入文档「总则」与文末「九、变更记录」）。
- **显示规则**（用户清单，`docs/计算页设计.md` 第二节；其中「纠缠」经用户确认修正为「技能模式 = 纠缠时显示」，原文误写为迸发）：核心 / 生存 / 生存状态 / 其他 / 光环&魔灵 / 灵药 / 冰结&麻痹 / 免疫 **永远显示**；攻击 = 攻击技能且计算模式直击；法术 = 法术技能且计算模式直击；持续 = 计算模式持续；法术迸发 = 技能模式迸发；纠缠 = 技能模式纠缠；恶化 = 计算模式直击且恶化几率 ≠ 0%；连续攻击 = 攻击技能且连续攻击几率 ≠ 0；伤害异常 = 计算模式直击或持续；地面 = 技能带「地面」标签；投射物 = 技能带「投射物」标签；战吼 = 玩家技能（技能页主动 5 行 + 被动 4 行）中有带「战吼」标签的技能；召唤物 = 技能带「召唤」标签；魔灵 = 技能带「魔灵」标签。增益计算模式仍只显示「增益」菜单。
- **Core**：新增 `Calculation/CalculatorMenuRules.cs`（`CalculatorMenu` 21 个菜单 + `Buff`、`CalculatorMenuContext`、`CreateContext`、`IsVisible`、`VisibleMenus`），纯规则不依赖 UI。
- **App（`CalculatorViewModel`）**：`CalculatorStatGroupViewModel` 新增 `Menu` / `SetMenu`，21 个分组构造后逐组登记菜单标识；新增 `BuildCalculationMenuContext()` 组装上下文（所选技能、计算模式、法术技能模式 `_isSpellSkill ? SpellMode : Normal`、`_statResults[DeteriorationChance].ResultValue > 0`、`_lastMultistrike.ChancePercent > 0`、`HasWarcrySkillInRows()`）；`HasWarcrySkillInRows()` 扫描主动 / 被动技能行是否装配「战吼」技能；`UpdateOutputGroupVisibility()` 按规则过滤 `_normalCalculationGroups`（保持原顺序、分组实例复用、集合未变化时不替换列表），`CalcRootSummary` 按当前可见菜单实时统计；`SelectedSkillMode` setter 新增调用 `UpdateOutputGroupVisibility()`（切换迸发 / 纠缠 / 普通立即刷新菜单）；技能选择提示文案改为「菜单按技能类型与计算/技能模式显示」。
- **顺带修复**：增益模式 5 个基础行（`BuffChargePoints / BuffDuration / BuffCooldown / BuffLifeRegenPerSecond / BuffManaRegenPerSecond`）此前未登记到 `_linkedStatVms`，导致任意一次计算应用结果在 `LinkedCalcRowMap` 回填时抛 `KeyNotFoundException`；现已在构造函数中登记为可点击行。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/CalculatorMenuVisibilityTests.cs`（14 项：永远显示菜单、无技能直击 / 召唤模式、法术直击 / 持续 / 迸发 / 纠缠 / 普通、攻击与连续攻击、恶化、地面、召唤物 / 魔灵、战吼、菜单顺序）；全量测试通过，Debug 构建 0 警告 0 错误；离屏 WPF 冒烟（`tools/.cache/menu_smoke`）以 `计算模板/法系纠缠（T2）.json` 验证 8 个场景菜单集合与根节点汇总，全部通过。

## 21. 2027-01-01 每次 / 每秒击中伤害逻辑调整

- **用户口径**：每次击中伤害 = 基础伤害计算所有适配倍率后的数值；每秒击中伤害 = 每次击中伤害 × 每秒频率。
- **Core**：
  - `DpsCalculator`：逐元素计算 `DpsElementResult.HitDamage`（基础点伤 × 普通增伤 × 额外乘区 × 承伤系数 × 暴击期望 × 技能等级 × 幻影 × 冰结 / 麻痹 × 霰弹有效命中倍率 × 纠缠附身等，不含速度）；汇总 `DpsResult.HitDamage`（× 连续攻击每击倍率）与 `DpsResult.FrequencyPerSecond`（速度 × 连续攻击频率倍率），`TotalDps = HitDamage × FrequencyPerSecond`；`Calculate` 末尾新增 `multistrikeHitFactor` / `multistrikeFrequencyFactor` 两个可选参数。
  - `CalculatorComputation`：连续攻击由「整体 `TotalDps × multistrike.DamageMultiplier`」改为拆分注入——每击倍率 = `AverageCountFactor`（连续攻击伤害递增），频率倍率 = `DamageMultiplier ÷ AverageCountFactor`（= 平均每轮攻击次数 ×（1 + 连续攻击攻速%））；哨卫技能两者恒为 1。恶化秒伤不再计入 `TotalDps`（非击中伤害），仅单独展示，文案改为「不计入核心每秒击中伤害」。
  - `AddMenuConfigRows`：「每次击中伤害」= `dps.HitDamage`（不再要求速度 > 0，未选技能或召唤物模式显示 `--`）；「每秒击中伤害」= `dps.TotalDps`；行卡片改为 每秒击中伤害（每次 × 每秒频率）/ 每秒频率 / 计算口径 / 每次击中伤害。
- **App（`CalculatorViewModel`）**：`ApplyDpsRow` tooltip 改为「每秒击中伤害 = 每次击中伤害 × 每秒频率」；`ApplyDpsDetail` 四卡第二张由「速度」改为「每秒频率」（`FrequencyPerSecond`），公式与逐元素 tooltip 注明 每次击中 / 每次 × 速度；每次击中伤害行与恶化秒伤行 tooltip 同步。
- **文档**：`docs/计算页设计.md`（第三节核心两行、第五节口径表、第八节代码落点、第九节变更记录）、`docs/agents/mechanics.md` 第 67 节、`docs/当前进度.md`。
- **测试与验证**：新增 `DpsCalculatorTests.Multistrike_SplitsIntoHitFactorAndFrequencyFactor`、`MenuConfigRowsTests` 新口径用例（每次 = `HitDamage`、每秒 = 每次 × 频率、恶化不计入）；`StatusEffectTests` 因浮点乘法顺序差异将比率容差由 5 位放宽到 4 位；全量 **1305 项**通过，Debug / Release 构建 0 警告 0 错误。

## 22. 2027-01-01 基础伤害行显隐（0 值且同菜单存在非 0 基础伤害行时隐藏）

- **用户口径**：所有基础伤害相关行，如果基础伤害为 0，且存在同菜单下其他基础伤害不为 0，则隐藏。
- **Core**：新增 `src/TorchlightBuild.Core/Calculation/CalculatorBaseDamageRules.cs`（纯规则：`ZeroTolerance = 1e-9`、`IsNonZero`、`VisibleFlags(IReadOnlyList<double>)` 非 0 行恒显示 / 0 值行仅当组内无非 0 行时显示、`IsRowVisible`）。
- **App（`CalculatorViewModel`）**：
  - 攻击 / 法术 / 持续 3 个分组由局部变量改为字段 `_attackGroup / _spellGroup / _dotGroup`，并保留完整行列表 `_attackGroupItems / _spellGroupItems / _dotGroupItems`；持续菜单 8 行基础点伤 VM 登记为 `_dotBaseFlatStats`、行枚举 `DotBaseFlatRows`（五系持续伤害 + 基础创伤 / 点燃 / 凋零伤害，顺序与菜单一致）。
  - 新增 `ApplyBaseDamageRowVisibility()`：攻击 5 行取 `_lastBasicFlatAttack` 五系 `FinalValue`、法术 5 行取 `_lastBasicFlatSpell`、持续 8 行取 `_statResults[DotPhysicalFlat ~ DotWitherFlat].ResultValue`，按同菜单整组调用 `CalculatorBaseDamageRules.VisibleFlags`；`ApplyBaseDamageRowVisibilityToGroup()` 仅在该组可见集合变化时 `UpdateItems`（复用分组实例、保留折叠状态、不触发多余列表通知）。
  - `UpdateOutputGroupVisibility()` 在常规模式过滤菜单后调用；未选技能 / 无结果 / 全 0 时全部显示；根节点汇总 `N 个分类 · M 项指标` 按过滤后的行数统计。
  - 范围说明：召唤物菜单「召唤物基础点伤」为该菜单唯一基础点伤行（恒显示，不构成「组内其他非 0 行」）；「每次击中伤害 / 每秒击中伤害」为倍率结算后的最终伤害，不属于基础伤害行；隐藏仅影响菜单列表展示，VM、计算与明细弹窗保留。
- **文档**：`docs/计算页设计.md` 总则第 7 条、第二节新增「基础伤害行显隐（2027-01-01，行级规则）」、第三节图例下适用范围说明、第八节代码落点、第九节变更记录；`docs/agents/mechanics.md` 第 70 节；`docs/当前进度.md`。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/CalculatorBaseDamageRulesTests.cs` 8 项（全 0 全显、混合隐藏 0 值、单非 0、全非 0、容差、持续 8 行、`IsRowVisible`、空输入）；离屏 WPF 冒烟新增基础伤害行断言（法术直击仅显示基础冰霜伤害、攻击直击仅显示基础冰霜伤害、持续注入火焰点伤仅显示火焰持续伤害、全 0 时 8 行全显）；全量 **1313 项**测试通过，Debug / Release 构建 0 警告 0 错误。

## 23. 2027-01-01 计算页百分比显示口径（去掉最基础的 100%，与移动速度一致）

- **用户口径**：计算页所有百分比显示的时候都要和移动速度一样，去掉最基础的 100%。
- **Core**：新增 `src/TorchlightBuild.Core/Calculation/CalculatorPercentDisplay.cs`：
  - `RemovesBaseHundred(row)`：仅结果本身包含基础 100% 的百分比行适用——普通角色口径「技能范围」（`BaseLabel == "基础技能范围"`；召唤物模式下核心「技能范围」合并自「召唤物技能范围」，本身已是净增益，不二次扣减）、攻击 / 法术 / 召唤物「暴击伤害」（基础 150% 含基础 100%）。
  - `TryGetNetPercent(row, out net)`：`ResultValue − 100`，`|net| < 1e-9` 规整为 0；`FormatValueText(row)`：适用行输出 `0.##%` 净百分比文本，其余行返回原 `ValueText`。
  - `ResultValue` / `PercentTotal` 等内部计算值保持不变（`BurstSkillCalculator`、`DpsCalculator`、`CalculatorComputation` 等仍按原值计算）。
- **App（`CalculatorViewModel`）**：
  - `ApplyResults` 中 `LinkedCalcRowMap` 回填行值改为 `CalculatorPercentDisplay.FormatValueText(rowResult)`（移动速度仍由 `FormatMoveSpeedDisplay` 单独格式化）。
  - `ApplyStatAffixDetail`：适用行明细结果卡改用净百分比，结果卡副标题追加「结果 = 最终值 X − 基础 100% = Y%」说明。
  - 更新技能范围、攻击 / 法术 / 召唤物暴击伤害行 tooltip，注明已去掉最基础的 100%（基础暴击伤害 150% 显示为 50%）。
  - 不适用范围：本身已按净增益计算的效果类行（光环效果、冰结 / 麻痹效果、加剧效果、收割、技能效果持续时间、投射物速度、魔灵之源效果、魔力封印补偿等）、原始几率 / 抗性 / 减伤 / 比例行（暴击率、格挡、抗性、减伤等）、倍率 / 加成类数值（召唤物技能倍率、每层麻痹额外增伤、法术迸发额外增伤等）。
- **文档**：`docs/计算页设计.md` 总则第 8 条、第二节新增「百分比显示口径（2027-01-01，去掉最基础的 100%）」、第三节核心 / 攻击 / 法术 / 召唤物对应行说明、第八节代码落点、第九节变更记录；`docs/agents/mechanics.md` 第 71 节；`docs/当前进度.md`。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/CalculatorPercentDisplayTests.cs` 5 项（技能范围净显示、召唤物合并行不二次扣减、三行暴击伤害净显示且 ResultValue 不变、0 / 负值规整、其他净值行不变）；离屏 WPF 导出核对：技能范围 154% → 54%、攻击/法术暴击伤害 470% → 370%、召唤物暴击伤害 155% → 55%、召唤物模式技能范围 0% 不变、移动速度 60%（10.4 米/秒）不变；全量 **1318 项**测试通过，Debug / Release 0 警告 0 错误。

## 24. 2027-01-01 暴击伤害数值显示调整（基础显示为 150%）

- **用户口径**：暴击伤害数值显示调整，暴击伤害基础显示为 150%。
- **改动**：`src/TorchlightBuild.Core/Calculation/CalculatorPercentDisplay.cs` → `RemovesBaseHundred` 仅保留普通角色口径「技能范围」，移除 `AttackCritDamage / SpellCritDamage / SummonCritDamage`；三行暴击伤害行值与明细结果卡恢复原始 `ValueText`（基础 150% 显示 `150%`，内部 `ResultValue` 不变）。
- **App**：`CalculatorViewModel` 三行暴击伤害 tooltip 由「已去掉最基础的 100%（基础 150% 显示为 50%）」改为「按原始口径显示（基础 150% 显示为 150%，不扣除基础 100%）」；同步 `ApplyResults` / `ApplyStatAffixDetail` 注释。
- **测试**：`CalculatorPercentDisplayTests.CritDamageRows_DisplayRemovesBaseHundred_ButResultValueStaysRaw` 改为 `CritDamageRows_KeepRawDisplay_BaseIs150Percent`（断言 `RemovesBaseHundred == false`、`FormatValueText` 返回原始文本、基础 150% 显示 150%）；全量 **1318 项**通过。
- **文档**：`docs/计算页设计.md`（最近更新、总则第 8 条、第二节「百分比显示口径」、第三节三行暴击伤害说明、第八节代码落点、第九节变更记录）、`docs/agents/mechanics.md` 第 71 节、`docs/当前进度.md`。

## 25. 2027-01-01 装备页：选择缝合传奇弹窗支持搜索

- **用户口径**：装备页调整，选择缝合传奇的时候可以搜索。
- **App（`EquipmentAffixEditorViewModel`）**：
  - 保留完整可缝合清单 `_allStitchLegendaryOptions`（仍按需求等级倒序）；`StitchLegendaryOptions` 改为过滤后的展示集合，由 `RebuildStitchLegendaryOptions()` 重建。
  - 新增 `StitchSearchQuery`（OneWay 显示，输入由 TextChanged 推送，避免打断中文输入法）、`SetStitchSearchQuery(string?)`、`MatchesStitchSearch`：按传奇装备名 / 类型名 / 分类名 / 词缀文本（T1 与 T0）/ 占位文本过滤，空格分隔多个关键词需全部命中，不区分大小写。
  - 新增 `StitchSummaryText`（未搜索时显示可选数量与搜索说明，搜索中显示「匹配 N / M 件 · 关键词」）、`HasNoStitchMatch`、`StitchEmptyHint`；打开弹窗（`OpenStitchDialog`）与选定缝合传奇（`SelectStitchLegendary`）时清空关键词并恢复完整清单。
- **App（`EquipmentView.xaml` / `.xaml.cs`）**：选择缝合传奇弹窗（`IsStitchDialogOpen`）标题提示下方新增搜索行（左：匹配摘要，右：「搜索缝合传奇」输入框 `StitchSearchBox`）；卡片列表外层改为 Grid，无匹配时居中显示 `StitchEmptyHint`；新增 `OnStitchSearchTextChanged` 调用 `vm.AffixEditor?.SetStitchSearchQuery(box.Text)`。
- **验证**：离屏冒烟（`tools/.cache/stitch_smoke`，88 件可缝合清单）：初始 88 件；关键词「永恒」→ 2 件；词缀关键词命中 1 件；多关键词（名称 + 类型）命中 2 件；无匹配 0 件且显示空结果提示；打开弹窗清空搜索恢复 88 件；选中「永恒」后关闭弹窗并写入实例。全量 **1318 项**测试通过，Debug / Release 0 警告 0 错误。
- **文档**：`docs/功能现状.md` 装备行补充搜索说明；`docs/当前进度.md`。

## 26. 2027-01-01 装备页：选词缀时 roll 值默认最大（满值）

- **用户口径**：装备页选择词缀的时候 roll 值默认选最大。
- **改动**：`EquipmentAffixEditorViewModel.BuildRollFields` 构造 `EquipmentAffixRollFieldViewModel` 时传入 `range.Max` 作为初始值（此前未传 → `SelectedOption` 为 null、需要手动选）；`EquipmentAffixRollFieldViewModel` 构造的初始值匹配失败时回退到最接近的选项（防止小数区间 Max 四舍五入后无法精确匹配导致仍为空）；`RollSectionTitle` 与 `ToolTipText` 文案由「必须选择」改为「默认满值，可下拉调整」。
- **效果**：打开前缀 / 后缀 / 基础词条选择弹窗、切换 T 阶时，每个波动区间的 roll 下拉默认显示该区间最大值，`HasAllRollValuesSelected` 立即为 true、`CanPick` 直接可用（未被重复占用时）；点击「选择」写入槽位的即默认满值，仍可手动下拉改小。
- **文档**：`docs/功能现状.md` 装备行；`docs/当前进度.md`。


## 27. 2027-01-01 技能自带词缀（首批 22 个主动技能）

- **用户口径**：计算页计算的时候要代入所选技能自带的词缀效果；按 `docs/未实现技能库.MD` 逐条实现技能描述中的词缀。
- **口径**：只解析所选主动技能当前有效等级（`selectedSkillLevel`）文本中**无条件的整行「该技能 …」自指词缀**；带条件前缀 / 触发前提的行（`每次加成使该技能 …`、`该技能消耗破击蓄能时 …`、`该技能引导时 …`、`每层增益使该技能 …`、`该技能每 N 秒 …`、`该技能击败敌人时 …` 等）不解析，保持未实现。
- **Core**：新增 `src/TorchlightBuild.Core/Calculation/SkillInnateAffixResolver.cs`：
  - `SkillInnateEffect` 枚举：`NormalDamage / ExtraDamage / NormalAttackSpeed / ExtraAttackSpeed / NormalCastSpeed / ExtraCastSpeed / CooldownRecovery / SkillRange / SkillEffectDuration / TraumaChance / IgniteChance / WitherChance / AddedTraumaFlat / AddedIgniteFlat / AddedWitherFlat / TraumaExtraDamage / IgniteExtraDamage / WitherExtraDamage`。
  - `SkillInnateAffixResult`（`HasSkill` / `Entries` / `HasAnyEffect` / `HasMoveSpeedConversion` / `ContributionsOf` / `Sum` / `Factor`（Π(1+v/100)）/ `MoveSpeedConversionRatioPercent` / `MoveSpeedConversionCapPercent`）；`Resolve(Skill? skill, int level)` 仅处理 `SkillKind.Active`，非主动返回 `None`。
  - 匹配行：`该技能[额外] ±N% 攻击速度 / 施法速度`、`该技能额外 ±N% 冷却回复速度`、`该技能[额外] ±N% 伤害`、`该技能[额外] ±N% 持续时间`、`该技能 ±N% 技能范围`、`该技能[额外] ±N% 创伤 / 点燃 / 凋零伤害`、`该技能 ±N% 创伤 / 点燃 / 凋零几率`（可带尾注「，且附加 X - Y 基础 Z 伤害」，其他尾注整行不计）、`该技能附加 X - Y 基础 创伤 / 点燃 / 凋零伤害`（区间均值）、`对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度`；数值支持 `(下限 - 上限)` 区间取上限，负值表示降低；贡献统一 `SourceTab = 技能`、`ItemTitle = 技能名`、`SourceBadge = 技能自带`、`SlotLabel = 技能描述`、`TierBadge = Lv.{等级}`、`CustomLabel = 技能自带`。
- **接入**：
  - `CalculatorComputation.Compute` 在 `selectedSkillLevel` 之后解析一次 `skillInnate`，透传 `AffixStatCalculator.Calculate(..., skillInnate:)`、`DotDamageCalculator.Calculate(..., skillInnate:)`、`DpsCalculator.Calculate(..., skillInnate:)`。
  - `AffixStatCalculator`：合成贡献注入攻速 / 每秒施法速度（普通 / 额外）、`DamageBonus`（普通伤害）、`ExtraDamageBonus`（额外伤害，仅展示与持续侧使用，直击由 `DpsCalculator` 逐元素乘入避免与 `ComputeExtraDamageByElement` 重复）、`SkillRange`、`SkillEffectDuration`、`CooldownRecoverySpeed` 标签化冷却贡献；`AttackSpeed` 行结算前按已结算 `MoveSpeed` 行的总加成 `(1 + 普通提高% ÷ 100) × 额外乘区 − 1` 换算移速转换额外攻速（封顶 M%，`CustomLabel = 移速转换攻速`，注入为该技能额外攻击速度）；`DamageBonus` 行 `FormulaHint` 追加「已并入所选技能自带…」。
  - `DpsCalculator`：`innateExtraFactor = Factor(ExtraDamage)` 乘入逐元素额外乘区，并将技能自带额外伤害贡献加入 `elementExtraList`；`ElementExtra` 结果与明细同步。
  - `DotDamageCalculator`：新增 `AddInnateAnomalyFlat`（异常基础点伤均值加入对应异常池）；`ResolveAilmentChances`（词缀列表几率 + 技能自带几率，仅角色侧 `Role`，召唤物侧只取 `Summon` 条款）；持续模式将技能自带异常额外伤害乘入 `weightedFlat` 对应异常池（`dotAffixesActive` 门控，直击模式不计），并在 `anomalyExtraNote` 注明。
  - `AdditionalStatCalculator`：按 `selectedSkillText` 逐行匹配 `该技能 ±N% 斩击几率` 注入 `SlashChance` 行（`CustomLabel = 技能自带`）。
- **首批覆盖（22 个主动技能）**：跃击 / 旋风斩 / 闪现 / 火箭跳 / 充能猛击 / 双重突刺 / 凋零刺击 / 侵蚀弹 / 燃烧射击 / 不竭弹雨 / 野蛮冲锋 / 集中上膛 / 瞬闪弓 / 迅影奔袭 / 螺旋击 / 陷落之罪 / 不祥 + 6 个斩击技能（旋风斩 / 专注斩 / 暴走巨刃 / 烈焰斩 / 冰凌斩 / 月华斩）。
- **清单文档**：`tools/gen_unimplemented_skills_md.py` 新增 `IMPLEMENTED_SELF_AFFIX`（22 个技能已实现自带词缀说明），汇总表新增「已实现自带词缀」列、主表新增「技能自带词缀」列（已实现 / —），文末新增「已实现：技能自带词缀（2027-01-01 首批，22 个技能）」清单；重生成 `docs/未实现技能库.MD`（仍列 766 个技能，标注 22 个已实现自带词缀；其余专属机制仍待实现）。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateAffixTests.cs` 21 项（解析器：非主动返回 None、旋风斩额外攻速与条件行忽略、闪现冷却回复逐级、跃击负额外攻速与移速换算、陷落之罪几率尾注定点伤、凋零刺击 / 侵蚀弹 / 燃烧射击 / 双重突刺 / 火箭跳、不祥逐级范围与持续时间、通用合成行；属性行：攻速翻倍、施法速度普通 / 额外、移速换算比例与封顶、伤害 / 额外伤害 / 技能范围 / 持续时间、斩击几率；直击：额外伤害 ×1.3、跃击攻速 −40% 乘 DPS；持续：凋零刺击点伤 / 几率、陷落之罪、侵蚀弹与燃烧射击额外异常伤害 ×1.3 且直击模式不计；计算页整链：旋风斩 / 凋零刺击）；全量 **1339 项**测试通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/功能现状.md`（技能自带词缀首批条目）、`docs/计算页设计.md`（最近更新、第二节「技能自带词缀」、第八节代码落点、第九节变更记录）、`docs/agents/mechanics.md` 第 73 节、`docs/当前进度.md`、`docs/未实现技能库.MD`（重生成）。


## 28. 2027-01-01 位移技能不计算 DPS；激发 / 防护 / 诅咒技能复核

- **用户口径**：「位移技能不需要计算 DPS，可以直接设为已实现；激发、防护、诅咒技能检查，这些技能可能已经实现过了」。
- **位移（11 个，直接设为已实现）**：`Leap_Attack / Blink / Shadow_Dash / Rocket_Jump / Frigid_Transmission / Centralized_Loading / Blink_Arrow / Swift_Shadow_Raid / Spiral_Strike / Speed_Phantom / Supreme_Descent`。
  - `SkillCalcModeRules` 新增 `MovementTag = "位移"`、`IsMovementSkill(Skill?)`、`IsMovementSkillById(string?)`（`AllowedModes` 不变；`Speed_Phantom` 同时是激发 → 仅「增益」）。
  - `DpsCalculator` 抽出 `FormulaBase` / `CreateEmptyResult`，新增 `NoDpsForMovement(skill, hint)`（`HasSkill=false`、`TotalDps=0`、`EmptyHint = "位移技能不计算每秒伤害（DPS）。"`）；`CalculatorComputation.Compute` 对位移技能短路为 `NoDpsForMovement`，技能自带词缀仍进入属性行、Buff 模式（`BuffCalculationCalculator`）与英雄算法不受影响（`HasSkill=false` 时英雄算法按 0 处理）。
  - 计算页：`CalculatorViewModel.ApplyDpsRow` 位移提示 tooltip、`UpdateOutputGroupVisibility` 的 `SkillSelectionHint` 显示「位移技能 → 不计算每秒伤害 DPS；技能自带词缀仍计入属性行」、`ApplyDpsDetail` 使用 `DpsResult.EmptyHint`；DPS 行显示 `--`。
  - 测试样本：原先以 `Leap_Attack` 作为直击 / 攻击样本的用例改为 `Hammer_of_Ash`（灰烬之锤）；`SkillModeTests.BreakSkillMode_...` 改为断言跃击破击模式 `HasSkill=false` / 秒伤 0 / 破击说明保留。
- **防护（11 个）复核**：此前技能页分组未收录（仅 激发 / 光环 / 诅咒 三组）→ `BuildAffixList.BuildSkillGroups` 增加 pass 3（徽标「防护」、`ProtectionAccentHex`），`EffectiveAffixExporter.alreadyInGlobalList` 同步；`AffixStatCalculator.MatchExtraDamageBonus` 增加 `label` 含「受到」过滤（承伤 / 减伤词缀只进减伤行与诅咒承伤乘区，不再误入「额外伤害加成」）：如寒冰盾「技能持续时，额外 -29% 受到的物理 / 火焰伤害」→ `HitDamageReduction` = 1 − 0.71×0.71。`Stoneskin` 文本为抓取错位行（「吸收 吸收70%受到的伤害…」），无有效属性行。
- **诅咒（8 个）复核**：此前已进列表 / 来源判定 / 承伤，但所有诅咒被无差别乘到全部元素。`CurseDamageResolver.CurseDamageTakenResult` 扩展为按类型分乘区：`TakenFactor`（通用）/ `HitTakenFactor` / `PhysicalTakenFactor` / `FireTakenFactor` / `ColdTakenFactor` / `LightningTakenFactor` / `ErosionTakenFactor` / `DotTakenFactor`；`CurseTakenPattern` 增加 `label` 捕获，`ApplyFactor` 对复合标签（如「物理和元素伤害」）按关键字独立累计；`DpsCalculator` 直击 `takenFactor` 改为 通用 × 元素因子 × 状态 × 击中因子，`DescribeCurseTaken` 列入公式提示；`DotDamageCalculator.Calculate(..., curseDotTakenFactor)` 仅持续模式（`CalcMode == Dot`）乘入持续秒伤并注明。`AilmentChanceCalculator` 新增 `CurseSkillChancePattern`：仅「技能 / 诅咒」分组解析「被诅咒的敌人被击中时，+N% 几率创伤 / 被点燃 / 凋零」（易伤 → 创伤、炽热 → 点燃、邪恶侵蚀 → 凋零，各 +10% 计入角色侧专属几率）。`Ominous`「被诅咒的敌人可以获得恶兆」仍未实现（其余自带词缀已由 `SkillInnateAffixResolver` 覆盖）。
- **激发（27 个）复核**：原有机制已进入词缀列表并参与属性行 / 额外伤害乘区（既有测试 `BuildAffixListTests.ExciteSkillFromAffixList_ContributesToExtraDamageBonus` 为证），本次未改动；已知口径：条件前缀行（「技能持续时…」「增益持续时…」「每影响一个敌人…」）按常驻计入，标签限定行（如瞄准「投射物和射线技能额外 +35% 伤害」）未按所选技能标签过滤，按通用额外增伤计入。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/SkillLibraryAuditTests.cs` 40 项（位移标签与白名单一致、11 个位移技能均无 DPS 且提示含位移、闪现 21 级自带冷却回复 +25% 仍进属性行；防护技能入列表与减伤行、全部防护技能可生成分组、承伤词缀不进额外伤害且不改 DPS；诅咒按类型分乘区含复合标签与无来源关闭、7 个诅咒技能真实文本因子、元素限定诅咒只加成对应元素、苦痛纠缠仅持续模式生效、易伤 / 炽热 / 邪恶侵蚀 +10% 异常几率）；全量 **1379 项**测试通过，Debug 构建 0 警告 0 错误。
- **清单文档**：`tools/gen_unimplemented_skills_md.py` 增加 `MOVEMENT_SKILLS`（`calc_mode` 位移输出「位移（不计算 DPS）」/ 激发+位移输出「增益（位移·不计算 DPS）」）、`IMPLEMENTED_SELF_AFFIX` 补齐 11 个位移技能（26 个已实现）、文末新增「技能复核：位移 / 防护 / 诅咒 / 激发」章节；重生成 `docs/未实现技能库.MD`。
- **文档**：`docs/功能现状.md`、`docs/计算页设计.md`（最近更新、第二节「位移 / 防护 / 诅咒 / 激发技能复核」、第八节代码落点、第九节变更记录）、`docs/agents/mechanics.md` 第 74 节、`docs/当前进度.md`、`docs/未实现技能库.MD`（重生成）。


## 29. 2027-01-01 创想鬼才特性：大特性 / 小特性分组

- **用户口径**：创想鬼才特性分为大特性与小特性；**大特性** = 灵感狂潮、思维领域、危机创造、思想风暴；**小特性** = 超音速协议、超防护模组、妙手巧得定律、妙想熵增法则、妙想自动程式、多元耦合方程、超载共鸣猜想、应急灵感投递。规则：**同等级大特性可选 1 个，同等级小特性可选 1 个**（互不排斥，可同时生效）。
- **数据（`Data/heroes.json`）**：为 12 个特性新增 `category`（`major` / `minor`）字段：大特性 = 45 灵感狂潮 820011、60 思维领域 820021、60 危机创造 820022、75 思想风暴 820031；小特性 = 45 超音速协议 820041 / 超防护模组 820042、60 妙手巧得定律 820051 / 妙想熵增法则 820052 / 妙想自动程式 820053、75 多元耦合方程 820061 / 超载共鸣猜想 820062 / 应急灵感投递 820063。原 75 级「灵光跃迁」820032 不在大 / 小特性清单内，已从数据移除（`tools/fetch_tlidb_heroes.py` 新增 `TRAIT_CATEGORY_OVERRIDES` 与 `EXCLUDED_TRAITS` 保留分类并跳过已移除特性）。
- **Core**：
  - 新增 `Heroes/HeroTraitCategory.cs`（`HeroTraitCategory { None, Major, Minor }` 与 `HeroTraitCategoryRules.DisplayName() / Key() / Parse()`）。
  - `HeroTrait` 新增 `Category`（构造可选参数，默认 `None`）；`HeroTraitGroup` 新增 `Category` / `IsCategorized`；`Hero.ChoiceGroups` 改为按 `(RequiredLevel, Category)` 分组（按等级升序、同等级大特性在前小特性在后），新增 `Hero.HasTraitCategories`；`HeroDatabase` 解析 `traits[].category`。
  - `HeroTraitSelection`：分组查找改为 `FindGroup(trait)` 按「需求等级 + 分类」定位；`Select` 同组替换、`Deselect` 唯一候选组不可取消、`PruneInvalidSelections` 每组只保留 1 个；`PointsTotal`：树状 = 携带追忆数（≤ 3），非树状 = 已由追忆激活的分组数（普通 ≤ 3，创想鬼才 ≤ 6）；`ChoiceCount` / `ActivatedCount` 随分组数变化（普通 4，创想鬼才 7）。创想鬼才 45 级大特性（灵感狂潮）与 75 级大特性（思想风暴）为唯一候选组，追忆已携带且等级足够时自动选中且不可取消；小特性均多选 1，按默认选择取首个可激活项。
  - 效果：90 级默认选中 基础 + 6 个（45 大 / 小、60 大 / 小、75 大 / 小）；同等级替换大特性不影响小特性、替换小特性不影响大特性；卸下对应追忆会同时清理该等级大 / 小已选；BD 导出导入按 `SelectedTraitIds` 原样往返 6 个特性。
- **App**：
  - `HeroTraitViewModels.cs`：`TraitColumnViewModel` 新增 `Category` / `IsCategorized` / `CategoryLabel`，`RequiredLevelText` 显示「45级 · 大特性 / 小特性」（普通英雄保持「45级」），`Hint` 显示「大特性 2 选 1」等；`HeroOptionViewModel.MechanicLabel` 对带分类英雄显示「大/小特性」。
  - `CharacterViewModel.cs`：`MechanicBadge` 显示「普通 · 大/小特性」，`MechanicHint` / `TraitInteractionHint` 说明同等级大 / 小特性各选 1 个；`BuildGroups` 对 `HasTraitCategories` 使用专用布局（画布 1040 × 580：基础节点左侧 `(104,285)`，45 / 60 / 75 三列 x = 320 / 610 / 900，上排大特性组 y = 140 候选朝上、下排小特性组 y = 410 候选朝下；`ComputeCategorizedOffsets`），普通英雄保持原 1020 × 540 三列向上扇形布局；`IsEdgeActive` 支持 `group:{等级}:major|minor` 连线键；详情 `RequiredText` 附「大特性 / 小特性 N 选 1」。
- **测试与验证**：`HeroTraitSelectionTests` 更新 `Normal_Heroes_Have_Groups_At_45_60_75_Without_Duplicate_Choice`，新增 `Creative_Genius_Splits_Traits_Into_Major_And_Minor_Groups`、`CreativeGenius_Selects_One_Major_And_One_Minor_Per_Level`、`CreativeGenius_Memory_And_Level_Gate_Major_And_Minor_Groups`、`CreativeGenius_Six_Trait_Selection_RoundTrips_Through_Json`；全量 **1383 项**测试通过，Debug 构建 0 警告 0 错误。离屏 WPF 冒烟（`tools/.cache/trait_category_smoke`）验证 6 组标签与追忆对应、13 节点 / 18 连线且画布内不重叠、默认 7 个（含基础）、大 / 小独立替换与取消、唯一大特性不可取消、60 级锁定 75 级、旧特性灵光跃迁无节点、普通英雄仍 3 组 / 4 个。
- **文档**：`docs/agents/core-rules.md`（第 7 节数据、模型、规则、界面约定）、`docs/工作档案/英雄特性实现进度.md`、`docs/功能现状.md`、`docs/agents/ui-conventions.md`、`docs/agents/mechanics.md` 第 75 节、`docs/当前进度.md`。

## 30. 2027-01-01 技能自带词缀第三批：同名词缀共用实现（19 个新增已实现主动技能）

- **口径**：同名词缀家族在多技能间共用同一套解析与计算实现（`SkillInnateAffixResolver` + 既有属性行），本批覆盖 5 类 19 个主动技能（已实现 26 → 45 / 214）：
  - `该技能 +N 穿透次数`（6 技能，+2 / +4）→ `SkillInnateEffect.ProjectilePenetration`，注入「投射物穿透次数」行，与词缀池 `+N 穿透次数` 加算。
  - `该技能 +N 弹射次数`（3 技能）→ `ProjectileBounce`，注入「投射物弹射次数」行，与词缀池 `+N 弹射次数` 加算。
  - `该技能发射的投射物永久穿透`（7 技能）→ `PermanentPenetration`，注入穿透行并显示「永久穿透」（贡献值 0，`CustomLabel = "永久穿透"`）。
  - `该技能引导时， -N% 移动速度`（3 技能，均 -30%）→ `ChannelMoveSpeed`（Percent），注入「移动速度」行与 `+N% 移动速度` 词缀同池加算；**当前口径：选中带该行的引导技能即常驻计入，不区分是否正在引导**。
  - `每 +N 额外引导层数上限，该技能额外 N% 伤害`（4 技能，均 +1 / +21.5%）→ 读入 `extraGuideStacks = AdditionalStatCalculator.CalculateGuideLayerUpperBonus(list)`（词缀列表 `+N 引导层数上限` 合计）；`steps = floor(extra / step)`，`total = steps × perStep`，生成 `SkillInnateEffect.ExtraDamage` 条目（`CustomLabel = "额外引导层数上限"`），同源加算为单一额外乘区 `×(1 + total/100)`，同时作用于直击秒伤与持续秒伤；无额外层数不产生条目。
- **文件**：`src/TorchlightBuild.Core/Calculation/SkillInnateAffixResolver.cs`（4 个枚举值 + 4 条整行正则 + 行预筛追加「以『每』开头」+ `MakeEntry` 新增 `customLabel` 可选参数）；`AdditionalStatCalculator.cs` 新增 `CalculateGuideLayerUpperBonus`；`CalculatorComputation.cs` 计算 `extraGuideStacks` 并传给 `Resolve`；`AffixStatCalculator.cs`（穿透 / 弹射行 `CalcProjectileStackCountRow` 新增 `additional` 入参、`PermanentPenetrationLabel = "永久穿透"`、`MoveSpeed` 注入 `ChannelMoveSpeed`）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateSharedAffixTests.cs` 32 项（6 穿透 / 3 弹射 / 7 永久穿透 / 3 引导移速 / 额外层数 0-3 层缩放 / 词缀联动 / 移速与词缀叠加）；更新 `SkillInnateAffixTests` 旋风斩用例（新增 `ChannelMoveSpeed` 条目断言）。全量 **1414 项**通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/未实现技能库.MD`（生成器 `tools/gen_unimplemented_skills_md.py` 新增「同名词缀共用」批次表与 `SHARED_INNATE_AFFIX_FAMILIES`，45 个已实现）；`docs/计算页设计.md`；`docs/agents/mechanics.md` 第 76 节；`docs/功能现状.md`；`docs/当前进度.md`。

## 31. 2027-01-01 技能自带词缀第四批：同名词缀共用实现（地面蓄能 / 同目标命中，17 个新增已实现主动技能）

- **口径**：本批 2 个同名词缀家族共用实现，已实现自带词缀技能 45 → 62 / 214：
  - **地面蓄能每层增伤**（10 技能）：`每消耗 1 地面蓄能，该次技能额外 +N% 伤害`（9 技能：烈焰释放 / 寒霜地面 / 恶煞缠身 / 荆棘之域 / 潮汐之泉 / 陨星 / 雷暴地带 / 冥渊之手 / 电光涟漪，寒霜地面文本缺 + 号）+ 变体 `每消耗 1 层地面蓄能，地面内的敌人额外 +N% 受到的该技能伤害`（侵蚀弹）→ `SkillInnateAffixResolver` 解析为 `ExtraDamage` 条目（`CustomLabel = "地面蓄能"`，每层 26%），按**每次释放消耗 1 层、满层常驻**计入额外伤害乘区 `×(1 + 每层% ÷ 100)`，直击与持续同时生效。英雄特性「与深海共舞」基础特性 Lv.5「人造月亮：地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32%」通过 `HeroTraitEffectBuilder` → `HeroTraitEffects.GroundChargePerStackPercent` 覆盖每层数值（仅 Lv.5 起）。计算页「地面 · 每层蓄能额外伤害」行由未实现占位改为实际行（无描述显示 `--`）。
  - **地面蓄能层数上限**（11 技能）：`该技能的地面蓄能层数上限为 N` → `AdditionalStatCalculator` 读取所选技能文本作为「地面 · 地面蓄能层数」行基础层数（未指定默认 1 层；N 均为 1），再叠加词缀 `+N 地面蓄能层数上限`。
  - **同目标命中规则**（`SkillShotProfileResolver` → `SkillShotProfile.CanHitSameEnemy`）：`一般情况下，该技能发射的投射物无法命中同一个敌人`（分裂射击 / 侵蚀投掷 / 冰锥术，3 技能）→ 所有投射物模式有效命中倍率按 1 计；`可以命中同一个敌人 / 可以击中同一个敌人`（投射物 / 爆炸箭矢 / 爆炸和斩击 / 射线和爆炸 / 尖刺 / 猛击和爆炸等 11 技能，带「投射物」标签者生效：五彩魔矢 / 标记箭雨 / 冰魄射线 / 炽炎穿弹 / 飞箭英灵 / 刀锋回旋 / 箭雨等）→ 允许同目标命中，保留霰弹衰减折算；未声明规则的投射物技能维持既有默认（按霰弹衰减折算）。`DecaySource` / `FormulaHint` 记录声明行与生效结果。
  - 暂未解析：`该技能每 0.5 秒获得一层地面蓄能`（等同默认回复 100% 基准）、`该技能基础地面数量上限为 1`、`该技能造成的持续伤害状态无法扩散`、暗影之沼「沼泽地面每次移动…额外 +26% 持续伤害（不对异常伤害生效）」等条件 / 默认值描述（暗影之沼仅「地面蓄能层数上限」行已实现，清单中已注明）。
- **文件**：
  - Core：`SkillInnateAffixResolver.cs`（新增 `GroundChargeExtraDamageRegex` / `GroundChargeTakenDamageRegex`，`Resolve` 新增 `groundChargePerStackOverridePercent` 参数）；`HeroTraitEffects.cs`（构造函数末尾新增可选 `groundChargePerStackPercent`，新增 `GroundChargePerStackPercent` 属性与 `GroundChargePerStackRegex` 扫描）；`CalculatorComputation.cs`（`Resolve` 传入特性覆盖值；`AddMenuConfigRows` 用 `ExtraDamageBonus` 行中 `CustomLabel == "地面蓄能"` 的贡献生成「每层蓄能额外伤害」行）；`AdditionalStatCalculator.cs`（`SkillGroundChargeStackCapRegex` + `BuildGroundChargeStackCapRow(contributions, skillBaseStacks)`）；`SkillShotProfile.cs`（`CanHitSameEnemy` 可选参数/默认 true、`CanHitSameEnemyRegex` / `CannotHitSameEnemyRegex`、有效命中倍率限制与提示文案）。
  - 测试：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateGroundChargeTests.cs`（25 项）与 `tests/TorchlightBuild.Core.Tests/SameTargetHitRuleTests.cs`（10 项）；更新 `DotAffixModeTests`（寒霜地面持续秒伤 ×1.26）、`ExtendedFeatureTests`（寒霜地面地面深 1.59 × 1.26）、`MenuConfigRowsTests`（每层蓄能行改为已实现、仅灵药持续时间为未实现占位）。
- **验证**：`dotnet build TorchlightBuild.sln --no-incremental` 0 警告 0 错误；全量 `dotnet test` **1449 项**通过（1414 → 1449，+35）。
- **文档**：`docs/未实现技能库.MD`（生成器 `tools/gen_unimplemented_skills_md.py` 追加第四批技能与 `SHARED_INNATE_AFFIX_FAMILIES_BATCH4` 表，62 个已实现）；`docs/计算页设计.md`（最近更新 ⑨、第二节第 7 点、第十三节地面行、第六节占位行、变更记录）；`docs/agents/mechanics.md` 第 77 节；`docs/功能现状.md`；`docs/当前进度.md`。

## 32. 2027-01-01 技能自带词缀第四批补充：口径修订（满层地面蓄能 / 特性引导层数 / 标签过滤）

- **口径（用户确认）**：
  - **地面蓄能按满层**：`每消耗 1 地面蓄能，该次技能额外 +N% 伤害`（含侵蚀弹变体）由「每次释放 1 层」改为按计算页「地面蓄能层数」行满层层数折算：合计% = 每层% × 层数（同源加算不叠乘），`ExtraDamage` 条目 `Value` 即合计%；特性「与深海共舞」基础特性 Lv.5 人造月亮覆盖每层为 32% 后再乘层数；计算页「每层蓄能额外伤害」行显示每层%、满层层数与乘区。
  - **暗影之沼持续伤害变体**：`每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）` → 新增 `SkillInnateEffect.DotExtraDamage`（`CustomLabel = 地面蓄能·持续伤害`，每层 26% × 满层层数，受 32% 覆盖），仅由 `DotDamageCalculator` 乘入该技能自身元素持续池（不作用于创伤 / 点燃 / 凋零异常池），不进通用「额外伤害加成」行。
  - **额外引导层数上限**：取计算页「引导层数上限」行的**额外增量**（词缀 `+N 引导层数上限` + 英雄特性整行「+N 引导层数上限 / 引导上限」），**不含技能基础 5 层**（用户确认）；多层同源加算单一额外乘区 `×(1 + 每层% × 额外层数 ÷ 100)`（不叠乘）。「引导层数上限」行同步计入英雄特性贡献与来源明细（排除「每有 +1 引导层数上限或下限…」等条件文本）。
  - **同目标命中规则适用范围**：按技能模式（单次击中 / 全中）区分——仅带「投射物」标签、可选「1 个投射物 / 所有投射物」的技能模式生效；单次击中恒按 1 个投射物；全中模式按技能文本声明（无法命中同一个敌人 → 有效命中倍率 1；可以命中 / 击中同一个敌人 → 保留霰弹衰减折算）。非投射物技能（冰凌斩 / 灼热射线 / 高能光束 / 荆天棘地 / 雷降 / 爆裂锤）的同名行不参与（无技能模式）。
  - **激发技能标签限定行按所选主技能标签过滤**：新增 `SkillTagLineFilter`（`AffixStatCalculator.cs` 之外新文件 `src/TorchlightBuild.Core/Calculation/SkillTagLineFilter.cs`），识别「近战技能」「投射物和射线技能」「攻击投射物技能」「法术投射物技能」「终极技能」「强化技能」等标签限定短语（「和 / 与 / 及 / 、」= 任一；连写 = 全部），仅所选主动栏第 1 槽主技能带对应标签时计入；限定词后不紧跟「额外 / 的 / 数值」的条件引用文本不过滤；`BuildAffixListBuilder.BuildSkillGroups` 的激发行（pass 0）对不匹配行保留展示并设置 `IncludeInCalculation = false`，不参与任何计算。
- **文件**：`SkillInnateAffixResolver.cs`（`DotExtraDamage`、`GroundChargeDotExtraDamageRegex`、`Resolve(..., groundChargeStacks = 1)`、地面蓄能乘层数）；`CalculatorComputation.cs`（`extraGuideStacks` 取含特性的增量、`groundChargeStacks` 取满层行值并传入、每层蓄能行按满层展示，`AddMenuConfigRows` 新增 `skillInnate` 参数）；`AdditionalStatCalculator.cs`（`CalculateGuideLayerUpperBonus(list, blessings, traitEffects)`、`CalculateGroundChargeStacks`、`guideUpper` 合并特性贡献）；`HeroTraitEffects.cs`（`GuideLayerUpperExtra` + 整行 `GuideLayerUpperTraitRegex`）；`DotDamageCalculator.cs`（`innateDotExtraFactor` 仅乘 `elementFlat` 项并写入说明）；`SkillTagLineFilter.cs`（新）；`BuildAffixList.cs`（激发行 `IncludeInCalculation`）。
- **测试**：更新 `SkillInnateGroundChargeTests`（暗影之沼变体改为 `DotExtraDamage`、满层 1/2/3 层与 32% 覆盖、词缀联动、仅影响持续池）4 项、`SkillInnateSharedAffixTests`（额外引导层数不含基础层、特性 +1 计入行与增伤、`CalculateGuideLayerUpperBonus` 含特性、海沫的夜曲条件行不计入）4 项、`SameTargetHitRuleTests`（`Spikeburst` / `Hammer_of_Ash` 可同目标；6 个非投射物技能为范围外）2 项；新增 `SkillTagLineFilterTests` 7 项（标签过滤单测 5 + 公牛之怒 / 瞄准词缀列表接入 2）；全量 **1472 项**通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/未实现技能库.MD`（生成器更新后重生成，62 个已实现）；`docs/计算页设计.md`（最近更新 ⑩、第二节规则 / 第 6-8 点 / 激发复核第 4 点 / 第九节变更记录）；`docs/agents/mechanics.md` 第 78 节；`docs/功能现状.md`；`docs/当前进度.md`。

## 33. 2027-01-01 技能自带词缀第五批：机制说明行 + 按行值换算的额外伤害 + 「射线条数」行（15 个新增已实现主动技能）

- **口径（用户确认）**：
  - **机制说明行 → 登记为已实现、不产生数值**：`该技能每 0.5 秒获得一层地面蓄能`（11 地面技能）、`该技能基础地面数量上限为 N`（10）、`该技能的地面蓄能未回满时，无法消耗地面蓄能`（侵蚀弹）、`该技能只能生成 N 片地面`（暗影之沼）、`该技能造成的持续伤害状态无法扩散（不含异常状态）`（7 持续技能）、`该技能基础哨卫数量上限为 N`（9）、`该技能最多只能放置 N 个哨卫`（绝境阵）、`该技能引导时可以移动 / 引导该技能时可以移动`（旋风斩 / 充能猛击 / 不竭弹雨 / 环绕飞刃 / 调谐力场）、`该技能无法被触媒技能辅助`（疾风裂地斩）、`该技能和部分位移技能共享冷却时间`（闪现 / 至高降临）→ `SkillInnateEffect.MechanicNote`（`Value = 0`、`Kind = Flat`、`CustomLabel = 机制说明`），不进入任何属性行 / 乘区，仅在「技能自带」明细展示原文。
  - **按行值换算的额外伤害**（`每 X → 该技能额外 N% 伤害`）：解析阶段登记规则条目（`Value = 每单位百分点 = 每步% ÷ step`），`CalculatorComputation` 在首轮 `AffixStatCalculator.Calculate` 之后调用 `SkillInnateAffixResolver.AppendRowScaledDamage` 折算为 `ExtraDamage` 条目（同源加算单一额外伤害乘区 `×(1 + 合计% ÷ 100)`，不逐点叠乘；无基数不产生条目），需要时以追加结果重算属性行一次：
    - `每 +1% 攻击速度，该技能额外 0.2% 伤害`（群峰压顶 / 疾风裂地斩）→ **仅按「攻击速度加成」行的普通攻击速度提高%（`PercentTotal`）**，不含额外攻速乘区，负值按 0；+100% → 额外 +20%。
    - `该技能每 +1 投射物数量，额外 +N% 伤害`（碎冰刺击 +8% / 雷光飞矢 +5%）→ 基数 = 「投射物数量」行实际总数（`ActualValue ?? ResultValue`，≥1）；碎冰刺击 2 个 → +16%。猎犬獠牙 `detailsText` 有此行但 1~21 级成长文本未包含（解析按 `Skill.TextAt`），当前不产生条目。
    - `该技能每 1 投射物穿透次数， 额外 +7% 伤害`（炽炎穿弹）→ 基数 = 「穿透次数」行合计（技能自带 +2 + 词缀）；4 次 → +28%。
    - `每 1 射线条数，该技能额外 21.5% 伤害`（毁灭光炮）→ 基数 = 新增「射线条数」行实际条数；1 条 → +21.5%，`+4 射线条数` → 5 条 → +107.5%。
  - **新增「射线条数」行**（`CalcAffixStatRow.RayCount`，计算页「投射物」菜单第 5 行，行位 172 → 173）：基础条数 = 技能文本「基础发射 N 条射线」（未声明默认 1）+ Σ「+N 射线条数」词缀（区间取上限、天赋按投入点数放大，跳过「每 / 转化 / 不受 / 影响 / 额外条数」片段）；`SkillNoRayCountBonusRegex` 命中（`该技能发射的射线不受射线条数加成影响` 冰霜羁绊 / `不受射线条数加成和折射次数加成影响` 冰魄射线 / `该技能的射线条数不受数量加成` 雷暴射线 / `该技能的射线数量不受射线条数影响` 流焰炎蛇引）时词缀不生效、按基础条数封顶；毁灭光炮 `该技能发射的射线不受任何加成影响` 不封锁射线条数（射线长度加成转技能范围口径）。`AdditionalStatCalculator.CalculateRayCount(list, selectedSkillText, blessings, traitEffects)` 与行值同口径。
- **文件**：
  - Core：`Calculation/SkillInnateAffixResolver.cs`（枚举新增 `MechanicNote` / `ExtraDamagePerAttackSpeed` / `ExtraDamagePerProjectileCount` / `ExtraDamagePerPenetration` / `ExtraDamagePerRayCount`；13 条新整行正则；`TryParseLine` 插入机制说明与换算分支；`TryParseRowScaledDamage`、`AppendRowScaledDamage`、`SkillInnateAffixResult.Append`、`FormatNum`；`Resolve` 行预筛补充 `不受射线条数加成` 前缀）；`Calculation/AffixStatCalculator.cs`（`CalcAffixStatRow.RayCount` + `IsSpecialStatRow` 纳入）；`Calculation/AdditionalStatCalculator.cs`（`SkillBaseRayCountRegex` / `SkillNoRayCountBonusRegex` / `RayCountAffixRegex`、`CalculateRayCount`、`ParseSkillRayCount`、`SumRayCountBonus`、`RayCount` 行与 `BuildRayCountRow`）；`Calculation/CalculatorComputation.cs`（局部函数 `CalculateStats`、首轮结算后 `AppendRowScaledDamage`、`ReferenceEquals` 判断按需重算）。
  - App：`ViewModels/CalculatorViewModel.cs`（`DetailStatKind.RayCount`、`LinkedCalcRowMap`、投射物分组「射线条数」行 + 投射物 / 穿透 / 弹射行 tooltip 补充技能自带口径，注释 172 → 173）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateBatch5Tests.cs` 58 项（机制说明登记 theory 41 行 + 全主动技能不产生数值不变量；4 类换算解析 / 非伤害行排除 / `Append` 引用语义 / 射线条数行基础条数与封顶 / `AppendRowScaledDamage` 攻速仅普通提高%·投射物·穿透·射线条数 / 计算页整链：毁灭光炮 1→5 条 +21.5%→+107.5%、群峰压顶 +100% 攻速 +20% 且额外攻速不计、炽炎穿弹 2→4 穿透 +14%→+28%、碎冰刺击受投射物数量封顶 +16%、疾风裂地斩机制说明 + 换算、合成攻击技能 DPS 比 = 乘区比）；更新 `SkillInnateAffixTests` 2 项（旋风斩 3 条、闪现含机制说明）。全量 **1530 项**通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/未实现技能库.MD`（生成器 `tools/gen_unimplemented_skills_md.py` 新增 `BATCH5_APPEND` 与 `SHARED_INNATE_AFFIX_FAMILIES_BATCH5`，77 个已实现 / 214）；`docs/计算页设计.md`（最近更新 ⑪、第二节第 3/5/9 点、第 14 节投射物 6 行、第八节代码落点、第九节变更记录）；`docs/agents/mechanics.md` 第 79 节；`docs/功能现状.md`；`docs/当前进度.md`。

## 34. 2027-01-01 技能自带词缀第六批：机制说明补全 + 数值条件族 + 配置项「战吼影响敌人数量」（已实现自带词缀技能 77 → 166 / 214）

- **用户口径（已确认）**：第六批范围 =「机制说明补全 + 数值条件族」；带层数上限的条件行 =「战吼按照配置来，配置页新增战吼影响敌人数量，默认 5；剩下的按照满层」；阶数条件行（`至少为 3 阶时…`）=「视为始终满足」；`每层引导层数使…` =「取『引导层数上限』行总值」。
- **机制说明第二批**（`SkillInnateEffect.MechanicNote`，`Value = 0`、`Kind = Flat`、`AffixName / CustomLabel = 机制说明`，不进入任何属性行 / 乘区）：`BuffHeaderRegex`（效果标题行，可带内容）、`CurseHeaderRegex`、`ChargeProgressRegex`、`PeriodicMechanicRegex`、`SummonCapNoteRegex`、`MechanicSentenceRegex`（扩至约 50 句）、`ProjectileRestrictionRegex`（投射物限制）。
- **阶数条件**：`StagePrefixRegex` 剥离「（该技能持续时，）至少为 N 阶时，」前缀后按普通行解析，命中条目 `Text` 回填原文整行；含 `BareExtraDamageRegex`（`额外 ±N% 伤害`、`终极技能额外 ±N% 伤害` 仅技能带「终极技能」标签生效）、`BaseRadiusRegex`（`该技能 ±N% 基础半径` → `SkillRange`）。
- **战吼 / 标记「每影响一个敌人，…，上限 N 层」**：`Resolve(..., warcryEnemyCount = 5)`，`layers = min(max(warcryEnemyCount, 0), N)`，0 层不产生条目；`PerEnemyStackRegex` + `TryParsePerEnemyStack` 按效果片段映射 `ExtraDamage`（标签「战吼·破击技能伤害 / 破击异常伤害 / 挥斩技能伤害 / 挥斩异常伤害 / 连携终结技伤害 / 召唤物伤害 / 伤害」）/ `MoveSpeed`（Extra）/ `DamageTakenReduction`（Reduction）/ `BreakChargeRecovery`（Percent）/ `MarkEffect`（Percent）。
- **其余满层条件族**：`PerBuffLayerSpellDamageRegex`（奥术回环 → `ExtraDamage` 36%）、`PerBuffLayerCritDamageRegex`（炽焰旋风 → `CritDamage` 210）、`SummonerStackRegex`（崛起之刃 → `ExtraDamage` 25.5%）、`CappedPerUnitDamageRegex`（追迹冰矢 24% / 月华斩 70% / 荆棘之域 100% → `ExtraDamage` 取上限）、`NearbyEnemyFullStackRegex`（岩爆 → `ExtraDamage` 28% + `SkillRange` 24%）、`BreakChargeRangeRegex`（裂地重击 → `SkillRange` Extra 10%）。
- **引导层数范围**：`PerGuideLayerRangeRegex` → `SkillRangePerGuideLayer`（野蛮冲锋 12% / 呼啸烈风 10%）；`AdditionalStatCalculator.CalculateGuideLayerUpperTotal`（技能基础 + 词缀 + 英雄特性）→ `AppendRowScaledDamage(innate, stats, rayCount, guideLayerUpper)` 追加 `SkillRange`（Percent）条目并重算属性行（野蛮冲锋 5 层 → 技能范围 100% → 160%）。
- **Core**：`Calculation/SkillInnateAffixResolver.cs`（枚举新增 `SkillRangePerGuideLayer` / `CritDamage` / `BreakChargeRecovery` / `MarkEffect` / `MoveSpeed` / `DamageTakenReduction`；新增 18 条正则；`Resolve` 行预筛补充 `对技能范围`、`对该技能射线长度加成的`、`释放该技能`、`技能持续时`、`击败敌人`、`每隔`、`使用该技能`、`任意情况下`、`拥有战意时`、`每秒消耗` 前缀；`TryParseLine` 新分支与 `stageStripped` 参数；`TryParsePerEnemyStack`、`TryParseFullStackValue`、`AppendRowScaledDamage` 支持 `SkillRangePerGuideLayer`）；`Calculation/AffixStatCalculator.cs`（技能自带块新增 `CritDamage` → 攻击 + 法术暴击伤害行、`DamageTakenReduction` → 减伤行、`MoveSpeed` → 移动速度行）；`Calculation/AdditionalStatCalculator.cs`（新增 `CalculateGuideLayerUpperTotal`；`Calculate(..., SkillInnateAffixResult? skillInnate = null)` 注入破击蓄能回复速度 / 标记效果行）；`Calculation/CalculatorComputation.cs`（`CalculatorComputationInput.WarcryEnemyCount = 5`，`Resolve` 传 `warcryEnemyCount`；`AppendRowScaledDamage` 传 `guideLayerUpper`；`AdditionalStatCalculator.Calculate` 传 `skillInnate`）；`Core/BuildState.cs`（`WarcryEnemyCount` 属性，默认 5，0~99）、`Core/BuildDataTransfer.cs`（快照 / 应用 / `ConfigSnapshot.WarcryEnemyCount`）。
- **App**：`ViewModels/ConfigViewModel.cs`（`_warcryEnemyCountText = "5"`、构造 / `FormatInputTexts` / `OnStateChanged` 同步、`WarcryEnemyCountText`）、`Views/ConfigView.xaml`（配置页「战吼影响敌人数量」输入框）、`ViewModels/CalculatorViewModel.cs`（`WarcryEnemyCount: _state.WarcryEnemyCount`）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateBatch6Tests.cs` 46 项（机制说明第二批 theory 28 行 + 全主动技能不产生数值不变量；阶数剥离 / 满层 / 战吼配置（默认 5、3、12 封顶 8、0 无条目）/ 标记 / 夺宝奇兵 / 复苏战吼 / 上限行 / 引导层数解析与 `AppendRowScaledDamage` / `Compute` 技能范围 160 / 属性行注入 / `AdditionalStatCalculator` 注入 / `Compute` 额外伤害乘区随配置变化）；更新 `SkillInnateAffixTests` 2 项（跃击机制说明、9 条含 1 条说明）、`SkillInnateBatch5Tests` 1 项（高能光束改为全为机制说明）。全量 **1576 项**测试通过。
- **文档**：`docs/未实现技能库.MD`（生成器 `tools/gen_unimplemented_skills_md.py` 新增 `BATCH6_APPEND` 89 技能 与 `SHARED_INNATE_AFFIX_FAMILIES_BATCH6` 7 条，已实现 77 → 166 / 214）；`docs/计算页设计.md`（最近更新 ⑫、第九节变更记录）；`docs/agents/mechanics.md` 第 80 节；`docs/功能现状.md`；`docs/当前进度.md`。
## 35. 2027-01-01 技能自带词缀第七批：剩余自带词缀技能（条件族数值折算 + 机制说明补全 + 新增「连携点」行，已实现自带词缀技能 166 → 189 / 214）

- **用户口径（已确认）**：第七批范围 =「剩余自带词缀技能」（不含「造成 N% 基础伤害的 X 伤害」家族，另行处理）；连携点 =「新增行，连携点；计入『+N 点连携起手技获得的连携点』相关词缀；两次连携起手技基础各 1 点，可被词缀加成」（即 2 + 2 × Σ 词缀/辅助，不封顶）；专注射击 =「复用勾选『拥有战意』+ 满值 100 点 = +40%，再乘『战意效果』词缀倍率」；霜陨 4 波累加 +80% 范围；电火花按 6 次命中计；雷霆斩按「斩击几率」行 / 连续攻击最大计数折算；炎鸟满 8 层 = 额外 +80%；恶意锁链按已启用诅咒技能数量逐层叠乘；机械军团按召唤物数量折算；召唤物统御值 / 召唤数量条件按「统御值」「召唤物数量」折算；其余（分裂惩罚、分裂超额增伤、腐蚀还击、碎月弧光斩 / 分身灵爆斩连携行、霜寒释放持续增益、分裂火球穿透、传送与使用限制、撕咬蓄势上限、冷却上限、蜘蛛坦克统御阈值行等）= 仅机制说明。
- **Core · `Calculation/SkillInnateAffixResolver.cs`**：枚举新增 `RepeatingHitCount` / `ExtraIncrementPerSlashChance` / `AttackSpeedPerContinuousAttack` / `SummonExtraDamage` / `SummonSkillRange` / `SummonMoveSpeed`；`Resolve(Skill?, int, double, double, double, int, bool hasFightingWill = false, double fightingWillEffectFactor = 1.0, int activeCurseSkillCount = 0, double dominance = 0, int summonCount = 0)`；按原文整行去重（`seenLines`，修复召唤幽浮魅影 / 碎月弧光斩等 `detailsText` 整段重复）；行预筛补充 `投射物` / `最多` / `持续` / `挥击时` / `上限` / `多层` / `爆炸会移除` / `锁链击中的敌人` / `额外` / `分身的` / `技能结束后` / `传送至` / `仅限装备` / `产生` / `撕咬蓄势上限` / `冷却时间` 前缀；新增 15 条条件正则（`SparkleIntervalRegex` / `SparkleDurationRegex`（`Multiline`）/ `FocusedShotWillPenetrationRegex` / `FocusedShotWillDistanceRegex` / `PerWaveRangeRegex` / `PerSlashChanceExtraIncrementRegex` / `PerContinuousAttackSpeedRegex` / `SummonDominanceRangeRegex` / `SummonDominanceExtraDamageRegex` / `SummonPerSummonExtraDamageRegex` / `PerSummonAllExtraDamageRegex` / `PerSummonAllMoveSpeedRegex` / `ShacklesPerCurseDamageRegex` / `FirebirdStackRegex` / `FrostImpactExtraWavesRegex`）+ `TryParseBatch7Line` / `TryReadSignedDouble` / `ParseSimpleChineseNumber`；`MechanicSentenceRegex` 追加约 40 条第七批机制说明；阶数剥离后「终极技能…」且技能无「终极技能」标签时（腐蚀还击）登记 `MechanicNote`。
- **Core · 连携点与连携加深门槛**：`AffixStatCalculator` 新增 `CalcAffixStatRow.ComboPoint`（并入 `IsSpecialStatRow`）、`Calculate(..., double comboPointTotal = 0)` / `CalculateRow(..., comboPointTotal)` / `ComputeExtraDamageByElement(..., comboPointTotal)`、`CollectTaggedDeepenContributions(..., comboPointTotal)`：「若最近释放的连携终结技至少消耗了 N 点连携点，+X% 连携伤害加深」仅当连携点总值 ≥ N 时生效。`AdditionalStatCalculator` 新增 `ComboPointGainRegex`（`±N 点连携起手技获得的连携点`）、`Calculate(..., SkillInnateAffixResult? skillInnate = null, IReadOnlyList<EffectiveSupport>? effectiveSupports = null)`、`CollectComboPointContributions`（词缀段与有效辅助文本，每条 `scaled × 2`，起手1 + 起手2 各 +N）、`CalculateComboPointTotal` = `max(0, 2 + Σ贡献)`、`CalculateSlashChanceTotal(list, selectedSkillText)`（「斩击几率」行总值 = 词缀 + 技能自带）、`BuildComboPointRow`（基础 2，明细说明）。
- **Core · 消费端**：`CalculatorComputation` 提前解析 `StatusConfig` / `StatusSnapshot`（供 `hasFightingWill` 与 `fightingWillEffectFactor = statusSnapshot.Factor(StatusSnapshot.FightingWill)`），`CalculatorComputationInput` 新增 `ActiveCurseSkillCount = 0`（0 时回退 `HasActiveCurseSkill ? 1 : 0`），`Resolve` 传 `hasFightingWill` / `fightingWillEffectFactor` / `activeCurseSkillCount` / `dominance` / `summonCount`；`CalculateStats` 传 `comboPointTotal: AdditionalStatCalculator.CalculateComboPointTotal(list, effectiveSupports)`；`MultistrikeCalculator.Calculate(..., skillInnate, slashChanceTotal)` 新增参数与消费（`ExtraIncrementPerSlashChance` 按斩击几率行同源加算；`AttackSpeedPerContinuousAttack` 按最大连续攻击计数 `ceil(chance/100)+1+上限加成` 折算；`ParseText` 跳过这两类技能行避免按固定值重复计入）；`DpsCalculator` 将 `RepeatingHitCount`（`floor(持续 ÷ 间隔)`，电火花 = 6）乘入每次施放伤害并在 `FormulaHint` 说明；`SummonDamageCalculator.Calculate(..., skillInnate)` 消费 `SummonExtraDamage`（逐条叠乘）/ `SummonSkillRange` / `SummonMoveSpeed`；非召唤物模式 / 非仅召唤技能（机械行军等激发技能）的自带召唤物条件行汇总为「额外召唤物伤害 / 召唤物技能范围 / 召唤物移动速度」行展示（`CalculatorComputation` 在 `summon is null` 分支构造）。
- **App**：`CalculatorViewModel` 新增 `DetailStatKind.ComboPoint`、`LinkedCalcRowMap` 映射、其他分组「连携点」行（`LinkedStat`）、`ActiveCurseSkillCountInRows()`（5 个主动技能栏中带「诅咒」标签技能数量；`HasActiveCurseSkillInRows()` 改为 `> 0`），`CalculatorComputationInput` 传 `ActiveCurseSkillCount`。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateBatch7Tests.cs` 43 项（Resolve 条件族折算 / 机制说明 theory 20 行 / 去重 / 全主动技能不变量；连携点 2 / 4 / 6 与行构造；连携加深门槛 4 vs 8 与无门槛同族；`MultistrikeCalculator` 斩击几率 30% → 额外递增 60%、最大计数 2 → 攻速 +12；端到端 Sparkle 6 倍命中、Focused_Shot 战意、Shackles 诅咒数、连携点行、召唤物三技能统御值 / 召唤数量、机械行军行展示、霜陨技能范围 180%、雷影斩连续攻击行）。更新 `SkillInnateAffixTests` 1 项（凋零刺击新增机制说明条目，改为只计非 `MechanicNote` 条目）。全量 **1619 项**测试通过，0 警告 0 错误。
- **文档**：`tools/gen_unimplemented_skills_md.py` 新增 `BATCH7_APPEND`（23 技能）与 `SHARED_INNATE_AFFIX_FAMILIES_BATCH7`（11 条）；重生成 `docs/未实现技能库.MD`（已实现自带词缀技能 166 → 189 / 214，剩余 25 个「造成 N% 基础伤害」家族技能）；`docs/计算页设计.md`（最近更新 ⑬、其他分组新增「连携点」行、变更记录）；`docs/agents/mechanics.md` 第 81 节；`docs/功能现状.md`；`docs/当前进度.md`。

## 36. 2027-01-01 技能自带词缀第八批：召唤物技能基础伤害 + 条件行折算 + 机制说明（已实现自带词缀技能 189 → 214 / 214）

- **用户口径（已确认）**：剩余 25 个「造成 N% 基础伤害的 X 伤害」家族技能全部实现；10 个法术类「这些应该都是召唤物的技能，取的召唤物基础伤害」；5 个模组法术（落石术 / 横扫 / 投弹 / 纵火 / 审判标枪）→「用召唤物伤害表」；攻击类 →「攻击类也改召唤物基础」；烈焰暴燃 detailsText 3 行 →「全部折算」；纵火 →「按持续技能处理」；双刃斩 →「按 2 次命中」；其余 simpleText 机制 →「全部仅机制说明」。
- **`Calculation/SummonSkillDamageResolver.cs`（新增）**：解析「造成 N% 基础伤害的（攻击|法术|持续）X 伤害」；召唤物基础伤害取 `SummonMinionDatabase` 的 Minion 表 damage 列（Lv.1 = 10 → Lv.20/21 = 300，8 表一致），模组召唤物沿用同一张表（`CanonicalDamageAt`）；归属召唤物按 `MinionSkills[].Id` 反查；`IsSummonMinionSkill` / `Resolve(skill, level, kind)` / `BaseDamageAt`。
- **`Calculation/BasicFlatDamageCalculator.cs`**：`BasicFlatDamageResult` 新增 `UsesSummonBase` / `SummonBaseNote`；法术类 `panelBase = 召唤物基础 × N%`（附加点伤 × N%）；攻击类 `weaponBase = 召唤物基础`（`(召唤物基础 + 攻击附加) × N%`，不使用角色武器基础伤害 / 局部词缀）；来源明细「召唤物基础伤害」行；`BuildFormulaHint` 召唤物公式分支；`ParseMultiplier` 描述行 N% 回退（烈焰暴燃 278%）。该通道同时覆盖此前已登记的 28 个「造成 N% 基础伤害」召唤物技能（合计 52 个）。
- **`Calculation/DotDamageCalculator.cs`**：纵火按持续技能 —— `SummonBaseDotRegex` 认「造成 N% 基础伤害的持续 X 伤害」，`IsDotSkill` 认该正则，持续点伤 = 召唤物基础 × N%（Lv.21 204 火焰），贡献明细「召唤物基础持续伤害」。
- **`Calculation/SkillCalcModeRules.cs`**：`DotOnlySkillIds` 新增 `Pyromania`（9 → 10 个持续专属技能）。
- **`Calculation/SkillInnateAffixResolver.cs`**：新增 `RecentCritExtraDamageRegex`（最近暴击 +10% → `ExtraDamage`）、`PerBuffLayerSkillRangeRegex`（每层增益 +15% 技能范围 上限 15 层 → 满层 `SkillRange` +225%）、`MultiStrikeHitsRegex`（双刃斩两次 → `RepeatingHitCount` = 2）；`MechanicSentenceRegex` 增「该技能暴击时获得 N 层增益，间隔 T 秒」；`ParseSimpleChineseNumber` 支持「两」；`Batch8SummonSkillIds`（24 技能）在 `Resolve` 末尾驱动 detailsText 补充扫描（`StagePrefixRegex` 剥离阶数前缀、`BareExtraDamageRegex` → 至少 3 阶额外 +30%、字面 `\n` 还原）、`Batch8MechanicNotes`（simpleText 机制 → `MechanicNote`，Value = 0）与 simpleText 重复打击。
- **`Calculation/DpsCalculator.cs`**：重复命中公式说明按来源区分（`重复打击` → 技能描述打击次数；电火花类 → 持续 ÷ 打击间隔）。
- **App**：`CalculatorViewModel.ApplyBasicFlatDamageDetail` 在 `UsesSummonBase` 时标题「召唤物技能」、基础标签「召唤物基础伤害（该元素）」、公式文本取 `SummonBaseNote`。
- **文档 / 测试**：`docs/未实现技能库.MD` 已实现主动技能 214 / 214（`BATCH8_APPEND` 25 技能 + `SHARED_INNATE_AFFIX_FAMILIES_BATCH8` 5 条）；新增 `SkillInnateBatch8Tests`；`SkillCalcModeRulesTests` 计数 9 → 10 并补 `Pyromania`；全量 **1702 项**通过（0 失败），构建 0 警告 0 错误；`docs/agents/mechanics.md` 第 82 节已同步。

## 37. 2027-01-01 计算页新增「连携」菜单 + 连携终结技增幅口径重算

- **用户要求**：在「纠缠」菜单后插入「连携」菜单；仅所选技能为连携技能（标签「连携」）时显示；菜单下有「连携点」「连携终结技增幅」两行；附游戏内连携说明（起手技获得连携点、终结技消耗连携点获得加成、连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅））。口径确认：终结段按新说明重算并按连携点限制额外伤害 / 分身次数；本次只做菜单与两行，「连携起手技/终结技可释放次数」与既有「连携伤害加深」不改动。
- **`Calculation/CalculatorMenuRules.cs`**：`CalculatorMenu.Combo` 插在 `Tangle` 与 `Deterioration` 之间；`CalculatorMenuContext` 新增 `IsComboSkill`（`CreateContext` 按 `SkillModeRules.IsComboSkill(skill)` 填充）；`IsVisible(Combo) = context.IsComboSkill`；`VisibleMenus` 同步插入（22 个菜单）。
- **`Calculation/AffixStatCalculator.cs`**：`CalcAffixStatRow.ComboFinisherAmp`（`ComboPoint` 之后），并列入 `IsSpecialStatRow`。
- **`Calculation/AdditionalStatCalculator.cs`**：新增 `ComboFinisherAmpAffixRegex` / `ComboFinisherAmpSupportRegex` / `ComboFinisherAmpInnateRegex`；`CollectComboFinisherAmpContributions(list, blessings, traitEffects, selectedSkillText, selectedSkill, effectiveSupports)` 收集词缀 / 天赋（区间取上限、天赋按点数放大）+ 辅助「被辅助技能 +N% 连携终结技增幅」（如调息，无加号写法同样匹配，按等级与覆盖率折算）+ 技能自带「该技能 +N% 连携终结技增幅」；`CalculateComboFinisherAmpTotal` / `BuildComboFinisherAmpRow`（行值 `Num(total)%`，公式提示写明终结技伤害公式）。
- **`Calculation/SkillModeRules.cs`**：`ComboSkillResolver.Resolve(..., double comboPointTotal = 2)` 与 `MultiplierFactor(..., double comboPointTotal = 2)`；终结段「每消耗 1 点连携点额外造成一次伤害 / 生成分身」次数 = `min(文本上限, floor(连携点))`；连携终结技增幅（技能自带 + 外部）按 `×(1 + 连携点 × 增幅% ÷ 100)` 作用于终结段；`Note` 输出连携点 / 额外次数 / 分身 / 增幅折算。
- **`Calculation/CalculatorComputation.cs`**：连携 / 破击 / 法术模式解析移至 `effectiveSupports` 之后；`comboPointTotal = AdditionalStatCalculator.CalculateComboPointTotal(list, effectiveSupports)`；外部增幅（不含技能自带，避免重复解析）= `CalculateComboFinisherAmpTotal(..., selectedSkillText: null, selectedSkill: null, effectiveSupports)`；`CalculateStats` 复用 `comboPointTotal`。
- **App `CalculatorViewModel`**：`DetailStatKind.ComboFinisherAmp` + `LinkedCalcRowMap`；新增 `comboGroup`（「连携」：连携点 + 连携终结技增幅，排在 `tangleGroup` 之后、`deteriorationGroup` 之前，`SetMenu(CalculatorMenu.Combo)`）；「连携点」由「其他」移入（其他恢复 11 行）。
- **测试**：`SkillModeTests` 连携 Lv20 倍率表更新（碎月弧光斩 4.9333 / 4.80；流焰炎蛇引 1.20 / 1.60；疾风裂地斩 4.884 / 6.512；分身灵爆斩 3.7904 / 3.2512）并新增 `ComboSkillMode_ComboPointsScaleExtraHitsClonesAndFinisherAmp`（+1 连携点 → 4 点 → 碎月终结 11.0、分身 4 个 6.1468）与 `ComboFinisherAmp_AffixSupportAndInnate_FoldIntoFinisherDamage`（词缀 80% → 行 110%；调息 Lv.20 → 连携点 4、行 43%、终结段 ×2.72）；`CalculatorMenuVisibilityTests` `DocOrder` 插入 `Combo` 并新增显隐与顺序测试。全量 **1705 项**通过（0 失败），构建 0 警告 0 错误。
- **文档**：`docs/计算页设计.md`（22 菜单 / 174 行、菜单显示条件表新增第 10 行、第三节新增「10. 连携（2 行）」并顺延后续编号、「其他」恢复 11 行、变更记录追加）；`docs/agents/mechanics.md` 第 68 节连携倍率口径更新并新增第 83 节；`docs/功能现状.md` / `docs/当前进度.md` 同步。


## 38. 2027-01-01 普通辅助技能（155 个）全量实现

- **口径**：按 `docs/未实现技能库.MD`「普通辅助技能（155）」逐行实现。数值行按当前主技能有效辅助视图折算进计算页；条件行按上下文（配置勾选、祝福 / 战意 / 迷踪层数、最大魔力、移动 / 静止、附近敌人、异常状态、法术迸发 / 连携模式、统御值 / 召唤物数量等）取满层或常驻；纯展示 / 兼容说明与无对应计算行的行登记为 `SupportMechanicNote`（不产生数值，与主动技能 `MechanicNote` 同口径）。
- **Core**：
  - 新增 `Calculation/SupportSkillEffectParser.cs`（`SupportEffectContext` / `SupportEffectAccumulator` / `SupportConversionEntry` / `SupportMechanicNote` / `SupportSkillEffectParser`），解析 155 个普通辅助技能全部 468 行描述：附加基础点伤（区间取均值）、输出转化与「附加 N% A 伤害的 B 伤害」、条件额外伤害族、技能范围 / 暴击值 / 冷却回复 / 持续时间 / 投射物速度 / 穿透 / 弹射 / 分裂 / 射线条数 / 异常几率与持续额外伤害 / 加剧 / 召唤物与哨卫 / 增益 / 光环 / 灵药 / 引导层数 / 地面蓄能 / 连携点等。
  - `SupportDamageResolver` 扩展 `SupportDamageResult`（`RowContributions` / `AddedFlatDamage` / `AddedFlatContributions` / `Conversions` / `AilmentChanceContributions` / `MechanicNotes`），全部描述行均归类为数值折算或机制说明；新增 `context` 入参，召唤物归属行不再误入当前主技能通用额外伤害乘区。
  - `CalculatorComputation` 构建 `SupportEffectContext` 并按行归属分流：非专项行 → `AffixStatCalculator.Calculate` 合成贡献；专项行 → `AdditionalStatCalculator.Calculate` / `DotDamageCalculator.Calculate`；附加点伤与转化 → `BasicFlatDamageCalculator.Calculate`；异常几率 → `DotDamageCalculator.ResolveAilmentChances`；持续额外伤害明细并入「持续伤害秒伤」行；增益模式剔除 `BuffCalculationCalculator` 已负责的充能 / 持续时间 / 冷却回复 / 回复效果行避免重复计入。
  - `AffixStatCalculator.CalcExtraOnlyRow` 支持 `additional`，辅助「额外」速度同时进入「额外施法速度加成」行；`DotDamageCalculator` 合并辅助异常持续时间与地面蓄能回复速度贡献。
- **文档**：`tools/gen_unimplemented_skills_md.py` 新增 `NORMAL_SUPPORT_IMPLEMENTED`（155 技能逐行登记）并重生成 `docs/未实现技能库.MD`（已实现 214 主动 + 155 普通辅助 = 369 / 766）；新增 `tests/TorchlightBuild.Core.Tests/NormalSupportSkillTests.cs` 7 项（含 155 技能全行归类校验）；全量 **1712 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 39. 2027-01-01 华贵 / 崇高专属辅助技能槽位限制

- **规则**：华贵专属辅助（148 个）仅限装备在与同名主动 / 被动技能相连的第 3 个辅助技能槽（索引 2）；崇高专属辅助（165 个）仅限第 5 个辅助技能槽（索引 4）。普通辅助不受槽位限制；已由词缀授予的专属辅助不占技能页槽位，仍按有效辅助视图生效。
- **Core**：`SkillSupportRules` 新增 `MagnificentSupportSlotIndex = 2` / `NobleSupportSlotIndex = 4`、`RequiredSlotIndex` / `RequiredSlotNumber` / `IsExclusiveSupportSlot` / `CanEquipInSlot`；`SkillLoadout.SetSupport` 与 `PruneIncompatibleSupports` 改用 `CanEquipInSlot`；`BuildDataTransfer` 导入槽位不符的专属辅助时跳过并给出警告（不再抛异常）。
- **App 技能页**：`SkillViewModel.ResolveSupportTargetNode` 点击第 3 / 5 专属槽（或该槽已装专属辅助）时直接落在该槽，不再按「左侧低耗能空槽优先」跳转；`OpenPicker` 保留当前主技能的全部兼容辅助卡片，槽位不符的专属辅助置灰并标注「仅限第 3 / 槽」「仅限第 5 槽」及原因提示；`PickerHintText` 与 `SkillNodeViewModel.ToolTipText` 同步说明华贵 / 崇高槽位限制；`SkillPickerItemViewModel` 支持自定义不可选角标与原因。
- **验证**：`SkillSupportRulesTests` 新增 3 项（148 华贵 / 165 崇高全量槽位要求、主动与被动行装配与切换清理）、`BuildDataTransferTests` 新增 1 项（非法槽位导入跳过并警告）；离屏 WPF 冒烟 `tools/.cache/slot_smoke` 10 项断言通过；全量 **1716 项**测试通过，Debug / Release 0 警告 0 错误。


## 40. 2027-01-01 药香师·甘草前调复核登记

- **复核结论**：`Licorice_Note` 特性数值与面板此前已实现，本次复核通过并完成登记，`HeroImplementation.ImplementedHeroIds` 由 8 个增至 **9 个**（英雄选择弹窗徽标由「未实现」变为「已完成」）。
- **已实现范围**：基础特性「甘草前调」（需技能页第 2 主动技能栏配置「灵药」标签技能才生效）、伤害药材（锐叶草 / 双棘花 / 弥散孢子）与防御药材（韧苔 / 幽灵花蕊 / 变色藤）三选一互斥、灵药技能效果加成（人造月亮 Lv.5 +12%、野心家香氛常驻、不凋花蜜露按最大生命 / 魔力加成折算、手动补充）、45 级辛味通窍盐功能药材与预备说明、60 级长生不老药 / 野心家香氛互斥、75 级复调甘草酊特殊药材（妖精的眼泪 / 雷龙的鳞片 / 石像鬼的犄角，不受灵药技能效果影响）；数值经 `SageTraitCalculator.BuildContributions` 并入 `HeroTraitEffectBuilder`（核心输出 / 额外伤害 / 通用减伤）与 `RecoveryCalculator`（灵药技能效果系数）；计算页药香师面板见 `SageTraitPanelViewModel`。
- **本次补齐**：`BuildDataTransfer` 新增 `SageTraitsSnapshot`（四类药材选择、额外灵药技能效果、最大魔力提高、召唤物 / 临时资源 / 最大护盾），导出与导入往返（旧模板缺失时保持当前药材配置）；`ApplySageTraitsSnapshot` 夹取非负值并 `NotifySageTraitsChanged()`。
- **测试与验证**：`SageTraitCalculationTests` 新增 BD 药材往返与实现状态登记用例；`HeroImplementationTests` 更新为 9 个已实现 / 19 个未实现；离屏 WPF 冒烟 `tools/.cache/sage_smoke` 7 项断言通过（徽标「已完成」、面板显示与状态文案、药材选择写回）；全量测试通过，Debug / Release 0 警告 0 错误。
- **遗留口径**：双棘花（收割双次概率）、幽灵花蕊（优先抵扣魔力）、变色藤（物理转元素）、辛味通窍盐（随机预备技能）、石像鬼的犄角（格挡几率）为机制型效果，仅在面板展示、不折算进静态属性行；`ExtraElixirEffectBonusPercent` 的手动补充与灵药技能效果加成为加算。


## 41. 2027-01-01 冰焰·吉玛三系特性（欢愉之焰 / 冰结之心 / 冰火融合）

- **口径**：条件类增益按常驻 / 满层折算；冰火暴走按持续时间 / 冷却（含冷却回复速度）折算期望覆盖率；炼狱按常驻（跟随玩家、自动释放）并按满持续时间叠满狱火沉沦；凝冰按冰结值超过 120 的部分每点 +0.35% 受到冰冷伤害（至多 +28%，每点数值与上限同乘凝冰效果）；机制说明类行（脉冲范围 / 额外释放脉冲 / 炼狱充能 / 额外诅咒 / 防御向转化 / 周围敌人减伤 / 击败回复）仅展示不产生数值。
- **Core**：
  - 新增 `Heroes/GemmaTraitCalculator.cs`（`GemmaTraitEffects` / `GemmaConversion` / `GemmaAddedPercentDamage` / `GemmaTraitCalculator`）：三系特性 `BuildEffects` 与数值表；`ResolveCondensedFrostColdTakenPercent` 供凝冰折算。
  - `HeroTraitSnapshot` 新增 `IsFlameOfPleasure` / `IsFrostbittenHeart` / `IsIceFireFusion` 与 `EnemyControlAilmentCurseCount`（配置勾选状态 + 已装配诅咒技能种类数，供「第一片畸雪飘落时」折算冰结值）。
  - `HeroTraitEffects` 新增 `Gemma` 属性（由 `HeroTraitEffectBuilder.Build` 构建）；通用额外伤害（狱火沉沦 / 淘汰增伤）与移速并入既有字段；`AffixStatCalculator.MergeTraitContributions` 将冰焰元素额外伤害 / 冰结效果 / 持续减伤贡献并入对应行；`CalcFrostbiteValueRow` 支持冰焰冰结值加成与上限突破；`FrostbiteEffect` 行接受合成贡献。
  - `DpsCalculator` 按元素应用 `GemmaTraitEffects.PlayerElementExtra` 额外乘区、敌人通用 / 元素承伤（炼狱 / 裙下之臣 / 极乐狂宴炽热诅咒 / 霜染舞步）与寒夜凝冰（冰结值超 120）；`DotDamageCalculator` 应用敌人通用承伤、甜痛凋零几率 / 附加基础凋零伤害；`SummonDamageCalculator` 应用召唤物元素额外（冰结之心）与召唤物额外伤害（狱火沉沦）；`CalculatorComputation` 在召唤物承伤中叠加敌人通用 / 元素承伤与凝冰。
  - `BasicFlatDamageCalculator` 应用 `GemmaTraitEffects.Conversions`（焚冰继火 99% 冰→火、甜痛 99% 火→腐蚀）与 `AddedPercentDamages`（刺骨灼心 附加冰冷伤害 N% 的火焰伤害）；`MonsterMitigationCalculator` 应用元素穿透（躁动冰火按覆盖率加权、苦寒浸染冰冷抗性降低）与焚冰继火被冰结敌人火焰抗性固定；`ResistanceCalculator` 应用冰火相拥 +10% 火焰 / 冰冷抗性；`RecoveryCalculator` 应用冰火辉映期望每秒生命 / 魔力回复。
  - `CalculatorComputation` 对冰火融合追忆复苏「三窍的心相」为核心主动技能追加 40 级元素冲击授予辅助（不占槽）。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `Flame_of_Pleasure` / `Frostbitten_Heart` / `Ice-Fire_Fusion`（9 → 12 / 28）；`HeroImplementationTests` 同步 12 已实现 / 16 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/GemmaTraitTests.cs` 13 项（三系数值、覆盖率、凝冰、穿透、抗性固定、转化、追忆复苏、端到端 DPS 比值）；全量 **1730 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 42. 2027-01-01 神谕者·希雅剩余两系特性（众神之化身 / 渎神）

- **新增配置项**：`BuildState.IsInsideDivineRealm`（是否在神域范围内，默认 true）与 `BuildState.EnemyMissingLifePercent`（目标已损生命 0~99，默认 0）；`HeroTraitSnapshot` 捕获 `IsInsideDivineRealm` / `EnemyMissingLifePercent` / `IsLifeNotFull` / `NearbyEnemyCount`；`BuildDataTransfer` 配置快照新增对应可空字段；`ConfigViewModel` / `ConfigView.xaml` 在「条件」区块新增「在神域范围内（众神之化身）」勾选与「目标已损生命%」输入。
- **Core**：
  - 新增 `Heroes/OracleTraitCalculator.cs`（`OracleTraitEffects` / `OracleTraitCalculator`）：众神之化身（神域每层祝福增伤 / 人造月亮 / 神权稳固 / 神性空灵 / 神力流转 / 神域威能 / 化身降身 / 圣者神行 / 迈过神域之槛）与渎神（亵渎层数上限与每层 +15% 腐蚀承伤叠乘 / 污秽洗礼 / 玷辱孤臣与弃子 / 群贤蒙垢 / 堕落之始与如山罪愆 / 亵渎已极 / 倒置神龛）。
  - `HeroTraitEffects` 新增 `Oracle` 属性与 `AttackAndCastSpeedPercent`（同时作用于攻击速度与施法速度行）；`HeroTraitEffectBuilder.AdjustBlessingCaps` 新增众神之化身祝福上限转移（神域内灵动增减作用于坚韧、神域外坚韧作用于灵动、迈过神域之槛神域外 +1 全部上限）与渎神祝福上限转为降低（基础 4 − 加成，下限 0）。
  - `DpsCalculator` 应用神谕者按元素额外伤害（渎神腐蚀增伤）与敌人额外受到腐蚀伤害（亵渎 / 弃子 / 亵渎已极）；`DotDamageCalculator` 对腐蚀持续池应用同一额外乘区与承伤；`MonsterMitigationCalculator` 应用如山罪愆腐蚀穿透 +20；`ResistanceCalculator` 应用玷辱孤臣腐蚀抗性与上限；`ImmunityCalculator` 应用迈过神域之槛神域内完全免疫控制类状态与诅咒；`CalculatorComputation` 召唤物承伤叠加渎神腐蚀承伤；`AffixStatCalculator.MergeTraitContributions` 将神谕者贡献并入额外伤害加成行与攻速 / 施法速度行。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `Incarnation_of_the_Gods` / `Blasphemer`（12 → 14 / 28）；`HeroImplementationTests` 同步 14 已实现 / 14 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/OracleTraitTests.cs` 12 项（神域增伤与端到端 DPS 比值、祝福上限转移与追忆复苏、神权稳固 / 神性空灵阈值、神力流转 / 神域威能 / 圣者神行、神域内免疫；渎神亵渎层数与腐蚀乘区、祝福上限降低、玷辱孤臣 / 弃子 / 群贤蒙垢、堕落之始 / 亵渎已极、倒置神龛）；全量 **1742 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 43. 2027-01-01 时空见证者·尤加「最终之人」完整实现与登记

- **既有基础**：`HomingFrostBolt` 已实现追迹冰矢 + 发条核心 / 静滞天穹 / 诸我之我分支（1320011 / 1320012 / 1320013 / 1320021）。
- **本次补齐**：
  - 新增 `Heroes/UltimateOneTraitCalculator.cs`（`UltimateOneTraitEffects` / `UltimateOneTraitCalculator`）：1320012 +7%~28% 冷却回复速度、1320013 +7%~28% 技能效果持续时间、1320025 -30% 移动速度与诸我之我期间 +7%~27% 发条核心伤害、1320024 时间尺度系数（每 +2% 冷却回复速度效果 +5%~8%，上限 100%~160%）；1320022 / 1320023 / 1320031 / 1320032 / 追忆复苏「+1 全宇宙尤加存在上限」登记为明细说明（0 值）。
  - `HeroTraitEffects` 新增 `UltimateOne` / `CooldownRecoverySpeedPercent` / `IsUltimateOneBaseLv5`；`HeroTraitEffectBuilder.Build` 注入冷却回复速度、技能效果持续时间与移动速度行；`AffixStatCalculator.MergeTraitContributions` 将 1320012 冷却回复贡献并入 `CooldownRecoverySpeed` 行（该行原仅取 taggedCooldown，已与合成贡献合并）与明细说明并入额外伤害加成行。
  - `HomingFrostBolt`：`FrostBoltConditions.SentryCapDelta`；基础 Lv5 人造月亮每 +1 哨卫上限额外 +20% 发条核心伤害（不受 36%~48% 上限限制）；1320024 使诸我之我冷却回复速度改为延长冷却（`1 / (1 + CDR)`）、持续时间延长按 200% 作用、每 +2% 冷却回复速度提高其效果（上限 100%~160%，作用于 FrostBonus）；1320025 按诸我之我覆盖率乘入发条核心伤害。
  - `TangleResolver.Resolve(list, traitEffects)` 新增重载：最终之人基础 Lv5 人造月亮「每拥有 +1 哨卫数量上限，+1 纠缠数量上限」按 `ComputeSentryCapDelta(list)` 计入纠缠上限；`AffixStatCalculator` / `CalculatorComputation` 传入 `traitEffects`。
  - `CalculatorComputation`：最终之人下非核心技能（主动第 1 行以外 / 被动）强制法术模式回普通且不视为纠缠技能（无法纠缠化或激活法术迸发）；发条核心计算传入哨卫上限增量。
  - 追忆复苏「+1 全宇宙尤加存在上限」（500204800）：`HeroTraitSelection` 新增 `extraTraitSlot` 开关、`_selectedOrder` 选择顺序、`IsExtraSlotTrait`；`PointsTotal` 树状特性额外 +1（可支配第 4 个特性）；`BuildState.IsUniversalYugaExtraSlotEnabled` 判定；`BuildState.TraitRankFor` 第 4 个选中特性直接返回满级；`BuildDataTransfer` / `CharacterViewModel` 在构造与追忆变化时同步该开关。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `The_Ultimate_One`（14 → 15 / 28）；`HeroImplementationTests` 同步 15 已实现 / 13 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/UltimateOneTraitTests.cs` 9 项（1320012/1320013/1320025 属性行、基础 Lv5 哨卫上限转纠缠与发条核心伤害、1320024 时间尺度与覆盖率、1320025 发条核心增伤、1320011/1320021 召还伤害与次数、非核心技能禁止纠缠化/迸发、追忆复苏第 4 特性点与满级、其余节点机制说明）；全量 **1751 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 44. 2027-01-01 猫眼·艾瑞卡两系特性（电光猫影 / 寻仇之刺）完整实现与登记

- **新增 `Heroes/EricaTraitCalculator.cs`**（`EricaTraitEffects` / `EricaTraitCalculator`）：
  - 电光猫影（710001 ~ 710032）：电光层数满层 = 3 + 710011 上限增量（3~7）；710032 蓄电方程按持续触发叠满 10 层麻痹；基础 +18%~68%、710012 +20%~40%、710032 10 层 × 3%~5% 麻痹效果进入「麻痹效果」行；710021 野性电光每 +1% 移动速度 +0.4% 麻痹效果（上限 80%~120%）在属性行结算后按「移动速度」行总加成注入；基础 Lv5 人造月亮 +15% 移速、710011 每层 +3%~7% 移速、710031 猫驰电掣 10 层满层 +20% 移速与额外 +10%~30% 伤害；猫猫灵影范围、麻痹持续时间翻倍、追忆复苏「猫尾充电中」登记机制说明。
  - 寻仇之刺（720001 ~ 720032）：以「寻仇触发核心近战攻击技能」为常驻口径；基础 +5%~25% + 人造月亮 +10% 攻击伤害乘凌厉效果倍率（720022 +99%、720032 每灵动祝福 +40% 上限 6~10 层）；720011 双持 +10%~30% 攻击伤害；720021 拥有迅捷时寻仇 +5%~20% 攻击速度；720022 无尽寻仇期间对劲敌额外 +30%~90% 伤害；720031 双持同类型 +150 攻击暴击值 / 不同类型暴击 +20% 攻击伤害；近身受伤、触发 / 溢出暴击、手动核心 -80% 伤害、追忆复苏「复仇夜凶灵」登记机制说明。
- **接入**：`HeroTraitEffects` 新增 `Erica` / `ParalysisEffectContributions` 并注入麻痹效果、移动速度、攻击伤害、攻击速度、攻击暴击值与额外伤害行；`HeroTraitSnapshot` 新增 `IsLightningShadow` / `IsVendettasSting` 与双持武器（同类型 / 不同类型）、「角色状态·迅捷」配置捕获；`AffixStatCalculator` 的 `ParalysisEffect` 行接收合成贡献与野性电光换算，`ResolveExtraParalysisStacks` 叠加电光层数对应的额外麻痹层数。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `Lightning_Shadow` / `Vendettas_Sting`（15 → 17 / 28）；`HeroImplementationTests` 同步 17 已实现 / 11 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/EricaTraitTests.cs` 9 项；全量 **1760 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 45. 2027-01-01 时空见证者·尤加「时空幻象」完整实现与登记

- **新增 `Heroes/SpacetimeIllusionTraitCalculator.cs`**：
  - `SpacetimeIllusionResult`：幻象数量、每幻象施法频率 / 是否使用核心技能频率、本体频率因子（1300031 为 0）、幻象伤害倍率、基础法术伤害倍率；`EquivalentFrequency(playerFrequency)` 返回计入幻象伤害倍率后的等效施法频率。
  - `SpacetimeIllusionTraitEffects`：人造月亮 +15% 冷却回复速度、1300031 -30% 移动速度、1300032 满层额外 +50%~100% 通用额外伤害，以及全部节点 / 两条专属追忆复苏的 0 值机制说明。
  - `Resolve(snapshot, normalCdrPercent, extraCdrPercent, totalCastSpeedBonusPercent)`：1300011 施法频率 = 1 + 60% + floor((普通冷却回复 + 2 × 额外冷却回复) ÷ 5) × 5%~13%；1300021 施法速度加成 50%~70%（上限 300%）转幻象伤害；1300022 每 +4% 施法频率 +1%~1.6% 幻象伤害且改用核心技能频率；1300031 +1 幻象上限（共 2 个）与幻象伤害 -5%/-1%/+3%/+7%/+11%。
- **接入**：`HeroTraitEffects` 新增 `Illusion`；`DpsCalculator` 新增可选 `illusion` 参数，总 DPS = 每次击中伤害 ×（本体频率因子 × 本体频率 + 幻象等效频率），并对法术技能乘基础额外 +5%~20% 法术伤害；`CalculatorComputation` 从「冷却回复速度」行（`FlatTotal` 普通 + `ExtraFactor` 额外）与「施法速度加成 / 额外施法速度加成」行折算后传入。
- **修正**：同步移除 `EricaTraitCalculator` / `SpacetimeIllusionTraitCalculator` 中数值贡献重复写入说明列表导致的额外伤害行重复计入。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `Spacetime_Illusion`（17 → 18 / 28）；`HeroImplementationTests` 同步 18 已实现 / 10 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/SpacetimeIllusionTraitTests.cs` 7 项；全量 **1767 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 46. 2027-01-01 汐语·赛琳娜两系特性（与海潮同歌 / 与深海共舞）完整实现与登记

- **新增 `Heroes/SelenaTraitCalculator.cs`**（`SelenaTideResult` / `SelenaTraitEffects` / `SelenaTraitCalculator`）：
  - 与海潮同歌：高歌 / 吟游状态由配置项「高歌状态」控制；海潮效果倍率汇总高歌 +80%、1700011 技能范围净增益、1700021 引导层数上限/下限 × 16%~24%（最多 5 次）、1700031 高歌持续 2 秒 ×2 档 35%~75%、1700032 吟游 +60%~100%；玩家接触海潮 +15% × 倍率与 1700022 满 15 层 × 1%~2.2% × 倍率；海潮上敌人承伤（基础 +5%~20% + 1700012 +10%~22%）× 倍率；高歌 -20% 攻击和施法速度 / -20% 移动速度；追忆复苏「海潮永不息」视为高歌且取消高歌移速惩罚。
  - 与深海共舞：基础 Lv1~5 地面技能伤害 -20%~+1%、Lv5 人造月亮 32%（通用特性文本解析已覆盖）；1710011 赤潮 +35%~75% 与 1710031 诅咒 +10%~30% 敌人承伤；1710012 +50%~150% 地面蓄能回复速度与法术迸发上限增量转地面蓄能层数上限（最多 +2/+3）；1710021 +1 地面蓄能层数上限与 Lv2~5 +5%~20% 魔力封印补偿；1710022 按已封印生命每 3% 转额外伤害；赤影 / 舞步 / 收割 / 追忆复苏「残忍红舞鞋」登记为说明。
- **接入**：`HeroTraitEffects` 新增 `Selena` / 地面蓄能回复与魔力封印补偿贡献；`DpsCalculator` / `DotDamageCalculator` / `CalculatorComputation` / `AdditionalStatCalculator` 接入海潮与赤潮承伤、地面技能伤害、地面蓄能回复与层数上限；`BuildState.IsHighSongStance`、`BuildDataTransfer`、`ConfigViewModel`、`ConfigView.xaml` 新增「高歌状态（与海潮同歌）」勾选与 BD 往返。
- **同步修正**：`AffixStatCalculator` 的「魔力封印补偿」行接收合成贡献（与麻痹效果行同口径）。
- **登记**：`HeroImplementation.ImplementedHeroIds` 加入 `Sing_with_the_Tide` / `Dance_of_the_Deep`（18 → 20 / 28）；`HeroImplementationTests` 同步 20 已实现 / 8 未实现。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/SelenaTraitTests.cs` 8 项；全量 **1775 项**测试通过，Debug / Release 构建 0 警告 0 错误。

## 47. 2027-01-02 华贵辅助技能 Tier 档位与数值折算

- **技能库 Tier 文本**：`Skill.cs` 新增 `SkillTierText`（`Tier` / `Text`）与 `TierTexts` / `HasTierTexts` / `MaxTier` / `DefaultTier` / `TierTextAt(tier)`（越界夹到最近档位）/ `EffectTextAt(level, tier)`（基础描述 + 所选档位效果文本）；`SkillDatabase` 解析 `skills.json` 的 `tierTexts`（此前 C# 侧未读取）。148 个华贵辅助均有 Tier 0 / 1 / 2 三档（Tier 0 最好）。
- **装配与导出**：`SkillLoadout` 新增 `DefaultSupportTier = 0`、`_activeSupportTiers` / `_passiveSupportTiers`、`GetSupportTier` / `SetSupportTier`（夹到该辅助实际 Tier 范围，普通辅助恒为 0；重新放入或清空辅助时重置为 Tier 0）；`BuildDataTransfer.SkillSupportSnapshot.Tier` 随 BD 导出 / 导入（旧快照缺省 Tier 0）。
- **计算链路**：`EffectiveSupport.Tier`、`EffectiveSupportResolver` 的 `supportTiers` 字典参数、`CalculatorComputationInput.SupportTiers`、`SupportEffectContext.GuideLayerCount`（引导层数上限行总值）接通；`CalculatorViewModel` 采集所选技能行与被动行的辅助档位；`ManaSealCalculator` / `SupportDamageResolver.ResolveAuraSupportEffect` 按档位读取 `EffectTextAt`（华贵 Tier「被辅助技能 -50% 魔力封印补偿」生效）。
- **新增 `MagnificentSupportEffectParser`**：在 `SupportDamageResolver` 中对 Tier 效果行逐行分流——无条件额外伤害 / 冷却回复速度·贯注速度·技能范围·投射物速度行 / 召唤物伤害与生命 / 冰封敌人 / 周围只有一个敌人 / 距离衰减上限 / 移动叠乘满层 / 释放叠层 / 已损生命满上限 / 每层引导层数 / 爆炸次数满上限；无法折算的机制行只登记 `MechanicNote`（不视为已实现）。
- **技能页 Tier 下拉**：`SkillNodeViewModel` 新增 `SupportTierOptions` / `SelectedSupportTierOption` / `SupportTier` / `HasTierOptions` / `SetSupportTierSilent`；`SkillView.xaml` 的 `SkillNodeTemplate` 在等级下拉旁增加 Tier 下拉（仅专属辅助显示）；`SkillTooltipViewModel.Create` 支持档位（标题显示 `Tier N`，正文为基础描述 + 所选档位效果）。
- **登记**：`tools/gen_unimplemented_skills_md.py` 新增 `MAGNIFICENT_SUPPORT_IMPLEMENTED`（11 个：基础描述 + 全部 Tier 行均可数值折算）；重生成 `docs/未实现技能库.MD`（已实现 369 → **380 / 766**，华贵 0 → **11 / 148**；其余 137 个含机制行按用户口径留未实现）。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/MagnificentSupportAffixTests.cs` 10 项；全量 **1785 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 48. 2027-01-02 被动技能数值折算（光环 40 / 贯注 10 / 魔灵 5）

- **分组接入**：`BuildAffixList.BuildSkillGroups` 由 4 个 pass 扩为 6 个 pass——1 光环（徽标「光环」，`AuraAccentHex`）、2 诅咒、3 防护、4 贯注（徽标「贯注」，`FocusAccentHex = #7ED0B8`）、5 魔灵（徽标「魔灵」，`MagusAccentHex = #D08CFF`）；`isPassive = pass is 1 or 4 or 5`。
- **光环被动**：行文本按实际光环效果缩放（`AuraEffectBonus.ScaleText`：实际光环效果 =（100 + 通用普通 + 专属普通 + 光环辅助普通）× 辅助额外乘区 × 叠层额外乘区；含「不受 / 该技能 / 被辅助技能 / 几率 / 上限 / 每 / 时， / 否则」等 token 的行原样保留，如激进号令「+25% 召唤物侵略性（不受光环效果影响）」保留原文不放大）；`ResolveAuraStackExtraPercent` 解析「每层增益使该技能额外 N% 光环效果…最多增加 M 次」按满层 N×M 计入额外光环效果乘区（暴虐 / 精密暴虐 2.5% × 40 = +100%）；副标题追加「实际光环效果 N%（效果数值 ×倍率）」「含光环辅助效果（普通 +N%）」「叠层按满层折算（额外光环效果 +N%）」。
- **贯注被动**：仅「激活贯注，获得增益：」的 3 类数值增益行（`IsFocusGainLine`：`额外 ±N% 物理 / 火焰 / 冰冷 / 闪电 / 腐蚀伤害`、`+N% 创伤 / 凋零 / 点燃几率`、`附加 A - B 基础创伤 / 凋零 / 点燃伤害`）`IncludeInCalculation = true`；其余贯注值获取 / 触发机制 / 技能说明行与精密版「该技能额外 +4% 伤害」（属贯注技能自身）仅展示不计入。寒冰 / 雷霆贯注（含精密）只有 1 条数值增益行，锐利 / 侵蚀 / 熔火（含精密）3 条。
- **魔灵被动**：仅「魔灵之源：」后的效果行（`FindMagusSourceLine`）参与计算；`ConvertMagusSourceLine` 去掉「获得…之源，使召唤者」前缀、按「魔灵之源效果」倍率（`SpiritSourceChannelCalculator` 行 `SpiritSourceEffect`：1 + Σ 词缀 / 辅助「+N% 提供的魔灵之源效果」÷ 100）放大每段首个数值并写入 `CalculationText`（显示文本保持原样），减伤行（含「受到的」）按「至多额外 -50%」封顶；五条来源：烈火「+175 攻击和法术暴击值」、寒冰「每秒回复 5.23% 最大生命和最大护盾」、雷霆「额外 +6% 攻击和施法速度，额外 12.25% 伤害」、磐石「-8.2% 受到的击中伤害」、腐化「-9.3% 受到的持续伤害」；其余召唤 / 最多召唤 1 个 / 魔灵无法被击败 / 重聚 / 四个技能名称行仅展示；分组副标题追加「魔灵之源效果 ×倍率」。
- **计算落点**：`AffixStatCalculator` 新增 `MeleeSkillCritValueRegex`（「近战技能 N% 暴击值」仅所选主技能带「近战」标签时计入攻击 / 法术暴击值，`CustomLabel = 近战技能暴击值`）与 `MeleeAttackSpeedRegex` / `CollectMeleeAttackSpeedContributions`（`+N% 近战攻击速度` 仅「近战」主技能计入攻击速度行）；`HitTakenLabel` 增加「击中」以匹配磐石之源；`RecoveryCalculator` 新增 `LifeShieldRegenRegex`（`每秒回复 N% 最大生命和最大护盾` 同时计入 `LifePercentRegen` 与 `ShieldExtraPercentRegen`，非百分比计入 `LifeFlatRegen` / `ShieldFlatRegen`，`NaturalRegenSegmentScale` 判据补入）；`DotDamageCalculator` 的 `AnomalyDamageBonusRegex` 增加标签前缀（`攻击 / 投射物 / 范围技能造成的异常伤害`），`AnomalyScopeApplies` 按所选技能标签 / 攻击判定；`SummonDamageCalculator` 既有召唤物伤害 / 最大生命行覆盖激进号令与精密版。
- **登记**：`tools/gen_unimplemented_skills_md.py` 新增 `PASSIVE_SKILL_IMPLEMENTED`（34 个纯数值行光环被动：狂猛 2、武器增幅 2、再生 2、电能转化 2、冰寒领域 2、灵敏 2、法术增幅 2、能量壁垒 2、魔源 2、精准投射 2、元素抵抗 2、疾速 2、深层苦痛 2、腐蚀增幅 2、烈焰充能 2、坚固 2、异常增幅 2）与 `PASSIVE_SKILL_PARTIAL`（21 个：激进号令 2 / 暴虐 2 / 领域扩张 2 / 贯注 10 / 魔灵 5）；重生成 `docs/未实现技能库.MD`（已实现 380 → **414 / 766**，被动 **34 / 55**；判定口径新增第 7 条，文末新增「已实现：被动技能」「保留未实现的被动技能（21 个：数值行已折算、含机制行）」）。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/PassiveSkillAffixTests.cs` 9 项（光环数值行生效、暴虐叠层满层、激进号令侵略性不折算、贯注增益行筛选、魔灵来源行与减伤 / 回复、宿命魔灵之源 ×1.09、近战暴击值与近战攻速标签、异常伤害标签行）；更新 `BuildAffixListTests` 1 项（技能页新增魔灵分组）；全量 **1794 项**测试通过，Debug / Release 0 警告 0 错误。

## 49. 2027-01-02 技能库加入「词缀库」页总览

- **接入方式**：`AffixCatalogBuilder.Build` 新增可选参数 `SkillDatabase? skillLibrary`（默认 `SkillDatabase.Default`），在追忆复苏词缀之后按 skills.json 顺序（主动 → 辅助（普通 → 华贵 → 崇高）→ 被动 → 触媒）追加 766 条技能条目（词缀库标签「技能库」，条目 ID 加 `skill.` 前缀），总览 5646 → **6412 条**。
- **字段映射**（`FromSkill`，只读展示、不参与数值计算）：来源列（Category）= 主动技能 214 / 被动技能 55 / 普通辅助 155 / 华贵辅助 148 / 崇高辅助 165 / 触媒 29；效果 = 满级文本（`TextAt(MaxLevel)`，固定描述技能为其 SimpleText / DetailsText）；档位列 = 带档位技能「N 档（Tier 0 最好）」（华贵 / 崇高 3 档、触媒 4 档，共 340 条）、成长表技能「满级 21 / 40 级」（410 条）、固定描述「固定描述」（16 条）；标签 = 技能库 + 类别 + 技能原生标签（去重）；展开面板（标题「技能文本与档位」）= 带档位技能先「基础」满级文本再逐档 Tier 0 → N，其余技能逐行列效果词条（单行「效果」，多行「词条 N」）。
- **UI 同步**：`AffixLibraryViewModel` 汇总句追加「技能 N」；`AffixLibraryView.xaml` 页面说明补技能库口径（满级文本 + Tier 档位，仅展示不参与计算）。
- **测试**：`AffixCatalogTests` 更新总条目 6412、追忆复苏段 `.Take(83)` 截断、「侵蚀」过滤计入技能 15 条；新增 `Build_MapsSkillEntries`（六类来源字段映射、档位展开顺序、ID 一一对应）与 `Filter_BySkillKeywords`（库名 766 / 名称 / Tier 0 340 / 满级 410 / 固定描述 16）；27 / 27 通过。注意：全量回归中「崇高辅助机制」与「脱身艺术家特性」的 7 个失败为未提交的在途改动（上一会话遗留），与本节无关。

## 50. 2027-01-02 崇高辅助技能逐条实现（165 个）

- **口径（用户确认）**：全部 165 个逐条实现专属机制；条件行沿用华贵条件口径——条件从配置项 / 计算上下文 / 属性行取值（怪物被冰封 / 正在移动 / 附近敌人 / 生命未满 / 战意 / 统御值 / 技能范围 / 投射物数量 / 斩击几率 / 连携点等），带上限按满层，距离衰减按上限，区间取上限，叠乘按 (1+每层%÷100)^层数−1 换算。
- **解析器**：新建 `NobleSupportEffectParser.cs`（`TryApplyTier` Tier 效果行 + `TryApplyBase` 基础机制行，约 100 条模式行）；`SupportDamageResolver` 基础行解析顺序为 `MagnificentSupportEffectParser` → `SupportSkillEffectParser` → `NobleSupportEffectParser`（仅 `IsNobleSupport`），Tier 行由 Noble 专属解析器优先；未识别行进 `MechanicNotes`，识别的机制行登记为结构化 `NobleMechanicEffect`（SupportId / Level / Tier / Kind / Text / Value / Unit）存入 `SupportDamageResult.NobleMechanics`。
- **上下文扩展**：`SupportEffectContext` 新增 19 个字段（SkillRangePercent / ProjectileCount / SplitCount / RayCount / SlashChance / ExtraIgniteStacks / GroundChargeStacks / ComboPoints / GuideLayerUpper / FocusValue / BounceCount / PenetrationCount / SummonArmor / IsUsingGun / IsUsingCannon / IsEliteEnemy / CursesOnSelf / MovementSpeedPercent 等）；`CalculatorComputation.EnrichNobleSupportContext` 从词缀片段与所选技能文本构造（区间取上限、天赋按点数放大），传入解析器。
- **计算落点**：①冷却时间覆盖（燃烧射击：蹈火「现在拥有 1 秒冷却时间」）→ `DpsCalculator` 每秒频率 `Math.Min(frequency, 1/覆盖值)`；②投射物数量固定（炽炎穿弹：双响等）→ `AffixStatCalculator.CalcProjectileCountRow` 按 N 封顶并在公式说明标注「当前投射物数量由辅助固定为 N」；③同目标霰弹衰减 × 弹射次数（闪电链：合流）→ `DpsCalculator` 每次施放命中倍率 `1 + 弹射次数 × (1 − 衰减%)`（仅非投射物技能，投射物技能由霰弹快照折算）+ `SkillShotProfileResolver` 对非投射物连锁技能也解析衰减快照（`nobleSameTargetDecay`）；④必定斩击（专注斩：斩首）→ `CalculatorComputation` 斩击几率行按 100% 生效（`EnrichNobleSupportContext` 上下文与属性行双通道）；⑤伤害幸运（闪电链：幸运）→ `DamageLuckResolver` 经 `luckTexts`（辅助文本改用 `EffectTextAt(level, tier)`）解析 roll 2 次取高；⑥其余数值行经 `SupportDamageResult` 既有通道（额外伤害 / 速度 / 持续 / 加剧 / 投射物 / 属性行 / 召唤物 / 异常几率）生效。
- **修复的缺陷**：冷却正则原用无名 `\d+` 导致 `Value(m)` 恒为 0（覆盖率修复为 `Num` 命名组）；测试 `Assert.Contains` 参数顺序颠倒（xUnit 签名为 `Contains(expected, actual)`）。
- **登记**：`tools/gen_unimplemented_skills_md.py` 新增 `NOBLE_SUPPORT_ALL_IMPLEMENTED`（165 / 165，判定口径第 8 条）；重生成 `docs/未实现技能库.MD`（已实现 414 → **579 / 766**，崇高 **165 / 165**，文末新增「已实现：崇高辅助技能」表）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/NobleSupportMechanicsTests.cs` 6 项（全量 165 技能 × 3 档逐行归类验证、Tier 档位递减强度、投射物固定与必定斩击、冷却覆盖 / 霰弹衰减 / 伤害幸运、条件与叠层档位效果、被动授予崇高辅助）；临时探针（`ZzNobleProbeTests` / `.noble_*.txt`）已删除。全量 **1802 项**测试通过，Debug / Release 0 警告 0 错误。脱身艺术家特性仍为未提交的在途改动（4 项测试失败），未包含在本节提交中。

## 51. 2027-01-02 技能选择弹窗标签栏新增「华贵 / 崇高」类型标签（已由第 64 节撤销）

- **背景**：技能选择弹窗搜索栏下方的标签胶囊此前只来自技能原生标签（`skill.Tags`），华贵 / 崇高是辅助类型（`SkillSupportType`）而非原生标签，无法按类型筛选。
- **Core**：`SkillRules` 新增 `MagnificentTag = "华贵"` / `NobleTag = "崇高"` 常量；`SkillSearch.NativeTagCounts` 在原生标签之前固定插入「华贵」「崇高」两个类型标签（按 `IsMagnificentSupport` / `IsNobleSupport` 统计候选数量，数量为 0 时不显示——主动 / 被动弹窗不出现）；`SkillSearch.Matches` 标签胶囊精确匹配时对这两个标签改按辅助类型判定，其余仍走 `HasTag`。关键词搜索无需改动：华贵 / 崇高技能名称均带「（华贵）/（崇高）」后缀，天然命中。
- **UI**：无需改动（标签栏为 WrapPanel 数据驱动，新标签直接显示；支持辅助弹窗中最前展示，辅助候选同时按 `SkillSupportRules.CanSupport` 预过滤，计数为过滤后的候选数量）。
- **测试**：`SkillSearchTests` 更新（主动技能不含类型标签、辅助标签前两位固定为华贵 / 崇高且计数按类型统计）并新增 `TypeTagFilter_SelectsMagnificentAndNobleSupports`（类型标签过滤数量与判定一致、与原生标签 AND 组合收窄）；SkillSearch 5 / 5 通过。

## 52. 2027-01-02 配置页：英雄独立变量区按特性门控并收纳特性依赖开关（该区已整体移至计算页，见第 65 节）

- **口径（用户确认）**：依赖英雄特性的机制统一收纳进「英雄独立变量 · 英雄名」区，且**选择对应特性后才显示**；不是对应英雄特性时整块隐藏。标题简化为「英雄独立变量 · {英雄名}」（原为 英雄名 · 特性名）。
- **门控实现（`ConfigViewModel`）**：新增 `HasTraitActive(traitId)`（`HeroTraitSelection.IsActive`：基础特性恒激活、非基础看是否点亮），五个显示开关全部改为特性门控——神赐（`HeroTraitEffectBuilder.TraitRoot` 1100001）、枪3 热量（`ZealotOfWarTraitCalculator.BaseTraitId` 620001）、神域（`OracleTraitCalculator.IncarnationBaseId` 1110001）、渎神（`OracleTraitCalculator.BlasphemerBaseId` 1120001）、高歌（`SelenaTraitCalculator.TideBaseId` 1700001）；`HasHeroVariables` 汇总五个，`NotifyHeroVariablesChanged` 同步刷新。
- **UI 收纳（`ConfigView.xaml`）**：从「条件类词缀开关」区移除三个**此前无条件显示**的特性依赖开关——在神域范围内（众神之化身）、高歌状态（与海潮同歌）、目标已损生命 %（渎神「亵渎已极」），移入英雄独立变量卡按各自开关显示；卡内顺序：神赐（月1）→ 手动热量（枪3）→ 神域范围（化身）→ 目标已损生命（渎神）→ 高歌状态（赛琳娜）。核心侧计算本就按英雄特性门控（`HeroTraitEffects` / `OracleTraitCalculator` / `SelenaTraitCalculator`），UI 隐藏不影响计算正确性。
- **验证**：Debug 0 警告 0 错误；全量 **1803 项**测试通过。

## 53. 2027-01-02 打包命名规则：火炬BD模拟器{版本号}（测试版）_年月日时

- **规则（用户确认）**：打包输出的 exe 命名为 `火炬BD模拟器{版本号}（测试版）_{yyyyMMddHH}.exe`（当前年月日时，精确到小时；同一小时重复打包覆盖旧文件）；当前版本号 **0.1**（`TorchlightBuild.App.csproj` 的 `<Version>0.1</Version>`，程序集内部名仍为 `TorchlightBuild.App` 不变）。示例：`火炬BD模拟器0.1（测试版）_2027010213.exe`。
- **脚本统一**：桌面 `build_exe_to_desktop.bat`（自包含单文件）与仓库 `build_exe.bat`（框架依赖单文件）均改为按本规则命名输出到桌面，版本号取脚本头部 `APP_VERSION` 变量（变更版本号时同步修改 csproj `<Version>` 与该变量）；桌面脚本补 `chcp 65001` 并改为 UTF-8 编码（与仓库脚本一致，避免中文文件名乱码）；复制失败时重试 5 次（目标 exe 运行中被占用时提示先关闭）。
- **说明**：两脚本发布参数不同（自包含 ~150MB 双击即用 vs 框架依赖 ~40MB 需 .NET 8 运行时），命名规则相同；日常由会话直接打包时也按本规则输出。

## 54. 2027-01-02 核心规则：Windows 脚本与文件编码配对

- **规则（用户确认）**：凡是含中文的 Windows 批处理（.bat / .cmd），**落盘编码必须与代码页指令配对**，二者缺一即乱码：
  - **UTF-8（无 BOM）落盘 → 脚本开头必须写 `chcp 65001 >nul`**（仓库 `build_exe.bat` 即此方案）；
  - **GBK（ANSI）落盘 → 绝对不能写 `chcp 65001`**，直接用系统默认 936 代码页；
  - 行尾统一 **CRLF**（裸 LF 会让 cmd 解析异常）；UTF-8 方案建议无 BOM。
- **新建中文 bat 的检查顺序**：写完先确认实际落盘字节编码（如 `data.decode('utf-8')` 探测），再决定是否保留 `chcp 65001`；不要假设编辑器 / 工具写入的编码。
- **Python 工具脚本**：一律 UTF-8 源码 + 显式 `encoding='utf-8'` 读写；生成用户可见的中文文档（如 `docs/当前进度.md` / `docs/功能现状.md`）注意保持原有 BOM 与否不被破坏。
- **背景**：2027-01-02 桌面 `build_exe_to_desktop.bat`（GBK 落盘却带 `chcp 65001`）中文全乱码，已按本规则修复（移除 chcp 行）；项目内脚本经全量排查无同类问题。
\n
## 55. 2027-01-02 神格棱镜词缀库加入词缀库页总览

- **数据来源**：tlidb「异度棱镜 Affix /393」（https://tlidb.com/cn/Ethereal_Prism）；数据本体沿用 2026-12-27 抓取的内嵌 `Data/ethereal_prism.json`（`PrismDatabase`），本次只做词缀库总览接入（只读展示，不参与数值计算）。
- **两种棱镜口径（用户确认）**：诡幻棱镜基础词缀不可选、固定为「+75% 该棱镜上的随机词缀的效果」；其他异度棱镜基础词缀为「用XXXX替换六神进阶天赋板的核心天赋」（22 种核心，含刚柔并济）与朦胧的「为当前天赋板核心天赋附加额外效果」。随机词缀 1 = 影响范围扩大至（7 种矩形）；随机词缀 2 =「范围内的所有小型 / 中型 / 传奇中型天赋还获得」；随机词缀 3 = 异化核心附加（朦胧专属，负词缀 + 异化核心天赋）+ 传奇机制（额外加点 / 无视前置 / 激活 2 个传奇中型时）。**所有随机词缀 2 有两版数值，数值更高者为诡幻专用（普通值 ×1.75）**。
- **实现**：`AffixCatalogBuilder.Build` 新增 `PrismDatabase? prismLibrary` 参数（默认 `PrismDatabase.Default`，排在技能库之后）；新增 `PrismLibraryLabel`（「神格棱镜」）与 `PrismBaseCategory` / `PrismRangeCategory` / `PrismRareCategory` / `PrismLegendaryCategory` / `PrismAlteredCategory` 类别常量、`PrismTierPanelTitle`（「棱镜版本数值」）。
- **诡幻版配对（`AddPrismEntries`）**：诡幻版条目（modifierId 前缀 122）与普通版按「数字掩码文本」（数值含 +/- 号与小数统一掩码为 N，`PrismPairKey`）配对——tlidb 两版 modifierId 后缀不连续，掩码文本结构一致；配对成功合并为单条目两档（「异度 / 朦胧」普通值 +「诡幻专用」×1.75），稀有附加类档位文本取去掉前缀的数值部分（`ValueLines`）；无普通版对应的诡幻版（2 条传奇机制，诡幻版无负词缀行）单独成条并打「诡幻专用」标签。
- **条目数**：词缀库总条目 6412 → **6612**（+200：基础词缀 33 · 影响范围 7 · 天赋还获得 66 全部两档 · 传奇机制 28（14 两档 + 12 同值 + 2 诡幻专属）· 异化核心 66）。
- **测试**：`AffixCatalogTests` 总数断言更新为 6612、追忆复苏尾部断言改为「技能库 766 条后接神格棱镜 200 条」；「基础词缀 / 核心天赋 / 小型天赋 / 中型天赋 / 巨力之神」等关键词过滤按库计数并动态计入棱镜文本交叉命中；新增 `Prism_PairsNormalAndPhantasmValues_IntoTwoTiers`（配对档位、经典样例 +6%↔10.5%、诡幻专属条目、三家族同值单档）；29 / 29 通过。

## 56. 2027-01-02 计算模板改名 + 天赋页异度棱镜规则调整

- **计算模板改名**：`计算模板/全T2月1.json` → `计算模板/法系纠缠（T2）.json`（`git mv`），同步更新 `AGENTS.md`、`README.md`、`docs/agents/data-libraries.md`、`docs/agents/mechanics.md`、`docs/工作档案/2026-12-30.md` 与 6 个测试文件 / 测试 csproj 中的路径引用。
- **删除异度棱镜「朦胧」**：`ethereal_prism.json` 删除 `ethereal-prism-haze`（棱镜 25 → 24，异度棱镜 24 → 23），删除 `Assets/Prisms/ethereal-prism-haze.png`，`tools/fetch_tlidb_ethereal_prism.py` 重新抓取时跳过该物品；旧 BD JSON 引用该 id 时导入按「未找到棱镜定义」警告跳过。
- **校准改为直接选词缀（样式对齐装备词条选择器）**：删除 `PrismCalibration`（随机 3 选 1 与水平仪刷新）；`PrismDatabase.CalibrationPool(slot)` 只暴露符合孔位条件的普通版词缀（范围 7 / 稀有 66 / 传奇 26，排除 122 前缀诡幻高值重复版）；`PrismConfigViewModel` 打开校准后列出整池并支持搜索，选中即写入。选择器改为**覆盖右侧详情区的独立视图**（`TalentView.xaml` 新增 `PrismFilterPillStyle` / `PrismAddButtonStyle`，与 `EquipmentView.xaml` 的 `EquipFilterPillStyle` / `EquipAddButtonStyle` 同色同形）：标题 `选择随机词缀（棱镜 · 孔位词缀池）` +「返回棱镜」、分类筛选胶囊（稀有：全部 / 小型天赋 / 中型天赋 / 传奇中型天赋；传奇：全部 / 额外加点 / 无视前置 / 2 传奇条件；范围不显示筛选）、深底搜索框（`#0B0E14` / `#3B4A63` / 31 高）、`匹配 N 条 · 当前 已校准 N / 3` 摘要、行卡（左词缀库与子类别徽标、中生效文本与范围规则、右「当前 / 诡幻 +75%」徽标 + 金色「选择」按钮，当前行金色描边）、居中无匹配提示（`CalibrationEmptyHint`）。
- **切换棱镜类型不重置随机词缀**：`PrismLoadout.Select` 切换为另一件同模式棱镜时复制旧实例的 3 个词缀定义与安装位置，保留普通版词缀；只有「还原全部词缀」清空。
- **选择棱镜增加搜索**：`PrismConfigViewModel` 新增 `PrismQuery` / `SetPrismQuery` / `HasNoPrismMatch`，按名称 / 简称 / 类别 / 基础效果 / 核心名匹配（空格分词全部命中）；`TalentView.xaml` 新增搜索框（中文输入法安全：`TextChanged` 推送，不双向绑定）。
- **宿主节点被覆盖不可加点 + 后继取消前置**：`TalentAllocateBlock.CoveredByPrism`；`TalentBoardAllocation.CanAllocate` 对宿主直接返回该阻断，`ValidateWithPrism` 对宿主仍有加点返回不合法；`PrismBoardContext.IgnoresPrerequisite` 对「前置节点是棱镜宿主」的后继返回 `true`，`EffectLinesFor` 无论后继是否在范围内都输出「已取消前置加点要求」；`TalentBoardAllocation.RefundNode` / `TalentLoadout.RefundNode` 退还宿主已投入点数，`TalentViewModel.OnPrismConfigurationChanged` 先退点再校验重置；宿主节点加点的阻断提示为「该位置被异度棱镜覆盖，无法加点」；天赋树上宿主节点安装后改用已安装棱镜的图标覆盖（`TalentNodeViewModel.PrismHostIcon` / `ShowsPrismIcon`，隐藏原节点圆盘 / 图标 / 点数角标，图标缺失时退回「镜」标记），并保持 1.0 不透明度。
- **逆像标记未完成**：左侧摘要卡「逆像」标题加「未完成」徽标，弹窗页签改为「逆像（未完成）」、模式标题与副标题提示未完成（橙色），`OpenMode(true)` 状态栏说明仅支持配置 / 安装 / 镜像与前置规则预览。
- **诡幻 +75% 与「每点天赋都加」生效**：`PrismDatabase.EffectiveAffix(prism, affix)` 把普通版词缀按数字掩码文本配对解析为 122 前缀诡幻高值版（普通 +6% → 诡幻 10.5%），`HasRandomAffixBonus` 判定 `random-affix-bonus`；`BuildAffixListBuilder.BuildPrismGroups` 对稀有附加词缀按「棱镜范围内对应类型天赋的已投入总点数（不含宿主）」生成 `TierBadge = N/N 点` 的生效文本行并计入计算（0 点不计入）；属性面板 / 校准列表 / 已选词缀槽位均展示生效文本。
- **角色默认等级 100**：`BuildState.DefaultCharacterLevel` 90 → 100（`_level` 初始值改为该常量，超范围重置值同步为 100）；同步更新等级校验注释 / ToolTip、`TalentPointsTests` 越界断言（重置为 100、天赋点 115）与文档。
- **验证**：`dotnet build TorchlightBuild.sln` 0 警告 0 错误；全量 `dotnet test tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj` **1806 项通过**（失败 0、跳过 0）；新增 / 更新 `EtherealPrismTests`（15 项，含宿主覆盖、每点天赋 8 点 ×6% = 48%、诡幻 10.5% ×8 点 = 84%、切换保留词缀）与 `HomingFrostBoltTests` 棱镜定义替换。

## 57. 2027-01-02 神格石板棋盘样式改为 tlidb 物品卡样式（不显示文字字样）

- **棋盘石板物品卡样式**：`DivinitySlatePalette` 移除 `GlyphBrush` / `EmptyGlyph` 与字形色表，新增 `CardCellBackground(kind, rowsFromTop, blockRows)`（绝对坐标映射的纵向渐变：顶 `#303030` → 底品质色，非传奇 `#B8B8B8` 灰 / 传奇 `#DD6E25` 橙 / 冥王 `#6A4FC7` 紫，同块相邻格连续渐变）、`CardBar(kind)`（底部 3px 品质色条：白 / `#F5BE75` / `#C9B6FF`）、`CardBorder(kind)`（非传奇 `#C9CDD6` / 传奇 `#F5BE75` / 冥王 `#A695FF`）、`PreviewValidBackground` / `PreviewInvalidBackground`（拖动预览半透明金 / 红）。
- **不再显示文字字样**：`DivinityBoardCellViewModel` 删除 `GlyphBrush` / `DisplayGlyph`，新增 `BottomBarBrush` / `ShowsBottomBar` / `BottomBarCornerRadius`；`DivinitySlatesViewModel` 删除 `GlyphForNonLegendary` / `GlyphForNether` / `GlyphForPlacement` 与 `SelectedSlateInfo.Glyph`，原「狩 / 欺 / 知 / 征 / 机 / 巨 / 传 / 审 / 侵 / 放」字形全部移除。
- **圆角与色条**：`CardCellMetrics` 外缘仅右上 / 左下保留 12 圆角（左上 / 右下直角，与 tlidb 物品卡一致），石板最下方一行格显示底部色条、左下角格色条带左下圆角；选中态描边 `#FFE0A0` 2px。
- **石板图标叠层**：新增 `DivinityBoardIconViewModel { Left, Top, Icon }` 与 `DivinitySlatesViewModel.BoardIcons`；`ComputeSlateIconPosition` 先尝试整块居中（56×80 图标矩形完全落在石板占用格内，O / T / Z 型适用），否则退回到离质心最近的占用格中心（L 型与审判的分散格）；`DivinitySlatesView.xaml` 新增 528×528 `Canvas` 图标叠层（`Panel.ZIndex=3`、`IsHitTestVisible=False`，不拦截点击 / 拖动），棋盘格模板移除字形 `TextBlock`，`DivBoardCellButtonStyle` 的 `ContentPresenter` 改为 Stretch 以便底部色条贴底。
- **拖动预览**：`BuildDragPreviewCells` 只画半透明金（有效）/ 红（无效）无字预览格，不再带字形。
- **验证**：`dotnet build TorchlightBuild.sln` 0 警告 0 错误；全量 `dotnet test tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj` **1818 项通过**；临时 WPF 渲染脚本（`tools/.cache/render`，未入库）截取棋盘确认非传奇灰色 L / 2×2 石板、传奇橙色单格、冥王紫色审判格均按物品卡样式显示且仅显示图标。

## 58. 2027-01-02 神格石板图标裁掉留白并按占用形状铺满

- **图标留白**：tlidb 石板图标（112×160）四周留有大量透明区域，彩色内容（本身即 L / T / Z / 4×4 等形状）只占中间一小块；新增 `AssetImages.DivinitySlateIconContent` / `DivinityIconContent`（`LoadContent` 以 alpha > 16 扫描彩色包围盒并用 `CroppedBitmap` 裁切，按 `folder/文件名` 缓存），只保留彩色部分。
- **铺满占用形状**：`DivinitySlatesViewModel.BuildBoardIcons` 取代原 `ComputeSlateIconPosition` 与 56×80 固定尺寸：以石板占用格的外接矩形为框，内缩格子缝隙 2.5 + 外边框 1.2，底部预留 3px 品质色条高度，把裁好的图标拉伸铺满整个框；`DivinityBoardIconViewModel` 改为 `Left / Top / Width / Height / Rotation / Icon`，`DivinitySlatesView.xaml` 图标叠层改为 `Width="{Binding Width}" Height="{Binding Height}" Stretch="Fill"` 并加 `RotateTransform Angle="{Binding Rotation}"`（`RenderTransformOrigin=0.5,0.5`）。
- **旋转对齐**：形状带 `_r1 / _r2 / _r3` 时 `Shape.RotationDegrees`（90 / 180 / 270）绕图标中心顺时针旋转，旋转 90° / 270° 时按旋转前尺寸（框的高 × 宽）居中放入目标框，使旋转后的彩色形状与占用格方向一致。
- **冥王审判稀疏格**：审判占 4×4 的 3 个角落格，图标为 2×2 排列的 3 个方块（默认缺左下）且格距与棋盘不一致，改为 `AssetImages.DivinityJudgmentTileIcons` 按透明空白带切成左上 / 右上 / 右下 3 块（按行优先），`BuildJudgmentBoardIcons` 按缺格方向做镜像 / 旋转映射（缺左上上下翻转、缺右上旋转 180°、缺右下左右翻转、缺左下原图），逐块贴到实际占用的角落格；冥王侵染（3 格直线）/ 放逐（3 格斜线）仍走通用铺满路径。
- **验证**：`dotnet build TorchlightBuild.sln` 0 警告 0 错误；全量 **1819 项**测试通过；临时 WPF 渲染脚本（`tools/.cache/render`，未入库）截取棋盘确认非传奇 L / T（含 90° 旋转）/ Z / O、传奇单格 / 直线 / 折角 / 神之谱系（保留 2 个空格）/ 众星归所、冥王审判（缺左下、缺右上）、侵染 / 放逐均按占用格铺满且对齐。

## 59. 2027-01-02 追忆词条按稀有度限制最高 T 阶（稀有 T2 / 卓越 T1 / 至臻 T0）

- **规则（用户口径）**：追忆固有 / 随机词条可选的最好 T 阶随追忆稀有度变化 —— 稀有最高 T2、卓越最高 T1、至臻最高 T0（数字越小越好；即稀有可选 T2 / T3，卓越可选 T1 ~ T3，至臻可选 T0 ~ T3）。基础描述词条不受影响，仍按稀有度取「至臻 / 卓越 / 稀有」三档。
- **Core**：`MemoryRules.BestAllowedTierNumber(rarity)`（2 / 1 / 0）与 `BestAllowedTierLabel`（`T2` / `T1` / `T0`）；`MemoryAffixDefinition` 新增 `TierNumber`（从档位标签解析 T 数字，基础档位标签非数字返回 null）、`FirstAllowedTierIndexForRarity`（找首个 T 数字 ≥ 允许值的档位下标；无则末位）、`AllowedTierIndicesForRarity`、`ClampTierIndexForRarity`、`IsTierIndexAllowedForRarity`。`MemoryState` 在 `SetInherent` / `SetRandom` 装配、`SetAffixTier` 调档、`SetRarity` 切换稀有度三处统一钳制档位并保留 `Ratio`（切稀有度只把超标档位降到新上限，不会自动升档；再切回高稀有度不还原）。`BuildDataTransfer.ApplyMemoryArray` 导入时同样钳制越界档位并写入警告（「…档位 T0 超出卓越品质上限（最高 T1），已调整为 T1。」）。
- **App**：`MemoryAffixSlotViewModel.HasTierSelection` 对固有与随机词条都显示 T 阶下拉，`TierOptions` 只列出该稀有度允许的档位（`Update` 新增 `firstAllowedTierIndex` 参数，越界选中回退到允许的最好档）；`MemoryEditorViewModel.Refresh` 传入各追忆当前稀有度的最低允许下标，新增 `TierRuleHint`（「{稀有度}品质词缀最高 Tn（固有 / 随机词缀选中后可在词条位切换允许的 T 阶）」）显示在编辑弹窗词条位上方；`MemoryPickerCandidateViewModel` 按当前追忆稀有度默认取允许的最好档（`DefaultTierIndex` / `Rarity`），徽标与候选说明同步显示「{稀有度}品质最高 Tn」。`CharacterView.xaml` 的 T 阶下拉 ToolTip 改为「选择词缀 T 阶档位（稀有最高 T2 / 卓越最高 T1 / 至臻最高 T0）」。
- **模板与测试**：`计算模板/法系纠缠（T2）.json` 三个追忆均为卓越 40 级，随机词缀档位由 T0 调整为 T1（卓越上限）；`BenchmarkETests.TemplateUsesSavedStacksAndAdditiveDamage` 秒伤按新档位更新为 `2598879975.53`（5 层亢奋）/ `2299893783.66`（0 层），`GenericIncreasePercent 829.5` 与寒冷加成 `226` 不变；同步更新受影响的既有追忆 / 特性 / 暴击 / 计算测试，新增 `MemoryAffixTierSelectionTests` 4 项（稀有度上限与可选下标、装配与调档钳制、切换稀有度钳制并保留 Ratio、导入钳制与警告）。`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1823 项**测试通过。
- **范围确认（用户口径）**：T 阶只适用于追忆的固有词缀与随机词缀；**神格石板没有 T 阶**（数据中每条词条只有一条固定数值），异度棱镜随机词缀也不做 T 阶选择，本次未改动神格 / 棱镜相关代码。


## 60. 2027-01-02 追忆固有与随机词缀互不影响（随机可选与固有相同的词条）

- **规则（用户口径）**：追忆的固有词条选择后，随机词条也可以选择相同的词条 —— 互斥范围缩小为同一词条位类别内部：**2 条固有之间**不可出现同名 / 同属性键词缀，**2 条随机之间**不可出现同名 / 同属性键词缀；**固有与随机之间互不影响**，可各自选择相同类型词缀（如固有 1「技能范围」+ 随机 1「技能范围」允许）；基础词条（1 条）仍不参与互斥。
- **Core**：`MemoryState.FindAffixOccupiedSlotLabel` 只扫描与入参 `slot` 同类的槽位数组（Inherent 只查 `_inherent`、Random 只查 `_random`），`IsAffixSelectedElsewhere` 同步；`SetInherent` / `SetRandom` 冲突异常文案改为「追忆的 2 条固有词缀不可出现两条相同类型词缀…」/「追忆的 2 条随机词缀不可出现两条相同类型词缀…」；`BuildDataTransfer.ApplyMemoryArray` 导入检查沿用该方法，仅跳过同类别重复项，固有 + 随机同类型组合原样保留。
- **App**：选择器标题改为「选择词缀 · {追忆名} · {槽位}（固有之间 / 随机之间不重复同类词缀，固有与随机可相同）」；候选占用徽标 / 禁用（`MemoryPickerCandidateViewModel.OccupiedSlotLabel` / `IsDuplicateBlocked`）仅在同类其他槽位占用时出现，固有与随机不再互相禁用。
- **测试**：`MemoryTests` 重写 `InherentAndRandomAffixes_ExcludeSameTypeWithinCategory_ButAllowSameAcrossCategories`（随机之间互斥、固有之间互斥、固有与随机双向可选相同词条、清空后可重选、基础词条不参与），保留 `BuildDataTransfer_Import_DropsDuplicateMemoryAffixTypes`，新增 `BuildDataTransfer_Import_KeepsInherentAndRandomOfSameType`。`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1824 项**测试通过。


## 61. 2027-01-02 装备页自动装备 / 查看明细 + 神格页查看明细

- **装备新增自动装备（用户口径）**：新增装备时如果装备对应的位置为空，则直接装备上。Core 新增 `EquipmentLoadout.EquipAutoIfSlotEmpty(instanceId)`：按槽位顺序找第一个可兼容的空槽位装备（单手武器可补入空的武器2；戒指可放空的戒指槽）；对应槽位都已占用返回 `false` 且不替换已有装备；双手武器因占武器1并会顶掉武器2，只要武器槽任一有装备即视为已占用不自动装；仍跳过被渴瘾唯一规则禁止的槽位。App 在 `EquipmentViewModel.TrySaveEditorDraft`（新打造 / 新渴瘾草稿保存入库）与 `AddLegendaryToLibrary`（新增传奇入库）后调用，状态栏相应显示「已保存并自动装备」/「对应部位已有装备，未替换」；导入配置不触发自动装备。
- **装备页「已装备 · 查看明细」**：左侧「已装备」标题右侧新增按钮（`OpenEquippedDetailCommand`），弹窗 `IsEquippedDetailOpen` 以紧凑布局列出当前已装备的全部装备词缀（槽位徽标 + 品质色装备名 + 副标题 + 词缀行：词缀位标签 / T 阶徽标 / 文本，空位不列出，无词缀显示「（无词缀）」），顶部显示「已装备 N 件 · 词缀 M 条」。Core 新增 `BuildAffixListBuilder.BuildEquippedEquipmentGroups(EquipmentLoadout)` 复用装备分组构建（固有 / 基础 / 前缀 / 后缀 / 传奇固定词缀 / 高塔序列 / 调香 / 缝合传奇与档位徽标），App 映射为 `EquipmentDetailGroupViewModel` / `EquipmentDetailLineViewModel`。
- **神格页「新神的造像 · 查看明细」**：棋盘标题「新神的造像」右侧新增按钮（`OpenEquippedDetailCommand`），弹窗 `IsEquippedDetailOpen` 以紧凑布局列出全部已装备神格石板词缀（复用 `AffixSummaryGroups` 数据构建全部石板分组 `EquippedDetailGroups`，不受右侧「已装备词条」分类筛选影响；含复制词条、生效状态与上限徽标），顶部显示「已装备 N 块石板 · 词缀 M 条」；`RefreshAffixSummary` 同时刷新弹窗数据（全部分组 + 分类筛选切片），紧凑模板 `DivAffixCompactLineTemplate`（字号 9 ~ 11、行距收紧）。
- **验证**：新增测试 `EquipmentLoadoutTests.EquipAutoIfSlotEmpty_EquipsOnlyIntoEmptyCompatibleSlot_WithoutReplacing`、`BuildAffixListTests.BuildEquippedEquipmentGroups_MatchesEquippedAffixList_AndSkipsLibraryOnlyItems`；`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1835 项**测试通过。


## 62. 2027-01-02 神格图片扣图（去掉底部白色与阴影）并位置对齐

- **需求（用户口径）**：神格图片扣一下图，把图片底部白色和阴影去掉，然后位置对齐。
- **原因**：tlidb 神格石板 / 冥王图标（112×160）在彩色主体外带暗色半透明投影阴影（纯黑系，alpha 峰值约 0.5~0.7），位于每格底部与右侧 3~6px、格子缝隙以及 O 形中空孔洞内；此前 `TryContentBounds` 以 `alpha > 16` 求包围盒把阴影算入内容（如 L1 包围盒 96×67，实心彩色 93×61），按占用外接框铺满时彩色偏左上、底部 / 右侧露出阴影和卡片亮色渐变底（白条），错位明显。
- **Core 无改动**，全部在 `src/TorchlightBuild.App/Services/AssetImages.cs`：
  - 新增 `PrepareContent(key, source)`：解码 BGRA → `ClearOutsideHalo` → `TryContentBounds`（alpha > 16）→ 缓存 `ContentImage { Full（清理后整画布位图）, Pixels, Width, Height, Bounds }`（`ContentImageCache`，按 `folder/fileName` 缓存，棋盘的 content / 审判切块共用）。
  - `ClearOutsideHalo`：① 全局清除暗色半透明投影阴影 —— `a < 200 && max(R,G,B) <= 64` 置 `alpha = 0`（覆盖底部 / 右侧阴影带、格子缝隙与 O 形孔洞内阴影；`alpha ≥ 200` 的实心图案与 `max > 64` 的彩色半透明边缘不受影响）；② 从图片四边向内洪水清除全透明噪点（`alpha <= 16`）与半透明灰白残边（`a < 200 && min(R,G,B) >= 170 && max-min <= 40`）。
  - `DivinitySlateIcon` / `DivinityIcon` 改为返回清理后的完整 112×160 原画布位图（形状卡片、选中信息、明细弹窗等所有展示位一并去阴影）；`LoadContent` 用清理后的 `Bounds` 裁 `CroppedBitmap`（棋盘铺满用）；`DivinityJudgmentTileIcons` 基于清理后的像素切 3 个方块。
  - 裁出的彩色内容尺寸：L1 93×62、T1 91×61、Z1 61×94、O1 78×78、审判 102×98、侵染 37×120；铺满几何（`BuildBoardIcons`：占用外接框内缩 2.5 缝隙 + 1.2 边框 + 3px 品质色条）保持不变。
- **验证**：临时 WPF 脚本 `tools/.cache/div_render`（未入库）—— 43 张石板 + 3 张冥王图标处理后 `darkHalo=0 / lightHalo=0`，contact sheet 检查各形状干净无白边/阴影；棋盘几何与真实 `DivinitySlatesView` 渲染 11 组用例（狩猎 L1/T1/Z1/O1/L1_r1、传奇神之谱系 3×3 / 众星归所 4×4 / 寰空神隙 1×6、冥王审判三块 / 侵染 1×3 / 放逐斜三格）占用格内部覆盖率 94%~100%、未占用格溢出 0%。`dotnet build TorchlightBuild.sln` 0 警告 0 错误；全量 1835 项测试通过。


## 63. 2027-01-02 华贵 / 崇高专属辅助 Lv.1~5 与配置弹窗（等级 / T 阶 / roll 值）

- **规则（用户口径）**：华贵 / 崇高专属辅助（313 个）等级只有 Lv.1 ~ Lv.5，每级使被辅助技能额外 +4% 伤害（Lv.5 = +20%），选择后默认 Lv.5；选择专属辅助后先弹出配置弹窗（参考装备选词缀）：选等级、T 阶（Tier 0 ~ 2，默认 Tier 0 最好档）与 roll 值（Tier 文本括号区间，默认满值上限）；已装配的专属辅助卡片名称下不再显示等级 / T 阶下拉，改为「编辑」按钮，点击以当前配置重新打开同一弹窗。
- **Core 等级规则**：`SkillRules` 新增 `SpecialSupportMinLevel = 1` / `SpecialSupportMaxLevel = 5` / `SpecialSupportDefaultLevel = 5` / `SpecialSupportExtraDamagePerLevel = 4`；`Skill.MaxLevel` 对专属辅助恒为 5；`Skill.TextAt` 对专属辅助走 `SpecialSupportTextAt`，把「被辅助技能（召唤的召唤物）额外 +N% 伤害」行改写为 `Lv × 4%`（Lv.5 = +20%，与原满级文本一致；无该行的「寒冰传送：履冰（崇高）」保持原文）；`SkillLevelBonus.Resolve` 对专属辅助有效等级上限 5。
- **roll 值**：新增 `Core/Skills/SkillTierRoll.cs` —— `ExtractRanges(text)` 提取括注区间（支持负数与小数，lo > hi 自动交换）、`Materialize(text, ratios)` 按 [0, 1] 线性插值替换为具体数值（缺省 / 超界按 1 满值，未传入区间保持原文）、`RollValues(range)` 与装备词缀一致（整数区间跨度 ≤ 100 列全部整数，否则 10 等分取点，固定值返回空）、`FormatNumber`（整数不带小数点，其余最多 3 位小数）；`Skill.TierTextAt(tier, rollRatios?)` / `EffectTextAt(level, tier, rollRatios?)` 透传；`EffectiveSupport` 新增 `RollRatios`；`EffectiveSupportResolver`（`supportRolls`）/ `SupportDamageResolver` / `ManaSealCalculator`（`PassiveSkillReservationInput.SupportRolls`）/ `CalculatorComputation`（`CalculatorComputationInput.SupportRolls`）/ `CalculatorViewModel` 全链路透传。
- **装配与存档**：`SkillLoadout` 新增 `_activeSupportRolls` / `_passiveSupportRolls`、`GetSupportRolls` / `SetSupportRolls`（钳到 [0, 1]，NaN 按 1，空列表 = 满值，空槽抛异常）、`DefaultLevelFor(skill)`（专属辅助默认 5，其余 20）；`SetSupport` / `SetSupportTier` / 清理槽位时 roll 复位（换档位重新按满值）；`BuildDataTransfer.SkillSupportSnapshot` 新增 `Rolls`（导出 / 导入往返，旧快照缺省按满值）。
- **App 技能页**：`SkillViewModel` 新增 `SpecialSupportDialog` / `IsSpecialSupportDialogOpen`、`OnEditSpecialSupport`、`OpenSpecialSupportDialog` / `ConfirmSpecialSupportDialog` / `CloseSpecialSupportDialog`；`OnPickerItemSelected` 选中专属辅助时先关闭选择弹窗并打开配置弹窗（默认 Lv.5 / Tier 0 / 满值 roll），确认后才写入 Loadout 与节点（取消不改槽位）；`SyncRowSupportsFromLoadout` / `ReloadFromState` 同步 roll 并关闭弹窗；`SkillNodeViewModel` 新增 `IsSpecialSupport` / `ShowStandardSelectors` / `ShowSpecialEditor` / `EditSupportCommand` / `EditButtonToolTip` / `SupportRolls` / `SetSupportRollsSilent`，`SkillTooltipViewModel.Create` 支持 roll 比例并为专属辅助追加 Lv.1~5 脚注；新建 `SpecialSupportDialogViewModel`（`SpecialSupportTierOptionViewModel` / `SpecialSupportRollOptionViewModel` / `SpecialSupportRollFieldViewModel` / `SpecialSupportConfig`：等级下拉 Lv.1~5、T 阶下拉直接列出各档完整效果文本、roll 逐区间下拉默认满值、切换 T 阶复位满值、效果预览实时折算）；`SkillView.xaml` 的 `SkillNodeTemplate` 普通辅助仍为等级下拉，专属辅助显示「编辑」按钮（金色小按钮），新增配置弹窗（深底金边，T 阶 / roll 下拉参考 `EquipmentView.xaml` 的 `EquipTierComboBoxStyle` / `EquipRollComboBoxStyle` 样式）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SpecialSupportLevelRollTests.cs` 7 项（Lv.1~5 × 4% 与越界夹取 + 全量 313 专属辅助上限 5 + 召唤物与无增伤行例外、Tier 区间提取 / 折算 / 未传比例原文、多区间负数与小数、`RollValues` 口径、Loadout 默认 Lv.5 / 等级夹取 / roll 钳制 / 换档复位 / 空槽异常、存档往返与旧快照、计算链路 Lv.1 roll 下限 1.04 × 1.75 与 Lv.5 满值 1.2 × 1.85）；`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1842 项**测试通过。

## 64. 2027-01-02 选择辅助技能：第 3 / 5 槽专属辅助置顶 + 取消华贵 / 崇高搜索标签

- **用户口径**：选择辅助技能时若目标是第 3 / 第 5 个辅助技能槽，默认把对应的华贵（第 3 槽）/ 崇高（第 5 槽）专属辅助排在最前；搜索条件中的「华贵」「崇高」标签取消。
- **Core**：
  - `SkillSupportRules.OrderCandidatesForSlot(candidates, slotIndex)`：`slotIndex == MagnificentSupportSlotIndex(2)` 时 `OrderByDescending(IsMagnificentSupport)`，`slotIndex == NobleSupportSlotIndex(4)` 时 `OrderByDescending(IsNobleSupport)`（LINQ 稳定排序，其余候选保持原顺序），其它槽位原样返回。
  - `SkillSearch.NativeTagCounts`：删除固定插入的「华贵 / 崇高」派生标签（`AddTypeTag` 一并移除），标签栏只统计技能原生标签；`SkillSearch.Matches` 仍保留这两个标签值的判定（兼容旧调用 / 测试），界面已无入口。
- **App**：`SkillViewModel.OpenPicker` 在辅助候选经 `CanSupport` 过滤后调用 `SkillSupportRules.OrderCandidatesForSlot(…, targetNode!.Column)`，之后再按搜索词 / 已选标签过滤（过滤保持顺序，专属辅助始终在候选最前）。
- **测试**：`SkillSearchTests.NativeTagCounts_ExcludeKindTags_AndSortByFrequency` 更新为断言辅助标签不含华贵 / 崇高且按数量降序；新增 `SupportCandidateOrder_PutMagnificentFirstInSlot3_AndNobleFirstInSlot5`（第 3 槽华贵置顶、第 5 槽崇高置顶、其余相对顺序不变、普通槽位与主动技能原序）；离屏冒烟（`tools/.cache/special_smoke`，未入库）追加两条断言（第 3 槽首项为华贵、第 5 槽首项为崇高、标签栏无华贵 / 崇高）。`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1843 项**测试通过。

## 65. 2027-01-02 英雄特性配置统一移至「计算」页（参考药香师面板）

- **用户口径**：配置页的「英雄独立变量」配置整体移到「计算」页，风格参考计算页现有「药香师」菜单卡片；后续英雄特性配置统一登记到计算页该卡片。
- **新增 `HeroTraitConfigViewModel`（App）**：承接原 `ConfigViewModel` 中的全部英雄变量逻辑——可见性（`HasTraitActive` / `ShowDivineGiftVariables` / `ShowHeatVariables` / `ShowDivineRealmVariables` / `ShowBlasphemerVariables` / `ShowHighSongVariables` / `HasHeroVariables` / `ShowNoHeroVariables` / `HeroVariablesTitle`（改为「英雄特性配置 · {英雄名}」）/ `NoHeroVariablesHint`）、属性（`EnableDivineGift` / `DivineGiftStacksText` / `DivineGiftCapText` / `DivineGiftSummaryText`、`EnableManualHeat` / `ManualHeatStacksText` / `ManualHeatSummaryText`、`IsInsideDivineRealm`、`IsHighSongStance`、`EnemyMissingLifePercentText`）、神赐默认层数取聚能祝福上限（`RefreshCaps` 计算 `BlessingSegmentEvaluator.ComputeCaps` + `HeroTraitEffectBuilder.AdjustBlessingCaps` 的聚能上限，随上限自动跟随 / 超限收敛）、`FormatInputTexts` 失焦回填、`Memories / HeroTraits / Equipment / Talents / Skills` 变更时刷新上限与可见性、`ConfigurationPropertyName` 变更时同步文本与勾选（BD 导入 / 外部修改）。
- **`ConfigViewModel` 精简**：删除已迁移的英雄变量区、神赐区、`IsInsideDivineRealm / IsHighSongStance / EnemyMissingLifePercentText` 及对应字段（`_divineStacksText` / `_manualHeatStacksText` / `_enemyMissingLifePercentText` / `_divineAuto`）、`SetDivineGiftStacks`、`NotifyHeroVariablesChanged`；祝福上限 / 幸运锁定 / 其余配置项逻辑不变。`ConfigView.xaml` 移除「英雄独立变量」卡片（条件区注释改为「已统一移至计算页」）。
- **`CalculatorViewModel`**：新增 `HeroTraitConfig` 属性（构造创建、`Dispose` 时释放）；状态变更已走既有 `OnStateChanged`（`ConfigurationPropertyName` / `HeroTraits` 等）触发去抖后台重算。
- **`CalculatorView.xaml`**：右栏顶部新增「英雄特性配置」卡片（`CardStyle` + `PanelInset` 子块，样式与「药香师」卡一致；`Visibility` 绑定 `HeroTraitConfig.HasHeroVariables`，无变量英雄隐藏），子块顺序：神赐 → 手动热量 → 在神域范围内 → 目标已损生命 → 高歌状态；新增 `CalcHeroNumberBoxStyle`（原 `ConfigNumberBoxStyle`）与 `CalculatorView.xaml.cs` 的 `OnHeroConfigInputLostFocus` / `OnHeroConfigRowClick`（点击行切换勾选）。
- **验证**：离屏 WPF 冒烟（`tools/.cache/hero_cfg_smoke`，未入库）通过——默认无变量且神赐消耗默认 4；月1 神赐开关 / 层数写入与超限夹取 / 失焦回填；枪3 手动热量开关与 0~200 夹取；众神之化身神域开关；渎神目标已损生命 0~99 夹取与失焦回填；赛琳娜高歌开关；`ConfigViewModel` 不再含英雄变量属性且 `ConfigView` 可正常布局。`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1843 项**测试通过。

## 66. 2027-01-02 导出 Excel 不再输出契灵「不生效」词条

- **原因**：`EffectiveAffixExporter.AppendPactSpiritIneffective` 误把非当前契灵等级的外环历史档位差异行与已被命运替换的内/中环原节点补充为「不生效」行；实际契灵不存在未生效词条（节点被命运替换后原效果不存在，外环只按当前等级取一组生效属性）。
- **修复**：移除 `AppendPactSpiritIneffective` 及其调用，契灵仅通过 `BuildAffixList.BuildPactSpiritGroups` 导出当前生效外环属性与未被替换的契约盘节点；「宿命」页签逻辑不变（未激活双生命运仍标不生效）。
- **同步**：更新 `EffectiveAffixExporter` 注释与统计说明、`CalculatorView.xaml` 导出按钮 ToolTip、`EffectiveAffixExportTests` 断言（契灵无不生效行、不导出被替换节点与非当前等级外环）；`docs/agents/mechanics.md` 新增第 96 节。

## 67. 2027-01-02 合并 feat/burst-spell-on-latest 与 0.1.0相关改动

- **合并 `origin/feat/burst-spell-on-latest`（abd652e）**：带入生命回复改动——`GameConstants.DefaultLostLifePercent = 50` / `LostLifePoolRatio = 0.50` / `ShieldLostPoolRatio = 0.80`、`BuildState.LostLifePercent`（0~100）→ 配置页「角色状态 · 已损失生命」输入框（`ConfigViewModel.LostLifePercentText`）→ `CalculatorComputationInput.LostLifePercent` → `RecoveryCalculator`；先古憎恶归入生命返还间隔子类、生命通道改为最终返还量翻倍；同时带入契灵导出修复（`EffectiveAffixExporter` 移除 `AppendPactSpiritIneffective`、`CalculatorView` 导出 Tooltip、`EffectiveAffixExportTests` 断言，文档由 f4d74d0 补齐第 66 节 / mechanics 第 96 节）。冲突解决：`CalculatorComputationInput` 同时保留 `SupportRolls` 与 `LostLifePercent` 两个参数；`CalculatorViewModel` 同时传 `SupportRolls: supportRolls` 与 `LostLifePercent: _state.LostLifePercent`；`ConfigViewModel` 保留 `LostLifePercentText`（字段 / 构造 / 属性 / `FormatInputTexts` / `OnStateChanged`）但不恢复已迁移到 `HeroTraitConfigViewModel` 的 `IsInsideDivineRealm` / `IsHighSongStance` / `EnemyMissingLifePercentText`；`docs/当前进度.md` 双方条目并存。
- **合并 `origin/0.1.0相关改动`（6230a7c）**：带入追忆复苏规则——`MemoryRules.BaseAttributeBonusRarities` 改为 Rare / Excellent（至臻不适用）、`MemoryState.CanHaveBaseAttributeBonus` 增加 `RevivalAffix is not null` 门禁、`SetBaseAttributeBonus20(true)` 无复苏词缀 / 至臻时抛异常、清除或转移复苏词缀 / 切稀有度时自动清除、`MemoryLoadout.RebuildBaseTraitMemory` 不复制该加成、`BuildDataTransfer.ApplyMemorySlot` 先应用复苏词缀再校验应用并写警告；`MemoryEditorViewModel` 改绑 `memory.CanHaveBaseAttributeBonus` 与新版提示；`MemoryPickerCandidateViewModel` 新增稀有度参数，基础词条按 `definition.TierIndexForRarity(rarity)` 显示对应档位数值与稀有度徽标。
- **冲突融合口径**：
  - `MemoryState`：注释融合为「T 阶按稀有度上限钳制 + 切换到至臻（不可获得 20% 基础属性加成）时自动清除」。
  - `MemoryViewModels.MemoryPickerCandidateViewModel`（两套规则并存）：参数保留 `MemoryRarity rarity = MemoryRarity.Pinnacle`；`DefaultTierIndex` 基础词条取 `definition.TierIndexForRarity(rarity)`（按稀有度显示基础数值）、固有 / 随机取 `definition.FirstAllowedTierIndexForRarity(rarity)`（保留稀有度 T 阶上限：稀有最高 T2 / 卓越最高 T1 / 至臻最高 T0）；`Badge` 基础显示 `rarity.DisplayName()`、其它显示 `"T" + TierAt(DefaultTierIndex).Label`；`PickerTitle` 融合为：基础词条提示「按当前{稀有度} · {等级} 级显示对应档位数值」，固有 / 随机提示「固有之间 / 随机之间不重复同类词缀，固有与随机可相同；按稀有度上限显示最高 T 阶」。
  - 文档：`docs/agents/core-rules.md` 8.7 取 HEAD 的「作用范围与上限」行（词缀库只读 + `MemoryRevivalCalculator` 参与计算）+ 0.1.0 的「角色页独立可选栏」行（基础+ 仅带复苏词缀的稀有 / 卓越可获得）；`docs/agents/mechanics.md` 保留第 95 节（专属辅助 Lv.1~5）与第 96 节（契灵导出修复），0.1.0 的 95 节（追忆复苏 +20% 作用范围与稀有度）重编为第 97 节；`docs/功能现状.md` 取 HEAD 新版内容并把 20% 加成措辞改为「仅带追忆复苏词缀的稀有 / 卓越英雄追忆可获得，至臻不适用」，配置项行补「已损失生命百分比（0 ~ 100，默认 50）」。
- **测试口径修正**：`MemoryOptionalSlotsTests.BaseAttributeBonus20_DirectlyScalesBaseAffixDisplayAndCalculation` 的随机词条基准值由 `randomAffix.ValueAt(0, …)` 改为按实际钳制档位 `origin.RandomAffixes[0]!.TierIndex` 取值（新规则下卓越随机词条最高 T1，值为 32 而非 T0 的 45）。
- **验证**：`dotnet build TorchlightBuild.sln` 0 警告 0 错误；`dotnet test` 全量 **1846 项**通过；fetch 后 `origin/main`（a415b9d）已是祖先，推送前无需再合并。

## 68. 2027-01-02 计算页菜单默认仅展开「核心」

- **用户口径**：计算页左侧「计算」层级树中的各菜单，除「核心」外其余菜单默认收起。
- **实现**：`CalculatorStatGroupViewModel._isExpanded` 默认值由 `true` 改为 `false`；`CalculatorViewModel` 构造时 `_coreGroup` 显式 `IsExpanded = true`（唯一默认展开的普通菜单），`_buffGroup`（增益模式仅显示该菜单）同样显式 `IsExpanded = true`，避免增益模式下页面无可视内容。分组实例复用不变（切技能 / 切模式时展开状态仍然保留；首次进入时只有核心展开）。
- **验证**：离屏冒烟（`tools/.cache/menu_smoke`，未入库）确认 22 个普通分组中只有「核心」为展开、其余均为收起；`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 1846 项测试通过。

## 69. 2027-01-02 神格棋盘石板格子透明化（去掉白色底卡 / 白条 / 浅灰描边）

- **用户口径**：神格石板的白色部分应为透明（类似 PNG 透明图），透出棋盘深色底。
- **原因**：棋盘上已放置石板的格子此前按 tlidb 物品卡样式绘制了灰 / 橙 / 紫渐变底卡、底部 3px 品质色条（非传奇为纯白 `#FFFFFF`）与浅灰描边（`#C9CDD6`）；上层石板图标按占用外接框铺满但图标自身格子之间有透明缝隙，这些缝隙与边缘透出下方白色色条 / 浅灰描边 / 灰色渐变，棋盘上出现白色网格线与白边。
- **改动（`DivinitySlatesViewModel.RefreshBoardCells`）**：已放置石板的格子 `Background = Brushes.Transparent`、`BorderBrush = 选中 ? SelectedBorder : Brushes.Transparent`、底部色条 `Brushes.Transparent` 且 `ShowsBottomBar = false`（保留逐侧边框厚度 / 外边距 / 圆角与 `CardCellMetrics` 几何以保证图标铺满位置不变，保留悬停金边与选中金边 `#FFE0A0`）。
- **图标铺满**：去掉底部品质色条预留的 3px（删除 `SlateCardBarHeight`），`BuildBoardIcons` / `BuildJudgmentBoardIcons` 的高度恢复为整格：`rowSpan * 88 − 2 × (2.5 + 1.2)`、审判单块 `tileSize`，透明缝隙与边缘直接透出棋盘深色底。
- **验证**：离屏渲染 `tools/.cache/div_render`（`ui` 模式，未入库）重出 11 组棋盘截图（L1 / T1 / Z1 / O1 / L1_r1 / 传奇 7 种 / 冥王三块），白色网格线与白边全部消失、石板彩色部分仍与占用格对齐；`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 1846 项测试通过。

## 71. 2027-01-02 未实现技能库：纯描述文本词条移至「无需实现」

- **用户口径**：「辅助激发技能。」「辅助位移技能。」「辅助被动技能。」「辅助光环技能。」等纯描述文本词条不产生数值、不属于待实现机制，移至无需实现；并列出其他类似的「辅助XX技能」词条一并列入。
- **修改**：`tools/gen_unimplemented_skills_md.py` 新增纯描述文本行识别与剔除逻辑（`is_pure_description_line` / `strip_pure_description_segments`，覆盖 `辅助…技能。`、`无法辅助…`、`该技能只能安装在…`、`被辅助技能无法…` 等兼容 / 槽位限制说明）；重生成 `docs/未实现技能库.MD`：普通辅助技能「已实现效果」列剔除纯描述文本行，文末新增「无需实现：纯描述文本词条」节按词条原文归并列出出现技能数与技能 ID；判定口径第 5 条同步说明。`docs/agents/mechanics.md` 新增第 98 节。

## 70. 2027-01-02 计算页技能模式：纠缠 / 迸发可选门槛

- **用户口径**：法术技能模式中，「纠缠」只有选中技能已装备「法术纠缠」辅助技能时才允许选择，或者英雄特性为「最终之人」；「迸发」只有玩家法术迸发层数上限不为 0 时才允许选择。
- **Core（`SkillModeRules.AllowedSpellModes(skill, hasSpellTangleSupport, isUltimateOne, isCoreActiveSkill, spellBurstCapStacks)`）**：非法术主动技能两项均不可选；最终之人非核心技能（主动第 1 行以外的主动 / 被动）两项均不可选（沿用基础特性「非核心技能无法纠缠化或者激活法术迸发」）；其余情况纠缠 = `isUltimateOne || hasSpellTangleSupport`、迸发 = `spellBurstCapStacks > 0`（0 层基础 0，仅由「法术迸发上限」词缀获得）。
- **Core 计算回落（`CalculatorComputation.Compute`）**：`SpellBurstCalculator.Resolve` 提前到技能模式判定之前；有效辅助（`resolvedSupportLevels`，含辅助槽与词缀授予）是否含 `Spell_Tangle` 判定 `hasSpellTangleSupport`；传入的 `SpellSkillMode.Tangle` / `Burst` 不满足门槛时回落为 `Normal`（普通模式，不再计入纠缠 / 迸发词缀与附身数量增伤）。
- **App（`CalculatorViewModel` / `SkillModeOption`）**：`SkillModeOption.Build(projectile, magus, combo, breakSkill, spell, allowTangle, allowBurst)` 新增法术选项过滤——`BuildSpellOptions` 恒含「普通」，仅允许时追加「纠缠」「迸发」，多维度组合随之过滤（如无迸发层数上限时不再出现「所有投射物 · 迸发」）；`ApplySkillModeKind(option)` 每次刷新按 `HeroTraitSnapshot.Capture(_state)?.IsTheUltimateOne`、选中技能辅助槽是否装备 `Spell_Tangle`（`HasSpellTangleSupportEquipped`）与最近一次计算的 `_lastSpellBurstCapStacks`（取 `StatResults[SpellBurstCapStacks].ResultValue`）重建选项；当前模式失效时优先保留其他维度（投射物 / 魔灵 / 连携 / 破击）并回落法术「普通」，否则取首项。`ApplyComputationResult` 每次结果应用后都收敛选项；若当前法术模式因条件不再满足被回退（卸下法术纠缠 / 切换英雄 / 迸发层数上限归零），立即更新菜单显隐并按新模式补算一次。`CalculatorView.xaml` 技能模式 ToolTip 同步门槛说明。
- **测试与验证**：`SkillModeTests` 新增 `SpellModeRules_AllowedSpellModes_TangleNeedsSupportOrUltimateOne_BurstNeedsNonZeroCap`、`SpellMode_Tangle_RequiresSpellTangleSupportOrUltimateOne`、`SpellMode_Burst_RequiresNonZeroSpellBurstCapStacks`，并更新纠缠模式既有用例（装备 `Spell_Tangle` 后与同样装备该辅助的普通模式对比）；`UltimateOneTraitTests` 新增 `CoreSkill_CanUseTangleAndBurstModes_WithoutSpellTangleSupport`；离屏冒烟（`tools/.cache/mode_smoke`，未入库）验证模板（核心 Chromatic_Shot + 法术纠缠、无迸发上限）仅出现纠缠选项、卸下辅助后回退「所有投射物 · 普通」并补算、最终之人核心技能无辅助可选纠缠、迸发层数上限为 2 时出现迸发选项；`dotnet build TorchlightBuild.sln` 0 警告 0 错误，全量 **1850 项**测试通过。

## 72. 2027-01-02 合并 origin/0.1.0相关改动（药香师药材三选一 + 英雄追忆同类别互斥）

- **先提交本地累积改动**（`59a16b7`）：计算页菜单默认仅展开核心、神格棋盘石板透明化、技能模式纠缠 / 迸发门槛、未实现技能库纯描述词条整理（文档与脚本）。
- **合并来源**：`origin/0.1.0相关改动` 领先 main 的 2 个提交——`0659576` 角色页特性图标上方新增药香师药材三选一配置并与计算页联动（`CharacterView.xaml` / `CharacterViewModel.cs`，共用 `BuildState.SageTraits`，自动合并无冲突）；`3362f7a` 英雄追忆词缀互斥改为同类别内不重复、固有与随机可出现同一条词缀。
- **冲突解决**：
  - 追忆互斥（`MemoryState.cs` / `MemoryViewModels.cs` / `MemoryTests.cs` / `BuildDataTransfer.cs` / `docs/agents/core-rules.md`）：main 此前已实现同类别互斥语义（并含稀有度 T 阶上限等 `ClampTierIndex` / `ClampTieredAffixes` 逻辑），全部取 HEAD；仅把 `MemoryState` 类注释口径改为「固有之间 / 随机之间互斥，固有与随机允许同一条」。
  - `docs/agents/mechanics.md`：8.3 / 第 43 节取 HEAD（保留稀有度 T 阶上限行）；追加 0.1.0 的「药香师药材三选一配置」「英雄追忆同类别互斥修正」两节，统一重编号为第 100 / 101 节（原重复编号的「未实现技能库」改第 98 节、「技能模式门槛」改第 99 节，并同步 `AGENTS.md` 第 71 节引用）。
- **验证**：`dotnet build TorchlightBuild.sln` 0 警告 0 错误；`dotnet test` 全量 **1850 项**通过。

## 73. 2027-01-02 熔火贯注：火石（华贵）机制实现

- **用户口径**：携带「熔火贯注：火石（华贵）」（`Flame_Focus_Flint_Magnificent`）后，被动「熔火贯注」（含精密版）视为持续技能；技能描述改用 tlidb 熔火打击（Melting_Strike）原文，基础持续火焰伤害 498。
- **Core**：新增 `src/TorchlightBuild.Core/Skills/FlameFocusFlintSkill.cs`（`BaseDotFireDamage = 498` / `MeltingStrikeDescription` / `IsFlameFocusPassive` / `RowHasFlintSupport` / `TryBuildForPassiveRow` / `BuildDerivedSkill` / `IsDerivedSkill`）：派生视图保留原 id、名称、`Passive` 与标签，追加「击中 / 持续 / 持续伤害」标签并替换描述；`SkillCalcModeRules.AllowedModesById` 对派生技能返回仅 `[Dot]`（默认持续）；`DotDamageCalculator.Calculate` 对派生技能放宽 `SkillDotRegex` 行的「敌人」排除词使 498 计入火焰持续点伤。
- **App**：`CalculatorViewModel` 被动循环在「熔火贯注 / 精密熔火贯注」所在行装备火石时追加派生选项（`CalculatorSkillOptionViewModel.DerivedSkill` / `IsFlintDerived`，被动N号位 · 熔火打击）；`RunRefreshAsync` 用派生视图并照常读取该被动行辅助槽（火石基础 +20% 与 Tier 额外伤害进入额外伤害乘区）；`ResolveSkillForMode` / `ApplyModeRulesForSkill` 收敛模式为持续；`ApplyComputationResult` 选项比较纳入 `IsFlintDerived`。
- **测试与文档**：新增 `FlameFocusFlintTests` 6 项，全量 **1856 项**测试通过，Debug 构建 0 警告 0 错误；`docs/agents/mechanics.md` 第 102 节、`docs/功能现状.md`、`docs/当前进度.md`、`docs/未实现技能库.MD`（生成器新增 `MAGNIFICENT_SUPPORT_PARTIAL` 并重生成）。

## 74. 2027-01-02 核心天赋「博闻强识」：主动技能槽装备贯注技能

- **用户口径**：天赋点出「博闻强识」后，核心技能位可以带贯注技能；实现覆盖主动技能 5 行（含第 1 行核心技能位）。
- **解锁规则**：新增 `src/TorchlightBuild.Core/Talents/TalentUnlockRules.cs`（常量 + `IsFocusSkill` / `IsBroadKnowledgeSelected` / `AllowsFocusInActiveSlots` / `CanEquipInActiveSlot`），按天赋板 `Steel_Vanguard` + 核心天赋 `c-24-2` 双重校验（其他板同名核心不触发）。`talents.json` 中博闻强识描述修正为三段（`额外 +100% 贯注技能伤害` / `+50% 贯注技能魔力封印补偿` / `允许在主动技能槽位装备贯注技能`），`tools/fetch_tlidb_talent_trees.py` 补对应换行。
- **Core**：`SkillLoadout` 构造新增 `Func<bool>? focusInActiveSlotsUnlocked`（缺省恒未解锁），新增 `FocusInActiveSlotsUnlocked`；`SetSkill` 主动行解锁后放行 10 个带「贯注」标签的被动（其余被动 / 辅助仍抛异常），未解锁抛带「博闻强识」提示的 `ArgumentException`；新增 `RemoveFocusFromActiveSlotsIfLocked()`；`BuildState` 构造注入天赋实时判定，`NotifyTalentsChanged()` 先清理失锁的主动槽贯注（第 1 行按默认技能回填）再通知；`FlameFocusFlintSkill` 新增按 `isPassive` 区分的 `RowHasFlintSupport(loadout, isPassive, row)` / `TryBuildForRow(loadout, isPassive, row)`（旧 API 保留）；`BuildAffixList` 贯注分段解锁后追加扫描主动 5 行；`BuildDataTransfer` 天赋块移到技能块之前，已解锁时还原主动槽贯注并保留辅助 / 等级，未解锁时跳过并警告；`SkillCalcModeRules` 贯注被动仅允许「增益」（火石派生熔火打击仍仅「持续」）；`ManaSealCalculator` 的 `PassiveSkillReservationInput` 新增 `IsActiveSlot`（主动槽贯注不计被动行词缀授予辅助，照常结算 20% 封印与 +50% 贯注补偿）。
- **App**：`SkillViewModel` 弹窗对主动行追加贯注被动候选并显示提示，监听 `Talents` 解锁切换后 `ReloadFromState()`；`SkillSlotRowViewModel.SkillLevelOptions` 随当前主技能动态重建（主动行贯注被动上限 40）；`CalculatorViewModel` 主动行选项按「被动」显示贯注被动并追加火石派生选项，`RunRefreshAsync` 为主动行贯注被动追加 `PassiveSkillReservationInput(IsActiveSlot: true)`。
- **测试与文档**：新增 `TalentBroadKnowledgeTests` 10 项（全量 **1866 项**通过，Debug 构建 0 警告 0 错误），同步 `FlameFocusFlintTests` 模式断言；`docs/agents/mechanics.md` 第 103 节、`docs/功能现状.md`、`docs/当前进度.md`、`docs/词缀库/词缀实现状态.md` 第 1155 行断行。

## 75. 2027-01-02 计算页新增「贯注」菜单（5 行建模）

- **用户口径**：计算页增加新菜单「贯注」，仅在选择贯注技能时显示；行依次为「贯注速度（贯注速度合）」「额外贯注速度（额外贯注速度的乘积）」「额外贯注几率（凡夫的梦传奇项链按贯注速度转换，封顶 100%）」「每次贯注值（计算技能描述和贯注速度后显示）」「每秒触发次数（按技能描述建模；贯注值上限 100，超出上限的溢出值无效；熔火贯注每次贯注值 99 与 50 同为 2 次充能触发 1 次）」。
- **Core**：新增 `src/TorchlightBuild.Core/Calculation/FocusChannelCalculator.cs`（`FocusChannelCombatContext` / `FocusChannelResult` / `BuildRows` / `FocusModel.Resolve`）：复用 `SpiritSourceChannelCalculator.Calculate` 的 `ChannelSpeed` 行拆出普通合计 `FlatTotal` 与额外乘积 `ExtraFactor`；凡夫的梦 `51527941`「触发贯注技能时有 (30-40)% 几率额外触发一次；对贯注速度加成的 50% 作用于额外触发几率」按 `min(100, 基础几率 + 实际贯注速度净增益 × 转换比例)`（按超凡状态生效）；按 5 系贯注技能（锐利 / 侵蚀 / 寒冰 / 雷霆 / 熔火，含精密版）描述解析基础充能、内置间隔、每次消耗与火石改写；每次贯注值 = `min(100, 基础充能 × 有效贯注速度倍率)`（寒冰贯注充能倍率最多 +200% 即 ×3），充满 100 需 `ceil(100 ÷ 每次贯注值)` 次充能、末次溢出无效，平均有效 `100 ÷ 所需次数`；每秒触发次数 = `min(有效充能速率 ÷ 消耗, 1 ÷ 内置间隔, 触发动作频率) × (1 + 额外贯注几率 ÷ 100)`。
- **行与菜单**：`CalcAffixStatRow` 末尾追加 `FocusChannelSpeedSum` / `FocusExtraChannelSpeedFactor` / `FocusExtraTriggerChance` / `FocusChargePerGain` / `FocusTriggersPerSecond` 并加入 `IsSpecialStatRow`；`CalculatorMenuRules` 新增 `CalculatorMenu.Focus` 与 `CalculatorMenuContext.IsFocusSkill`（`TalentUnlockRules.IsFocusSkill` 判定），`VisibleMenus` 排在「核心」之后；`CalculatorComputation` 在选择贯注技能时按 `dps.FrequencyPerSecond` / 移动速度行 / 点燃几率行构造上下文并合并 5 行。
- **App**：`CalculatorViewModel` 新增 `_focusGroup`（5 行 `LinkedStat`，默认展开）并纳入 `_normalCalculationGroups`；增益模式下选择贯注技能时显示「贯注」+「增益」两菜单，选择非贯注技能仍仅「增益」。
- **验证**：新增 `FocusChannelCalculatorTests` 7 项（菜单显隐、速度合与额外乘积、凡夫的梦封顶 100%、99 vs 50 溢出等价、寒冰 +200% 封顶、其余三系建模、整链回填），全量 **1873 项**通过，Debug 构建 0 警告 0 错误；用桌面「贯注胚子.json」（凡夫的梦 + 精密熔火贯注 + 火石）实测 贯注速度合 +220.5% / 额外 ×1.4 / 额外几率 100% / 每次 67.31 点 / 每秒 1.44 次。
## 76. 2027-01-02 熔火贯注火焰持续秒伤 + 独辟蹊径魔力保留 + 被动贯注辅助候选

- **用户口径**：① 仅限熔火贯注（含精密版）：火焰持续秒伤 = 技能基础秒伤 492 × 每秒触发次数 × (1 + 额外贯注几率) × 技能效果持续时间；② 计算页魔力封印：核心天赋「独辟蹊径」生效时，带魔力保留的技能每有一个辅助技能，魔力保留 ×0.95（叠乘）；③ 技能页：贯注技能在被动栏时，辅助技能也可选择法术或攻击技能对应的辅助技能。
- **确认口径**：持续时间取计算页「技能效果持续时间」行净增益系数 (1 + N% ÷ 100)；「每秒触发次数」行已含 (1 + 额外贯注几率 ÷ 100)，故火焰秒伤按 492 × 每秒触发次数 × 持续时间系数 计算，避免额外贯注几率重复乘算；专属秒伤直接并入主秒伤与「持续伤害秒伤」行，不新增贯注菜单行；独辟蹊径辅助条数按「有效辅助」（技能页辅助 ∪ 词缀授予辅助，同名去重）计。
- **Core**：`FocusChannelCalculator` 新增 `FlameFocusBaseDotDps = 492`、`FocusChannelResult.IsFlameFocus` / `BaseTriggersPerSecond` 与 `CalculateFlameFocusDotDps(focus, skillEffectDurationNetPercent)`；`CalculatorComputationResult` 新增 `FlameFocusDotDps`，`CalculatorComputation` 在贯注分支把该值并入 `CalcAffixStatRow.ContinuousDps` 行与 `DotCalculationResult.ContinuousDps` / `Rows` 并附公式说明；`CoreTalentRules` 新增 `UniquePathCoreTalentName` / `UniquePathManaMultiplierText` / `UniquePathSupportManaMultiplier = 0.95`，`ManaSealCalculator.Calculate` 按 `effectiveSupports.Count` 对 `finalPct` 叠乘 `0.95^n` 并登记贡献；`SkillSupportRules.CanSupport` 对 `TalentUnlockRules.IsFocusSkill` 补齐主动伤害数值标签 `6000200`（主动）与 `6001060`（击中/伤害），使法术/攻击通用辅助满足 `SupportNeeds`，专属绑定与槽位限制照常生效。
- **App**：`CalculatorViewModel` 新增 `_flameFocusDotDps`，`ApplyDpsRow` 在主秒伤展示熔火贯注火焰持续秒伤（贯注被动通用击中 DPS 为 0 时直接显示，火石派生若另有击中 DPS 则相加），并在「持续伤害秒伤」tooltip 注明已并入。
- **验证**：新增 `UniquePathManaSealTests` 4 项、`FocusPassiveSupportTests` 10 项，扩充 `FocusChannelCalculatorTests` 2 项；全量 **1889 项**通过，Debug 构建 0 警告 0 错误；桌面「贯注胚子.json」实测 FocusTriggersPerSecond 0.6262、SkillEffectDuration +24%、FlameFocusDotDps 382.0321 已并入持续伤害秒伤 22,243.8405。



## 77. 2027-01-02 武器类别修正与法术技能无武器限制规则

- **用户口径**：「长杖、杖都是多余的武器类别，删除多余的，补充遗漏的手枪。检查工程中月之黎明是否含有『法术』标签，含有『法术』标签的技能，注释它们的武器类别限制，此为官方失误。并新增规则，法术技能永远都没有武器类别限制，再次出现直接判定为官方失误！」
- **核查**：`skills.json` 全库 41 条武器要求中，仅「月之黎明」（`Moons_Dawn`）同时带「法术」标签与武器类别限制（原 `限定法杖、长杖、手杖、魔杖、剑`）；装备库 `typeName` 共 19 种，不存在「长杖」「杖」类型，且「月之黎明」的 `tags` 含「法术」。
- **`WeaponRestrictionRules`**：`Expand` 删除 `"长杖" => { 武杖, 锡杖 }` 与 `"杖" => {...}`；`"枪" => { "手枪", "火枪" }`；`SkillWeaponRequirementResult` 新增 `IsOfficialError` / `OfficialErrorNote`；`Evaluate` 新增 `bool isSpellSkill = false`，当法术技能带武器要求时直接返回 `IsUsable = true` + `IsOfficialError = true` + `OfficialErrorNote = "官方失误：…"`，不归零伤害。
- **接线**：`Skill.IsSpellSkill => HasTag("法术")`；`CalculatorComputation` 传入 `isSpellSkill` 并把 `OfficialErrorNote` 附到核心「每次击中伤害」行计算口径提示；`CalcAffixStatRow` 与 `docs/agents/core-rules.md` 第 9 节同步。
- **数据注释**：`skills.json` 中「月之黎明」的 `"weaponRestriction"` 以 `//` 注释停用并注明官方失误（`SkillDatabase.JsonOptions.ReadCommentHandling = JsonCommentHandling.Skip` 支持）；重新抓取覆盖后由运行时硬规则兜底。
- **`AffixTags`**：删除 `LongStaff = "长杖"` 常量与 `EquipmentSlot` 注册；`docs/agents/core-rules.md` 标签表同步。
- **测试**：`WeaponRestrictionAndDualWieldTests` 更新泛称展开并新增 `Evaluate_GunRestriction_AllowsPistol`、`SpellSkill_WeaponRestriction_IsOfficialError_AndNeverBlocksDamage`、`SkillDatabase_NoSpellSkillHasWeaponRestriction`（全库数据守卫）。

## 78. 2027-01-02 连续攻击攻速口径修正 + 英雄特性输入框 + 怒影攻速行

- **用户口径**：「英雄特性上的输入框遮挡了数字」「连续攻击并不提供频率倍率，连续攻击只提供 20% 攻击速度提高，是普通的 inc 攻速」「左边既不是本体伤害又不是灵体伤害，也不是总伤，这到底是啥啊？」「愠怒之灵攻速依旧没计算。」
- **连续攻击攻速口径**：`MultistrikeCalculator.Evaluate` 的 `DamageMultiplier` 改为 `平均每轮攻击次数 × 平均计数伤害倍率`，移除 `(1 + 连续攻击攻速%)` 频率乘区；`MultistrikeResult.AttackSpeedPercent`（默认 20% + 词缀 / 技能自带连续攻击攻速）由 `CalculatorComputation` 传入 `AffixStatCalculator.Calculate(multistrikeAttackSpeedPercent)`，以普通提高（`StatAffixContributionKind.Percent`）注入「每秒攻击速度」行，与「攻击速度」「攻击与施法速度」同池加算并自动反映到「攻击速度加成」行；`CalculatorComputation` 的 `multistrikeHitFactor = multistrike.DamageMultiplier`、`multistrikeFrequencyFactor = 1.0`；UI 与公式提示同步删除「连续攻击频率倍率」表述。
- **输入框遮挡**：`CharacterView.xaml` 的 `LevelBoxStyle` 改为 `Height=28`、`Padding=4,0`、`VerticalContentAlignment=Center`，并移除怒气 / 已损生命 / 暴气已持续 / 最近4秒获得怒气输入框上的 `Height=26` 覆盖，根治「怒气」「角色等级」及怒影三个参数输入框数字下半截被 `ScrollViewer` 裁剪；`DivinitySlatesView` / `TalentView` / `AffixLibraryView` 矮搜索框同步将垂直内边距归零。
- **核心本体秒伤口径**：英雄独立算法启用时，核心原「基础每秒击中伤害」改名为「本体基础秒伤」，Tooltip 明确是未计入英雄特性专属倍率的本体基础 DPS（怒影右栏「怒影·玩家秒伤 = 本体基础秒伤 × 盛怒玩家增伤」「愠怒之灵秒伤 = 本体基础秒伤 × 灵体来源增伤 × 攻速系数 × 覆盖率」）。
- **愠怒之灵攻速行**：`SeethingSpiritCalculator.BuildRows` 补齐 `CalcAffixStatRow.SeethingSpiritAttackSpeed`（此前该行只在 `_seethingStats` 声明、从未填充，导致显示 `--`），使用已计算的 `SpiritAttackSpeed` 与 `speedContribs`，技能不可由灵体使用时显示 `--`。
- **测试与验证**：`MultistrikeTests` 更新综合倍率断言并新增 `ContinuousAttackSpeed_IsInjectedAsNormalIncAttackSpeed_NotFrequencyMultiplier`；`SeethingSilhouetteTraitTests` 追加灵体攻速行断言；Release 编译 0 警告 0 错误，全量 **1854 项**测试通过。

## 79. 2027-01-02 枪1 特殊弹药辅助槽（配置位置：计算页「英雄特性配置」）

- **用户口径**：「实现枪1特性的特殊辅助技能槽，一种只能放普通辅助，另一种还可以放投射物技能的崇高/华贵辅助（都只能放可以辅助某一个投射物技能的辅助）。点击对应的特性时显示插槽，像技能页一样可以选择辅助技能，只是可选择的技能库不同」；纠偏「配置位置放到英雄特性配置界面中，不用放在英雄特性界面」。
- **Core 规则**：新增 `RangerSpecialAmmoSupportRules`（`HeroId = Ranger_of_Glory`；600011「弹药专家」2 个仅普通辅助槽、600032「有备无患」1 个允许投射物专属华贵 / 崇高辅助槽；两类槽均要求辅助能辅助库内至少一个带「投射物」标签的主动技能，`SkillSupportRules.CanSupport` 判定；`CandidatesFor` 生成专属候选库）。`SkillLoadout` 新增 3 槽存储与 `Get/SetRangerAmmoSupport`、等级 / Tier / roll、跨槽去重与清空校验；`BuildDataTransfer.SkillLoadoutSnapshot.RangerAmmoSupports` 支持 BD 存档往返（非法槽位 / 重复 / 不符跳过并警告）。
- **UI**：`Themes/SupportPickerStyles.xaml` 提取技能页共享弹窗样式到全局资源字典（`App.xaml` 合并，`SkillView.xaml` 去重）；`CalculatorView.xaml`「英雄特性配置」卡片内按 600011 / 600032 激活状态分别显示两组槽位行；`RangerAmmoSlotViewModel` 展示当前辅助名称与 `Lv.N` / `Lv.N · T{N}` 徽标；`RangerAmmoSupportPickerViewModel` + `RangerAmmoSupportPickerOverlay.xaml` 复用技能页同款搜索 / 标签 / 卡片 / 清空 / 专属辅助 Lv.1~5 + T 阶 + roll 配置弹窗，候选库改用 `CandidatesFor(slot)`；顶层绑定 `IsOpen` / `HasHintText` 与 VM 一致。
- **测试与验证**：新增 `RangerSpecialAmmoSupportRulesTests` 3 项（候选库过滤、槽位类型限制、去重与等级/Tier/roll 复位）；Release 编译 0 警告 0 错误，全量 **1857 项**测试通过；单文件 exe 已发布并启动客户端。

## 80. 2027-01-02 枪1 特殊弹药加入计算的期望模型

- **用户口径**：「选择的特殊弹药要加入计算，计算方式为：1. 弹药槽一共为 6 个，弹药槽为空时禁用投射物技能，装填时每次装填一颗弹药；2. 装填间隔小于等于攻击间隔时即可一直持续攻击，否则每次弹药为空时都需要等待装填完成后才能攻击；3. 魔术射击期间装填间隔为 1 帧，即 1/30 秒；4. 顺序装填的意思是，每次装填的特殊弹药按照配置的顺序循环；5. 每次攻击消耗一颗弹药，魔术射击期间消耗三颗，如果消耗了特殊弹药则获得对应辅助技能的加成（需要辅助能匹配上技能），以及消耗特殊弹药时获得的加成，如果消耗的是普通弹药则无加成；6. 计算伤害时取期望值」。
- **Core 模型 `RangerSpecialAmmoModel.Evaluate`**：
  - `AttackIntervalSeconds = 1 / speed`；整匣装填 `0.6 ÷ (1 + 1.5 × 速度加成)`，每颗装填间隔 = 整匣装填 ÷ 6；魔术射击期间每颗装填间隔固定 `1/30` 秒（`MagicShotReloadIntervalSeconds`）。
  - 持续射击判定：普通射击 `1 × 装填间隔 ≤ 攻击间隔`；魔术射击 `每发弹药消耗 × (1/30) ≤ 攻击间隔`（「倾泻」每发消耗整匣 6 枚）。不满足时循环为「打空弹匣的射击时长 + 整匣装填时长」，得 `FireFractionOutside` / `FireFractionInside` 与最终 `FireUptime`。
  - 顺序装填循环仅包含「特性已解锁 + 槽位已装辅助」的槽位，按槽号 0 → 1 → 2 循环；每枚弹药落入某槽的概率 = `特殊弹药装填几率 ÷ 参与循环槽数`；`SkillSupportRules.CanSupport(所选技能, 槽位辅助)` 为匹配门禁，不匹配则覆盖为 0。
  - 每次攻击期望生效次数 = `每槽概率 × (普通射击 1 枚 / 魔术射击 3 枚 / 倾泻整匣 6 枚，按普通与魔术射击时间占比加权)`；`ToEffectiveSupports()` 把覆盖 >1 拆成若干覆盖率 1 的条目 + 一个小数条目，使额外乘区按每枚叠乘、普通增伤按覆盖率线性累加，来源标签 `特殊弹药 · N 号槽`、徽标「特殊弹药」。
- **接线**：`EffectiveSupport` 新增 `SourceLabel` / `SourceBadgeText` / `DisplayTitle` / `SourceBadge`，`AdditionalStatCalculator` 与 `SupportDamageResolver` 使用 `SourceBadge` 显示来源；`CalculatorComputationInput.RangerAmmoSupports` 传入 3 槽快照，在有效辅助解析前追加 `ammoEffective` 并重算 `resolvedSupportLevels`，`RangerOfGloryCalculator.Calculate` 接收 `ammoModel` 输出逐槽期望明细；`CalculatorViewModel` 枪1 tooltip 与 `docs/agents/core-rules.md` 7.13 同步。
- **测试与验证**：新增 `RangerSpecialAmmoModelTests` 5 项（装填间隔与 `≤` 临界、魔术射击 1/30 秒与 3 枚消耗、顺序循环与匹配门禁、覆盖 >1 拆分、主 DPS 与枪1行纳入特殊弹药辅助）；Release 编译 0 警告 0 错误，全量 **1901 项**测试通过。
