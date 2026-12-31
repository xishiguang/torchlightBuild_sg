# TorchlightBuild_sg

《火炬之光：无限》BD 模拟器 —— 配置角色、追忆、装备、技能、天赋、异度棱镜、神格与契灵，实时计算**伤害**与**生存**。

C# / .NET 8 + WPF 桌面应用，纯 MVVM、零第三方 UI 依赖；计算逻辑独立在 `TorchlightBuild.Core`，配 xUnit 单元测试（当前 **1173 项**）。

> **界面受众**：面向玩过《火炬之光：无限》的玩家，直接使用游戏内术语、分类、图标与惯例（硬性规则见 `AGENTS.md` 第 1 节）。

> **完整规则与口径**：以 [`AGENTS.md`](AGENTS.md) 为准；工作档案见 [`docs/分类.md`](docs/分类.md) 与 [2026-12-27 工作档案](docs/工作档案/2026-12-27.md)、[2026-12-28 工作档案](docs/工作档案/2026-12-28.md)、[2026-12-30 工作档案](docs/工作档案/2026-12-30.md)；各英雄特性实现状态见 [英雄特性实现进度](docs/工作档案/英雄特性实现进度.md)。

> **文档导航**：当前进度见 [`docs/当前进度.md`](docs/当前进度.md)；功能现状见 [`docs/功能现状.md`](docs/功能现状.md)；数据与抓取工具见 [`docs/数据与抓取工具.md`](docs/数据与抓取工具.md)；待办 / 未完成事项见 [`docs/待办与未完成事项.md`](docs/待办与未完成事项.md)；已完成任务见 [`docs/已完成任务.md`](docs/已完成任务.md)；待办任务见 [`docs/待办任务.md`](docs/待办任务.md)；未实现词缀清单见 [`docs/未实现词缀清单.md`](docs/未实现词缀清单.md)；开发规则见 [`AGENTS.md`](AGENTS.md) 与 [`docs/agents/`](docs/agents/)。

> 完整规则与口径：以 [`AGENTS.md`](AGENTS.md) 为索引；工作档案见 [`docs/分类.md`](docs/分类.md) 与 [`docs/工作档案/`](docs/工作档案/)。

## 快速开始

环境要求：.NET 8 SDK（Windows）。

```bash
dotnet build TorchlightBuild.sln
dotnet run --project src/TorchlightBuild.App
dotnet test tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
```

发布自包含单文件（win-x64）：

```bash
dotnet publish src/TorchlightBuild.App/TorchlightBuild.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o artifacts/publish
```

## 项目结构

```
├─ AGENTS.md                      # 开发规则与设计约定（计算口径、词条库规则、各机制说明均在此）
├─ 计算模板/全T2月1.json             # 标准验证 BD 模板（新功能验证、回归与计划基线，见 AGENTS.md 1.1 节）
├─ docs/                          # 工作档案：docs/分类.md → docs/工作档案/YYYY-MM-DD.md
├─ TorchlightBuild.sln
├─ src/
│  ├─ TorchlightBuild.Core/       # 核心：模型 + 计算 + 数据（不依赖 UI）
│  │  ├─ BuildState.cs / GameConstants.cs / StatKeys.cs / BuildDataTransfer.cs
│  │  ├─ Calculation/             # 计算：点伤、词缀属性（AffixStatCalculator）、秒伤（DpsCalculator）、
│  │  │                           # 生存、暴击、幸运（DamageLuck）、冰结、麻痹（Paralysis）、
│  │  │                           # 技能等级（SkillLevelBonus）、影袭幻影（PhantomProfile）、
│  │  │                           # 光环效果（AuraEffectBonus）、狂人怒火、众神之伟智、爆裂等
│  │  ├─ Affix/                   # 词条库：定义、t 阶、标签、实例、聚合器、库、种子数据
│  │  ├─ Memories/                # 追忆：模型、词缀库、槽位、汇总
│  │  ├─ Items/                   # 计算页词缀总览（BuildAffixList）+ 词缀库页总览与搜索（AffixCatalog）
│  │  ├─ Heroes/                  # 英雄 / 英雄特性 / 特性选择 / 实现状态（HeroImplementation）
│  │  ├─ Talents/                 # 天赋板、天赋树、加点、天赋词缀库
│  │  ├─ Skills/                  # 技能库、技能装配（SkillLoadout）、辅助兼容规则、特殊技能（爆裂）
│  │  ├─ Equipment/               # 装备基底、装备物品库、打造词缀库、高塔序列、传奇装备、渴瘾装备
│  │  ├─ Divinities/              # 神格石板、冥王神格、24 格棋盘、词缀槽位与复制结算
│  │  ├─ Prisms/                  # 异度棱镜 / 逆像：范围、词缀与特殊核心、校准、装载
│  │  ├─ PactSpirits/             # 契灵、契约盘节点、命运 / 未定宿命 / 双生激活
│  │  └─ Data/                    # 内嵌数据（tlidb 抓取，见 [`docs/数据与抓取工具.md`](docs/数据与抓取工具.md)）
│  └─ TorchlightBuild.App/        # WPF 界面（Views / ViewModels / Themes / Services / Assets）
└─ tests/TorchlightBuild.Core.Tests/  # xUnit 单元测试（1173 项）
```

## 声明

本项目为玩家自制模拟工具，与游戏官方无关；游戏内名称与数据的权利归其权利人所有。

## License

[MIT](LICENSE)

### 最终之人 · 追迹冰矢（部分支持）

选择核心主动技能「追迹冰矢」，按实际配置点亮英雄特性并装备「静滞天穹」「诸我之我」。计算页切换「所有投射物」可查看霰弹合计，勾选怪物被冰结后计入对应承伤。秒伤说明列出往程与召还估计。发条核心按挂满纠缠估算，追踪召还默认全中，未追踪默认不命中。其他核心法术、复苏、次级冰凌和随机专属词缀未纳入此次移植。

### 全T2月1（五彩魔矢）复算

导入 `计算模板/全T2月1.json`，选择主动栏第一行和全部投射物。模板保存了 5 层聚能、近处、怪物被冰结。冰结值 81 仍有冰冷增伤，达到 100 才触发冰封词缀。迅法幻身的亢奋层数可在配置中指定（0～8，默认 0）。这里计算指定状态的秒伤，未模拟触发覆盖率。

普通增伤按元素、通用、技能及辅助的百分点相加。近处取近距加成，远处取距离递增词条的上限，两者互斥。已安装契灵的未定宿命空槽各提供 6% 伤害和 6% 召唤物伤害。
