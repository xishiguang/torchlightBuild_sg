# AGENTS.md — TorchlightBuild_sg 开发规则与设计约定

> 本文件是开发规则索引。动手前先读本文件；涉及具体机制、数据或 UI 设计时，再按索引阅读 `docs/agents/` 对应文档。
> 规则若有变更，必须同步更新对应文档、代码注释与单元测试。
> 任务入口：后续做任务只需阅读 `docs/待办任务.md`；已完成任务归档在 `docs/已完成任务.md`，无需阅读。

## 文档索引

| 文档 | 内容 |
| --- | --- |
| [`docs/agents/core-rules.md`](docs/agents/core-rules.md) | 词条库设计、基础数值与公式、英雄特性、追忆 |
| [`docs/agents/ui-conventions.md`](docs/agents/ui-conventions.md) | 界面约定与各页签设计 |
| [`docs/agents/data-libraries.md`](docs/agents/data-libraries.md) | 目录结构、技能库、装备物品库、装备词缀库 |
| [`docs/agents/mechanics.md`](docs/agents/mechanics.md) | 各机制设计、专项口径、历史补丁与验收记录 |
| [`docs/当前进度.md`](docs/当前进度.md) | 当前进度 |
| [`docs/功能现状.md`](docs/功能现状.md) | 各页签功能现状 |
| [`docs/数据与抓取工具.md`](docs/数据与抓取工具.md) | 数据文件与 tlidb 抓取脚本 |
| [`docs/待办与未完成事项.md`](docs/待办与未完成事项.md) | 待办 / 未完成事项 |
| [`docs/待办任务.md`](docs/待办任务.md) | Agent 任务入口 |
| [`docs/已完成任务.md`](docs/已完成任务.md) | 已完成任务归档 |
| [`docs/未实现词缀清单.md`](docs/未实现词缀清单.md) | 未实现词缀清单 |

## 项目说明


> 任务入口：后续做任务只需阅读 `docs/待办任务.md`（待办任务 + 执行规则）；已完成任务归档在 `docs/已完成任务.md`，无需阅读。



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
