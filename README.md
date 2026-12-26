# TorchlightBuild_sg

《火炬之光：无限》BD 模拟器（**骨架版 v0.1.0**）—— 用于计算角色的**生存**与**伤害**。

C# / .NET 8 + WPF 桌面应用，纯 MVVM、零第三方 UI 依赖；计算逻辑独立在 `TorchlightBuild.Core`，配 xUnit 单元测试。

> ⚠️ 当前为骨架版本：词条库与计算链路已实现并有测试覆盖，但**所有数值（系数、词条区间）均为占位示例，不是游戏真实数值**；英雄特性为 tlidb 抓取的真实文字数据但尚未折算为词条数值；装备 / 天赋 / 神格 / 宠物 / 追随者页签为占位面板。

## 功能现状

| 页签 | 状态 |
| --- | --- |
| 角色 | ✅ 左 1/3：角色选择 + 大图（28 个英雄，含 3 个树状特性英雄）；右 2/3 上下 1 : 2 —— 上 1/3「追忆选择」（0~3 四个槽位，占位）、下 2/3 英雄特性选择。基础属性（等级 / 力量 / 敏捷 / 智慧）与生存基础（基础生命 / 护盾 / 护甲 / 四系抗性）输入暂时移出角色页（仍保留在 `BuildState` 中参与计算） |
| 装备 | 🧩 占位面板（规划模块列表） |
| 技能 | ✅ 可编辑主技能占位配置（基础伤害 / 增伤 / 更多伤害 / 暴击 / 攻速） |
| 天赋 | 🧩 占位面板 |
| 神格 | 🧩 占位面板 |
| 宠物 | 🧩 占位面板 |
| 追随者 | 🧩 占位面板 |
| 计算（固定在顶栏右侧） | ✅ 随输入实时重算：有效生命池、物理 / 元素等效生命、期望单次命中、预期 DPS 及明细 |

- 顶栏 Tab 顺序：角色、装备、技能、天赋、神格、宠物、追随者；「计算」固定在右侧。
- **词条库（Core 层）**：已实现完整的词条模型与聚合引擎（普通词条同名相加 / 额外词条相乘、5 档 t 阶、数值波动区间、按标签过滤），详见下文与 [`AGENTS.md`](AGENTS.md)。

## 快速开始

环境要求：.NET 8 SDK（Windows）。

```bash
dotnet build TorchlightBuild.sln
dotnet run --project src/TorchlightBuild.App
dotnet test tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
```

## 项目结构

```
├─ AGENTS.md                      # ★ 开发规则与设计约定（词条库规则写在这里，后续 AI 必读）
├─ TorchlightBuild.sln
├─ src/
│  ├─ TorchlightBuild.Core/       # 核心：模型 + 计算 + 词条库（不依赖 UI）
│  │  ├─ BuildState.cs            # 角色可调输入
│  │  ├─ GameConstants.cs         # 占位系数表
│  │  ├─ StatKeys.cs              # 属性键常量（“同名”判定依据）
│  │  ├─ Calculation/             # 生存 / 伤害 / 汇总计算器
│  │  ├─ Affix/                   # 词条库：定义、t 阶、标签、实例、聚合器、库、种子数据
│  │  ├─ Heroes/                  # 英雄与英雄特性：Hero / HeroTrait / HeroTraitSelection / HeroDatabase
│  │  └─ Data/heroes.json         # 英雄特性数据（内嵌资源，由 tools/fetch_tlidb_heroes.py 抓取）
│  └─ TorchlightBuild.App/        # WPF 界面（Themes / ViewModels / Views / Services / Assets/Heroes）
├─ tools/fetch_tlidb_heroes.py    # 抓取 tlidb.com/cn/Hero → heroes.json + 头像 / 特性图标 PNG
└─ tests/TorchlightBuild.Core.Tests/  # 单元测试（计算 11 + 词条库 26 + 英雄特性 16 = 53 项）
```

## 词条库设计摘要

> 完整规则见 [`AGENTS.md`](AGENTS.md) 第 5 节；本节只做速览。

- **一切数值由词条构成**：追忆、装备、天赋、神格、天命、宠物等物品都由一组词条实例（`RolledAffix`）组成；所有导入的词条必须进入词条库 `AffixLibrary`（`id` 唯一，整批导入失败不落库）。
- **普通词条同名相加**：同一属性键（`Stat`）的普通词条数值相加（固定值进加法池、百分比进增伤池）。
- **额外词条相乘**：同一属性键的每个额外词条贡献 `(1 + 数值%)` 并连乘。
- 最终值：`(基础值 + FlatBonus) × (1 + IncreasedPercentSum / 100) × ExtraMultiplier`。
- **数值波动 + 5 档 t 阶**：`t0+ > t0 > t1 > t2 > t3`，每个词条必须为 5 档各给出 `[Min, Max]` 区间；实例数值必须落在对应档位区间内。
- **标签与过滤**：标签分两组——来源 `{追忆, 装备, 天赋, 神格, 天命, 宠物}` 与装备位置 `{匕首, 法杖, 长杖, 单手剑, 弓, 盾 …}`；一个词条可有多个标签。给物品选词条时用 `AffixLibrary.FindEligible(容器标签)` 过滤：同一分组内双方都声明了标签时必须相交，任一方未声明则该分组不限制。

```csharp
// 示例：聚合“法杖”可选词条的掷值结果
AffixLibrary library = AffixLibrary.CreateWithSeedData();
var eligible = library.FindEligible(new[] { AffixTags.Equipment, AffixTags.Staff });

var rolled = new[]
{
    library.Find("equip.life.flat")!.RollAt(AffixTier.T0Plus, 0.8),      // 普通·固定值
    library.Find("equip.life.percent")!.RollAt(AffixTier.T0, 0.5),      // 普通·百分比
    library.Find("divinity.extra-life.percent")!.RollAt(AffixTier.T0, 0.5), // 额外·相乘
};
AffixTotals totals = AffixAggregator.Aggregate(rolled);
double finalLife = totals.Apply(StatKeys.MaxLife, baseLife: 1000);
```

## 角色与英雄特性（角色页）

- **布局**：左 1/3 为角色选择 + 大图（头像 + 角色名 + 特性流派 + 切换箭头 + 「更换角色」弹层，弹层列出全部 28 个英雄，下方为描述 / 角色等级 / 推荐核心技能）；右 2/3 上下 1 : 2 —— 上 1/3 为「追忆选择」（0、1、2、3 四个槽位，占位，尚无追忆数据），下 2/3 为英雄特性选择。
- **数据来源**：[tlidb.com/cn/Hero](https://tlidb.com/cn/Hero) 与 28 个英雄特性详情页，由 `tools/fetch_tlidb_heroes.py` 抓取为 `src/TorchlightBuild.Core/Data/heroes.json`（含每个特性 1~5/6 档效果文本、树状节点坐标与连线），头像与特性图标转为 PNG 随应用打包。站方注明为测试期数据，可能随版本变动。
- **普通英雄（25 个）**：3 个特性天赋点。需求等级 1 的基础特性常驻、不占点；需求等级 45 / 60 / 75 各为一组，**同组只能选一个**（选另一个即替换），组内唯一候选自动选中且不可取消；角色等级达到需求等级才能选择该组。
- **特殊英雄（3 个，树状特性）**：赛琳娜 · 与深海共舞、尤加 · 最终之人、希雅 · 众神之伟智。特性为树：根节点常驻，其余节点每个消耗 1 点（共 3 点），**必须先点亮全部前置节点**才能点亮；取消节点会级联取消其所有已点亮后代；节点同样受角色等级限制。
- **特性等级**：界面可选 1 ~ N（通常 5；创想鬼才的分支特性数据到 6），决定显示各特性的哪一档效果文本；选项与树节点都按当前特性等级显示效果。
- 当前英雄特性的效果**仅作为文字记录**并同步到「计算」页的「英雄与特性记录」，尚未折算为词条数值（下一步接入词条库）。

重新抓取英雄数据（需要联网，缓存位于 `tools/.cache/`，已忽略提交）：

```bash
python tools/fetch_tlidb_heroes.py
```

## 当前占位公式

- 生存：`最大生命 = 基础生命 + 力量 × 1.0`；`最大护盾 = 基础护盾 + 智慧 × 1.0`；`护甲减伤 = 护甲 ÷ (护甲 + 5000)`（上限 90%）；抗性钳制 −60% ~ 75%；`等效生命 = 生命池 ÷ (1 − 对应减伤率)`。
- 伤害：`理论单次命中 = 基础伤害 × (1 + 增伤%) × (1 + 更多伤害%)`；`暴击期望乘区 = 1 + 暴击率 × (暴击伤害 − 1)`；`预期 DPS = 期望单次命中 × 攻速`。

系数集中在 `src/TorchlightBuild.Core/GameConstants.cs`，待按游戏实际机制校准。

## 路线图

- [ ] 物品模型：各物品由 `RolledAffix` 列表构成并带容器标签
- [ ] 词条库接入计算层（用 `AffixTotals.Apply` 产出最终属性）
- [ ] 装备 / 追忆 / 天赋 / 神格 / 宠物 / 追随者 页签从占位面板变为可用界面
- [ ] 真实词条数据导入（统一经 `AffixLibrary.Import`）
- [ ] 按游戏实际机制校准系数与技能公式

## 声明

本项目为玩家自制模拟工具，与游戏官方无关；游戏内名称与数据的权利归其权利人所有。

## License

[MIT](LICENSE)
