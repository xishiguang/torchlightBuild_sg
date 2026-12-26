# AGENTS.md — TorchlightBuild_sg 开发规则与设计约定

> 本文件写给后续接手本仓库的 AI 与开发者。动手前请先读完本文件；
> 凡涉及**词条、标签过滤、数值聚合、计算公式**的实现，一律以本文件的规则为准。
> 规则若有变更，必须同步更新本文件、代码注释与单元测试。

---

## 1. 项目定位

- **是什么**：游戏《火炬之光：无限》的 BD 模拟器（Windows 桌面端），用来计算角色的**生存**与**伤害**。
- **技术栈**：C# / .NET 8。`TorchlightBuild.Core` 为纯 .NET 类库（模型与计算，不依赖 UI）；`TorchlightBuild.App` 为 WPF（`net8.0-windows`），纯 MVVM，**不引入任何第三方 MVVM 包**；单元测试用 xUnit。
- **语言**：所有面向用户的文本、注释、文档使用**简体中文**；代码标识符用英文。

## 2. 目录结构

```
torchlightBuild_sg/
├─ AGENTS.md                         # 本文件（开发规则，最高优先级）
├─ README.md
├─ TorchlightBuild.sln
├─ src/
│  ├─ TorchlightBuild.Core/          # 核心：模型 + 计算（无 UI 依赖）
│  │  ├─ BuildState.cs               # 角色可调输入（INotifyPropertyChanged）
│  │  ├─ GameConstants.cs            # 占位系数表（待校准）
│  │  ├─ StatKeys.cs                 # 属性键常量（“同名”判定依据）
│  │  ├─ Results.cs                  # BuildResult / SurvivalResult / DamageResult
│  │  ├─ Calculation/                # BuildCalculator / SurvivalCalculator / DamageCalculator
│  │  ├─ Affix/                      # ★ 词条库（见第 5 节）
│  │  ├─ Heroes/                     # ★ 英雄与英雄特性（见第 7 节）
│  │  └─ Data/heroes.json            # 英雄特性数据（内嵌资源，tlidb 抓取）
│  └─ TorchlightBuild.App/           # WPF 界面
│     ├─ MainWindow.xaml             # 顶栏（品牌 + Tab）+ 内容区 + 状态栏
│     ├─ Themes/                     # Colors / Controls / Templates
│     ├─ Services/AssetImages.cs     # 头像 / 特性图标（pack URI 资源，带缓存）
│     ├─ Assets/Heroes/              # 英雄头像 PNG + Traits/ 特性图标 PNG（脚本生成）
│     ├─ ViewModels/                 # MainViewModel、各页签 VM
│     └─ Views/                      # CharacterView / SkillView / CalculatorView / PlaceholderView
├─ tools/fetch_tlidb_heroes.py       # 抓取 tlidb 英雄数据 → heroes.json + PNG 图标
└─ tests/TorchlightBuild.Core.Tests/ # xUnit 测试（公式 + 词条库 + 英雄特性）
```

## 3. 构建 / 运行 / 测试

```bash
dotnet build TorchlightBuild.sln
dotnet test  tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
dotnet run --project src/TorchlightBuild.App
```

提交前必须 `dotnet build` 零错误、`dotnet test` 全部通过。

## 4. 界面约定

- 页面分为多个 Tab，在**顶部**切换，顺序固定为：
  **角色、装备、技能、天赋、神格、宠物、追随者**，以及**固定在顶栏右侧的「计算」**。
- Tab 列表在 `MainViewModel` 中组装；「计算」是 `CalculatorTab`，单独绑定到右侧的 RadioButton。
- 新增页签的步骤：写 ViewModel（占位页签继承 `PlaceholderTabViewModel`）→ 写/复用 View → 在 `Themes/Templates.xaml` 注册 `DataTemplate` → 在 `MainViewModel` 的 `LeftTabs` 里加一行。
- 各页签当前状态：

| 页签 | 视图 | 状态 |
| --- | --- | --- |
| 角色 | `CharacterView` | 左 1/3 角色选择 + 大图（28 英雄）；右 2/3 上下 1 : 2 —— 上 1/3 追忆选择（0~3 四个槽位，占位）、下 2/3 英雄特性选择（见第 7 节） |
| 装备 | `PlaceholderView` | 占位面板 |
| 技能 | `SkillView` | 可编辑主技能占位配置，已接入计算 |
| 天赋 | `PlaceholderView` | 占位面板 |
| 神格 | `PlaceholderView` | 占位面板 |
| 宠物 | `PlaceholderView` | 占位面板 |
| 追随者 | `PlaceholderView` | 占位面板 |
| 计算（置右） | `CalculatorView` | 实时汇总生存 + 伤害，并记录当前英雄与特性选择（订阅 `BuildState.PropertyChanged` 自动重算） |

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
| `EquipmentSlot` 装备位置 | `匕首` `法杖` `长杖` `单手剑` `单手斧` `单手锤` `双手剑` `双手斧` `双手锤` `弓` `盾`（起始示例集，可扩展） |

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

## 6. 现有计算公式（初版占位，系数待校准）

所有占位系数集中在 `GameConstants`，改系数必须同步更新测试断言。

**生存**（`SurvivalCalculator`）：
- 最大生命 = 基础生命 + 力量 × `LifePerStrength`
- 最大护盾 = 基础护盾 + 智慧 × `EnergyShieldPerIntelligence`
- 有效生命池 = 最大生命 + 最大护盾
- 护甲物理减伤 = 护甲 ÷ (护甲 + `ArmorConstant`)，上限 `MaxPhysicalReduction`（90%）
- 抗性减伤 = clamp(抗性%, `MinResistance`(−60%), `MaxResistance`(75%) )
- 物理等效生命 = 生命池 ÷ (1 − 物理减伤)；元素等效生命 = 生命池 ÷ (1 − 四系平均抗性)

**伤害**（`DamageCalculator`）：
- 理论单次命中 = 技能基础伤害 × (1 + 增伤%) × (1 + 更多伤害%)
- 暴击期望乘区 = 1 + 暴击率 × (暴击伤害 − 1)（暴击率钳制 0~100%，暴击伤害不低于 100%）
- 期望单次命中 = 理论单次命中 × 暴击期望乘区；预期 DPS = 期望单次命中 × 每秒攻击 / 施法次数

> 注意：当前 `BuildState` 的字段是直接输入，**尚未接入 `AffixTotals`**。
> 下一步接入建议：物品实例保存一组 `RolledAffix` → `AffixAggregator.Aggregate` 得到 `AffixTotals` →
> 计算层用 `totals.Apply(stat, 基础值)` 求各属性最终值，再代入上面的公式。

## 7. 英雄与英雄特性（角色页）

> 界面规则：**角色页左 1/3 为角色选择 + 大图；右 2/3 上下 1 : 2 —— 上 1/3 为追忆选择（0、1、2、3 四个槽位），下 2/3 为英雄特性选择**。
> 数据与规则若要调整，必须同步更新本节、Core 代码注释与 `HeroTraitSelectionTests` / `HeroDatabaseTests`。

### 7.1 数据来源与刷新

- 数据来自 [tlidb.com/cn/Hero](https://tlidb.com/cn/Hero) 及 28 个英雄特性详情页（站方注明为测试期数据，可能随版本变动）。
- 抓取脚本：`tools/fetch_tlidb_heroes.py`（仅用标准库 + Pillow + curl；带磁盘缓存 `tools/.cache/`，已 gitignore）。
  - 产出 `src/TorchlightBuild.Core/Data/heroes.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.heroes.json`）；
  - 产出 `src/TorchlightBuild.App/Assets/Heroes/<slug>.png`（192×192 量化 PNG 头像；站方 CDN 拒绝的头像回退用基础特性图标）与 `Assets/Heroes/Traits/<traitId>.png`（112×112 特性图标）。
  - 刷新：`python tools/fetch_tlidb_heroes.py` → `dotnet test` → 检查种子数据测试是否仍通过。
- `heroes.json` 字段：`id`（页面 slug）、`name`（角色名）、`traitName`（流派名）、`description`、`recommendedSkill`、`portrait`、`isTree`、`treeViewBox`、`treeEdges`（`[父id, 子id]`）、`traits[]`（`id / name / requiredLevel / icon / x / y / r / tiers[{level, lines[]}]`）。
- 数据细节：
  - 每个特性带 1~N 档 `tiers` 文本（**不要写死 5 档**：创想鬼才的分支特性数据到 6 档，基础特性仍为 5 档）；
  - 以 `〔仅服务端〕` 开头的行是 tlidb 标注的 `server_affix`，原样保留展示；
  - 树状英雄的节点带坐标（与 `treeViewBox` 同一坐标系）与半径，连线来自页面 SVG。

### 7.2 模型（`src/TorchlightBuild.Core/Heroes/`）

| 文件 | 职责 |
| --- | --- |
| `Hero.cs` | 一个英雄：角色名 + 特性流派 + 全部特性 + 树边 + `ChoiceGroups`（按需求等级分组，不含基础特性） |
| `HeroTrait.cs` | 特性：`RequiredLevel`、`IsBase`（需求等级 ≤ 1）、`Tiers`、`MaxTier`、`TierAt(rank)` / `LinesAt(rank)`（取 ≤ rank 的最高档，低于最低档取最低档） |
| `HeroTraitTier.cs` | 一个特性等级的文字行 |
| `HeroTreeEdge.cs` | `HeroTreeEdge`（父→子）+ `HeroTraitGroup`（互斥组，`IsForced` = 唯一候选） |
| `HeroDatabase.cs` | 内嵌 JSON 加载（`Default`）、`FromJson`、`Find(id)`、`TreeHeroes` |
| `HeroTraitSelection.cs` | **规则核心**：`Select` / `Deselect` / `Toggle` / `SetCharacterLevel` / `Reset` / `GetState` / `ActiveTraits` / `PointsUsed` |

`HeroTraitState`：`Base` 常驻、`Selected` 已点亮、`Available` 可选、`LevelLocked` 等级不足、`PrerequisiteLocked` 前置未点亮、`PointsExhausted` 特性点用完。

### 7.3 选择规则（必须遵守）

- **特性点共 3 个**：`HeroTraitSelection.MaxPoints = 3`。**基础特性（需求等级 1）常驻生效，不占特性点**。
- **普通英雄（`IsTree == false`，25 个）**：
  - 非基础特性按需求等级分组（数据为 45 / 60 / 75，由数据决定，不硬编码等级数值），**同需求等级互斥**：`Select` 组内新特性会直接替换该组已选项（不额外扣点）；
  - 组内只有 1 个候选时（`HeroTraitGroup.IsForced`）满足等级后**自动选中且不可取消**（`Reset` / `SetCharacterLevel` 会补选）；
  - 角色等级 < 需求等级时不可选（`LevelLocked`）；未选组且点数已满时才判 `PointsExhausted`。
- **树状英雄（`IsTree == true`，数据里共 3 个）**：
  - 汐语 赛琳娜 · 与深海共舞（`Dance_of_the_Deep`）、时空见证者 尤加 · 最终之人（`The_Ultimate_One`）、神谕者 希雅 · 众神之伟智（`Wisdom_of_The_Gods`）。
  - 注意赛琳娜另有普通机制英雄「与海潮同歌」（`Sing_with_the_Tide`）；**机制一律以 `IsTree` 判断**，不要按角色名硬编码。
  - 根节点（需求等级 1）常驻；其余每个节点消耗 1 点；点亮前要求**所有父节点**（`TreeEdges` 的 parent）已生效；
  - 取消节点会**级联取消其所有已点亮后代**（`Deselect` / `Toggle`）；
  - `GetState` 判定顺序：`Base → Selected → LevelLocked → PrerequisiteLocked → PointsExhausted → Available`。
- **角色等级**：`BuildState.Level` 是唯一等级来源；等级变化时界面调用 `selection.SetCharacterLevel(level)`，自动清理失效选择（树状连带后代）并补选唯一候选组。
- **特性等级**：`BuildState.HeroTraitRank`（1 起，上限 = 英雄 `MaxTier`，通常 5）只影响显示哪一档 `tiers` 文本，不影响选点。

### 7.4 与 BuildState / 计算页的衔接

- `BuildState` 新增：`SelectedHeroId`、`HeroTraitRank`、`HeroTraits`（`HeroTraitSelection?`）。界面在选点 / 取消 / 换英雄 / 改等级后调用 `State.NotifyHeroTraitsChanged()`，`CalculatorViewModel` 订阅后刷新「英雄与特性记录」。
- **当前英雄特性只记录选择与文字效果，尚未折算为词条数值**，不参与生存 / 伤害公式。下一步：把特性效果解析为词条或规则（普通/额外、`StatKeys`），经 `AffixAggregator` 进入 `AffixTotals` 后再接入计算。

### 7.5 角色页界面约定

- 整体：角色页根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 520`），页面铺满视口、不产生外层滚动；列宽 `1* / 16 / 2*`。
- **左 1/3：角色选择 + 大图**（单张卡片，图片区 `*` 拉伸、信息区 `Auto`）：
  - 头像（`Uniform`，`MaxWidth/MaxHeight = 340`，居中偏上）、左上「更换角色 ▾」弹层（列出 28 个英雄：小头像 + 角色名 + 机制角标）、右上机制角标（普通 · 3 点特性 / 特殊 · 树状特性）、左右切换箭头、底部渐变上的角色名与特性名；
  - 底部信息：英雄描述、角色等级输入框（绑定 `BuildState.Level`）、推荐核心技能。
- **右 2/3**：`Grid` 行高 `1* / 14 / 2*`。
  - 上 1/3「追忆选择」卡片：标题 +「槽位 0 – 3」角标 + 右上词条库「追忆」标签计数；4 个槽位（ViewModel：`MemorySlotViewModel`，`CharacterViewModel.MemorySlots`）横向等分，每个槽位显示编号 `0/1/2/3`、标题「追忆 N」、状态「空槽位 · 待接入」；点击槽位切换当前查看槽位（高亮），底部说明随 `SelectedMemorySlotIndex` / `MemoryHint` 更新。追忆数据尚未接入，不产生数值。
  - 下 2/3「英雄特性」卡片：头部 = 标题 + 特性点徽标（`PointsText`）+ 机制提示 + 右侧特性等级按钮（1~N）；内容区按机制二选一：
    - 普通英雄：内部 `ScrollViewer`（高度不足时滚动）= 基础特性块 + 三个互斥组（芯片选项 + 选中后的效果行，按当前特性等级显示）。
    - 树状英雄：左列 `*` = 节点画布，右列 `300` = 节点详情 + 操作提示（详情列自身可滚动）。点击已点亮节点=取消（级联），点击可选节点=点亮，点击灰色节点=只查看并说明原因。
  - 画布缩放：ViewModel 以设计坐标系 `TreeCanvasDefaultWidth = 760` 计算（`scale = 760 / treeViewBox.width`，节点 `Size = 2 * r * scale`，位置按 viewBox 原点偏移）；界面用 `Viewbox`（`Stretch = Uniform`）把整块画布等比缩放到可用区域，因此整棵树始终完整可见、无需滚动。改设计宽度只需改 `CharacterViewModel.TreeCanvasDefaultWidth`。
- 28 个英雄由 `HeroDatabase.Default.Heroes` 驱动，界面不硬编码英雄名单。

## 8. 开发约定

- 不新增 NuGet 包（xUnit 测试包除外）；不引入 MVVM / DI 框架；`TorchlightBuild.Core` 不得引用 WPF。
- 数值计算只写在 `Core`，界面只做绑定与展示；新增计算必须配单元测试。
- 修改词条规则、公式、系数、种子数据 → 同步更新 `AGENTS.md` 与本文件提到的测试；`dotnet test` 通过后再提交。
- 不得把示例 / 占位数值表述为游戏真实数值；不确定的数据要明确标注“占位 / 待校准”。

## 9. 路线图

- [x] 角色页布局：左 1/3 角色选择 + 大图；右 2/3 上下 1 : 2 = 追忆选择（0~3 槽位占位）/ 英雄特性
- [x] 英雄特性数据接入（28 个英雄，tlidb 抓取；普通 3 点特性 + 3 个树状特性英雄的选点规则与界面）
- [ ] 英雄特性效果折算为词条 / 规则，并接入 `AffixTotals` 与计算页
- [ ] 追忆选择：接入追忆数据，按「追忆」标签过滤词条并挂入 0~3 槽位
- [ ] 基础属性 / 生存基础输入面板的新位置（当前已从角色页移出，数值仍保留在 `BuildState`）
- [ ] 物品模型：装备、追忆、天赋、神格、天命、宠物均由 `RolledAffix` 列表构成，带容器标签
- [ ] 词条库接入计算层：用 `AffixTotals.Apply` 替换 `BuildState` 的直接输入
- [ ] 装备 / 追忆 / 天赋 / 神格 / 宠物 / 追随者 页签从占位面板变为可用界面（选物品、按标签过滤选词条、选 t 阶、掷值）
- [ ] 真实词条数据导入（统一经 `AffixLibrary.Import`）
- [ ] 按游戏实际机制校准 `GameConstants` 与各技能公式
