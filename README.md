# TorchlightBuild_sg

《火炬之光：无限》BD 模拟器（**骨架版 v0.1.0**）—— 用于计算角色的**生存**与**伤害**。

C# / .NET 8 + WPF 桌面应用，纯 MVVM、零第三方 UI 依赖；计算逻辑独立在 `TorchlightBuild.Core`，配 xUnit 单元测试。

> **界面受众**：面向玩过《火炬之光：无限》的玩家。使用游戏内术语、分类、图标与惯例；不额外制作面向“没玩过游戏的人”的新手教学或白话解释（硬性规则见 `AGENTS.md` 第 1 节）。

> **工作档案**：按分类归档见 [docs/分类.md](docs/分类.md)；最新一份为 [2026-12-27 工作档案](docs/工作档案/2026-12-27.md)。

> ⚠️ 当前为骨架版本：基础规则（生命/护盾/护甲/抗性/闪避/暴击/三类点伤等）已按游戏帮助手册实现并有测试覆盖，但**词条区间仍为占位示例**、怪物护甲逐级表为线性占位；追忆基础属性按稀有度三档（稀有 / 卓越 / 至臻）取值；英雄特性已接入神谕者·众神之伟智、狂人1·怒火与狂人2·怒影的数值规则（其余英雄特性仍为文字数据），爆裂特殊技能可在计算页单独选择；「计算」页已展示基础点伤、生存、通用输出与怒火 / 爆裂计算（持续完善），「词缀库」页只读展示全部已记录词缀（6 个词缀库：追忆词缀 234 + 通用词条库 13 + 天赋词缀 1014 + 装备词缀 2534 + 高塔序列词缀 111 + 传奇装备词缀 1437 = 5343 条）、支持搜索并可展开查看各档位数值 / 天赋点的效果词条 / 高塔序列信息 / 传奇装备词缀的普通档（T1）与侵蚀档（T0）；**装备物品库**已从 tlidb Craft 页收录 38 种装备类型的基础装备（785 条基础词条，`equipments.json` + `EquipmentDatabase`），**装备词缀库**已从 38 个装备详情页「打造」页签收录全部词缀（前缀 713 / 后缀 684 的全部 T 阶 + 基础词缀 785 + 侵蚀基底 352，`equipment_affixes.json` + `EquipmentAffixDatabase`），**传奇装备库**已从 38 个装备类型详情页的「传奇装备」「传奇装备已侵蚀」页签收录 338 件传奇装备（35 个装备类型）与 1437 条传奇词缀（每条含 T1 普通档与 T0 侵蚀档，`legendary_equipment.json` + `LegendaryEquipmentDatabase`），装备页签已接入三栏界面（左侧已装备下拉槽位 / 中间装备库 / 右侧装备新增，物品来自装备物品库），装备词条尚未折算进计算页；**神格页**为单个「神格摆放」页面：24 格【新神的造像】棋盘放大到 528 DIP；选择区改为「大类（非传奇 / 传奇 / 冥王）→ 对应天赋 / 传奇种类 / 冥王类型 → 形状」三级联动下拉；三种冥王神格（审判 / 侵染 / 放逐）直接作为棋盘石板，其中审判固定在四个标记位置的三个（默认缺左下，可在点击石板后调整），每名角色最多 1 枚；点击已放置石板可选择移除或编辑词条，词条按非传奇 5 槽 / 群星辉陨 4 槽 / 神性一角 2 槽 / 神之谱系 4 槽 / 冥王 3 槽 / 星星蛾火 1 个复制方向槽的规则从 `divinity_slates.json` 与冥王 116 条中选取，并校验「神格生效上限」；已编辑石板再次打开会列出已选词条与复制结果；右上「已装备词条」下拉可按石板大类展开全部已装备石板的词条、复制方向与复制结算（复制结果归在对应石板下，不单列“复制效果”分类）（核心不可复制；生效上限已满的复制标记为已复制但无效）。新神 27 条额外天赋按用户确认改归核心专属，与 9 条新神核心共 36 条，只能出现在神之谱系的一级 / 二级核心槽（非传奇天赋 930、核心 190）。原「神格分类」「冥王神格」不再作为独立页面列出，但基础规则、6 类非传奇 / 6 形状 / 930 条非传奇天赋 / 190 条核心天赋 / 7 种传奇石板 / 3 种冥王与 116 条冥王天赋点仍保留为底层数据与词缀来源；冥王神格 3 孔位配置不再单列 UI。神格词缀尚未折算进计算页；契灵页已接入战斗契灵 / 掉落契灵数据、三列对称契约盘卡片（外环 / 中环 / 内环 / 未定宿命）、命运与未定宿命、已生效增益统计（见「契灵与命运」），追随者页签仍为占位面板；天赋页已接入 30 块天赋板（6 块「……之神」+ 24 块进阶板）、4 槽位选择界面与真实天赋树（节点 / 连线 / 核心天赋，天赋点 = 等级 − 1 + 16，左键加点、右键减点、核心天赋达门槛点选；未投点节点 / 未选中核心天赋置灰、节点角标显示 已投入/可点次数），并接入**异度棱镜 / 逆像**（24 件异度棱镜 + 逆像、7 种范围形状、3 个随机词缀孔位、校准 3 选 1 / 水平仪刷新 / 还原、棱镜校尺与修复仪说明、词缀图鉴、特殊棱镜 22 个核心效果与异化变体；安装位置覆盖宿主节点效果，范围以矩形覆盖层显示，传奇词缀可提供额外加点 / 无视前置，逆像映射目标无前置需求并显示「映」标记），但节点效果与棱镜词缀尚未折算为词条；角色页默认英雄特性每组选第一个、追忆默认至臻 50 级；技能库已收录 tlidb 全部 737 个技能（主动 214 / 辅助 468 = 普通 155 + 华贵 148 + 崇高 165 / 被动 55，主动 1 ~ 21 级、辅助 / 被动 1 ~ 40 级；页面原生标签 + 主动 / 辅助 / 被动标签）；辅助兼容规则来自 TLI 实测需求组，技能页选定主技能后按标签自动筛选可用辅助，华贵 / 崇高专属辅助按名称前缀绑定唯一目标技能；切换主技能保留仍兼容的辅助并清理不兼容项。技能页已接入技能选择弹窗（可按名称与标签搜索，搜索栏下方提供可点击的原生标签胶囊筛选；右键清空槽位，清空主技能连带清空辅助，辅助优先填入左侧低耗能空槽）、同组辅助技能去重（同一行为一组，组内不可重复）与右上角能量显示（已用 / 上限，上限 = 430 + 角色等级；主动槽 0 / 10 / 15 / 50 / 100，被动槽 10 / 10 / 15 / 50 / 100），但技能等级、节点解锁与技能数值尚未参与计算。

## 功能现状

> **整合开发分支**：`0.1.0相关改动`（已合并 `main` 与线上 `feature/ethereal-prism`、`feature/nether-kings-divinity`、`feature/ui-art-refresh`）；后续开发统一在该分支进行。

> **界面主题**：已按《火炬之光：无限》的暗蓝 / 青绿 / 暖金方向整体重制（菱形 TL 徽章 + 矢量 Tab 图标、深蓝魔纹背景、金边面板与金线页头、细窄深蓝滚动条、深蓝金边 ToolTip；装饰全部为 WPF 矢量，无新增位图，资源占用不增加）。全局资源位于 `Themes/Colors.xaml`、`Themes/Art.xaml`、`Themes/Controls.xaml`，约束见 `AGENTS.md` 4.1。追随者占位页也改为符文圆徽 + 四角金线样式；契灵页沿用同一暗蓝金边主题、页面装饰与弹窗风格。编年史 / 游戏图片默认等比适应，圆形头像与技能槽等比裁切填满；冥王神格与追忆图标 112×160（7:10）、契灵图标 116×192（约 29:48）均按原图比例输出与显示，命运图标 128×128 等比显示；追忆图标已重新导出为 112×160，不再被压成 112×112。原「宠物」页签已更名为「契灵」（Pactspirit），Core 中旧的 `宠物伤害` / `宠物` 来源标签暂保留以兼容现有词条，后续导入真实契灵数据时统一迁移。

| 页签 | 状态 |
| --- | --- |
| 角色 | ✅ 上排 2 : 3 —— 左侧角色大图（整张图即「更换角色」，点击弹出**上下铺满的选择英雄特性弹窗**：按角色行分组、简称序号 + 流派名、搜索、当前 ✓，选定即关闭）+ 角色描述 / 等级（1 ~ 100，超出重置 90）；右侧「追忆选择」（槽位 0 可由追忆复苏开启为基础特性追忆槽；1 / 2 / 3 = 本源 / 守己 / 奋进追忆，点击编辑稀有度 / 词条 / roll；**追忆属性已整合进本卡**，按同名汇总显示）；下排整行**统一英雄特性**（左节点图 + 右 380 宽当前特性详情；蓝渐变底 + 以基础特性为恒星的星系星图（星轨 / 大弧线 / 光晕 / 星点），所有英雄共用圆形节点与 3px 连线；非树状保留基础 + 45 / 60 / 75 三组互斥选择，宾2 的 3 / 5 / 5 候选组完整保留；树状保持每追忆 1 点与前置规则；原左栏「已选择的特性」已移除） |
| 装备 | ✅ 三栏布局（各占约 1/3）：**左侧「已装备」**10 张圆角卡片，槽位标签 + 带装备图标 / 品质色名称 / 副标题的下拉框；**中间「装备库」**物品卡片（装备图标 + 名称 / 品质 / 类型 / 物品等级 / 词缀摘要，可「词缀 / 装备 / 移除」）；**右侧「装备打造」**三个入口（打造 / 传奇 / 渴瘾）打开对应弹窗，弹窗卡片均带图标。图标从编年史全量导入：基底 627 条（去重 253 个）、传奇 338 条（去重 314 个）、渴瘾肢体 10 条（去重 7 个），保持源图比例等比显示；不再在页面上堆叠规则 / 数据来源说明。数据在 `EquipmentLoadout`，装备词条尚未折算进计算页 |
| 技能 | ✅ 技能装配（参照游戏技能页并美化）：**主动技能 5 组（列头耗能 0 / 10 / 15 / 50 / 100）+ 被动技能 4 组（列头 10 / 10 / 15 / 50 / 100）**，顶部标题 + 右上角**能量徽章**（已用 / 上限，上限 = 430 + 角色等级；主动槽 0 / 10 / 15 / 50 / 100，被动槽 10 / 10 / 15 / 50 / 100，随已装配辅助技能累加）；每行一组圆角卡片（组号 01 ~ 05 / 01 ~ 04 + 主技能六边形 + 技能名 + 贯穿横线 + 5 个辅助槽），**同一组内不能重复使用相同的辅助技能**（弹窗里本组已用卡片置灰 +「本组已用」角标、点击无效）；左侧六边形（主动蓝 / 被动红）点击弹出「选择主动技能 / 选择被动技能」弹窗，辅助槽点击弹出「选择辅助技能」弹窗；弹窗卡片 = 图标 + 名称 + 原生标签，支持按名称 / 标签搜索与「清空该槽」；已装配的辅助技能图标与同一行主动 / 被动技能一致（同款六边形底与图标尺寸，主动蓝 / 被动红）；装配记录在 `SkillLoadout`（类型校验 + 同组去重 + 能量统计）；**辅助选择弹窗按当前主技能可用规则筛选**（TLI 实测需求组 / 排除组；华贵 / 崇高专属辅助只显示给绑定的唯一目标技能），切换主技能保留兼容辅助并清理不兼容辅助；技能等级、节点解锁与技能数值参与计算尚未接入 |
| 天赋 | ✅ 天赋板选择 + 真实天赋树与加点（参照 tlidb 天赋板详情页）：左侧「总览 + 天赋点 已用 / 总 + 4 个天赋板槽位」；右侧按当前槽位显示 —— **未选择时 1 ~ 4 号槽位样式一致**（按所属之神分 6 列、每列 = 神头像 + 神名 + 卡片）：**1 号槽位**每列只有该「……之神」1 张卡、只能选 6 块「……之神」；**2 ~ 4 号槽位**每列 4 张进阶板卡片（共 24 块，排除新神 / 冥王）；**已选定**：天赋板头像 +「{天赋板名} · 当前天赋板已加 N 点天赋」+「重选 / 清空」+ `0 / 3 / 6 / 9 / 12 / 15 / 18` 刻度 + 真实天赋树（7 列 × 5 行节点、连线、顶部 12 / 24 核心天赋）——未投点节点与未选中核心天赋置灰，节点角标始终显示 已投入/可点次数（未投入 0/3、0/1）；左键节点加点（+1）、右键节点减点（−1）、点击核心天赋选择 / 取消；天赋点 = 等级 − 1 + 16，4 块板共享总池，等级下降自动按加点顺序撤回超出点数；**异度棱镜 / 逆像**：左侧摘要 + 配置弹窗，可从 24 件棱镜 / 1 件逆像选择，查看基础词缀与 22 个特殊核心效果，在 7 × 5 当前天赋板选择安装位置（宿主节点以「镜」标记、范围以矩形覆盖层显示），3 个随机词缀孔位（范围 / 稀有 / 传奇）校准 3 选 1、使用一次水平仪刷新、还原全部词缀；提供完整词缀图鉴、规则与材料说明；异度棱镜与逆像各最多安装 1 个，传奇词缀可增加范围内对应类型天赋的加点上限 / 无视前置，逆像映射目标以「映」标记且无前置需求；节点 / 核心 / 棱镜词缀尚未折算为词条、未接入计算页 |
| 神格 | ✅ 单页 **神格摆放**：24 格【新神的造像】棋盘（528 DIP）；「大类 → 对应天赋 / 传奇种类 / 冥王类型 → 形状」联动下拉；非传奇 / 传奇 / 审判 / 侵染 / 放逐均可上棋盘，审判固定在四个标记位置中的三个并可在放置后调整（默认缺左下）；点击已放置石板会显示已选词条 / 复制方向 / 复制结果，可移除或编辑词条（按 5 / 4 / 2 / 4 / 3 槽位 + 星星蛾火 1 个方向槽 / 寰空神隙 1 个左右方向槽、核心天赋层级与「神格生效上限」校验）；已放置石板可按住拖动换位（合法直接移动，重叠 / 越界退回原位并提示）；传奇按 `EffectCap` 限同名数量，冥王每名角色 1 枚；右上「已装备词条」下拉可展开全部已装备石板词条与复制结算。新神 27 条额外天赋改归核心专属（新神 36 条只能进一 / 二级核心槽）；原「神格分类」「冥王神格」页不再展示，数据与词缀来源保留在 Core，见「神格页（神格石板与冥王神格）」 |
| 契灵 | ✅ 以三列对称契约盘卡片整合战斗契灵与命运：每个槽位一张卡片，选定后自动点亮该契灵专属契约盘的 10 个增益节点（外环 1 / 中环 3 / 内环 6），节点图标与效果全部来自 tlidb 详情页，无需手工输入；外环节点永久生效，小型命运只能替换内环节点，中型命运（含天命 / 双生天命）只能替换中环节点；每个卡片内置「未定宿命」区：未定宿命槽位 + 固定预留 5 个额外命运槽位（最多 3 个中型，其余小型），不占安装资格，安装前显示为未解锁占位；顶部汇总区内置「已生效增益」下拉框，整合契灵基础 + 外环 / 内环中环节点 / 命运三类，默认收起明细、点开可查看当前类列表；；掉落契灵以独立数据列表展示（69 条，仅数据录入，不进入战斗槽位）；契灵 / 命运数据尚未接入计算页（见「契灵与命运」） |
| 追随者 | 🧩 占位面板 |
| 词缀库（固定在顶栏右侧，计算左侧） | ✅ 只读展示词缀库中登记的全部词缀（6 个词缀库：追忆词缀 234 条 + 通用词条库 13 条 + 天赋词缀 1014 条 + 装备词缀 2534 条 + 高塔序列词缀 111 条 + 传奇装备词缀 1437 条 = 5343 条；来源 / 名称 / 效果 / 档位），支持关键词搜索（名称 / 来源 / 效果 / 档位 / 标签 / ID，空格分隔多词需全部命中，不区分大小写）；**点击任意词条可展开 / 收起，查看每个档位的数值 / 天赋点的效果词条 / 高塔序列信息 / 传奇装备词缀的 T0 侵蚀与 T1 普通两档**（追忆：至臻 / 卓越 / 稀有、T1~T3、T0~T3；通用：t0+ ~ t3；天赋：去掉「（神格生效上限：1）」备注行后的效果词条，单条标「效果」、多条标「词条 1 / 词条 2 …」；装备：前缀 / 后缀全部 T 阶 T0+ ~ T7，基础词缀 / 侵蚀基底单档 T2 / T0；高塔序列：序列 / 芯片 / 适用武器；传奇装备：T0 侵蚀（侵蚀词缀）→ T1（普通词缀））；**列表为虚拟化 `ListBox`**（只创建可见行的可视元素，仅约 37 个容器，滚动回收复用；表头固定；搜索输入 120ms 防抖、结果回到顶部）；不参与计算 |
| 计算（固定在顶栏右侧） | ✅ 只读展示其他页签物品的全部词缀列表，**按三级可折叠展开**：来源页签（角色 / 装备 …）→ 实际物品 → 物品上的词条（当前为「角色」页签下 英雄特性（基础特性 + 已选特性各一条词条，`Lv.N` 档位）与追忆 1 / 2 / 3 的 5 个词条位：基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2，含未选择空位、档位与按所选 roll 值渲染的文本，如「+3% 火焰抗性上限」）；**当前不计算、不展示实际输出与生存**（规则后续填充） |

- 顶栏 Tab 顺序：角色、装备、技能、天赋、神格、契灵、追随者（靠左）；词缀库、计算（固定右侧，词缀库在计算左侧）。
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
├─ docs/                          # 工作档案分类页与每日档案（docs/分类.md → docs/工作档案/YYYY-MM-DD.md）
├─ TorchlightBuild.sln
├─ src/
│  ├─ TorchlightBuild.Core/       # 核心：模型 + 计算 + 词条库（不依赖 UI）
│  │  ├─ BuildState.cs            # 角色可调输入
│  │  ├─ GameConstants.cs         # 占位系数表
│  │  ├─ StatKeys.cs              # 属性键常量（“同名”判定依据）
│  │  ├─ Calculation/             # 生存 / 伤害 / 机动（三类点伤、护甲 / 闪避公式、怪物表）
│  │  ├─ Affix/                   # 词条库：定义、t 阶、标签、实例、聚合器、库、种子数据
│  │  ├─ Memories/                # 追忆：模型、词缀库、三槽位状态、汇总（tlidb 数据）
│  │  ├─ Items/                   # 计算页词缀总览（BuildAffixList）+ 词缀库页总览与搜索（AffixCatalog）
│  │  ├─ Heroes/                  # 英雄与英雄特性：Hero / HeroTrait / HeroTraitSelection / HeroDatabase
│  │  ├─ Talents/                 # 天赋板与天赋树：TalentBoard / TalentRules / TalentDatabase / TalentTree / TalentAllocation（TalentBoardAllocation、TalentLoadout）+ 天赋词缀库 TalentAffixDefinition / TalentAffixLibrary
│  │  ├─ Skills/                  # 技能库：Skill / SkillLevel / SkillStat / SkillKind / SkillDatabase / SkillLoadout / SkillSupportRules（兼容标签规则）
│  │  ├─ Equipment/               # 装备物品库 + 装备词缀库 + 武器高塔序列词缀库 + 传奇装备库：EquipmentCategory / EquipmentAffixRange / EquipmentBaseAffix / EquipmentDefinition / EquipmentDatabase / EquipmentLoadout（装备页三栏槽位与装备库）；EquipmentAffixEnums / EquipmentAffixTier / EquipmentAffixDefinition / EquipmentAffixSet / EquipmentAffixDatabase；TowerSequenceAffixDefinition / TowerSequenceAffixDatabase；LegendaryEquipmentDefinition / LegendaryEquipmentDatabase
│  │  ├─ Divinities/              # 神格石板 / 冥王神格底层数据：6 类非传奇 / 6 形状 / 930 非传奇 / 190 核心 / 7 传奇 / 3 冥王 / 116 词缀；24 格棋盘、冥王形状、槽位 / 复制结算与上限规则
│  │  ├─ Prisms/                  # 异度棱镜 / 逆像：范围形状、词缀与特殊核心、3 孔位实例、装载 / 校准、天赋板规则上下文
│  │  ├─ PactSpirits/             # 契灵与命运：PactSpiritDefinition / PactSpiritDatabase / PactSpiritLoadout / PactContractNodeDefinition；DestinyDefinition / DestinyDatabase / DestinyRules（节点替换、未定宿命与双生激活规则）
│  │  └─ Data/heroes.json, memories.json, talents.json, skills.json, equipments.json, equipment_affixes.json, tower_sequence_affixes.json, legendary_equipment.json, nether_kings_divinity.json, divinity_slates.json, ethereal_prism.json, pactspirits.json, destinies.json  # 内嵌数据（tlidb 抓取）
│  └─ TorchlightBuild.App/        # WPF 界面（Themes / ViewModels / Views / Services / Assets/Heroes / Assets/Memories / Assets/Talents / Assets/Skills / Assets/Divinities / Assets/DivinitySlates / Assets/Prisms / Assets/Pactspirits / Assets/Destinies）
├─ tools/fetch_tlidb_heroes.py    # 抓取 tlidb.com/cn/Hero → heroes.json + 头像 / 特性图标 PNG
├─ tools/fetch_tlidb_memories.py  # 抓取 tlidb 追忆 → memories.json + 追忆图标 PNG
├─ tools/fetch_tlidb_talents.py   # 抓取 tlidb 天赋板 → talents.json + 天赋板头像 PNG
├─ tools/fetch_tlidb_talent_trees.py # 解析 tlidb 天赋板详情页 SVG → talents.json(tree) + 节点 / 核心图标 PNG（支持 --offline）
├─ tools/fetch_tlidb_skills.py    # 抓取 tlidb 技能 → skills.json（主动 214 / 辅助 155+148+165 / 被动 55）
├─ tools/fetch_tli_skill_compat.py # 从 TLI Companion 补充技能 gameTags 与辅助 needs/excludes 兼容规则
├─ tools/fetch_tlidb_skill_icons.py # 下载 skills.json 的 iconUrl → Assets/Skills/*.png（695 张）
├─ tools/fetch_tlidb_equipments.py # 抓取 tlidb Craft 页 → equipments.json（38 种装备类型的基础装备 + 基础词条，支持 --offline）
├─ tools/fetch_tlidb_equipment_affixes.py # 抓取 tlidb 38 个装备详情页「打造」页签 → equipment_affixes.json（装备词缀库：前缀 / 后缀全部 T 阶 + 基础词缀 + 侵蚀基底，支持 --offline）
├─ tools/fetch_tlidb_tower_sequence.py # 抓取 tlidb 高塔序列页 TOWER_Sequence → tower_sequence_affixes.json（武器高塔序列词缀库：24 条序列、111 条序列词缀，支持 --offline）
├─ tools/fetch_tlidb_legendary_equipment.py # 抓取 tlidb 38 个装备详情页「传奇装备」「传奇装备已侵蚀」页签 → legendary_equipment.json（传奇装备库：338 件传奇装备、1437 条词缀（每条含 T1 普通 + T0 侵蚀两档），支持 --offline）
├─ tools/fetch_tlidb_nether_kings_divinity.py # 抓取 tlidb 冥王的神格页 → nether_kings_divinity.json + Assets/Divinities/*.png（116 条词缀 + 3 种完整神格，支持 --offline）
├─ tools/fetch_tlidb_divinity_slates.py # 抓取 tlidb 神格石板页 / 6 个非传奇类型详情 / 7 个传奇石板详情 → divinity_slates.json + Assets/DivinitySlates/*.png
├─ tools/fetch_tlidb_ethereal_prism.py # 抓取 tlidb 异度棱镜页 / 范围页 / 校准帮助手册 / 22 个特殊核心页 → ethereal_prism.json + Assets/Prisms/*.png（支持 --offline）
├─ tools/fetch_tlidb_pactspirits.py # 抓取 tlidb 契灵列表与 114 条战斗契灵详情 → pactspirits.json + Assets/Pactspirits/*.png（183 条，含 69 条掉落契灵；支持 --offline）
├─ tools/fetch_tlidb_destinies.py # 抓取 tlidb 命运页与帮助手册 → destinies.json + Assets/Destinies/*.png（193 条；支持 --offline）
└─ tests/TorchlightBuild.Core.Tests/  # 单元测试（749 项：生存 / 伤害 / 机动、词条库、英雄特性、追忆与 roll、词缀总览与搜索、档位数值、天赋点、天赋板数据库与槽位规则、天赋树与加点、天赋词缀库、技能库、辅助标签兼容、技能装配 / 同组去重 / 能量与图标文件名、配置项祝福 / 怪物减伤、计算页秒伤 / 每秒攻击速度 / 攻击暴击率与攻击暴击伤害、装备物品库、装备词缀库、高塔序列词缀库、传奇装备库、渴瘾装备、装备装配 `EquipmentLoadout`、冥王神格词缀库与装载状态、神格石板数据库 / 6 类 6 形状 / 930 非传奇 / 190 核心（新神 36 只进核心槽）/ 7 传奇 / 3 冥王 / 24 格棋盘与旋转 / 审判四选三 / 冥王形状 / 词缀槽位规则 / 星星蛾火四方向 / 复制结算（核心不可复制、生效上限无效等）/ 神格生效上限 / `TryReplaceShape`、异度棱镜词缀 / 范围锚点 / 校准 / 装载与天赋规则、契灵数据库 / 专属契约盘节点 / 内环中环外环分组、命运数据库 / 内环与中环节点替换 / 安装资格 / 双生激活 / 未定宿命扩展规则）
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

## 装备物品库（基础装备）

- **数据**：`tools/fetch_tlidb_equipments.py` 读取 [tlidb.com/cn/Craft](https://tlidb.com/cn/Craft)「词缀」主表中 38 种装备类型的 **基础词缀**（类型 = 基础词缀）→ `Core/Data/equipments.json`（内嵌资源，约 223 KB；刷新：`python tools/fetch_tlidb_equipments.py`，缓存 `tools/.cache/Craft.html`，支持 `--offline`）。
- **范围**（38 种装备类型 · 11 个分类）：单手 10（爪 / 匕首 / 单手剑 / 单手锤 / 单手斧 / 法杖 / 灵杖 / 魔杖 / 手杖 / 手枪）、双手 9（双手剑 / 双手锤 / 双手斧 / 锡杖 / 武杖 / 弓 / 弩 / 火枪 / 火炮）、头部 3（力量 / 敏捷 / 智慧）、胸甲 3、手套 3、鞋子 3、盾牌 3、项链 / 戒指 / 灵戒 / 腰带各 1。每件「基础装备」= 装备类型 + 该类型的全部基础词条（共 785 条，保持页面顺序）。
- **字段**：基础词条含 `id`（`equipment.{装备id}.base.{modifierId}`）、`modifierId`（tlidb `data-modifier-id`）、`tier`（tlidb 原始档位 0 / 1 / 2，显示 T0 / T1 / T2）、`text`（纯文本，多行用 `\n`）、`ranges`（`min` / `max` / `percent`，固定值 min = max，纯文本词条为空）。全库 923 个数值项（457 个百分比、726 个波动区间），29 条纯文本词条，56 条多行词条。
- **模型**（`TorchlightBuild.Core.Equipment`）：`EquipmentDatabase.Default`（`Equipments` / `Categories` / `AllBaseAffixes`、`Find` / `FindByName` / `ByCategory` / `FindBaseAffix` / `FindBaseAffixByModifierId`）、`EquipmentDefinition`、`EquipmentBaseAffix`、`EquipmentAffixRange`、`EquipmentCategory` / `EquipmentCategories`。
- **尚未接入**：基础词条尚未映射到 `StatKeys` / `AffixKind`（未折算为可聚合词条），未进入词缀库页与「计算」页；装备页签目前只使用基础装备物品库；侵蚀基底与打造词缀（初阶 / 进阶 / 至臻前后缀，含全部 T 阶）见下文「装备词缀库」，传奇装备词缀等未收录。完整规则见 [`AGENTS.md`](AGENTS.md) 第 11 节。

```csharp
EquipmentDatabase db = EquipmentDatabase.Default;
EquipmentDefinition claw = db.Find("claw")!;                 // 爪：20 条基础词条
EquipmentBaseAffix first = claw.FindBaseAffix("1500100")!;   // 攻击附加 (10-13) - (14-19) 点物理伤害
double max = first.Ranges[1].Max;                            // 19（T2 档区间上限）
```

## 装备词缀库（打造词缀库）

- **数据**：`tools/fetch_tlidb_equipment_affixes.py` 读取 [tlidb.com/cn/STR_Shield#力量盾牌打造](https://tlidb.com/cn/STR_Shield#力量盾牌打造) 这类 **38 个装备类型详情页的「打造」页签**（勾选 Show All 后的全部 T 阶；HTML 中全部行都在，脚本直接读取）→ `Core/Data/equipment_affixes.json`（内嵌资源，约 3.8 MB；刷新：`python tools/fetch_tlidb_equipment_affixes.py`，缓存 `tools/.cache/equip/<slug>.html`，支持 `--offline`）。
- **四类词缀**（38 个装备类型合计 **2534 条词缀、10868 个 T 阶**）：
  - **前缀** 713 条（5049 阶）· **后缀** 684 条（4682 阶）：每条词缀是一个 T 阶阶梯（T0+ → T0 → T1 … T7），带词缀库（**初阶词缀 520 条 · 进阶词缀 455 条 · 至臻词缀 422 条**）与 Lv / Wt；
  - **基础词缀** 785 条（单档 T0 ~ T2，与 `equipments.json` 的 `baseAffixes` 逐条一致）· **侵蚀基底** 352 条（单档 T0）；二者没有词缀库（`library = null`），`level = weight = 0`。
- **词缀族归并**：按页面顺序把相邻行归并成词缀族——下一行 T 阶未出现且（文本模板相同 或 modifierId 前段 `modifierId[:-2]` 相同）→ 并入当前族，否则另起一族；族内 T 阶严格由好到差。覆盖 tlidb 的几类特殊情况：0+ 与 T0~T3 的 modifierId 前段不同（护盾返还等）、低 T 阶少一行「额外 +X% 伤害」（祝福层数上限 / 哨卫数量上限等）、只有 T0+/T0 没有 T1（戒指「对冰封的敌人额外 #% 伤害」）、只有 T0~T7 没有 T0+（力量手套「最大魔力」）、同模板重复列出的 7 组（按页面原样保留为两条，id 用各自首档 modifierId 区分）。
- **字段**：词缀 id = `equipment.{装备id}.{prefix|suffix|base|corrosion}.{首档 modifierId}`；`library`（初阶词缀 / 进阶词缀 / 至臻词缀 或 null）；`template`（数值替换为 `#`、`<br/>` → ` / `，如 `# 最大生命`）；`tiers` 每项含 `tier`（`0+`、`0`~`7`；基础词缀 / 侵蚀基底 `0`~`2`）、`modifierId`、`level`、`weight`、`text`（多行用 `\n`）、`ranges`（`min` / `max` / `percent`）。全库 13367 个数值项（7945 个百分比、11393 个波动区间），53 条纯文本 T 阶。
- **模型**（`TorchlightBuild.Core.Equipment`）：`EquipmentAffixDatabase.Default`（`Equipments` / `AllAffixes` / `Find` / `FindByName` / `FindAffix` / `FindByModifierId` / `ByCategory` / `ByLibrary`）、`EquipmentAffixSet`（`Prefixes` / `Suffixes` / `BaseAffixes` / `CorrosionBaseAffixes` / `AllAffixes`、`ByCategory` / `ByLibrary` / `PoolOf(category, library)`）、`EquipmentAffixDefinition`（`Library` / `Template` / `Tiers` / `BestTier` / `FindTier`）、`EquipmentAffixTier`、`EquipmentAffixCategory` / `EquipmentAffixCategories`、`EquipmentAffixLibraryKind` / `EquipmentAffixLibraryKinds`。
- **已接入「词缀库」页**：装备词缀库全部 2534 条词缀显示在词缀库 tab（第 4 个来源「装备词缀」）——来源列为「{装备名} · {初阶前缀 / 进阶前缀 / 至臻前缀 / 初阶后缀 / 进阶后缀 / 至臻后缀 / 基础词缀 / 侵蚀基底}」，词缀名取文本模板（如 `# 最大生命`），效果取最好档文本，档位为「N 档（T0+ 最好）」（基础词缀 / 侵蚀基底为「单档（T2）/ 单档（T0）」），展开面板逐档列 T0+ ~ T7；标签 `{ 装备, 装备名, 初阶词缀 / 进阶词缀 / 至臻词缀 / 基础词缀 / 侵蚀基底 }`；额外标记按「额外 +N / 额外 N%」写法判定（146 条）。
- **尚未接入**：词缀尚未映射到 `StatKeys` / `AffixKind`（未折算为可聚合词条），未进入 `AffixLibrary` 与「计算」页；装备页签目前只使用基础装备物品库；传奇装备词缀、已侵蚀词缀、装备赋能未收录。完整规则见 [`AGENTS.md`](AGENTS.md) 第 12 节。

```csharp
EquipmentAffixDatabase affixDb = EquipmentAffixDatabase.Default;
EquipmentAffixSet shield = affixDb.Find("str-shield")!;                        // 力量盾牌：前缀 13 条 / 后缀 20 条 / 基础 17 条 / 侵蚀 9 条
EquipmentAffixDefinition life = shield.Prefixes[0];                            // 初阶前缀「最大生命」（T0+ ~ T7，共 9 阶）
EquipmentAffixTier best = life.BestTier;                                       // T0+：+(494-558) 最大生命（Lv 100 / Wt 0）
IReadOnlyList<EquipmentAffixDefinition> pinnaclePrefixes = shield.PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Pinnacle);
```

## 武器高塔序列词缀库（高塔序列）

- **数据**：`tools/fetch_tlidb_tower_sequence.py` 读取 [tlidb.com/cn/TOWER_Sequence](https://tlidb.com/cn/TOWER_Sequence)「高塔序列」页签的表格（词缀效果 / 来源 / 类型）→ `Core/Data/tower_sequence_affixes.json`（内嵌资源，约 40 KB；刷新：`python tools/fetch_tlidb_tower_sequence.py`，缓存 `tools/.cache/TOWER_Sequence.html`，支持 `--offline`）。
- **规则**（页面「高塔序列」说明）：高塔序列可为**非传奇武器（包括盾牌）**研发，序列是一种特殊词缀、**不替换原有基础词缀**，**每件武器仅可研发一条序列**；研发时每轮给出随机颜色的芯片，所有轮次选完后芯片颜色（**顺序不限**）与目标序列一致即成功；**基础研发 3 枚芯片 → 中阶序列**，**深度研发 4 枚芯片 → 高阶序列**。
- **范围**：**24 条序列（中阶序列 10 + 高阶序列 14）、111 条序列词缀（中阶 51 + 高阶 60）**，适用武器类型 22 种（单手 10 + 双手 9 + 盾牌 3，均为 `EquipmentDatabase` 的装备类型名）。
  - 中阶序列（3 枚芯片）：1|2|6（7 条）· 2|3|4（5）· 3|4|7（5）· 4|5|6（5）· 1|3|5（4）· 5|6|7（5）· 3|6|7（6）· 1|4|7（6）· 1|2|5（5）· 1|2|3（3）；
  - 高阶序列（4 枚芯片）：1|4|5|7（2）· 1|1|1|5（7）· 6|6|6|7（2）· 2|2|2|3（4）· 3|3|6|7（8）· 4|4|5|6（9）· 1|3|5|7（7）· 4|5|5|7（3）· 1|2|3|4（2）· 2|2|2|4（5）· 5|5|6|6（4）· 2|3|5|6（4）· 1|4|6|7（2）· 2|5|6|7（1）。
- **字段**：序列 id = `{mid|high}-{芯片颜色用 - 连接}`（如 `mid-1-2-6`、`high-1-1-1-5`），序列名 = tlidb「类型」列文本（如「中阶序列 1|2|6」）；词缀 id = `tower-sequence.{序列 id}.{modifierId}`（如 `tower-sequence.mid-1-2-6.160401001`）；每条词缀含 `modifierId`、`template`（数值替换为 `#`、`<br/>` → ` / `，如 `额外 #% 主手武器伤害`、`额外 #% 伤害 / 额外 #% 施法速度`）、`text`（多行用 `\n`）、`sources`（适用武器类型，保持页面顺序）。全库 33 条多行效果、86 种文本模板；额外标记按「额外 +N / 额外 N%」写法判定（29 条）。
- **模型**（`TorchlightBuild.Core.Equipment`）：`TowerSequenceAffixDatabase.Default`（`Sequences` / `AllAffixes`、`Find(sequenceId)` / `FindAffix(affixId)` / `FindByModifierId(modifierId)` / `ByKind(kind)` / `AffixesFor(weaponType)`）、`TowerSequenceDefinition`（`Id` / `Name` / `Kind` / `Chips` / `Affixes`）、`TowerSequenceAffixDefinition`（`ModifierId` / `Kind` / `Chips` / `SequenceId` / `SequenceName` / `Template` / `Text` / `Sources` / `IsExtra`）、`TowerSequenceKind` / `TowerSequenceKinds`（中阶序列 / 高阶序列）。
- **已接入「词缀库」页**（第 5 个来源「高塔序列」，111 条）：来源列 = 适用武器类型（如「爪 / 手杖 / 单手锤 / 单手剑 / 单手斧 / 匕首 / 手枪」），词缀名 = 文本模板，效果 = 完整效果文本，档位 = 序列名（如「中阶序列 1|2|6」），标签 `{ 高塔序列, 序列名 } + 适用武器类型`；展开面板标题「序列信息」，列 序列 / 芯片 / 适用武器。
- **尚未接入**：序列词缀尚未映射到 `StatKeys` / `AffixKind`（未折算为可聚合词条），未进入 `AffixLibrary` 与「计算」页；装备页签尚未接入高塔序列的研发 / 选择。完整规则见 [`AGENTS.md`](AGENTS.md) 第 13 节。

```csharp
TowerSequenceAffixDatabase towerDb = TowerSequenceAffixDatabase.Default;
TowerSequenceDefinition seq = towerDb.Find("mid-1-2-6")!;                    // 中阶序列 1|2|6（芯片 1|2|6），7 条词缀
TowerSequenceAffixDefinition claw = towerDb.FindByModifierId("160401001")!;  // 额外 +8% 主手武器伤害（适用：爪 / 手杖 / 单手锤 / 单手剑 / 单手斧 / 匕首 / 手枪）
IReadOnlyList<TowerSequenceAffixDefinition> staffAffixes = towerDb.AffixesFor("法杖"); // 法杖适用的 18 条序列词缀
```

## 传奇装备库（传奇装备与侵蚀词缀）

- **数据**：`tools/fetch_tlidb_legendary_equipment.py` 读取 [tlidb.com/cn/Dagger#传奇装备](https://tlidb.com/cn/Dagger#传奇装备) 这类 **38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」两个页签** → `Core/Data/legendary_equipment.json`（内嵌资源，约 1.1 MB；刷新：`python tools/fetch_tlidb_legendary_equipment.py`，缓存 `tools/.cache/equip/<slug>.html`，支持 `--offline`）。
- **范围**：**338 件传奇装备**（35 个装备类型；灵杖 / 武杖 / 火炮 三个类型页没有传奇装备页签）、**1437 条传奇词缀**（每条含普通档 T1 与侵蚀档 T0 两档，共 2874 个 modifierId，全库唯一）、**47 行占位文本**（24 件装备带占位文本，如 `<随机一条属性词缀>`，没有 modifierId，不进入词缀库页）。
  - 各类型传奇装备数量：爪 4 · 匕首 4 · 单手剑 4 · 单手锤 5 · 单手斧 2 · 法杖 8 · 魔杖 2 · 手杖 1 · 手枪 4 · 双手剑 6 · 双手锤 1 · 双手斧 3 · 锡杖 2 · 弓 5 · 弩 3 · 火枪 2 · 力量头部 16 · 敏捷头部 10 · 智慧头部 13 · 力量胸甲 18 · 敏捷胸甲 9 · 智慧胸甲 21 · 力量手套 15 · 敏捷手套 15 · 智慧手套 13 · 力量鞋子 9 · 敏捷鞋子 15 · 智慧鞋子 12 · 力量盾牌 4 · 敏捷盾牌 3 · 智慧盾牌 3 · 项链 46 · 戒指 27 · 灵戒 2 · 腰带 31。
- **普通档（T1）与侵蚀档（T0）配对**：同一件装备在「传奇装备」页签的词缀是普通档 T1（`tier tier1`），在「传奇装备已侵蚀」页签同一位置的词缀是侵蚀词缀，即对应的 **T0 档**（`tier tier0`）。两个页签的卡片按顺序一一配对（同 slug、同名称、同需求等级、同条目结构、同占位文本）；T1 的 modifierId 末位恒为 1、T0 恒为 0，通常只差最后一位，但页面编号并非总是规整（智慧胸甲「恶劫」第 3 条：T1 `89035311` → T0 `80935310`），所以**按位置配对**而不是按编号配对。侵蚀后文本通常会变强（数值更高，如 求告匕首 `+(90-100)%` → `+(110-150)% 该装备物理伤害`），也可能整句改写（如 恶劫「额外 -25% 恶化持续时间」→ 多一行「+(15-30)% 恶化伤害」；全库 225 条侵蚀后文本模板与普通档不同）。
- **同名多形态**：戒指页有 3 张同名卡片「污秽祝祷」（分别对应灵动 / 聚能 / 坚韧祝福），按页面原样保留为 3 件装备，id 依次为 `unholy-prayer`、`unholy-prayer-2`、`unholy-prayer-3`（slug 均为 `Unholy_Prayer`）。
- **字段**：装备 id = 英文 slug 的 kebab-case（如 `imploration-dagger`），含 `name`（中文名）、`slug`（卡片链接 href，如 `Imploration_Dagger`）、`typeId` / `typeName` / `category`（与装备物品库 38 个类型一致）、`requiredLevel`、`iconUrl`（tlidb CDN）、`sourceUrl`（`https://tlidb.com/cn/{页面}#传奇装备`）、`entries`（按页面顺序：真实词缀 `{ id, t1, t0 }` 或占位文本 `{ placeholder }`）；词缀 id = `legendary.{装备 id}.{T1 modifierId}`（如 `legendary.imploration-dagger.51280411`）；每个档位含 `modifierId`、`template`（数值替换为 `#`、`<br/>` → ` / `）、`text`（纯文本，多行用 `\n`）、`ranges`（`min` / `max` / `percent`）。全库 142 条多行词缀（T0 139 / T1 46，最多 5 行）、29 条纯文本词缀（两档都没有数值项）、T0 共 1826 个数值项 / T1 共 1711 个数值项；额外标记按 T0 / T1 任一档的「额外 +N / 额外 N%」写法判定（220 条）。
- **模型**（`TorchlightBuild.Core.Equipment`）：`LegendaryEquipmentDatabase.Default`（`Items` / `AllAffixes`、`Find(id)` / `FindByName(name)` / `FindBySlug(slug)` / `ByTypeId(typeId)` / `ByCategory(category)` / `FindAffix(affixId)` / `FindAffixByModifierId(modifierId)`（T1 / T0 编号都可以））、`LegendaryEquipmentDefinition`（`Id` / `Name` / `Slug` / `TypeId` / `TypeName` / `Category` / `RequiredLevel` / `IconUrl` / `SourceUrl` / `Entries` / `Affixes` / `Placeholders`）、`LegendaryEquipmentEntry`（真实词缀或占位文本）、`LegendaryAffixDefinition`（`Id` / `ItemId` / `T1` 普通档 / `T0` 侵蚀档 / `Tiers`（由好到差 T0 → T1）/ `BestTier` = T0 / `Template` / `Text` / `IsExtra` / `WordingChanged` / `FindTier` / `MatchesModifierId`）、`LegendaryAffixTier`（`Tier` `1` / `0`、`TierLabel` T1 / T0、`IsCorroded`、`ModifierId`、`Template` / `Text` / `Lines` / `Ranges`）。
- **已接入「词缀库」页**（第 6 个来源「传奇装备」，1437 条）：来源列 = `{装备类型} · {传奇装备名}`（如「匕首 · 求告匕首」），词缀名 = 侵蚀档（T0）文本模板（如 `#% 该装备物理伤害`），效果 = 侵蚀档文本，档位 =「2 档（T0 侵蚀最好）」，标签 `{ 传奇装备, 装备类型, 传奇装备名 }`；展开面板两档：`T0 侵蚀`（侵蚀词缀）→ `T1`（普通词缀），标题「档位数值（由好到差）」；额外标记按 T0 / T1 任一档判定（220 条）。
- **尚未接入**：传奇词缀尚未映射到 `StatKeys` / `AffixKind`（未折算为可聚合词条），未进入 `AffixLibrary` 与「计算」页；装备页签尚未接入传奇装备的选择 / 侵蚀。完整规则见 [`AGENTS.md`](AGENTS.md) 第 14 节。

```csharp
LegendaryEquipmentDatabase legendaryDb = LegendaryEquipmentDatabase.Default;
LegendaryEquipmentDefinition dagger = legendaryDb.Find("imploration-dagger")!;        // 求告匕首（匕首 · 需求等级 30），5 条词缀
LegendaryAffixDefinition first = dagger.Affixes[0];                                    // legendary.imploration-dagger.51280411
string normal = first.T1.Text;                                                         // +(90-100)% 该装备物理伤害（T1 普通档）
string corroded = first.T0.Text;                                                       // +(110-150)% 该装备物理伤害（T0 侵蚀档）
LegendaryAffixDefinition byCorrodedId = legendaryDb.FindAffixByModifierId("51280410")!; // 用侵蚀档 modifierId 也能查到同一条词缀
IReadOnlyList<LegendaryEquipmentDefinition> belts = legendaryDb.ByTypeId("belt");      // 腰带 31 件传奇装备
```

## 角色与英雄特性（角色页）

- **布局**：上排 2 : 3 —— 左侧角色大图（整张图片即「更换角色」按钮，下方为描述 / 角色等级 1 ~ 100，超出重置 90）；右侧「追忆选择」（槽位 0 为追忆复苏基础特性追忆槽，开启后可编辑；1 / 2 / 3 为本源的追忆 / 守己的追忆 / 奋进的追忆；点击追忆图标弹出编辑弹窗，设定稀有度（稀有 30 / 卓越 40 / 至臻 50，等级随稀有度绑定且不可修改，默认至臻 50 级）、词缀与 roll 值，每个追忆 1 基础 + 2 固有 + 2 随机词条）。**「追忆属性」已从原左栏整合进追忆卡**（标题 + 数量角标 + 汇总胶囊列表，无词条时显示空状态）。下排整行是**所有英雄统一的英雄特性**：左节点图 + 右 380 宽当前特性详情；原左栏「已选择的特性」已删除，空间全部并入特性面板。不提供左右切换角色按钮，也不在界面编辑力量 / 敏捷 / 智慧。
- **选择英雄特性弹窗**：点击角色大图打开，遮罩覆盖整页（`Grid.RowSpan=3`），弹窗框上下铺满（`VerticalAlignment=Stretch`、`Margin=0,16`，不再限制 620 高）；标题居中 + 右上角关闭，按角色行分组显示该角色的特性卡片（头像 + 简称序号「枪 I / 枪 II / 枪 III」+ 金色特性流派名），当前特性绿色边框 + ✓，支持按角色名 / 特性名搜索；无匹配提示；点卡片切换角色并自动关闭。不显示「已适配 / 计划中 / 不适配」文字。
- **统一节点图 + 星系星图底**：所有英雄的底图统一为蓝色渐变（`#1F2F5A → #182446 → #111931`）+ 以基础特性节点为核心恒星的星系底图：三层椭圆星轨、两条大弧线、紫 / 蓝 / 金径向光晕、白色星点与金色星芒；旧三列中央徽章与固定左侧星图已移除。节点与连线沿用树状英雄的 `TreeTraitButtonStyle`（圆形图标、基础特性金色边、选中 ✓、锁定压暗）和 3px 连线（选中路径金色）。底图元素位于节点与连线之后且不参与命中测试。右侧详情展示当前查看特性的名称、需求等级 / 组规则、特性等级构成、状态与当前等级效果行，底部附机制交互提示。
- **非树状特性（普通英雄 25 个，含宾2「创想鬼才」）**：分**四个互斥选择** —— 需求等级 1 / 45 / 60 / 75，每组只能选一个；基础特性默认激活；角色页载入英雄时默认每组选第一个可激活特性；45 / 60 / 75 组分别由本源的追忆 / 守己的追忆 / 奋进的追忆激活（未携带对应追忆则该组未激活）；唯一候选组自动选中且不可取消；界面徽标显示「已激活 X / 4」。新节点图以底部基础特性为根，三组分支标签显示「45级 / 本源」「60级 / 守己」「75级 / 奋进」，候选节点按组人数呈扇形分布（最多 5 个）并以同一套连线连接；**点击仍走原 `HeroTraitSelection`：同组替换、已激活可取消、锁定只查看详情，宾2 的 3 / 5 / 5 候选组完整保留，不改变其四选一流程。**
- **树状特性（3 个特殊英雄）**：赛琳娜 · 与深海共舞、尤加 · 最终之人、希雅 · 众神之伟智。**每携带一个追忆特性天赋点 +1**，根节点默认激活，其余节点每个消耗 1 点，必须先点亮全部前置节点；取消节点会级联取消其所有已点亮后代；节点受角色等级限制。右侧详情按所点节点显示，规则与改动前一致。
- **特性等级（由对应追忆决定，界面不可手动选择）**：按需求等级一一对应（树状与非树状通用）—— 45 级特性 ↔ 本源的追忆、60 级 ↔ 守己的追忆、75 级 ↔ 奋进的追忆；每个追忆只影响对应那一档特性；基础特性由追忆复苏开启的基础特性追忆（0 号槽）提供等级。每个特性的等级 = **基础 1 级** + 对应追忆的加成：追忆等级 30 级 +1、50 级再 +1（稀有 / 卓越 +1、至臻 +2），该追忆词条若有「英雄特性等级 +2」则再 +2；等级决定显示该特性哪一档效果文本（不超过该特性最高档），基础特性达到 5 级触发「人造月亮」。
- **英雄特性数值（先实现狂人1·怒火）**：特性文本仍以 `Lv.N` 词条列在「计算」页右栏，但不参与通用词缀解析；怒气 / 暴气状态、每点怒气增伤 / 移速 / 暴击值、暴气双倍、基础特性每角色等级爆裂增伤、义愤填膺怒气回充 / 爆裂消耗、顾此失彼非爆裂惩罚与爆裂增伤、尽情挥发攻速转爆裂冷却、暴怒原罪范围 / 范围转爆裂伤害、人造月亮冷却回复均进入计算。角色页怒火标题右侧提供怒气输入与「暴气中 / 未暴气」开关，仅在狂人·怒火显示。
- **爆裂特殊技能**：不占技能栏位，可在「计算」页「特殊技能」下拉中选择（无 / 爆裂）；基础等级 20，340% 武器伤害（双持取两把武器平均），3 米范围，标签为攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷；技能等级超过 20 级后按 21~30 级每级 ×1.10、31 级起每级 ×1.08 叠乘提供额外增伤；可享受「全部技能等级」、主动 / 被动 / 辅助类型及匹配标签的「XX技能等级」加成。计算页增加爆裂技能等级、单次期望伤害、冷却、触发频率、范围加成、DPS 与怒气收支行。
- **狂人2·怒影**：基础特性（每 5 点有效怒气 +1% 攻速、暴气双倍怒气收益与 +20% 移速 / +45% 范围 / 额外增伤、Lv.5 人造月亮双倍几率）与 45/60/75 六条特性接入计算；愠怒之灵完全继承玩家本体，输出玩家 / 灵体 / 合计 DPS、覆盖率与怒气收支行。角色页新增已损生命、暴气持续、最近 4 秒获得怒气与专属追忆复苏开关（目击星坠的荒原 / 先古憎恶）；「最近」统一为 4 秒。具体规则与限制见 AGENTS.md 第 7.4 节。
- **追忆复苏基础特性槽**：点击追忆卡右上「追忆复苏」后，0 号槽可安装第四个追忆（当前使用「人造月亮：本源」）；基础 / 随机词缀数值 -60%，固有词条不缩放；其特性等级加成作用于基础特性，至臻 50 级 + 固有「英雄特性等级 +2」可把基础特性推到 5 级并触发人造月亮。

重新抓取英雄数据（需要联网，缓存位于 `tools/.cache/`，已忽略提交）：

```bash
python tools/fetch_tlidb_heroes.py
```

## 天赋页

- 数据：`tools/fetch_tlidb_talents.py` 从 [tlidb.com/cn/Talent](https://tlidb.com/cn/Talent) 抓取 30 块天赋板（**6 块「……之神」基础板 + 24 块进阶板，排除新神 / 冥王**）→ `Core/Data/talents.json` + `Assets/Talents/talent_*.png`（30 张头像）；`tools/fetch_tlidb_talent_trees.py` 解析各天赋板详情页内嵌 SVG 的节点 / 连线 / 核心天赋，写入 `talents.json` 的 `tree` 字段，并生成 `Assets/Talents/Nodes/*.png`（121 张节点图标）与 `Assets/Talents/Core/*.png`（132 张核心天赋图标）。
- 规则：玩家共有 **4 个天赋板槽位**。**1 号槽位只能选择 6 块「……之神」**（巨力之神 / 狩猎之神 / 知识之神 / 征战之神 / 欺诈之神 / 机械之神）；**2 ~ 4 号槽位从 24 块进阶板中选择**（每块「……之神」对应 4 块进阶板：传承 / 侍者）。
- 天赋点：**等级 − 1 + 16**（1 级 16、90 级 105），4 块板共享总池；每给节点加 1 点消耗 1 点，核心天赋不消耗点数。
- 加点：每块板 7 列 × 5 行（列对应刻度 `0 / 3 / 6 / 9 / 12 / 15 / 18`）；本板已投入点数达到节点所在列门槛、且前置节点已投入 ≥ 1 点时才能加点；小型天赋（白，最多 3 点）无前置，中型天赋（蓝紫，最多 3 点）与传奇中型天赋（金，最多 1 点）需前置；减点时不能留下依赖它的后续节点，也不能让本板点数跌破其他已加点节点的门槛。
- 核心天赋：基础板 6 个（12 点组 3 个 + 24 点组 3 个），进阶板 4 个（24 点组 4 个）；本板点数达到门槛后可任选组内 1 个（可随时切换 / 取消），跌破门槛自动清空。
- 界面：左侧「总览 + 天赋点 已用 / 总 + 4 个槽位（未选择显示 +，已选择显示头像 + 名称）」。
  - 任一槽位为空时，右侧显示与 2 ~ 4 号槽位样式一致的选择界面（按所属之神分 6 列，列头 = 神头像 + 神名）：**1 号槽位每列只有该「……之神」1 张卡**（只能选 6 块「……之神」，副标题「基础天赋板 · 主要属性」）；**2 ~ 4 号槽位每列 4 张进阶板卡片**（徽记头像 + 名称 + 流派标签 + 传承 / 侍者）；底部提示「选择任意一个天赋板」；
  - 选定后右侧显示该天赋板的真实天赋树：顶部为天赋板头像、「{天赋板名} · 当前天赋板已加 N 点天赋」与「重选（回选择界面）/ 清空（仅重置加点）」，下方 `0 / 3 / 6 / 9 / 12 / 15 / 18` 刻度进度与 `Viewbox` 缩放的 960 × 628 画布（顶部核心天赋 + 节点 + 连线）。**没有投入点数的节点置灰**、右下角角标显示 `0/可点次数`（如 `0/3`、`0/1`）；已投入节点按类型着色（白 / 蓝紫 / 金）并带光环，角标显示 `已投入/可点次数`；两端都已投入的连线金色发光；**未选中的核心天赋同样置灰**（选中后恢复彩色 + 金色光环）；**左键节点加点、右键节点减点**，点击核心天赋选择 / 取消。
  - 角色等级变化导致总点数不足时，按全局加点顺序撤回最近投入的点数，核心天赋随门槛不足自动清空。
- **天赋词缀库**（`TorchlightBuild.Core.Talents.TalentAffixLibrary` / `TalentAffixDefinition`，挂在 `TalentDatabase.Affixes`）：把 30 块天赋板的全部天赋点派生为天赋词缀，不另存数据文件（直接取 `talents.json` 的 `tree.nodes` / `tree.coreTalents` 的 `description`）—— **天赋树节点 882**（小型 395 / 中型 285 / 传奇中型 202）+ **核心天赋 132** = **1014 条**。每个天赋点一条词缀：id = `talent.{天赋板id}.{节点id}`（如 `talent.God_of_Might.n-2-0`、`talent.God_of_Might.c-12-0`）；含板名 / 节点名（节点为 小型天赋 / 中型天赋 / 传奇中型天赋，核心天赋为专名如「淘汰」）/ 类型（`TalentAffixKind`：Small / Medium / Legendary / Core）/ 门槛与上限（节点：列门槛 + 上限 3 / 1 点；核心：12 / 24 点核心）/ 效果文本 `Text` / 效果词条行 `EffectLines`（去掉整行括号备注「（神格生效上限：1）」）/ 标签 `{ 天赋, 天赋板名, 类型名 }` / `IsExtra`（含「额外 +N / 额外 N%」写法，141 条）。已接入「词缀库」页（见下文「词缀库」页，第 3 个来源）。
- **尚未接入**：节点与核心天赋的效果文本尚未折算为可聚合词条，未进入「计算」页。

## 神格页（神格石板与冥王神格）

> 数据来源：[tlidb.com/cn/Divinity_Slate](https://tlidb.com/cn/Divinity_Slate)（编年史「神格石板」页）、6 个非传奇类型详情页、7 个传奇神格石板详情页、现有 `talents.json` 的天赋板归属与 `nether_kings_divinity.json`。抓取脚本 `tools/fetch_tlidb_divinity_slates.py`（缓存 `tools/.cache/`，支持 `--offline`）→ `Core/Data/divinity_slates.json` + `App/Assets/DivinitySlates/*.png`（36 张非传奇底材形状图标 + 7 张传奇石板图标）。原「神格分类」「冥王神格」不再展示独立页面，基础规则、分类数据、核心天赋与冥王 116 条词缀继续保留在 Core 中，作为棋盘词缀编辑 / 复制结算 / 后续计算的底层来源。

- **神格石板基础概念**：在【天赋-新神的造像】中装备，放入棋盘黑色格子后提供天赋 / 效果；占格由形状决定，必须完整落在棋盘内且不重叠。基础规则来自 `Divinity_Slate#神格石板ManualRule` 与「烙印神格石板」：非传奇全域掉落 / 魔方大量掉落，传奇石板（除蛾火燎原之刻）仅魔方掉落，冥王神格石板仅在守夜掉落；烙印 1~3 孔、品质魔法 / 稀有 / 传奇；相关文本仍保留在数据文件中。
- **三大类**：
  - **非传奇神格石板**：6 类（狩猎 / 欺诈 / 知识 / 征战 / 机械 / 巨力之神），每类 6 种四格形状（L1 / L2 / O1 / T1 / Z1 / Z2），每块 4 格，最高 5 条天赋词缀，理论最多 5 条对应天赋中的传奇中型天赋。天赋池合计 930 条（小型 395 / 中型 285 / 传奇中型 250）；135 条传奇中型带「神格生效上限：1」。新神 27 条（tlidb 标为「中型天赋」）按用户确认**改归核心专属**，不再属于非传奇天赋池，也不得出现在小型 / 中型 / 传奇中型槽位。
  - **传奇神格石板**：7 种，效果 / 图标 / 形状 / 「该神格石板生效上限」逐条保留（3 / 3 / 3 / 未标注 / 1 / 未标注 / 1）。形状：星星蛾火 1 格、群星辉陨 2 格直线、神性一角 3 格折角、寰空神隙 6 格直线、神之谱系 7 格、众星归所 8 格、蛾火燎原之刻 1 格。槽位：群星辉陨 4 槽、神性一角 2 槽、神之谱系 4 槽；星星蛾火 1 个「复制方向」槽（上 / 下 / 左 / 右四选一）；寰空神隙 1 个「复制方向」槽（左 / 右二选一）；蛾火燎原之刻 / 众星归所没有手动槽位。核心天赋只能出现在「神之谱系」。
  - **冥王神格石板**：审判 / 侵染 / 放逐直接放在棋盘；每名角色最多 1 枚，每枚 3 个可编辑的冥王天赋点孔位（116 条）。审判固定占 (1,1)/(1,4)/(4,1)/(4,4) 四个标记位置中的三个，默认缺左下（左上 / 右上 / 右下），点击已放置石板可切换缺格；侵染 3 格直线、放逐 3 格斜线，随图标形状旋转。
- **核心天赋**：190 条（原有 163 + 新神 27 条改归核心），其中 141 条「神格生效上限：1」、49 条无标注；按来源分组：新神 36、无分组 22、其余按职业 / 神。`coreLevel`：12 → 一级 18 条、24 → 二级 114 条、22 条棱镜特殊核心按二级记录（合计二级 136 条）、新神 36 条未标层级（null，一级 / 二级核心槽位均可选取）。新神 36 条（9 条原名核心 + 27 条改归）只能进入一级 / 二级核心槽，不能进入任何小型 / 中型槽。
- **数据模型（`Core/Divinities/`）**：
  - `DivinitySlateDatabase`：`Rules` / `Shapes`（6）/ `NonLegendaryTypes`（6）/ `NonLegendaryTalents`（930）/ `ExtraTalents`（27，皆核心）/ `CoreTalents`（190）/ `LegendarySlates`（7）/ `NetherKingTypes`（3）/ 冥王 116 条；总数 930 + 190 + 116 = 1236 不变。
  - `DivinitySlateTalentDefinition`：`Kind` / `Text`（保留换行、剥离上限标记）/ `Cap` / `CoreLevel` / 天赋板 / 神 / 类别 / `IsExtra` 等。
  - `DivinitySlateShape` / `DivinitySlateShapeRotations` / `DivinityBoardLayout`（24 格）/ `DivinitySlateBoard`（`TryPlace`、`TryReplaceShape`、`CanMove`、`TryMove`、移除 / 清空 / 占用查询）。
  - `DivinityNetherSlateShapes`：审判标记位置、三选四形状、固定锚点、默认缺左下；侵染 / 放逐图标形状旋转。
  - `DivinitySlateAffixRules`：非传奇 5 槽；群星辉陨 4 槽；神性一角 2 槽；神之谱系 4 槽；冥王 3 槽；星星蛾火 1 个复制方向槽（四向）；寰空神隙 1 个复制方向槽（仅左 / 右）；蛾火燎原 / 众星归所 0 手动槽。
  - `DivinityAffixReference` / `DivinityCopyDirection` / `DivinityCopyResolver`：复制结算输入与结果（手动 / 复制 / 是否生效 / 来源）；`NetherKingDivinityAffixDefinition.Cap` 解析 7 条上限。
  - `NetherKingDivinity*` 与 `NetherKingDivinityLoadout` 保留为底层数据（3 孔位装载模型不再有独立 UI）。
- **神格摆放（`DivinitySlatesView` / `DivinitySlatesViewModel`）**：
  - 单页布局：左侧 528 × 528 DIP 棋盘 + 清空 + 状态；右侧选择区改为「大类 → 对应天赋 / 传奇种类 / 冥王类型 → 形状」联动下拉；**选定形状后，详情预览图标按该朝向 / 角度即时旋转（左右镜像型使用各自原图标）**；形状下拉含朝向（非传奇六种底材旋转去重、传奇与侵染 / 放逐按图标旋转、审判四种缺格）。
  - 点击空格放置；传奇按 `EffectCap` 限制同名；冥王每名角色 1 枚；选中审判时四个候选格紫色描边；可点击按钮按当前缺格放置审判。
  - **拖动已放置石板**：按住已放置石板的任一格拖动，实时显示目标格预览（合法金边 / 重叠或越界红边）；松开时合法则直接移动并保留词缀，重叠 / 越界自动退回原位并在状态栏提示；点按但不拖动仍打开操作弹窗。`DivinitySlateBoard.CanMove` 负责预览校验，`TryMove` 负责提交；旋转后的锚点可落在非黑色格上，从而贴边放置。 
  - **点击已放置石板**：操作弹窗列出效果 / 描述、生效上限、已选词条（复制方向槽、手动词条、复制结果与无效原因）；有手动槽位时显示「编辑词条」；审判另有四个缺格按钮；复制类石板无手动槽位。
  - **词条编辑弹窗**：槽位列表按规则过滤候选；搜索（效果 / 来源 / 分类 / id）、清空当前槽位；候选来自 930 条非传奇天赋 / 190 条核心天赋 / 116 条冥王词缀；核心槽按 `coreLevel` 限制（新神 36 条 null 可进一 / 二级核心槽）；非传奇 / 传奇 / 冥王的词缀「神格生效上限」跨棋盘按词条 id 统计并拦截超限；星星蛾火方向槽只提供四个方向；寰空神隙方向槽只提供左 / 右。
  - **已装备词条总览**：右上方「已装备词条」下拉（全部已装备石板 / 非传奇 / 传奇 / 冥王）+「展开明细」；展开面板替换右侧选择区而不增加页面高度，按石板分组列出已选词条、复制方向、复制结果、来源与「已复制但无效（上限 N）」状态；数据随棋盘 / 词条 / 审判位置变化刷新。参照契灵页「已生效增益」下拉交互。
- **复制规则（`DivinityCopyResolver`）**：
  - 星星蛾火：按选中的上 / 下 / 左 / 右方向，复制相邻石板「最后一条已选天赋」；核心天赋不可复制（若最后一条是核心则本次无复制）；无方向选择不复制。
  - 蛾火燎原之刻：自动复制所有相邻（8 向）石板的最后一条已选天赋；核心不能复制；本身没有词条选择。
  - 寰空神隙：按选中的左 / 右方向，复制该侧相邻石板的中型天赋 / 传奇中型 / 至臻冥王天赋；无方向选择不复制。众星归所：复制相邻石板的中型天赋（不含传奇中型）；均不使用核心。
  - 复制出的词条有 `神格生效上限` 时按跨棋盘计数：上限已满仍列为「已复制」，但标记「已复制但无效（上限 N）」；核心天赋不进入复制结果。当前按各石板手动已选词条结算，不做二次递归复制。
- **保留的底层数据**：6 类非传奇 / 6 形状 / 930 非传奇天赋 / 27 新神核心 / 190 核心 / 7 传奇 / 3 冥王 / 116 冥王词缀与分类规则都保留；词缀库来源和 `NetherKingDivinityLoadout` 不删除；原神格分类 / 冥王神格 UI 文件已删除。
- **目标用户**：只要求玩过游戏的玩家能理解，直接使用游戏术语（神格石板 / 神之谱系 / 一级二级核心天赋 / 星星蛾火 / 蛾火燎原 / 神格生效上限等），不添加面向未玩过玩家的新手说明或降级布局。

## 契灵与命运（契灵页）

- **数据来源**：`tools/fetch_tlidb_pactspirits.py` 从 [tlidb.com/cn/Pactspirit](https://tlidb.com/cn/Pactspirit) 列表页与 114 个战斗契灵详情页抓取 → `Core/Data/pactspirits.json` + `Assets/Pactspirits/*.png` + `Assets/ContractNodes/*.png`（183 条 = 战斗 114 + 掉落 69；战斗契灵类型：攻击 39 / 法术 18 / 召唤 15 / 生存 15 / 持续 12 / 火焰 / 冰冷 / 闪电 / 腐蚀 / 灵药各 3；稀有度各 61）。每个战斗契灵详情页解析出 16 个契约盘节点（10 个增益：内环 6 / 中环 3 / 外环 1；1 个未定宿命槽位；5 个由未定宿命解锁的命运槽位），节点图标 166 张（64×64）。`tools/fetch_tlidb_destinies.py` 从 [tlidb.com/cn/Destiny](https://tlidb.com/cn/Destiny) 抓取 → `Core/Data/destinies.json` + `Assets/Destinies/*.png`（193 条 = 小型宿命 51 / 中型宿命 42 / 天命 46 / 双生天命 53 / 未定宿命 1）。帮助手册参考 `Pactspirit`、`Drop_Pactspirit`、`Regular_Pactspirit_Setting`、`Destiny_Type`、`Undetermined_Fate`；SS7 官方说明还确认可同时结契 3 个掉落契灵与 3 个战斗契灵。
- **契灵规则**：每名角色可同时结契 3 个战斗契灵、3 个掉落契灵；掉落契灵仅做数据录入，不进入战斗槽位。每个战斗契灵包含概述、进攻强化与升阶奖励；选择后默认点亮专属契约盘全部 10 个增益节点，不维护点数预算，也不提供手工录入节点。原始词条（进攻强化 / 升阶奖励）始终生效，不会因单个节点被命运替换而失效。
- **页面结构（战斗契灵与命运均整合在契约板页）**：子页签只剩「契约板」与「掉落契灵」。契约板改为三列等宽卡片（每个战斗槽位一张，对称排布，不再使用游戏内三叶连线画布）；卡片头部为契灵头像 / 名称 / 稀有度 / 类型 / 已安装命运数量及「更换契灵」「清空」按钮，空槽位显示「选择战斗契灵」。选择契灵后自动点亮专属契约盘，按「外环 / 中环 / 内环」分组显示真实节点（外环 1、中环 3、内环 6），每个节点显示图标与名称；点击内环节点或中环节点打开节点弹窗（显示该节点真实效果、安装 / 更换 / 移除对应大小的命运）。
- **搜索与筛选**：战斗契灵弹窗提供「类型」与「稀有度」两组独立标签（类型：攻击 / 法术 / 召唤 / 生存 / 持续 / 火冰电腐蚀 / 灵药；稀有度：魔法 / 稀有 / 传奇），同组和跨组均支持多选；多个标签与搜索框关键词取交集（如 稀有 + 传奇 + 攻击 → 只看稀有和传奇中的攻击契灵）。点击「全部」清空该组选择；掉落契灵页签的稀有度标签同样支持多选。
- **契约盘与未定宿命**：每个契灵卡片内都有一个「未定宿命」区（即对应的大框），由 1 个未定宿命槽位 + 固定 5 个额外命运槽位组成；安装未定宿命前 5 个槽位以「未解锁」占位显示，安装后解锁。5 个槽位中最多 3 个可安装中型命运（天命 / 双生天命按中型计入），其余可安装小型命运；未定宿命扩展槽位上的命运不占用小型 / 中型安装资格。槽位不再让用户选择 1~5 的数量，统一预留 5 个。
- **命运规则（`Core/PactSpirits/Destiny*`、`PactSpiritLoadout`）**：小型宿命资格上限 9、中型宿命 4（天命 / 双生天命均计入中型资格）；每个战斗契灵有 1 个未定宿命槽位，共 3 个。小型命运只能替换**内环**节点；中型命运（含天命 / 双生天命）只能替换**中环**节点；**外环节点永久生效、不可被命运替换**。安装命运只替换对应节点的原本效果，不影响契灵其它节点与基础属性；移除后该节点恢复原效果。未定宿命固定提供 5 个额外命运槽位（最多 3 个中型），这些槽位不占资格。双生天命需同时在任意命运安装位置安装 2 个相同条目才会激活（每种仅生效一次）。移除未定宿命会同时移除 5 个扩展槽位中的全部命运。安装 / 移除 / 更换命运后，节点图标、替换标记与统计即时刷新。
- **已生效增益（整合下拉）**：不再单独占用底部三栏，而是合并进顶部汇总卡片的「已生效增益」下拉框；下拉项为「契灵增益 / 契约盘节点 / 命运增益」，每个选项显示当前摘要，默认只占一行且明细区域收起，点击「展开明细」显示当前类列表，再次点击收起。三类内容分别为：契灵基础效果 + 外环节点（永久生效）/ 内环与中环节点（可替换，被替换的节点仍列原效果但标「已被「…」替换」并灰显）/ 命运（含内环、中环、未定宿命槽位与扩展槽位；双生天命不足 2 个标「未激活」；额外槽位与未定宿命标「不占资格」）。安装或移除命运 / 更换契灵后，下拉摘要、当前列表与展开状态外的统计即时刷新。页面不再显示规则与数据来源说明。
- **图片比例**：契灵图标源图为 232×384（落地 116×192，约 29:48），命运图标源图为 256×256（落地 128×128），契约盘节点图标为 64×64；所有图片均按原比例输出，界面 `Image` 使用 `Uniform`，不强制正方形。`tools/fetch_tlidb_*.py` 中涉及图片保存的函数已统一改为等比缩放，避免再次出现拉伸。
- **尚未接入**：契灵 / 命运的词条文本尚未折算为 `AffixLibrary` 可聚合词条，未进入「计算」页；徽章 / 技能升级等尚未实现。

完整设计约定见 [`AGENTS.md`](AGENTS.md) 7.10。

## 技能库（主动 / 辅助 / 被动）

- 数据：
  - `tools/fetch_tlidb_skills.py` 从 [Active_Skill](https://tlidb.com/cn/Active_Skill) / [Support_Skill](https://tlidb.com/cn/Support_Skill) / [Passive_Skill](https://tlidb.com/cn/Passive_Skill) 与 [Magnificent_Support_Skill](https://tlidb.com/cn/Magnificent_Support_Skill) / [Noble_Support_Skill](https://tlidb.com/cn/Noble_Support_Skill) 列表页及全部详情页抓取 → `Core/Data/skills.json`（约 3.7 MB，内嵌资源）。
  - `tools/fetch_tli_skill_compat.py` 从 TLI Companion 实测数据补充主动 / 被动 `gameTags` 与辅助 `supportNeeds` / `supportExcludes`；华贵 / 崇高专属辅助另按名称前缀写入 `boundSkillId`。
  - 刷新顺序：`fetch_tlidb_skills.py` → `fetch_tli_skill_compat.py`（缓存离线 `--offline`）→ `fetch_tlidb_skill_icons.py` → `dotnet test`。
- 三个技能库（`TorchlightBuild.Core.Skills.SkillDatabase`）：**主动 214 个（1 ~ 21 级）**、**辅助 468 个（普通 155 + 华贵 148 + 崇高 165，1 ~ 40 级）**、**被动 55 个（1 ~ 40 级）**，共 **737 个**。主动技能 21 级数据可用；页面 22 ~ 40 级不收录。
- 标签：`Tags` = 页面列表页原生标签（保持顺序、去重）+ 类型标签 **主动 / 辅助 / 被动**。`GameTags` 为 TLI 游戏数值标签，仅用于辅助兼容规则。
- **辅助兼容规则（`SkillSupportRules`）**：目标为主动 / 被动、辅助必须为 Support；`SupportNeeds` 是需求标签组的 OR（组内标签全部命中），`SupportExcludes` 是排除组（任一组全部命中即不可辅助）；`boundSkillId` 存在时只允许绑定的唯一目标技能（如「爆炎术：焰心（华贵）」只对应爆炎术；「召唤雷霆之灵：辟雷（华贵）」绑定被动召唤雷霆之灵）。数据缺失时回退为页面原生标签「辅助非类型标签全部包含于目标标签」。
- 每个技能包含：`id`、`name`、`kind`、`tags`、`iconUrl`、`simpleText`、`detailsText`、`stats`、`weaponRestriction`、`minionSkills`、逐级 `levels`（`text` + 可选 `damageSummary`）与 TLI 兼容字段（`gameTags` / `supportNeeds` / `supportExcludes` / `boundSkillId` / `supportType`）。
- 固定描述技能：主动 11 个、普通辅助 3 个、华贵 / 崇高专属辅助 313 个（页面为 Tier/name 成长表，不映射 1 ~ 40 级）`levels` 为空，说明保留在 `simpleText` / `detailsText`；`skill.TextAt(level)` 自动回退。被动技能 0 个固定描述。
- 图标：`tools/fetch_tlidb_skill_icons.py` 把 `iconUrl` 下载为 64px PNG 到 `App/Assets/Skills/`（当前 **695 张**）。
- 技能页接入：左侧六边形选主动 / 被动技能、右侧 45 个辅助槽选辅助技能；弹窗支持搜索与「清空该槽」，结果写入 `SkillLoadout`。**选择辅助技能时，如果该行已选主技能，候选只保留 `SkillSupportRules.CanSupport` 通过的辅助**；未选主技能时显示全部辅助。弹窗提示会显示当前筛选依据的技能名；标签胶囊计数也只基于当前可用集合。**同一行一组内不可重复**（本组已用卡片置灰 +「本组已用」）。**切换主技能时保留仍兼容的辅助并清理不兼容的辅助**；清空主技能连带清空本行辅助。**华贵 / 崇高专属辅助按 `boundSkillId` 只对唯一目标技能开放**（部分被动召唤专属则绑定被动技能）。
- 能量：上限 = 430 + 角色等级；已用 = 已装配辅助技能按槽位累加（主动行 0 / 10 / 15 / 50 / 100，被动行 10 / 10 / 15 / 50 / 100）。
- 尚未接入：辅助的第 3 / 第 5 固定辅助栏位限制暂未在装配层强制；技能等级、节点解锁、技能数值与计算页词缀列表尚未接入。完整规则见 [`AGENTS.md`](AGENTS.md) 第 10 节与 7.6。

## 基础数值与公式（生存 / 伤害 / 机动）

> 完整规则、口径与假设见 [`AGENTS.md`](AGENTS.md) 第 6 节；常数集中在 `src/TorchlightBuild.Core/GameConstants.cs`。

**伤害（三类点伤）**

- 攻击：基础点伤 / 基础暴击值 / 基础攻速来自武器；法术：三项来自技能（暴击值默认 500）；持续点伤：基础值为每秒伤害，**不暴击、不乘速度**。
- 属性乘区 = `1 + 0.5% × 技能主属性点合计`（多主属性先叠加）；暴击前伤害 = `基础点伤 × 属性乘区 × (1 + 增伤%) × (1 + 更多伤害%)`。
- 最终暴击值 = `(基础暴击值 + 固定加成) × (1 + 暴击值提高%)`，实际暴击率 = `最终暴击值 ÷ 10000`（100 暴击值 = 1%，上限 100%）；暴击伤害默认 150%；暴击期望乘区 = `1 + 暴击率 × (暴击伤害 − 1)`。
- 攻击 / 法术：速度 = `基础速度 × (1 + 速度提高%)`，输出间隔 = `1 ÷ 速度`，DPS = `期望单次命中 × 速度`。移动速度 = `6.5 × (1 + 提高%)` 米/秒。

**生存**

- 最大生命 = `(50 + 13 × (等级 − 1) + 额外生命) × (1 + 生命提高%)`；最大护盾 = `额外护盾 × (1 + 护盾提高%)`（初始无护盾，受击时护盾先于生命结算）；护盾充能：未受伤 2 秒后每秒 20% 最大护盾。
- 护甲：`护甲减伤率 = 护甲 ÷ (0.9 × 护甲 + 3000 + 300 × Min(敌人等级, 90))`，上限 80%；非物理伤害只生效 60%。
- 抗性：基础 0，上限默认 60%，可由「抗性上限提高」升至最高 90%。
- 闪避：`闪避值 = 2 × (等级 − 1) + 额外闪避值`；`闪避率 = 1 − 敌人命中 × 1.15 ÷ (敌人命中 + 0.5 × 闪避值^0.75)`，上限 75%；法术伤害的闪避值额外降低 40%；敌人命中按等级查 tlidb Monster 表（130 ~ 680）。
- 返还：生命 / 护盾返还上限均 30%，间隔 0.5 秒（互相独立）。
- 等效生命：物理击中 / 元素法术 / 持续伤害三条口径见 `AGENTS.md` 6.3。

**待校准**：怪物护甲逐级表 tlidb 未公开，当前按 1 级 0 → 90 级 27273 线性插值（占位）。

## 路线图

- [x] 技能库数据：主动 214（1 ~ 21 级）/ 辅助 468（普通 155 + 华贵 148 + 崇高 165；1 ~ 40 级）/ 被动 55（1 ~ 40 级），页面原生标签 + 主动 / 辅助 / 被动标签（`skills.json` + `SkillDatabase` + 695 张图标）
- [x] 技能辅助过滤：按主技能 TLI 实测标签需求 / 排除组筛选可用辅助；华贵 / 崇高专属辅助绑定唯一目标技能；切换主技能清理不兼容辅助
- [x] 技能页技能选择：左侧六边形选主动 / 被动技能、右侧辅助槽选辅助技能，弹窗按名称 / 标签搜索、可清空该槽（`SkillLoadout`）
- [x] 技能页美化与规则：同一行技能为一组、组内辅助技能不可重复（弹窗置灰「本组已用」）；右上角能量 = 已用 / 上限（上限 = 430 + 角色等级；主动槽 0 / 10 / 15 / 50 / 100，被动槽 10 / 10 / 15 / 50 / 100）
- [x] 技能页辅助技能图标与同一行主动 / 被动技能一致：六边形底 / 发光与图标尺寸同主技能（主动蓝、被动红），高亮态同为 32 × 32 图标
- [x] 天赋树数据与加点：30 块板真实天赋树（tlidb 详情页 SVG 解析节点 / 连线 / 核心天赋 + 节点与核心图标）、天赋点 = 等级 − 1 + 16 共享总池、列门槛 / 前置 / 核心天赋点选（12 / 24 组，互斥、跌破清空）/ 减点合法性 / LIFO 裁剪，界面左键加点右键减点
- [x] 天赋页调整：1 号槽位选择界面与 2 ~ 4 号槽位样式统一（仅 6 块「……之神」）；未投点节点与未选中核心天赋置灰；节点角标始终显示「已投入 / 可点次数」（未投入 0/3、0/1）
- [x] 角色页默认：英雄特性默认选择第一个（普通英雄每组第一个 / 树状按定义顺序补满）；追忆默认至臻 50 级
- [x] 装备页三栏界面：左侧已装备 10 槽位图标下拉框、中间装备库（装备 / 移除）、右侧装备新增（分类筛选 + 装备物品库 38 件 + 新增按钮加入装备库）
- [x] 装备物品库数据：tlidb Craft 页 38 种装备类型的基础装备 + 785 条基础词条（`equipments.json` + `EquipmentDatabase`，含档位 T0~T2 与数值项）；装备页签 / 计算页接入待后续（基础词缀已随装备词缀库显示在词缀库页）
- [x] 装备词缀库数据：tlidb 38 个装备详情页「打造」页签的全部词缀（前缀 713 / 后缀 684 的全部 T 阶 + 基础词缀 785 + 侵蚀基底 352；`equipment_affixes.json` + `EquipmentAffixDatabase`，含初阶 / 进阶 / 至臻词缀库与 Lv / Wt）；已接入词缀库页（「装备词缀」来源，2534 条）；装备页签打造词缀 / 计算页接入待后续
- [x] 天赋词缀库数据：天赋 tab 30 块天赋板的全部天赋点（天赋树节点 882 + 核心天赋 132 = 1014 条）派生为天赋词缀（`TalentAffixLibrary` / `TalentAffixDefinition`，挂在 `TalentDatabase.Affixes`），已接入词缀库页（「天赋词缀」来源）；尚未折算为可聚合词条、未接入计算页
- [x] 武器高塔序列词缀库数据：tlidb 高塔序列页 TOWER_Sequence 的 24 条序列（中阶 10 + 高阶 14）+ 111 条序列词缀（`tower_sequence_affixes.json` + `TowerSequenceAffixDatabase`），已接入词缀库页（「高塔序列」来源，第 5 个来源）；装备页签研发 / 选择与计算页接入待后续
- [x] 传奇装备库数据：tlidb 38 个装备类型详情页「传奇装备」「传奇装备已侵蚀」页签的 338 件传奇装备（35 个装备类型）、1437 条传奇词缀（每条含 T1 普通档 + T0 侵蚀档两档）与 47 行占位文本（`legendary_equipment.json` + `LegendaryEquipmentDatabase`），已接入词缀库页（「传奇装备」来源，第 6 个来源，1437 条）；装备页签选择传奇装备 / 侵蚀与计算页接入待后续
- [x] 计算页秒伤：左侧六个平级分类（核心 / 生存 / 击中 / 持续 / 召唤物 / 其他，持续 / 召唤物 / 其他为占位）；核心「输出」行改为「秒伤」= Σ 各元素 [ 基础点伤（含元素专项普通增伤）× 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区（按技能类型与元素筛选 + 双倍几率）× 承伤系数 × 暴击期望 ]（`DpsCalculator`），点击查看四卡 + 逐元素表 + 词缀来源明细；击中分组新增「每秒攻击速度」「攻击暴击率」「攻击暴击伤害」行，攻击技能隐藏法术暴击行、法术技能隐藏攻击暴击行
- [ ] 技能等级、节点解锁与技能数值接入计算页 / 词缀库 / 伤害计算
- [ ] 物品模型：各物品由 `RolledAffix` 列表构成并带容器标签
- [ ] 词条库接入计算层（用 `AffixTotals.Apply` 产出最终属性）
- [x] 契灵页整合：战斗契灵 / 掉落契灵数据、三列对称契约盘卡片（外环 1 / 中环 3 / 内环 6 个真实节点 + 未定宿命槽位 + 5 个额外命运槽位）与命运（193 条）；选择契灵后自动点亮全部增益节点；小型命运→内环、中型命运（含天命 / 双生天命）→中环、外环永久生效；未定宿命固定预留 5 个额外槽位（最多 3 个中型、不占资格）；已生效增益按契灵基础 + 外环 / 内环中环节点 / 命运分开统计
- [x] 神格页：24 格【新神的造像】棋盘（528 DIP；非传奇 / 传奇 / 审判 / 侵染 / 放逐；级联下拉、形状朝向、放置 / 移除 / 清空 / 审判四选三 / 传奇生效上限）+ 点击石板编辑词条（非传奇 5 槽、群星辉陨 4 槽、神性一角 2 槽、神之谱系 4 槽、冥王 3 槽；核心天赋层级与神格生效上限校验）；原神格分类 / 冥王神格独立 UI 已删除，相关数据 / 词缀来源保留
- [x] 神格词条与复制结算：已编辑石板弹窗显示已选词条；右上「已装备词条」下拉汇总全部石板词条与复制结果；星星蛾火四方向选择、蛾火燎原全复制、核心不可复制、生效上限已满的复制标记无效
- [ ] 复制链二次结算（复制复制）与棋盘词缀进入计算页仍待后续
- [ ] 追随者页签从占位面板变为可用界面
- [ ] 真实词条数据导入（统一经 `AffixLibrary.Import`）
- [ ] 校准怪物护甲逐级表与逐技能公式；补齐格挡 / 减伤 / 受伤缓冲 / 屏障等未纳入机制

## 声明

本项目为玩家自制模拟工具，与游戏官方无关；游戏内名称与数据的权利归其权利人所有。

## License

[MIT](LICENSE)
