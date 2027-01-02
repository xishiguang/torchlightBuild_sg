# 机制与功能设计档案

从 AGENTS.md 拆出的机制设计、历史补丁与专项口径；仅在实现相关机制时按需查阅。

## 13. 路线图

> 2026-12-27 与 README 路线图及实际代码同步：已完成项已勾选并清理旧注释，未完成项为当前真实待办。

- [x] 整体 UI / 美术重制（暗蓝 / 青绿 / 暖金主题、矢量 Tab 图标、魔纹背景、金边面板、统一页头、全局滚动条 / ToolTip、占位页重绘）
- [x] 角色页布局与英雄特性数据接入（28 个英雄；四选一 / 树状两套规则与界面；追忆 1 / 2 / 3 与追忆复苏基础特性槽）
- [x] 基础数值与公式：生命 / 护盾 / 护甲 / 抗性 / 闪避 / 减伤 / 等效生命 / 充能 / 返还 + 三类点伤 / 属性 / 暴击 / 速度 / 移动速度；怪物护甲 / 抗性减伤与护甲 / 抗性 / 元素穿透
- [x] 计算页：三级展开词缀列表（8 个来源：角色 / 装备 / 天赋 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜）+ 技能选择（实际等级；狂人1 时含爆裂）/ 技能模式 / 计算模式（直击 / 持续 / 召唤物 / 增益）+ 核心 / 生存 / 击中 / 持续 / 召唤物 / 其他 / 免疫指标与四卡明细（持续 21 行已接入，召唤物分组仍为占位）
- [x] 词缀库页签（顶栏右侧，计算左侧）：只读展示 6 个真实来源共 5646 条（追忆 234 + 天赋 1014 + 装备 2534 + 高塔序列 111 + 传奇装备 1670 + 追忆复苏 83），支持关键词搜索与逐词条档位展开；无来源的 13 条通用占位示例词条已从词缀库删除
- [x] 技能库 / 技能页：主动 214 / 辅助 468 / 被动 55；主动 5 组 + 被动 4 组、每组 5 个辅助槽；同组去重、辅助兼容筛选、能量上限 430 + 角色等级；主技能与辅助技能等级可调（默认 Lv.20）
- [x] 技能数值与技能等级接入计算页 / 伤害计算：按实际等级（面板 + 词缀等级，第 17 节）读取技能与辅助文本、点伤 / 倍率；被动激发 / 光环技能效果行进入词缀列表（第 19 节）
- [x] 天赋页：4 槽位真实天赋树（30 块板）、加点 / 减点 / 核心天赋规则、异度棱镜 / 逆像（23 + 1）配置与范围规则；已加点节点 / 核心天赋与棱镜词缀进入计算页词缀列表
- [x] 装备：三栏装备页；627 个具体基底（含固有词条）与 38 类基础装备（785 条基础词条）；打造词缀库 2534 条（前缀 713 / 后缀 684 全 T 阶 + 基础 785 + 侵蚀基底 352）；338 件传奇装备（T1 / T0 + roll）；10 个渴瘾肢体与缝合传奇；高塔序列 111 条；文本解析链路进入计算页
- [x] 神格（24 格棋盘 / 传奇 / 冥王 / 复制结算 / 生效上限）、契灵 / 命运（三槽契约盘 / 未定宿命 / 双生天命）、配置项（祝福 / 神赐 / 怪物 / 伤害幸运与特别幸运 / 麻痹）、BD 导出 / 导入
- [x] 英雄特性计算：已完成「狂人 雷恩 · 怒火」（`Anger`）、「圣枪 卡里诺 · 荣光游侠」（`Ranger_of_Glory`）、「圣枪 卡里诺 · 至暗掠影」（`Lethal_Flash`）、「圣枪 卡里诺 · 战火狂徒」（`Zealot_of_War`）、「狂人 雷恩 · 怒影」（`Seething_Silhouette`）与「神谕者 希雅 · 众神之伟智」（`Wisdom_of_The_Gods`）；选择英雄特性弹窗按 `HeroImplementation.ImplementedHeroIds` 显示「已完成 / 未实现」徽标（第 20 节）
- [x] 新增计算机制：伤害幸运 / 特别幸运 / 暴击幸运、冰结、麻痹（第 16 节）、技能等级额外增伤（第 17 节）、影袭幻影（第 18 节）、光环效果放大光环技能（第 19 节）、投射物霰弹、爆裂（狂人1 时并入选择技能，第 22 节）、爆裂术（追忆复苏「英雄的多谋」500200100 替换爆裂，面板 1166-1944 / 伤害效用 288% / 法术迸发 / 击中触发）
- [ ] 其余 19 个英雄特性的数值计算（完成后在 `HeroImplementation.ImplementedHeroIds` 登记，弹窗自动改为「已完成」）
- [ ] 追随者页签从占位面板变为可用界面（选物品、按标签过滤选词条、选 t 阶、掷值）
- [ ] 计算模式「召唤物」分组与占位行（召唤物空分组；持续模式已于 2026-12-30 接入持续伤体系，见第 51 节）
- [ ] 技能页节点解锁阈值（0 / 10 / 15 / 50 / 100）与可用性 / 能量联动（当前按参考截图固定为样式状态）
- [ ] 尚未建模的条件 / 特殊机制：独行者之靴「拥有 20 级精密 XX 光环」不生成效果行、条件型光环效果与暴虐叠层；异度棱镜条件幻影伤害、乱影匕首攻速触发、冥王「放逐：影袭」、冲锋战吼、幽灵蜂范围；召唤物 DPS（技能等级超 20 级因子已备好未消费）、掉落技能自带等级按词缀等价近似；追忆复苏其余 82 条复苏词缀与守己 / 奋进人造月亮槽、完整怒气时间轴 / 暴气持续时间、爆裂最终伤害未过怪物护甲 / 抗性；格挡幸运 / 额外格挡伤害、几率避免伤害、受伤缓冲、屏障、临时生命、冰结与麻痹之外的异常状态、契灵徽章 / 技能升级
- [ ] 模型迁移：装备 / 天赋 / 神格 / 契灵等词缀统一折算为 `RolledAffix` / `AffixLibrary` 聚合词条（`StatKeys` / `AffixKind`），用 `AffixTotals.Apply` 替换文本解析与 `BuildState` 直接输入；`AffixSeedData` 13 条示例词条已退出词缀库页，仅保留作单元测试夹具
- [ ] 校准：怪物护甲逐级表（当前 1 级 0 → 90 级 27273 线性插值占位）、各技能逐技能公式（含持续 / 召唤物）；逆像映射后的实际数值与淬亮孔位


## 计算页性能优化与后台快照计算规则（2026-12-27）

- **正则与切句缓存（Core `AffixStatCalculator`）**：全部匹配正则必须为 `static readonly`（禁止在循环/匹配器函数内 `new Regex(..., RegexOptions.Compiled)`）；`Calculate` 先通过 `MaterializeSegments` 一次切句并预计算点数倍率得到 `SegmentItem[]` 供全部 24 行复用；各匹配器配字面量预筛（`Has...Text`）；「双倍伤害几率」只扫描一次并共享给双倍几率行与额外伤害加成行；累计按 Flat/Percent/Extra 同序累加保证浮点结果一致。
- **roll 文本与展示缓存**：`EquipmentAffixTier`（构造时 `BuildRollSpans` 预定位各波动括号区间跨度，`TextForValues` 单次 `StringBuilder` 拼接替换，保持原逐区间首个匹配与 `Ranges` 下标语义）、`MemoryAffixTier`（预计算 `_rangeSpans` 与兜底 `_fallbackMinIndex`）不再在渲染时编译正则；`EquipmentAffixChoice.DisplayText`、`MemoryAffixRef.DisplayText`（实例不可变）缓存结果；`EquipmentInstance.LegendaryAffixLines` 按实例缓存并在改档位/候选/roll/`CopyCraftFrom` 时失效。
- **纯快照后台计算**：`CalculatorViewModel` 在 UI 线程只采集不可变输入（`BuildAffixListBuilder.Build`、等级/力智敏/敌人等级、`Skill` 只读引用、`AttackWeaponSnapshot.Capture`），后台线程执行 `CalculatorComputation.Compute`（纯函数组合 `BasicFlatDamageCalculator`/`Life`/`Shield`/`Mana`/`Resistance`/`AffixStatCalculator`/`SurvivalValueCalculator` 的无状态重载，Core 不引用 WPF），完成后回 UI 线程一次性应用；后台任务绝不直接读写 `BuildState` / `EquipmentInstance` 等可变集合。
- **去抖与版本作废**：切到计算页延迟 30ms、页内状态变更去抖 120ms；每次 `ScheduleRefresh` 递增 `_refreshVersion` 并 `Cancel` 旧 `CancellationTokenSource`（旧 CTS 在 `finally` 中 `Dispose`，禁止在 catch/finally 访问可能已 dispose 的 `cts.Token`）；仅当 `version == _refreshVersion && !cts.IsCancellationRequested && _isTabActive` 时应用结果（`finally` 中收起 Loading 也须校验 `version == _refreshVersion`）。切离页签立即 `CancelPendingRefresh()`、收起 Loading 并关弹窗；非计算页 `OnStateChanged` 只记脏不计算。
- **不触发多余重算 / 防循环（必须保持）**：
  - 2027-01-01 已删除「是否显示无关属性」开关与 `IsShowingIrrelevantStats`；`BuildHitItems()` 固定显示全部行（攻击 / 法术暴击与攻速、凋零 / 点燃 / 创伤伤害默认显示），不再做行显隐过滤，仍复用分组实例原地更新并保留右树展开状态。
  - 切换 `SelectedSkill` 立即更新行可见性并在后台刷新「基础点伤」与「每秒施法速度」（修复切技能不更新每秒施法速度的问题），不弹全屏 Loading。
  - **ComboBox 循环防护**：`ApplyComputationResult` 在 `SkillOptions` 内容（SkillId/RowIndex/Level）未变时不得重赋 `SkillOptions`，并把选中项映射回原列表中的已有实例（仅引用变化时才触发 `OnPropertyChanged(nameof(SelectedSkill))`）；`SelectedSkill` setter 忽略非空选项下的瞬态 `null` 回写。否则 TwoWay `SelectedItem` 会因 ItemsSource 实例替换不断回写 null/新项，造成每 ~40ms 一次的自维持重算循环与 Loading 不灭。
- **明细与画刷**：`OpenDetail` 未打开时依赖 `IsDetailOpen` setter 单次刷新（禁止重复调两次 `RefreshDetailContent`）；非生存值明细及时清空 `SurvivalEhpTiles`；明细来源列表使用自带虚拟化的 `ListBox`（`VirtualizingPanel.IsVirtualizing="True"`、`VirtualizationMode="Standard"`、透明容器模板、`AutomationProperties.Name="词缀明细来源列表"`），不要包在无限高度的非虚拟化 `ItemsControl` 里；**每条词缀来源压缩为一行**（`CalculatorView.xaml` 的 `ListBox.ItemTemplate`：来源 · 槽位（`SourceText` + `SlotText`，左）→ 词缀文本（`Text`，星号列、`TextWrapping="NoWrap"` + `TextTrimming="CharacterEllipsis"` 超长省略，悬停 ToolTip 看全文）→ 类型徽标（`KindLabel`）→ 数值（`ContributionText`，右）），所有明细弹窗共用该模板；颜色画刷统一走冻结缓存 `SharedBrushCache`。
- **纯函数重载与测试**：`AffixStatCalculator.Calculate(BuildAffixList, strength, intelligence, dexterity, skill, level)` 与 `BasicFlatDamageCalculator.Calculate(list, skill, level, AttackWeaponSnapshot?)` 供后台与测试复用；回归测试见 `tests/TorchlightBuild.Core.Tests/CalculatorOptimizationTests.cs`（与旧正则参考实现全库档位逐一比对、缓存失效、纯重载与原重载等价），当前全量测试合计 894 项（Debug / Release 均通过）。


## 配置项页签与祝福 / 怪物减伤计算规则（2026-12-27）

- **页签与界面**：`LeftTabs` 末尾 `CreateTab("config", "配置项", new ConfigViewModel(_state))`；`Themes/Templates.xaml` 注册 `ConfigViewModel → ConfigView`；`Controls.xaml` `MainTabContentTemplate` 按 `Key="config"` 切换 `Icon.Config`（滑杆图标定义在 `Art.xaml`）。两栏列宽 `1.25* : 20 : 1*`：**左卡「状态」**（原「自身祝福」改名）——三种祝福压缩为**一行三个选项**（`Grid` 三等分列，每列一行 `CheckBox` + 名称 + `TextBox`（`ConfigNumberBoxStyle` 宽 46）+ 「层」，下方小字 `FocusCapText` / `TenacityCapText` / `AgilityCapText`「上限 N 层」），其下为一行生效汇总 `EffectSummaryText`（已勾选祝福各自效果，用 ` · ` 连接；未勾选时说明保持原样汇总）与规则说明；**右卡「怪物属性」**——怪物护甲与怪物抗性压缩为**一行**（`怪物护甲 [84] 减伤 50%   怪物抗性 [54] % 四系共用`，简述 `MonsterArmorShortText` / `MonsterResistanceShortText`，完整说明 `MonsterArmorSummaryText` / `MonsterResistanceSummaryText` 放 ToolTip 与下方提示行），其下新增「怪物被冰结」勾选行（`IsMonsterFrostbitten`，`MonsterFrostbittenSummaryText` 说明生效口径），再下方为默认值说明与计算口径提示。深底主题复用 `CardStyle`、`InputBoxStyle`、`Brush.PanelInset` 等。
- **祝福层数上限读取词缀列表（`ConfigViewModel`）**：上限 = `BlessingSegmentEvaluator.ComputeCaps(BuildAffixListBuilder.Build(_state))`（基础 4 层 + 词缀列表「+N X 祝福层数上限」（含「+N 所有/全部祝福层数上限」三类同加）合计 × 天赋点数；词缀列表即计算页右栏的 `BuildAffixList`，含已装备装备 / 天赋 / 追忆 / 技能等），再经 `HeroTraitEffectBuilder.AdjustBlessingCaps` 按「公正预言」修正（见第 14 节）。**勾选祝福时**重新读取词缀列表计算上限，并把层数**默认设为最大值（上限）**（写入 `BuildState.XBlessingStacks`）；**手动输入超过上限时立即收敛到上限并回写文本**；层数等于上限时记为「自动」，词缀列表变化（`ConfigViewModel` 订阅 `BuildState` 的 `Memories` / `HeroTraits` / `Equipment` / `Talents` / `Skills` 变更）重新计算上限：自动状态的祝福跟随新上限，手动调低的层数保持不变、仅在上限变低时收敛到上限。`CalculatorComputation.Compute` 内聚能祝福只要勾选即强制取 `EffectiveCaps.Focus`（经 `AdjustBlessingCaps` 修正后的最大层数）参与增伤与满层判定，不依赖快照里可能过期的 `FocusBlessingStacks`；`MaterializeSegments` 同时跳过 `IncludeInCalculation=false` 的行。上限与提示（`FocusStacksToolTip` 等：`0 ~ 上限 N 层；上限 = 基础 4 层 + 词缀合计 ±M`）随上限刷新；`FormatInputTexts()` 在输入框失焦时把非法 / 空文本恢复为标准值。
- **「神赐」区块（`ConfigView` 左卡「状态」内，三种祝福下方 / 生效汇总上方）**：`CheckBox IsChecked="{Binding EnableDivineGift}"`（默认勾选 = 神赐常驻，不按冷却折算覆盖率，仅以 `IsDivineGiftEnabled` 开关是否生效）+「本次消耗聚能祝福」输入框（`DivineGiftStacksText` → `BuildState.DivineGiftConsumedFocusStacks`，默认取聚能祝福上限并随上限跟随 `_divineAuto`，手动输入不超过上限、超过则收敛回写，上限变化时自动态或超限时跟随）+ `DivineGiftCapText`（「默认取聚能祝福上限 N 层」）+ `DivineGiftSummaryText`（未启用 / 常驻生效 + 消耗层数 + 是否达到满层 + 说明轮回 / 告别按消耗层数叠层）。数值口径见第 14 节。
- **BuildState 配置属性与标脏**：`IsFocusBlessingEnabled` / `FocusBlessingStacks`、`IsTenacityBlessingEnabled` / `TenacityBlessingStacks`、`IsAgilityBlessingEnabled` / `AgilityBlessingStacks`（默认全未勾选、层数 0，层数下限 0），`IsDivineGiftEnabled`（默认 `true`）/ `DivineGiftConsumedFocusStacks`（默认 0，下限 0），`IsDamageLuckyEnabled` / `IsDamageSuperLuckyEnabled`（伤害幸运 / 伤害特别幸运，默认 `false`，见第 15 节），`MonsterArmor`（默认 `GameConstants.DefaultMonsterArmor = 27273`，负数归 0、NaN/∞ 回退默认）、`MonsterResistancePercent`（默认 `DefaultMonsterResistancePercent = 30`，允许负值，NaN/∞ 回退默认）、`IsMonsterFrostbitten`（默认 `false`，勾选后启用冰结增伤）、`IsMonsterParalyzed`（默认 `false`，勾选后启用麻痹增伤）、`MonsterParalysisStacks`（默认 `GameConstants.DefaultParalysisStacks = 10`，setter 夹在 1–10 层）。任一变更除自身 `PropertyChanged` 外额外发出聚合 `BuildState.ConfigurationPropertyName`（`"Configuration"`）。
- **必须同步 `CalculatorViewModel.OnStateChanged` 白名单**：计算页标脏按 `PropertyName` 白名单过滤（`Memories`/`HeroTraits`/`Equipment`/`Talents`/`Level`/`Skills`/`ConfigurationPropertyName`）；今后给 `BuildState` 新增影响计算的独立属性时，要么走聚合通知并把常量加入该白名单，要么把属性名加入白名单，否则在配置页修改后不会标脏重算。
- **输入框不跳变**：配置数字框（层数、护甲、抗性）不用 `LevelText` 式「非数字立即重置默认值」；用独立 `...Text` 属性解析合法值即时写 `BuildState`，空串/非法中间态只保留文本，LostFocus 调 `ConfigViewModel.FormatInputTexts()` 恢复标准文本。
- **三种祝福官方机制（勾选读取语义）**：基础上限均 4 层（`BaseBlessingMaxStacks`）。勾选该祝福 = 读取所填层数 N：① 注入基础效果——聚能每层额外 +5% 伤害（`ExtraDamageBonus` 与 `CoreOutput` 各一条 `Kind=Extra` 合成贡献，不同祝福作为不同额外来源独立相乘）；坚韧每层 -4% 受到的伤害（叠乘），折算 `(1 - 0.96^N)*100` 百分点作为 `Kind=Reduction` 贡献并入减伤 `Π(1-r)`，同时在 `SurvivalValueCalculator` 平均承伤系数上乘 `0.96^N`（带来源贡献，来源「配置项 · 自身祝福」）；灵动每层 +4% 攻击和施法速度（普通 `Percent` 加至 `CastSpeedBonus`/`CastsPerSecond`）与额外 +2% 伤害（`Extra`）。② 同时把 `BlessingSnapshot` 交给 `BlessingSegmentEvaluator` 判定该祝福相关条件分段。未勾选 = 不注入基础效果，相关条件词缀保持原有直接汇总口径（向后兼容，默认全关与传 `null` 结果逐行一致）。
- **BlessingSegmentEvaluator 条件分段口径**（仅处理已勾选祝福）：上限 `cap = max(0, 4 + 词缀「+N X祝福层数上限」合计 × 天赋点数)`（排除召唤物/魔灵）；「每有/每/每拥有 1 层 X 祝福」按 `min(stacks, 最多叠加/上限 N 次)` 放大（分段 `StackScale`，在 `CreateContribution` 与基础伤害均值/双倍几率 rawSum 中乘上，UI 明细仍显示 `Multiplier` 天赋点数避免「×N点」歧义；0 层跳过；`每有 1 层 X 祝福上限` 用 `(?!上限)` 排除不误放大）；「至少 N 层 / 拥有 / 具有 X 祝福」在 `stacks < N`（拥有按 1）时跳过；「达到上限 / 层数达到上限 / 处于上限」要求 `cap > 0 && stacks >= cap`。
- **怪物减伤与穿透（`MonsterMitigationCalculator`）**：原始物理护甲减伤 `min(80%, A/(0.9A+30000))`，非物理 `min(80%, 0.6×原始)`；护甲减伤穿透直接从减伤百分点扣除且**可扣至负值**（放大承伤），非物理先乘 60% 再扣穿透；物理承伤因子 `max(0, 1 - 穿透后物理减伤/100)`，非物理 `max(0, (1-穿透后非物理减伤/100)×(1-穿透后抗性/100))`。抗性穿透从对应四系抗性中扣除（允许负抗性），支持元素和腐蚀 / 元素 / 单元素（带不带「抗性」）穿透、倒序「伤害穿透 N% 元素抗性」、「元素穿透」等复合标签；词缀区间取上限 × 天赋点数，排除召唤物/魔灵/智械/宠物分句（共享穿透同时计入对应各系）。
- **冰结效果 / 冰结值与冰结增伤（`FrostbiteSnapshot` + `CalcAffixStatRow.FrostbiteEffect` / `FrostbiteValue`）**：口径按帮助手册——被冰结的敌人基础拥有 10 点冰结值，每 1 点冰结值额外 +1% 受到冰冷伤害；冰结值通过「+N 冰结值上限」词缀增加，最大上限默认 120（超过 100 点触发冰封），词缀列表存在「冰结值可以突破最大上限，最高 200 点」时上限提高到 200（`GameConstants.BaseFrostbiteValue / DefaultFrostbiteValueCap / BreakthroughFrostbiteValueCap / FreezeThresholdFrostbiteValue`）。「其他」新增两行：`FrostbiteEffect` 复用通用百分比行 = `(100% + 普通提高%) × Π(1 + 额外%)`，行值 = 实际 − 100%（净增益），排除周围友军 / 条件 / 冰封等归属文本；`FrostbiteValue` = `min(10 + 通用「+N 冰结值上限」合计, 上限)`，**行值直接显示最终冰结值**，区间取上限、天赋按点数放大，排除「每有…最多叠加」「每 +1 冰结值上限」换算与召唤物归属文本，四卡给出基础 10 / 词缀合计 / 上限（含突破来源）/ 最终值（已封顶或 > 100 冰封会在结果副文本标注）。冰结增伤 = `冰结值 ÷ 100 × 实际冰结效果`（实际冰结效果 = 100% + `FrostbiteEffect` 行净增益），作为**独立额外增伤乘区** `1 + 增伤% ÷ 100`，仅作用于冰霜元素（`BasicFlatElements.Cold`）；`CalculatorComputation.Compute` 读取两行结果构造 `FrostbiteSnapshot` 传入 `DpsCalculator.Calculate`（`IsMonsterFrostbitten` 未勾选时冰结值按 0、乘区恒 ×1），与霰弹有效命中倍率相乘叠加；冰结增伤只在秒伤行 ToolTip、秒伤明细结果副文本、逐元素冰霜行 ToolTip、公式提示与来源列表中体现，不新增展示行。
- **计算页输出组两行常显指标**：「怪物护甲减伤」（`物理% / 非物理%`，色 `#D6A85A`）与「怪物抗性（穿透后）」（穿透后抗性均值，色 `#C478F2`）走 `DetailStatKind.MonsterArmorReduction` / `MonsterResistance` + `MonsterMitigationResult`（不占 `CalcAffixStatRow` 24 行枚举），常显；点击查看四卡明细与穿透来源（共享穿透来源列表按 key 去重）；5 行基础点伤明细 `DetailFormulaHint` 末尾追加对怪承伤参考。
- **后台快照与兼容性**：`CalculatorComputationInput` 末尾新增可选 `Blessings`（`BlessingSnapshot.Capture(state)`）/`MonsterArmor`/`MonsterResistancePercent`，`AffixStatCalculator.Calculate` 与 `SurvivalValueCalculator.Calculate` 的祝福参数均为可选默认 `null`，后台 `Compute` 纯函数内完成祝福与怪物结算。
- **离屏 WPF 验证经验**：不要对未 `Show()` 的 `MainWindow` 做 Measure/Arrange 后渲染（模板/ItemsControl 容器不展开会截出空白且 `ActualWidth=0`）；改为直接 `new ConfigView { DataContext = ... }` / `new CalculatorView { DataContext = ... }` 放进带尺寸与 `Brush.Background` 背景的 `ScrollViewer`（让明细弹窗 ViewportHeight 绑定生效）做 Measure/Arrange/Render。主流程用同步方法 + `Pump(ms)`（`DispatcherFrame` 用 `DispatcherPriority.Input` 结束，避免无限动画导致 Background 优先级饥饿），不要在 `async await` 续体里再嵌套 `DispatcherFrame`（会递归泵帧卡死）；WinExe 无控制台时不要设 `Console.OutputEncoding`，结果写 `result.log` 并配 45s 看门狗。临时工程放在仓库外 `_tmp` 并把 App `Assets` 的 png/ico 作为 `<Resource Link="assets\...">` 链入（否则 `pack://application:,,,/Assets/AppIcon.ico` 找不到资源）。
- 测试：`tests/TorchlightBuild.Core.Tests/ConfigurationTabTests.cs`，合并后当前全量测试 **894 项**（Debug / Release 均通过）。
- **选择技能右侧「计算模式」下拉（仅样式）**：在计算页「选择技能」卡片内改为左右两列（左 `*` 选择技能，右 `172` 计算模式，左间距 10），复用 `CalcSkillComboBoxStyle`；选项 `CalcModeOptions` = 直击 / 持续 / 召唤物（`CalcModeOption(DisplayName)` 记录并重写 `ToString()`，以兼容样式模板里的 `SelectedItem.DisplayName`），`SelectedCalcMode` 默认「直击」**只改 VM 本地字段并通知 UI，不写 `BuildState`、不置 `_isDirty`、不调 `ScheduleRefresh`**；切到「持续」时仅额外更新核心分组中「持续秒伤」行的可见性（第 51 节）。所选技能描述含「每秒造成 X 持续 Y 伤害」时自动默认切换为「持续」模式（`ApplyDefaultCalcModeForSkill`）。
- **计算页左侧六个平级分类**：`CalculatorViewModel.CalculationGroups` 顺序固定为 **核心 / 生存 / 击中 / 持续 / 召唤物 / 其他**（原「输出」分组更名为「击中」）。核心（4 项，依次为 秒伤 / 承伤 / 移动速度 / 技能范围）、生存（12 项）在构造时固定；核心「移动速度」行与明细结果卡显示为「移动速度最终百分比（X.X米/秒）」（`CalculatorViewModel.FormatMoveSpeedDisplay`，如 `0%（6.5米/秒）`、`20%（7.8米/秒）`；百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%，最多两位小数；米/秒保留 1 位小数）；击中分组 `_hitGroup` 在构造末尾（`_otherOutputStats` 等字段初始化之后）以 `BuildHitItems()` 创建，`UpdateOutputGroupVisibility` 只调 `_hitGroup.UpdateItems(...)` 原地更新子项，分组顺序与折叠状态保持不变。**持续** 21 行已接入持续伤体系（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续点伤、创伤 / 点燃 / 凋零点伤、持续点伤、每秒加剧值、加剧效果、额外加剧效果、加剧额外增伤、基础每秒收割时间、收割时间、收割冷却速度、收割系数、创伤 / 点燃 / 凋零层数上限、地面蓄能速度；详见第 51 节），**核心** 分组在「持续」模式下额外显示「持续秒伤」行；**召唤物** 暂为空（展开显示 `CalculatorStatGroupViewModel.EmptyHint`）；**其他** 分组（光环效果 / 魔力封印补偿 / 技能效果持续时间 / 冷却回复速度 / 灵药技能效果 / 充能点数上限 6 行已移至**增益**菜单，普通模式不再显示；增益菜单 = 充能点数 / 持续时间 / 冷却时间 / 每秒恢复生命 / 每秒魔力回复 + 上述 6 行 + 魔灵之源效果）各行已全部接入计算并通过 `LinkedStat` / `LinkedCalcRowMap` 打开四卡明细（神赐冷却回复速度 / 投射物数量 / 冰结效果 / 冰结值 / 麻痹效果等，对应 `CalcAffixStatRow` 新增 9 个枚举，总数 27 → 36）：其中「神赐冷却回复速度」（`CalcAffixStatRow.DivineGiftCooldownRecoverySpeed`，2026-12-27 新增，来自英雄特性「轮回预言」额外 +50% 与「公正预言」额外 -25% ~ -5%，神赐默认常驻、不按冷却折算覆盖率）同属 `(100% + 普通提高%) × Π(1 + 额外%)` 型行（行值 = 实际 − 100%，无普通词缀时为额外乘区净增益，可为负）；其余 4 个通用行 = `(100% + 通用普通提高%) × Π(1 + 额外% ÷ 100)`，数据中声明「上限为 N%」时封顶，**行值 = 实际效果 − 100%**（如 +50% 与额外 +50% → 实际 225%，行值 `125%`）；投射物数量 = `clamp(技能基础投射物数量 + 通用「+N 投射物数量」词缀合计, 技能基础数量, 上限)`，**行值 = 实际数量 − 技能基础数量**，技能基础数量 = 技能描述「基础发射 / 基础分叉出 / 连续发射 / 基础向 N 个目标发射投射物」解析值（未解析到或未选技能按 1）+ 技能自身无条件「该技能 +N 投射物数量」（条件 / 每点 / 上限行不计入；如箭雨 +14 → 15、五彩魔矢 +2 → 3），上限取词缀/技能文本「投射物数量上限为 N」「投射物数量固定为 N」以及「不受投射物数量加成影响 / 投射物数量不会增加」（此时按技能基础数量封顶）的最小值；`StatAffixResult.ActualValue` 保存封顶后的实际投射物数量，供霰弹 / 怒影等下游直接读取（不再用 基础 + 行值 重算，避免封顶 / 固定值失真）。五行仅匹配通用标签（正则前后不得紧邻汉字，排除专属光环 / 封印补偿 / 地面 / 战吼 / 位移 / 召唤物归属与条件、几率文本），区间取上限并乘天赋点数。占位行仍由 `PlaceholderStat(name, accentHex)` 创建，当前仅用于「召唤物」空分组。
- **核心「秒伤」行（原「输出」行改名）**：公式 `秒伤 = Σ 各元素 [ 基础点伤 × 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 冰结增伤（仅冰霜，勾选配置项「怪物被冰结」时生效）× 暴击期望 ]`（`DpsCalculator.Calculate`，纯函数，结果挂在 `CalculatorComputationResult.Dps`）。逐元素口径：① 基础点伤 = `BasicFlatElementResult.FinalValue`（只累加 > 0 的元素），元素专项普通增伤（如「+30% 火焰伤害」「+25% 物理伤害」，`ElementIncreasePercent` / `BonusAppliedReferenceValue`，转化时来源 + 目标元素双加成）已乘入对应元素；② 速度：攻击技能 = `AttackSpeed` 行（每秒攻击速度，武器基础攻速）、法术技能 = `CastsPerSecond` 行（每秒施法速度，技能面板施法速度）；③ 普通增伤% = 通用「伤害」普通%（`DamageBonus` 行）+ 技能类型普通增伤合计（`AttackDamage` / `SpellDamage` 行的 `FlatTotal`，不含额外词缀）+ 所选技能标签匹配的普通标签伤害（`CollectTaggedNormalDamageContributions`，如投射物伤害）+ 当前主技能辅助的普通伤害提高；主属性额外伤害乘区 = 按技能「力量 / 敏捷 / 智慧」标签累加对应 `stats` 属性行 `ResultValue`（基础输入 + 词缀行值）× 0.5% 形成的独立额外乘区，乘入 `extraFactor` 并作为「主属性点转化」贡献展示（魔力封印补偿、异常伤害、穿透/弹射次数均不计入击中 DPS）；④ 额外乘区 = `AffixStatCalculator.ComputeExtraDamageByElement` 按技能类型与元素筛选后的「额外 …伤害」词缀 × 双倍几率独立乘区（`ExtraDamageFilterResult`：通用「伤害 / 击中伤害」全部适用；「攻击伤害」仅攻击技能、「法术伤害」仅法术技能；「物理 / 火焰 / 冰冷（冰霜）/ 闪电 / 腐蚀伤害」仅对应元素；「元素伤害」火 / 冰 / 电；「近战 / 投射物 / 范围 / 引导 / 直射…」等标签类按所选技能标签 `HasTag` 判断；持续 / 点燃 / 凋零 / 创伤 / 恶化 / 异常与召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物归属不适用；其余无法识别的标签保守不计入；已勾选祝福的通用额外伤害作用于全部元素）；⑤ 承伤系数 = `MonsterMitigationResult.DamageTakenFactors[i]`（物理 = 1 − 穿透后物理护甲减伤%；非物理 =（1 − 穿透后非物理护甲减伤%）×（1 − 穿透后该系抗性%））；⑥ 暴击期望 = `1 + 暴击率 ×（暴击伤害% ÷ 100 − 1）`，攻击技能取 `AttackCritChance` / `AttackCritDamage`，法术技能取 `SpellCritChance` / `SpellCritDamage`。行值：已选择技能时用 `DpsCalculator.FormatDps` 格式化（小于 10 万显示带千分位的整数，如 `12,345`；10 万（100,000）及以上显示 `X.XX万`，如 `12.35万`；1 亿（10⁸）及以上显示 `X.XX亿`，如 `1.23亿`；1 万亿（10¹²）及以上显示 `X.XX万亿`，如 `1.23万亿`；万 / 亿 / 万亿均四舍五入保留两位小数，进位到 10000.00 时自动改用更大单位，如 99,999,999 → `1.00亿`；非正数 / NaN 显示 `0`，+∞ 显示 `∞`），未选择技能显示 `--`；秒伤明细的结果卡、逐元素表与 ToolTip 以及 `FormulaHint` 中的秒伤数值同样使用该格式；点击行打开明细弹窗：四卡 = 基础点伤合计 / 速度 / 普通增伤乘区 / 秒伤（**秒伤明细四卡只显示指标名与数值，不再显示卡下说明副文案**：`DetailBaseFormulaText` / `DetailFlatSubText` / `DetailPercentSubText` / `DetailResultSubText` 在 `ApplyDpsDetail` 中置空，其它指标明细仍沿用原副文案），下方逐元素表（`DpsElementRows`：元素 / 基础点伤 / 元素增伤 / 额外乘区 / 承伤系数 / 秒伤，ToolTip 给出完整连乘式），来源列表汇总普通增伤、元素专项增伤、额外乘区、双倍几率、速度、暴击、穿透词缀与配置项怪物护甲 / 抗性（勾选「怪物被冰结」时追加冰结增伤条目与冰结值 / 冰结效果词缀来源）。秒伤明细顶部公式提示 `DetailFormulaHint` 只保留一行总式（不拼 `dps.FormulaHint` 的长篇规则与数值；爆裂分支也只写「爆裂 DPS = 爆裂单次期望伤害 × 触发频率」），下方来源列表只写来源（物品 / 槽位 + 词缀原文或简短来源说明 + 右侧贡献值），不再在描述列写冰结 / 麻痹 / 技能等级 / 影袭的计算公式（2026-12-28 用户要求）。
- **「技能模式」与霰弹衰减（`SkillShotProfile` / `SkillShotProfileResolver`）**：计算页「选择技能」与「计算模式」之间新增第三列「技能模式」（`SkillModeOptions` = 1 个投射物 / 所有投射物，默认 1 个投射物），仅投射物技能（`HasTag("投射物")`）可见（`IsProjectileSkill` + `BoolToVisibility`），切换触发 `ScheduleRefresh`；切到非投射物技能时重置默认（2027-01-01 扩展为连携 / 破击 / 法术 / 魔灵五类维度合并下拉，见第 68 节）。`CalculatorComputationInput` 新增 `SkillHitMode` 与 `SelectedSkillSupports`（当前主动技能行 5 个辅助技能与等级，仅用于霰弹解析，不并入全局词缀总览）；投射物数量直接取 `stats[CalcAffixStatRow.ProjectileCount].ActualValue`（= 技能基础发射 + 技能自身「该技能 +N 投射物数量」+ 通用「+N 投射物数量」词缀，按上限 / 固定值 / 不受加成影响封顶；多次击中次数默认 1，不单独解析多次击中文本）。衰减口径：同一次释放下第 1 个投射物 100% 伤害，第 2、3、4… 个投射物各造成 `(100 − 衰减系数)%`（固定比例，不逐次累乘）；所选技能或辅助技能明确声明「霰弹效应衰减系数为 N%」「拥有霰弹效应，系数为 N%」时按声明值，否则投射物技能默认衰减 70%（后续每发 30% 伤害）；辅助「±N% 霰弹效应中后续效果的基础伤害系数」按百分点调整衰减。`SkillHitMode.AllProjectiles` 时 `DpsCalculator.Calculate` 将逐元素单投射物秒伤乘 `EffectiveHitFactor = 1 + (投射物数量 − 1) × 后续伤害比例`，`OneProjectile` 保持原公式；实际投射物数量为 1 时两种模式结果相同，公式提示会注明「当前实际投射物数量为 1，所有投射物模式与 1 个投射物结果相同」；秒伤明细标题、结果卡副文本、逐元素 ToolTip、公式提示与来源列表展示霰弹信息（不新增计算行）。
- 测试：`tests/TorchlightBuild.Core.Tests/SkillShotProfileTests.cs`（明确衰减、默认 70%、单投射物、非投射物、秒伤倍率联动、投射物数量行联动、技能自身投射物加成联动）、`tests/TorchlightBuild.Core.Tests/OtherCalculationRowsTests.cs`（投射物数量：技能自身「该技能 +N 投射物数量」并入基础、实际值封顶 / 固定 / 不受加成影响）、`tests/TorchlightBuild.Core.Tests/FrostbiteCalculationTests.cs`（最终冰结值、默认 120 / 突破 200 封顶、条件与归属排除、冰结效果净增益、`FrostbiteSnapshot` 公式、开关下仅冰霜元素乘冰结增伤、与霰弹倍率叠加），当前全量测试 **894 项**（Debug 通过；含第 14 节英雄特性 11 项）。
- **秒伤新增三行（`CalcAffixStatRow` 24 → 27 行）**：`AttackSpeed` 每秒攻击速度 = 武器基础攻击速度（所选武器固有「N 攻击速度」，武器1 为空取武器2）×（1 + 武器局部「该装备攻击速度」% ÷ 100，只作用于所选武器）×（1 + 全局「攻击速度」「攻击与施法速度」普通提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100），未装备武器基础按 0 计（`BaseValueText` 为纯数字，供 `DpsCalculator` 读取基础攻速）；`AttackCritChance` 攻击暴击率 = `clamp((武器固有「N 暴击值」+ 固定攻击 / 通用暴击值) ×（1 + 攻击 / 通用暴击值提高%）× 额外 ÷ 100, 0, 100)%`（装备固有「N 暴击值」行不计入固定值，避免与武器基础暴击值重复）；`AttackCritDamage` 攻击暴击伤害 =（150% + 攻击 / 通用暴击伤害百分点）× Π（1 + 额外暴击伤害%），排除「减免」与法术专属暴击伤害。`AffixStatCalculator.Calculate` 新增可选参数 `AttackWeaponSnapshot? weapon`（`BuildState` 重载自动取 `SelectAttackWeapon`；`CalculatorComputation` 传入 `input.Weapon`），灵动祝福的「攻击和施法速度」同时计入 `AttackSpeed`。`SpellCritChance` 同样跳过装备固有「N 暴击值」行（武器暴击值只属于攻击暴击）。**击中分组可见性**（2027-01-01 起）：已删除「是否显示无关属性」开关，`每秒攻击速度`、`攻击暴击率`、`攻击暴击伤害`、`法术暴击率`、`法术暴击伤害` 与凋零 / 点燃 / 创伤伤害行全部默认显示；`SkillSelectionHint` 仅提示当前技能类型与「全部属性行默认显示」。
- 测试：`tests/TorchlightBuild.Core.Tests/DpsCalculatorTests.cs`（秒伤主公式、攻击 / 法术技能、元素专项增伤与转化、逐元素承伤、额外伤害筛选、双倍几率、新增三行），当前全量测试 **894 项**（Debug 通过）。

---

<!-- 本地补充规则与合并说明（不提交） -->


## 右上角导出 / 导入 BD 配置（2026-12-27）

- `MainWindow.xaml` 品牌行右上角（版本徽章左侧）放「导出」（`PrimaryButtonStyle`）与「导入」（`GameButtonStyle`）按钮，绑定 `MainViewModel.ExportCommand` / `ImportCommand`。
- 导出/导入范围：角色（英雄、等级、特性选择、3 槽追忆稀有度/词条/档位/roll 品质）、装备（装备库全部打造/传奇/渴瘾实例、T 阶与 roll 值、传奇逐条档位、渴瘾缝合传奇与缝合词缀、装备备注名 `RemarkName`、10 个已穿戴槽位含同一把单手武器双持）、技能（9 行主技能与等级 + 5×9 辅助与等级）、天赋（4 槽天赋板、节点加点、核心天赋）。神格、契灵、追随者不在导出范围。
- Core `BuildDataTransfer`（`BuildDataSnapshot` JSON，`formatVersion = 1`，缩进 + 中文不转义）：`Parse` 先校验 JSON 与版本（失败抛 `ArgumentException`，不修改现有数据）；`Import` **原地清空**这四类数据（`Equipment.ClearLibrary()`、技能行主/辅清空、特性新 `HeroTraitSelection` 不套用默认、追忆 `ClearAffixes` 并重置稀有度、`Talents.ResetAll()` + 卸下已安装棱镜）后写回**同一批 Loadout 实例**并触发全部 `Notify...Changed`。
- 导入 UI 流程：先 `Parse` 校验 → `MessageBox` YesNo 确认「将清空原有数据」→ `MainViewModel` 导入期间暂停计算页自动重算（`SetTabActive(false)`），应用后依次调用角色/装备/技能/天赋 VM 的 `ReloadFromState()`（原地同步界面、不覆盖导入值），再按 `CalculatorTab.IsSelected` 恢复计算页激活状态（若当时在计算页则只重算一次；不在计算页则保持零计算直到切回）。


## 计算页性能优化：仅选中「计算」页签时计算词缀（2026-12-27）

- `CalculatorViewModel` 不再在构造时执行全量计算，新增 `_isTabActive` / `_isDirty` 与 `SetTabActive(bool)`、`CalculationCount`（诊断计数）。
- `MainViewModel` 订阅 `CalculatorTab.PropertyChanged`（`IsSelected`）调用 `SetTabActive`：切到「计算」页时先检查 `_isDirty`（对外只读 `HasPendingChanges`）；**有变动**则立即置 `IsLoading = true` 弹出 `CalculatorView` 的 `LoadingOverlay` 遮罩（文案「正在计算其他页面的变更，请稍候…」），经 `Task.Delay(80)` 让出 UI 线程让遮罩先渲染后再执行一次 `Rebuild()`，完成后清脏并隐藏 Loading；**无变动**则直接切换、不弹 Loading 也不重算。
- 切离计算页（包括 Loading 等待期间切离）会递增 `_refreshVersion` 取消尚未开始的后台重算并立即收起 Loading、关闭明细弹窗，下次切回再算；Loading 等待期间的 `OnStateChanged` 只置 `_isDirty = true` 不重复触发 `Rebuild()`。
- `LoadingOverlay`（`Panel.ZIndex="80"`）高度与纵向平移绑定外层 `ScrollViewer` 的 `ViewportHeight` / `VerticalOffset`，始终贴合当前可视视口居中，避免长页面下弹到屏幕外。


## 合并分支补充说明（冥王神格 / 异度棱镜 / 暗蓝金主题）

- **暗蓝金 UI 主题**（`feature/ui-art-refresh`）：新增 `Themes/Art.xaml`（矢量图标 `Icon.*` / 魔纹底 / 光效画刷），重制 `Colors.xaml` / `Controls.xaml` 与 `MainWindow.xaml`；各 View 已换用新画刷与圆角（如 `Brush.HeaderSurface` / `Brush.BorderStrong`），并已核对全部 StaticResource 键存在。
- **冥王神格页**（`DivinityView` / `DivinityViewModel`，Core `Divinities/NetherKingDivinity*`）：左侧已安装神格与移除，右侧「新增冥王神格」选审判 / 侵染 / 放逐三种之一，孔位词缀来自 `nether_kings_divinity.json` 116 条词缀库；每名角色最多 1 枚、完整神格 3 孔；神格词缀暂未折算进计算页。
- **异度棱镜 / 逆像**（`TalentView` 内入口 + `PrismConfigViewModel`，Core `Prisms/*`）：23 件异度棱镜 + 逆像（已删除朦胧）、7 种范围形状、3 个随机词缀孔位直接从符合条件的词缀库选择（支持搜索，切换棱镜类型不重置；诡幻 +75% 按高值版生效）、词缀图鉴、22 个特殊核心效果与传奇词缀加点/无视前置规则；数据在 `ethereal_prism.json`，棱镜基础效果与校准词缀（稀有附加按覆盖天赋点数放大）已进入计算页词缀列表。

### 4.1 视觉主题（暗蓝 / 青绿 / 暖金）

- 设计参考：《火炬之光：无限》的深海军蓝场景、青绿魔法光、暖金金属与石刻/符文装饰。整体不新增位图资源，全部由 WPF 矢量、渐变、DrawingBrush 与少量 DropShadowEffect 构成；现有英雄 / 追忆 / 天赋 / 技能 / 装备 / 神格 / 棱镜图标保持不变。
- 调色板集中在 `Themes/Colors.xaml`：`Color.Background #070B12`、`Surface #0D1724`、`SurfaceElevated #142236`、`Border #26384D`、`BorderStrong #3B526B`、`Accent #F3B457`、`AccentBright #FFD58A`、`AccentDeep #B77A28`、`Teal #37C6C8`、`TextPrimary #F3EFE6`、`TextSecondary #B9C3D6`、`TextMuted #79879E`。新增 `Brush.CardSurface`（深蓝纵向渐变）、`Brush.CardBorder`（顶部暖金 → 两侧冷蓝的纵向渐变描边）、`Brush.ContentBackdrop`、`Brush.GlowGold/GlowTeal/GlowBlue`、`Brush.TitleGold`、`Brush.BrandGradient`、`Brush.AccentLine`、`Brush.TabSelected`、`Font.Display`（Georgia → Bahnschrift → Microsoft YaHei UI，用于品牌 / 页标题）。
- `Themes/Art.xaml`：矢量 Tab 图标 `Icon.Character / Equipment / Skill / Talent / Divinity / Pet / Follower / Library / Calculator`、`Icon.Diamond`、96×96 平铺魔纹 `Brush.LatticePattern`（低对比度菱形）、`Effect.GoldGlow` / `Effect.TitleGlow`、`OrnamentDiamondStyle` / `GoldRuleStyle`。所有图标为 16×16 视口 Geometry，随 Tab 前景色变色。
- `Themes/Controls.xaml`：`TabButtonStyle` 改为带圆角细边、金色下划线、底部菱形指示与图标模板 `MainTabContentTemplate`；`CardStyle` 改为 5px 圆角 + `CardSurface` + `CardBorder`；`PageTitleStyle` 使用 `Brush.TitleGold` + 标题柔光；新增 `GameButtonStyle`、全局细窄深蓝滚动条（金色悬停滑块）与深蓝金边 ToolTip 隐式样式。`SkillView.xaml` 内保留一份本地 ToolTip 样式，用于技能等级/属性悬浮窗，配色与新主题一致。
- `MainWindow.xaml`：TL 菱形徽章（旋转金框 + 深蓝内芯 + 金色 TL）、Georgia 品牌标题、带图标的左右 Tab、顶部背景环境光与魔纹、顶部 / 状态栏金色收边、右侧「词缀库 / 计算」分隔线；内容区以 `ContentBackdrop` + 三枚低透明度光团 + 魔纹为底，透明底页面（角色 / 装备 / 神格 / 词缀库 / 计算 / 占位）直接透出，自带背景的页面（技能 / 天赋）保留自身渐变并加金色收边。Tab 已设置 `AutomationProperties.Name`，保留原有可访问性。
- 页面级改动：角色页角色图渐变与角标改为新配色；装备页 `EquipPanelStyle`、下拉框 / 弹出层改为深蓝金边、空库增加金色菱形；技能页外框、顶部金线与 ToolTip 配色；天赋页外框 / 顶部金线，异度棱镜弹窗整体替换为深蓝面板；神格页标题改用 `PageTitleStyle` + 页头装饰线、面板 / 空态改为金色铭文环；词缀库与计算页页头增加钻石 + 金线 + 青绿点装饰；宠物 / 追随者占位页改为符文圆徽、四角金线、菱形项目符号与深蓝面板。
- **约束**：后续新增装饰优先复用 `Art.xaml` / `Controls.xaml` 的矢量与渐变资源；不要在仓库加入大尺寸背景图或重复的位图图标；文字必须保持浅色 + 足够对比度；页面标题 / 全局卡片优先使用共享样式，避免回到逐页硬编码的纯色面板。



### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（24 张 256px PNG，已删除朦胧与对应图标；抓取脚本已排除该物品）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）；按用户要求删除「异度棱镜：朦胧」后，本工具实际收录 23 件异度棱镜 + 1 件逆像。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132（普通版 66 + 诡幻高值版 66）、传奇机制 42（普通版 26 + 诡幻高值版 16）、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。**校准可选池 `CalibrationPool(slot)` 只暴露普通版（排除 id 前缀 122 的诡幻专用高值重复版）：范围 7 / 稀有 66 / 传奇 26**；诡幻棱镜的「+75% 随机词缀效果」由 `EffectiveAffix(prism, affix)` 按数字掩码文本配对解析为高值版（普通 +6% → 诡幻 10.5%）。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 同物品返回原实例；切换异度棱镜类型保留安装位置与已校准随机词缀（不重置随机词缀）、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismDatabase.CalibrationPool(slot)`：校准可选词缀池（普通版，范围 7 / 稀有 66 / 传奇 26）；`EffectiveAffix(prism, affix)` 解析诡幻 +75% 生效版本（无配对或非诡幻返回原词缀）；`HasRandomAffixBonus(prism)` 判定基础词缀是否为 `random-affix-bonus`。已删除 `PrismCalibration` 随机抽取逻辑。
- **校准与养成规则（UI 模拟，不扣材料库存）**：校准改为**直接从符合条件的词缀库中选择 1 条**（第 1 孔位范围 7 / 第 2 孔位稀有附加 66 / 第 3 孔位传奇机制 26），不再随机生成 3 个备选、不再消耗棱镜水平仪刷新。词缀选择器**覆盖右侧详情区独立成视图，样式与装备词条选择器一致**：标题「选择随机词缀（棱镜名 · 孔位词缀池）」+「返回棱镜」、分类筛选胶囊（稀有：全部 / 小型天赋 / 中型天赋 / 传奇中型天赋；传奇：全部 / 额外加点 / 无视前置 / 2 传奇条件；范围仅 7 条不显示筛选）、同款深底搜索框（文本 / 类别 / 范围名称）、`匹配 N 条 · 孔位 · 当前 已校准 N / 3 个随机词缀` 摘要、行卡（左「范围 / 稀有 / 传奇词缀」金色徽标 + 蓝色子类别徽标 + 生效文本 + 范围规则；右侧「当前 / 诡幻 +75%」徽标与金色「选择」按钮；当前词缀行金色描边）、无结果居中提示。写入实例的是普通版定义（切换棱镜类型不重置），展示与计算取 `EffectiveAffix` 生效文本；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials` 仅作展示。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；**棱镜宿主节点返回 `TalentAllocateBlock.CoveredByPrism`（不能加点）**；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中、或节点的前置节点是棱镜宿主时无视前置（前置被覆盖后取消前置限制，不要求范围覆盖该后继节点）；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法（宿主节点不得保留任何点数）。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)` / `RefundNode(slot, nodeId)`（退还宿主节点已投入点数）；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：先退还宿主节点已投入点数，再对仍不合法的天赋板 `ResetSlot` 并提示；宿主节点试图加点时 ToolTip 显示「该位置被异度棱镜覆盖，无法加点」；范围覆盖层 `PrismOverlays`、宿主节点以已安装棱镜的图标覆盖（`TalentNodeViewModel.PrismHostIcon` / `ShowsPrismIcon`，图标缺失时退回「镜」标记，同时隐藏原节点圆盘 / 图标 / 点数角标）、逆像映射目标「映」；逆像模式在摘要卡 / 弹窗页签 / 副标题标「未完成」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：23 件异度棱镜 / 1 件逆像选择列表（带搜索框，名称 / 简称 / 效果 / 核心名匹配，无结果提示）、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主格「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、随机词缀选择器（覆盖右侧详情区的独立视图，布局 / 配色对齐装备词条选择器：标题 + 返回棱镜、分类筛选胶囊、搜索框、匹配摘要、带词缀库 / 子类别徽标与金色「选择」按钮的行卡、当前 / 诡幻 +75% 标记、无结果提示）、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（15 项：数据库计数与朦胧删除、形状锚点、物品 / 特殊核心映射、词缀池结构与校准可选池、诡幻 +75% 配对解析、切换棱镜保留词缀、宿主节点覆盖不可加点与后继取消前置、额外加点、无视前置、逆像映射目标、稀有附加按覆盖点数放大并计入计算、状态通知）；全量 1806 项测试通过。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；稀有附加效果的生效文本按「棱镜范围内对应类型天赋的已投入总点数」放大（`TierBadge = N/N 点`，0 点不计入计算），诡幻棱镜取 +75% 高值版并参与解析；顶部「词缀库」页已收录神格棱镜参考条目（不参与计算）；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。


## 合并分支补充说明（冥王神格 / 异度棱镜 / 暗蓝金主题）

- **暗蓝金 UI 主题**（`feature/ui-art-refresh`）：新增 `Themes/Art.xaml`（矢量图标 `Icon.*` / 魔纹底 / 光效画刷），重制 `Colors.xaml` / `Controls.xaml` 与 `MainWindow.xaml`；各 View 已换用新画刷与圆角（如 `Brush.HeaderSurface` / `Brush.BorderStrong`），并已核对全部 StaticResource 键存在。
- **冥王神格页**（`DivinityView` / `DivinityViewModel`，Core `Divinities/NetherKingDivinity*`）：左侧已安装神格与移除，右侧「新增冥王神格」选审判 / 侵染 / 放逐三种之一，孔位词缀来自 `nether_kings_divinity.json` 116 条词缀库；每名角色最多 1 枚、完整神格 3 孔；神格词缀暂未折算进计算页。
- **异度棱镜 / 逆像**（`TalentView` 内入口 + `PrismConfigViewModel`，Core `Prisms/*`）：23 件异度棱镜 + 逆像（已删除朦胧）、7 种范围形状、3 个随机词缀孔位直接从符合条件的词缀库选择（支持搜索，切换棱镜类型不重置；诡幻 +75% 按高值版生效）、词缀图鉴、22 个特殊核心效果与传奇词缀加点/无视前置规则；数据在 `ethereal_prism.json`，棱镜基础效果与校准词缀（稀有附加按覆盖天赋点数放大）已进入计算页词缀列表。

### 4.1 视觉主题（暗蓝 / 青绿 / 暖金）

- 设计参考：《火炬之光：无限》的深海军蓝场景、青绿魔法光、暖金金属与石刻/符文装饰。整体不新增位图资源，全部由 WPF 矢量、渐变、DrawingBrush 与少量 DropShadowEffect 构成；现有英雄 / 追忆 / 天赋 / 技能 / 装备 / 神格 / 棱镜图标保持不变。
- 调色板集中在 `Themes/Colors.xaml`：`Color.Background #070B12`、`Surface #0D1724`、`SurfaceElevated #142236`、`Border #26384D`、`BorderStrong #3B526B`、`Accent #F3B457`、`AccentBright #FFD58A`、`AccentDeep #B77A28`、`Teal #37C6C8`、`TextPrimary #F3EFE6`、`TextSecondary #B9C3D6`、`TextMuted #79879E`。新增 `Brush.CardSurface`（深蓝纵向渐变）、`Brush.CardBorder`（顶部暖金 → 两侧冷蓝的纵向渐变描边）、`Brush.ContentBackdrop`、`Brush.GlowGold/GlowTeal/GlowBlue`、`Brush.TitleGold`、`Brush.BrandGradient`、`Brush.AccentLine`、`Brush.TabSelected`、`Font.Display`（Georgia → Bahnschrift → Microsoft YaHei UI，用于品牌 / 页标题）。
- `Themes/Art.xaml`：矢量 Tab 图标 `Icon.Character / Equipment / Skill / Talent / Divinity / Pet / Follower / Library / Calculator`、`Icon.Diamond`、96×96 平铺魔纹 `Brush.LatticePattern`（低对比度菱形）、`Effect.GoldGlow` / `Effect.TitleGlow`、`OrnamentDiamondStyle` / `GoldRuleStyle`。所有图标为 16×16 视口 Geometry，随 Tab 前景色变色。
- `Themes/Controls.xaml`：`TabButtonStyle` 改为带圆角细边、金色下划线、底部菱形指示与图标模板 `MainTabContentTemplate`；`CardStyle` 改为 5px 圆角 + `CardSurface` + `CardBorder`；`PageTitleStyle` 使用 `Brush.TitleGold` + 标题柔光；新增 `GameButtonStyle`、全局细窄深蓝滚动条（金色悬停滑块）与深蓝金边 ToolTip 隐式样式。`SkillView.xaml` 内保留一份本地 ToolTip 样式，用于技能等级/属性悬浮窗，配色与新主题一致。
- `MainWindow.xaml`：TL 菱形徽章（旋转金框 + 深蓝内芯 + 金色 TL）、Georgia 品牌标题、带图标的左右 Tab、顶部背景环境光与魔纹、顶部 / 状态栏金色收边、右侧「词缀库 / 计算」分隔线；内容区以 `ContentBackdrop` + 三枚低透明度光团 + 魔纹为底，透明底页面（角色 / 装备 / 神格 / 词缀库 / 计算 / 占位）直接透出，自带背景的页面（技能 / 天赋）保留自身渐变并加金色收边。Tab 已设置 `AutomationProperties.Name`，保留原有可访问性。
- 页面级改动：角色页角色图渐变与角标改为新配色；装备页 `EquipPanelStyle`、下拉框 / 弹出层改为深蓝金边、空库增加金色菱形；技能页外框、顶部金线与 ToolTip 配色；天赋页外框 / 顶部金线，异度棱镜弹窗整体替换为深蓝面板；神格页标题改用 `PageTitleStyle` + 页头装饰线、面板 / 空态改为金色铭文环；词缀库与计算页页头增加钻石 + 金线 + 青绿点装饰；契灵 / 追随者占位页改为符文圆徽、四角金线、菱形项目符号与深蓝面板。
- **约束**：后续新增装饰优先复用 `Art.xaml` / `Controls.xaml` 的矢量与渐变资源；不要在仓库加入大尺寸背景图或重复的位图图标；文字必须保持浅色 + 足够对比度；页面标题 / 全局卡片优先使用共享样式，避免回到逐页硬编码的纯色面板。



### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（24 张 256px PNG，已删除朦胧与对应图标；抓取脚本已排除该物品）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）；按用户要求删除「异度棱镜：朦胧」后，本工具实际收录 23 件异度棱镜 + 1 件逆像。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132（普通版 66 + 诡幻高值版 66）、传奇机制 42（普通版 26 + 诡幻高值版 16）、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。**校准可选池 `CalibrationPool(slot)` 只暴露普通版（排除 id 前缀 122 的诡幻专用高值重复版）：范围 7 / 稀有 66 / 传奇 26**；诡幻棱镜的「+75% 随机词缀效果」由 `EffectiveAffix(prism, affix)` 按数字掩码文本配对解析为高值版（普通 +6% → 诡幻 10.5%）。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 同物品返回原实例；切换异度棱镜类型保留安装位置与已校准随机词缀（不重置随机词缀）、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismDatabase.CalibrationPool(slot)`：校准可选词缀池（普通版，范围 7 / 稀有 66 / 传奇 26）；`EffectiveAffix(prism, affix)` 解析诡幻 +75% 生效版本（无配对或非诡幻返回原词缀）；`HasRandomAffixBonus(prism)` 判定基础词缀是否为 `random-affix-bonus`。已删除 `PrismCalibration` 随机抽取逻辑。
- **校准与养成规则（UI 模拟，不扣材料库存）**：校准改为**直接从符合条件的词缀库中选择 1 条**（第 1 孔位范围 7 / 第 2 孔位稀有附加 66 / 第 3 孔位传奇机制 26），不再随机生成 3 个备选、不再消耗棱镜水平仪刷新。词缀选择器**覆盖右侧详情区独立成视图，样式与装备词条选择器一致**：标题「选择随机词缀（棱镜名 · 孔位词缀池）」+「返回棱镜」、分类筛选胶囊（稀有：全部 / 小型天赋 / 中型天赋 / 传奇中型天赋；传奇：全部 / 额外加点 / 无视前置 / 2 传奇条件；范围仅 7 条不显示筛选）、同款深底搜索框（文本 / 类别 / 范围名称）、`匹配 N 条 · 孔位 · 当前 已校准 N / 3 个随机词缀` 摘要、行卡（左「范围 / 稀有 / 传奇词缀」金色徽标 + 蓝色子类别徽标 + 生效文本 + 范围规则；右侧「当前 / 诡幻 +75%」徽标与金色「选择」按钮；当前词缀行金色描边）、无结果居中提示。写入实例的是普通版定义（切换棱镜类型不重置），展示与计算取 `EffectiveAffix` 生效文本；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials` 仅作展示。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；**棱镜宿主节点返回 `TalentAllocateBlock.CoveredByPrism`（不能加点）**；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中、或节点的前置节点是棱镜宿主时无视前置（前置被覆盖后取消前置限制，不要求范围覆盖该后继节点）；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法（宿主节点不得保留任何点数）。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)` / `RefundNode(slot, nodeId)`（退还宿主节点已投入点数）；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：先退还宿主节点已投入点数，再对仍不合法的天赋板 `ResetSlot` 并提示；宿主节点试图加点时 ToolTip 显示「该位置被异度棱镜覆盖，无法加点」；范围覆盖层 `PrismOverlays`、宿主节点以已安装棱镜的图标覆盖（`TalentNodeViewModel.PrismHostIcon` / `ShowsPrismIcon`，图标缺失时退回「镜」标记，同时隐藏原节点圆盘 / 图标 / 点数角标）、逆像映射目标「映」；逆像模式在摘要卡 / 弹窗页签 / 副标题标「未完成」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：23 件异度棱镜 / 1 件逆像选择列表（带搜索框，名称 / 简称 / 效果 / 核心名匹配，无结果提示）、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主格「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、随机词缀选择器（覆盖右侧详情区的独立视图，布局 / 配色对齐装备词条选择器：标题 + 返回棱镜、分类筛选胶囊、搜索框、匹配摘要、带词缀库 / 子类别徽标与金色「选择」按钮的行卡、当前 / 诡幻 +75% 标记、无结果提示）、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（15 项：数据库计数与朦胧删除、形状锚点、物品 / 特殊核心映射、词缀池结构与校准可选池、诡幻 +75% 配对解析、切换棱镜保留词缀、宿主节点覆盖不可加点与后继取消前置、额外加点、无视前置、逆像映射目标、稀有附加按覆盖点数放大并计入计算、状态通知）；全量 1806 项测试通过。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；稀有附加效果的生效文本按「棱镜范围内对应类型天赋的已投入总点数」放大（`TierBadge = N/N 点`，0 点不计入计算），诡幻棱镜取 +75% 高值版并参与解析；顶部「词缀库」页已收录神格棱镜参考条目（不参与计算）；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。


## 词缀明细四块汇总、防御值% 与该装备护盾局部结算（2026-12-27）

- 护甲 / 闪避明细弹窗上方四块固定为 `基础值合计`（基础 + 固定词缀之和）→ `百分比合计`（普通百分比相加）→ `额外合计`（额外词缀独立相乘的净增益%）→ `最终护甲值` / `最终闪避值`（`CalcFlatPercentRow` 的 `unifiedSummaryCards: true`，数值字段 `FlatTotal`/`PercentTotal`/`ExtraFactor`/`ResultValue` 口径不变）；护盾明细同样改为这四块（第四块 `最终护盾`，第三块额外合计暂为 `0%`）。
- `防御值%`（正则标签严格匹配 `防御值` 且不紧跟汉字，不含「从胸甲/盾牌获得的防御值」）的**普通百分比**仍是 **护甲、护盾、闪避共用的普通百分比提高**，分别与各自的 `护甲值%`、`最大护盾%`、`闪避值%` 加算；**前缀带「额外」的 `额外 +N% 防御值` 自 2026-12-27 起按额外乘区结算**（护甲 / 闪避经 `AffixStatCalculator.CalcFlatPercentRow`、护盾经 `ShieldCalculator.isExtra`，均不再强制普通；`CalcFlatPercentRow` 已删除防御值强制 `isExtra=false` 的分支，见第 14 节）。
- 装备上的「该装备护盾」在 `ShieldCalculator` 中**按 `BuildAffixGroup`（单件装备分组）局部结算**：同组内 `+N 该装备护盾` 固定值之和为该装备基础值，乘以该组 `+% 该装备护盾` 得单件装备护盾并累加为 `ShieldCalculationResult.EquipmentShieldTotal`；`该装备护盾%` **不进入全局 `PercentTotal`（百分比合计）**。`基础值合计 = BaseShield(0) + FlatTotal(全局固定) + EquipmentShieldTotal`，再乘全局 `百分比合计`。明细列表中局部词缀徽标显示 `装备基础值` / `该装备%`（`ShieldAffixContribution.CustomLabel`）。


## 生命/魔力/护甲/闪避/移速明细统一四块与生命魔力额外乘区（2026-12-27）
- `LifeCalculator` / `ManaCalculator` 新增 `LifeAffixKind.Extra` / `ManaAffixKind.Extra`：凡紧跟「额外」后的 `+N% 最大生命 / 最大魔力`（含复合词缀）归入 `Extra` 独立乘区 `ExtraFactor = Π(1 + value/100)`，不再计入普通 `PercentTotal`。`MaxLife` / `MaxMana` = `(Base + Flat) * (1 + Pct/100) * ExtraFactor`。结果记录新增 `ExtraFactor`（默认 1）、`BaseSum`（Base + Flat）、`ExtraGainPercent`（(ExtraFactor-1)*100）；贡献项 `KindLabel` 对 Extra 显示「额外」、徽标紫色 `#C478F2`。
- 明细弹窗四卡统一为：卡1 `基础值合计`（BaseSum）、卡2 `百分比合计`（PercentTotal%）、卡3 `额外合计`（ExtraGainPercent% 净增益，无额外词缀为 0%）、卡4 `最终生命` / `最终魔力`。护盾卡3 副文案仍保留原描述；`CalculatorViewModel.ExtraSummarySubText` / `FormatExtraGain` 供生命魔力复用。
- 移动速度 `CalcFlatPercentRow` 开启 `unifiedSummaryCards: true, resultLabelOverride: "最终移动速度"`，卡1 值为基础 6.5（`Num(baseValue+flat)`），副文案通过 `summaryBaseFormula: "基础移动速度 6.5 米/秒"`、`summaryPercentSubText: "普通移动速度提高% 相加"` 定制（避免误写「含防御值%」）。原测试中断言移速 `BaseLabel="基础移动速度"`、`BaseValueText="0%（6.5米）"` 已同步更新。
- 测试 554 全过（新增 1 个生命魔力额外独立相乘测试，更新 3 个原将「额外」当普通百分比的断言）。


## 激发技能词缀清洗与额外伤害加成扩展（2026-12-27）
- `BuildAffixList.BuildSkillGroups` 新增 `IsSkillAffixEffectLine` 过滤：除跳过 `：`/`:` 结尾标题外，剔除「失去该…」失去效果条件说明，以及抓取模板错位的脏消耗行（正则 `CorruptedSkillCostPattern` = `(?:每秒)?消耗\s+(?![\d(+.-])[^，\n]*，`；全库仅魔力沸腾命中，其原第2行 `每秒消耗 技能持续时，额外 X% 法术伤害 魔力` 被错误替换了占位符）。魔力沸腾词缀列表现仅 1 条效果行（`技能持续时，额外 X% 法术伤害`）。不改 `Skill.TextAt` 原文。
- `AffixStatCalculator` 的 `ExtraDamageBonus`（额外伤害加成）从仅匹配通用 `伤害` 扩展为 `BuildExtraDamageBonusRegex`（label `[\u4e00-\u9fff]*伤害`）+ `MatchExtraDamageBonus`：包含带「额外」前缀的通用及法术/攻击/腐蚀/元素/投射物等类型伤害（支持无 `+` 号的 `额外 16.65% 法术伤害`，`TryGetSignedValue` 已按 `clauseBefore` 以「额外」结尾识别），排除「暴击伤害」及当前分句内含「召唤物/魔灵」（用 `ClauseAround` 同时覆盖数字前与标签内的召唤物字样）。`DamageBonus`（伤害加成）与 `CoreOutput` 仍只统计通用「伤害」未改动。


## 14. 英雄特性计算：众神之伟智（神谕者 希雅，2026-12-27）

### 14.1 架构与接入点

- **专属解析层（不写死档位数值，全部从当前特性等级文本解析）**：
  - `Core/Heroes/HeroTraitSnapshot.cs`：`HeroTraitSnapshot.Capture(BuildState)` → `HeroTitle`、`ActiveTraits`（`ActiveHeroTrait(Trait, Rank)`，rank 取 `state.TraitRankFor(trait)`）、`LegendaryTalentCount`（1 ~ 4 号天赋板槽位中 `TalentNodeKind.Legendary` 且已投点 > 0 的节点数）、`IsDivineGiftEnabled`、`DivineGiftConsumedFocusStacks`；`state.HeroTraits is null` 时返回 `null`。
  - `Core/Calculation/HeroTraitEffects.cs`：`HeroTraitEffectBuilder.Build(snapshot, affixList | rawCaps, blessings)` → 不可变 `HeroTraitEffects`（`EffectiveCaps`、`GenericExtraDamage`、`ExtraDamageOnly`、`DoubleChance`、`DefenseValueExtra`、`SkillRangePercent`、`SkillEffectDurationPercent`、`DivineGiftCooldownRecoveryExtra`、`HasQuadConversion` / `CreateQuadConversionContribution(rawDoubleChanceSum)`）。贡献来源统一记为 `SourceTab="角色"`、`SourceBadge="特性"`、`SourceSlot="基础" / "{RequiredLevel} 级"`、`TierText="Lv.{Rank}"`、`AffixName=特性名`，`CustomLabel` ∈ 神赐 / 祝福 / 传奇中型天赋 / 伤害幸运 / 最大伤害 / 防御值 / 四倍伤害 / 特性。
- **特性分组跳过通用解析**：`BuildAffixListBuilder.IsHeroTraitGroup(group)`（`SourceTab=="角色" && SourceBadge=="特性"`）在 `MaterializeSegments`、`ShieldCalculator`、`LifeCalculator`、`ManaCalculator`、`ResistanceCalculator`、`BasicFlatDamageCalculator`、`MonsterMitigationCalculator` 中直接 `continue`；特性文本不再被通用词缀正则误算（旧口径下默认特性会被算成常驻额外伤害 +20% / +3% / +6%）。
- **贡献注入**：`AffixStatCalculator.Calculate(..., HeroTraitEffects? traitEffects = null)` 经 `MergeTraitContributions` 并入合成贡献表：`CoreOutput ← GenericExtraDamage`；`ExtraDamageBonus ← GenericExtraDamage + ExtraDamageOnly + 四倍溢出贡献`；`Armor ← DefenseValueExtra`；`Evasion ← DefenseValueExtra`；`SkillRange ← SkillRangePercent`（普通百分比）；`SkillEffectDuration ← SkillEffectDurationPercent`（普通百分比，「其他」行）；`DivineGiftCooldownRecoverySpeed ← DivineGiftCooldownRecoveryExtra`（额外乘区，「其他」行）；`DoubleChance ← DoubleChance`（并计入 `doubleRawSum` 用于双倍上限与四倍溢出判定）。`CalculateRow` 增 `bool quadConversion`；`CalcOtherPercentRow` 增 `additional` 与可空 `capRegex`。`ShieldCalculator.Calculate(level, list, traitEffects)` 把 `DefenseValueExtra` 作为 `ShieldAffixKind.Extra` 加入；`DpsCalculator.Calculate(..., traitEffects)` 与 `ComputeExtraDamageByElement(..., traitEffects)` 把 `GenericExtraDamage + ExtraDamageOnly + 四倍贡献` 加入全部元素额外乘区。
- **后台计算**：`CalculatorComputationInput` 新增 `HeroTraitSnapshot? HeroTraits`；`CalculatorComputation.Compute` 开头 `HeroTraitEffectBuilder.Build(input.HeroTraits, list, input.Blessings)` 并传入 `ShieldCalculator` / `AffixStatCalculator` / `DpsCalculator`。`CalculatorViewModel` 构造 `CalculatorComputationInput` 时传 `HeroTraitSnapshot.Capture(_state)`。

### 14.2 逐节点口径（当前特性等级 = rank，取 ≤ rank 最高档文本）

| 节点 | 条件与折算 |
| --- | --- |
| `1100001` 众神之伟智（根，基础特性） | 神赐启用 且 `caps.Focus > 0` 且 **实际消耗层数 ≥ 有效聚能上限**（满层）→ 文本「额外 +N% 伤害」进 `GenericExtraDamage`（Lv.1 = +20%，最高 Lv.5 = +52%）；**无暇预言**生效时该神赐增益可额外多叠 1 层（每层数值与根节点当前档位一致，`N × (1 + extraStack)`，同源叠层相加后作为单一额外乘区，如 Lv.1 + 无暇 = 额外 +40%、×1.4；Lv.5 + 无暇 = 额外 +104%、×2.04）。实际消耗层数 = `min(snapshot.DivineGiftConsumedFocusStacks, 当前聚能祝福层数)`：聚能祝福未勾选按 0 层计（`BlessingSnapshot` 为 `null` 的调用沿用配置消耗层数）；因此聚能祝福未勾选或层数低于上限时不满层，不触发。文本含「技能范围」（人造月亮 Lv.5）→ 神赐启用且实际消耗 > 0 时每层 +10% 技能范围 × `min(实际消耗, 5 + 额外叠层)` 进 `SkillRangePercent`（普通百分比；行值 = 100% × (1 + 合计%)）。 |
| `1100011` 真知预言 | 每分配 1 个传奇中型天赋额外 +3% 伤害，上限 8 / 11 / 14 / 17 / 20 个（按档位文本解析 `上限 N 个`）；`min(LegendaryTalentCount, 上限) × 每层%` 进 `GenericExtraDamage`。 |
| `1100012` 启示预言 | 仅当聚能 / 坚韧 / 灵动三祝福**均勾选且层数 ≥ 1** 时取「同时拥有」行「额外 +N% 伤害」进 `GenericExtraDamage`；`〔仅服务端〕` 行（Lv.1）不产生数值。 |
| `1100021` 公正预言 | ① 祝福上限转移：`AdjustBlessingCaps` 令聚能上限 = 基础 4 + `max(三种祝福的上限加成)`（坚韧 / 灵动上限加成的最大值同步给聚能；`ConfigViewModel.RefreshCaps` 与 `MaterializeSegments` 的 `caps` 均使用修正后的 `EffectiveCaps`，满层判定也用它）；② 「额外 -N% 神赐冷却回复速度」（Lv.1 -25% ~ Lv.5 -5%）进 `DivineGiftCooldownRecoveryExtra`（额外乘区）。 |
| `1100022` 庇护预言 | 坚韧与聚能**均勾选**且 `TenacityStacks == FocusStacks ≥ 1` → 每层坚韧额外 +N% 防御值（Lv.1 2% / Lv.2 2.6% / Lv.3 3.3% / Lv.4 4% / Lv.5 5%）× 层数 → `DefenseValueExtra`。**额外防御值等价拆分为 额外护甲 / 额外护盾 / 额外闪避**：同时进入 `Armor`、`Evasion`（`AffixStatCalculator` Extra 乘区）与 `ShieldCalculator` Extra 乘区（三处独立相乘）。 |
| `1100023` 惩戒预言 | 灵动与聚能**均勾选**且 `AgilityStacks == FocusStacks ≥ 1` → ① 伤害幸运：授予幸运状态（`HeroTraitEffects.GrantsDamageLucky = true` + `DamageLuckySource`，由 `DamageLuckResolver` 按 roll 2 次取高期望统一作用于基础点伤，不再直接折算额外伤害乘区）；② 每层灵动额外 +N% 最大伤害（Lv.1 1% / 1.8% / 2.7% / 3.8% / 5%）× 层数，进 `ExtraDamageOnly`（仅额外伤害乘区与秒伤全元素额外乘区，不进通用 `CoreOutput` / `DamageBonus`）。配置页「伤害幸运」因该来源锁定勾选（见第 15 节）。 |
| `1100031` 轮回预言 | 额外 +50% 神赐冷却回复速度 → `DivineGiftCooldownRecoveryExtra`（与公正预言叠乘）；神赐启用且实际消耗 > 0 时，每消耗一层聚能额外 +N% 伤害（Lv.1 5% / Lv.2 6.5% / Lv.3 8% / Lv.4 9.5% / Lv.5 11%，最多叠加 5 层 + 额外叠层）× `min(实际消耗, 上限)` → `GenericExtraDamage`（实际消耗 = `min(神赐配置消耗, 当前聚能祝福层数)`，未勾选聚能祝福按 0 层）。 |
| `1100032` 告别预言 | 神赐启用且实际消耗 > 0 时，每消耗一层聚能 +N% 双倍伤害几率（Lv.1 4% ~ Lv.5 8%，最多叠加 8 次 + 额外叠层）× `min(实际消耗, 上限)` → `DoubleChance`。含「溢出 / 四倍」文本时启用四倍溢出：`doubleRawSum`（装备等双倍合计 + 特性双倍合计）> 100% 时溢出 `o = raw − 100` → 生成额外乘区贡献 `+o%`（相对双倍上限 ×2 的期望：溢出部分由 ×2 变 ×4，期望乘区 `1 + o/100`），`CustomLabel="四倍伤害"`；未溢出或未持有则不生成。`CalcDoubleDamageChance` 的溢出说明同步。 |
| `1100033` 无暇预言 | 「额外叠加一次」→ `extraStack = 1`：① 给轮回 / 告别 / 人造月亮的叠层上限各 +1；② 根节点「满层神赐额外 +N% 伤害」多叠 1 层（每层数值与众神之伟智基础特性当前档位一致，`N × (1 + extraStack)` 作为单一额外乘区，见根节点行）；「±N% 技能效果持续时间」→ `SkillEffectDurationPercent`（普通百分比，「其他」行）。 |

### 14.3 配置项 · 神赐

- 神赐**默认常驻**（`IsDivineGiftEnabled` 默认 `true`）：不按冷却时间折算覆盖率，只决定上述「神赐启用」条件是否成立；关闭时根节点满层伤害、人造月亮、轮回 / 告别叠层伤害与双倍几率不生效，但公正预言冷却惩罚、轮回 +50% 冷却、无暇持续时间仍生效。
- 「本次消耗聚能祝福」层数默认取（修正后的）聚能祝福上限并随上限自动跟随；手动可调低，超过上限立即收敛回写。**特性计算读取实际消耗层数 = `min(神赐配置消耗, 当前聚能祝福层数)`**：聚能祝福未勾选或层数低于上限时按当前层数计（未勾选按 0 层），根节点满层与轮回 / 告别 / 人造月亮叠层均据此计算（`DivineGiftSummaryText` 同步展示截断说明）。
- 「神赐冷却回复速度」新增计算行（「其他」分组，「冷却回复速度」之后）：`CalcAffixStatRow.DivineGiftCooldownRecoverySpeed`、`DetailStatKind.DivineGiftCooldownRecoverySpeed`、`LinkedCalcRowMap` 与「其他」分组链接行（Tooltip 说明来源）；口径为 `(100% + 普通) × Π(1 + 额外%)`，行值 = 实际 − 100%（可为负）。

### 14.4 测试

- `tests/TorchlightBuild.Core.Tests/HeroTraitEffectsTests.cs`（12 项）：神赐默认值与配置通知；默认特性不再泄漏进通用正则；根节点满层条件；真知预言传奇天赋计数与档位封顶；启示预言三祝福条件与服务端行忽略；公正预言上限转移与冷却惩罚；庇护预言层数相等条件与防御值三分拆（护甲 / 闪避 / 护盾）；惩戒预言层数相等条件、授予伤害幸运（`GrantsDamageLucky`、锁定勾选、roll 2 次）与最大伤害额外（额外乘区不再含伤害幸运折算）；轮回 / 告别按消耗叠层、无暇叠层 +1 与持续时间、神赐关闭行为；告别双倍溢出四倍期望（含无告别 / 未溢出对照）；根节点 Lv.5 人造月亮技能范围与无暇 +1；根节点满层额外增伤在无暇预言下多叠 1 层（Lv.1 40% / ×1.4、Lv.5 104% / ×2.04，未满层或关闭神赐不触发）。
- `AffixStatCalculatorTests.ReturnsAllNonSpecialRows_WithEmptyContributionsWhenListEmpty`（非 Special 行数动态统计，当前 39 行）；`ShieldCalculatorTests.ExtraShieldPercent_MultipliesIndependently_NotInPercentTotal` 已按「额外 +15% 防御值进额外乘区」更新。全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 15. 伤害幸运 / 伤害特别幸运 / 暴击幸运（2026-12-27）

### 15.1 口径

- **期望公式（均匀分布，roll k 次取最高）**：`DamageLuckResolver.ExpectedMax(lo, hi, k) = lo + (hi − lo) × k / (k + 1)`；k = 1 即均值、k = 2（伤害幸运）= 下限 + 2/3 × 区间、k = 3（伤害特别幸运）= 下限 + 3/4 × 区间（等价于额外乘区 ×4/3、×3/2 的均匀分布假设；常量 `GameConstants.DamageLuckyRollCount = 2`、`DamageSuperLuckyRollCount = 3`、`CritLuckyRollCount = 2`）。
- **启用方式**：配置项 `BuildState.IsDamageLuckyEnabled`（伤害幸运）/ `IsDamageSuperLuckyEnabled`（伤害特别幸运），默认均 `false`；勾选后**所有基础点伤区间不再取均值**，改按对应元素 roll 次数的 `ExpectedMax` 计算。特别幸运覆盖幸运（roll 3 次）；元素限定的幸运（如「闪电伤害幸运」「对被点燃敌人，闪电伤害幸运」「火焰伤害幸运」）只作用于对应元素。
- **作用位置**：`BasicFlatDamageCalculator` 面板基础点伤（技能面板 `造成 lo-hi 法术X伤害`）、武器固有物理区间、武器局部「该装备附加 lo-hi 点X伤害」、全局「攻击/法术/攻击和法术附加 lo-hi 点X伤害」；明细来源行与 `BuildFormulaHint` 标注「N 次幸运期望」/「均值」。
- **暴击幸运**：`DamageLuckState.CritLucky` 生效时，`AffixStatCalculator.CalcSpellCritChance` / `CalcAttackCritChance` 把基础暴击率 p（百分点）按 `DamageLuckResolver.ApplyCritLuckyPercent(p) = (1 − (1 − p/100)²) × 100` 折算后作为最终暴击率，并参与秒伤暴击期望与 `DpsCalculator` 公式提示；「暴击幸运」不锁定伤害幸运。
- **条件型特别幸运**：「拥有伤害幸运时，…使击中伤害非常幸运」在已拥有伤害幸运（配置项勾选伤害幸运 / 特别幸运，或任意外部幸运来源）时生效为全元素 roll 3 次，并锁定「伤害特别幸运」。
- **识别规则（`DamageLuckResolver`）**：扫描 `BuildAffixList` 全部非特性分组（装备 / 天赋 / 记忆 / 神格 / 契灵 / 宿命 / 棱镜 / 技能激发光环等，按 `\n` 拆行）+ 英雄特性（`HeroTraitEffects.GrantsDamageLucky` / `GrantsDamageSuperLucky`，跳过特性分组避免通用正则误读）+ 当前所选主动技能及其挂载辅助技能文本（`BuildState.SelectedCalculatorSkillId/Row`，由 `CalculatorViewModel` 写入并通过 `BuildState.SelectedCalculatorSkillPropertyName` 通知配置页）。
  - 含「伤害幸运」→ roll 2；含「非常幸运 / 特别幸运 / 超级幸运」→ roll 3；含「拥有伤害幸运」的特别幸运句 → 条件型；「暴击幸运」按 `/ ， ；` 分句，仅召唤物 / 魔灵归属句跳过（复合行「暴击幸运 / 召唤物暴击幸运 / …」自身仍生效）；「格挡幸运」不建模。
  - 排除：「受到…」「影响」（如「也会影响被辅助技能…」「受伤害幸运影响」）、「随机触发…」、「友军…」、纯召唤物归属（含「召唤物」且不含「你与」）。
  - 配置项勾选不视为外部来源，不触发锁定（避免自己锁定自己）。
- **配置页锁定勾选（`ConfigViewModel` + `ConfigView` 左卡新增「伤害幸运 / 伤害特别幸运」区块，位于神赐下方）**：
  - `EnableDamageLuck` = `BuildState.IsDamageLuckyEnabled || DamageLuckLocked`；`EnableDamageSuperLucky` 同理；`CanEditDamageLuck` / `CanEditDamageSuperLucky` 绑定 `CheckBox.IsEnabled`（锁定后不可取消，setter 也会拦截并通知 UI 回写）。
  - 锁定来源：伤害幸运 = 任一外部伤害幸运来源（特性赐予 / 限定或全局伤害幸运词缀文本 / 当前技能或辅助技能文本）；特别幸运 = 任一直接特别幸运来源，或条件型特别幸运在当前已拥有伤害幸运（外部来源或手动勾选伤害幸运）时生效。
  - `RefreshLuckLock` 解析时把配置项按 `false` 处理（只看外部来源），并传入 `BlessingSnapshot.Capture(_state)`（使惩戒预言按灵动 / 聚能层数条件授予伤害幸运时能锁定）；订阅 `Memories / HeroTraits / Equipment / Talents / Skills` 变更（`RefreshCaps` 后调用）与 `SelectedCalculatorSkillPropertyName`、`ConfigurationPropertyName`（仅当伤害幸运开关或三种祝福勾选 / 层数变化时重算，避免每次输入都重建词缀列表）；ToolTip 与摘要列出来源文本。
- **工具提示**：`DamageLuckState.DescribeRolls()` 输出「物理 1 次 / 火焰 2 次 / …」；基础点伤 `BuildFormulaHint`、秒伤 `DpsResult.FormulaHint` 命中幸运时追加 roll 次数与折算说明。

### 15.2 测试

- `tests/TorchlightBuild.Core.Tests/DamageLuckTests.cs`（10 项）：期望与暴击幸运公式；配置项驱动基础点伤改为 roll 2 / roll 3 期望（面板 + 附加点伤 + 来源行文案 + 公式提示）；元素限定幸运；特别幸运覆盖普通幸运与纯召唤物忽略；条件型特别幸运（仅挂词缀未生效 / 外部幸运生效 / 手动幸运生效 / 手动特别幸运 roll 3）；暴击幸运折算与复合行分句；武器基础与攻击附加点伤幸运期望；排除文本；`CalculatorComputation` 端到端传入配置项；`BuildState` 配置开关默认值与通知。
- `HeroTraitEffectsTests.Punishment_EqualityCondition_GrantsDamageLuckyAndAddsMaxDamageExtra` 已按「惩戒预言授予幸运状态、不再直接折算额外乘区」更新；当前全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 16. 麻痹机制（2026-12-27）

### 16.1 口径

- **状态与配置**：怪物被麻痹（`BuildState.IsMonsterParalyzed`，默认 `false`）+ 麻痹层数（`BuildState.MonsterParalysisStacks`，默认 10，setter 夹在 1–10 层）。静态计算取当前层数快照，不模拟「闪电击中概率施加麻痹」「单次击中造成最大护盾与生命之和的 10% 伤害补 1 层」「默认 2 秒逐层独立计时」等战斗时间轴过程。
- **数值**：每层使敌人受到的闪电伤害额外 `+5% × 实际麻痹效果 ÷ 100`（基础每层 5%，常量 `GameConstants.ParalysisExtraLightningDamagePercentPerStack = 5`、`MaxParalysisStacks = 10`、`DefaultParalysisStacks = 10`、`ParalysisDurationSeconds = 2`）；总增伤 = 每层 × 层数（线性相加，上限 10 层）；`ParalysisSnapshot.Build(isActive, stacks, effectPercent)` 输出 `Stacks / EffectPercent / PerStackPercent / ExtraDamagePercent / Factor = 1 + ExtraDamagePercent ÷ 100`，未勾选或 0 层时 `Factor = 1`。
- **麻痹效果词缀**：新增计算行 `CalcAffixStatRow.ParalysisEffect`（「其他」分组），复用 `CalcOtherPercentRow`：`实际麻痹效果 = (100% + 通用麻痹效果普通提高%) × Π(1 + 额外麻痹效果% ÷ 100)`，行值 = 实际 − 100%（净增益）；仅匹配通用「麻痹效果」文本（区间取上限 × 天赋点数），排除受击 / 条件 / 技能专属 / 范围光环文本（如「受到麻痹效果」「如果最近消耗过灵动祝福」「闪电伤害暴击时」「猫猫灵影 / 艾瑞卡」「范围内」「每有…移动速度」「基础效果转换为」）。
- **作用位置**：`DpsCalculator.Calculate` 新增可选参数 `ParalysisSnapshot? paralysis`，逐元素循环对闪电元素（`BasicFlatElements.Lightning`）乘 `ParalysisFactor = paralysis.Factor`（与冰结增伤、额外乘区、承伤系数、暴击期望相乘），其他元素 `×1`；`DpsElementResult.ParalysisFactor = 1`、`DpsResult.Paralysis` 记录快照。`CalculatorComputationInput` 末尾新增 `IsMonsterParalyzed` / `MonsterParalysisStacks`，`Compute` 以 `100 + stats[ParalysisEffect].ResultValue` 构造快照并传入 `DpsCalculator`（形成 `× 麻痹增伤（仅闪电）`）。公式提示、秒伤行 ToolTip、秒伤明细结果副文本 / 逐元素 ToolTip / 来源列表（「配置项 · 麻痹增伤」+ 麻痹效果词缀）均展示层数、每层数值与乘区。
- **配置页**（右卡「怪物属性」，「怪物被冰结」下方新增「怪物被麻痹」块）：`CheckBox IsMonsterParalyzed` + 层数输入 `MonsterParalysisStacksText`（宽 46，未勾选禁用；默认 10，输入低于 1 或超过 10 立即收敛回写，失焦调用 `FormatInputTexts()` 恢复）+ 「/ 10 层（上限）」+ 摘要 `MonsterParalysisSummaryText`（层数 × 每层 = 额外闪电视作增伤与乘区，含实际麻痹效果）；`ConfigViewModel.RefreshParalysisEffect()` 在词缀列表变化时缓存 `CalcAffixStatRow.ParalysisEffect` 净增益。

### 16.2 测试

- `tests/TorchlightBuild.Core.Tests/ParalysisTests.cs`（5 项）：`ParalysisSnapshot` 公式 / 10 层封顶 / 未勾选 ×1；`ParalysisEffect` 行净增益与额外乘区、区间取上限；条件 / 技能 / 范围 / 受击文本排除；端到端 `CalculatorComputation`（物理 + 闪电双元素）仅闪电乘麻痹因子、层数缩放、总秒伤增量、快照与公式提示；`BuildState` 默认值 / 层数夹取 / 配置通知。
- `AffixStatCalculatorTests.ReturnsAllNonSpecialRows_WithEmptyContributionsWhenListEmpty` 已改为动态统计非 Special 行数（新增投射物速度/穿透/弹射后不再硬编码 36）；全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 17. 技能等级额外增伤（2026-12-27）

### 17.1 口径

- **技能等级来源**：实际等级 = 技能页所选面板等级（`SkillLoadout`：默认 20；主动收录 1–21、辅助 / 被动 1–40）+ 词缀列表（装备 / 天赋 / 追忆 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜；跳过英雄特性组）中匹配该技能的「+N XX技能等级」合计（保留正负号，区间取上限，天赋节点按 `TierBadge`「N/M 点」放大 N 倍）；实际等级夹在 1 ~ `GameConstants.MaxEffectiveSkillLevel = 100`。
- **识别规则**（`Core/Calculation/SkillLevelBonus.cs`）：整段（按 `\n` 与「 / 」拆分）匹配 `+N 类别技能等级`、`+(a-b) 类别技能等级`、`(-a--b) 类别技能等级`；带条件 / 说明前缀的词缀行（「每 +1 法术技能等级，…」「没有护盾时，-5 光环技能等级」「如果最近…」「满魔时，每封印…」等）不匹配整行；「对应元素的技能等级」等未知类别忽略。
- **类别匹配**（`SkillLevelResolver.Matches`）：`全部` 匹配所有技能；`主动 / 被动 / 辅助` 按 `Skill.Kind`；`攻击 / 法术 / 火焰 / 冰冷 / 闪电 / 物理 / 腐蚀 / 投射物 / 近战 / 激发 / 贯注 / 防护 / 位移 / 持续 / 射线 / 地面 / 光环 / 魔灵 / 智械 / 召唤` 按技能 `Tags`；`核心` = 主动技能且位于主动第 1 栏（`isCoreSkill`，官方「核心技能」定义，见 29 节；不再按魔灵基础/强化/终极标签判定）；`召唤召唤物的` = 非辅助且带「召唤」标签或 `MinionSkills` 非空；`攻击投射物 / 法术投射物 / 直射投射物` = 对应标签 +「投射物」组合。
- **数据取值**：`DataLevel = clamp(实际等级, 1, Skill.MaxLevel)`。基础伤害与词缀效果按数据等级取（主动收录 1–21 级，21 级伤害倍率与 20 级相同 → 超过 20 级基础伤害与召唤物基础伤害不再变化）；`CalculatorComputation.Compute` 计算一次 `SkillLevelResolver.CollectSources(list)` 后，把选中的主动技能与挂载辅助技能分别 `Resolve` 出实际等级，传给 `BasicFlatDamageCalculator` / `AffixStatCalculator` / `SkillShotProfileResolver` / `DamageLuckResolver`（`TextAt` 内部夹到收录上限）。`BuildAffixListBuilder.BuildSkillGroups` 按实际等级取激发 / 光环技能文本（技能组在其余分组构建完成后插入到天赋之后、神格之前）。
- **额外增伤**：实际等级超过 20 时逐级叠乘：21–30 级每级 ×1.10，31 级及以上每级 ×1.08；`SkillLevelResolver.ExtraDamageFactorFor(level) = 1.10^min(max(level−20, 0), 10) × 1.08^max(level−30, 0)`（常量 `GameConstants.SkillLevelBaseCap = 20`、`SkillLevelTier1Max = 30`、`SkillLevelTier1ExtraPerLevel = 0.10`、`SkillLevelTier2ExtraPerLevel = 0.08`）。独立乘区作用于当前所选技能的全部元素秒伤（`DpsCalculator` 新增可选参数 `skillLevels`，逐元素乘 `skillLevelFactor`），代表该技能及其召唤的召唤物同享（召唤物 DPS 计算仍为占位）。
- **接入与展示**：`DpsResult.SkillLevel` 保存 `SkillLevelSnapshot`（`SkillName / BaseLevel / BonusLevel / EffectiveLevel / DataLevel / Tier1Levels / Tier2Levels / ExtraDamageFactor / Sources`，`Describe()` 输出等级与叠乘说明），`DpsCalculator` 公式提示追加「技能等级：实际 Lv.X（面板 Lv.A + 词缀 N 级）…」。`DamageLuckResolver.CollectExtraTextLines(state, list)` 按实际等级取技能与辅助文本。计算页技能下拉显示「实际 Lv.X = 面板 Lv.A + N 级」；秒伤行 ToolTip、秒伤明细结果副文本、逐元素 ToolTip 显示额外增伤倍率；来源列表新增技能等级加成来源与「实际等级与额外增伤」汇总条目。
- **未建模**：「掉落技能」自带的额外等级按词缀加成等价处理；召唤物 DPS 计算仍占位（额外增伤说明中注明召唤物同享）。

### 17.2 测试

- `tests/TorchlightBuild.Core.Tests/SkillLevelBonusTests.cs`（6 项）：额外增伤公式逐级叠乘（21 / 25 / 30 / 31 / 35 与两段级数）；技能标签匹配、区间取上限、来源累加（跃击 31 级、烈焰挥舞 29 级、狂猛 23 级）；天赋点数放大与条件文本 / 未知类别排除、复合词缀辅助等级；负加成与等级夹取（1 ~ 100）；端到端 `CalculatorComputation`（五彩魔矢面板 20 + 词缀 +5 → 25 级：数据按 21 级取、基础点伤与 21 级一致、秒伤 ×1.10^5、公式提示）；被动光环「狂猛」按实际等级取 25 级文本。
- 全量测试 **713→733→739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 18. 影袭 · 幻影（2026-12-27）

### 18.1 口径

- **影袭技能**：`Skill.HasTag("影袭")` 的主动技能：双重突刺、碎冰刺击、凋零刺击、雷光刺击。非影袭技能不适用幻影（词缀列表中的幻影词缀不计入）。
- **本体与幻影**（用户确认）：影袭技能释放时本体正常造成 1 次完整伤害；每个幻影各攻击索敌范围内一个敌人 1 次，使用与玩家相同的攻击技能、伤害与玩家一样。初始幻影数量恒为 0（`GameConstants.PhantomInitialCount`），仅由词缀 / 辅助 / 技能自身增加。
- **同目标衰减**：多个幻影同时击中同一敌人时，第 1 个幻影 100%，其余每个额外 −70%（×0.30；`GameConstants.PhantomSameTargetPenaltyPercent = 70`、`GameConstants.PhantomSubsequentDamageFactor = 0.30`；固定比例、不逐次累乘；本体不参与衰减）。单目标总倍率 = `1 + D × E`：D = 幻影伤害倍率，E = 同目标等效幻影命中次数（固定 N 个时 N≥1 → `1 + 0.30 × (N−1)`，N=0 → 0）。多目标分散无衰减，当前单目标 DPS 按同目标衰减计。
- **额外幻影伤害**：`D = Π(1 + 额外幻影伤害% ÷ 100)`（含负值，如 −5% → ×0.95），独立乘区，仅作用于幻影部分、不影响本体；现有通用额外伤害筛选已把「幻影」排除，不会重复计入。
- **概率来源按期望值折算**：`使用影袭技能时，有 33% 几率 +3 / +4 幻影数量`（传说项链·渎影）按期望计入；固定幻影为 0 时对「触发 / 未触发」分布求 `E[g(N)]`（如仅 33% +3：期望数量 0.99、等效命中 `0.33 × (1+0.30×2) = 0.528`、总倍率 ×1.528），固定 N≥1 时退化为线性 `g(N + Σp·k)`。
- **凋零刺击满层**（用户确认默认按满 5 层）：技能文本「最多叠加5层」「每层增益使该技能额外 +3% 腐蚀伤害（叠乘）」「增益层数达到上限时，+1 幻影数量」→ 固定 +1 幻影数量；腐蚀伤害额外乘以 `1.03^5 = 1.1593`（仅腐蚀元素，`DpsElementResult.SelfBuffFactor`）。
- **文本识别**（`Core/Calculation/PhantomProfile.cs`）：
  - 词缀列表（跳过英雄特性分组；按 `\n` 与「 / 」拆段）：整行 `+N 幻影数量`（固定相加，天赋点数按 TierBadge「N/M 点」放大）；整行 `使用影袭技能时，有 P% 几率 +N 幻影数量`（概率期望）；整行 `额外 ±X% 幻影伤害`（区间取上限）。
  - 已挂载辅助技能文本：整行 `被辅助技能 +N 幻影数量`（惑影重重，全等级 +2）。
  - 所选技能自身文本：满层增益行与每层增益行。
  - 带前缀的条件行（`范围内的所有传奇中型天赋还获得：额外 +6% / 10.5% 幻影伤害`）、条件型 `增益层数达到上限时，+1 幻影数量`（作为词缀列表行时）、`幻影击中敌人时，X% 几率 +Y% 攻击速度`、`±X% 幻影索敌范围`、`影袭技能范围` 等不计入。
- **本轮先不建模**：异度棱镜「范围内的所有传奇中型天赋还获得：额外 +6% / 10.5% 幻影伤害」、乱影匕首「幻影击中敌人时几率 +攻击速度」、冥王神格「放逐：影袭」（释放攻击位移技能后额外 +5% 影袭技能伤害 / 触发 2 次核心影袭技能）、冲锋战吼「每影响一个敌人影袭技能额外 +4.95% 伤害」、双生天命幽灵蜂的索敌 / 技能范围（范围不影响单目标 DPS）、破碎日环占位文本。
- **接入**：`CalculatorComputation.Compute` 解析一次 `PhantomSnapshot`（`IsPhantomSkill / DeterministicPhantomCount / ExpectedProcPhantomCount / ExpectedPhantomCount / EffectivePhantomHits / PhantomDamagePercent / PhantomDamageFactor / SingleTargetFactor / Sources / SelfBuffStacks / SelfBuffCorrosionExtraPercentPerStack / SelfBuffCorrosionFactor`），传给 `DpsCalculator.Calculate`（逐元素 `× SingleTargetFactor`，腐蚀元素额外 `× SelfBuffCorrosionFactor`），`DpsResult.Phantom` 回传，`DpsElementResult.PhantomFactor / SelfBuffFactor` 记录；公式提示、秒伤行 ToolTip、明细结果副文本、逐元素 ToolTip 与来源列表（各「影袭 · 幻影」来源行、影袭幻影倍率汇总行、凋零刺击满层增益行；非影袭技能不展示）均已接入。未新增计算行。

### 18.2 测试

- `tests/TorchlightBuild.Core.Tests/PhantomTests.cs`（6 项）：0 幻影仅本体与非影袭技能返回 `None`；固定数量相加（含多行装备词缀、双空格、负额外伤害、条件 / 范围 / 攻速行排除）与同目标衰减（N=4 → E=1.9，D=1.33 → ×3.527）；概率期望（仅 33% +3 → 0.528 等效命中、固定 2 + 33% +4 → g(3.32)）；辅助惑影重重 +2 与凋零刺击满 5 层（+1 幻影、×1.03^5 腐蚀）；端到端 `CalculatorComputation`（雷光刺击 +2 幻影 / +40% 幻影伤害 → 倍率 2.82、非影袭跃击不变、公式提示）；凋零刺击满层仅腐蚀元素吃 ×1.03^5、全部元素吃幻影 ×2。
- 全量测试 **733→739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 19. 光环效果对光环技能的加成（2026-12-27）

### 19.1 口径

- **检查结论**：此前「光环效果」只作为「其他」分组的一行展示（`CalcAffixStatRow.AuraEffect`），没有被任何计算消费——技能页携带的被动光环技能效果行按技能原文原样进入词缀列表，**不享受光环效果加成**。本轮已接入。
- **通用光环效果**：`实际通用光环效果 = (100% + 通用普通提高% 合计) × Π(1 + 额外光环效果% ÷ 100)`（行值 = 实际 − 100；`AffixStatCalculator.CalculateAuraEffect` 为同一口径的轻量解析，不叠加祝福 / 特性）。专属「X% 技能名光环效果」仍不计入该行（保持原口径）。
- **专属光环效果**：`X% 技能名光环效果`（如 `+(20-30)% 暴虐光环效果`、`+120% 狂猛光环效果`、`+(120-140)% 腐蚀增幅光环效果`）按普通提高并入同名光环技能：区间取上限、天赋节点按 TierBadge「N/M 点」放大、跳过含「不受 / 该技能 / 被辅助技能 / 几率 / 上限 / 每 / 时，/ 否则」的行；仅匹配完整技能名（「狂猛」不作用于「精密 狂猛」）。
- **每个光环技能的实际光环效果**：`实际 = (100 + 通用普通 + 该技能专属普通) × 通用额外乘区 = 通用实际 + 专属普通 × 通用额外乘区`；倍数 = 实际 ÷ 100。例：通用 `+50% 光环效果` + `额外 +50% 光环效果`（通用实际 225%）+ 专属 `+120% 狂猛光环效果` → 狂猛 (100+50+120)×1.5 = 405%（×4.05），疾速仍 225%（×2.25）。
- **效果数值放大**：仅技能页携带的被动光环技能生效；按倍数放大效果行中的百分比数值与带效果标签的固定值（生命 / 魔力每秒自然回复、每秒施加加剧值、最大护盾、护甲值、闪避值），保留原符号与最多两位小数（四舍五入 AwayFromZero）。含「光环效果」或「不受光环效果影响」的行原样保留（如 `+25% 召唤物侵略性（不受光环效果影响）`、`每层增益使该技能额外 2.5% 光环效果…`）；条件参数（`10 米`、`8 个`、`4 秒`、`40 次`、`5 层`）不放大。放大后的文本写回 `BuildAffixLine.Text`，后续全部计算（Dps / 属性 / 来源明细 / 右侧词缀总览）自动按放大后的数值生效；**激发技能不享受光环效果**。
- **展示**：光环技能分组副标题追加 `· 实际光环效果 103%（效果数值 ×1.03）`；词缀总览与来源明细显示放大后的效果数值。
- **接入**（`Core/Calculation/AuraEffectBonus.cs`）：`AuraEffectModifier`、`AuraEffectBonus.CollectSpecific / SumForSkill / ResolveActualPercent / ResolveFactor / ScaleText`；`AffixStatCalculator.CalculateAuraEffect`；`BuildAffixListBuilder.BuildSkillGroups` 以「不含技能组的词缀列表」为 basis 读取通用与专属光环效果，逐个光环技能计算实际光环效果并缩放效果行。未新增计算行。
- **未建模（已知边界）**：
  - 辅助技能「光环增幅 / 无私 / 自私 / 多则能成 / 律己 / 全神贯注 / 遇强则强 / 人多势众」的 `被辅助技能 ±X% 光环效果` 已接入：`SupportDamageResolver.ResolveAuraSupportEffect` 只读取挂在该光环槽位的辅助，普通并入 `specificPercent`、额外独立乘区放大该光环自身（见 29 节；条件型光环辅助如多则能成 / 遇强则强 / 人多势众当前按词面数值直接计入，不做层数/敌我条件折算）；
  - 传奇「独行者之靴」的 `你拥有 20 级精密 XX 光环` 不生成光环技能效果行（未解析为技能），不享受；
  - 条件性光环效果行（`周围至少有 1 个敌人时， +30% 光环效果`、`每 +1% 魔力封印补偿, +1% 光环效果`、`被 (3-4) 个或以上的光环影响时，+(38-45)% 光环效果` 等）沿用原口径不计入通用 / 专属光环效果；
  - 暴虐「每层增益使该技能额外 2.5% 光环效果」为叠层条件且数据标注不受光环效果影响，不建模。

### 19.2 测试

- `tests/TorchlightBuild.Core.Tests/AuraEffectBonusTests.cs`（4 项）：`ScaleText` 缩放百分比 / 固定值并保留条件参数与空格、跳过「不受光环效果影响 / 光环效果」行、系数 1 不改写；`CollectSpecific` 收集专属词缀（区间上限、天赋点数放大、负值、跳过通用与条件、仅匹配完整技能名）且通用行仍只统计通用词缀；`ResolveActualPercent`（通用 +50% 与额外 +50% → 225%；再叠加专属 +120% → (100+50+120)×1.5 = 405%）；端到端 `BuildAffixListBuilder`（宿命 +3% 光环效果 → 武器增幅 / 激进号令 `+35%` 变 `+36.05%`、`+25% 召唤物侵略性（不受光环效果影响）` 原样、副标题含 `实际光环效果 103%` 与 `×1.03`、额外伤害加成词缀贡献 36.05）。
- 全量测试 **739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 20. 英雄特性实现状态标记（2026-12-27）

### 20.1 口径

- 需求：选择英雄特性弹窗里，给所有特性打上实现状态标记——目前「狂人 雷恩 · 怒火」（`Anger`，狂人1）、「圣枪 卡里诺 · 荣光游侠」（`Ranger_of_Glory`，枪1）、「圣枪 卡里诺 · 至暗掠影」（`Lethal_Flash`，枪2）、「圣枪 卡里诺 · 战火狂徒」（`Zealot_of_War`，枪3）、「猫眼 艾瑞卡 · 疾风追猎」（`Wind_Stalker`，猫1）、「狂人 雷恩 · 怒影」（`Seething_Silhouette`，狂人2）与「神谕者 希雅 · 众神之伟智」（`Wisdom_of_The_Gods`）标记为「已完成」，其余 22 个英雄特性全部标记为「未实现」。
- 判定集中在新文件 `Core/Heroes/HeroImplementation.cs`：`ImplementedHeroIds`（`IReadOnlySet<string>`，精确 Ordinal 匹配）= `Anger`、`Lethal_Flash`、`Ranger_of_Glory`、`Seething_Silhouette`、`Wind_Stalker`、`Wisdom_of_The_Gods`、`Zealot_of_War`；`IsImplemented(string? heroId)`（null / 空 / 未知 id 均 false，区分大小写）、`IsImplemented(Hero)`、`LabelFor(Hero)`（`已完成` / `未实现`）。后续某英雄特性做完计算，把 id 加入集合即可自动变为「已完成」，无需改界面。
- 界面：`HeroOptionViewModel` 新增 `IsImplemented` / `ImplementationLabel`；选择英雄特性弹窗卡片标题（如「狂 1」「月 I」）右侧加状态小徽标——已完成为绿色（`Brush.Success` + 深绿底 `#153326`），未实现为灰色（`Brush.TextMuted` + 灰底 `#1C2635`）；卡片 ToolTip 追加 `· {已完成 / 未实现}`。当前选中的 ✔ 角标不变，与状态徽标互不影响。
- 仅在选择英雄特性处体现；角色页特性详情、节点图、计算等其它区域不做标记。

### 20.2 测试

- `tests/TorchlightBuild.Core.Tests/HeroImplementationTests.cs`（3 项，2026-12-30 时空流逝登记后同步）：已实现集合恰为 `Anger`、`Lethal_Flash`、`Ranger_of_Glory`、`Seething_Silhouette`、`Spacetime_Elapse`、`Wind_Stalker`、`Wisdom_of_The_Gods` 与 `Zealot_of_War`（排序后）且都存在、八者标签为「已完成」；其余 20 个英雄全部「未实现」；null / 空 / 未知 id / 大小写不同（`anger`）均为未实现。
- 全量测试 **739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 21. 「每有 1 层祝福」类条件词缀统一结算（2026-12-27）

### 21.1 口径

- 需求：`每有 1 层聚能祝福，额外 +(13–14)% 冰冷伤害` 这类「每有 1 层 X 祝福，获得词缀效果」的词缀，必须按所勾选祝福的**当前层数**放大；此前只有 `AffixStatCalculator` 走 `BlessingSegmentEvaluator`（`MaterializeSegments` 的 `StackScale`），基础点伤、抗性、穿透等自行遍历词缀文本的解析器完全未接入条件与层数放大。
- 统一入口：`BlessingSegmentEvaluator.ResolveCaps(BuildAffixList, BlessingSnapshot?, HeroTraitEffects? = null)` —— 勾选任意祝福时返回有效层数上限（优先 `traitEffects.EffectiveCaps`，否则 `ComputeCaps(list)`），未勾选任何祝福时返回 `null`（不做条件过滤与层数放大，原文本常驻计一次）。各解析器对每个换行分段调用 `TryEvaluate(segment, blessings, caps, out stackScale)`：返回 `false` 整段跳过（0 层 / 阈值不满足 / 未达上限条件），返回 `true` 时数值 × `stackScale`（「每有 / 每拥有 1 层 X 祝福」= `min(当前层数, 上限 N 层/次)`；「每 1 层」「每有1层」去空格写法同样匹配）。
- 接入范围：
  - `AffixStatCalculator`（原有）：通用 / 攻击 / 法术 / 元素**额外**伤害、法术 / 攻击暴击伤害、暴击值（百分比）、双倍伤害几率、护甲 / 闪避 / 力量等属性、技能范围、技能效果持续时间、冰结 / 麻痹效果、投射物数量等全部走 `MaterializeSegments` 的行。
  - `BasicFlatDamageCalculator`（本次新增 `blessings` / `traitEffects` 可选参数，状态重载与 `CalculatorComputation` / `BurstSkillCalculator` 传入）：`攻击和法术附加 X - Y 火焰伤害` 等附加点伤（均值 × 层数）、`+(15-20)% 火焰伤害，最多叠加 6 层` 等元素普通增伤（× `min(层数, 上限)`）、`+(4-6)% 元素伤害` 普通增伤（作用于火 / 冰 / 电）、输出伤害转化比例（× 层数）。
  - `ResistanceCalculator.Calculate(int level, BuildAffixList, BlessingSnapshot? = null)`：`每有 1 层坚韧祝福， 1.5% 元素抗性和腐蚀抗性，最多叠加 18 层` 等抗性 / 抗性上限词缀 × 层数（带 `最多叠加 N 层` 截断）；`CalculatorComputation` 传 `input.Blessings`。
  - `MonsterMitigationCalculator.Calculate(BuildAffixList, armor, resistance, BlessingSnapshot? = null)`：`每有 1 层灵动祝福，伤害穿透 1% 元素抗性` 等穿透词缀 × 层数；`CalculatorComputation` 传 `input.Blessings`。
- `BasicFlatDamageCalculator` 同时补齐两处文本格式：① 附加点伤 `点` 字可省略（`攻击和法术附加 (7-8) - (9-10) 火焰伤害` → 端点均值 `(7.5 + 9.5) / 2 = 8.5`）；② `元素普通伤害加成` 支持 `元素伤害` 标签（非「额外」，作用于火 / 冰 / 电；`额外 …% 元素伤害` 仍只走额外乘区）。
- 未勾选对应祝福时行为不变：`每有 1 层 X 祝福` 词缀按原文本常驻计 1 次（既有口径与测试保留）。
- 仍未建模的同类词缀（机制本身未支持，非层数放大问题）：生命自然回复速度 / 每秒自然回复生命、点燃几率、每秒施加加剧值、冰冻状态持续时间与抗击退等控制时长、`每有 1 层 X 祝福` 的承伤转化（`受到` 转换不计入输出）。

### 21.2 测试

- `tests/TorchlightBuild.Core.Tests/BlessingPerStackAffixTests.cs`（6 项）：用户示例 `每有 1 层聚能祝福，额外 +(13-14)% 冰冷伤害` 5 层 → 冰冷额外 ×1.70（含聚能基础 ×1.25）、0 层跳过、未勾选原样 +14%；附加点伤 `(7-8) - (9-10)` 5 层 → 8.5 × 5 = 42.5 且 0 层 / 未勾选行为；`+(15-20)% 火焰伤害，最多叠加 6 层` 5 层 / 10 层截断 6 层 / 0 层，`+(4-6)% 元素伤害` 3 层 → 火冰电各 +15%；抗性 `1.5% 元素抗性和腐蚀抗性，最多叠加 18 层` 4 层 +6 / 30 层截断 +27 / 0 层 / 未勾选 +1.5；`伤害穿透 1% 元素抗性` 4 层 → 火冰电各穿透 4%、0 层 0、未勾选 1%；`每有1层灵动祝福， -24% 暴击值，最多叠加 4 次` 5 层截断 −96%。
- 全量测试 **894 项**（Debug / Release 全部通过，`dotnet build` 0 警告 0 错误）。


## 22. 计算页：爆裂并入「选择技能」（仅狂人1，2026-12-28）

### 22.1 口径与实现

- 需求：计算页不再单独列「特殊技能」下拉；选择英雄特性为狂人1（狂人 雷恩 · 怒火，`SpecialSkillDatabase.BurstHeroId = "Anger"`）时，爆裂默认出现在「选择技能」下拉选项里。
- `SpecialSkillDatabase.ForHero(heroId)`：仅 `Anger` 返回 `[Burst]`，其他英雄 / null 返回空；`CalculatorSkillOptionViewModel` 新增 `SpecialSkill` / `IsSpecialSkill`，特殊技能行号固定 `-1`（不占技能栏位）、面板等级 20、类型「特殊技能」，显示格式 `爆裂（特殊技能 · Lv.20 · 怒火）` / 带等级加成时 `实际 Lv.X = 面板 Lv.20 + N · 怒火`。
- `CalculatorViewModel.ResolveSkillSelection` 在主动技能列表后追加 `ForHero(heroId)` 选项；`RunRefreshAsync` 将选中爆裂映射为 `SpecialSkillDefinition.ToSkillView()` + `SelectedSkillLevel = 20`，向 `CalculatorComputation` 传入 `SelectedSkill = 爆裂视图` 与 `SpecialSkill = Burst`；普通技能仍按原逻辑。选中爆裂时不再读取技能栏辅助（行号 -1）。
- 输出：选中爆裂时主「秒伤」显示 **爆裂 DPS = 单次期望伤害 × 触发频率**（`BurstSkillCalculator` 结果），ToolTip / 明细四卡改按爆裂口径展示（爆裂基础伤害 / 触发频率 / 单次伤害乘区 / 秒伤）并列出爆裂等级 / 伤害 / 冷却 / 范围 / 怒气来源；击中分组追加爆裂技能等级 / 单次期望伤害 / 冷却 / 触发频率 / DPS / 范围 / 怒气收支行。`BurstSkillCalculator` 在选中爆裂时以爆裂自身（攻击标签）作为主技能判定，攻击速度来自武器，仅在暴气状态下由攻击命中触发。
- 清理：删除 `CalculatorViewModel.SpecialSkillOptions` / `SelectedSpecialSkill`、`CalculatorSpecialSkillOptionViewModel` 与 `CalculatorView.xaml` 的「特殊技能」列；移除 `BuildState.SelectedSpecialSkillId` 及其 BD 导出 / 导入字段（旧配置 JSON 中多余字段由反序列化忽略）。
- 界面：`CalculatorView` 技能区列宽由 `* / 170 / Auto / 172` 改为 `* / Auto / 172`，选择技能提示补充「选择狂人1（怒火）时爆裂会默认出现在此下拉中」。

### 22.2 测试

- `AngerTraitTests.Burst_AvailableInSkillSelection_OnlyForAngerHero`：`SpecialSkillDatabase.ForHero("Anger")` 返回爆裂，默认英雄 / null 为空。
- `AngerTraitTests.CalculatorComputation_BurstSelectedAsSkill_ComputesBurstWithSkillLevelBonus`：以爆裂作为 `SelectedSkill` 传入完整计算（狂人1 + +5 攻击技能等级），`result.Burst.SkillLevel = 25`、技能等级乘区 ×1.10^5、单次期望 / 触发频率 / DPS > 0、`BurstSkillLevel` 行 = 25。
- `BuildDataTransfer_RoundTrips_AngerRage_AndFourthMemory` 去掉已删除的特殊技能字段断言。
- 全量测试 **894 项**；合并远端（追忆复苏 / 药香师特性等）后全量 **894 项**（Debug / Release 全部通过，`dotnet build` 0 警告 0 错误）。


## 全局 ToolTip 悬浮延迟（2026-12-28）

- 全应用 ToolTip 默认弹出延迟由 WPF 默认 **1000ms** 改为 **500ms**：`App` 构造函数中 `ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(App.ToolTipInitialShowDelayMs))`（`App.ToolTipInitialShowDelayMs = 500`），对所有未显式设置的「挂 ToolTip 的元素」生效。
- `ToolTipService.InitialShowDelay` 由 `PopupControlService.BeginShowToolTip → GetInitialShowDelay(owner)` 按**挂着 ToolTip 的元素**读取，在 `ToolTip` 样式里设置附加属性无效：`SkillView.xaml` 本地 ToolTip 样式里原先的 `InitialShowDelay=250` / `ShowDuration=60000` 两个无效 setter 已删除（技能页提示现走全局 500ms）。天赋页显式写在元素上的 `InitialShowDelay`（180 / 200 / 250ms）仍优先于全局默认值。
- 其余默认值不变：`BetweenShowDelay = 100ms`（上一个提示收起后 100ms 内移到另一带提示控件立即显示）、`ShowDuration = int.MaxValue`（鼠标不移开一直显示）。


## 23. 传奇装备「随机一条词缀」候选池抓取、入词缀库与可选（2026-12-28）

### 23.1 口径与实现

- **需求**：传奇卡片上的「随机一条 XX 词缀」「<随机…>」等占位文本不是真实词缀，真实候选在各传奇装备的 tlidb 详情页（如 `https://tlidb.com/cn/Pentagram_Astrolabe`）底部橙色标题的候选卡片中；要求脚本抓取这些候选词条并进入词缀库，同时让传奇装备上的占位行可以选择这些词条（不再是只读占位文本）。
- **抓取**（`tools/fetch_tlidb_legendary_equipment.py`）：24 件含占位文本的传奇装备详情页（离线缓存 `tools/.cache/equip/legendary_detail/<slug>.html`）解析 `DETAIL_CARD_RE` 卡片，只取 `card-header` 属性含 `#ffc130` 的候选卡片；标题以「已侵蚀」结尾为 T0 池、否则为 T1 池，`parse_detail_choice_groups` 解析 `tierParent` 下每个直接子条目为一条候选，普通 / 侵蚀两两配对并要求组数、标题、条数一致；`attach_placeholder_choices` 按标题与占位行配对（多组按序一一配对，组少则共享第一组）写入 `choices`；`validate_choice_affixes` 校验同 `id` 定义一致、候选 modifierId 不与固定词缀 / 其它候选冲突。`--offline` 重生成 `src/TorchlightBuild.Core/Data/legendary_equipment.json`：47 行占位文本全部带 `choices`，去重后 233 条候选 / 466 个 modifierId，顶层 `choiceAffixCount = 233`。
- **数据模型**：`LegendaryEquipmentEntry.ChoiceOptions` / `HasChoiceOptions`；`LegendaryEquipmentDefinition.ChoiceAffixes` / `ChoiceAffixCount`（首次出现顺序去重）；`LegendaryEquipmentDatabase.AllChoiceAffixes` / `ChoiceAffixCount`；固定与候选词缀统一登记查询表（`FindAffix` / `FindAffixByModifierId`）；`FromJson` 的 `choiceCache` 让相同 `id` 候选复用同一实例，内容不一致报错；`SameTier` 比较 modifierId / template / text / ranges。
- **词缀库**：`AffixCatalogBuilder` 新增 `LegendaryChoicePoolTag = "随机词缀"` 与 `FromLegendaryChoiceAffix`，固定传奇词缀之后追加全部候选（233 条，下标 5343 起）；候选条目 `Tags = [传奇装备, 装备类型, 装备名, 随机词缀, ...所属占位文本]`、`Category` = 「类型 · 装备名」、`EffectText` = T0 文本、两档 `T0 侵蚀 / T1 普通`。词缀库总数 5426 → **5659**（传奇装备 1437 → **1670**；后续删除 13 条通用占位示例词条后现为 **5646**，候选起点 5330）。
- **装备页与数据流**：占位行候选可经 `SetLegendaryEntryChoice` 选择，支持 T1/T0 与数值 roll，`LegendaryEntryChoiceModifierIdAt` 返回 T1 modifierId；BD 导出导入沿用 `legendaryEntryChoiceIds`；`EquipmentView.xaml` 逐条档位弹窗候选下拉标签「光环」→「候选」、宽 235 → 300、加 ToolTip 与自定义 `ItemTemplate`（`CharacterEllipsis`）；`EquipmentViewModel` 摘要 / 计数文案把「候选光环」改为通用「候选词缀」，`LegendaryAffixTierSummaryText` 显示「共 N 个词条位（固定词缀 X 条 · 候选词缀 Y 条）· 当前档位…」。
- **数据注意**：五芒星盘第 3 / 4 组占位文本与候选用词在 tlidb 原始页面互换（「冰冷点伤」占位下 T1 / T0 文本写「闪电伤害」，「闪电点伤」占位下写「冰冷伤害」），按页面原文保留、不做猜测修正。

### 23.2 测试

- `AffixCatalogTests` 更新总数 / 段落 / 字段 / 关键词过滤断言：总 5659 条、传奇 1670（固定 1437 + 候选 233）；候选段自下标 5343 起与 `AllChoiceAffixes` 同序，首条 `legendary.throat-slasher.51270731`、末条 `legendary.pantheons-elegy.55534361`；五芒星盘 10 条、幻造奇美拉 65 条（同 Category 合计 68 = 3 固定 + 65 候选）；额外标记固定 220 + 候选 46 = 266；关键词「传奇装备 魔灵之源」11 条、「随机一条传奇词缀」65 条、「巨力之神」33 条（含候选悼言）等。
- `LegendaryEquipmentDatabaseTests`：新增候选总数 / 去重 / 与固定词缀互不重叠断言、每条占位行 `HasChoiceOptions` 与逐候选两档 / 查询断言；五芒星盘 5 行各 2 候选、幻造奇美拉 3 行共享 65 条（同一实例）、森罗行迹 3 行 2 / 3 / 5 条去重 10、泛泛倾心 4 行共享 29、伪神之蜕 4 行共享 6、悼神 6 与 24 条池共享 6 条、我即是真理 5、前人未抵之境 10；新增 `FromJson_ParsesChoiceOptions_AndSharesIdenticalChoices`、`FromJson_RejectsInvalidChoice`（6 组非法候选数据）、`FromJson_RejectsConflictingChoiceDefinitions_AndModifierIdCollisions`。
- `EquipmentLoadoutTests`：`Legendary_Placeholder_Has_No_Roll_And_SetRollValues_Normalizes_Input` 改用带纯占位行的自定义定义验证无候选占位不可 roll / 切档（现有 47 行占位均已带候选）；`LoneWalkers_RandomPrecisionAura_Options_Are_Selectable_As_Roll` 末尾改为验证无候选占位与固定词缀不可选候选；新增 `Pentagram_Placeholder_ChoiceOptions_Are_Selectable_As_Roll`（5 行独立候选、默认 T1 满值、切候选、roll / 非法参数、切 T0 保留候选重置 roll、侵蚀下切候选、副本独立、达摩束带占位位于固定词缀之间仍可选候选并 roll）。
- 全量测试 **816 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。


## 24. 追忆复苏英雄特性限定匹配修复（2026-12-28）

- **问题**：追忆复苏 37 条英雄限定词缀的规则已存在，但实际不可用：
  1. 词缀限定写作「狂人·雷恩|怒火」（间隔号），英雄数据 `Hero.Name` 为「狂人 雷恩」（空格），`MemoryRevivalRules.IsUsableBy` 严格比较全部失配，启用过滤后 37 条会被全部过滤掉；
  2. `MemoryEditor.SetHeroContext` 只在 `ReloadFromState`（导入配置）调用，初始加载与切换英雄的 `LoadHero` 未调用，`_heroName` 常为空，复苏词缀下拉会列出全部 83 条（含其他英雄专属词条）。
- **修复**：
  - `MemoryRevivalRules.IsUsableBy` 比较前归一化名称（去掉空白与 `· / • / ・ / ‧`）；基础特性按 `Hero.TraitName` 比较（「最终之人」即 `TraitName`，基础特性节点名是「我即最终之人」）。
  - `CharacterViewModel.LoadHero` 在切换英雄后调用 `MemoryEditor.SetHeroContext(...)`，并调用 `MemoryLoadout.RemoveUnusableRevivalAffixes(hero.Name, hero.TraitName)` 移除不适用于新英雄的已选复苏词缀（有移除时刷新槽位 / 编辑器并通知计算）。
  - `MemoryLoadout.CanSetRevivalAffix` 增加可选 `heroName / baseTraitName` 参数（传入时校验可用性）；新增 `RemoveUnusableRevivalAffixes`（返回被移除的词缀）。
  - `HeroTraitSnapshot.FromState` 的 `SelectedRevivalAffixId` 仅在所选复苏词缀对当前英雄可用时输出（防止不匹配词缀进入怒影等专属计算）。
  - `BuildDataTransfer.Import` 在恢复追忆后调用 `RemoveUnusableRevivalAffixes`，移除的词缀写入导入警告。
  - `MemoryEditorViewModel.Refresh` 在残留不适用词缀时徽标显示「不适用当前英雄」并提示不生效；候选列表按当前英雄 / 基础特性过滤。
- **测试**：`MemoryOptionalSlotsTests` 新增 `HeroLimitedRevivalAffixes_MatchRealHeroNames`（37 条限定覆盖全部 28 个真实英雄形态、间隔号 / 空格等价）、`SwitchingHero_RemovesRevivalAffixThatOnlyWorksForOtherHero`、`HeroTraitSnapshot_OnlyExposesRevivalAffixUsableByCurrentHero`、`ImportJson_RemovesRevivalAffixNotUsableByImportedHero`；全量 **816 项**（Debug / Release 通过），`dotnet build` 0 警告 0 错误。


## 25. 词缀库未实现词缀清单文档（2026-12-28）

- **文件**：仓库根目录 `docs/未实现词缀清单.md`（与 `README.md` 同级，`README.md` 功能现状 / 词缀库行 / 待办段已加入链接与说明）。
- **口径**：以词缀库 `AffixCatalogBuilder.Build()` 的 5659 条条目为全集，逐条单独放入 `BuildAffixList` 运行 `CalculatorComputation.Compute`（对比除 `AffixList` 外的完整结果 JSON）及 `SkillLevelResolver.Resolve` / `BlessingSegmentEvaluator.ComputeCaps`，累计 63 组计算上下文（2026-12-28 首次清单时为两轮 50 组）（多技能标签 / 局部武器 / 双持 / 祝福 / 幸运 / 冻伤 / 麻痹 / 怪物护甲抗性 / 特殊技能爆裂 / 怒火怒影荣光游侠药香师众神之伟智特性快照等）均无任何变化才判为「未参与」。按整条判定（多行词缀任一行生效即算参与）。
- **结果**（2026-12-28 词条未生效修复后 63 组上下文重测，详见第 29 节与 `docs/未实现词缀清单.md`）：未参与 **1863 条**（参与 3796 条，较旧清单 2091 净减少 228 条未参与项、0 条回退）：追忆 96/234、通用词条 3/13（`AffixLibrary.CreateWithSeedData` 种子演示数据）、天赋 320/1014、装备 715/2534（局部「该装备」词缀需在武器快照 `LocalLines` 中测试）、高塔序列 50/111（文本部分可解析但未接入自动词缀列表）、传奇装备 632/1670（固定 515/1437 + 随机候选 117/233）、追忆复苏 47/83（含 19 条英雄限定；其余英雄限定已通过专属开关或部分文本参与）。
- **已排除的特殊实现复苏词条**：6 条「基础特性新增基础特性槽位」（`memory_revival.500101600/601/700/701/800/801`，经 `MemoryLoadout.BaseTraitSlotRevivalSource` 解锁 0 号槽；槽位数值缩放固定 `ArtificialMoonValueScale = 0.4` 未按词条区间 roll）；「先古憎恶」「目击星坠的荒原」「皇家军火库」3 条经 `HeroTraitSnapshot.SelectedRevivalAffixId` 进入专属计算（已用与单测一致的完整特性快照验证开启前后 `Compute` 输出不同）。
- 本次仅新增/修改文档，未改代码与测试（全量测试仍为 816 项）。
- **后续（T-01，2026-12-30）**：本节为历史记录；生成脚本已固化到 `tools/affix_audit/`，`docs/未实现词缀清单.md` 与三分类总表 `docs/词缀库/词缀实现状态.md` 改由 `gen_affix_status.py` 同源生成，当前计数与口径见第 52 节。


## 26. 追忆复苏选择器合并同类 T 阶与可选 roll 值（2026-12-28）

- **需求**：追忆复苏词缀选择时参考装备词缀选择（`EquipmentAffixPickOptionViewModel`），把同类词条的不同 T 阶合并成一张候选卡，卡内选 T 阶并可选 roll 值。
- **分组口径（Core）**：
  - `MemoryRevivalAffixGroup`（`Core/Memories/MemoryRevivalAffixGroup.cs`）：「复苏词缀」按 `Type + "|" + id[..^1]`（modifier-id 去末位前缀）归族；「特殊随机词缀」各只有 T0 单档，按 `Type + "|" + id` 各自成组。不能按「数字替换为 # 的模板文本」分组——部分非区间固定数跨档不同（如麻痹 5 层 vs 1 层、腐蚀恶化 20% vs 15%/10%）会把同族拆散。
  - `MemoryRevivalDatabase.Groups` 共 **60 组** = 复苏词缀 13 组（10 组 T1~T3 + 本源/奋进/守己「基础特性新增基础特性槽位」3 组 T1~T2，三者因 id 前缀不同互不混并）+ 特殊随机词缀 47 组；组内按 `Tier` 升序（由好到差），第 0 档默认选中；`GroupsForHero(heroName, baseTraitName)` 按英雄限定过滤组（同组各档 HeroLimitation 一致）。
  - 词缀库（`AffixCatalog`）仍按 83 条原始定义收录，不受影响。
- **区间解析与 roll 渲染（Core）**：
  - `MemoryRevivalAffixDefinition` 新增 `Ranges`（正则 `\(...\)` 支持 en-dash `–`、`-`、`~`，含负数区间如 `(-60–-55)`，解析为 `EquipmentAffixRange` 并按括号后是否紧跟 `%` 标记 `Percent`）、`DefaultRollValues()`、`NormalizeRollValues(rollValues)`（对齐区间数、越界钳制到 [Min,Max]、非有限数/缺位取上限）、`EffectTextForRolls(rollValues)`（把整段 `(min–max)` 替换为所选数值，保留外部 `+` / `%`，未传默认满值）。注意原有 `MemoryAffixTier` 的区间正则只认 `[-~]` 不认 en-dash，故未直接复用其解析。
- **状态与导入导出（Core）**：
  - `MemoryState.RevivalAffix` 仍存词缀库中对应 T 阶的规范定义（`Id` 为该档 modifierId，`EffectText` 保留原始区间文本，因此 `SelectedRevivalAffixId` 专属开关、`BaseTraitSlotRevivalSource` 槽位解锁逻辑不变）；新增 `RevivalAffixRollValues`（对齐 `Ranges`）、`RevivalAffixEffectText`（按 roll 渲染）、`SetRevivalAffix(definition, rollValues = null)`（默认满值）与 `SetRevivalAffixRoll(rangeIndex, value)`；清空时同步清空 roll 值。
  - `MemoryLoadout.SetRevivalAffix` 增加可选 `rollValues` 参数（传空词缀清槽逻辑不变）；`MemorySlotSnapshot` 新增 `RevivalRollValues`（`List<double>?`），`BuildDataTransfer` 导出/导入保留 roll 值，旧配置无该字段时默认满值。
  - 0 号槽数值缩放口径见第 40 节：已由固定 `ArtificialMoonValueScale = 0.4` 改为随「基础特性新增基础特性槽位」词缀 roll 区间变化（默认满值 -55% → ×0.45）；复苏词缀进入 `BuildAffixList` / 计算的现有范围不变。
- **界面与 ViewModel（App）**：
  - 新增 `RevivalAffixPickOptionViewModel`（含 `RevivalAffixTierOption` 复用 `MemoryTierOptionViewModel`、roll 项 `RevivalAffixRollFieldViewModel` + `MemoryRollOptionViewModel`）：多档显示 T 阶下拉（`Label` = `T1 · 单行效果文本`，下拉项 `TextWrapping="Wrap"` 展示全文），单档特殊随机显示括号名 `Name`；波动区间右侧各出一个 roll 下拉（默认满值，切 T 阶时按原区间品质比例 `RatioForValue`/`ValueAt` 映射到新档，注意必须在更新 `_selectedTierOption` 前先取旧档区间计算比例）；下方 `SelectedTierText` 实时预览 roll 后效果，`MetaText` 显示档位数 / 英雄限定；「选择」按钮按当前 T 阶 + roll 值入槽。重开选择器时若某组包含当前已选 `Id`，自动回填该档位与当前 roll 值。
  - `MemoryEditorViewModel.PickerCandidates` 改为 `IReadOnlyList<object>`：`CharacterView.xaml` 的 `ItemsControl` 去掉单一 `ItemTemplate`，改在 `ItemsControl.Resources` 放两个按 `DataType` 区分的 `DataTemplate`（`MemoryPickerCandidateViewModel` 原单行按钮模板、`RevivalAffixPickOptionViewModel` 族卡片模板）。选择器弹层宽 520→670、MaxHeight 360→520（父弹窗宽 700）；新增 `RevivalTierComboBoxStyle`（闭合单行省略，弹层项换行）。已选行 `RevivalAffixDetail` 改用 `memory.RevivalAffixEffectText`（roll 后文本），徽标仍显示 T 阶 / 英雄限定。
- **测试**：新增 `MemoryRevivalTierMergeRollTests` 8 项（60 组构成与 83 条全覆盖、槽位三族不混并与英雄限定保留、`GroupsForHero` 英雄过滤与名称归一化、en-dash / 负数 / 多区间 roll 渲染与钳制、`MemoryState` roll 存取与清空、`SelectedRevivalAffixId` 与槽位解锁不受影响、BD 导入导出保留档位与 roll 且旧 JSON 默认满值）。全量 **835 项**（Debug / Release 通过），`dotnet build` 0 警告 0 错误。


## 27. 计算页四系抗性行显示上限溢出量（2026-12-28）

- **口径**：溢出量 = `max(0, BaseValue + ValueTotal − Cap)`（`ValueTotal` 为词缀抗性合计，`Cap` 为当前抗性上限 `clamp(60 + 抗性上限合计, 0, 90)`，溢出部分不生效）；仅在严格溢出时显示（界面阈值 `> 1e-6` 避免浮点尾差）。
- **Core**：`ResistanceItemResult` 新增只读计算属性 `OverflowValue`（非位置参数，不改动构造签名）。
- **App（`CalculatorViewModel`）**：四行 `ValueText` 溢出时为 `{Effective}% / {Cap}%（溢出 +{Overflow}%）`，未溢出保持 `{Effective}% / {Cap}%`；溢出时 `ToolTipText` 改为显示未封顶合计 / 当前上限 / 已溢出量说明，明细弹窗 `DetailResultSubText` 同步显示「未封顶合计 X%，已溢出上限 +Y%（溢出部分不生效）」；新增 `_resistanceTipNames` 保存各系提示名称。
- **测试**：`ResistanceCalculatorTests` 新增 3 项（低于/等于上限为 0、默认与提高后上限的溢出及负向词缀抵消、四系独立计算），全量 **857 项**（合并远端 854 项基线后，Debug / Release 通过），全解 Release 编译 0 警告 0 错误。


## 28. 神格形状改为弹窗图形卡片选择（2026-12-28）

- **需求**：神格 tab 选择神格形状时不再使用下拉选项，改为弹框展示实际形状来选择。
- **入口与弹窗（App）**：
  - `DivinitySlatesView.xaml` 右侧「形状」ComboBox 替换为 `OpenShapePickerCommand` 按钮（`DivinityShapePickerButton`），按钮内显示当前形状的旋转图标缩略、`SelectedShape.DisplayText` 与「选择图形 ▾」。
  - 根 Grid 末尾新增覆盖层弹窗（`IsShapePickerOpen`，`Panel.ZIndex=20`，避免被操作弹窗/词条弹窗遮挡），标题为「选择神格形状 · {大类}」，副标题含当前子类型与候选数；`WrapPanel` 排布 200×196 形状卡片（`DivShapeCardButtonStyle`，鼠标悬停金边、`IsSelected` 时亮金边高亮并显示「当前」徽标），右上角「关闭」按钮。
  - 每张卡片内容：① `104×104` Canvas 上的格子轮廓示意图（`DivinityShapePreviewTileViewModel`：`Left/Top/Size/Fill/Stroke/DashArray`，通过 `ItemsControl.ItemContainerStyle` 给 `ContentPresenter` 设 `Canvas.Left/Top`，避免默认容器包裹导致定位失效；色块填充取边框色 62% 与深色混合提亮）；② 固定 38×38 容器内的旋转石板图标（`Width=28 Height=38`，旋转后不压文字）；③ 格数与旋转角度、包围盒范围文本。**点击卡片立即执行 `SelectedShape = card.Option`、关闭弹窗并刷新右侧详情与棋盘预览**（沿用本应用词缀候选单击即选惯例）。
- **示意图细节（Core 几何未改）**：`DivinityShapeOptionCardViewModel` 按 `shape.Cells` 包围盒（`RowCount × ColumnCount`）居中排布方块，步长 `min(28, 100/maxSide)` 使 1 格、6 格直线到 8 格异形比例一致；审判（`IsJudgmentShape`）额外把第 4 个未占用的 `JudgmentMarkedCells` 相对位置画成紫色虚线空框（3 实格 + 1 虚格），直观看出「四选三缺哪一角」。非传奇图标按 `_r` 前缀匹配基础 `DivinitySlateBaseShape.Icon`（或 `type.Icon`），传奇/冥王用各自石板图标。
- **交互守卫**：弹窗打开时 `BeginSlateDrag` 返回 false；`ClearBoard` 同时关闭形状弹窗；`ShapeOptions` 与 `SelectedShape` 保留（级联重建、默认审判「缺左下」、详情与放置逻辑不变）。单测仍 857 项（改动均在 App 层），已通过 STA 临时宿主渲染冒烟与截图核验。


## 29. 未生效词条修复：核心技能槽位、辅助增伤、诅咒承伤、投射物与配置持久化（2026-12-28）

依据桌面报告《法系纠缠（T2）-未生效词条检查报告.md》对模板「法系纠缠（T2）」（神谕者·希雅众神之伟智、主技能五彩魔矢、第 5 槽胆怯、4 光环挂节流+光环增幅，修复前 DPS `378,571.03`）逐项修复，口径均经用户确认：

- **核心技能槽位判定（`SkillLevelResolver.Matches/Resolve`）**：新增可选参数 `bool isCoreSkill = false`；「核心」= `isCoreSkill && skill.Kind == SkillKind.Active`（官方 Wiki《技能栏位》：第 1 个技能栏装备的主技能为核心技能），不再使用魔灵「基础技能/强化技能/终极技能」标签。调用点按主动第 1 栏（`SelectedSkillRowIndex == 0` / `row == 0`）传入：`CalculatorComputation`、`BuildAffixList.BuildSkillGroups`、`CalculatorViewModel` 技能选项。
- **辅助增伤与投射物数量（`SupportDamageResolver.cs`，新增）**：作用域隔离——只解析**当前选中主技能**挂载的辅助（等级经 `SkillLevelResolver.Resolve` 得有效等级，含 `+4 辅助技能等级` 等），`TextAt(effectiveLevel)` 读取数值；不写入全局 `BuildAffixList`，避免污染其他技能行或被光环效果二次放大。
  - 跳过空行/冒号结尾/`无法辅助`/`该技能只能`/`被辅助技能以`（形态说明）/`失去该` 行；条件行含「对被诅咒」需 `hasCurseSource`、含「近处」需 `isNearEnemy`。
  - `被辅助技能 … % 伤害`（标签如法术/投射物等）经 `ExtraDamageLabelApplies` 判定适用元素，排除暴击伤害/双倍伤害/召唤物/魔灵/持续/受到；`ExtraKeywordMatcher.IsExtra` 分额外（各辅助独立 `Π(1+v/100)` 乘区，按 5 元素数组 `ElementExtraFactors` 传给 DpsCalculator 与 `extra.Factors` 相乘）与普通（累加 `ElementNormalPercents` 并入普通增伤乘区）。
  - `被辅助技能 +N 投射物数量`（排除穿透/分裂/上限/固定/不受）汇总为 `ProjectileCountBonus` 与贡献，由 `AffixStatCalculator.Calculate(supportProjectileCountBonus, supportProjectileContributions)` 并入 `ProjectileCount` 行统一受上限/固定/不受加成约束（不影响枪3弹匣与光环放大）。**投射物数量行显示值 = 实际投射物总数**（技能描述基础发射数 + 技能自身无条件「该技能 +N 投射物数量」+ 辅助技能「被辅助技能 +N 投射物数量」+ 通用词缀，按上限封顶），不再扣减技能基础数量；`CalculatorComputation` 的 `actualProjectiles` 取该行 `ActualValue`（回退时直接用 `ResultValue`）。
- **光环辅助效果（`SupportDamageResolver.ResolveAuraSupportEffect`）**：仅对被动光环槽位，汇总该槽辅助文本中 `被辅助技能 …% 光环效果`（含 Lv.21+ 无加号写法），含「额外」二字乘入 `ExtraFactor`，否则累加 `NormalPercent`；`BuildAffixList.BuildSkillGroups` 对该光环以 `(100+通用普通+专属普通+supportNormal)×通用额外×supportExtra` 计算实际光环效果并缩放本行效果文本，副标题追加「含光环辅助效果」。光环辅助自身不会作为独立分组出现在词缀列表。
- **诅咒判定、诅咒技能入列表与承伤（`CurseDamageResolver.cs`，新增）**：
  - 「敌人已被诅咒」`ResolveHasCurseSource(list, hasActiveCurseSkill)`：① 主动 5 栏装配带「诅咒」标签技能（`CalculatorViewModel.HasActiveCurseSkillInRows()` → `CalculatorComputationInput.HasActiveCurseSkill`）；或 ② 词缀列表存在 `SourceBadge == "诅咒"` 分组（诅咒技能效果行已入列表）或文本匹配「施加…诅咒 / 触发…诅咒」（排除「对被诅咒」「受到诅咒」「无法/免疫/抵抗」）。
  - `BuildAffixList.BuildSkillGroups` 改为 3 个 pass：0 激发主动（徽标「激发」）、1 光环被动（徽标「光环」）、2 诅咒主动（徽标「诅咒」，主题色 `CurseAccentHex = #C478F2`），等级同样走 `SkillLevelResolver`（诅咒技能不享受光环效果放大）。非激发非诅咒主动技能仍不列入。
  - `CurseDamageResolver.ResolveCurseTaken`：仅在 `hasCurseSource` 时解析诅咒分组内 `被诅咒的敌人/目标…额外 ±X%…`（如胆怯）作为**独立承伤乘区** `Π(1+v/100)`（贡献 `CustomLabel="诅咒承伤"`，进 DpsCalculator 穿透/承伤来源列表与 `takenFactor` 相乘；不做持续时间/冷却覆盖率折减）。幽怨等「对被诅咒…额外伤害」辅助与词缀在同一 `hasCurseSource` 下生效。
- **普通标签增伤与投射物暴击作用域（`AffixStatCalculator` / `DpsCalculator`）**：
  - `CollectTaggedNormalDamageContributions` 补充非额外 `% …伤害` 中标签与 `selectedSkill.HasTag(tag)` 匹配的普通伤害（如 `投射物伤害`），排除 9 个基础标签（`NonTaggedNormalDamageLabels`）及持续/召唤/受到/暴击等；门控「近处」/「对被诅咒」/转化/穿透；计入 `genericPct`。
  - 暴击四函数新增 `Skill? selectedSkill = null`：仅当 `IsProjectileSkillOfKind(selectedSkill, isAttack)`（带「投射物」标签且攻击/法术类型匹配）时把 `投射物暴击值`/`投射物暴击伤害` 分别并入法术或攻击暴击行，避免两行同时虚增。
- **近处作战开关（配置项）**：`BuildState.IsNearEnemyCombat`（默认 `true`）→ `ConfigViewModel` 与 `ConfigView.xaml`「近处作战」CheckBox（位于「停止移动」下方）；传入 `CalculatorComputationInput.IsNearEnemyCombat` → 控制天赋「对近处的敌人 +60% 投射物伤害」等近处词缀与辅助。
- **投射物速度 / 穿透 / 弹射面板行与狂风转换**：
  - `CalcAffixStatRow` 末尾新增 `ProjectileSpeed`、`ProjectilePenetration`、`ProjectileBounce`（「其他」分组投射物数量之后，`LinkedStat` / `LinkedCalcRowMap` / `DetailStatKind` 已同步，全量测试用非 Special 行动态计数）；`MatcherRegexFor` 补三行正则。
  - 投射物速度行 `ResultValue` = 净增益 `(100+普通合计)×额外乘区 − 100`；穿透/弹射为 Flat 次数展示行，**不折算单体多次命中 DPS**。
  - **狂风**（神射手核心天赋，`CalculatorComputation.ResolveGaleExtraFactor`）：投射物技能时汇总 `对投射物速度加成的 60%` 比例 `ratio`，以 **`AffixStatCalculator.CalculateGaleProjectileSpeedPercent` 解析的角色本身普通投射物速度百分点**（含装备 / 天赋 / 追忆 / 契灵与光环提供的速度，如「精准投射」+11.25%；**排除「额外投射物速度」与挂载辅助技能带来的投射物速度**，并按 `StackScale × Mult` 计入天赋点数）× `ratio/100` 作为投射物额外伤害（`1 + extraPercent/100`，贡献 `CustomLabel = "狂风（角色速度×N%）"`）乘入各元素额外乘区；非投射物技能不生效。面板「投射物速度」行仍展示含额外乘区的净增益，但不作为狂风输入。
- **配置随 BD JSON 导入导出（`BuildDataTransfer`）**：`BuildDataSnapshot` 根级新增可空 `ConfigurationSnapshot? Configuration`（16 个可空字段 `bool?/int?/double?`，含近处作战、三祝福开关、聚能/灵动/坚韧层数、神赐开关与消耗层数、伤害幸运/特别幸运、冰结/麻痹开关与摘要等；不含已在 `CharacterSnapshot` 的停止移动/偏斜等）。`Capture` 填充；`Import` 在第 6 步 `Notify*Changed()` 之前调 `ApplyConfigurationSnapshot` 逐字段 `HasValue` 恢复（旧 JSON `Configuration` 为 null 时不改现有配置，也不会被后续 `RefreshCaps` 覆盖）。`ConfigViewModel.OnStateChanged` 的 `ConfigurationPropertyName` 分支末尾调用 `FormatInputTexts()` 并通知所有配置显示属性（含 `IsNearEnemyCombat`），且构造函数仅在 `DivineGiftConsumedFocusStacks <= 0` 时置为满层并开启自动，否则保留导入的非满层值。
- **本次暂缓（未建模）**：奇幻莫测/法术纠缠的完整形态与多目标吸附模拟（辅助词面无条件额外伤害已计入；纠缠数量上限/激活纠缠与「每有 1 个激活纠缠」放大已建模，见第 34 节）、迅法幻身残影爆炸、蓝耗与魔力封印模型（因此节流魔力封印补偿与独辟蹊径魔力倍率仍只展示/不计 DPS；独辟蹊径 `+4 辅助技能等级` 已通过有效等级生效）、穿透/弹射对单体 DPS 的多次命中折算。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AffixScopeFixTests.cs`（14 个 `[Fact]`：核心仅第 1 栏、投射物普通伤害与 3/3 放大及非投射物不吃、近处开关、投射物暴击作用域、辅助随等级与 +4 辅助等级提升、散射投射物数量与封顶、幽怨诅咒门控、光环增幅只放大本行光环、诅咒来源判定、胆怯入列表与承伤、速度/穿透/弹射汇总、狂风转换、配置 JSON 往返与旧 JSON 保留、真实模板 `计算模板/法系纠缠（T2）.json` 回归）；`SkillLevelBonusTests` 核心槽断言更新；`BuildAffixListTests` 非激发改非激发非诅咒、光环辅助断言更新为放大后 `+38.5%`。全量 **894 项**（Debug / Release 全部通过）。


## 30. 主属性转额外伤害、聚能满层计算与宠物/神格/棱镜快照（2026-12-28）

用户在「法系纠缠（T2）」复核后拍板的 8 条口径中，2/3/4/5 为确认现状（魔力封印补偿只显示、异常伤害不计击中 DPS、穿透/弹射只显示、烈焰充能火额外伤害不加纯物理五彩魔矢 DPS），其余落实如下：

- **主属性点转额外伤害（`DpsCalculator.Calculate`）**：读取 `stats` 中 `Strength / Intelligence / Dexterity` 三行 `ResultValue`（基础属性输入 + 词缀合计后的最终属性值），只累加所选技能标签含 `力量` / `敏捷` / `智慧` 的属性点，按每点 `GameConstants.DamageBonusPerAttributePoint`（0.5%）计算额外伤害乘区 `attributeExtraFactor = 1 + 0.005 × 主属性点合计`，独立乘入各元素 `extraFactor`，并加入元素 `ExtraContributions` 与「主属性点转化」合成贡献（`Kind=Extra, CustomLabel="主属性额外"`），`FormulaHint` 同步说明。此前主 DPS 漏乘属性乘区（仅旧 `DamageCalculator` 与 `BurstSkillCalculator` 有），修复后属性词缀真正提升主技能 DPS（法系纠缠（T2） 默认配置 DPS 由约 `5414.76 万` 升至约 `1.62 亿`）。
- **聚能祝福默认按最大层数（`CalculatorComputation.Compute` / `ComputeCaps` / `ConfigViewModel`）**：`Compute` 先算 `rawCaps = ComputeCaps(list)` 与 `effectiveCaps = AdjustBlessingCaps(rawCaps, input.HeroTraits)`，勾选聚能时以 `blessings with { FocusStacks = max(0, effectiveCaps.Focus) }` 覆盖快照层数，并统一传给 `HeroTraitEffectBuilder.Build(snapshot, rawCaps, blessings)`、基础点伤、抗性、护盾、生存、附加行、`DpsCalculator` 等全部下游（局部变量 `blessings` 替换原 `input.Blessings`）。`ConfigViewModel._focusAuto` 初始默认 `true`。`CapAffixPattern` 支持 `+N 所有/全部祝福层数上限`（三种祝福同时加）。
- **宠物（契灵）词条去重与升阶替换（`BuildPactSpiritGroups` / `PactSpiritSlot.AscensionRank`）**：删除无数值的类别摘要 `Overview` 行；外环节点与 `EnhancementModifiers`（进攻强化）为同一效果不再重复计入；`AscensionRank`（`int`，0~3，默认 3 满阶）控制升阶奖励——`rank>=1` 用 `AscensionRewards[0]` 替换基础外环文本（如 `+5%`→`+7%`，`rank=0` 用 `OuterNode` 基础版），`rank>=2` 追加 `AscensionRewards[1]`，`rank>=3` 追加 `AscensionRewards[2]`。内环 6 / 中环 3 未被命运替换节点与已安装命运（`SourceTab=契灵` / `宿命`）照旧进入 `BuildAffixList` 并参与计算。`AffixStatCalculator.MaterializeSegments` 增加 `!line.IncludeInCalculation` 过滤，与专项计算器一致。
- **BD JSON 补齐神格棋盘、契灵/宿命、异度棱镜导入导出（`BuildDataTransfer`）**：此前快照只导出装备/技能/天赋板/配置，导致导入后神格石板丢失（例如石板上的聚能祝福层数上限只剩天赋板 1 条）、契灵与棱镜丢失。现新增 3 个可空根字段（`null` = 旧模板或缺字段，不改动现有对应数据；非 `null` 含空列表 = 清空后恢复）：
  - `List<DivinityPlacedSlateSnapshot>? DivinitySlates`：石板类型/名称/图标、`ShapeId/ShapeName/ShapeCells`（`DivinitySlateShape` 公开构造支持旋转形状完整还原，优先 `DivinitySlateDatabase.FindShape`）、锚点、EffectLines/Cap/CategoryId 与全部 `Selections`（`DivinityAffixReference` 构造器改为 `internal`，按存档字段原样重建）。Import 经 `Board.TryPlace` 放置后用旧→新 `InstanceId` 映射 `SetSelection` 恢复，避免新实例序号变化丢选择。
  - `List<PactSpiritSlotSnapshot>? PactSpirits`：槽位号、`PactSpiritId`、`AscensionRank`、未定宿命、节点命运（`NodeIndex + DestinyId`）与扩展槽位命运（0 基 `ExtraIndex + DestinyId`）。恢复顺序：`Clear()` → `SetBattle` → `InstallUndeterminedFate`（先建 5 扩展槽）→ `InstallNodeDestiny` → `InstallExtraDestiny`。
  - `List<PrismInstanceSnapshot>? Prisms`：`IsInverse / DefinitionId / IsInstalled / BoardSlotNumber / NodeId / Column / Row / AffixIds`；恢复在天赋导入之后，先 `Remove` 清旧实例再 `Select`、按 `(PrismAffixSlot)i` 写校准词缀、`Install` 回原位，失败记 warning。三类均补发对应 `Notify*Changed()`。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AttributeAndLoadoutFixTests.cs`（11 个 `[Fact]`：主属性额外倍率与非主属性排除、魔力封印/异常伤害不计 DPS、穿透弹射只显示、火额外对纯物理与火法术差异验证、聚能默认满层与 3 条上限 = 7、所有祝福上限、辅助 5 乘区精确 2.623725 与诅咒门控及 +2 投射物、宠物去重/升阶档位/DPS 增益、宠物与三类宿命 JSON 往返保 DPS、3 块石板聚能上限往返保持 7 及棱镜往返）；`ConfigurationTabTests` 聚能预期更新为满 4 层 20%。全量 **894 项**（Debug / Release 全部通过）。


## 31. 词缀列表补全神格/契灵与导出全部生效词条 Excel（2026-12-28）

- **词缀列表补全神格 / 契灵**：
  - `BuildAffixListBuilder.BuildDivinityGroups` / `BuildPactSpiritGroups` 不再因已放置石板未选词条（`lines.Count == 0`）或契灵无词条而跳过该分组；空组补 `IsEmpty=true` 占位行（`未选择`），副标题展示「已生效 N 条」，保证计算页右侧词缀列表始终能看到神格、契灵页签及对应石板/契灵卡片。
  - `DivinitySlatesViewModel` 新增 `ReloadFromState()`：按 `Board.Placements` 与 `_state.DivinitySlates.GetSelections` 重建私有 `_affixSelections` 缓存（经 `ChoiceFromReference` 支持普通/核心/额外天赋、冥王词缀、复制方向），关闭残留弹窗并刷新棋盘。`BuildAffixResolution()` 只把 VM 已管理的石板缓存写回 state，避免未在神格页编辑过的石板（如刚导入恢复的）被空缓存覆盖为 `null`。
  - `PactSpiritViewModel` 新增 `ReloadFromState()`（复用 `RefreshAfterLoadoutChanged`）；`MainViewModel.ImportSnapshot` 在 `finally` 中补调神格、契灵两个 VM 的 `ReloadFromState()`（二者均不订阅 `_state.PropertyChanged`），保证导入 BD JSON 后神格、契灵页面与词缀列表同步刷新。
- **导出所有生效词条为 Excel（计算页右侧词缀列表右上角「导出 Excel」按钮，`ExportEffectiveAffixesCommand`）**：
  - 弹出 `SaveFileDialog`（默认桌面，文件名 `生效词条_yyyyMMdd_HHmmss.xlsx`），调用 `EffectiveAffixExporter.WriteToFile(_state, path, SelectedSkillMode.DisplayName)`，完成后弹窗提示全部/选择/默认词条数量与保存路径。
  - 工作簿共 4 张表：`全部词条`、`选择的词条`、`默认词条`（11 列：序号、词条类别、来源页签、来源标签、物品 / 来源、位置说明、词缀槽位、档位 / 等级、词条名称、词条内容、通用词缀解析），以及 `配置与技能选择`（导出时间、英雄/等级/三围基础输入、主技能与输出模式、石板/契灵/棱镜概况、祝福与怪物配置、主动/被动技能栏与辅助槽搭配等）。
  - 词条口径：跳过 `IsEmpty` 与空白文本并按键去重。默认词条 = 装备固有/基础/传奇固定词缀、追忆固有词缀、英雄基础特性、传奇石板自带效果（`石板效果`）、契灵契约盘默认节点与升阶奖励、棱镜基础效果；选择词条 = 天赋加点与核心天赋、装备前缀/后缀、追忆基础与随机词缀、已点亮特性、激发/光环/诅咒技能效果、主技能与辅助技能效果、神格所选/复制词缀、已安装宿命、棱镜校准词缀。辅助技能效果只作用于当前主技能、不在全局 `BuildAffixList` 中，导出时额外按当前主技能行解析实际等级后追加主技能自身（含「该技能」行）与 5 个辅助槽效果。
  - **零依赖 `.xlsx` 写入（`Core/Export/SimpleXlsxWriter.cs`）**：不引第三方 NuGet，直接用 `ZipArchive` 写 OpenXML 包部件（`[Content_Types].xml`、rels、`docProps`、`xl/workbook.xml`、`xl/_rels/workbook.xml.rels`、`xl/styles.xml`、`xl/worksheets/sheetN.xml`）。单元格统一用 `t="inlineStr"` 内联字符串，支持 XML 转义、控制字符剔除与超长截断、工作表名清洗去重、表头加粗浅蓝底与自动筛选、首行冻结、正文自动换行细边框与自适应列宽。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/EffectiveAffixExportTests.cs`（3 个 `[Fact]` + 1 个 `[Theory]` 2 组数据，共 5 个测试用例：未选词条石板仍显示神格组、默认/选择词条分类口径、含神格/契灵/宿命/技能词条导出工作簿且 Zip 部件均可 XML 解析、内联字符串特殊字符往返与控制字符清洗）。全量 **894 项**（Debug / Release 全部通过）。


## 32. 导出全部词条（含不生效词条）与生效状态标注（2026-12-28）

- 用户调整导出需求：「导出所有词条；不生效的也要导出」。`EffectiveAffixExporter` 在原先 `BuildAffixList` 非空词条基础上，补充导出本次模拟中已配置但未生效、先前被过滤掉的词条，并用「生效状态」（`生效` / `不生效`）与「生效说明 / 不生效原因」两列标明，可在 Excel 按状态筛选。
- **主表列扩展为 13 列**：`序号、词条类别、生效状态、来源页签、来源标签、物品 / 来源、位置说明、词缀槽位、档位 / 等级、词条名称、词条内容、通用词缀解析、生效说明 / 不生效原因`。工作表仍保持 4 张：`全部词条`、`选择的词条`、`默认词条`（均含生效与不生效行）、`配置与技能选择`（补充全部/生效/不生效/选择/默认五类词条统计）。
- **补充的不生效词条来源（仅本次模拟已配置范围，不导出全游戏未选词缀库）**：
  - 英雄特性：`HeroTraits.Hero.Traits` 中未激活分支，原因取 `HeroTraitSelection.GetState`（互斥未选中/未点亮、角色等级不足、前置未点亮、特性点不足、未携带对应追忆）。
  - 天赋：已选天赋板（`Talents.GetSlot(1..4)` 非空）中 `PointsOf == 0` 的节点（`0/上限 点`）与未选中核心天赋。
  - 神格：复制结算 `Manual/Copied` 中 `!effect.IsEffective`（超神格生效上限等，`effect.IneffectiveReason` 原样写入）；石板复制方向选择作为「复制方向」行导出并注明非属性加成；旧版独立冥王神格实例 `state.Divinities.Installed` 的非空孔位词缀（未接入石板棋盘词缀池）。
  - 契灵：被命运替换的原内/中环节点（原因注明替换它的命运名）；未达到升阶档位未解锁的升阶奖励；`rank >= 1` 时被一阶升阶奖励替换的基础外环节点（升阶替换不重复叠加）。这三类归「默认词条」。
  - 宿命：`InstalledDestinies` 中 `!installed.IsActive` 的命运（双生天命只装 1 个时，原因注明需 2 个同名与当前已装数量）。
  - 异度棱镜 / 逆像：已 `Select` 但 `!IsInstalled` 的棱镜，其 `FullBaseEffectText` 基础效果与全部已校准词缀（分别归默认/选择）。
  - 技能与辅助：当前计算主技能自身全部效果行与其 5 个辅助标 `生效`；其他主动/被动栏中未进 `BuildAffixList` 的非激发/非光环/非诅咒技能自身效果标 `不生效`（原因：非当前主技能 / 非光环被动）；所有非主技能行挂载的辅助槽效果也全部导出并标 `不生效`（辅助只作用于所属技能，不对当前主技能生效）。
- **交互与统计**：`EffectiveAffixExportSummary` 扩展 `EffectiveCount` / `IneffectiveCount`（带默认值兼容旧构造）；`CalculatorViewModel` 默认文件名改为 `全部词条_yyyyMMdd_HHmmss.xlsx`，完成弹窗展示总数、生效/不生效数与选择/默认数；按钮 ToolTip 同步说明含不生效词条。
- **测试**：`EffectiveAffixExportTests` 新增 `ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns`（覆盖未点亮特性、0 点天赋与未选核心、被替换契灵节点、未解锁升阶奖励、未激活双生命运、未安装棱镜基础与校准、非主技能及其辅助不生效、选择/默认表均含不生效行、统计自洽）。全量 **894 项**（Debug / Release 全部通过）。


## 33. 计算页法术伤害 / 攻击伤害等非额外伤害合并进「伤害加成」（2026-12-28）

- 用户要求：「计算页中，法术伤害，攻击伤害这类非额外伤害统一合并到伤害加成中」。
- **UI 展示调整（`CalculatorViewModel` / `CalculatorView.xaml`）**：「击中」分组不再单独显示「法术伤害」「攻击伤害」两行（移除 `_spellDamageStat` / `_attackDamageStat` 字段及 `DetailStatKind.SpellDamage` / `AttackDamage` 与 `LinkedCalcRowMap` 映射），只保留一个「伤害加成」行。不再单独出现这两行；2027-01-01 已删除「显示无关属性」开关，攻击 / 法术的暴击与攻速行、凋零 / 点燃 / 创伤伤害行全部默认显示，`SkillSelectionHint` 提示文案同步更新。
- **合并行口径（Core 纯函数 `AffixStatCalculator.BuildMergedNormalDamageBonusRow`）**：
  - `伤害加成 = 通用「伤害」非额外%（原 DamageBonus 行） + 法术伤害非额外%（SpellDamage 的 Percent 贡献 / FlatTotal） + 攻击伤害非额外%（AttackDamage 的 Percent 贡献 / FlatTotal） + 匹配当前所选技能标签的普通伤害非额外%（`CollectTaggedNormalDamageContributions`，如投射物伤害 / 近战伤害）`，全部百分点直接相加，并按贡献键去重。
  - 不含带「额外」的伤害词缀（仍归「额外伤害加成」行）；元素专项普通增伤（如火焰/冰冷/物理伤害加成）与 DpsCalculator 一致仍在基础点伤加成后点伤中结算，不并入本行。未选主技能时仍合并通用 + 法术 + 攻击普通伤害，仅不含技能标签专属普通增伤。
  - 点击「伤害加成」行的明细弹窗复用该合并 `StatAffixResult`（4 卡：基础 0% / 词缀条数 / 普通增伤合计 / 总伤害加成，来源列表只列 Percent 贡献来源，不写额外公式），行 Tooltip 注明合并口径与当前合计值。
- **DPS 计算不变**：`CalcAffixStatRow.DamageBonus`、`SpellDamage`、`AttackDamage` 原始行语义及 `DpsCalculator` 普通增伤公式均未修改，秒伤数值不受本次展示合并影响。
- **测试**：新增 `MergedDamageBonusTests.cs` 2 个 `[Fact]`（合并通用+法术+攻击+匹配投射物标签普通增伤且排除额外与元素专项/未匹配标签、原始行口径不变；未选技能时合并通用+法术+攻击普通增伤）。全量 **894 项**（Debug / Release 全部通过）。


## 34. 额外伤害加成并入辅助词条与纠缠数量建模（2026-12-28）

- 用户反馈：「额外伤害加成没有计算辅助技能，如法术集中，散射，纠缠词条和纠缠数量」。此前辅助额外伤害只在 DPS 中叠乘（`SupportDamageResolver.ElementExtraFactors`），未显示到计算页「额外伤害加成」行；「纠缠聚势」等按激活纠缠加成的词条只按 1 个计，纠缠数量上限也未建模。
- **辅助额外词条并入「额外伤害加成」行（仅展示，不影响 DPS）**：
  - `AffixStatCalculator.Calculate` 末尾新增可选参数 `SupportDamageResult? supportDamage = null`；`CalculatorComputation.Compute` 把已按实际等级解析的 `supportDamage` 传入。
  - 私有 `MergeSupportExtraDamage` 把 `ElementExtraContributions` 中所有 `Extra` 贡献按 `(ItemTitle, Text, TotalValue)` 去重后并入 `synthetic[CalcAffixStatRow.ExtraDamageBonus]`（作为 `additional` 传入 `CalcExtraDamageBonusRow` 参与 `ProductFactor` 叠乘）；行 `FormulaHint` 在有辅助贡献时追加辅助说明，明细来源 `ItemTitle` 为 `辅助 · 法术集中` / `辅助 · 散射` / `辅助 · 法术纠缠` 等。
  - **不会重复计入 DPS**：`DpsCalculator` 不读取 `ExtraDamageBonus` 行（额外乘区来自 `ComputeExtraDamageByElement` + `supportDamage.ElementExtraFactors`）。行标签适用性沿用 `SupportDamageResolver` 中的 `ExtraDamageLabelApplies`（按当前主技能过滤，如法术集中的「法术伤害」不对纯攻击技能计入）。
- **纠缠数量模型（`TangleResolver` + `TangleSnapshot`，Core/Calculation/TangleResolver.cs）**：
  - 官方规则：纠缠基础数量上限为 2、最大数量上限为 4；基础对单附着 1 个，「你可以对敌人附着 N 个额外纠缠」增加对单可附着数，未吸附到敌人的纠缠视为未激活。按满纠缠（已创建至可附着上限）模拟。
  - 公式（**已被第 44 节 2026-12-29 用户新口径取代**）：~~`激活纠缠数 ActiveCount = min(Cap, 对单可附着数)`~~ → 现行口径为 `对单可附着数 = 1 + Σ额外附着`，`激活纠缠数 ActiveCount = 对单可附着数`（`Cap = clamp(2 + CapBonus, 0, 4)` 仅作展示，不影响伤害）。
  - 排除「召唤物/魔灵」归属与「每拥有 / 每有 / 等同于」条件分句（避免把「每拥有 +1 哨卫数量上限，+1 纠缠数量上限」误作固定 +1；哨卫转换按词缀中实际「+N 哨卫数量上限」净增量 × 转换倍率另算）；词缀 `TierBadge` 形如 `N/M 点` 时按投入点数放大。
  - 计算页「其他」分组新增「纠缠数量」行（`CalcAffixStatRow.TangleCount` 枚举末尾、`DetailStatKind.TangleCount`、`LinkedCalcRowMap` 同步），行值显示 `ActiveCount`；4 卡内容按第 44 节新口径展示（基础怪物附身 1、额外附着合计、怪物可附身数量、激活纠缠数量，数量上限仅参考）。
- **「每有 1 个激活纠缠，…」按激活纠缠数放大**：
  - `MaterializeSegments` 中对 `TangleResolver.IsPerActiveTangleSegment(segment)` 的分段乘上 `StackScale = ActiveCount`（`ActiveCount <= 0` 跳过），与祝福 `StackScale` 同链路；因此装备/天赋词缀（如恶意缠绵「每有 1 个激活纠缠，+(150-180) 法术暴击值，暴击时额外 +(18-23)% 伤害」）在「额外伤害加成」「法术暴击率」以及 DPS 的 `ComputeExtraDamageByElement` 与暴击期望中同步按激活纠缠数放大（同来源数值先相加为一个乘区，与祝福层数放大口径一致）。
  - `SupportDamageResolver.Resolve` 新增可选参数 `int activeTangleCount = 1`（默认 1 保持旧调用行为）：含「每有 1 个激活纠缠」的辅助行数值乘 `activeTangleCount` 后作为一个独立乘区计入（纠缠聚势不再只算 1 层），贡献 `TierBadge` 显示 `Lv.X · N 个纠缠`。`CalculatorComputation` 传入 `tangle.ActiveCount`，保证 DPS 与「额外伤害加成」行数值一致。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SupportTangleExtraDamageTests.cs` 3 个 `[Fact]`（法术集中/散射/法术纠缠/多重纠缠并入额外伤害加成行 124.25% 且 DPS 仍为 ×2.2425 不重复计算；纠缠上限封顶 4、额外附着与激活数计算、每激活纠缠词缀暴击值与额外伤害同步放大、哨卫转换不误判；纠缠聚势按 3 个激活纠缠放大为 30% 且同时进 DPS 辅助贡献与额外伤害加成行）。全量 **894 项**（Debug / Release 全部通过）。


## 35. 神格页「已装备词条 · 展开明细」卡片内直接编辑神格（2026-12-28）

- 用户要求：「神格tab调整，可以在展开的神格词条明细里对神格进行编辑」。
- 在神格页左侧「已装备词条」点击「展开明细 ▾」后，展开面板顶部显示 `AffixSummaryHintText` 操作提示；每块石板卡片（`DivAffixSummaryGroupTemplate`）右上角新增「编辑词条 ▾ / 收起编辑 ▴」与「移除」按钮，卡片下方在绑定 `IsEditorOpen` 的内联编辑区中直接编辑，无需回到棋盘找石板点击弹窗。
- **内联编辑能力（与原棋盘点击弹窗能力对齐并增强）**：
  - 槽位芯片横排切换（显示槽位 Label 与当前已选摘要，高亮当前槽位），切换后下方候选列表即时刷新；当前槽位支持搜索过滤（`SearchText` 只在本分组 VM 内重算 `Candidates`，不触发 `RefreshAffixSummary`，输入框不丢焦点）与「清空槽位」（只清当前槽位并同步 `_state.DivinitySlates.SetSelection`）。
  - 候选列表点击词条按钮即安装到当前槽位（复用与弹窗一致的候选源 `BuildCandidatesForRule`：普通/核心/冥王天赋、复制方向规则，按主技能/规则过滤与搜索；安装前同样做 `CountChoice` + `Cap` 神格生效上限校验，超限时在卡片 `Message` 红字提示且不写入）。安装后通过 `RefreshBoardCells` 同步刷新上方只读词条明细（含复制与上限状态）与棋盘，并向 `BuildState.DivinitySlates` 即时持久化与触发 `NotifyDivinitySlatesChanged()`（计算页与秒伤同步刷新）。
  - 内联编辑区内保留「大窗口编辑」按钮（复用抽取出的 `OpenAffixEditorForPlacement` 打开原 1020px 侧边槽位大弹窗），方便习惯大窗口搜索的用户。
  - 审判石板卡片下方直接显示「缺左上 / 缺右上 / 缺左下 / 缺右下」按钮（`BuildJudgmentOptionsForPlacement` + `SetSummaryJudgmentMissingIndex`），点击即调整审判缺口位置。
  - 没有可编辑槽位的纯效果石板隐藏「编辑词条」按钮，但仍可直接「移除」。
- **状态保留（`DivinityEquippedSlateGroupViewModel` 改为 `ObservableObject`）**：`DivinityEquippedSlateGroupViewModel` 持有 `PlacementId`、`Slots`、`ActiveSlot`、`IsEditorOpen`、`SearchText`、`Candidates`、`Message`、`JudgmentOptions` 与命令回调；`RefreshAffixSummary()` 重建分组 VM 前按 `PlacementId` 快照旧卡片的 `IsEditorOpen / ActiveSlot.Index / SearchText / Message`，重建后恢复，保证安装/清空词条后内联编辑器不收起、搜索词不丢。`ReloadFromState()` 清空 `_affixSummaryGroups` 旧状态后重建。
- 验证：App 编译 0 警告 0 错误；临时驱动脚本（`tools/.cache/`，未入库）实测非传奇石板放置 → 展开明细卡片内联编辑器 → 安装候选（state 同步且编辑器保持展开）→ 搜索过滤不重建卡片 VM → 清空指定槽位不影响其他槽位且同步 state → 移除石板清理棋盘与 state，全部通过；Core 全量 **894 项**测试不受影响。


## 36. 修复展开神格词条明细时 XamlParseException 崩溃（2026-12-28）

- 现象：导入模板后切换到神格页（或展开明细渲染卡片时）程序直接崩溃退出。Windows 事件日志 `.NET Runtime` 捕获到未处理异常 `System.Windows.Markup.XamlParseException`：`无法找到名为“DivSummarySlotChipStyle”的资源`。
- 根因：WPF `StaticResource` 在模板实例化时按资源字典声明顺序查找本层资源（只找声明在它之前的本地 key）。第 35 节把 `DivSummarySlotChipStyle`（以及 `DivAffixPickButtonStyle`、`DivJudgmentOptionButtonStyle`）放在 `DivAffixSummaryGroupTemplate` **之后**，编译 BAML 不报错，运行到 Measure/Arrange 展开 DataTemplate 时才抛异常。
- 修复：将 `DivAffixPickItemStyle`、`DivAffixPickButtonStyle`、`DivSlotListItemStyle`、`DivSummarySlotChipStyle`、`DivJudgmentOptionButtonStyle` 五个本地样式统一前移到 `DivAffixSummaryGroupTemplate` 之前（`InputBoxStyle`、`Brush.TextMuted` 来自 App 级 `Themes/*.xaml` 合并字典，不受本地顺序限制）。全库扫描其余 DataTemplate 本地引用无同类问题。
- 验证：用真实 WPF `Window` + `DivinitySlatesView` + App 主题合并字典对 `DivAffixSummaryGroupTemplate` 做 `Show()` / `UpdateLayout()` / Dispatcher Render 渲染冒烟（非传奇石板与审判石板均 `IsEditorOpen=true`），确认不再抛异常；全量 **894 项**测试通过，桌面单文件 exe 已更新。


## 37. 神格展开明细「编辑词条」改为弹出词条编辑弹窗（2026-12-28）

- 用户调整：「神格页展开详情的编辑词条功能，要和左侧神格盘中的一样都是弹出框后编辑」。第 35 节的卡片内联编辑器（槽位芯片、搜索框、内嵌候选列表）整体移除。
- 卡片（`DivAffixSummaryGroupTemplate`）右上角保留「编辑词条」按钮（绑定 `EditAffixesCommand`），点击直接调用 `OpenAffixEditorForPlacement(placement)` 打开与左侧棋盘「编辑词条」完全一致的 1020px 词条编辑弹窗（`IsAffixEditorOpen`：左侧槽位列表 + 搜索 + 右侧候选列表，支持清空槽位、点击候选安装、`Cap` 上限校验与实时同步 state / 计算页）。「移除」按钮与审判石板缺口位置按钮保留在卡片上。
- `DivinityEquippedSlateGroupViewModel` 简化为纯展示卡片 VM（`Title/Subtitle/Icon/Lines/EmptyText/CanEditAffixes/EditAffixesCommand/RemovePlacementCommand/JudgmentOptions`），不再持有内联编辑状态；清理不再使用的 `DivSummarySlotChipStyle` 与 `InstallSummaryAffix` / `ClearSummarySlot`；`RefreshAffixSummary()` 无需再保留内联编辑快照。`BuildCandidatesForRule` 继续供弹窗候选列表复用。
- 验证：真实 WPF `Window` 挂载 `DivinitySlatesView`（含 App 主题合并字典）→ `IsAffixSummaryExpanded=true` 渲染卡片 → 执行 `EditAffixesCommand` 断言 `IsAffixEditorOpen=true` 且 `IsActionModalOpen=false` → 在弹窗内执行 `InstallAffixCommand` 安装候选并刷新布局渲染，全部通过；全量 **894 项**测试通过，桌面单文件 exe 已更新。


## 38. 主窗口默认启动最大化（2026-12-28）

- `MainWindow.xaml` 增加 `WindowState="Maximized"`：程序打开即最大化铺满桌面工作区，保留系统标题栏（最小化/最大化/关闭按钮）与任务栏。原 `Width="1340" Height="840"` 作为还原尺寸保留（取消最大化后恢复 1340×840 居中）。


## 39. 词条导出排除未加点天赋与未点亮特性（2026-12-28）

- 用户要求：「导出词缀列表的时候，不需要导出未加点，未点亮的天赋和特性」。
- `EffectiveAffixExporter` 移除 `AppendUnselectedHeroTraits` / `AppendUnselectedTalents`（及 `DescribeTraitState` 辅助方法）调用与实现：不再把 `HeroTraitSelection` 未点亮的互斥/等级不足/追忆未满足等特性分支、已选天赋板中 `PointsOf == 0` 的未加点节点以及未选中的核心天赋作为「不生效」行写入工作簿。
- 天赋板中的已加点节点、核心天赋与已点亮英雄特性仍照常经 `BuildAffixList` 导出；其他不生效词条（契灵被替换节点与未解锁升阶奖励、未激活双生命运、未安装棱镜基础与校准、非主技能与其他技能辅助、神格超上限无效词条与复制方向、旧版独立冥王词缀）继续导出并标 `不生效`。
- 同步更新「配置与技能选择」表统计说明与计算页「导出 Excel」按钮 ToolTip。`EffectiveAffixExportTests.ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns`更新断言：给天赋板 1 个小型节点加点后断言已加点节点在导出中，而 0 点节点、未选核心天赋、未点亮特性分支均不在导出中，其他不生效来源断言保留。全量 **894 项**测试通过。


## 40. 0 号槽 ROLL 值按词缀区间选择并直接作用于显示与计算（2026-12-28）

- **需求**：0 号基础特性追忆槽的数值受「基础特性新增基础特性槽位」复苏词缀 roll 值影响，区间已在词缀文本中（T1 本源/奋进/守己 `(-60–-55)%`，T2 `(-35–-30)%`）；需添加 ROLL 值选项，直接参考装备页词缀编辑功能设计，作用于 0 号槽英雄追忆属性显示与计算。
- **Core**：
  - `MemoryLoadout.RollRangeIndexForBaseTraitSlotAffix` / `RollRangeForBaseTraitSlotAffix` 从 `MemoryRevivalAffixDefinition.Ranges` 解析负数百分比区间（`EquipmentAffixRange`），`BaseTraitSlotRollRangeIndex` / `BaseTraitSlotRollRange` / `BaseTraitSlotRollValue` 暴露当前档位、区间与 roll 值；人造月亮「基础特性新增特殊追忆槽位」为固定 -60%，无区间，不显示 roll 下拉。
  - `ValueScaleForBaseTraitSlotAffix(affix, rollValues)` 按 `MemoryRules.ValueScaleFromRollPercent(roll)`（= `1 + roll/100`）换算数值倍率：T1 -60→×0.40、-55→×0.45；T2 -35→×0.65、-30→×0.70；默认取区间上限满值（与装备页及复苏选择器默认满值一致）。无区间时兼容 legacy 直接启用（T1 0.4 / T2 0.65）。
  - `SetBaseTraitSlotRollValue` 写入对应区间下标的 `RevivalAffixRollValues` 并同步 `BaseTraitMemory.BaseAndRandomValueScale`（保留已装配词条与各自 roll）；`MemoryState.EffectiveAffixValue` / `BaseAffixText` / `EffectiveAffixDisplayText` 与 `MemoryCalculator` / `MemoryAttributeListBuilder` / `BuildAffixListBuilder` 均使用该倍率，故 roll 直接同步 0 号槽显示（含词条行、属性汇总、导出副标题）与计算。
  - `MemoryRules` 新增 `BaseTraitSlotT1DefaultValueScale = 0.45` / `BaseTraitSlotT2DefaultValueScale = 0.70`，原 `BaseTraitSlotT1ValueScale = 0.4` / `T2ValueScale = 0.65` 表示区间下限档。
- **App（参考装备页词缀编辑）**：
  - `CharacterViewModel.BaseTraitSlotRollFields` 复用 `RevivalAffixRollFieldViewModel`（与 `EquipmentAffixRollFieldViewModel` 同构：区间标签 `-60--55%` + `range.RollValues()` 全部整数 roll 下拉 + 默认满值 ToolTip），在「追忆选择」标题行与 0 号槽编辑弹窗内各放一处 `ItemsControl`；`BaseTraitSlotRollHint` 显示区间、当前 roll、实际倍率与减少百分比。
  - 切换 roll 时写入 `SetBaseTraitSlotRollValue` → `NotifyMemoriesChanged()`（触发计算页重算）→ 刷新槽位卡、属性汇总、编辑弹窗与提示；按 `source.Kind:affix.Id:min:max` 缓存字段实例，词缀/区间未变时仅回填下拉值并用 `_suppressBaseTraitSlotRollCallback` 防止回调递归。
- **测试**：`MemoryOptionalSlotsTests` 更新默认满值断言并新增 `BaseTraitSlotRoll_RangeOptionsAndDefaultFollowAffixTier`、`BaseTraitSlotRoll_DirectlyScalesSlot0DisplayAndCalculation`、`BuildDataTransfer_RoundTripsBaseTraitSlotRoll`；`MemoryRollTests` 新增 `TextForScaledValue_ScalesFixedAndRangeValues_LeavesTextOnlyUnchanged`。全量 **899 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。


## 41. 计算明细底部来源列表按同类合并展示并支持点击展开（2026-12-28）

- 用户要求：「计算明细调整，同类词缀合并展示，可点击展开明细；比如说普通增伤合并成一个最终数值作为一行，然后可以点击展开查看」。
- **UI（`CalculatorView.xaml`）**：词缀影响明细弹窗底部原来的平铺来源列表 `DetailContributions` 改为绑定合并分组列表 `DetailContributionGroups`：
  - 每组默认收起为一行汇总卡片：左侧箭头（`▸` / `▾`）+ 类别名（如「普通增伤」「额外乘区」「固定值」「百分比」等）+ 来源条数 +「点击展开明细 / 点击收起明细」提示；右侧带「同类合并」徽标与合并后的最终数值 `SummaryValueText`（与类别同色加粗大字体）。点击整行按钮执行 `ToggleCommand` 原地展开/收起（不重建 VM，滚动位置与展开状态稳定）。
  - 展开后下方显示该类别的具体来源词条行（来源 · 槽位 / 档位 | 词缀原文 | 类别徽标 | 单条数值），与原有行样式一致。
- **分组与合并数值口径（`CalculatorViewModel` + 新增 `DetailContributionGroupViewModel : ObservableObject`）**：
  - `SetDetailContributions` 按 `KindLabel`（`StatAffixContribution.KindLabel` 或秒伤里指定的 CustomLabel，如普通增伤、元素增伤、额外乘区、双倍几率、速度、穿透、暴击等）保持首次出现顺序分组；「伤害加成」明细传入 `groupLabelOverride: "普通增伤"`，使该页所有普通增伤合并为一行「普通增伤」。
  - 合并数值计算：`AffixContributionDetailViewModel` 记录 `NumericTotalValue`、`ValueUnit`、`HasNumericTotal`（`FromStatAffix/FromLife/FromMana/FromShield/FromResistance` 为真，`ForSurvivalRow` 配置/汇总行默认无单一可加数值）、`IsMultiplicativeValue`（`Extra` 或 CustomLabel 为「额外乘区」）。全为数值项且为额外乘区类时汇总为参考乘区积 `×Π(1+v/100)`；其余数值项按合计百分点（或固定值数值）显示 `+N%` / `+N`（元素增伤注明百分点合计、各元素分别加成）；配置/汇总类多行组显示 `N 项`（单条组显示该条数值文本）。
  - **展开状态生命周期**：重新打开弹窗（`IsDetailOpen` false→true）或切换到另一条属性的明细时清空 `_detailContributionGroups` 快照，默认全部收起；弹窗保持打开期间后台重算刷新（`RefreshDetailContent`）时按 `GroupKey` 保留已展开的分组。
- **验证与测试**：真实 WPF `Window` 挂载 `CalculatorView` 实测：装备 2 条伤害普通增伤后「伤害加成」合并为 1 行「普通增伤」（2 条来源、合计 +144%、默认收起），点击展开渲染正常；弹窗内刷新保持展开、重开弹窗重置收起；「秒伤」明细同样合并为「普通增伤」与「承伤」分组行。全量 **899 项**（含远端追忆可选槽位与 0 号槽 ROLL 测试）测试通过，桌面单文件 exe 已更新。



## 42. 修复词缀明细弹窗展开大分组后滚动条功能异常（2026-12-29）

- **现象**：计算页「额外伤害加成」词缀影响明细弹窗展开「额外」分组后，滚动条异常（滚轮 / LineDown 直接整组跳走、PageDown 几乎不动、滚到底也看不到分组下方的来源词条）。
- **根因**：底部合并分组列表使用 `ListBox`，WPF `ListBox` 默认 `ScrollViewer.CanContentScroll="True"`（按项滚动）且开启虚拟化。折叠时每个分组行高度相近；展开「额外」等含十几~几十条来源的大组后，**单个 ListBoxItem 高度达数千像素**，而按项滚动的 `ExtentHeight / ViewportHeight` 以“组数（条目索引）”为单位计算（实测 4 个分组时 ExtentH=4、ViewportH=1、ScrollableH=3，`VerticalOffset` 只能取 0/1/2/3 整数项索引），无法在一个超高条目内部做像素级滚动，导致滚轮按组跳、PageDown 失效、底部内容不可达。
- **修复（`CalculatorView.xaml`）**：将底部合并分组列表由 `ListBox`（虚拟化 + ItemContainerStyle）改为 **`ScrollViewer`（`VerticalScrollBarVisibility="Auto"`、`HorizontalScrollBarVisibility="Disabled"`）+ `ItemsControl`**（保留 `AutomationProperties.Name="词缀明细合并分组列表"` 与 `DetailContributionGroups` 绑定、原分组卡片与展开行模板不变），纯像素滚动且高度按真实像素计算，分组卡片总数量级（几十到几百行）一次性布局开销很小。
- **验证**（按 1.1 节标准模板 `计算模板/法系纠缠（T2）.json`，真实 WPF `Window` 挂载 `CalculatorView` 实测）：
  - 修复前：展开「额外」后 `CanContentScroll=True`，`ExtentH=4 / ViewportH=1`，`LineDown×3` 后 `VerticalOffset=1.00`，`PageDown` 后仍为 `1.00`，`ScrollToBottom` 后仍为 `1.00`（无法向下查看展开组内部）。
  - 修复后：`CanContentScroll=False`，`ExtentH=801.1 / ViewportH=385.2 / ScrollableH=415.9`（单位均为像素），`LineDown×3` 平滑移动 `48px`，`PageDown` 翻页到 `415.9`，任意偏移与 `ScrollToBottom` 均准确到位。全量 **899 项**测试通过，桌面单文件 exe 已更新。


## 43. 英雄追忆 2 固有 + 2 随机词缀不可同类型（2026-12-29；2027-01-02 修订为仅同类互斥）

- **需求**：英雄追忆的 2 条随机词缀与 2 条固有词缀不会出现两条相同类型词缀（如「冰冷伤害」出现在随机 1 后，随机 2 不会出现）；参考装备页词缀编辑功能设计。
- **2027-01-02 修订（用户口径）**：**固有词条选择后，随机词条也可以选择相同的词条**——互斥范围缩小为「同词条位类别内部」：2 条固有之间不可同类型、2 条随机之间不可同类型；固有与随机之间互不影响，可各自选择同名 / 同属性键词缀（如固有 1「技能范围」+ 随机 1「技能范围」允许）。`MemoryState.FindAffixOccupiedSlotLabel` 只扫描与 `slot` 同类的槽位数组；`SetInherent` / `SetRandom` 报错文案分别改为「2 条固有词缀不可出现两条相同类型词缀」「2 条随机词缀不可出现两条相同类型词缀」；`BuildDataTransfer` 导入仅跳过同类别重复项，固有 + 随机同类型组合原样保留；界面候选仅在同类别占用时标「已选于{槽位}」并禁用，选择器标题注明「固有之间 / 随机之间不重复同类词缀，固有与随机可相同」。测试 `MemoryTests.InherentAndRandomAffixes_ExcludeSameTypeWithinCategory_ButAllowSameAcrossCategories` 与新增 `BuildDataTransfer_Import_KeepsInherentAndRandomOfSameType`。
- **Core**：`MemoryState.IsSameAffixType` 按显示名或归属属性键判定同类型；`FindAffixOccupiedSlotLabel(definition, slot, index)` 在 2 固有 + 2 随机共 4 个槽位内查找除当前槽位自身外的占用标签（「固有 1 / 固有 2 / 随机 1 / 随机 2」），基础词条不参与；`IsAffixSelectedElsewhere` 供 UI 二次校验；`SetInherent` / `SetRandom` 装配同类型词缀时抛 `InvalidOperationException`，同槽位重选 / 换档不受限。`BuildDataTransfer.ApplyMemoryArray` 导入时检测占用冲突并写入警告后跳过，避免旧存档携带重复词缀。
- **App**：`MemoryPickerCandidateViewModel` 新增 `OccupiedSlotLabel` / `IsDuplicateBlocked` / `CanPick` / `OccupiedBadgeText`（与装备页 `EquipmentAffixCandidateViewModel` 同构），选择命令在禁用时为空操作；`MemoryEditorViewModel.OpenPicker` 传入当前追忆其他槽位占用标签，`OnCandidatePicked` 二次校验；`CharacterView.xaml` 的 `MemoryPickerItemStyle` 增加 `IsEnabled=False` 置暗样式，候选模板新增「已选于{槽位}」红色徽标，选择器标题注明「固有 / 随机不重复同类词缀」。
- **测试**：`MemoryTests` 新增 `InherentAndRandomAffixes_ExcludeSameTypeWithinCategory_ButAllowSameAcrossCategories`（原 `InherentAndRandomAffixes_CannotRepeatSameType` 已按修订重写）、`BuildDataTransfer_Import_DropsDuplicateMemoryAffixTypes`、`BuildDataTransfer_Import_KeepsInherentAndRandomOfSameType`；WPF 冒烟验证候选徽标 / 禁用与视图布局渲染。全量 **901 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。


## 44. 纠缠体系增伤与「法术纠缠 → 纠缠技能」核心规则（2026-12-29）

> 用户要求（原文）：「计算明细中目前缺少纠缠体系的增伤，纠缠体系增伤规则如下，这些规则要写到核心里：被法术纠缠辅助的技能视为纠缠技能，他能适配所有“纠缠”增伤，同时他计算伤害的时候要计算怪物附加的纠缠数量，默认怪物附身1，点出奇幻莫测后再+1. 同时激活纠缠数量等于怪物可附身的纠缠数量。 纠缠数量上限不影响伤害」。
> 本节为纠缠伤害计算的最高优先级口径，覆盖第 34 节中 `ActiveCount = min(Cap, 对单可附着数)` 的旧公式。
> **2026-12-29 追加口径（覆盖本节 44.2 中「上限不影响伤害」与「未纳入纠缠同调」的旧表述）**：① 默认 1 个附身纠缠、核心天赋「奇幻莫测」点亮后 2 个，纠缠技能伤害按敌人最大附身数量乘算（点奇幻莫测后翻倍）；② 拥有「纠缠同调」时除「额外 +25% 法术伤害」外，再按（纠缠数量上限 − 可附身纠缠数量）× 40% 额外增伤（默认上限 2、可附身 1 → +40%）。

### 44.1 纠缠技能判定与「纠缠」标签适配

- **判定**：辅助技能「法术纠缠」（id `Spell_Tangle`，`TangleResolver.SpellTangleSupportId`）辅助的主动技能视为**纠缠技能**（`TangleResolver.IsTangleSkill(skill, resolvedSupports)`；若技能自带「纠缠」标签也算）。`CalculatorComputation.Compute` 对当前所选主技能与其挂载辅助（`resolvedSupports`）计算一次 `isTangleSkill` 并透传到 `AffixStatCalculator.Calculate`、`DpsCalculator.Calculate`、`SupportDamageResolver.Resolve`；`CalculatorViewModel.BuildMergedDamageBonusResult` 按当前所选行辅助槽（`_state.Skills.GetSupport`）计算 `isTangleSkill` 供「伤害加成」合并行展示。（2027-01-01 起计算链路判定改为法术技能模式「纠缠」或追迹冰矢时钟，`Spell_Tangle` 辅助不再自动视为纠缠，见第 68 节。）
- **适配所有「纠缠」增伤**（`isTangleSkill = true` 时把「纠缠」视为技能已拥有的标签）：
  - **「纠缠伤害」普通增伤**（如神格小型天赋 `+9% 纠缠伤害 / +5% 纠缠持续时间`）：`CollectTaggedNormalDamageContributions(..., isTangleSkill)` 匹配标签 `纠缠` → 计入普通增伤池（`DpsCalculator` 的 `genericPct` 与 `genericContribs`，以及计算页「伤害加成」合并行与明细）。非纠缠技能不匹配「纠缠伤害」。
  - **「额外 …纠缠伤害」额外增伤**（若存在）：`ExtraDamageLabelApplies(label, skill, isAttack, out elements, isTangleSkill)` 在标签提取 `tag == "纠缠"` 且 `isTangleSkill` 时适用（全部元素）；`ExtraDamageLabelApplies` 原有中文标签排除项（受到 / 持续 / 召唤物等）保持不变。
  - **「纠缠伤害加深」**：见 44.2。
- **每有 1 个激活纠缠放大**：`MaterializeSegments` 对「每有 1 个激活纠缠，…」分段乘 `StackScale = ActiveCount`，`SupportDamageResolver` 对「纠缠聚势」等含「每有 1 个激活纠缠」的辅助按 `activeTangleCount`（= `tangle.ActiveCount`）放大，二者均使用本节新 `ActiveCount`。

### 44.2 怪物附身、激活纠缠数量与纠缠伤害加深

- **怪物附身与激活纠缠数量（`TangleResolver`）**：
  - 基础怪物附身 `BaseAttachPerEnemy = 1`（默认对单怪物附身 1 个纠缠）。
  - `ExtraAttachBonus` = Σ「你可以对敌人附着 N 个额外纠缠」（如知识之神 12 点核心天赋「奇幻莫测」`+1`、项链至臻前缀「你可以对敌人附着 1 个额外纠缠」`+1`；保留召唤物/魔灵与条件分句排除）。
  - 怪物可附身纠缠数量（对单可附着数）`AttachLimitPerEnemy = max(0, 1 + ExtraAttachBonus)`。默认 1，点出奇幻莫测后为 2（标准模板 `法系纠缠（T2）.json` 已点奇幻莫测 → 激活纠缠数量 = 2）。
  - **激活纠缠数量 `ActiveCount = AttachLimitPerEnemy`**（等于敌人最大附身数量），**不按纠缠数量上限 `Cap` 截断**。
  - **纠缠技能伤害按敌人最大附身数量乘算**（`DpsCalculator.Calculate(..., isTangleSkill, tangleAttachCount: tangle.AttachLimitPerEnemy)`）：默认附身 1 → ×1，核心天赋「奇幻莫测」/ 项链前缀等额外附着 +1 后附身 2 → 纠缠技能整体伤害 ×2；非纠缠技能不受该乘算影响。「每有 1 个激活纠缠，…」类词缀与辅助仍按 `ActiveCount` 独立放大，与附身乘算叠乘。
  - **纠缠同调机制（`TangleResolver.HasTangleHarmony` / `ResolveHarmonyContribution`）**：词缀列表含「拥有纠缠同调」（知识之神核心天赋「似曾相识」/ 同名神格石板核心）时，除该行自带的「额外 +25% 法术伤害」外，再按 **`(纠缠数量上限 Cap − 敌人最大可附身数量 AttachLimitPerEnemy) × 40%`** 提供独立额外伤害乘区（`1 + percent/100`），同时计入面板「额外伤害加成」行与秒伤明细（贡献 `CustomLabel = "纠缠同调"`）。基础 `Cap = 2`、可附身 1 → 额外 +40%；点出奇幻莫测后可附身 2 → +0%；上限 +2（Cap = 4）、可附身 1 → +120%。`Cap = clamp(2 + CapBonus, 0, 4)`（含哨卫上限转换），仅决定同调剩余空位，不改变附身数量。
  - 「其他 · 纠缠数量」行值 = `ActiveCount`，4 卡为：基础怪物附身 1 / 额外附着合计 / 怪物可附身数量 / 激活纠缠数量（附同调上限说明）。
- **纠缠伤害加深（`+#% 纠缠伤害加深`）——独立乘区**：
  - 来源：法杖 / 锡杖至臻后缀（T2 如 `+(40-50)%`、`+(80-100)% 纠缠伤害加深`）、项链至臻前缀第二行（`你可以对敌人附着 1 个额外纠缠\n+(20-25)% 纠缠伤害加深`）、传奇装备「旧怨」等。通用伤害正则因负向前瞻不含「伤害加深」，故由专用正则 `TangleDeepenRegex` 解析（区间取上限、天赋按点数放大、排除召唤物/魔灵；走 `MaterializeSegments` 支持「每有 1 个激活纠缠」叠乘）。
  - 适用与计算：仅对**纠缠技能**生效（非纠缠技能不享受）。各来源加深百分点**相加**后作为一个独立乘区 `deepenFactor = max(0, 1 + Σ加深% ÷ 100)`，**只乘一次**，不逐条相乘，也不并入普通增伤池。
  - **DPS**：`ComputeExtraDamageByElement(..., isTangleSkill)` 在 `isTangleSkill` 时把加深汇总为单条 `Extra` 汇总贡献（`ItemTitle = "纠缠伤害加深"`）加入各元素乘区列表，`DpsCalculator` 各元素 `extraFactor` 自动乘入该独立乘区一次，并计入秒伤明细来源。
  - **计算明细（「额外伤害加成」行与弹窗）**：`AffixStatCalculator.Calculate(..., isTangleSkill)` 把 `tangleDeepenSources`（`isTangleSkill` 时的全部加深来源）传给 `CalcExtraDamageBonusRow`：行乘区 = 纯额外词缀乘积 `extraFactor` × 双倍几率 `doubleFactor` × `deepenFactor`；`deepenSources` 以 `Kind = Percent` + `CustomLabel = "纠缠伤害加深"` 逐条放进明细 `Contributions`，使明细弹窗出现独立的 **「纠缠伤害加深」合并分组**（组头显示加深合计 `+N%`），点击展开可查看每一条来源装备/天赋，滚动正常。

### 44.3 测试与验证

- 新增 `tests/TorchlightBuild.Core.Tests/TangleSystemDamageTests.cs` **5 个 `[Fact]`**：法术纠缠赋予纠缠技能身份并适配 `+9% 纠缠伤害`（进普通池与合并行、DPS 按普通池放大）；默认激活 1、奇幻莫测后 2、数量上限 0~4 均不改变激活数与 DPS、每激活纠缠词缀按新激活数放大；纠缠伤害加深作为单乘区（×1.70 而非逐条乘积）仅对纠缠技能进额外行与 DPS（DPS 比值严格 1.70）且不进普通池；`ExtraDamageLabelApplies` 纠缠标签判断；项链双行前缀（额外附着 + 加深）同时解析且多条额外附着叠加正确。
- 全量 **906 项**测试通过（合并远端追忆改动后 901 + 本节新增 5），Release 构建 0 警告 0 错误；按标准模板 `计算模板/法系纠缠（T2）.json` 验证模板默认含法术纠缠（激活纠缠 = 2）且注入 T2 纠缠加深词缀后额外伤害加成明细出现可展开的「纠缠伤害加深」分组、DPS 同步放大。桌面单文件 exe 已更新。
- **2026-12-29 追加验证（覆盖上文「上限不影响伤害」旧断言）**：`TangleSystemDamageTests` 新增 `TangleSkillDamage_MultipliesByEnemyMaxAttachCount_FantasticFableDoublesDamage` 与 `TangleHarmony_GrantsFortyPercentPerUnusedAttachSlot_IndependentMultiplier`；`AffixScopeFixTests` 新增 `GaleTalent_ExcludesExtraAndSupportSpeed_ButKeepsAuraSpeed` 并更新投射物数量行显示断言（`OtherCalculationRowsTests` 同步），全量 **909 项**测试通过。按标准模板 `计算模板/法系纠缠（T2）.json` 改动前后基线对比：投射物数量行 **4 → 7**（技能基础 3 + 散射辅助 2 + 契灵 2）、投射物速度 +268.25% 与狂风 ×2.61 **不变**（模板无额外 / 辅助投射物速度，光环「精准投射」+11.25% 计入）、纠缠附身数量 ×1 → ×2 → 秒伤 **4.89亿 → 9.77亿**（模板未点「似曾相识」，同调不生效）。Release 构建 0 警告 0 错误，桌面单文件 exe 已更新。



## 45. 秒伤明细弹窗合并分组口径调整（2026-12-29）

> 用户要求（原文）：「秒伤-计算明细 调整，双倍几率和等级合并到额外乘区中，百分比改为暴击，合并行显示增伤；承伤和穿透合并，显示对怪物额外；冰洁增伤和冰结值合并；施法速度和额外施法速度合并，显示最终速度」。

- 仅调整「秒伤」明细弹窗（`CalculatorViewModel.ApplyDpsDetail`）底部同类合并分组的归属与组头右侧汇总值（`SummaryValueText` / `SummaryHint`），不改任何 DPS 数值与上方四卡/逐元素表。爆裂（特殊技能）分支 `ApplyBurstDpsDetail` 保持原样。
- **合并规则**：
  1. **额外乘区**：原「额外乘区」（`dps.ExtraContributions`）+ 原「双倍几率」（`DoubleDamageChance` 行 `Contributions`）+ 原「技能等级」（各等级来源与等级加成汇总行）统一使用 `CustomLabel / kindLabel = "额外乘区"` 合并为一组；组头汇总显示含双倍几率乘区与技能等级额外增伤后的参考乘积 `×Π(1+额外%/100) × 双倍几率乘区 × 技能等级额外增伤系数`（提示注明各元素按实际适用乘区结算）。
  2. **暴击**（原「百分比」组）：`dps.CritContributions` 的 `CustomLabel` 统一改为 `"暴击"`（原 `CustomLabel` 为空导致回退成「百分比」标签）；组头汇总不再把暴击值%与暴击伤害%直接相加，改为显示**暴击增伤** `+(CritExpectation − 1) × 100%`（提示中给出暴击率 / 暴击伤害 / 暴击期望倍率）。
  3. **对怪物额外**（原「承伤」+「穿透」）：`dps.PenetrationContributions` 与怪物护甲、怪物抗性配置行统一用 `kindLabel = "对怪物额外"` 合并；组头汇总显示 `对怪承伤 ×N`（各元素承伤系数一致时取该值，不一致时显示 `×min~max` 区间），提示中列出各元素具体承伤系数。
  4. **冰结增伤**（原「冰结增伤」+「冰结值」，并纳入冰结效果来源）：仅在怪物被冰结（`Frostbite.IsActive`）时显示；冰结值行与冰结效果行的词缀贡献均用 `CustomLabel = "冰结增伤"` 并入，组头汇总显示冰结增伤乘区 `×Factor`（提示给出冰结值、实际冰结效果与额外%公式）。
  5. **速度组**（`dps.SpeedKind`：法术为「施法速度」、攻击为「攻击速度」）：普通速度%与额外速度词缀均归入该组（`CustomLabel = dps.SpeedKind`），组头汇总改为显示**最终速度** `dps.Speed 次/秒`（提示给出基础速度 ×(1+普通提高%)×额外乘区 = 最终速度）。
- **通用支撑**：`SetDetailContributions` 与 `DetailContributionGroupViewModel` 新增可选参数 `groupSummaryOverrides`（按组名覆盖 `SummaryValueText` 与 `SummaryHint`），未传入时完全走原有自动合计/参考积逻辑，不影响其他属性明细弹窗。
- **验证**：导入标准模板 `计算模板/法系纠缠（T2）.json` 实测打开「秒伤」明细，分组由 11 个收敛为 7 个：`普通增伤 +810.5%`、`元素增伤 +214%`、`额外乘区 ×997.529（28 条）`、`施法速度 5.59 次/秒`、`暴击 +125.43%`、`对怪物额外 对怪承伤 ×0.806`、`冰结增伤 ×1.81`；全量测试通过，桌面单文件 exe 已更新。



## 46. 生命 / 魔力 / 护盾每秒回复机制（2026-12-30）

> 用户要求（原文）：「生命,魔力,护盾回复机制实现 / 增加计算页, 生存菜单下增加每秒生命回复,每秒魔力回复,每秒护盾回复 三行 / 需要注意的是主要影响词条是 每秒基础回复,每秒百分比回复,自然恢复回复速度,返还,灵药技能回复 / 还返机制说明, 返还最大值为30%封顶, 基础为0% 默认间隔0.5秒 返还的时候已损失护盾和生命按照最大生命和护盾的80%来计算」。

### 46.1 三行公式（最高优先级口径）

- **每秒生命回复**（`CalcAffixStatRow.LifeRegenPerSecond`）：
  `所有每秒自然回复（固定值） + 所有每秒自然回复百分比 × 生命最大值 + min(生命返还合计, 30%) × 生命最大值 × 80% × (1 ÷ 生命返还间隔) + 灵药技能每秒生命回复`。
  - 「生命自然回复速度」按用户给定公式**不乘入**生命回复总值，仅在明细贡献里标注「生命自然回复速度（当前口径未乘入）」供核对。
  - 基础生命自然回复为 0、生命返还基础 0%。
- **每秒魔力回复**（`CalcAffixStatRow.ManaRegenPerSecond`）：
  `(角色基础魔力回复速度 + 所有每秒自然回复魔力词条) × (1 + 魔力自然回复速度) × 额外魔力自然回复速度乘区 + 灵药技能每秒魔力回复`。
  - 角色基础魔力回复速度经 tlidb 帮助手册确认为 **`7 魔力/秒 + 1.75% 最大魔力/秒`**（`GameConstants.BaseManaRegenPerSecond` / `BaseManaRegenPercentPerSecond`），在明细四卡「角色基础魔力回复」展示。
  - 「所有每秒自然回复魔力词条」同时计入固定值（`每秒自然回复 N 魔力`、`N 魔力每秒自然回复`）与百分比（`每秒自然回复 N% 魔力`，按最大魔力折算），再加上「额外 +N% 魔力自然回复速度」独立乘区；灵药技能每秒魔力回复**不乘**回复速度乘区。
- **每秒护盾回复**（`CalcAffixStatRow.ShieldRegenPerSecond`）：
  `20% 基础护盾充能 × (1 + 护盾充能速度) × 额外护盾充能速度乘区 ÷ 护盾充能间隔缩短系数 + min(护盾返还合计, 30%) × 护盾最大值 × 80% × (1 ÷ 护盾返还间隔)`。
  - 基础护盾充能 = `20% × 最大护盾`（`GameConstants.ShieldRechargePercentPerSecond`，未受伤 2 秒后开始）；最大护盾为 0 时无法充能。
  - 「额外 +N% 护盾充能速度」独立相乘；「额外 -N% 护盾充能间隔」按 `间隔 ÷ 0.5` 缩短比例提高每秒充能，不作用于护盾返还间隔。

### 46.2 常数、口径与词缀范围（`RecoveryCalculator` / `GameConstants`）

- 常数：`RegainCapRatio = 0.30`（返还封顶 30%）、`RegainIntervalSeconds = 0.5`（基础返还间隔，生命与护盾独立）、`RegainLostPoolRatio = 0.80`（已损失生命 / 护盾按最大值的 80% 估算）、`MinRegainIntervalSeconds = 0.05`（下限防止除零）、`AncientHatredLifeRegainIntervalReductionCapPercent = 65.0`。
- 走 `AffixStatCalculator.MaterializeSegments` 预处理（天赋点数 `Mult`、祝福层数 `StackScale` 与条件开关由 `BlessingSegmentEvaluator` 统一判定），再按 `/` 拆分并列子段分别解析：
  - 自然回复：`每秒自然回复 N 生命 / N% 生命 / N 魔力 / N% 魔力 / 最大生命和最大魔力`、`N 生命或魔力每秒自然回复`（光环写法）；放行无条件行与「拥有聚能祝福时，每秒自然回复…」「每有 1 层坚韧祝福，每秒自然回复…」，速率层只做开关放行，避免祝福层数二次放大。
  - 返还：`+(23-25)% 生命返还`、`+(23-25)% 护盾返还`、`+(16-17)% 生命返还与护盾返还`；排除「返还间隔 / 返还量 / 转换为持续回复」机制描述、召唤物与条件行。
  - 返还间隔：`额外 -N% 返还间隔`（生命与护盾均生效）、`额外 -N% 生命返还间隔`、`额外 -N% 护盾返还间隔`，各来源相乘。怒影专属追忆复苏「先古憎恶」把护盾返还间隔的额外加成同步作用于生命返还间隔，减益封顶 -65%。
  - 自然回复 / 充能速度：`生命自然回复速度`（仅展示）、`魔力自然回复速度`（普通相加、额外独立乘区）、`护盾充能速度`（普通相加、额外独立乘区）；额外 `护盾充能间隔` 只影响充能部分。
  - 灵药技能回复：从计算页主动技能栏采集同时带「灵药」与「回复」标签的技能（`CalculatorViewModel.RunRefreshAsync` → `ElixirRegenSkillSnapshot`），经 `CalculatorComputation.Compute` 用 `SkillLevelResolver.Resolve` 解析有效等级与文本后交给 `RecoveryCalculator`；匹配「在 N 秒内回复 X 生命 / X% 最大生命 / X 魔力 / X% 最大魔力」折算为每秒。药香师（`SageTraitCalculator.ElixirEffectBonusPercent`）时按灵药技能效果系数缩放。
- 条件排除：移动时、受到持续伤害时、击败时、召唤物 / 魔灵等归属或触发类文本不计入；祝福条件行按配置项开关与层数生效。
- 结果接入：`CalcAffixStatRow` 新增三项并列入 `AffixStatCalculator.IsSpecialStatRow`，由 `RecoveryCalculator.Calculate` 构造 `StatAffixResult`，经 `CalculatorComputation.Compute` 合并进 `StatResults`；`CalculatorViewModel` 的生存分组在「生命 / 护盾 / 魔力」之后、「护甲」之前插入三行，`LinkedStat` / `LinkedCalcRowMap` / `DetailStatKind` 同步，点击可复用现有四卡 + 词缀来源明细弹窗。

### 46.3 测试与标准模板验证

- 新增 `tests/TorchlightBuild.Core.Tests/RecoveryCalculatorTests.cs` **8 个 `[Fact]`**：空词缀游戏基础值；自然回复固定 / 百分比 / 光环 / 天赋点数；条件与召唤物排除且祝福条件生效；返还 30% 封顶 + 80% 已损池 + 默认 / 修改间隔；护盾充能速度与充能间隔乘算；灵药技能按时长折算与药香师加成；标准模板三行有限值与祝福来源；**`CalculatorComputation.Compute` 全链路 `StatResults` 三行集成断言**。
- 标准模板 `计算模板/法系纠缠（T2）.json` 改动前基线不受影响，改动后通过 `CalculatorComputation.Compute` 验证：最大生命 1959 / 最大魔力 510 / 最大护盾 6289 → `每秒生命回复 0`、`每秒魔力回复 17.965`（`7 + 1.75%×510 + 聚能祝福 0.4%×510`）、`每秒护盾回复 1257.8`（`20%×6289`）。
- 真实 WPF `Window` 挂载 `CalculatorView` + `MainViewModel.ImportFromJson` 加载标准模板冒烟：生存分组按「生命 / 护盾 / 魔力 → 每秒生命回复 0/秒 → 每秒魔力回复 17.97/秒 → 每秒护盾回复 1257.8/秒 → 护甲」显示，点击「每秒魔力回复」打开明细弹窗（标题「每秒魔力回复 · 词缀影响明细」，四卡 `角色基础魔力回复 15.93` / `每秒自然回复魔力词条 2.04` / `魔力自然回复速度乘区 ×1` / `每秒魔力回复 17.97/秒`，含聚能祝福 1 条来源），窗口渲染无异常。
- 全量 **917 项**测试通过（本功能前 909 → 新增 7 项单测 + 1 项集成测试），Debug / Release `dotnet build TorchlightBuild.sln` 均 0 警告 0 错误；按第 3 节命令发布压缩单文件 `TorchlightBuild.App.exe`（`artifacts/publish`）。



## 47. 淘汰机制理论收益折算（2026-12-30）

> 用户要求（原文）：「淘汰机制实现, 淘汰机制的计算为直接把淘汰词条的理论收益加入额外增伤中 例如淘汰生命低于 18%的目标 则计算为 100/(100-18)-1=0.2195121951; 计算淘汰增加21.9%额外伤害」

- **核心公式**（`EliminationCalculator.GainPercentForThreshold`）：淘汰生命低于 `N%` 的敌人 → 理论额外增伤百分点 = `[100 / (100 − N) − 1] × 100`；`N = 18` → `+21.9512195122%`（展示为 `+21.95%`），`N ≤ 0` 或 `N ≥ 100` 返回 0。
- **词缀识别**（`EliminationCalculator.EliminationThresholdRegex`）：匹配「淘汰 … 生命(值)?低于 N% 的敌人」，兼容「攻击击中时 / 造成伤害时 / 击中时 / 暴击可以 / 如果最近格挡过 / 造成持续伤害时」等触发前缀与「淘汰 12 米内生命值低于 15%」等范围修饰；括号区间 `(min-max)%` 按全库口径取上限（如 `(5-7)%` 取 7%）；无生命阈值的「有 N% 概率淘汰 10 米内非劲敌」「淘汰劲敌时，失去…」不匹配。
- **排除范围**：整句含「召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物」等非自身伤害归属时不计入（如「智械召唤物造成伤害时，淘汰生命值低于 (18-22)% 的敌人」）。复用 `AffixStatCalculator.MaterializeSegments`（天赋点数 `Mult`、祝福层数 `StackScale` 与条件判定同口径）。
- **接入**：每条淘汰收益作为 `StatAffixContributionKind.Extra`、`CustomLabel = "淘汰增伤"` 的独立额外乘区，注入 `AffixStatCalculator.Calculate` 的「额外伤害加成」与「输出」行（并附公式提示），以及 `ComputeExtraDamageByElement` 的全部 5 元素额外乘区（秒伤同步放大）。多条淘汰按独立乘区相乘，不取最大值。
- **验证**：新增 `tests/TorchlightBuild.Core.Tests/EliminationCalculatorTests.cs` **8 个 `[Fact]`**：理论公式、核心天赋 / 装备区间 / 击中写法解析、召唤物与无阈值机制排除、天赋点数与祝福层数放大、额外伤害加成与输出行、多来源相乘、按元素额外乘区与标准模板 `CalculatorComputation.Compute` 全链路 DPS 比值严格等于 `1 + 21.9512%`。全量 **925 项**测试通过，Debug / Release 构建 0 警告 0 错误。



## 48. +20% 基础属性加成直接计入英雄追忆基底词条（2026-12-29）

- **需求**：稀有 / 至臻英雄追忆概率获得的「+20% 基础属性加成」不再只是可选栏状态，直接加入该追忆基底词条（基础属性词条）的计算与显示。
- **Core**：`MemoryState.BaseAttributeBonusScale` = `HasBaseAttributeBonus20 ? 1.2 : 1.0`；`ValueScaleFor(Base)` = `BaseAndRandomValueScale * BaseAttributeBonusScale`（与 0 号槽复苏减免相乘叠加），固有词条仍 ×1.0、随机词条仍仅受 `BaseAndRandomValueScale` 影响；`BaseAffixValue` / `BaseAffixText` 统一走 `EffectiveAffixValue` / `EffectiveAffixDisplayText`，使角色页基底词条行、左侧「追忆属性」汇总、`MemoryCalculator.Summarize`、`MemoryAttributeListBuilder`、`BuildAffixList` 全部联动。`BuildAffixList.BuildMemoryGroup` 副标题追加「· 基础属性 +20%」。`BuildDataTransfer` 的 `MemorySlotSnapshot` 新增 `BaseAttributeBonus20` 并支持导出 / 导入往返（卓越品质携带该标记时忽略并写入警告）。
- **App**：`MemoryEditorViewModel.BaseAttributeBonusText` 与角色页底部说明明确「已直接 ×1.2 计入本件追忆基底词条数值与计算」；切换「基础+」通过 `OnMemoryEdited` 触发 `_state.NotifyMemoriesChanged()` 刷新计算页与汇总。
- **测试**：`MemoryOptionalSlotsTests` 更新 `OptionalSlots_DoNotConsumeOriginalAffixSlotsOrSummary` 断言，新增 `BaseAttributeBonus20_DirectlyScalesBaseAffixDisplayAndCalculation`、`BuildDataTransfer_RoundTripsBaseAttributeBonus20`；WPF 冒烟验证编辑弹窗基础词条 `+110 力量 → +132 力量` 与左侧「追忆属性」汇总同步。合并后全量 **908 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。



## 49. 法术迸发机制（2026-12-30）

> 用户要求（原文）：「迸发基础为0层, 只有通过"法术迸发上限"词缀来获得迸发层数, 配置页增加每秒迸发触发次数配置,用户可以自己填写迸发频率,最小填写0.5,最大填写30 / 迸发增伤计算规则为 每秒迸发触发次数 * 迸发层数 * 迸发专有增伤乘区 / 例如 迸发每秒触发5次, 迸发层数为6 迸发额外增伤合计为 146% 那么迸发的增伤计算为 5*6*(1+1.46),迸发增伤为额外增伤 / 计算tab中, 击中菜单下增加 法术迸发充能速度行; 计算所有法术迸发充能速度合计, 该行不参与伤害计算,实际法术迸发频率直接使用配置页中的配置」

- **核心公式**（`SpellBurstCalculator`）：迸发基础 0 层，层数仅由「法术迸发上限 +N / #」与「+N 法术迸发上限」词缀合计获得；迸发专有增伤乘区 = `1 + Σ「法术迸发释放的(被辅助)技能额外 N% 击中伤害」÷ 100`；迸发增伤百分点 = `每秒触发次数 × 迸发层数 × 专有增伤乘区 × 100`（示例 `5 × 6 × 2.46 = 73.8 → +7380% 额外增伤`），作为单条独立 `Extra` 贡献（`CustomLabel = "迸发增伤"`）注入「额外伤害加成」「输出」与秒伤 5 元素额外乘区。（2027-01-01 起该全局注入已删除：迸发收益仅在法术技能模式「迸发」时以 `层数 × 专有乘区` 计入元素额外乘区，见第 68 节。）
- **词缀口径**：区间取上限、天赋点数与祝福层数复用 `MaterializeSegments`；组合词缀按 `/` 拆子段分别解析；排除召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物 / 地面蓄能等归属及条件、触发、减半、「每 +X% 法术迸发充能速度，…最多…」等静态不可判定条款。迸发专有增伤条款从通用「额外伤害加成」与 `ComputeExtraDamageByElement` 中剔除，避免与迸发增伤重复计算。
- **配置与显示**：`GameConstants` 新增 `Min/Max/DefaultSpellBurstTriggersPerSecond = 0.5 / 30 / 0.5`；`BuildState.SpellBurstTriggersPerSecond` 钳制并发 `ConfigurationPropertyName`；`BuildDataTransfer.ConfigurationSnapshot` 同步导出导入。配置页「角色状态」增加「每秒迸发触发次数」输入框（0.5~30，失焦恢复）；计算页「击中」分组新增 `CalcAffixStatRow.SpellBurstChargeSpeed`「法术迸发充能速度」行与明细，仅合计所有充能速度百分点、不参与伤害计算，实际触发频率始终取配置页输入。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SpellBurstCalculatorTests.cs` **11 项 `[Fact]`**；全量 **938/938** 测试通过，Debug / Release 构建 0 警告 0 错误。按 2026-12-30 新流程不编译 EXE、不提交 git。



## 50. 编年史 13 类状态、状态效果词缀与通用占位词条清理（2026-12-30）

> 用户要求（原文）：「实现:法术激进,攻击激进,刚猛,瘫痪,软弱,火焰渗透,闪电渗透,冰冷渗透,邪祟,折磨,战意,迷踪,屏障. 根据wiki中的说明实现这些状态; 计算这些的时候需要同时实现类似 "+(85-100)% 攻击激进效果" 和 "+2% 控制类状态效果" 词缀对状态的提高, 如果存在多层状态,则默认满层. 并在配置页中增加配置 / 配置项中增加怪物拥有 "瘫痪,软弱,火焰渗透,闪电渗透,冰冷渗透",角色拥有"法术激进,攻击激进,刚猛,邪祟,折磨" 配置 / 词缀库中的通用词条来自哪里, 如果没有正确的来源(特性,装备,天赋,契灵,神格) 删除这些通用词条」

- **13 类状态口径**（`Core/Calculation/StatusEffectResolver.cs` + `GameConstants`，来自 tlidb 帮助手册 / 状态页；多层 / 多值状态默认满层：折磨 3 层、战意 100 点、迷踪 100 点）：
  - 角色输出：法术激进（施法速度与法术伤害额外 +7%，位移冷却回复 +7%）、攻击激进（攻击速度与攻击伤害额外 +5%，移动速度 +10%）、刚猛（额外 +10% 物理伤害且物理无法转化，受到伤害额外 -3%）、邪祟（额外 +7% 腐蚀伤害，凋零与恶化持续时间 +7%）、折磨（每层 +5% 持续伤害，满 3 层 = +15%，仅持续伤害技能）、战意（每点 +2% 暴击值，满 100 点 = +200% 暴击值）；
  - 角色防御：迷踪（每点 +0.25% 几率避免伤害，满 100 点 = 25%，折算承伤 ×0.75）、屏障（获得最大生命与最大护盾之和 20% 防御罩，吸收击中伤害 50%，仅击中承伤 ×0.5）；
  - 怪物承伤：瘫痪（受到伤害 +15%，控制类状态）、软弱（受到法术伤害 +15%，仅法术技能）、火焰 / 闪电 / 冰冷渗透（受到对应元素伤害 +13%，并分别降低技能范围 8% / 攻击速度 5% / 移动速度 5%）。
- **状态效果词缀**：正则识别「法术激进效果 / 攻击激进效果 / 刚猛效果 / 瘫痪效果 / 施加的瘫痪效果 / 软弱效果 / 三渗透效果 / 邪祟效果 / 折磨效果 / 战意效果 / 迷踪效果 / 控制类状态效果 / 控制状态效果 / 屏障吸收量 / 屏障吸收比例」，实际效果 = `(100% + 普通提高合计) × Π(1 + 额外效果% ÷ 100)`，区间取上限并乘天赋点数；`+(85-100)% 攻击激进效果` → 效果 ×2（攻击伤害/速度 +10%）、`+2% 控制类状态效果` → 瘫痪 +15% → +15.3%、`+40% 火焰渗透效果` → +13% → +18.2%。排除召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物 / 敌人 / 受到 / 如果 / 最近 / 每 / 几率 / 上限 / 固定为 / 该技能 / 被辅助技能 / 暴击时 / 范围内 / 最多 / 基础效果等条件、归属与触发文本。正则必须带 `(?<pct>%)` 命名组才能复用 `AffixStatCalculator.MatchGenericOtherStat`。
- **接入计算与配置**：`StatusConfig`（13 个 bool 开关）/ `StatusSnapshot` / `StatusDamageProfile` 纳入 `CalculatorComputationInput.Statuses` 与结果 `Statuses`；角色状态进入 `DpsCalculator`（速度、暴击值、元素额外乘区、怪物承伤）与 `SurvivalValueCalculator`（刚猛 / 迷踪全承伤、屏障击中承伤）；`BuildState` / `BuildDataTransfer.ConfigurationSnapshot` 同步 13 个开关并支持 BD 导出导入。`ConfigView` / `ConfigViewModel` 左卡「角色状态」新增角色状态组（含满层说明），右卡「怪物属性」新增怪物状态组；配置变更触发计算页刷新。
- **词缀库通用占位词条清理**：查明词缀库页原 13 条「通用词条」来自 `AffixSeedData.CreateDefinitions()`（骨架阶段占位示例，注释明确「所有数值都是占位示例，不是游戏真实数值」，无特性 / 装备 / 天赋 / 契灵 / 神格来源）。已从 `AffixCatalogBuilder.Build()` 完全移除该来源及 `GeneralLibraryLabel` / `FromGeneralAffix`，`AffixLibraryViewModel` 摘要去掉「通用」计数；词缀库页现为 **6 个真实来源共 5646 条**（追忆 234 + 天赋 1014 + 装备 2534 + 高塔序列 111 + 传奇装备 1670 + 追忆复苏 83）。`AffixSeedData` 类仅保留作单元测试夹具，不得重新接入词缀库页。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/StatusEffectTests.cs` **7 项 `[Fact]`**（覆盖 13 类 wiki 基础数值、满层、状态效果词缀公式与排除项、秒伤 / 生存联动；其中首轮运行捕获并修复了 `StatusEffectResolver` 正则缺失 `pct` 组导致所有状态效果词缀失效的缺陷）；更新 `AffixCatalogTests` 为 6 来源 5646 条并断言 13 条种子词条不出现在词缀库页。全量 **944/944** 测试通过，0 警告 0 错误。



## 51. 持续伤技能体系：持续模式、持续点伤、加剧、收割与地面蓄能（2026-12-30）

> 用户要求（原文）：「持续伤技能实现,烈焰之经等技能词缀中有 "每秒造成XXX持续火焰伤害"的技能 ,默认技能模式使用持续模式 … 持续伤词缀计算. 实现每秒加剧值,加剧效果,收割时间,收割冷却速度的计算; 第一步先将这些数值计算增加到计算tab的持续菜单下,同步修正未实现词缀清单中词缀的实现状态 … 增加持续秒伤行 持续秒伤行在核心菜单下,只有技能模式选择持续模式才会显示 … 增加地面蓄能速度行」

- **持续技能与默认模式**：`DotDamageCalculator.IsDotSkill(skill, level)` 以当前有效等级文本是否匹配「每秒造成 X 持续（物理|火焰|冰冷|冰霜|闪电|腐蚀）伤害」判定；`CalculatorViewModel` 选择此类技能（如烈焰之径）时经 `ApplyDefaultCalcModeForSkill` 自动把「计算模式」切换为「持续」；用户手动切回「直击」不会被反复覆盖。`CalculatorViewModel.SelectedCalcMode` 切换时仅更新核心分组：`_dotDpsStat`「持续秒伤」行仅在「持续」模式显示。
- **持续菜单 24 行**（`CalculatorView` 持续分组，全部 `LinkedStat` 可点开四卡明细，`DetailStatKind.ContinuousDps` 对应核心「持续秒伤」）：
  - 五系技能持续点伤：物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续点伤——仅取所选技能描述「每秒造成 X 持续 Y 伤害」中的秒伤数值（不叠加其他来源；烈焰之径 Lv.20 = 932），其他技能为 0。
  - 异常点伤：创伤 / 点燃 / 凋零点伤 =（「附加 X - Y 基础 Z 伤害」区间均值 + 武器一基础点伤 ×「获得附加点伤 A% - B% 的基础 Z 伤害」区间均值百分比）× 对应层数上限。武器一基础点伤 = `BasicFlatDamageCalculator.ComputeWeaponBaseFlat`（固有物理与「该装备附加」局部物理 ×(1 +「该装备物理%」)+ 局部非物理，五系之和）；示例 150-150 物理、+90% 该装备物理、该装备附加 100-120 火焰 → 285 + 110 = 395 基础点伤；`获得附加点伤 100%-120% 的基础凋零伤害` → 395 × 110% = 434.5。
  - 层数上限：点燃默认 1（「+N 点燃上限」增加）、凋零默认 30、创伤默认 1（「+N 创伤上限」增加）；异常点伤默认乘对应层数上限。「额外造成 N 层点燃」是独立词缀，不增加上限、不影响点伤。`持续点伤` 行 = 五系技能持续点伤 + 创伤点伤 + 点燃点伤 + 凋零点伤。
  - 加剧：`每秒加剧值` = min(100, Σ「+X 每秒施加加剧值」+「每 +N% 加剧效果，+M 每秒施加加剧值」按 `floor(加剧效果普通提高% ÷ N) × M` 折算，负号支持减量)；`加剧效果`/`额外加剧效果` 复用 `(100% + 普通合计) × Π(1 + 额外%)` 口径（行值 = 实际 − 100%）；`加剧额外增伤` 倍率 = `1 + 每秒加剧值 ÷ 100 × (1 + 普通加剧效果%) × Π(1 + 额外加剧效果%)`（每点加剧值 +1% 额外持续伤害）。
  - 收割：`基础每秒收割时间` = Σ 词缀「造成持续伤害时，收割 X 秒（持续 / 创伤 / 凋零 / 点燃）伤害」的 X（区间取均值，如 `(0.28-0.3)` → 0.29）；`收割时间` = 普通 / 额外「收割时间」按通用公式；`收割冷却速度` 匹配「收割回复速度 / 收割冷却回复速度 / 收割冷却速度」；`收割系数 = 基础每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)`。
  - `地面蓄能速度` = 通用「地面蓄能回复速度」按 `(100% + 普通%) × Π(1 + 额外%)`（行值 = 实际 − 100%）。
  - **持续伤害专属词缀 3 行**（`DotDamageBonus` 持续伤害加成 / `DotElementDamageBonus` 元素持续伤害加成 / `DotExtraDamageBonus` 额外持续伤害加成，2026-12-30 T-08）：仅 `DamageCalcMode.Dot` 模式收集与生效，直击 / 召唤模式下三行保持 0% / ×1 且不改变角色秒伤。`DotDamageCalculator.CollectDotDamageAffixes` 在 `SplitClauses` 逐句（跳过条件上下文分句）上用 `DotDamageBonusRegex` 匹配 `[+-]?数字% + (可选 物理|火焰|冰冷|冰霜|闪电|腐蚀|元素) + 持续伤害`：
    - 普通 `+N% 持续伤害` → `DotDamageBonus`（与通用普通增伤百分点直接相加，不单独相乘；区间取上限、天赋按 `n/m 点` 投入点数放大）；
    - 元素限定 `+N% 火焰持续伤害` 等 → `DotElementDamageBonus`（仅作用于对应元素持续池；冰霜→冰冷归一化，元素→火焰/冰冷/闪电；元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀））；
    - `额外 +N% 持续伤害` → `DotExtraDamageBonus` 独立乘区 `Π max(0, 1 + 值% ÷ 100)`（如 `额外 -99%` → ×0.01），与通用额外伤害乘区（`ExtraDamageBonus.ExtraFactor`）相乘；`MatchExtraDamageBonus` 已排除标签含「持续」的额外词缀，不再进入通用额外伤害加成行。
    - 排除：受到伤害 / 敌人 / 召唤物·魔灵·智械·哨卫·幻影·宠物归属（如 `+18% 火焰持续伤害\n+18% 召唤物火焰伤害` 只取前一行）、条件分句（`若 / 每 / 当…时 / 拥有…时`，如「拥有迷踪时，额外 +30% 持续伤害」「迷踪获得额外效果：每 1 点迷踪值，+2% 持续伤害」）、范围（`范围内的所有…天赋还获得：+6% 持续伤害`）、占位 `#%`、描述 / 触发文本（每秒造成 X 持续 Y 伤害、持续 X 秒、扩散 / 随机变化、`对最大伤害加成与额外加成的 90% 同样于持续伤害` 等）。
- **持续秒伤**（核心分组「持续秒伤」行，仅持续模式显示）= `Σ_元素 元素持续池 × (1 + (通用/标签普通增伤 + 持续伤害加成 + 该元素持续伤害加成) ÷ 100) × 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 × 加剧额外增伤`；元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀）；通用普通增伤取合并行 `BuildMergedNormalDamageBonusRow` 的 `PercentTotal`（2026-12-30 修正：原误读 `FlatTotal`（固定值字段恒为 0）导致通用「+N% 伤害」从未作用于持续秒伤；`DotDamageCalculatorTests.ContinuousDps_MatchesSpecifiedFormula` 相应改读 `PercentTotal` 并断言 40），通用额外伤害乘区取 `ExtraDamageBonus.ExtraFactor`（无额外词缀时为 ×1），额外持续伤害乘区取 `DotExtraDamageBonus.ExtraFactor`。
- **条件子句上下文**：`DotDamageCalculator.SplitClauses` 逐行按逗号 / 分号切分并携带「条件上下文」；前置分句为条件（`…时 / …后`、含 若 / 如果 / 每 / 当 / 周围 / 范围 / 生命健康 / 最近 / 触发 / 期间 / 至少 / 敌人）时，后续分句不计入（如「生命健康时，+8 每秒施加加剧值」「对麻痹的敌人，+1 点燃上限」「每有 1 层坚韧祝福，+10 每秒施加加剧值」「周围 10 米内敌人加剧值达到上限时，收割其具有的 X 秒持续伤害」）；「造成持续伤害时 / 造成创伤时 / 造成点燃时 / 造成凋零时 / 造成异常状态时」为允许的通用触发；属性条件「当力量大于敏捷时」等按实际属性判定。`每 +N% 加剧效果，+M 每秒施加加剧值` 在切分前按整行匹配并从直接累计文本中剥离，避免 `+M` 被重复计入。
- **接入**：`CalculatorComputation.Calculate` 新增 `DotCalculationResult? Dot`（`CalcAffixStatRow` 新增 `Dot*` / `GroundChargeRecoverySpeed` / `ContinuousDps` 等行）；`CalculatorViewModel` 构造「持续」分组 21 行、`_dotDpsStat` 并接入 `DetailStatKind` 枚举与明细映射；`ApplyComputationResult` 刷新各行值与 `ContinuousDps` 提示。`Unimplemented` 清单分析器新增持续伤上下文（`p2-dot-skill` / `p2-dot-status-all`）与全状态上下文（`p2-status-all-chromatic`）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/DotDamageCalculatorTests.cs` **8 项 `[Fact]`**（技能文本五系持续点伤、直接异常点伤与层数乘算、武器基础点伤转换例、加剧行与封顶 / 每 X% 折算、收割行与系数、持续秒伤公式、地面蓄能、条件词缀排除）；首轮运行捕获并修复了「每 +N% 加剧效果，+M 每秒施加加剧值」折算失效与条件子句丢失上下文两处缺陷。全量 **952/952** 测试通过，0 警告 0 错误。
- **T-08 持续伤害词缀接入（2026-12-30）**：`AffixStatCalculator` 新增 `DotDamageBonus` / `DotElementDamageBonus` / `DotExtraDamageBonus` 三行并纳入 `IsSpecialStatRow`；`CalculatorViewModel` 同步 `DetailStatKind`、`LinkedCalcRowMap` 与持续分组 `LinkedStat`（21 → 24 行）；`CalculatorComputation.Compute` 把 `input.CalcMode` 传入 `DotDamageCalculator.Calculate(..., calcMode)` 实现模式隔离；`MatchExtraDamageBonus` 排除标签含「持续」的额外词缀。数据全量扫描（`Data/*.json` 中「持续伤害」1437 处 / 880 唯一）：增伤形态 = 普通 `+N% 持续伤害`（含区间 `(162-183)%`、无符号 `10.5%`、`额外 36.5%` 等）、元素限定仅 `+9% / +18% 火焰持续伤害`（与 `+9% 召唤物火焰伤害` 同行的混合行）、额外 `额外 ±N% 持续伤害`（含光环技能 `额外 +16%~+45% 持续伤害`、`额外 -99%`）；其余为防御侧 `受到持续伤害`、收割 / 每秒伤害描述、条件 / 范围 / 占位 `#%` 文本。新增 `tests/TorchlightBuild.Core.Tests/DotAffixModeTests.cs` **21 项**（普通 +30% ×1.3 且直击模式行值 0 / 持续秒伤回基线、额外独立乘区与通用额外相乘、`+20% 伤害 + +30% 持续伤害 = +50%` 加算非相乘、火焰限定只作用火焰池 / 冰冷限定对烈焰之径无效 / 冰霜→冰冷归一化 / 混合行、条件·归属·描述文本排除 17 条样例、14 条真实词缀文本形态分类、区间取上限 + 天赋 3/3 点 + `额外 -99%` ×0.01 + 多条额外独立相乘、直击跃击与召唤火焰之灵秒伤不变）。全量 **1036/1036** 测试通过，0 警告 0 错误。


## 52. 词缀库三分类文档与「无需实现」机制（T-01，2026-12-30）

- **文件与生成链路（受版本控制，已固化）**：
  - `tools/affix_audit/AffixAudit.csproj` / `Program.cs`：词缀库参与检测分析器。`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release [输出路径]`；共 **66 组**计算上下文（在旧 63 组基础上新增 `CalcMode = Summon` 的召唤物专项：召唤机械警卫、召唤火焰之灵、召唤火焰之灵全状态），逐条把词缀放入列表后与空词缀基线的 `CalculatorComputation.Compute` / `SkillLevelResolver.Resolve` / `BlessingSegmentEvaluator.ComputeCaps` 序列化结果对比，任一上下文有差异即 `Participated = true`；6 条「基础特性新增基础特性槽位」固定 `special-slot-unlock` 特殊实现。默认输出 `tools/affix_audit/out/current_report.json`（UTF-8 无 BOM，输出目录 `out/` 已 gitignore，可随时重跑复现）及同名 `.meta.json`（上下数组数 / 总数 / 未实现数 / 生成时间）。
  - `tools/affix_audit/gen_affix_status.py`：唯一生成器。读取 `out/current_report.json` + `docs/词缀库/无需实现.json` + `tools/affix_audit/category_map.json` + `templates/unimplemented_intro.md` / `unimplemented_appendix.md`，生成两份同源文档：
    - `docs/词缀库/词缀实现状态.md`：总览（已实现 / 未实现 / 无需实现计数、占比、`sum == 5646` 校验）、按来源库分布表、`## 已实现` / `## 未实现` / `## 无需实现` 三节（表格列 `id | source | name | text | status | note`；已实现 note 为首次参与的上下文名或特殊实现标记，无需实现 note 为豁免原因）。
    - `docs/未实现词缀清单.md`（仓库根目录）：只列「未实现」类，保留判定口径 / 总体统计 / 机制类别分布 / 逐库清单 / 附录。
  - 重跑顺序：`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release` → `python tools/affix_audit/gen_affix_status.py`。旧 `tools/.cache/analyze_unimplemented` 与 `tools/.cache/gen_unimplemented_report.py` 被 `.gitignore` 忽略，不再是口径来源。
- **分类优先级**：无需实现（人工豁免）> 未实现（分析器判定未参与）> 已实现（至少 1 组上下文参与）。即使某条已参与，豁免后也归「无需实现」并从 `docs/未实现词缀清单.md` 移出。
- **人工豁免唯一入口**：`docs/词缀库/无需实现.json`（JSON 数组，字段 `id` 必填、`name?`、`reason` 必填、`added_at` 必填 `YYYY-MM-DD`）。用户指定「无需实现」时只追加该文件再重跑生成器；禁止手改两份生成文档。生成器校验：id 重复报错、id 不存在于分析器报告报错、缺 reason / added_at 报错，均以退出码 1 终止。
- **当前计数（2026-12-30，66 组上下文）**：共 **5646** 条 = 已实现 **4314**（76.4%）+ 未实现 **1332**（23.6%）+ 无需实现 **0**。按库未实现：追忆词缀 36 / 天赋词缀 188 / 装备词缀 473 / 高塔序列 40 / 传奇装备 552 / 追忆复苏 43。
- **相对 T-01 前基线（63 组上下文，未实现 1462 条，25.9%）**：净减 130 条。其中 133 条旧未实现词缀因 T-02~T-08 接入计算而参与（召唤物词缀经召唤模式上下文、`XX技能暴击伤害` 经标签暴击、`持续伤害` 经 T-08）；3 条原被通用「额外伤害」正则误判参与的持续条件词缀回归未实现（`talent.Goddess_of_Deception.c-24-0` 潜移默化、`talent.Psychic.c-24-0` 疾徐、`legendary.valeries-night-stroll.55440731`），因 T-08 要求通用额外伤害正则排除「持续」标签，这三条本身是条件词缀、不进入持续模式常驻增伤。
- **`category_map.json`**：原 1462 条未实现词缀的「主要机制类别」映射 + 上述 3 条补充（共 1465 条）；新增未实现词缀若不在映射中会按关键词回退并打印提示。


## 53. 计算模式白名单：直击 / 持续 / 召唤物（T-02，2026-12-30）

- **枚举与规则**：`src/TorchlightBuild.Core/Calculation/SkillCalcModeRules.cs` —— `DamageCalcMode { Hit = 0, Dot = 1, Summon = 2 }`；`DotOnlySkillIds` 精确 10 个（`Shadow_Swamp` 暗影之沼、`Path_of_Flames` 烈焰之径、`Mind_Control` 摄念夺识、`Flame_Jet` 烈焰释放、`Frost_Terra` 寒霜地面、`Wilting_Beam` 枯萎射线、`Black_Hole` 黑洞、`Voltaic_Ripple` 电光涟漪、`Thornfield` 荆棘之域、`Pyromania` 纵火（第八批 2027-01-01 按持续技能处理新增））；`SummonOnlySkillIds` 精确 8 个（`Summon_Machine_Guard`、`Summon_Spider_Tank`、`Summon_Grim_Phantom`、`Summon_Fire_Magus`、`Summon_Thunder_Magus`、`Summon_Frost_Magus`、`Summon_Rock_Magus`、`Summon_Erosion_Magus`）。API：`AllowedModes(Skill?)`（持续专属 → `[Dot]`；召唤专属 → `[Summon]`；其余含 null / 未知技能 → `[Hit, Dot]`）、`DefaultMode`（Dot / Summon / Hit）、`IsAllowed`、`IsDotOnly`、`IsSummonOnly`。**禁止按技能 tag / 描述文本推断模式**（如 `Summon_Machine_Guard` 带「持续」tag 仍只能选「召唤物」）。
- **Core 透传**：`CalculatorComputationInput.CalcMode`（默认 `Hit`）；`CalculatorComputationResult.CalcMode` 回显；`BuildState.SelectedCalculatorSkillIsPassive` 记录所选为被动召唤技能（`DamageLuck` 等按主动 / 被动行取值）；`DotDamageCalculator` / `SummonDamageCalculator` 均按 `CalcMode` 门控（持续专属词缀仅 `Dot`，召唤物计算仅 `Summon`）。
- **ViewModel / UI**：`CalculatorViewModel` 的 `AvailableCalcModes` / `CalcModeOptions` 随所选技能变化（`SkillCalcModeRules.AllowedModes`）；切换技能时若当前模式不合法回退 `DefaultMode`；手动选择非法值直接丢弃；`SelectedCalcMode` 变更写入计算输入并 `ScheduleRefresh`；`UpdateOutputGroupVisibility` 改用枚举比较；`_dotDpsStat` 仅 `Dot` 显示；持续分组 24 行、召唤物分组 9 行仅在各自模式出数，其余模式置 `--`。
- **技能下拉**：`ResolveSkillSelection` 在原有主动槽基础上，追加被动技能栏中属于召唤白名单的技能（5 个 `kind = Passive` 的魔灵技能，`isPassive: true`、种类徽标「被动」）；其他被动技能不进入下拉。等级按 `SkillLevelResolver.Resolve`（含 `+N 召唤技能等级` / 标签等级词缀）显示。
- **测试**：`tests/TorchlightBuild.Core.Tests/SkillCalcModeRulesTests.cs`（21 项：9 持续 / 8 召唤 ID 白名单与默认模式、`Summon_Machine_Guard` 仅 Summon、普通技能 `[Hit, Dot]` / 默认 Hit、null 与未知技能、白名单 ID 与 `skills.json` 名称一致、`Computation_EchoesSelectedCalcMode`）；WPF 冒烟记录见 T-09。


## 54. 召唤物数据与召唤物伤害计算（T-03 / T-04 / T-05，2026-12-30）

- **数据来源与抓取**：`tools/fetch_tlidb_summon_minions.py` 读取 `https://tlidb.com/cn/{SkillId}#Minion`（8 个召唤技能页 + 25 个召唤物技能子页），产出 `src/TorchlightBuild.Core/Data/summon_minions.json`（内嵌资源）。2026-12-30 抓取；每条含 `name` / `sourceUrl` / `fetchedAt` / `damageTypes` / `tags` / `maxCount` / `critValue` / `critDamage` / `levels`（1 ~ 60 级 hp / damage / armour 表，60 级表来自 Minion 页签）/ `minionSkills`（id / name / tags / castSpeed / attackSpeed / damageMultiplier / cooldown，如烈焰挥舞 110% · 1.25）。缺失字段为 null，不填猜测值。
- **加载模型**：`src/TorchlightBuild.Core/Summons/SummonMinionDatabase.cs` —— `SummonMinionDatabase.Default`（单例）、`SummonMinionDefinition`（`LevelAt(level)` 夹取、`DamageAt(level)`、`PrimarySkill = MinionSkills[0]`）。
- **召唤物模式判定**：`SummonDamageCalculator.Calculate(...)` 仅在 `SkillCalcModeRules.IsSummonOnly(selectedSkill.Id)` 且 Minion 数据存在时返回结果；`CalculatorComputation.Compute` 仅在 `CalcMode == Summon` 时调用并将 9 个召唤行并入 `StatResults`、结果记录 `Summon`；Hit / Dot 模式或非召唤技能 `Summon == null`、召唤行不生效。
- **计算公式（最小闭环，AGENTS 口径）**：
  - `召唤物基础点伤 = summon_minions.json 中该技能等级对应的 damage 值`（不读角色武器 / 角色技能面板；等级夹到 1 ~ 60）；
  - `主技能倍率 = PrimarySkill.DamageMultiplier`（缺省 100%）；`基础速度 = PrimarySkill.CastSpeed ?? AttackSpeed ?? 1.0`；
  - `普通伤害系数 = 1 + 召唤物伤害提高% / 100`；`额外伤害系数 = Π max(0, 1 + 各额外召唤物伤害% / 100)`；
  - `暴击值 = (Minion 暴击值 + 固定暴击值词缀) × (1 + 百分比暴击值提高%) × 额外暴击值乘区`，`暴击率 = clamp(暴击值 / 100, 0, 100)%`；`暴击伤害% = Minion 暴击伤害（默认 150%）+ 词缀暴击伤害%`；`暴击期望 = 1 + 暴击率 × (暴击伤害% / 100 − 1)`；
  - `数量 = max(1, 技能最大召唤数 MaxCount + 词缀「+N 召唤物数量上限」合计)`；
  - `单召唤物秒伤 = 基础点伤 × 主技能倍率% × 速度 × 普通伤害系数 × 额外伤害系数 × 暴击期望`；`召唤物秒伤 = 单召唤物秒伤 × 数量`。
  - **未建模（不臆造）**：页面未提供的乘区、召唤物自身独立技能循环 / 冷却、多个召唤物技能分别输出、召唤物攻速与施法速度的区分（统一取 CastSpeed 优先）。
- **9 个召唤行**（`CalcAffixStatRow`，全部在 `IsSpecialStatRow`）：`SummonBaseFlat` 召唤物基础点伤、`SummonSkillMultiplier` 召唤物技能倍率、`SummonSpeed` 召唤物速度、`SummonDamageBonus` 召唤物伤害加成、`SummonExtraDamageBonus` 额外召唤物伤害加成、`SummonCritChance` 召唤物暴击率、`SummonCritDamage` 召唤物暴击伤害、`SummonCount` 召唤物数量、`SummonDps` 召唤物秒伤。VM `DetailStatKind` / `LinkedCalcRowMap` / 召唤物分组 `LinkedStat` 同步 9 行。
- **词缀路由口径**：
  - 含「召唤物」分句只由 `SummonDamageCalculator` 收集：召唤物伤害%（含元素 / 物理限定，按 Minion `damageTypes` 匹配）、额外召唤物伤害%、召唤物攻击 / 施法速度%、召唤物暴击值、召唤物暴击伤害%、召唤物数量上限；条件分句（`若 / 每 / 当 / 周围 / 范围 / 至少 / 敌人…`）与排除关键字（`受到 / 转移 / 免疫 / 无法 / 持续 / 持续时间 / 技能范围 / 最大生命 / 生命 / 回复 / 抗性 / 穿透 / 移动速度 / 复活 / 冷却 / 范围`）不计入。
  - 角色侧 `AffixStatCalculator` 的 `IsExcludedClause(..., "召唤物")` / `ExtraDamageLabelApplies` / `CollectTaggedNormalDamageContributions` 排除保持不变（魔灵 / 智械 / 哨卫 / 幻影 / 宠物归属也不扩大）；直击 / 持续模式下召唤物词缀对所有角色输出行均为 0 / 不出现。
- **测试**：`SummonMinionDatabaseTests.cs`（4 项：8 个 ID 齐全、60 级表、`Summon_Fire_Magus` Lv20 = damage 300 / hp 4500 / crit 500 / 150% / maxCount 1 / 烈焰挥舞 1.25·110%、`LevelAt` 夹取）、`SummonDamageCalculatorTests.cs`（7 项：FireMagus 基线 DPS、词缀缩放、元素限定、数量、不影响角色直击 / 持续、仅召唤模式且召唤技能产出、条件词缀不计入 + `SummonAffixes_DoNotAffectCharacterHitDps` / `ConditionalSummonAffix_IsNotCounted` / `SummonResult_OnlyProducedInSummonModeWithSummonSkill`）。


## 55. `+N 英雄特性等级` 与标签限定 `XX技能暴击伤害`（T-06 / T-07，2026-12-30）

- **`+N 英雄特性等级`**：核查 `Data/*.json` 与 `AffixCatalogBuilder.Build()`（5646 条）确认词缀库仅追忆固有 3 条（`memory.origin/discipline/progress.inherent.trait-level`，文本均为 `+2 英雄特性等级`）；`heroes.json` 仅有 1 条 `〔仅服务端〕+1 非基础英雄特性等级`（服务端专用，不参与客户端计算）。已由 `MemoryState.TraitLevelFlat` → `MemoryState.TraitLevelBonus = TraitLevelBonusFromLevel(30/50 级各 +1) + TraitLevelFlat` → `BuildState.TraitRankFor`（45↔本源、60↔守己、75↔奋进；基础特性走 `BaseTraitLevelBonus`；clamp 到 `trait.MaxTier`）完整覆盖，**不新增通用词缀解析**（避免重复 +2）；`BuildAffixListBuilder` 特性分组与计算快照同源。
- **标签暴击伤害**：`AffixStatCalculator` 新增 `TaggedCritDamagePattern`（`[+-]?(N)% X技能暴击伤害`）、`TaggedCritDamageCharacterTags`（物理 / 火焰 / 冰冷 / 闪电 / 腐蚀；数据中无「冰霜」写法但代码做 冰霜→冰冷 归一化）、`TaggedCritDamageApplies`（只看 `Skill.HasTag`，**与技能实际造成伤害类型无关**）、`IsConditionalClauseBefore`（条件分句不计入）。命中后并入所选技能攻击 / 法术类型对应的 `AttackCritDamage` / `SpellCritDamage` 行（不新增 stat 行）；带「额外」前缀的变体进额外暴击伤害乘区；归属类标签（哨卫 / 魔灵 / 智械等）不进入角色暴击伤害；区间取上限、天赋 `n/m 点` 放大沿用通用规则。
- **测试**：`HeroTraitLevelAffixTests.cs`（6 项：本源 +2 只作用 45 特性、守己 / 奋进各自独立、30/50 叠加 +4 → rank 5 且 clamp 到 `MaxTier`、基础特性追忆只作用基础特性、追忆词条不进入 `AffixStatCalculator` 行、词缀库来源守卫仅 3 条追忆固有）；`TaggedCritDamageTests.cs`（25 项：物理攻击 / 法术分发表、五系标签 × 攻 / 法真实技能、灰烬之锤物理转火焰与闪电流星证明与造成伤害无关、冰霜归一化、与通用 / 攻击暴击伤害叠加、区间上限 65 + 天赋 3/3 点 ×3、额外乘区、4 种条件句不计入、哨卫归属不进角色暴击、未选技能 / 不匹配 0、真实追忆随机词缀集成、持续 / 召唤模式不变）。


## 56. 测试与验收基线（2026-12-30 T-01~T-09 收尾）

- `dotnet build TorchlightBuild.sln -v:minimal`：0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal`：**1036/1036** 通过（基线 952 + `SkillCalcModeRulesTests` 21 + `SummonMinionDatabaseTests` 4 + `SummonDamageCalculatorTests` 7 + `HeroTraitLevelAffixTests` 6 + `TaggedCritDamageTests` 25 + `DotAffixModeTests` 21 = 1036）。
- 词缀库三分类生成验收：重跑分析器 + 生成器可复现（66 组上下文 → 4314 / 1332 / 0 = 5646）；`无需实现.json` 临时加 1 条后重跑可正确移入「无需实现」且总数不变（已验后还原）；不存在 / 重复 id 报错退出。
- WPF 冒烟与 VM 级验证见 `docs/已完成任务.md` T-09.4 done_evidence。



## 57. 时空流逝 英雄特性实现（`Spacetime_Elapse`，2026-12-30）

- **确认口径（用户逐条确认）**：
  - 基础公式：`（扭曲时空 X% 记录伤害1 + 扭曲时空 X% 记录伤害2）×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间）= 特性增伤 M`，最终 `持续秒伤 ×（1 + M）`（M 为额外增伤，如 0.6 表示 +60%），仅对持续伤害有效。**2026-12-30 补充确认**：时空乱流基础持续 2 秒，公式须计入这 2 秒（在乱流项上 ×2），所有 ±% 乱流持续时间均以 2 秒为基数折算。记录伤害1 = 记录的持续伤害；记录伤害2 = 记录的收割 / 额外结算伤害。X% 取基础特性等级 30/35/40/45/50%，「时空加速 · 记录伤害提高」与「时空停滞 · 记录伤害提高」的百分比**直接加到 X% 上**（不在 X% 之外再乘）。「技能效果持续时间」直接使用现有「其他 · 技能效果持续时间」行（`CalcAffixStatRow.SkillEffectDuration.ResultValue`，不含扭曲时空 / 时空乱流自身持续时间）；扭曲时空自身持续时间不单独计入；时空乱流持续时间只进「时空乱流持续时间 = 2 秒 ×（1 + 额外%）」一项（不与技能效果持续时间重复计算）。45 / 60 / 75 节点与专属追忆复苏一并接入；时空加速层数、时空剧变覆盖率默认满层 / 100% 常驻，不提供配置项。
  - 总乘区：`spacetimeFactor =（1 + M）×（1 + 时空剧变 %）×（1 + 时空切割折磨 %）`；其中 `M =（X% × share1 + X% × share2）× sedFactor × turbulenceFactor`（`sedFactor = 1 + 技能效果持续时间% ÷ 100`，取「其他 · 技能效果持续时间」行 `ResultValue`；`turbulenceFactor` 见下）；因 `share1 + share2 = 1`，`M` 等价于 `X% ×（1 + 技能效果持续时间）× 2（时空乱流基础 2 秒）×（1 + 时空乱流额外持续时间）`。
  - 记录伤害 1 / 2 拆分：`share1 = clamp(1 ÷ 收割系数, 0, 1)`（不收割时 100%，收割系数 ≥ 1 时即 `1/收割系数`）；`share2 = 1 − share1`；行 `ResultSubText` 会显示实际占比与 `share1 + share2 = 1` 的拆分口径。
- **档位表**（`SpacetimeElapseTraitCalculator`，按特性 Rank 1~5，超过封顶 5 档）：
  - 基础 `1310001` 记录比例：30 / 35 / 40 / 45 / 50%；Rank ≥ 5 自带「人造月亮」：时空乱流额外持续时间 +25%。
  - 45 级 `1310011` 时空加速：每层记录伤害提高 5 / 6.5 / 8 / 9.5 / 11%，按 `AccelerateMaxStacks = 5` 层满层常驻 → +25 / 32.5 / 40 / 47.5 / 55%。
  - 45 级 `1310012` 时空剧变：独立乘区因子 `1 + 30 / 37 / 44 / 51 / 58%`（额外 +30~58% 增伤，不并入 X%），按 100% 覆盖率常驻。
  - 60 级 `1310021` 时空切割：满 3 层折磨时，每层 +5% 持续伤害 → `GameConstants.TormentDotDamagePerStackPercent × TormentMaxStacks × 折磨实际效果倍率`（基础 15%，`+80% 折磨效果` 时 27%），**不走配置项「角色 · 折磨」**，直接作为特性乘区 `(1 + 折磨%)`；同时向 `CalcAffixStatRow.DamageReduction` 注入减伤 `-10 / -14 / -18 / -21 / -24%`（`CustomLabel: 时空切割减伤`，见 `SpacetimeElapseTraitCalculator.BuildContributions` → `HeroTraitEffects`）。
  - 75 级 `1310031` 时空停滞：记录伤害提高 `+60 / 70 / 80 / 90 / 100%` 直接加到 X%；时空乱流额外持续时间 `-40 / -43 / -46 / -49 / -50%`（乘区因子 `max(0, 1 - N%)`）。
  - 75 级 `1310032` 时空膨胀：时空乱流额外持续时间 `+50 / 62 / 74 / 86 / 98%`（与时空停滞同组互斥，实际只能选一）。
  - 专属追忆复苏：`500201000`「致另一个时空的我」= 对扭曲时空中的敌人造成伤害时收割 1 秒持续伤害（同一目标 2 秒回复间隔）→ 平均每秒 `+0.5` 秒收割（`OtherWorldReapSecondsPerSecond = 0.5`，仅持续模式并入 `baseReapSeconds`，向 `DotBaseReapSecondsPerSecond` 加一条 `Flat` 贡献）；`500201100`「私人宇宙」= 时空乱流额外持续时间 `+40%`（`PrivateUniverseDurationPercent = 40`，乘入 `turbulenceFactor`）。
  - 乱流持续时间总因子：`turbulenceFactor = 2（TurbulenceBaseDurationSeconds，时空乱流基础 2 秒）×（1 + 私人宇宙 40%）×（1 + 人造月亮 25%）×（1 + 时空膨胀 N% 或 时空停滞 -N%）`（`normalDurationPercent` / `extraDurationFactor` 两个中间量，基础 2 秒为最外层乘区）。
- **代码接入**：
  - 新增 `src/TorchlightBuild.Core/Heroes/SpacetimeElapseTraitCalculator.cs`：常量 id、档位表、`TurbulenceBaseDurationSeconds = 2.0`、`SpacetimeElapseValues`（`IsActive` / 各 Rank / 两个复苏标记 / `BaseRecordPercent` / `AccelerateRecordPercent` / `StagnationRecordPercent` / `RecordPercent` / `TurbulenceDurationFactor`（含基础 2 秒）/ `UpheavalDotExtraPercent` / `CutDamageReductionPercent` / `OtherWorldReapSecondsPerSecond` / `TormentDotExtraPercent` / `Inactive`）、`Evaluate(HeroTraitSnapshot?, double tormentEffectFactor = 1.0)`、`BuildContributions`。`HeroTraitSnapshot.IsSpacetimeElapse` 判定英雄。
  - `HeroTraitEffects`：`snapshot.IsSpacetimeElapse` 时调用 `BuildContributions` 把时空切割减伤并入 `reduction`。
  - `CalcAffixStatRow` 新增 `SpacetimeElapseBonus`（`IsSpecialStatRow` 成员）；`CalculatorViewModel` 同步 `DetailStatKind.SpacetimeElapseBonus`、`LinkedCalcRowMap`、持续分组 `_dotStats` 第 25 行「时空流逝·特性增伤」（Tooltip 声明公式；持续秒伤 Tooltip 追加 `×（1 + 时空流逝·特性增伤）`）。
  - `DotDamageCalculator.Calculate(..., DamageCalcMode calcMode = DamageCalcMode.Dot, SpacetimeElapseValues? spacetime = null)`：持续模式且 `spacetime.IsActive` 时并入 `OtherWorldReapSecondsPerSecond` 到 `baseReapSeconds`；`continuousDps = weightedFlat × extraDamageFactor × reapCoefficient × aggravationExtraFactor × spacetimeFactor`；`BuildContinuousDpsRow` 追加 `；时空流逝·特性增伤 ×{factor}（仅持续模式）`；新增 `BuildSpacetimeElapseBonusRow`（`ValueText = Signed(net)%`、`ResultValue = net = (factor − 1) × 100`、`PercentTotal = net`、`ExtraFactor = factor`，非持续 / 非时空流逝 / 未生效时 `--`、`0`、`×1` 并提示）。
  - `CalculatorComputation.Compute`：调用 `DotDamageCalculator.Calculate` 前以 `SpacetimeElapseTraitCalculator.Evaluate(input.HeroTraits, statusSnapshot.Factor(StatusSnapshot.Torment))` 构建 `spacetime` 并透传 `calcMode: input.CalcMode`。
  - `HeroImplementation.ImplementedHeroIds` 追加 `"Spacetime_Elapse"`（已实现 8 个）。
- **边界 / 未建模**：时空加速层数、时空剧变覆盖率按满层 / 常驻（无配置项）；扭曲时空 / 时空乱流持续时间未建独立时间轴，只以 `TurbulenceDurationFactor`（含基础 2 秒）汇总；记录伤害 1 / 2 按收割占比拆分（等价于 `share1 + share2 = 1`），不逐次模拟收割时间轴；直击 / 召唤模式下该行显示 `--`、乘区 ×1；其他英雄该行恒为 `--`。
- **测试与验收**：新增 `tests/TorchlightBuild.Core.Tests/SpacetimeElapseTraitTests.cs` **12 项**（基础 Lv.1 `30% × 2 秒 = +60%` → 745.6 且仅持续模式生效、`TurbulenceBaseDuration_IsTwoSeconds_AndMultipliesRecordBonus`（基础 2 秒常量 / 乱流因子 ×2 / 私人宇宙 → 2.8 秒）、Lv1~5 档位含人造月亮与封顶（Lv5 `50% × 2 × 1.25 = 125%`）、技能效果持续时间行相乘（+30% → +78%）、人造月亮 / 时空膨胀加乱流（×2.25 / ×3.475）、时空停滞减乱流且加记录比例（×2.875）、时空加速 + 时空剧变独立乘区（×2.7 / ×2.528）、时空切割满 3 层折磨 15% 与减伤 −24% 及 `+80% 折磨效果` → ×2.032、追忆复苏 500201000 +0.5 秒收割 / 500201100 +40% 乱流（×1.84）、收割 2 秒时记录占比 50%/50%、非时空流逝英雄占位、`Evaluate` 口径与 `null → Inactive`）；`HeroImplementationTests` 同步（8 个已实现 / 其余 20 未实现）。全量 `dotnet build TorchlightBuild.sln -v:minimal` 0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal --no-build` **1048/1048** 通过（1036 + 12）。WPF 冒烟（`tools/.cache/t10_smoke`）：非时空流逝英雄持续分组 25 行且该行 `--`、英雄卡片「已完成」、切时空流逝后默认点亮 `1310001 / 1310011 / 1310021 / 1310031`（Rank 1 / 2 / 2 / 2）、烈焰之径持续模式下该行 `+188.71%`（X=132.5、乱流 ×1.14 = 2 × 0.57、折磨 +15%，与 `Evaluate` 独立重算一致）、切回直击模式该行回退 `--`、`CalculatorView` 渲染正常。


## 58. 部位限定防御词缀与局部防御结算（T-10 / R9，2026-12-30）

- **口径（A1~A4）**：
  - **A1**「防御值」= 护甲 / 闪避 / 护盾三系；「护甲值 / 闪避值 / 护盾值」只作用对应一系。
  - **A2**「从指定部位装备获得的护甲 / 闪避 / 护盾 / 防御值」等价于该部位装备的「该装备 +N%」（普通百分点，同局部池加算）：`护甲 / 闪避` 的「该装备 +N%」也改为分组局部结算，不再进入全局百分比 / 全局额外乘区。局部公式：`装备局部贡献 = 装备防御基础值 ×（1 + 局部普通% ÷ 100）× Π（1 + 局部额外% ÷ 100）`；最终 `=（基础 0 + 全局固定 + Σ装备局部贡献）×（1 + 全局普通% ÷ 100）× 全局额外乘区`。装备防御基础值 = 该装备 `+N 该装备护甲值 / 闪避值 / 护盾` 固定值（固有词条或同组固定词缀）。
  - **A3**「额外 …从部位获得」走局部额外乘区，同名 / 同类多条乘算；不进入全局 `ExtraFactor`。
  - **A4**「从所有防具获得」含盾牌（头部 / 胸甲 / 手套 / 鞋子 / 腰带 / 盾牌），排除项链 / 戒指 / 武器；「从武器获得」「从盾牌获得」按分组 `Category`（退回 `SourceBadge` 槽名；盾牌在 武器1 / 武器2 均可命中、武器不含盾牌）判定；区间取上限、天赋按 `TierBadge` 点数放大。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/SlotDefenseAffixes.cs`（`DefenseChannel` / `ScopedDefenseBonus` / `ScopedDefensePattern` / `Collect` / `IsTarget` / `IsShield`）；`BuildAffixGroup` 新增 `Category`（`BuildEquipmentGroup` 写入 `item.Definition.Category`）；`AffixStatCalculator.CalcDefenseRow` 统一护甲 / 闪避 / 护盾（含 `ShieldCalculator`）局部 + 全局累计并产出四卡明细（`装备基础值 / 该装备% / 该装备额外% / 从X获得` 自定义标签）；`ShieldCalculator.ShieldAffixContribution` 新增 `IsLocal`，局部贡献不再进入 `flatTotal / percentTotal / extraFactor`。
- **边界**：局部百分比 / 局部额外只放大本装备基础值；无对应部位装备时该词缀不生效（仍按普通贡献 0 计不显示）；`从所有防具获得` 不放大武器 / 首饰。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SlotDefenseAffixTests.cs` **13 项**（胸甲防御值 +40% → 护甲 280 / 闪避 140 / 护盾 70；与「+100% 该装备护甲值」相加 → 480；头盔局部不影响其他部位；盾牌护盾 / 防御值叠加；额外区间取上限 + 两条乘算且全局 `ExtraFactor == 1`；无装备不生效；所有防具 6 件 ×1.35 且排除项链 / 戒指 / 非盾武器；盾牌在 武器1 / 武器2 理论命中；区间上限 + `2/3 点` 天赋；戒指词缀命中 戒指1 / 戒指2）；`ShieldCalculatorTests.ScopedDefenseFromSpecificSlot_IsLocalToTargetSlot_NotGlobalPercent` 按新口径改写。


## 59. 专属「X% AA光环效果」精密优先（T-11 / R10，2026-12-30；2027-01-01 已被第 60 节精密同名规则取代）

- **口径（A5 / A6）**：`X% AA光环效果` 只对已装备的同名光环技能生效（`AA` 或 `精密 AA`）；两者同时装备时**只对 `精密 AA` 生效（精密优先）**；只装 `AA` 时只对 `AA` 生效；都未装备不生效。文本自身写「精密 XX光环效果」的形态与追忆复苏 `500204100~500204400`「魔灵之源 → 光环效果」不做（保持未实现，不写 `无需实现.json`）。
- **代码**：`AuraEffectBonus` 新增 `MatchesSkillName(modifier, skillName, equippedAuraNames)`（精密优先判定；`equippedAuraNames == null` 退回旧精确匹配）与 `SumForSkill(modifiers, skillName, equippedAuraNames)`；`BuildAffixList.BuildSkillGroups` 构造已装备光环名集合（被动行 `GetSkill` 含「光环」tag 的技能名，主动战吼等不在内）并传入。`MaxShield / ShieldCalculator / AffixStatCalculator` 的 `X% AA光环效果` 仍走 `AuraEffectBonus` 同一解析。
- **测试**：`AuraEffectBonusTests` 新增 3 项（`SumForSkill_WithEquippedAuraNames_PrefersPrecise_AndOnlyAffectsEquippedAura`、`Build_SpecificAuraEffect_WithBothNormalAndPreciseEquipped_OnlyScalesPreciseAura`、`Build_SpecificAuraEffect_WithOnlyNormalAura_ScalesNormalAura`；传奇「腐殖恩泽」T1 `+(120-140)% 腐蚀增幅光环效果` → 上限 140 → 实际效果 240%，同时装备普通 / 精密「腐蚀增幅」只放大精密行）。


## 60. 点燃 / 创伤 / 凋零概率三行（T-13 / R12，2026-12-30）

- **口径（A10 / A11 / A13 / A14）**：
  - 匹配词缀库全部概率词缀：专属 `+N% 点燃 / 创伤 / 凋零几率` + 通用 `+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率`（异常 / 伤害异常等价三项，一项通用同时加到三行）；区间取上限、天赋按 `TierBadge` 点数放大；普通百分点加算、**可超 100%（不封顶）**，基础为 0。
  - 排除：`避免 / 免疫 / 扩散 / 双倍 / 异常状态持续时间 / 换算型 / 额外层数 / 必定施加 / 触发类 / 兴奋屏障`；条件型 `对未点燃的敌人 +40% 点燃几率`（`talent.Warlord.n-6-3`）已按用户要求改列为无需实现词缀，不再计入概率合计（见第 63 节）。
  - 分句以「召唤物」开头（匹配前文本含「召唤物」）→ 召唤物侧，与角色侧**互不混算**；召唤物专属行只加对应一系，通用行加三行。
  - 显示：**所有模式显示**（直击 / 持续 = 角色侧合计；召唤物模式 = 仅召唤物侧合计，**不叠加角色概率**，A14）；三行 `ValueText` 形如 `140%`、`0%`。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/AilmentChanceCalculator.cs`（`AilmentChanceKind` / `AilmentChanceValue` / `AilmentChanceProfile` / `AilmentChanceResult.ForMode`）；`DotDamageCalculator.Calculate` 末尾写入 `CalcAffixStatRow.IgniteChance / BleedChance / WitherChance` 三行（四卡明细：基础概率 0% / 专属词缀 / 异常通用词缀 / 最终概率，`FormulaHint` 声明口径与排除项），经 `dot.Rows` 合并进 `StatResults`；`AffixStatCalculator.IsSpecialStatRow` 加入三行；`CalculatorViewModel` 同步 `DetailStatKind`、`LinkedCalcRowMap` 与持续分组（25 → **28 行**，新增「点燃概率 / 创伤概率 / 凋零概率」）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AilmentChanceTests.cs` **8 项**（专属 + 通用加算超 100% → `140%`；`+(12-15)% 攻击造成伤害型异常状态的几率` 取 15 且三行同加；区间 + 天赋 `2/3 点`；`对未点燃的敌人 +40% 点燃几率` 计入；7 条易误收文本为 0；召唤物条款只进召唤物侧、同行混合 3% / 6% 二选一；三行三模式均显示；召唤物可超 100%）。


## 61. 「核心 / 主动 / 被动技能被 N 级 XX 辅助」词缀（T-12 / R11，2026-12-30）

- **口径（A7 / A8 / A9）**：
  - 「核心技能」= 技能页主动第 1 行（`RowIndex == 0 && !IsPassive`）；「破击技能 / 战吼技能」按 `Skill.Tags` 含 `破击` / `战吼` 匹配；「前两个被动技能栏 / 后两个被动技能栏 / 所有被动技能栏」= 被动行 0~1 / 2~3 / 0~3。
  - 备注：词缀库无「主动技能被」「被动技能被」字样（只有「被动技能栏被」）。
  - **A8** 条件型与轮换型都做：`如果只装备了一个戒指，则核心技能被 N 级 … 辅助` → 装备页 `戒指1` / `戒指2` 槽恰好 1 件装备时生效（0 / 2 不生效）；`间隔 10 秒，轮流获得以下效果：A；B` → 按组数占比折算，每组覆盖率 = 1 ÷ 组数（2 组各 50%），该组各辅助数值效果 × 覆盖率（期望值），明细标注「轮换 50% 覆盖率」；`每隔 0.6 秒，触发一次核心主动技能` 不属于授予辅助，不做。
  - **A9** 同名辅助直接比较等级取高者：词缀授予与技能页辅助同 `support.Id` 时保留等级高者，不重复叠加。
  - 其他：`A 和 B` 拆两条（如「致盲和疾风投射」）；区间取上限；`精密 XX` 原名匹配；「高阶元素冲击」后缀匹配「元素冲击」。
- **有效辅助视图**：新增 `src/TorchlightBuild.Core/Skills/GrantedSupportAffixResolver.cs`（`GrantedSupportGrant` / `GrantedSupportTargetKind` / `Resolve(BuildAffixList)`（跳过「技能」页签；英雄特性分组行 `IncludeInCalculation == false` 仍纳入；戒指枚数按装备分组 `Category` 或 `SourceBadge` 判定）/ `ResolveTexts`）与 `src/TorchlightBuild.Core/Skills/EffectiveSupportResolver.cs`（`EffectiveSupport(Support, Level, Coverage, IsGranted, SourceText)` / `ResolveForSkill` / `ResolveForPassiveRow` / `ToSupportLevels` / `AppliesTo`）。`CalculatorComputation.Compute` 在技能页辅助经 `SkillLevelResolver` 解析后合并授予辅助得到 `effectiveSupports` 并分发给：`MultistrikeCalculator`（新增 `EffectiveSupport` 重载；旧 `(Skill,int)` 重载保留并按 A9 合并，不再沿用「同名手动一律无效」）、`SupportDamageResolver.Resolve`（新增 `EffectiveSupport` 重载：数值 × 覆盖率、投射物数量 × 覆盖率，明细标题「词缀授予 · XX」、徽标含「轮换 50% 覆盖率」）、`DamageLuck` 幸运文本、`TangleResolver.IsTangleSkill`、`PhantomResolver`、`SkillShotProfileResolver`、`SeethingSpiritCalculator`。`SupportDamageResolver.ResolveAuraSupportEffect` 新增 `EffectiveSupport` 重载；`BuildAffixList.BuildSkillGroups` 在构建技能分组前解析授予辅助，对每个被动行按 `ResolveForPassiveRow` 合并后放大该光环行的实际光环效果（如「后两个被动技能栏被 (31-40) 级精密 全神贯注辅助」）。
- **边界**：不写回 `SkillLoadout`、不占辅助槽、不影响能量 / 校验 / UI / 导出（`EffectiveAffixExporter` 仍只导出技能页配置）；`CalculatorViewModel.BuildMergedDamageBonusResult` 的纠缠技能判定改读有效辅助视图；高塔序列（`TowerSequenceAffixDatabase`）尚未进入 `BuildAffixList`，其 16 条「…被…辅助」词缀暂无法经词缀列表解析（需先接入高塔序列分组）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/GrantedSupportAffixTests.cs` **11 项**（目标范围 / 区间上限 / A 和 B / 精密名 / 忽略 `每隔 0.6 秒`；轮换 50% 覆盖率与叠加拆分；0 / 1 / 2 枚戒指条件（含仅槽位名识别）；核心 = 主动第 1 行与破击 / 战吼按 tag；同名取高 10 vs 20 → 20、30 vs 20 → 30 且不叠加；不写回技能页 / 能量不变、秒伤与额外伤害 / 投射物数量变化；轮换辅助数值 ×0.5 与常驻对照；授予法术纠缠 → 纠缠技能；被动栏前两个 / 后两个行隔离与光环效果放大；传奇「无首之冕」`Build` 集成；猫1 特性旧路径回归）；`MultistrikeTests.GrantedSupport_LevelTen_StillWorks_AndManualHigherLevelWins` 按 A9 更新（无手动辅助 110%，手动 Lv20 覆盖授予 Lv10 → 120%）。


## 62. R9~R12 收尾基线（T-14，2026-12-30）

- 词缀审计重跑（`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release` + `python tools/affix_audit/gen_affix_status.py`）：已实现 **4384** / 未实现 **1262** / 无需实现 **0**（合计 5646）；较基线 4314 / 1332 / 0 **+70 / −70**（追忆 198/36、天赋 839/175、装备 2091/443、高塔 78/33、传奇 1137/533、追忆复苏 41/42）。
- 全量 `dotnet build TorchlightBuild.sln -v:minimal` 0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal --no-build` **1089/1089** 通过（1078 + T-12 新增 11）。
- WPF 冒烟（`tools/.cache/t12_smoke` / `t10_smoke` 更新）：持续分组 25 → 28 行、三行全模式显示且 >100% 正常；部位防御词缀 → 护甲 / 闪避 / 护盾变化；专属光环效果 → 光环行放大；授予辅助 → 技能秒伤 / 辅助效果变化；`CalculatorView` 渲染正常（详见 `docs/工作档案/2026-12-30.md`）。


## 63. 战吼三行 / 元素持续伤害适配 / 召唤物火焰伤害适配 / 无需实现词缀（R13~R15，2026-12-30）


- **战吼三行（计算页「其他」分组）**：新增 `WarcryCooldownRecoverySpeed`（战吼技能冷却回复速度）、`WarcryEffect`（战吼技能的效果）、`WarcryMinEnemyCount`（战吼至少影响的敌人数量）。
  - 冷却 / 效果：`实际 = (100% + Σ 普通「+N% 战吼技能冷却回复速度 / 效果」) × Π(1 + 额外% ÷ 100)`，行值显示净增益（实际 − 100%）；区间取上限、天赋按 `TierBadge` 点数放大；`每释放一个不同的战吼…持续 N 秒（叠乘）` 按词面计入。
  - 至少影响敌人数：`Σ「+N 战吼至少影响的敌人数量」` 固定加值（区间取上限、天赋按点数放大）；影响上限默认 **8**，词缀列表包含核心天赋「大象无形」（`战吼技能的影响上限变为 2 倍`）时上限翻倍为 **16**；合计超过上限时不截断，`ValueText` 显示 `N（上限 X） 已超过上限`，明细说明超出值。
- **元素持续伤害适配**：`DotElementDamageBonus` 行按当前持续秒伤的元素持续池适配：`行值 = Σ（元素持续池 × 该元素持续伤害加成）÷ Σ 元素持续池`；不存在对应元素池的元素加成在行内显示 0%，仍不影响持续秒伤（如火焰持续技能带「+50% 冰冷持续伤害」）。持续秒伤公式仍按各元素池分别乘算。
- **召唤物火焰伤害适配**：`SummonDamageCalculator` 补充前缀写法 `召唤物 +N% 火焰伤害` / `召唤物额外 +N% 火焰伤害` 与「召唤物附加 X - Y 点<类型>伤害」直接点伤；仅当召唤物自身伤害类型（`summon_minions.json` 的 `damageTypes`）匹配时计入对应召唤物的召唤物伤害提高 / 基础点伤，再进入该召唤物秒伤；非匹配元素召唤物不受影响。
- **无需实现词缀（`docs/词缀库/无需实现.json`）**：`talent.Warlord.n-6-3`（对未点燃的敌人 +40% 点燃几率）、`talent.Warlord.n-5-2`（对被点燃的敌人造成火焰伤害时，造成火焰渗透）、`talent.Warlord.n-6-4`（额外造成 1 层点燃）；`AilmentChanceCalculator` 同步排除 `未点燃的敌人` 条件句。
- **测试**：新增 `WarcryAffixTests.cs`（5 项）；`SummonDamageCalculatorTests.cs` 增补前缀元素伤害 / 附加点伤 2 项；`DotAffixModeTests.cs` 增补元素持续伤害行适配断言；`AilmentChanceTests.cs` 条件句改为排除断言。全量 **1095/1095** 通过。
- **词缀审计（2026-12-30 重跑）**：已实现 **4408** / 未实现 **1235** / 无需实现 **3**（合计 5646）；未实现由 1262 降至 1235（净 −27：战吼 11 条 + 召唤物前缀 / 附加点伤等 16 条）；三份文档同源重生成。


## 64. 负面状态免疫十二行与 `+2 英雄特性等级` 核验（T-16，2026-12-30）

- **`+2 英雄特性等级`**：已由 T-06 / `MemoryState.TraitLevelFlat → BuildState.TraitRankFor` 实现（追忆固有词条只对追忆对应特性加等级：本源 ↔ 45 / 守己 ↔ 60 / 奋进 ↔ 75；基础特性只吃 0 号追忆）；本轮复核 `HeroTraitLevelAffixTests` 全部通过，未重复新增通用解析。审计侧已把 3 条 `memory.{origin|discipline|progress}.inherent.trait-level` 按「特殊实现：追忆绑定特性等级」登记（它们靠追忆槽位绑定生效，不是文本注入 BuildAffixList 的通用词缀），从「未实现」清单移入「已实现」。
- **免疫分组（计算页新增顶级分类「免疫」，共 13 行）**：冰结、冰封、瘫痪、击退、虚弱、减速、嘲讽、致盲、点燃、麻痹、凋零、创伤、诅咒。
  - 诅咒行：`免疫诅咒` → 完全免疫；`(-60--40)% 受到诅咒效果` / `-95% 受到诅咒效果` → 按最大降幅计入百分比（如 60% / 95%），多条合计 ≥ 100% → 显示「免疫」；`+N% 诅咒效果`（增强你施加的诅咒）与敌人受到诅咒不计入。
  - 分类口径：元素异常 = 点燃 / 冰结 / 冰封 / 麻痹；控制类状态 = 冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲；「免疫异常状态」= 元素异常 + 凋零 + 创伤；「免疫负面状态」= 全部 12 项。
  - 解析：`免疫X / 免疫X伤害` → 对应项完全免疫；`免疫元素异常状态` / `免疫控制类状态` / `免疫异常状态` / `免疫负面状态` → 对应组全部免疫；`+(a-b)% 几率避免元素异常状态`（区间取上限、天赋按 `TierBadge` 点数放大）→ 元素异常四项百分比避免；`每有 1% 有效腐蚀抗性，+1% 几率避免元素异常状态` → 按当前有效腐蚀抗性（`ResistanceCalculator` 的 `Erosion.EffectiveValue`）折算为百分比避免。
  - 显示：完全免疫或百分比避免合计 ≥ 100% → 行值显示「免疫」；否则显示百分比数值（如 `26%`）；无来源显示 `0%`。
  - 归属 / 条件：召唤物 / 魔灵 / 敌人归属不计入角色（「你和召唤物免疫…」按角色计入）；条件型免疫（拥有护盾 / 战意 / 祝福满层 / 引导溢出等）按词面计入并在公式提示说明；本免疫仅作展示，**不计入生存与秒伤**。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/ImmunityCalculator.cs`（`NegativeStatusKind` / `ImmunityStatusValue` / `ImmunityResult` / `Calculate` / `BuildRows`）；`AffixStatCalculator` 新增 12 个 `CalcAffixStatRow` 并列入 `IsSpecialStatRow`；`CalculatorComputation.Compute` 在 `ResistanceCalculator` 后调用并合并行到 `StatResults`；`CalculatorViewModel` 新增 `DetailStatKind` 12 项、`LinkedCalcRowMap` 映射与「免疫」顶级分组。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/ImmunityCalculatorTests.cs`（7 项）：完全免疫与通用分组、百分比合计 / 区间上限 / 天赋点数 / 100% 显示「免疫」、召唤物与敌人归属排除及「你和召唤物」计入、有效腐蚀抗性折算、诅咒行（免疫诅咒 / 受到诅咒效果 / 最大降幅 / 100% 显示免疫 / 不计入施加诅咒）、13 行名称与默认 0%、不影响 DPS / 生存值。全量 **1102/1102** 通过。
- **词缀审计（80 组上下文：新增纽带 / 资源 / 恢复 / 灵药 / 真实之焰 / 诅咒 / 狂风 / 护甲等核心天赋专项）**：已实现 **4700** / 未实现 **830** / 无需实现 **116**（合计 5646）。
- **生存新增两行（T-27）**：`受伤缓冲`（Σ「+N% 受伤缓冲」，排除敌人受伤缓冲与最近条件词缀）与 `几率避免伤害`（Σ「+N% 几率避免伤害」+ 迷踪 25% × 迷踪效果，上限 100%）；几率避免伤害计入承伤 / EHP 避免伤害乘区；全量 **1142/1142**。
- **哨卫技能暴击（T-26）**：`+N% 哨卫技能暴击值` 与 `+N% 哨卫技能暴击伤害` 仅当所选技能带「哨卫」标签时计入对应攻击 / 法术暴击率与暴击伤害；非哨卫技能不计入；全量 **1139/1139**。
- **核心天赋批量实现（T-25，2026-12-30 用户逐条确认）**：已实现潜移默化、灰烬装甲、火上浇油、真实之焰、生命通道、逃脱大师（仅 +1 偏斜层数）、合力、聚气凝神、养精蓄锐、近在眉睫（满 5 层）、疾徐（默认敌人加剧满）、在劫难逃（仅诅咒来源）、卑劣（按配置页怪物点燃 / 创伤 / 凋零计数）、结界、对症下药、赋能（仅魔灵）、纽带全量机制（配置页纽带 / 纽带层数；初始上限 3 层，每层 +40% 召唤物伤害 / +10% 速度；含领主 / 侵略如火等纽带词缀）、炙手可热（默认满 10 层）、狂风（补审计上下文）；同构武装本次跳过，众志成城移入无需实现；配置页新增怪物被点燃 / 创伤 / 凋零、最近消耗魔力、已封印魔力 / 生命、纽带 / 纽带层数。
- **计算页补充行与异常伤害（T-24）**：其他新增击退距离 / 破击蓄能回复速度 / 斩击几率 / 诅咒效果 / 灵药每秒充能进度；生存新增伤害优先抵扣魔力；召唤物新增每秒统御值 / 强化技能使用几率 / 魔灵终极技能冷却回复速度 / 魔灵终极技能伤害 / 魔灵终极技能异常伤害；异常伤害（普通 / 额外 / 加深）仅作用于创伤 / 点燃 / 凋零三类异常持续池；「每 6 点智慧，+1 点魔力」按当前智慧折算固定魔力；召唤物生命自然回复速度与「+1 一次能够放置的哨卫数量」移入无需实现；全量 **1123/1123**。
- **哨卫技能词缀（T-23）**：技能标签含「哨卫」时计入「哨卫伤害」（普通增伤池 / 额外乘区）与「哨卫技能释放频率」（速度行）；哨卫速度由释放频率控制，不直接吃攻击/施法速度；拥有核心天赋「同频共振」时攻击哨卫计入攻击速度、法术哨卫计入施法速度（并含其额外 +25% 哨卫伤害）；哨卫技能不激活法术迸发、不乘连续攻击倍率；全量 **1115/1115**。
- **其他新增两行（T-22）**：计算页「其他」分组新增 `恶兆累计效率`（(100% + 普通提高) × 额外乘区，行值净增益）、`恶化几率`（百分点合计、区间取上限、天赋点数放大、不封顶）；排除额外层数 / 恶化伤害 / 恶化持续时间等文本；全量 **1111/1111**。
- **纠缠伤害（T-21）**：纠缠技能判定唯一为「技能被法术纠缠（Spell_Tangle）辅助」（`TangleResolver.IsTangleSkill` 不再按技能 tag 判定；2027-01-01 起改为法术技能模式「纠缠」判定，见第 68 节）；`+N% 纠缠伤害` 进入普通增伤池、`+N% 纠缠伤害加深` 进入独立乘区，仅对纠缠技能生效；审计新增 `p1-tangle-supported` 上下文后 `talent.Goddess_of_Knowledge.n-3-3`、`equipment.wand.suffix.140322780`、`equipment.tin-staff.suffix.140121780` 转入已实现。
- **其他新增两行（T-20）**：计算页「其他」分组新增 `魔灵之源效果`、`贯注速度`：统计对应词缀合计（区间取上限、天赋按点数放大、额外乘区独立相乘），并计入当前所选技能有效辅助（技能页辅助 ∪ 词缀授予辅助）中的「被辅助技能 +N% 提供的魔灵之源效果」（魔灵之友 / 精密 超能共生 / 精密 魔灵之友等）与「被辅助技能 +N% 贯注速度」（贯注强化等），按辅助有效等级与轮换覆盖率折算；全量 **1106/1106**。
- **已实现未移除排查（T-19）**：新增 3 组部位专项上下文（胸甲 / 头盔 / 盾牌目标装备 + 基础防御值）后，8 条部位限定防御词缀（`从胸甲 / 从头盔 / 从盾牌 / 从所有防具获得…`，含 3 条盾牌后缀与高塔序列）从「未实现」移入「已实现」；另将依赖 `BuildAffixListBuilder` 才能观测的 5 条专属光环效果（4 条腰带腐蚀 + 腐殖恩泽）与 2 条被动光环行授予辅助（无首之冕）按特殊实现登记。
- **无需实现追加（T-17）**：用户指定 28 条负面状态 / 触发类词缀移入无需实现（天赋 22 条 + 装备腐蚀手套 6 条：无法被打断、格挡回复、保留 1 点生命、获得战意 / 迷踪 / 坚韧 / 攻击激进 / 强硬 / 灵动、位移速度转换、返还延伸、麻痹施加 / 闪电渗透、法术迸发 / 纠缠触发护盾充能与聚能、施加软弱、低护盾充能等）。
- **无需实现追加（T-18）**：用户指定 26 组词缀文本 + 所有「获得…祝福」词缀移入无需实现，共新增 **79** 条（未实现 71 条 + 已实现 8 条；其中「获得…祝福」39 条，含祝福层数由配置页控制口径）；`无需实现.json` 共 **110** 条。剩余相关未实现：`免疫诅咒`（2 条，不在本次 12 项列表）、`魔灵免疫元素伤害`（召唤物伤害免疫）、`memory_revival.500204500`（溢出避免元素异常转换机制）。

### 法系纠缠（T2）回归与击中伤害规则

- 击中秒伤用转化加权后的参考点伤加上未加成点伤乘共用普通增伤，避免两部分交叉相乘。明细使用每个元素的 NormalFactor。此规则更新上文的普通增伤口径。
- 聚能默认自动跟随上限。旧档明确保存层数时按手动值读取并限制到当前上限，新档保存 AutoFocusStacks。亢奋以 ExcitementStacks 指定，0～8 层。
- 近处排除远距上限和近处无敌人的加成。冰封增伤要求勾选冰结且冰结值至少 100。织梦者的法术元素增伤只作用于法术的火、冰、电。未定宿命基础效果只适用于已装契灵的空槽。
- 测试 BenchmarkETests 直接导入仓库模板，覆盖保存、距离、冰封边界、聚能与亢奋。生产代码不依赖模板名称或目标秒伤。


## 60. 2027-01-01 计算页调整 / 移动速度显示 / 精密同名规则 / 封印转化

- **计算页行移动与无关属性开关删除（App）**
  - 将「光环效果 / 魔力封印补偿 / 技能效果持续时间 / 冷却回复速度 / 灵药技能效果 / 充能点数上限」6 行从普通模式「其他」分组移到增益模式「增益」菜单（`CalculatorViewModel.BuildBuffItems()` 固定包含这 6 行，`其他` 分组不再包含；6 行 VM 仍常建以承接 `LinkedCalcRowMap` 结果与明细）。
  - 删除 `CalculatorViewModel.IsShowingIrrelevantStats` 与 `CalculatorView.xaml` 的「是否显示无关属性」CheckBox；`BuildHitItems()` 固定显示全部行（攻击 / 法术暴击与攻速、凋零 / 点燃 / 创伤伤害），`OutputRowVisibility` 删除 `ShouldShowAttackDamage / ShouldShowSpellDamage / ShouldShowSpecialDamage`，`SkillSelectionHint` 文案同步。
- **移动速度显示**：`CalculatorViewModel.FormatMoveSpeedDisplay` 最终百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%（如 `0%（6.5米/秒）`、`20%（7.8米/秒）`）；ToolTip 与明细副文案同步。
- **精密技能同名规则（Core / `Skills/SkillNameRules.cs`）**：精密技能（名称以「精密 」开头）与非精密同名技能视为同一技能，享有同一套效果，仅技能自身词缀数值不同；对同一技能生效的词条对其精密版本同样生效（反之亦然）。规则按名称去掉「精密 」前缀比较（不能用 id 前缀——普通「精准投射」id 为 `Precise_Projectiles`，精密版为 `Precise_Precise_Projectiles`）。
  - `AuraEffectBonus.MatchesSkillName` 改为精密同名匹配（原「A5 精密优先」作废：同时装备普通与精密时两者都享受同一套专属光环效果；传入已装备集合时仍要求该技能本身已装备）。
  - `ManaSealCalculator` 专属补偿标签匹配改用 `SkillNameRules.LabelReferencesSkill`（精密 法术增幅 / 精密 狂猛 等可吃「法术增幅 / 狂猛 魔力封印补偿」）。
  - `SkillSupportRules.CanSupport` 绑定目标辅助（华贵 / 崇高）改为目标 id 相同或与绑定技能同名（精密同名兼容）。
- **封印转化（Core / `ManaSealCalculator` + App 技能页通知）**
  - 修复 `SupportCompRegex` 不匹配「被辅助技能额外 -65.25% 魔力封印补偿」（`额外` 在数值前）的问题：兼容「额外」在前 / 在后两种语序并按额外乘区计入；`convertToLife` 识别「魔力封印被替代为生命封印 / 替代为生命封印」，该被动技能按最大生命结算生命封印（`ReservedLife`）且不再保留魔力（`ReservedMana` 为 0）。
  - 修复技能页选辅助 / 清空辅助 / 改辅助等级未调用 `BuildState.NotifySkillsChanged()` 导致计算页不刷新；计算页采集被动技能与辅助技能封印数据时改用 `SkillLevelResolver` 有效等级（含「+N 辅助技能等级」）。
  - 测试：新增 `ManaSealConversionTests`（5 项：封印转化 Lv.20 额外 -65.25%、精密被动、精密 封印转化 -50.5%、按等级变化、普通节流不转换）与 `SkillNameRulesTests`（5 项）；`AuraEffectBonusTests` 按精密同名规则更新并新增同时装备两者都放大；`OutputRowVisibilityTests` 删除旧显隐断言。
  - **验证**：全量 **1215 项**测试通过，Release 构建 0 警告 0 错误。未提交 git、未发布 EXE。

## 65. 魔灵技能模式 / 统御值与召唤物数量 / 强硬层数上限 / 移动类词缀（2027-01-01）

- **魔灵技能模式**：`MagusSkillMode { Normal, Enhanced, Ultimate }`（`Calculation/MagusSkillMode.cs`，显示名 普通 / 强化 / 终极）。`SummonMinionDatabase.IsMagus`（Minion 标签含「魔灵」）与 `FindSkill(mode)`（按「基础技能 / 强化技能 / 终极技能」标签取技能；普通缺失回退 `PrimarySkill`，强化 / 终极缺失由调用方回退基础技能）。`SummonDamageCalculator.Calculate(..., MagusSkillMode magusMode, int summonCount)`：
  - 魔灵按模式取对应技能的 `damageMultiplier` 与 `castSpeed / attackSpeed`（如火焰之灵：普通 烈焰挥舞 110% / 1.25，强化 烈焰暴燃未标倍率回退 110% / 1.25，终极 熔火升腾 637% / 0.67；寒冰之灵：110% / 300% / 2064%）；基础点伤仍取 Minion 表，非魔灵恒按普通。
  - `+X% / 额外 +X% 魔灵强化技能伤害和强化技能造成的异常伤害` 只在强化模式计入；`魔灵终极技能伤害和终极技能造成的异常伤害` 只在终极模式计入；`魔灵技能伤害`（含「赋能」额外 +100%）全部模式计入。`SummonSkillMultiplier` 行文本与公式提示按当前模式显示。
  - 计算页技能模式下拉对魔灵技能显示「普通 / 强化 / 终极」，对投射物技能仍显示「1 个投射物 / 所有投射物」；`CalculatorComputationInput.MagusSkillMode` 透传。
- **统御值阈值增伤**：`至少拥有 N 点统御值时，智械召唤物额外 +X% 伤害`（仅 `def.Tags` 含「智械」）与 `至少拥有 N 点统御值时，召唤物额外 +X% 伤害`（全部召唤物）；阈值区间（如 `(70-80)`）取上限，`统御值 ≥ 阈值` 时 X% 以额外乘区独立相乘（智械另有原有基础增伤 `× (1 + 3% × 统御值)`，不变）；贡献标签「统御值智械增伤 / 统御值召唤物增伤」。
- **召唤物数量词缀**：
  - `具有 N 个召唤物时，额外 +X% 召唤物伤害`（阈值区间取上限，`召唤物数量 ≥ 阈值` 生效）；`每拥有一个召唤物，额外 +X% 召唤物伤害，最多 N 层`（层数 = min(召唤物数量, N)）；均进额外乘区，贡献标签「召唤物数量 / 召唤物数量 ×N 层」。
  - 配置页「召唤物状态」新增「召唤物数量」输入框（`BuildState.SummonCount` 0~99、`ConfigViewModel.SummonCountText`、`BuildDataTransfer` 快照 `summonCount`，`CalculatorComputationInput.SummonCount` 透传）。
- **强硬层数上限**：`CalcAffixStatRow.FortitudeCap`（`IsSpecialStatRow`），`AdditionalStatCalculator` 按 `基础 3 + Σ「+N 强硬层数上限」`（区间取上限、天赋按点数放大）生成行；计算页生存分组位于「偏斜层数上限」之后，`DetailStatKind.FortitudeCap` 映射。该行展示用，实际减伤仍由配置页强硬层数在双击 / 生存计算中折算（不变）。
- **移动类词缀**（`Calculation/MovementAffixCalculator.cs`，`MovementAffixEffects` / `Evaluate(list, isStationary, isMoving, selectedSkill)`）：用户口径「只要勾选对应的停止移动 / 正在移动配置即视为生效，无需计入移动距离条件」，两项都未勾选直接返回 `None`；触发等级区间取上限并按技能数据 `TextAt(level)` 夹到最高级（主动 21 级）取文本数值：
  - 静止时触发瞄准（`isStationary` 且文本含「静止时」+「瞄准」）：`Aim` 文本 → 投射物 / 射线技能额外 +36% 伤害与 +36% 异常伤害（Lv21）分别乘入 `DpsCalculator` 的额外乘区与 `DotDamageCalculator` 异常额外乘区（仅对投射物 / 射线技能）；`-16% 攻击和施法速度` 对所有技能作为速度惩罚通过合成贡献注入 `AffixStatCalculator`。
  - 开始移动时触发迅疾之风（`isMoving` 且「开始移动时」+「迅疾之风」）：`Brisk_Wind` 文本 → `+2780 闪避值` 注入闪避行；`+8% 移动速度 × 上限 3 层`（24%）注入移动速度行。
  - 移动时触发石肤术（`isMoving` 且「移动时」+「石肤术」）：`Stoneskin` 文本「吸收 吸收70%受到的伤害」→ 承伤系数 `1 − 70% = 0.30`（`MovementAffixCalculator.StoneskinAbsorbRegex` 兼容重复「吸收」前缀），乘入 `CalculatorComputation` 的击中承伤因子（`statusProfile.HitTakenFactor`）。
  - 每移动 4 米获得 1 层偏斜（`isMoving`）：直接 `+层数` 到 `deflectionStacks`，不计算移动距离、不区分间隔。
  - 移动时每秒回复 5% 护盾（`isMoving`）：`最大护盾 × 5%` 计入 `RecoveryCalculator` 每秒护盾回复并追加贡献，`ShieldRegenPerSecond` 行明细同步。
  - 管线：`CalculatorComputationInput.IsMoving`，`Compute` 统一评估后传给 `AffixStatCalculator.Calculate(..., movement)`（合成贡献注入）、`DpsCalculator`、`DotDamageCalculator`、`RecoveryCalculator` 与偏斜 / 石肤术承伤。
- **无需实现**（`docs/词缀库/无需实现.json` 共 193 条）：新增 7 条——`+(8-12)% 几率造成双倍创伤伤害`（十字弩腐蚀 1）、`收割时，获得一层折磨`（力 / 敏 / 智手套腐蚀 3）、`+(46-50)% 几率避免法术伤害`（力 / 敏 / 智靴子前缀 3）。
- **词缀审计**：`tools/affix_audit/Program.cs` 的 `Ctx` / `Make` 新增 `isMoving / summonCount / magusMode` 并增 5 组上下文（共 102 组）；重跑后 已实现 5081 / 未实现 372 / 无需实现 193（合计 5646）。
- **测试**：`MagusModeAndMovementAffixTests`（9 项）覆盖魔灵三模式倍率速度、强化 / 终极词缀模式隔离、统御阈值（智械 / 全部召唤物、区间上限）、召唤物数量阈值与每召唤物叠层上限、召唤物数量夹取与快照往返、强硬层数上限行、移动类词缀按勾选生效与组合计算接入；全量 **1224 项**通过，Release 0 警告 0 错误。

## 66. 新状态（入定 / 王权 / 樊笼）与 2027-01-01 新增词缀 / 未实现清单同义统一（2027-01-01）

- **三个新状态（可在配置页勾选并按层数配置）**：`Calculation/LayerStateCalculator.cs` 的 `LayerStateSnapshot(MeditationEnabled=true, MeditationStacks=5, SovereigntyEnabled=true, SovereigntyStacks=10, CageEnabled=true, CageStacks=4)`，`Default` 为满层、`None` 全关；计算层输入 `CalculatorComputationInput.LayerStates` 缺省 `None`（不破坏存量基准），配置页默认勾选满层（`ConfigView.xaml` / `ConfigViewModel` / `BuildState` 6 个字段 / `BuildDataTransfer` 快照 6 个可空字段）。
  - 入定：每层连续攻击伤害递增 +10%（与「连续攻击伤害递增」同池相加，`MultistrikeCalculator`），每层额外 -5% 受到伤害（加算 `1 − 0.05 × 层数`，并入 `SurvivalValueCalculator` 的 `mAll`），上限 5 层。
  - 王权：每层额外 +1% 引导技能伤害（仅所选技能带「引导」标签时生效，`DpsCalculator` 与 `DotDamageCalculator` 引导技能池），每层额外 -1% 受到伤害（加算，`mAll`），上限 10 层；用户口径「配置页层数直接生效」，第 3 条词缀（引导获层）不自动改层数（审计登记 `special-config-layer-state`）。
  - 樊笼：每层冷伤额外 +14%、受到的持续伤害额外 -7%，**每层独立乘区叠乘**（`1.14^层数` / `0.93^层数`），上限 4 层；作用范围：冷伤额外乘区（`DpsCalculator` 冰冷元素 / `DotDamageCalculator` 冰冷池）、持续承伤 `mDot`。
- **新增/调整词缀（`LegendaryAffixResolver` 统一解析等级型与转换型词缀，数值一律读 `SkillDatabase` 技能文本，区间取上限）**：
  - 等级型诅咒：`你受到 N 级炽热诅咒`（视为自身承受火焰伤害提高）/ `周围 N 米内敌人受到 N 级蚀骨之寒诅咒`（敌人受到冰冷伤害提高）/ `哨卫周围 8 米的敌人受到 40 级胆怯诅咒`（敌人受到击中伤害提高）；读 `Scorch` / `Biting_Cold` / `Timid` 文本换算，`CurseDamageResolver` 计入对应承伤乘区。
  - `你拥有 N 级烈焰充能` → 读 `Charged_Flames` 额外火焰伤害%；`触发 N 级狂猛战吼` → 读 `Fearless_Warcry` 每影响一个敌人额外挥斩技能伤害 / 异常伤害 × 上限 8 层，仅「挥斩」技能生效（命中进额外乘区、异常进 `DotDamageCalculator` 异常额外乘区）。
  - `技能范围的增加和减少的 N% 同样作用于投射物速度`：按「技能范围」行普通提高% × N% 计入投射物速度行，并纳入 `CalculateGaleProjectileSpeedPercent` 狂风口径（狂风再按 60% 转额外投射物伤害）；`对于投射物速度的加成的 N% 同样作用于投射物伤害` 取值同狂风（含范围转速度），但加到普通增伤池（`DpsCalculator` 贡献「投射物速度转普通伤害」）。
  - `造成点燃时，扩散点燃，并额外 N% 周围的敌人所受到的点燃伤害`：计入异常池点燃的额外乘区（`DotDamageCalculator`）。
  - `至少拥有 N 点闪避值时，暴击值增加 M`：闪避行达标时以固定暴击值加入法术 / 攻击暴击值行；暴击值正则支持「火焰/冰冷/闪电/腐蚀法术暴击值」「攻击和法术暴击值」「暴击值和暴击伤害」（后者同时计入暴击值%与暴击伤害%，并跳过「每 N% 攻击格挡，+X% 暴击值和暴击伤害」转换文本避免重复）。
  - `未拥有屏障时，额外 N% 护甲`（`CharacterBarrier=false` 时入护甲额外乘区）；`+(30-50)% 地面技能持续时间` 与技能效果持续时间加算；地面蓄能恢复速度支持「固定为默认值的 N%」锁定（`DotDamageCalculator`）。
  - `智械召唤物造成伤害时，淘汰生命值低于 N% 的敌人`：按 `100/(100-N)-1` 折算为召唤物侧独立额外乘区；`额外 N% 智械召唤物伤害` 仅对「智械」标签召唤物生效。
  - `如果装备了鞋子，额外 N% 伤害和召唤物伤害` 与 `灵药技能持续期间，额外 N% 伤害和召唤物伤害`：同「伤害和召唤物伤害」共享短语，角色侧计入 `ExtraDamageBonus`（额外乘区），召唤物侧计入 `SummonDamageCalculator` 额外乘区（鞋子需 `LegendaryAffixResolver.HasEquippedBoots`）。
  - `击中时，施加火焰渗透 / 施加的点燃替换为烧灼`：被点燃敌人时四系抗性（火 / 冰 / 电 / 腐蚀）各 -30%（用户确认口径）；`被点燃的敌人额外提高 N% 火焰抗性`：被点燃时敌人火焰抗性 +N；`轰炸技能击中时，使敌人 N% 元素抗性，上限 K 层`：按满层 K 计入火/冰/电抗性。
  - `每 N% 法术迸发充能速度，法术迸发释放的技能额外 M% 击中伤害，最多 K%`：按充能速度 ≥ 阈值层数折算（`SpellBurstCalculator`）。
  - `来自被诅咒敌人的伤害额外 -N%`（有诅咒源时入 `mAll`）；`对被诅咒敌人的伤害额外 +N%` 走既有条件额外增伤；`周围 N 米内敌人受到 N 级苦痛纠缠诅咒` 纳入诅咒源判定（与不祥 / 蚀骨之寒 / 胆怯一致）。
  - `[结界] 附加 N% 已封印魔力的护盾 / 已封印生命的护盾`：`ShieldCalculator` 从词缀文本统一解析（核心天赋「结界」与传奇装备同口径，核心天赋无文本时回退 13%）。
  - 「至少有 N 点属性时，附加 / 法术附加 / 攻击附加点伤」统一由 `BasicFlatDamageCalculator.ExtendedFlatPattern` 按属性阈值 / 每点属性折算（修复通用「附加」与「法术附加」口径不一致；`AffixFlatPattern` 跳过带属性条件前缀的匹配）。
  - `+(45-50)% 你和周围友军移动速度` 计入移动速度行（同「N% 移动速度」口径）。
- **未实现清单同义统一**：`docs/未实现词缀清单.md` 与审计报告交叉核对，将上述同描述词缀统一为同一解析口径后重跑审计与 `gen_affix_status.py`：已实现 **5150** / 未实现 **222** / 无需实现 **274**（合计 5646；审计上下文 `p2-high-attributes`、`p2-aggravation-effect` 等，共 112 组）。其余未实现条目经核对为独立机制（战意 / 迷踪 / 永恒 / 侵蚀 / 收割 / 加剧值达到上限等当前未建模），非重复描述。
- **测试**：新增 `NewStateAndAffixTests`（17 项：三状态公式 / 默认与上限、王权仅引导与樊笼仅冰冷及承伤接入、诅咒等级换算、狂猛战吼仅挥斩、烈焰充能、火焰渗透四系 -30%、智械淘汰、装备鞋子 / 灵药共享短语、地面持续时间与友军移速、闪避阈值暴击值、未拥有屏障护甲、法术迸发换算、技能范围→投射物速度→狂风与投射物速度→普通伤害、属性阈值附加点伤、暴击值和暴击伤害短语与格挡转换不重复、结界已封印护盾、苦痛纠缠诅咒源）；全量 **1241 项**测试通过，Release 构建 0 警告 0 错误。

## 67. 计算页菜单配置重构（2027-01-01）

- **配置基线**：`docs/计算页设计.md`（21 个菜单 / 173 个行位，含每行实现落点、同名行复用规则、新增行口径、未实现占位行与旧行移除展示清单）。后续调整菜单顺序、增删行或移动行，先改该文档再按文档实现 / 核对代码。
- **菜单结构（`CalculatorViewModel` 构造函数）**：按文档顺序构建 21 组：核心(9) / 攻击(16) / 法术(16) / 持续(19) / 生存(17) / 生存状态(5) / 其他(11) / 法术迸发(3) / 纠缠(3) / 恶化(4) / 连续攻击(5) / 伤害异常(10) / 地面(3) / 投射物(6，第五批新增「射线条数」) / 战吼(3) / 光环&魔灵(4) / 灵药(3) / 冰结&麻痹(4) / 召唤物(13) / 魔灵(6) / 免疫(13)。
- **同名行**：伤害加成 / 额外伤害加成（攻击、法术、持续）、双倍几率（攻击、法术）、护甲穿透 / 抗性穿透（攻击、法术）、投射物速度（其他、投射物）、魔灵数量上限 / 魔灵之源效果（光环&魔灵、魔灵）等跨菜单共用同一 VM 实例；攻击与法术的「基础五系伤害、基础暴击值、暴击率、暴击伤害」按菜单口径各自独立（基础点伤分别为攻击公式 / 法术公式，暴击分别为 Attack / Spell 行）。持续菜单「怪物抗性穿透」与攻击 / 法术「抗性穿透」同数据源但不同名（独立 VM 映射同一 `ResistancePenetration` 行）。
- **改名**：秒伤→每秒击中伤害；持续秒伤→持续伤害秒伤；承伤→玩家承伤；减伤→额外减伤；伤害优先抵扣魔力→伤害抵扣魔力；生命/魔力/护盾每秒回复→生命回复/魔力回复/护盾回复；魔灵最大数量上限→魔灵数量上限；持续五系点伤→持续伤害、基础创伤/点燃/凋零点伤→基础创伤/点燃/凋零伤害（行值只显示基础点伤，不乘层数上限）；基础每秒收割时间→基础每秒收割；伤害异常概率 / 层数上限 / 持续时间三组行名统一为点燃 / 创伤 / 凋零，通用持续时间为异常状态（明细 tooltip 区分概率 / 层数上限 / 持续时间）。
- **新增行（`CalcAffixStatRow` 21 个专项行 + `IsSpecialStatRow`）**：
  - 每次击中伤害（`HitDamage`）：基础点伤 × 全部每击适配倍率（`DpsResult.HitDamage`，含暴击期望、霰弹有效命中倍率、承伤、额外乘区、连续攻击伤害递增等；不含每秒频率与恶化秒伤），未选技能或召唤物模式显示 `--`；每秒击中伤害（`TotalDps`）= 每次击中伤害 × 每秒频率（`DpsResult.FrequencyPerSecond` = 速度 × 连续攻击频率倍率，即平均每轮攻击次数 ×（1 + 连续攻击攻速%））；连续攻击改为拆分为每击倍率（`AverageCountFactor`）/ 频率倍率（`DamageMultiplier ÷ AverageCountFactor`）分别注入 `DpsCalculator`（`multistrikeHitFactor` / `multistrikeFrequencyFactor`）；恶化秒伤不再计入 `TotalDps`，单独列示。
  - 护甲穿透 / 抗性穿透：取 `MonsterMitigationResult.ArmorPenetrationPercent` / `ResistancePenetrationPercents[1..4]`（火/冰/电/腐）。
  - 攻击速度加成 / 额外攻击速度加成 / 攻击基础暴击值 / 法术基础暴击值：`AffixStatCalculator.BuildMenuDerivedRows` 从已结算的 AttackSpeed / AttackCritChance / SpellCritChance 行派生（专项行，由 `CalculatorComputation.AddMenuConfigRows` 并入 `combinedStats`；不进入 `AffixStatCalculator.Calculate` 的非专项行结果）。
  - 法术迸发层数上限 / 额外增伤、纠缠附身数量 / 数量最大上限 / 额外增伤、连续攻击 5 行、每层麻痹额外增伤、幻影数量：由 `CalculatorComputation.AddMenuConfigRows` 从 `SpellBurstResult` / `TangleSnapshot` + 纠缠同调 / `MultistrikeResult` / `ParalysisSnapshot` / `PhantomSnapshot` 填充；连续攻击 5 行在不可连续攻击技能时显示 `--`。
  - 占位行：每层蓄能额外伤害、灵药技能持续时间 → 行值固定 `未实现`，不可点击（`PlaceholderMenuStat`），Core 同样返回 `未实现`。
- **旧行移除展示**：击中菜单（基础点伤旧分组、凋零/点燃/创伤伤害、怪物护甲减伤、怪物抗性、旧连续攻击综合行）、Other/持续等旧行仅在普通菜单隐藏，计算逻辑与 VM 保留；增益模式「增益」菜单保留原有行（光环效果、魔力封印补偿、灵药技能效果、魔灵之源效果同时在普通菜单展示）。移除清单见配置文档第六节。
- **测试**：新增 `MenuConfigRowsTests`（12 项：击中伤害、护甲/抗性穿透、派生攻速与基础暴击值、攻击/法术双口径基础点伤、法术迸发两行、纠缠三行、连续攻击五行与不可用 `--`、每层麻痹额外增伤、幻影数量、两行 `未实现` 占位）；`DotDamageCalculatorTests` / `ExtendedFeatureTests` 更新异常点伤只显示基础点伤断言，`RecoveryCalculatorTests` 更新回复行改名断言；全量 **1251 项**通过，Release 0 警告 0 错误。

## 68. 技能模式：连携 / 破击 / 法术三模式（2027-01-01）

> 用户要求（原文）：「现在增加技能模式，  连携技能有平均，终结模式， 破击技能有普通，破击模式，法术技能有普通，纠缠，迸发模式。 法术技能的计算方式调整， 普通： 正常模式，无特殊，不计入纠缠，迸发词缀 纠缠： 法术认为是纠缠法术， 计入纠缠词条和纠缠数量增伤 迸发： 法术认为是迸发，计入迸发额外增伤和配置页迸发频率，施法速度不再计入」
> 经确认口径：连携 = 三段平均 / 仅终结（全中累加）；破击 = 面板倍率 / 消耗蓄能增益 + 满层全中；迸发 = 频率替代速度并去重（不再叠加旧「触发次数 × 层数 × 乘区」理论收益）；多标签技能合并为一个下拉、选项为各维度组合；法术模式适用于全部法术主动技能（117 个，增益计算模式不显示）。

- **枚举与判定**（`Calculation/SkillModeRules.cs`）：`ComboSkillMode { Average, Finisher }`、`BreakSkillMode { Normal, Break }`、`SpellSkillMode { Normal, Tangle, Burst }`；`SkillModeRules.IsComboSkill`（标签含「连携」）、`IsBreakSkill`（「破击」）、`IsSpellSkill`（`Kind == Active && HasTag("法术")`，被动 / 辅助不适用）。`CalculatorComputationInput` 末尾新增 `ComboSkillMode / BreakSkillMode / SpellSkillMode`（默认 Average / Normal / Normal）。
- **连携技能**（`ComboSkillResolver`）：按当前等级 `TextAt` 切「连携起手1 / 连携起手2 / 连携终结」三段：起手2「总共造成 N 次伤害」×N；终结「每消耗 1 点连携点，额外造成一次伤害，至多额外造成 M 次」按 min(连携点, M) 次；「每消耗 1 点连携点，额外生成一个分身，上限 M 个」+「分身的霰弹效应衰减系数为 D%」按 min(连携点, M) 个 × (1 − D%) 累加；连携终结技增幅（技能自带「该技能 +N% 连携终结技增幅」+ 词缀 / 辅助「调息」等外部增幅）按 ×（1 + 连携点数量 × 增幅% ÷ 100）作用于终结段（2027-01-01 连携说明更新：连携点取「连携」菜单「连携点」行，默认 2 点；旧口径按上限次数与 ×(1 + N%) 已替换，见第 83 节）；固定点伤技能（如流焰炎蛇引「造成 403-672 法术物理伤害」）各段按 100% 计。平均 =(起手1+起手2+终结)/3，终结 = 终结段。解析值为「等效绝对倍率」，`CalculatorComputation` 换算为相对面板倍率的因子（等效倍率 ÷ 面板倍率，复用 `BasicFlatDamageCalculator.ParseMultiplier`）再乘入，不重复放大。
  - Lv20 倍率表（连携点 2 点、技能自带增幅 +30%）：碎月弧光斩 502 / 83×6=498 / 100×(1+2)×(1+2×0.3)=480 → 平均 493.33%、终结 480%；流焰炎蛇引 100 / 100 / 100×(1+2×0.3)=160 → 120%、160%；疾风裂地斩 407 / 407 / 407×1.6=651.2 → 488.4%、651.2%；分身灵爆斩 406 / 406 / 127×(1+2×0.3)×(1+2×0.3)=325.12 → 379.04%、325.12%。
- **破击技能**（`BreakSkillResolver`，按技能 ID 解析当前等级文本，普通模式返回中性）：跃击 每次加成 +20% × 最多 20 次 = +400% 技能增伤（按普通增伤池加算，`DpsCalculator` 的 `skillModeNormalDamagePct`，贡献 CustomLabel「技能模式」）；灰烬之锤 (猛击 369 + 投射物 3 发按衰减 70% 590.4 + 爆炸 3×369) × (1+215%) = 6509.16%（因子 17.64）；寒霜破击 4 波叠乘 1+1.3+1.69+2.197 = 6.187；充能猛击 猛击 438×(1+5×70%) + 电场 10 跳×22 = 2191%（因子 2191/438）；野蛮冲锋 野蛮打击 570×(1+90%) = 1083%（因子 19）；震撼大地 227+1135 = 1362%（因子 6）。其余破击技能视为与普通相同。倍率因子乘入基础点伤面板倍率。
- **法术技能模式**：
  - 普通：正常结算；不再因为装备「法术纠缠」（`Spell_Tangle`）辅助自动视为纠缠（旧逻辑删除）；不进入纠缠词条 / 纠缠加深 / 附身数量乘算 / 纠缠同调，也不计入迸发词缀。
  - 纠缠：视为纠缠法术（`isTangleSkill = clock || (IsSpellSkill && SpellSkillMode == Tangle)`，追迹冰矢时钟仍视为纠缠），复用原纠缠全链路（纠缠伤害普通增伤 / 额外纠缠伤害 / 纠缠伤害加深独立乘区 / 每有 1 个激活纠缠放大 / 附身数量乘算 / 纠缠同调）。
  - 迸发：速度改用配置页「每秒迸发触发次数」（`DpsResult.SpeedKind = "迸发频率"`、`SpeedContributions` 为单条说明，施法速度不再计入），元素额外乘区 × `法术迸发上限层数 × (1 + 迸发专有增伤%)`（层数或专有增伤为 0 时该乘区为 0），贡献 CustomLabel「法术迸发」；全局旧「法术迸发理论收益」（`SpellBurstCalculator.BuildGainContribution` 注入 `AffixStatCalculator` 的 ExtraDamageBonus / 五元素乘区）已删除，`AffixStatCalculator` 不再使用 `spellBurstTriggersPerSecond` 参数（保留仅兼容签名）。
- **App（`CalculatorViewModel` / `CalculatorView.xaml`）**：`SkillModeOption` 扩展为五维度记录（`Mode / MagusMode / ComboMode / BreakMode / SpellMode`），`SkillModeOption.Build(projectile, magus, combo, break, spell)`：单维度返回该维度选项（显示名不变：1 个投射物 / 所有投射物、普通 / 强化 / 终极、平均 / 终结、普通 / 破击、普通 / 纠缠 / 迸发），多维度返回笛卡尔积组合（显示名用「 · 」连接，如「所有投射物 · 纠缠」「平均 · 迸发」「1 个投射物 · 破击」），0 维度返回空列表。`ApplySkillModeKind` 按所选技能刷新 `IsComboSkill / IsBreakSkill / IsSpellSkill` 与选项并收敛当前模式（不在新选项内则回到首项）；`ShowSkillModeSelector` = 任一维度适用且计算模式非增益（Buff 模式隐藏）。`CalculatorComputationInput` 透传三个模式；`BuildMergedDamageBonusResult` 的 `isTangleSkill` 改为法术技能且模式为纠缠或追迹冰矢时钟。配置页迸发频率说明与计算页「技能模式」下拉 ToolTip 同步更新。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/SkillModeTests.cs`（9 个测试方法 / 17 个用例：规则分类与显示名、连携 4 技能 Lv20 倍率表与绝对倍率替换、平均 / 终结 DPS 比、破击 6 技能倍率与普通增伤表、破击倍率与蓄能增伤 DPS、法术普通忽略纠缠 / 迸发词缀、法术纠缠生效且不计迸发、法术迸发速度 / 层数 × 专有乘区 / 施法速度不计入且不视为纠缠、非法术技能忽略模式）；`TangleSystemDamageTests` / `SpellBurstCalculatorTests` / `BenchmarkETests` 按新口径更新（模板主技能带「法术纠缠」辅助按 `SpellSkillMode.Tangle` 结算；删除旧迸发理论收益与辅助自动视为纠缠的断言）；`tools/affix_audit` 的 `Ctx` 新增 `SpellSkillMode` 并把 `p1-tangle-supported` 改为 `SpellSkillMode.Tangle`，审计维持 已实现 5150 / 未实现 222 / 无需实现 274。全量 **1268 项**测试通过，Release 0 警告 0 错误。

## 69. 条件词缀配置开关与未实现词缀清理口径（2027-01-01）

> 用户要求（原文）：「开始实现未实现词缀清单.md，拿不准的问我」；追问确认：条件类→「新增配置项开关/层数」；触发技能类→「统一登记『无需实现』」；英雄限定追忆复苏（16 条）→「限定特性的先留着」；非战斗机制类→「有些需要实现 有些不需要， 查一下计算页里使用了哪些词缀，使用到的实现」。

- **配置项（配置页「条件」区块）**：7 个勾选（生命未满 `/` 魔力未满 `/` 护盾未满 `/` 法术迸发充能中 `/` 最近释放激发 `/` 生命或护盾≥50% `/` 最近释放核心）+ 「周围敌人数量」（0~99，默认 1）；均由 `BuildState` 保存、导出/导入快照与 `CalculatorComputationInput` 透传，未勾选（默认）时对应条件词缀不参与计算、审计与计算输出同空词缀基线。
- **条件词缀判定口径**：祝福类复用 `BlessingSegmentEvaluator`（层数上限/阈值/每层放大/拥有即生效）；「已损生命/护盾回复」按 `RegainLostPoolRatio`（80%）折算；区间词缀统一取均值（召唤/持续伤害类）或上限（速度/冷缩类）；「每层任意祝福」计数 = 已勾选聚能 + 坚韧 + 灵动层数之和，超过上限层数截断；「每 1 点迷踪值」按 `BlurMaxPoints`（100）放大且需勾选迷踪状态。
- **无需实现判定口径（`docs/词缀库/无需实现.json`，优先级最高）**：① 触发/替换技能（计算页不模拟触发技能）；② 事件触发（命中/击败/闪避/受击/消耗/濒危/叠层）；③ 非战斗（侵蚀、追忆槽位、资源数值）；④ 机制特效未建模；⑤ 「拥有 N 级技能」光环未接入；⑥ 计算页无对应指标；⑦ 技能栏位/槽位条件。**例外**：英雄限定追忆复苏 16 条留在未实现清单，不豁免也不实现。
- **当前审计结果**：126 组上下文，已实现 5187 / 未实现 40 / 无需实现 419（合计 5646）；未实现 40 = 英雄限定 16 + 待后续 24。

## 70. 基础伤害行显隐（2027-01-01）

> 用户要求（原文）：「所有基础伤害相关行，如果基础伤害为 0，且存在同菜单下其他基础伤害不为 0. 则隐藏」。

- **规则**（`Calculation/CalculatorBaseDamageRules.cs`）：同一菜单内的基础伤害相关行整组判定——组内存在至少一行基础伤害 ≠ 0（绝对值 > `1e-9`，与 `BasicFlatElementResult.HasValue` 一致）时，所有 0 值基础伤害行隐藏、非 0 行显示；组内全部为 0 或未选择技能 / 无结果时全部显示。`VisibleFlags(IReadOnlyList<double>)` 返回逐行显示标记，`IsRowVisible(value, hasNonZeroSibling)` 单行判定。
- **适用范围（按菜单分组、组内互相判定）**：攻击 1–5 行（基础物理 / 火焰 / 冰霜 / 闪电 / 腐蚀伤害，取 `BasicFlatAttack` 五系 `FinalValue`）、法术 1–5 行（同左，取 `BasicFlatSpell`）、持续 1–8 行（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续伤害 + 基础创伤 / 点燃 / 凋零伤害，取 `_statResults[DotPhysicalFlat ~ DotWitherFlat].ResultValue`）。召唤物「召唤物基础点伤」为菜单内唯一基础点伤行（无同组其他行，恒显示）；「每次 / 每秒击中伤害」为倍率结算后的最终伤害，不属于基础伤害行。
- **App（`CalculatorViewModel`）**：`_attackGroup / _spellGroup / _dotGroup` 改为字段并保留完整行列表 `_attackGroupItems / _spellGroupItems / _dotGroupItems`，持续 8 行 VM 登记为 `_dotBaseFlatStats`（`DotBaseFlatRows` 对应行枚举）；新增 `ApplyBaseDamageRowVisibility()`、`ReadBasicFlatValues()`、`ApplyBaseDamageRowVisibilityToGroup()`（可见集合变化时才 `UpdateItems`，保留分组实例与折叠状态），在 `UpdateOutputGroupVisibility()` 中调用；根节点汇总按过滤后的行数统计。隐藏仅影响菜单列表展示，行 VM、计算逻辑与明细弹窗保留。
- **文档**：`docs/计算页设计.md` 总则第 7 条、第二节「基础伤害行显隐（2027-01-01，行级规则）」、第三节图例下适用范围说明、第八节代码落点、第九节变更记录。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/CalculatorBaseDamageRulesTests.cs` 8 项；离屏 WPF 冒烟新增基础伤害行断言（法术直击仅显示基础冰霜伤害、攻击直击仅显示基础冰霜伤害、持续注入火焰点伤仅显示火焰持续伤害、全 0 时 8 行全显）；全量 **1313 项**测试通过，Debug / Release 0 警告 0 错误。

## 71. 计算页百分比显示口径（2027-01-01）

> 用户要求（原文）：「计算页所有百分比显示的时候都要和移动速度一样，去掉最基础的 100%」。

- **规则**（`Calculation/CalculatorPercentDisplay.cs`）：展示时对结果含基础 100% 的百分比行统一换算为净百分比 `ResultValue − 100%`（不修改 `ResultValue` / `PercentTotal`，与移动速度「保留内部实际值、展示净百分比」口径一致）。
- **适用行**：核心 · 技能范围（普通角色口径，基础 100%；召唤物模式合并行来自「召唤物技能范围」已是净增益，不二次扣减）；攻击 / 法术 · 暴击伤害与召唤物 · 召唤物暴击伤害（结果含基础 100%，基础暴击伤害 150% 显示为 50%）。
- **不适用**：本身已按净增益计算的效果类行（基线 0%）、原始几率 / 抗性 / 减伤 / 比例行、倍率 / 加成类数值（召唤物技能倍率、每层麻痹额外增伤、法术迸发额外增伤等）；移动速度由 App 层单独格式化为「净百分比（米/秒）」。
- **App（`CalculatorViewModel`）**：`ApplyResults` 回填 `LinkedCalcRowMap` 行值时调用 `CalculatorPercentDisplay.FormatValueText`；`ApplyStatAffixDetail` 明细结果卡同步显示净百分比并在副标题说明「结果 = 最终值 − 基础 100%」；对应行 tooltip 同步更新。
- **文档**：`docs/计算页设计.md` 总则第 8 条、第二节「百分比显示口径（2027-01-01，去掉最基础的 100%）」、第三节对应行说明、第八节代码落点、第九节变更记录。
- **测试与验证**：新增 `tests/TorchlightBuild.Core.Tests/CalculatorPercentDisplayTests.cs` 5 项；离屏 WPF 导出核对 6 个场景值；全量 **1318 项**测试通过，Debug / Release 构建 0 警告 0 错误。

## 72. 暴击伤害数值显示调整（2027-01-01 追加）

> 用户要求（原文）：「暴击伤害数值显示调整，暴击伤害基础显示为 150%」。

- **调整**：第 71 节的「去掉最基础的 100%」规则从三行暴击伤害（攻击 / 法术「暴击伤害」、召唤物「召唤物暴击伤害」）上撤销——这三行恢复原始口径显示，基础暴击伤害 150% 显示为 `150%`，不扣基础 100%；`ResultValue` / `PercentTotal` 与计算逻辑不变。当前仅普通角色口径「技能范围」仍按 `ResultValue − 100%` 显示（召唤物模式合并行不二次扣减）。
- **实现**：`Calculation/CalculatorPercentDisplay.cs` → `RemovesBaseHundred` 只判定 `SkillRange`（`BaseLabel == "基础技能范围"`）；`CalculatorViewModel` 同步三行 tooltip 与 `ApplyResults` / `ApplyStatAffixDetail` 注释。
- **测试**：`tests/TorchlightBuild.Core.Tests/CalculatorPercentDisplayTests.cs` 用例改为 `CritDamageRows_KeepRawDisplay_BaseIs150Percent`；全量 **1318 项**通过。
- **文档**：`docs/计算页设计.md` 总则第 8 条、第二节「百分比显示口径」、第三节行说明、第八节代码落点、第九节变更记录。


## 73. 技能自带词缀（2027-01-01 首批，22 个主动技能）

> 用户要求（原文）：「读 D://TorchlightBuild 项目，开始实现未实现技能库文档里的技能词缀。计算页计算的时候要代入选的技能自带的词缀效果」。

- **解析器**：`Calculation/SkillInnateAffixResolver.cs`。仅 `SkillKind.Active`，按 `skill.TextAt(level)` 逐行 trim 后整行匹配（不跨行、不取子串），返回 `SkillInnateAffixResult`（`Entries` 为 `(SkillInnateEffect, StatAffixContribution)` 列表；`Sum(effect)` 为百分点合计、`Factor(effect)` 为 `Π max(0, 1 + v/100)`）。带条件 / 触发前提的行不匹配；`Precise_*_Focus` 等被动即使文本含「该技能额外 +4% 伤害」也不解析（非主动）。
- **支持行**：`该技能[额外] ±N% 攻击速度 / 施法速度`；`该技能额外 ±N% 冷却回复速度`；`该技能[额外] ±N% 伤害`；`该技能[额外] ±N% 持续时间`；`该技能 ±N% 技能范围`；`该技能[额外] ±N% 创伤 / 点燃 / 凋零伤害`；`该技能 ±N% 创伤 / 点燃 / 凋零几率`（尾注仅接受「，且附加 X - Y 基础 Z 伤害」且异常类型一致）；`该技能附加 X - Y 基础 创伤 / 点燃 / 凋零伤害`（均值）；`对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度`；斩击几率不在解析器内，由 `AdditionalStatCalculator` 按 `selectedSkillText` 匹配 `该技能 ±N% 斩击几率`。
- **代入**：`CalculatorComputation` 解析一次 `skillInnate` 透传给 `AffixStatCalculator`（攻速 / 施展速度 / 冷却回复 / `DamageBonus` / `ExtraDamageBonus` / `SkillRange` / `SkillEffectDuration` 合成贡献；`AttackSpeed` 行结算前按 `MoveSpeed` 行总加成换算额外攻速并封顶）、`DpsCalculator`（额外伤害独立乘区 + 明细贡献）、`DotDamageCalculator`（异常附加点伤 / 异常几率（仅角色侧）/ 对应异常持续池额外伤害，仅持续模式生效）、`AdditionalStatCalculator`（斩击几率）。`ExtraDamageBonus` 行的合成贡献只用于展示与持续侧 `extraDamageFactor`，直击侧由 `DpsCalculator` 逐元素乘入，避免与 `ComputeExtraDamageByElement` 重复。
- **覆盖**：22 个主动技能（跃击 / 旋风斩 / 闪现 / 火箭跳 / 充能猛击 / 双重突刺 / 凋零刺击 / 侵蚀弹 / 燃烧射击 / 不竭弹雨 / 野蛮冲锋 / 集中上膛 / 瞬闪弓 / 迅影奔袭 / 螺旋击 / 陷落之罪 / 不祥 + 旋风斩 / 专注斩 / 暴走巨刃 / 烈焰斩 / 冰凌斩 / 月华斩 斩击几率）；`tools/gen_unimplemented_skills_md.py` 的 `IMPLEMENTED_SELF_AFFIX` 与 `docs/未实现技能库.MD` 同步标注。
- **测试**：`tests/TorchlightBuild.Core.Tests/SkillInnateAffixTests.cs` 21 项；全量 **1339 项**测试通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/计算页设计.md` 第二节「技能自带词缀」/ 第八节 / 第九节；`AGENTS.md` 第 27 节；`docs/功能现状.md`；`docs/当前进度.md`。


## 74. 位移技能不计算 DPS；防护 / 诅咒 / 激发复核（2027-01-01）

- **位移技能（带「位移」标签，11 个）**：`Calculation/SkillCalcModeRules.cs` 新增 `MovementTag` / `IsMovementSkill` / `IsMovementSkillById`；`DpsCalculator` 新增 `NoDpsForMovement(skill, hint)`（`HasSkill=false`、`TotalDps=0`、`EmptyHint` 含「位移」）；`CalculatorComputation.Compute` 对位移技能直接返回该占位结果，技能自带词缀仍进属性行；`CalculatorViewModel` 计算页 `--` 与位移专用提示。`Speed_Phantom`（激发 + 位移）AllowedModes 仍为「增益」。
- **防护技能**：`Items/BuildAffixList.cs` 的 `BuildSkillGroups` 增加 pass 3（徽标「防护」），`EffectiveAffixExporter.alreadyInGlobalList` 同步；`AffixStatCalculator.MatchExtraDamageBonus` 过滤 `label` 含「受到」的项 → 减伤只进 `DamageReduction / HitDamageReduction / DotDamageReduction`，不进 `ExtraDamageBonus`。
- **诅咒技能**：`Calculation/CurseDamageResolver.cs` 的 `CurseDamageTakenResult` 按类型分乘区（通用 / 击中 / 物理 / 火焰 / 冰冷 / 闪电 / 腐蚀 / 持续），`ApplyFactor` 支持复合标签；`DpsCalculator` 逐元素取 `Physical/Fire/Cold/Lightning/Erosion + Hit` 因子，`DotDamageCalculator.Calculate(..., curseDotTakenFactor)` 仅在 `CalcMode == Dot` 时乘入持续秒伤；`AilmentChanceCalculator.CurseSkillChancePattern` 解析「被诅咒的敌人被击中时 +N% 几率创伤 / 被点燃 / 凋零」。
- **激发技能**：维持既有机制（技能页「激发」分组 → 词缀列表 → 属性行 / 额外伤害乘区），未改变口径。
- **测试**：`tests/TorchlightBuild.Core.Tests/SkillLibraryAuditTests.cs` 40 项；全量 **1379 项**通过，Debug 构建 0 警告 0 错误。
- **文档**：`AGENTS.md` 第 28 节；`docs/计算页设计.md`；`docs/功能现状.md`；`docs/当前进度.md`；`docs/未实现技能库.MD`（重生成）。


## 75. 创想鬼才：大特性 / 小特性分组（2027-01-01）

- **规则**：创想鬼才（逃脱者 宾，`Creative_Genius`）的 12 个可选特性分为大特性与小特性，**同等级大特性可选 1 个、同等级小特性可选 1 个**（互不排斥，可同时生效）：
  - 大特性（4）：45 灵感狂潮；60 思维领域 / 危机创造；75 思想风暴。
  - 小特性（8）：45 超音速协议 / 超防护模组；60 妙手巧得定律 / 妙想熵增法则 / 妙想自动程式；75 多元耦合方程 / 超载共鸣猜想 / 应急灵感投递。
- **分组**：`Hero.ChoiceGroups` 按 `(RequiredLevel, Category)` 分组，创想鬼才形成 45/60/75 × 大/小共 6 组；每组内同组互斥替换。大 / 小特性等级仍由对应需求等级追忆决定（45 本源 / 60 守己 / 75 奋进，同等级两组共用同一追忆）。唯一候选组（45 灵感狂潮、75 思想风暴）自动选中且不可取消；其余多候选组默认选第一个。
- **容量**：非树状 `PointsTotal` = 已由追忆激活的分组数（创想鬼才全追忆 = 6，仅本源 = 2，本源 + 守己 = 4）；界面「已激活 X / 7」= 基础特性 1 + 6 组。
- **数据变更**：12 个特性写入 `category: major / minor`；原 75 级「灵光跃迁」（820032）不在清单内已移除（旧 BD 中的该 id 导入时忽略）。
- **验证**：`HeroTraitSelectionTests` 5 项（分类分组、选点替换、追忆 / 等级门槛、导出导入往返）；`tools/.cache/trait_category_smoke` 离屏冒烟 45 项通过；全量 1383 项测试通过。


## 76. 技能自带词缀第三批：同名词缀共用实现（2027-01-01）

- **解析器**：`SkillInnateAffixResolver.Resolve(Skill? skill, int level, double extraGuideStacks = 0)`，仅 `SkillKind.Active`，整行 `Trim()` 匹配；行预筛条件扩展为「含『该技能』、以『对移动速度加成的』开头、以『每』开头」。新增整行正则与枚举：
  - `ProjectileStackRegex`：`^该技能\s*[+＋]\s*(?<n>\d+)\s*(?<kind>穿透次数|弹射次数)\s*[。；;]?\s*$` → `ProjectilePenetration` / `ProjectileBounce`（`Flat`，`AffixName` 为「穿透次数」/「弹射次数」）。
  - `PermanentPenetrationRegex`：`^该技能发射的投射物永久穿透\s*[。；;]?\s*$` → `PermanentPenetration`（`Flat`，值 0，`AffixName` 与 `CustomLabel` 均为「永久穿透」）。
  - `ChannelMoveSpeedRegex`：`^该技能引导时\s*[，,]\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*移动速度\s*$` → `ChannelMoveSpeed`（`Percent`，-30）。
  - `ExtraGuideStackDamageRegex`：`^每\s*[+＋]\s*(?<step>\d+)\s*额外引导层数上限\s*[，,]\s*该技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$` → 按 `extraGuideStacks` 折算 `steps = floor(extra / step + 1e-9)`、`total = steps × perStep`，生成 `ExtraDamage` 条目（`CustomLabel = "额外引导层数上限"`）；为 0 不生成。
  - `MakeEntry(effect, skill, level, affixName, line, kind, value, customLabel = "技能自带")`。
- **额外引导层数来源**：`AdditionalStatCalculator.CalculateGuideLayerUpperBonus(BuildAffixList list)` —— 复用 `CollectFlatRange(item, GuideUpperRegex, contribs, "引导层数上限", prefilter: "引导")` 汇总词缀列表 `+N 引导层数上限`；`CalculatorComputation` 调用 `Resolve(input.SelectedSkill, selectedSkillLevel, extraGuideStacks)`。`AdditionalStatCalculator` 的「引导层数上限」行基础值 = 技能 `引导层数最多 N 层` 否则 5，加词缀合计。
- **属性行注入（`AffixStatCalculator`）**：
  - `ProjectilePenetration` 行：`CalcProjectileStackCountRow(..., additional: innate.ContributionsOf(ProjectilePenetration, PermanentPenetration))`；通用词缀 `ProjectilePenetrationRegex` 汇总后加 `additional`；`sum` 为穿透次数合计，`PermanentPenetrationLabel` 命中时 `ValueText = "永久穿透"`、`ResultValue = sum`。
  - `ProjectileBounce` 行：同理注入 `ContributionsOf(ProjectileBounce)`。
  - `MoveSpeed` 行：注入 `ContributionsOf(ChannelMoveSpeed)`，与 `+N% 移动速度` 同池加算（普通百分比 + 基础 100% 后相乘，基础 6.5）。
- **乘区作用**：`ExtraDamage` 条目由 `AffixStatCalculator` 写入 `ExtraDamageBonus` 行（`ExtraFactor`），`DpsCalculator` 逐元素相乘，`DotDamageCalculator` 直接读 `ExtraDamageBonus` 行的 `ExtraFactor`，故直击与持续均 ×(1 + total/100)。
- **测试**：`SkillInnateSharedAffixTests` 32 项；全量 1414 项通过。


## 77. 技能自带词缀第四批：地面蓄能 / 同目标命中（2027-01-01）

- **地面蓄能每层增伤**：`SkillInnateAffixResolver.Resolve(skill, level, extraGuideStacks = 0, groundChargePerStackOverridePercent = 0)`：
  - `GroundChargeExtraDamageRegex`：`^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,]\s*该次技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$`（覆盖无 + 号文本）；
  - `GroundChargeTakenDamageRegex`：`^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,]\s*地面内的敌人额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*受到(?:的)?该技能伤害\s*$`；
  - 命中后每层数值取覆盖值（>0）否则取文本解析值，生成 `SkillInnateEffect.ExtraDamage` 条目：`AffixName` 为 `地面蓄能`（覆盖时 `地面蓄能（特性提高）`）、`CustomLabel = "地面蓄能"`、`Kind = Extra`、`Value = 每层%`（按每次释放消耗 1 层、满层常驻，不乘层数上限）；`Text` 保留原技能行。
- **特性覆盖**：`HeroTraitEffectBuilder.Build` 扫描所有生效特性行，匹配 `地面技能每消耗\s*1\s*地面蓄能提供的伤害加成提高至\s*(?<n>\d+(?:\.\d+)?)\s*%` → `HeroTraitEffects.GroundChargePerStackPercent`（仅「与深海共舞」基础特性 Lv.5 人造月亮行存在时为 32，其余为 null）；`CalculatorComputation` 将 `traitEffects.GroundChargePerStackPercent ?? 0` 传入 `SkillInnateAffixResolver.Resolve`。`ExtraDamage` 条目经既有通道进入 `ExtraDamageBonus` 行（`ExtraFactor` 逐条相乘），`DpsCalculator` 以 `innate.Factor(ExtraDamage)` 乘入全部元素，`DotDamageCalculator` 读取 `ExtraDamageBonus` 行的额外乘区，直击与持续同时 ×1.26（或 ×1.32）。
- **计算页行**：`CalculatorComputation.AddMenuConfigRows` 中「地面 · 每层蓄能额外伤害」（`CalcAffixStatRow.GroundChargePerStackExtra`）不再占位：从 `stats[ExtraDamageBonus].Contributions` 过滤 `CustomLabel == "地面蓄能"` 求和得每层%，行值 `+N%`，明细四卡（每层额外伤害 / 每次释放消耗层数 1 层 / 额外乘区 ×1.NN / 结果），无描述时 `--` 且无贡献条目。
- **地面蓄能层数基础值**：`AdditionalStatCalculator.Calculate` 从 `selectedSkillText` 逐行匹配 `^该技能的地面蓄能层数上限为\s*(?<n>\d+)\s*$` → `skillGroundChargeStackCap`；`BuildGroundChargeStackCapRow(contributions, skillBaseStacks)` 基础层数 = 技能描述值（否则 `GameConstants.BaseGroundChargeStacks = 1`），最终 = 基础 + Σ「+N 地面蓄能层数上限」，基础卡文案注明「技能描述」来源。
- **同目标命中规则**：`SkillShotProfile` 新增可选位置参数 `bool CanHitSameEnemy = true`。`SkillShotProfileResolver.Resolve` 逐行扫描技能文本：命中 `无法命中同一个敌人` → `canHitSameEnemy = false`；否则命中 `可以(?:命中|击中)同一个敌人` → 记录声明行（允许同目标，保持 true）；`EffectiveHitFactor = (Mode == AllProjectiles && count > 1 && canHitSameEnemy) ? 1 + (count - 1) * subsequent : 1`；`DecaySource` 追加「技能声明『…』→ 无法命中…按仅 1 个投射物命中同一目标计 / 可命中同一敌人允许按霰弹衰减折算」；`FormulaHint` 同步说明。未声明规则的投射物技能保持原口径。
- **测试**：`SkillInnateGroundChargeTests` 25 项、`SameTargetHitRuleTests` 10 项；全量 1449 项通过。


## 78. 技能自带词缀第四批补充：满层地面蓄能 / 特性引导层数 / 标签过滤（2027-01-01）

- **解析器**：`SkillInnateAffixResolver.Resolve(Skill? skill, int level, double extraGuideStacks = 0, double groundChargePerStackOverridePercent = 0, double groundChargeStacks = 1)`：
  - 地面蓄能普通 / 侵蚀弹变体：`perLayer = override>0 ? override : 每层%`，`total = perLayer × max(1, groundChargeStacks)` → `ExtraDamage`（`CustomLabel = 地面蓄能`）。
  - 暗影之沼：`GroundChargeDotExtraDamageRegex = ^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,].*?额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*持续伤害\s*[（(]\s*不对异常伤害生效\s*[）)]\s*$` → `DotExtraDamage`（`CustomLabel = 地面蓄能·持续伤害`，`AffixName = 地面蓄能持续伤害`，同样 `perLayer × 满层` 且受 32% 覆盖）。
- **满层来源**：`AdditionalStatCalculator.CalculateGroundChargeStacks(list, selectedSkillText, blessings, traitEffects)` = 技能文本 `该技能的地面蓄能层数上限为 N`（默认 1） + Σ `GroundChargeStackCapRegex` 贡献（`MaterializeSegments`，含天赋点数放大）；`CalculatorComputation` 在 `Resolve` 前求值并传入；`AddMenuConfigRows` 从 `target[GroundChargeStackCap]` 取层数展示每层%、满层层数、乘区 `×(1 + 合计% ÷ 100)`。
- **持续伤害乘区**：`DotDamageCalculator` 计算 `innateDotExtraFactor = dotAffixesActive ? skillInnate.Factor(DotExtraDamage) : 1`，仅乘入 `weightedFlat` 的 `elementFlat[i]` 项（技能自身元素持续池），不乘入 `anomalyPool[i]` 项（异常伤害）；并在 `ContinuousDps` 的说明中追加「技能自带地面蓄能持续伤害额外乘区 ×N（仅作用于该技能自身持续伤害池，不作用于异常伤害）」。
- **引导层数上限**：`HeroTraitEffectBuilder.Build` 扫描生效特性行，整行匹配 `GuideLayerUpperTraitRegex = ^(?:(?<sign1>[+-])?\s*(?<n1>\d+(?:\.\d+)?)\s*引导(?:层数)?上限|引导(?:层数)?上限\s*[：:]?\s*(?<sign2>[+-])?\s*(?<n2>\d+(?:\.\d+)?))\s*[。；;]?$`（跳过以「每」开头的条件行）→ `HeroTraitEffects.GuideLayerUpperExtra`（`Flat`、`CustomLabel = 引导层数上限`）；`AdditionalStatCalculator.Calculate` 将其并入 `guideUpper` 贡献（行总值 = 技能基础 + 词缀 + 特性）；`CalculateGuideLayerUpperBonus(list, blessings, traitEffects)` = 词缀增量 + 特性增量（不含基础），`CalculatorComputation` 传给 `Resolve` 作为 `extraGuideStacks`，解析器仍按 `floor(extra / step) × perStep` 单一额外乘区（不叠乘）。
- **激发标签限定过滤**：`SkillTagLineFilter.IsApplicable(line, selectedSkill)` —— `QualifiedRegex` 匹配由一个或多个标签词（投射物 / 近战 / 远程 / 射线 / 法术 / 攻击 / 召唤 / 哨卫 / 持续 / 引导 / 连锁 / 范围 / 挥斩 / 破击 / 战吼 / 灵药 / 地面 / 位移 / 智械 / 影袭 / 轰炸 / 坠落 / 连携 / 抛射 / 直射 / 终极 / 强化 / 基础）连写或「和 / 与 / 及 / 、」分隔并以「技能」结尾的短语，排除前面为 非 / 其他 / 所有 / 每个 / 该；限定词后必须紧跟 `额外 / 的 / +-＋ / 数字 / 括号` 才生效；组内标签全部命中（`HasTag`，终极→终极技能 / 强化→强化技能 / 基础→基础技能）任一组成立即适用。`BuildAffixListBuilder.BuildSkillGroups` 取所选主技能 `state.Skills.GetSkill(false, 0)`，仅对 pass 0（激发）行调用，不适用时 `IncludeInCalculation: false`（保留展示）。
- **测试**：`SkillTagLineFilterTests`（新）、`SkillInnateGroundChargeTests`、`SkillInnateSharedAffixTests`、`SameTargetHitRuleTests`；全量 1472 项通过。


## 79. 技能自带词缀第五批：机制说明行 + 按行值换算的额外伤害 + 「射线条数」行（2027-01-01）

- **解析器**（`SkillInnateAffixResolver`）：
  - `SkillInnateEffect` 新增 `MechanicNote`、`ExtraDamagePerAttackSpeed`、`ExtraDamagePerProjectileCount`、`ExtraDamagePerPenetration`、`ExtraDamagePerRayCount`。
  - 机制说明整行正则（命中 → `MakeEntry(MechanicNote, …, "机制说明", line, Flat, 0, "机制说明")`，数值恒 0，不进入任何属性行 / 乘区）：`GroundChargeGainRegex`（`该技能每 N 秒获得一层地面蓄能`）、`GroundCountCapRegex`（`该技能基础地面数量上限为 N`）、`GroundChargeNotFullRegex`（`该技能的地面蓄能未回满时，无法消耗地面蓄能`）、`GroundPieceLimitRegex`（`该技能只能生成 N 片地面`）、`DotNoSpreadRegex`（`该技能造成的持续伤害状态无法扩散（不含异常状态）`）、`SentryCapRegex`（`该技能基础哨卫数量上限为 N` / `该技能最多只能放置 N 个哨卫`）、`ChannelMoveAllowedRegex`（`该技能引导时可以移动` / `引导该技能时可以移动`）、`NoTriggerSupportRegex`（`该技能无法被触媒技能辅助`，可带句号）、`SharedCooldownRegex`（`该技能和部分位移技能共享冷却时间`，可带句号）、`RayCountImmunityRegex`（`该技能发射的射线不受射线条数加成影响` / `不受射线条数加成和折射次数加成影响` / `该技能的射线条数不受数量加成` / `该技能的射线数量不受射线条数影响`）。`Resolve` 行预筛补充「以 `不受射线条数加成` 开头」。
  - 换算整行正则（命中 → `TryParseRowScaledDamage` 登记规则条目，`Kind = Extra`、`Value = 每单位百分点 = 每步% ÷ step`、`CustomLabel` 为规则标签）：`PerAttackSpeedDamageRegex`（`每 +1% 攻击速度，该技能额外 N% 伤害` → `ExtraDamagePerAttackSpeed` / `攻击速度换算增伤` / `每 +1% 攻击速度`）、`PerProjectileCountDamageRegex`（`该技能每 +1 投射物数量，额外 +N% 伤害` → `ExtraDamagePerProjectileCount` / `投射物数量换算增伤` / `每 +1 投射物数量`）、`PerPenetrationDamageRegex`（`该技能每 1 投射物穿透次数， 额外 +N% 伤害` → `ExtraDamagePerPenetration` / `穿透次数换算增伤` / `每 1 投射物穿透次数`）、`PerRayCountDamageRegex`（`每 1 射线条数，该技能额外 N% 伤害` → `ExtraDamagePerRayCount` / `射线条数换算增伤` / `每 1 射线条数`）。
  - `SkillInnateAffixResult.Append(IReadOnlyList<SkillInnateEffectEntry> extra)`：`with { Entries = list }`，空列表返回原对象。`AppendRowScaledDamage(innate, stats, rayCount)`：无换算条目返回原对象；基数分别为 `stats[AttackSpeed].PercentTotal`（`Math.Max(0, …)`，不含额外乘区） / `Math.Max(1, stats[ProjectileCount].ActualValue ?? ResultValue)` / `Math.Max(0, stats[ProjectilePenetration].ResultValue)` / `Math.Max(1, rayCount)`；`total = 每单位% × 基数`，基数 ≤ 0 或 `total ≈ 0` 跳过；追加 `ExtraDamage` 条目（`Value = total`，`AffixName` 沿用换算名，`CustomLabel` 沿用规则标签，`Text = "{原行}（{行名} {基数}{单位} × 每单位 {perUnit}% = 额外 +{total}% 伤害）"`）。
- **计算接入**（`CalculatorComputation.Compute`）：抽出局部函数 `CalculateStats(innate)`；首轮 `stats = CalculateStats(skillInnate)` 后调用 `AppendRowScaledDamage(skillInnate, stats, AdditionalStatCalculator.CalculateRayCount(list, selectedSkill.TextAt(selectedSkillLevel), blessings, traitEffects))`；若返回引用不同则 `skillInnate = rowScaledInnate; stats = CalculateStats(skillInnate);`（使 `ExtraDamageBonus` 行 / 持续伤害 / 明细同步，直击由 `DpsCalculator` 读取 `Factor(ExtraDamage)` 逐元素乘入）。
- **「射线条数」行**：`AffixStatCalculator.CalcAffixStatRow.RayCount` 加入 `IsSpecialStatRow`（不进 `AffixStatCalculator.Calculate` 的普通行循环，而由 `AdditionalStatCalculator.Calculate` 合并进 `combinedStats`）。`AdditionalStatCalculator`：`SkillBaseRayCountRegex = 基础发射\s*(?<n>\d+)\s*条射线`、`SkillNoRayCountBonusRegex`（4 句免疫声明；不含毁灭光炮「该技能发射的射线不受任何加成影响」与「不受射线长度加成影响」）、`RayCountAffixRegex`（`(?:(?<outer>[+-])\s*)?NumAlternation\s*射线条数`）；`ParseSkillRayCount(selectedSkillText)` 得 `(baseCount=1, blocked)`；`SumRayCountBonus(segment)` 跳过含 `每|转化|不受|影响|额外条数` 的片段并求「+N 射线条数」；`CalculateRayCount` = `Math.Max(1, base + (blocked ? 0 : Σ bonus × item.Mult × item.StackScale))`；`Calculate` 内 `BuildRayCountRow(baseCount, blocked, contributions)`（`ResultValue = total`、`FlatTotal = bonus`、`PercentTotal = 0`、`ExtraFactor = 1`，blocked 时 `FlatSubText = 词缀不生效`、`BaseFormulaText` 注明按基础条数封顶）。
- **App**：`CalculatorViewModel` 新增 `DetailStatKind.RayCount`、`LinkedCalcRowMap[RayCount] = CalcAffixStatRow.RayCount`，投射物分组变为 6 行（第 5 行「射线条数」，第 6 行「抛射投射物分裂数量」），并同步「穿透次数 / 弹射次数」tooltip 中的技能自带口径；注释行位 172 → 173。
- **测试**：`SkillInnateBatch5Tests` 58 项（新增）；`SkillInnateAffixTests` 旋风斩 / 闪现 2 项更新（机制说明条目）；全量 **1530 项**通过。
- **数据备注**：`Hounds_Fangs`（猎犬獠牙）`detailsText` 含「该技能每 +1 投射物数量，额外 +8% 伤害」，但 1~21 级 `levels[].text` 不含该行，解析按 `Skill.TextAt`（等级文本）故当前不产生换算条目。

## 80. 技能自带词缀第六批：机制说明补全 + 数值条件族（2027-01-01）

- **机制说明第二批（`MechanicNote`，`Value = 0`）**：`BuffHeaderRegex`（`释放该技能[嘲讽…并]获得（亢奋|灵药效果|防护|回复|增益）：…`、`释放该技能时获得（防护|增益）：…`、`释放该技能发出战吼：…`，可带内容）、`CurseHeaderRegex`（`释放该技能诅咒指定范围内的敌人`）、`ChargeProgressRegex`（`击败敌人可使该技能获得充能进度…`）、`PeriodicMechanicRegex`（`该技能每 N 秒获得一次破击蓄能` / `该技能每间隔 N 秒自动召唤一次召唤物` / `每隔 N 秒…`）、`SummonCapNoteRegex`（`该技能最多召唤 N 个召唤物（Lv…）` / `至多召唤 N 个闪电风暴` / `最多能够生成 N 个雷球`）、`MechanicSentenceRegex`（扩至约 50 句：引导穿敌 / 强制前移、响应灵药、无法造成凋零、无法通过斩击几率获得斩击次数、仅能击中 1 个敌人、回复效果受灵药影响、印记 / 战意 / 屏障 / 传送 / 区域说明、阶数前缀剥离后的削弱与易伤说明等）、`ProjectileRestrictionRegex`（无法穿透弹射返回召还、次级投射物变体、不受投射物数量加成影响、达到最大飞行距离后返回自身等）。
- **阶数条件前缀**：`StagePrefixRegex = ^(?:(?:该技能|技能)持续时[，,]\s*)?至少为\s*\d+\s*阶时[，,]\s*(?<rest>.+)$`；`Resolve` 剥前缀后交 `TryParseLine(..., stageStripped: true)` 解析，命中条目 `Contribution.Text` 回填为原文整行（阶数条件视为始终满足）。阶数剥离后的裸行：`BareExtraDamageRegex`（`额外 ±N% 伤害` / `终极技能额外 ±N% 伤害`，后者仅技能带「终极技能」标签时生效）、`BaseRadiusRegex`（`该技能 ±N% 基础半径` → `SkillRange`）。
- **战吼 / 标记条件族**：`PerEnemyStackRegex = ^每影响一个敌人\s*[，,]\s*(?<effect>.+?)\s*[，,]\s*上限\s*(?<cap>\d+)\s*层\s*$`；`Resolve(..., warcryEnemyCount = 5)` 取 `layers = min(max(warcryEnemyCount, 0), cap)`，≤0 不产生条目；`TryParsePerEnemyStack` 用 `PercentInTextRegex` 取带符号百分比，按效果片段映射：伤害类（破击 / 挥斩 / 连携终结技 / 召唤物 / 通用）→ `ExtraDamage`（`AffixName` 为「战吼·破击技能伤害 / 战吼·破击异常伤害 / 战吼·挥斩技能伤害 / 战吼·挥斩异常伤害 / 战吼·连携终结技伤害 / 战吼·召唤物伤害 / 战吼·伤害」，`Kind = Extra`）；移动速度 → `MoveSpeed`（`Kind = Extra`）；受到伤害 → `DamageTakenReduction`（`Kind = Reduction`，正向减伤百分点）；破击蓄能回复速度 → `BreakChargeRecovery`（`Kind = Percent`）；标记效果 → `MarkEffect`（`Kind = Percent`）。
- **其余满层条件族**：`PerBuffLayerSpellDamageRegex`（`每层增益额外 N% 法术伤害；最多叠加 M 层` → `ExtraDamage` = N×M）、`PerBuffLayerCritDamageRegex`（`每层增益 +N% 暴击伤害，持续 X 秒，最多叠加 M 层` → `CritDamage` = N×M）、`SummonerStackRegex`（`每释放一次召唤技能，额外 +N% 召唤物伤害，最多叠加 M 层` → `ExtraDamage`）、`CappedPerUnitDamageRegex`（`每（有）N 单位…，该技能额外 ±X% 伤害，上限 / 至多 +M%` → `ExtraDamage` 取上限 M）、`NearbyEnemyFullStackRegex`（`N 米每有一个敌人，该技能额外 X% 伤害，+Y% 技能范围，上限 K 层` → `ExtraDamage` X×K + `SkillRange` Y×K）、`BreakChargeRangeRegex`（`该技能消耗破击蓄能时，额外 +N% 技能范围` → `SkillRange` `Kind = Extra`）。
- **引导层数范围**：`PerGuideLayerRangeRegex = ^每层引导层数使[^，,]*?\s*[+＋]?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*(?:技能)?范围\s*$` → `SkillRangePerGuideLayer`（Value = 每层百分点）；`AdditionalStatCalculator.CalculateGuideLayerUpperTotal(list, selectedSkillText, blessings, traitEffects)` = 技能基础层数（「引导层数最多 N 层」；有引导说明无数字按 5 层）+ `CalculateGuideLayerUpperBonus`；`CalculatorComputation` 在 `AppendRowScaledDamage` 传入，折算为 `SkillRange`（`Kind = Percent`，`Text` 追加「（引导层数上限 X 层 × 每层 Y% = +Z% 技能范围）」），属性行随之重算。
- **属性行注入**：`AffixStatCalculator` 技能自带块新增 `CritDamage` → 同时并入 `SpellCritDamage` / `AttackCritDamage` 行；`DamageTakenReduction` → `DamageReduction` 行（`CalcReductionRow` 的 `additional`）；`MoveSpeed` → `MoveSpeed` 行（与 `ChannelMoveSpeed` 合并注入）。`AdditionalStatCalculator.Calculate(..., SkillInnateAffixResult? skillInnate = null)`：`BreakChargeRecovery` → `breakCharge` 列表、`MarkEffect` → `markEffect` 列表。
- **配置项**：`BuildState.WarcryEnemyCount`（默认 5，`Math.Clamp(0, 99)`）；`BuildDataTransfer`（`ToSnapshot` / `ApplySnapshot` / `ConfigSnapshot.WarcryEnemyCount`）；`ConfigViewModel.WarcryEnemyCountText`（`TryParseNonNegativeInt`）；`ConfigView.xaml` 配置页「战吼影响敌人数量」输入框；`CalculatorViewModel` → `CalculatorComputationInput.WarcryEnemyCount`（默认 5）→ `SkillInnateAffixResolver.Resolve`。
- **文档 / 测试**：`SkillInnateBatch6Tests` 46 项（机制说明第二批 theory 28 行 + 全主动技能不变量、阶数剥离、战吼配置层数与上限、Fixate / Gold_Rush / 复苏战吼、满层条件族、引导层数端到端 `Compute` 技能范围 160、属性行与 `AdditionalStatCalculator` 行注入、`Compute` 额外伤害乘区随配置变化）；更新 `SkillInnateAffixTests` 2 项、`SkillInnateBatch5Tests` 1 项；全量 **1576 项**通过。`docs/未实现技能库.MD` 重生成：已实现自带词缀技能 77 → 166 / 214（`BATCH6_APPEND` 89 技能 + `SHARED_INNATE_AFFIX_FAMILIES_BATCH6` 7 条）。
- **仍待实现（仅影响自带词缀完整度，未列入本批）**：连携点条件（Crescent_Slash / Spectral_Slash）、召唤物统御值条件（Summon_* / Machine_Army）、战意条件（Focused_Shot）、冰刺每波叠乘（Frost_Impact）、投射物分裂惩罚（Bombard / Gravelshot）、`该技能 +20% 连续攻击几率` 之外的连续攻击条件、Frost_Release 冰冷抗性穿透、Withering_Payback 终极技能增伤（技能无「终极技能」标签）等。
## 81. 技能自带词缀第七批：剩余自带词缀技能（条件族 + 连携点行，2027-01-01）

- **新枚举**：`SkillInnateEffect.RepeatingHitCount`（电火花，`floor(持续 ÷ 间隔)` = 6，`Kind = Flat`）、`ExtraIncrementPerSlashChance`（雷影斩每 +1% 斩击几率 → 额外递增 2%）、`AttackSpeedPerContinuousAttack`（雷影斩每次连续攻击 +6% 攻速）、`SummonExtraDamage` / `SummonSkillRange` / `SummonMoveSpeed`（召唤物统御值 / 召唤数量条件）。
- **`Resolve` 新参数**：`hasFightingWill = false`、`fightingWillEffectFactor = 1.0`、`activeCurseSkillCount = 0`、`dominance = 0`、`summonCount = 0`；`seenLines` 按原文整行去重；预筛新增 16 个起始前缀。`TryParseBatch7Line` 折算：电火花 `RepeatingHitCount = max(1, floor(持续 ÷ 间隔))`；专注射击穿透 `hasFightingWill ? N : 0`、距离增伤 `hasFightingWill ? 每 10 点% × 10 × 战意效果倍率 : 0`；霜陨 `PerWaveRangeRegex` 每波% × 4 波（基础 1 + 简单描述「额外产生 3 波冰刺」）→ `SkillRange`；统御值 `floor(max(0, dominance) ÷ step)` 层 → `SummonSkillRange` / `SummonExtraDamage`；蜘蛛坦克 `min(max(0, summonCount), 4)` 层 → `SummonExtraDamage`；机械行军 `summonCount` → `SummonExtraDamage`（Extra）/ `SummonMoveSpeed`（Percent）；恶意锁链 `(1 + N/100)^已启用诅咒技能数 − 1` → `ExtraDamage`（叠乘）；炎鸟 每层% × 上限 8 → `ExtraDamage`。
- **连携点**：`CalcAffixStatRow.ComboPoint`；`AdditionalStatCalculator.ComboPointGainRegex = (?<sign>[+-])?\s*(?<n>\d+)\s*点连携起手技获得的连携点`；`CollectComboPointContributions(list, effectiveSupports)`（词缀段 `Mult × StackScale × 2`；有效辅助 `signed × EffectiveCoverage × 2`，`SourceTab = 技能`、`SourceBadge = 辅助 / 词缀授予`）；`CalculateComboPointTotal = max(0, 2 + Σ)`；`BuildComboPointRow` 行值 = 总值、`FlatTotal =  bonuses`；`AffixStatCalculator.CollectTaggedDeepenContributions` 解析「至少消耗了 N 点连携点」门槛，`comboPointTotal + 1e-9 < N` 时跳过该加深词缀；`CalculatorComputation` 用 `AdditionalStatCalculator.CalculateComboPointTotal(list, effectiveSupports)` 作为 `AffixStatCalculator.Calculate(..., comboPointTotal)` 入参并重算属性行。
- **`MultistrikeCalculator.Calculate(..., SkillInnateAffixResult? skillInnate = null, double slashChanceTotal = 0)`**：`ExtraIncrementPerSlashChance` 按「斩击几率」行总值（`AdditionalStatCalculator.CalculateSlashChanceTotal(list, selectedSkillText)` = Σ「+N% 斩击几率」词缀 + 技能自带 `该技能 ±N% 斩击几率`）折算，同源加算到额外递增并输出「斩击几率转额外递增」贡献；`AttackSpeedPerContinuousAttack` 按 `max(1, ceil(chance/100) + 1 + max(0, maxCapBonus))` 层折算到连续攻击攻速并输出「连续攻击每击攻速」贡献；`ParseText` 跳过包含「斩击几率 + 连续攻击伤害额外递增」或「每攻击一次 + 攻击速度」的技能行，避免按固定值重复计入。
- **`DpsCalculator`**：`repeatHitFactor = max(1, skillInnate.Sum(RepeatingHitCount))`，`hitDamageTotal = Σ元素每次击中 × 连续攻击每击倍率 × repeatHitFactor`，`FormulaHint` 追加「技能自带重复命中」说明（来源按 `Contribution.AffixName` 区分：`重复打击` → 「技能描述打击次数」，电火花类 → 「持续 ÷ 打击间隔」）。
- **`SummonDamageCalculator.Calculate(..., skillInnate = null)`**：`SummonExtraDamage` 逐条 `damageExtraFactor *= max(0, 1 + v/100)` 并入 `extraDamageContribs`；`SummonSkillRange` → `summonSkillRangePct`；`SummonMoveSpeed` → `summonMoveSpeedPct`。`CalculatorComputation` 在 `summon is null` 且 `skillInnate` 含上述条目时构造同名行（机械行军等非仅召唤技能展示用）。
- **端到端**：电火花 `HitDamage = 6 × Σ元素每次击中`；专注射击勾选战意 → `ExtraDamageBonus` +40%、`ProjectilePenetration` +2；恶意锁链 `ActiveCurseSkillCount` 1 / 2 → +25% / +56.25%；召唤机械警卫统御 100 → `SummonSkillRange` +50% 且召唤物模式 `SkillRange` = +50%；蜘蛛坦克 `SummonCount` 4 → 额外召唤物伤害 ×1.12；幽浮魅影统御 40 → ×1.10 + 范围 +20%；机械行军 `SummonCount` 3 → 额外召唤物伤害 13.5% / 移动速度 12%；霜陨 `SkillRange` 180%；雷影斩 +30% 斩击几率 → 额外递增 60%、攻速 32%（20 + 12）。
- **文档 / 测试**：`SkillInnateBatch7Tests` 43 项；全量 **1619 项**通过；`docs/未实现技能库.MD` 已实现 166 → 189 / 214（剩余 25 个「造成 N% 基础伤害的 X 伤害」家族技能）。

## 82. 技能自带词缀第八批：召唤物技能基础伤害 + 条件行折算 + 机制说明（2027-01-01）

- **用户口径（已确认）**：剩余 25 个「造成 N% 基础伤害的 X 伤害」家族技能全部登记已实现；10 个法术类「这些应该都是召唤物的技能，取的召唤物基础伤害」；5 个模组法术（落石术 / 横扫 / 投弹 / 纵火 / 审判标枪）无 Minion 页签 → 「用召唤物伤害表」（8 张召唤物表 damage 列完全一致：Lv.1 = 10 → Lv.20/21 = 300）；攻击类「攻击类也改召唤物基础」；烈焰暴燃 detailsText 3 行「全部折算」；纵火「按持续技能处理」；双刃斩「按 2 次命中」；其余只写在 simpleText 的机制（投射物数量 / 冲刺 / 击退 / 火柱 / 燃烧地面 / 永久穿透 / 不受投射物数量加成等）「全部仅机制说明」。
- **Core · 新增 `Calculation/SummonSkillDamageResolver.cs`**：`SummonSkillDamageInfo(Line, Kind, Element, Percent, BaseDamage, SummonName, Level)`（`Value = BaseDamage × Percent ÷ 100`）；常量 `AttackKind = "攻击"` / `SpellKind = "法术"` / `DotKind = "持续"`；`BaseDamageLineRegex = 造成\s*(?<pct>…)%\s*基础伤害的(?<kind>攻击|法术|持续)?\s*(?<elem>物理|火焰|冰冷|冰霜|闪电|腐蚀)伤害`（`kind` 缺省时按标签「攻击」→ 攻击，否则法术）；`IsSummonMinionSkill(skill, level)` / `Resolve(skill, level, kind)` / `BaseDamageAt(skill, level)`；仅 `SkillKind.Active` 且非 `SkillCalcModeRules.IsBuffOnly`（激发类烈焰旋弹等引用召唤物技能行的增益技能不参与）；召唤物归属按 `SummonMinionDatabase.Default.Entries[].MinionSkills` 反查（`MinionSkills[].Id` 即技能 id），模组召唤物无归属 → `SummonName = "模组召唤物"` 并取 `CanonicalDamageAt`（首个召唤物表的同一张 damage 表）。当前覆盖 52 个主动技能（第八批 24 + 此前批次 20 个 + 其它 8 个，均为「造成 N% 基础伤害的…」召唤物技能）。
- **Core · `Calculation/BasicFlatDamageCalculator.cs`**：`BasicFlatDamageResult` 新增 `UsesSummonBase` / `SummonBaseNote`；`Calculate` 在算得 `multiplier` 后调用 `SummonSkillDamageResolver.Resolve(selectedSkill, level, isAttack == true ? AttackKind : SpellKind)`：法术类 `panelBase[elem] = 召唤物基础 × N%`（`preConversion = 召唤物基础 × N% + 法术附加 × N%`）；攻击类 `weaponBase[elem] = 300`、`weaponName = 召唤物名`（`preConversion =（召唤物基础 + 攻击附加）× N%`，完全忽略角色武器基础伤害 / 局部物理%）；来源明细新增 `BasicFlatSourceRow("技能", "技能名 Lv.N", "技能描述", "召唤物基础伤害", 描述行, "召唤物基础 300 × N% = …")`；`BuildFormulaHint` 新增 `UsesSummonBase` 分支并拼 `SummonBaseNote`；`ParseMultiplier` 在无 `DamageSummaryAt(level)` 且无「伤害倍率」属性时回退解析 `TextAt(level)` 的 `造成 N% 基础伤害`（烈焰暴燃 Lv.21 = 278%，此前会回退为 1.0）。既有 28 个召唤物技能同步统一到该通道（此前攻击类按武器基础 / 法术类按面板固定区间）。
- **Core · `Calculation/DotDamageCalculator.cs`**：新增 `SummonBaseDotRegex = 造成\s*(?<pct>…)%\s*基础伤害的持续\s*(?<elem>…)伤害`；`IsDotSkill` 认该正则（非增益专属）；`Calculate` 在技能描述解析段调用 `SummonSkillDamageResolver.Resolve(selectedSkill, level, DotKind)` → `elementFlat[elem] += Value`（纵火 Lv.21 = 300 × 68% = 204，强调元素池），贡献 `CustomLabel = "召唤物基础持续伤害"`；`BuildFlatRow` 空提示补充该来源说明。
- **Core · `Calculation/SkillCalcModeRules.cs`**：`DotOnlySkillIds` 新增 `Pyromania`（9 → 10）。
- **Core · `Calculation/SkillInnateAffixResolver.cs`**：新增 `RecentCritExtraDamageRegex`（「如果该技能最近有暴击，额外 +N% 伤害」→ `ExtraDamage`，`CustomLabel = 最近暴击增伤`）、`PerBuffLayerSkillRangeRegex`（「每层增益 +N% 技能范围，持续 T 秒，上限 C 层」+ `TryParseFullStackValue` → `SkillRange` = 每层% × 上限，满层 +225%）、`MultiStrikeHitsRegex`（`打击…(?<hits>[一二两三四五六七八九十\d]+) 次，每次造成`）；`MechanicSentenceRegex` 增补「该技能暴击时获得 N 层增益，间隔 T 秒」；`ParseSimpleChineseNumber` 支持「两」；`Batch8SummonSkillIds`（24 个 id）驱动 `Resolve` 末尾的第八批块：① `DetailsText` 字面 `\n` 还原后逐行扫描（`seenLines` 去重），经 `StagePrefixRegex` 剥离「至少为 3 阶时，」后（命中条目文本恢复原文整行）走 `TryParseLine` → 烈焰暴燃「最近暴击 +10%」「至少 3 阶额外 +30%」「每层增益满层技能范围 +225%」「该技能暴击时获得 1 层增益，间隔 0.01秒 → MechanicNote」；② `Batch8MechanicNotes`（24 技能各自的 simpleText 机制短语）→ `MechanicNote`（Value = 0）；③ simpleText `MultiStrikeHitsRegex` → `RepeatingHitCount` = 2（双刃斩，`AffixName = 重复打击`、`CustomLabel = 重复命中次数`）。
- **Core · `Calculation/DpsCalculator.cs`**：重复命中公式说明区分来源（`repeatHitSourceNote`：`AffixName == "重复打击"` → 「技能描述打击次数」，其它 → 「持续 ÷ 打击间隔」），仍含「技能自带重复命中」子串。
- **App · `CalculatorViewModel.ApplyBasicFlatDamageDetail`**：`res.UsesSummonBase` 时标题「召唤物技能」、基础标签「召唤物基础伤害（该元素）」、基础公式文本取 `SummonBaseNote`（不再显示「武器：…」）。
- **端到端数值（Lv.21）**：烈焰挥舞 330 火焰 / 烈焰暴燃 834（倍率 278%，×1.10 × 1.30 = ×1.43，技能范围 100 + 225 = 325）/ 熔火升腾 1911 / 冰川涟漪 330 冰霜 / 零落成泥 300 腐蚀 / 落石术 102 物理 / 横扫 168 腐蚀 / 投弹 219 火焰 / 审判标枪 186 闪电；压制重击 162 / 进击之拳 249 / 闪电流星 696 / 裂石打击 321 / 崩山击 189 / 熔火旋弹 312 / 集火齐射 261 / 动能戳刺 141 / 高能跃击 162 / 荣耀利刃 111 / 暴虐斩 222 / 流金弹 123 / 扫尾 219 / 双刃斩 69 × 2 命中；纵火（持续模式）持续火焰点伤 204；攻击类无论是否装备武器结果相同（武器基础不参与），攻击附加点伤仍乘 N%（压制重击 + 100 攻击附加 →（300 + 100）× 54% = 216）。
- **文档 / 测试**：新增 `tests/TorchlightBuild.Core.Tests/SkillInnateBatch8Tests.cs`；`SkillCalcModeRulesTests` 白名单计数 9 → 10 并补 `Pyromania` 行；全量 **1702 项**通过（0 失败），构建 0 警告 0 错误；`tools/gen_unimplemented_skills_md.py` 新增 `BATCH8_APPEND`（25 技能）与 `SHARED_INNATE_AFFIX_FAMILIES_BATCH8`（5 条）、`DOT_ONLY` 加 `Pyromania`、文案更新并重生成 `docs/未实现技能库.MD`（主动技能已实现 189 → 214 / 214）；`AGENTS.md` 第 36 节、`docs/计算页设计.md`、`docs/功能现状.md`、`docs/当前进度.md` 已同步。

## 83. 连携菜单与连携终结技增幅口径重算（2027-01-01）

- **用户要求**：在「纠缠」菜单排序下插入新菜单「连携」；连携菜单仅在所选技能为连携技能时显示；菜单下有「连携点」「连携终结技增幅」两行；并给出游戏内连携说明（连携起手技获得连携点、连携终结技消耗连携点获得加成、连携终结技增幅 = 每点连携点使终结技击中伤害额外增加、连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅））。确认口径：①终结段按新说明重算，并按连携点同时限制「每消耗 1 点连携点额外造成一次伤害 / 生成分身」次数；②本次只新增菜单与两行，「连携起手技/终结技可释放次数」与已实现的「连携伤害加深」不做改动。
- **菜单规则**（`Calculation/CalculatorMenuRules.cs`）：`CalculatorMenu.Combo` 插在 `Tangle` 与 `Deterioration` 之间；`CalculatorMenuContext` 末尾新增 `IsComboSkill`（默认 false，`CreateContext` 取 `SkillModeRules.IsComboSkill(skill)`）；`IsVisible(Combo) = context.IsComboSkill`；`VisibleMenus` 同步插入（22 个菜单）。测试 `CalculatorMenuVisibilityTests` 的 `DocOrder` 更新并新增 `ComboSkill_ShowsComboMenu_NonComboSkillHidesIt`（仅连携技能显示、位于纠缠之后恶化之前）。
- **行**（`AffixStatCalculator.cs` / `AdditionalStatCalculator.cs`）：
  - `CalcAffixStatRow.ComboFinisherAmp`（`DetailStatKind.ComboFinisherAmp` → `LinkedCalcRowMap`），标记为 `IsSpecialStatRow`（由 `AdditionalStatCalculator` 填充）。
  - `AdditionalStatCalculator.CollectComboFinisherAmpContributions(list, blessings, traitEffects, selectedSkillText, selectedSkill, effectiveSupports)` 收集三类来源：①词缀 / 天赋「+N% 连携终结技增幅」（区间取上限、天赋按投入点数放大；排除含「该技能 / 被辅助技能 / 技能范围 / 返还 / 攻击速度 / 施法速度」的文本）；②有效辅助「被辅助技能（+）N% 连携终结技增幅」（如调息，无加号写法同样匹配，按等级与轮换覆盖率折算）；③技能自带「该技能 +N% 连携终结技增幅」（从所选技能 `TextAt` 逐行匹配）。`CalculateComboFinisherAmpTotal` 返回合计；`BuildComboFinisherAmpRow` 行值 `Num(total)%`（如 30%），明细展示各来源，公式提示写明「连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅 ÷ 100）」。
  - 「连携点」行 `ComboPoint` 由「其他」菜单移入「连携」菜单（「其他」恢复 11 行）；`CalculatorViewModel` 构造函数新增 `comboGroup = new CalculatorStatGroupViewModel("连携", "#E8C478", { 连携点, 连携终结技增幅 })`，排在 `tangleGroup` 之后、`deteriorationGroup` 之前，`SetMenu(CalculatorMenu.Combo)`；`LinkedCalcRowMap` 增补映射。
- **计算链路**（`Calculation/SkillModeRules.cs` / `CalculatorComputation.cs`）：
  - `ComboSkillResolver.Resolve(skill, level, mode, extraFinisherAmpPercent = 0, comboPointTotal = 2)`：`points = max(0, comboPointTotal)`，`wholePoints = floor(points)`；终结段额外伤害次数 = `min(上限, wholePoints)`；分身数量 = `min(上限, wholePoints)`；`ampPercent = 技能自带「该技能 +N% 连携终结技增幅」 + extraFinisherAmpPercent`；终结段乘 `max(0, 1 + points × ampPercent ÷ 100)`。`MultiplierFactor` 同步新增可选参数。`Note` 输出连携点、额外次数 / 分身与增幅折算。
  - `CalculatorComputation`：连携 / 破击 / 法术模式解析移到 `effectiveSupports` 之后；`comboPointTotal = AdditionalStatCalculator.CalculateComboPointTotal(list, effectiveSupports)`；`comboFinisherAmpExternal = CalculateComboFinisherAmpTotal(list, blessings, traitEffects, selectedSkillText: null, selectedSkill: null, effectiveSupports)`（仅词缀 + 辅助，技能自带仍由 `ComboSkillResolver` 解析以免重复）；传入 `ComboSkillResolver.Resolve(..., comboFinisherAmpExternal, comboPointTotal)`；`CalculateStats` 的 `comboPointTotal` 参数复用同一变量。
- **端到端（Lv20，默认 2 连携点）**：碎月弧光斩 平均 4.9333 / 终结 4.80；流焰炎蛇引 1.20 / 1.60；疾风裂地斩 4.884 / 6.512；分身灵爆斩 3.7904 / 3.2512。疾风裂地斩叠加「+(70-80)% 连携终结技增幅」→ 行值 110%、终结段 ×（1 + 2 × 1.10）= ×3.2；叠加调息 Lv.20（+13% 增幅、+1 点起手连携点）→ 连携点 4、行值 43%、终结段 ×（1 + 4 × 0.43）= ×2.72；碎月弧光斩 +1 点连携点 → 4 点 → 终结额外伤害 4 次（达上限）且增幅 ×2.2 → 终结 11.0。
- **测试与文档**：`SkillModeTests` 连携倍率表更新并新增 `ComboSkillMode_ComboPointsScaleExtraHitsClonesAndFinisherAmp`、`ComboFinisherAmp_AffixSupportAndInnate_FoldIntoFinisherDamage`；`CalculatorMenuVisibilityTests` 增补连携测试；全量 **1705 项**通过（0 失败），构建 0 警告 0 错误；`docs/计算页设计.md`（22 菜单 / 174 行、第 10 节「连携（2 行）」、菜单显示条件表、变更记录）与 `AGENTS.md` 第 37 节已同步。


## 84. 普通辅助技能全量计算口径（2027-01-01）

- `SupportSkillEffectParser` 解析 `SupportDamageResolver` 通用正则之外的全部行，与既有 `SupportDamageResult` 五项通道（额外伤害、速度、持续伤害、加剧、投射物数量）合并；无对应计算行的行登记 `SupportMechanicNote`（`Value = 0`）。
- 关键口径：①附加基础点伤取区间均值，法术技能按技能伤害倍率放大，攻击技能与武器基础相加后乘倍率；②「被辅助技能 100% 物理伤害转化为火焰伤害」进 `BasicFlatDamageCalculator` 转化矩阵，「附加 35% 物理伤害的火焰伤害」进「附加 N% A 伤害的 B 伤害」通道；③条件额外伤害按 `SupportEffectContext` 折算（聚能 / 灵动祝福层数、战意、迷踪、最大魔力、生命未满、移动 / 静止、引导、敌人异常 / 麻痹 / 冰封、法术迸发 / 连携模式、统御值等），与通用额外伤害同为独立乘区；④无正负号的「被辅助技能 N% 持续时间 / 冷却回复速度 / 地面蓄能回复速度」按原值缩放（净增益 = N − 100）；⑤召唤物归属行只进入召唤物 / 哨卫通道，不作用于当前主技能直击伤害；⑥增益模式下充能点数、持续时间、冷却回复速度、回复效果由 `BuffCalculationCalculator` 统一结算，避免重复计入。
- 专项既有通道（不重复折算）：连续攻击由 `MultistrikeCalculator`、魔力封印补偿与封印转化由 `ManaSealCalculator`、光环效果由 `SupportDamageResolver.ResolveAuraSupportEffect` / `AuraEffectBonus`、魔灵之源效果与贯注速度由 `SpiritSourceChannelCalculator`、幻影数量由 `PhantomResolver`、回复效果与时间由 `ReplySkillAffixResolver`、连携点与终结技增幅由 `AdditionalStatCalculator` 结算。


## 85. 华贵 / 崇高专属辅助槽位限制（2027-01-01）

- 华贵专属辅助仅限第 3 辅助技能槽（0 起索引 2），崇高专属辅助仅限第 5 辅助技能槽（索引 4）；目标按 `SkillSupportRules.CanSupport` 的同名 / 精密同名绑定判定，槽位按 `CanEquipInSlot` 判定。
- `SkillLoadout.SetSupport` 在写入前校验槽位，不符时抛 `ArgumentException`；切换主技能时 `PruneIncompatibleSupports` 按 `CanEquipInSlot` 清理；`BuildDataTransfer` 导入时对不符项记警告并跳过。
- 计算侧有效辅助视图（`EffectiveSupportResolver` / `GrantedSupportAffixResolver`）不按槽位过滤，词缀授予的专属辅助照常生效。


## 86. 冰焰·吉玛三系特性计算口径（2027-01-01）

- **欢愉之焰**：炼狱范围内敌人额外 +45%/52%/60%/68%/76% 受到的伤害（常驻，作用于直击 / 持续 / 召唤物承伤）；绝望回声 +1 炼狱充能、+1/1.25/1.5/1.75/2 秒持续时间、+40%/55%/70%/85%/100% 炼狱范围（持续时间用于狱火沉沦满层折算，其余说明）；无尽极刑淘汰 6%~10% → 理论收益 `100/(100−N)−1`（额外伤害乘区），击败回复说明；狱火沉沦每持续 1 秒 +6%~10% 伤害与召唤物伤害 × 满持续时间（基础 5 秒 + 绝望回声加成）叠满；极乐狂宴按 10/15/20/30/40 级炽热诅咒（读取 Scorch 技能文本，等级上限 21）折算火焰承伤，近身减伤与额外诅咒说明；裙下之臣炼狱敌人额外 +30%~50% 受到伤害、+30% 火焰伤害，物理转火说明；追忆复苏「甜痛」：99% 火焰伤害转化为腐蚀伤害、20 级精密侵蚀贯注增益（额外 15.6% 腐蚀伤害、+15% 凋零几率、附加 2-2 基础凋零伤害）、20 级腐化之灵魔灵之源（额外 -9.15% 受到的持续伤害）。
- **冰结之心**：冰霜脉冲命中后你和召唤物额外 +20%~44% 冰冷伤害（脉冲间隔 4 秒 / 霜染舞步 2 秒 < 6 秒持续，常驻）；人造月亮 +10 冰结值上限；雪上加霜冰结值突破上限 150/150/200/200/200、冰结效果 +25%~80%、额外 +10% 冰冷伤害；寒夜凝冰使敌人获得凝冰：冰结值超过 120 的部分每 1 点 +0.35% 受到冰冷伤害（至多 +28%，每点数值与上限同乘（1 + 凝冰效果 0/25/50/75/100%））；霜染舞步脉冲间隔 -2 秒、每层 +8%~18% 受到冰冷伤害满 4 层（32%~72%）；苦寒浸染冰冷抗性 -20%~45%（计入冰冷穿透）、脉冲范围 +100% 说明；冰花盛放 +35~75 冰结值上限、额外释放脉冲说明；追忆复苏「第一片畸雪飘落时」：额外 -50% 冰结效果、敌人身上每种控制类状态 / 异常状态 / 诅咒视为 +50 冰结值（上限 350，按配置项勾选状态与已装配诅咒技能种类计数）。
- **冰火融合**：冰火暴走持续 5 秒（冰火辉映 -50% → 2.5 秒）、冷却 10 秒，冷却回复速度来自人造月亮 +100% 与躁动冰火 +20%~60%；期望覆盖率 = min(1, 持续时间 ÷ max(持续时间, 冷却))；暴走时额外 +20%~33% 火焰与冰冷伤害按覆盖率加权；冰火相拥按最近同时造成火 / 冰伤害常驻，火焰与冰冷额外 +10%~22% 并 +10% 火焰和冰冷抗性；躁动冰火暴走时 +12%~24% 元素穿透、+20% 移速按覆盖率加权；冰火辉映进入暴走每秒回复 10% 生命和魔力（3 秒线性衰减，每次 15%）按循环折算期望每秒回复，失去暴走额外 +60%~100% 火冰伤害（3 秒线性衰减，平均 50%）按循环折算；刺骨灼心附加冰冷伤害 30%~54% 的火焰伤害（走「附加 N% A 伤害的 B 伤害」通道）；焚冰继火 99% 冰冷伤害转化为火焰伤害、被冰结敌人火焰抗性固定 15%/10%/5%/0%/-5%（覆盖火焰抗性与火焰穿透）；追忆复苏「三窍的心相」为核心主动技能追加 40 级元素冲击授予辅助（+31.3% 元素额外伤害）。


## 87. 神谕者·希雅剩余两系特性计算口径（2027-01-01）

- **众神之化身**：配置项「在神域范围内」决定神域内 / 外（默认神域内；神域 8 秒持续 / 8 秒冷却按常驻）。祝福有效层数：神域内所有灵动转化为坚韧（坚韧有效 = 坚韧 + 灵动、灵动 = 0），神域外所有坚韧转化为灵动（灵动有效 = 坚韧 + 灵动、坚韧 = 0）；祝福上限转移：神域内灵动上限增减同样作用于坚韧（坚韧上限 += 灵动加成），神域外坚韧上限增减同样作用于灵动；追忆复苏「迈过神域之槛」神域外 +1 所有祝福层数上限。基础神域：min(8, 总祝福层数) × 3/3.8/4.5/5.3/6% 额外伤害；人造月亮 Lv5：min(15, 坚韧有效 + 灵动有效) × 1% 额外伤害。45 神权稳固：坚韧有效 ≥10 时每层对生命濒危敌人 +7/8/9/10/11%（上限 17 层）并按化身降身视为濒危覆盖率（4.5~6.5 秒 ÷ 10 秒冷却 = 45%~65%）折算；6~9 层时 +20/26/32/35/38% 额外伤害；神域技能范围说明。45 神性空灵：灵动有效 ≥10 且生命濒危（配置项「生命未满」口径）时每层 +1.8/2.3/2.8/3.4/4% 额外伤害（上限 17 层）；6~9 层时 +18/24/28/31/34% 额外攻击和施法速度。60 神力流转：神域内每层 -1/1.2/1.4/1.6/1.8% 受到伤害（上限 -20/24/28/32/38%）；神域外每层 +0.75% 攻击和施法速度（上限 15%）与 +0.5/0.8/1.1/1.4/1.7% 额外伤害（上限 10/16/22/28/34%）。60 神域威能：神域内对神域内敌人 +20/26/32/38/45% 额外伤害；神域外神域持续时 +29/40/52/58/65% 攻击和施法速度、击败敌人 +1% 移速满 20 层 = +20%。75 化身降身：视为敌人生命濒危 4.5~6.5 秒 / 10 秒冷却（覆盖率 45%~65%）；神域内对神域内敌人 +13/15/17/20/25% 额外伤害。75 圣者神行：神域外每 3% 已损生命（`MissingLifePercent`）额外 +1.8/1.9/2/2.15/2.3% 伤害与 +1/0.9/0.8/0.7/0.6% 受到伤害（负向减伤贡献）。
- **渎神**：祝福上限词缀效果改为降低对应祝福上限（基础 4 − 加成，下限 0），每种祝福按 min(加成, 4) 提高亵渎层数上限；亵渎基础上限 3 层，每层使敌人额外 +15% 受到的腐蚀伤害（叠乘 ×1.15^层数），按满层常驻。75 亵渎已极：三种祝福上限均为 0 时，超出每种 4 层的上限加成继续转为亵渎层数上限，总上限 25 层；亵渎额外基础效果：目标每损失 5% 生命（配置项「目标已损生命」）额外 +0.2/0.25/0.3/0.35/0.4% 受到腐蚀伤害。基础 Lv2-5 额外 +5/10/15/20% 腐蚀伤害；45 污秽洗礼额外 +5/10/15/20/25% 腐蚀伤害（击败爆炸说明）；60 玷辱孤臣 +10/15/20/25/30% 腐蚀抗性、+3/4/4/5/5% 腐蚀抗性上限；周围敌人数量 ≤1 时亵渎目标获得弃子：额外 +10% 受到腐蚀伤害（弃子 -10% 造成伤害与视为控制类状态说明）；60 群贤蒙垢：对亵渎目标造成伤害时 +20/30/40/50/60% 攻击和施法速度（常驻）；75 堕落之始：亵渎目标拥有控制类状态时获得如山罪愆（腐蚀抗性 -20% → 腐蚀穿透 +20，按常驻）；追忆复苏「倒置神龛」：拥有亵渎时额外 +50% 腐蚀伤害（自身同时被亵渎的承伤副作用仅说明）。


## 88. 时空见证者·尤加「最终之人」计算口径（2027-01-01）

- **发条核心（基础特性 1320001）**：对冷却回复速度或技能效果持续时间加成的 100%/120%/140%/160%/180% 作用于发条核心额外伤害，上限 36%/39%/42%/45%/48%（`clamp(max(CDR, 持续时间加成) × (0.8 + 0.2×基础等级), 0, 33 + 3×基础等级)`，由 `HomingFrostBolt.Calculate` 计算）；冷却回复 / 持续时间取计算页「冷却回复速度」「技能效果持续时间」行（含 1320012 / 1320013 贡献）；非核心技能（主动第 1 行以外 / 被动）强制无法纠缠化（不视为纠缠技能）且法术模式不生效（无法激活法术迸发）；可纠缠化的核心主动法术技能由发条核心辅助替代第 2 辅助槽（`CalculatorViewModel` 跳过第 2 槽辅助、`TangleResolver.HasClockwork` 发条核心挂满纠缠 `attachLimit = max(1, cap)`）。
- **基础 Lv.5 人造月亮**：每拥有 +1 哨卫数量上限，+1 纠缠数量上限（`TangleResolver.Resolve` 按 `ComputeSentryCapDelta(list)` 计入上限）；每拥有 +1 哨卫数量上限，额外 +20% 发条核心伤害（`HomingFrostBolt` 在 36%~48% 上限之外另加 `20 × 哨卫上限增量`）。
- **45 级**：1320011 我的掌中之物 Lv2-5 召还的投射物额外 +7%/14%/21%/28% 伤害（`HomingFrostBolt.returnFactor` 乘 `1 + 7% × (等级 − 1)`）；1320012 我与命运一同降临 Lv2-5 +7%/14%/21%/28% 冷却回复速度（计入「冷却回复速度」行）；1320013 我与诸我的会晤 Lv2-5 +7%/14%/21%/28% 技能效果持续时间（计入「技能效果持续时间」行）。
- **60 级**：1320021 我会让你无处可藏（静滞天穹期间 -50% 发条核心施法速度、召还追踪；每 +1 弹射次数 +1 最大召还次数上限 +2；每 +1 穿透次数额外 +33%~45% 召还伤害上限 +132%~180%，由 `HomingFrostBolt` 计算）；1320022 我将收拢因果之线（+2 奴役之索最大链接数、传递伤害比例 10%/13%/15%/16%/18%、链接不足时冷却减少最多 +60% / 传递伤害最多 +500%，仅说明）；1320023 我要万物服从于我（统摄 1/1/2/2/2 层上限 20/24/28/32/36，16 层绝对统治权，仅说明）；1320024 我即所有时间的尺度（诸我之我冷却回复速度改为延长冷却、持续时间延长按 200% 作用、每 +2% 冷却回复速度其效果 +5%/6%/6.5%/7%/8% 上限 +100%/115%/130%/145%/160%，`HomingFrostBolt` 作用于诸我之我覆盖率与 FrostBonus）；1320025 我何须亲自动手（-30% 移动速度计入移动速度行；诸我之我期间及结束后 4 秒内额外 +7%/12%/17%/22%/27% 发条核心伤害按诸我之我覆盖率折算；自动召唤 / 击败回复仅说明）。
- **75 级**：1320031 我看今日不是末日（静滞天穹延迟结算 70% 后按 70%/65%/60%/55%/50% 结算、时空倒转冷却 20/19/18/17/16 秒，防御向仅说明）；1320032 我来收取我的报偿（集权 1/1/2/2/2 层上限 30/36/42/48/54、20 层延长静滞天穹 1 秒，仅说明）。
- **追忆复苏「+1 全宇宙尤加存在上限」（500204800）**：最终之人专属，树状特性额外 +1 特性点（`HeroTraitSelection.PointsTotal` 3 → 4，可支配第 4 个特性），第 4 个选中的特性直接满级（`BuildState.TraitRankFor` 返回 `MaxTier`，按选择顺序 `_selectedOrder[3]` 判定）。


## 89. 猫眼·艾瑞卡两系特性计算口径（2027-01-01）

- **电光猫影（基础 710001）**：电光层数按满层常驻 = 3 + 710011 电光闪闪上限增量（+2/2/3/3/4 → 3~7 层）；猫猫灵影对范围内最多 3 个敌人施加等同电光层数的麻痹（冷却 0.4 秒、对每个敌人仅触发一次、持续 10 秒受技能效果持续时间影响），额外麻痹层数 = 电光层数，710032 蓄电方程改为施加麻痹时触发且持续叠加至 10 层（`GameConstants.MaxParalysisStacks`），由 `AffixStatCalculator.ResolveExtraParalysisStacks` 注入 `ParalysisSnapshot`。
- **麻痹效果行**：基础 Lv1-5 +18%/30%/43%/55%/68%，45 级 710012 电镀狸纹额外 +20%/25%/30%/35%/40%（麻痹持续时间翻倍仅说明），75 级 710032 蓄电方程敌人每有 1 层麻痹 +3%/3.5%/4%/4.5%/5% × 10 层 = +30%~50%；60 级 710021 野性电光在「移动速度」行结算后按最终总移动速度加成 × 0.4%（上限 +80%/90%/100%/110%/120%）并入该行；麻痹每层的闪电承伤 = 5% × (100% + 麻痹效果净增益%) / 100。
- **移动速度与额外伤害**：基础 Lv5 人造月亮「如果最近施加过麻痹 +15% 移动速度」按常驻计；710011 每层电光 +3%/5%/5%/7%/7% 移速；75 级 710031 猫驰电掣按每对敌人施加 4 层麻痹累计 10 层满层折算（+20% 移速、额外 +1%/1.5%/2%/2.5%/3% × 10 = 额外 +10%~30% 伤害；+3%~7% × 10 猫猫灵影范围仅说明）；追忆复苏「猫尾充电中」（500203200）猫猫灵影暴击与 +50% 麻痹效果仅说明。
- **寻仇之刺（基础 720001）**：以「被寻仇触发的核心近战攻击技能」作为常驻输出口径，忽略「凌厉持续期间手动使用的核心技能额外 -80% 伤害」；基础 +5%/10%/15%/20%/25% 攻击伤害、Lv5 人造月亮再 +10% 攻击伤害（+20% 寻仇技能范围仅说明），两项合计乘「凌厉效果倍率」= 1 + 720022 疾影潜踪 +99% + 720032 命悬一线灵动祝福层数 × 40%（上限 6/7/8/9/10 层）。
- **45 / 60 / 75 级**：45 级 720011 双刃齐下在双持武器时额外 +10%/15%/20%/25%/30% 攻击伤害（不再提供攻速额外加成与格挡率加成、50% 返还转持续回复仅说明）；60 级 720021 袖手悠游在「角色状态·迅捷」勾选时寻仇额外 +0%/5%/10%/15%/20% 攻击速度（无冷却时间、触媒限制仅说明），720022 疾影潜踪按「无尽寻仇持续期间对劲敌」常驻额外 +30%/45%/60%/75%/90% 伤害（+333% 凌厉持续时间、无尽寻仇替换仅说明）；75 级 720031 猫不可忍双持相同类型武器 +150 攻击暴击值、双持不同类型武器暴击额外 +20% 攻击伤害（按暴击常驻计），每 5%/4%/3%/2.5%/2% 有效暴击率额外触发与每 0.6% 溢出暴击率 +100% 攻击伤害仅说明；75 级 720032 命悬一线近身 2 米额外 +5% 受到的伤害（距离无配置项，仅说明）；追忆复苏「复仇夜凶灵」（500203300）每 3 次寻仇生成幻影与 +30% 幻影伤害仅说明。


## 90. 时空见证者·尤加「时空幻象」计算口径（2027-01-01）

- **基础（1300001）**：拥有 1 个时空幻象，每 1.5 秒（2/3 次/秒 × 施法频率倍率）使用一次核心技能，施法视为玩家自身施法 → 幻象每次施放伤害按当前所选技能「每次击中伤害」结算，并按 `IllusionCount × 频率 × 幻象伤害倍率` 折算为等效施法频率并入总 DPS；Lv2~5 额外 +5%/10%/15%/20% 法术伤害（仅法术技能，乘入每次击中伤害，本体与幻象同享）；Lv5 人造月亮「你和时空幻象每次施法 1.5% 冷却回复速度，持续 8 秒上限 10 层」按满 10 层 = +15% 冷却回复速度计入属性行（与「咱俩真棒」形成联动）。
- **45 级 1300011 咱俩真棒**（唯一候选，携带本源追忆时强制激活）：基础 +60% 施法频率；每有 +5% 冷却回复速度或额外 2.5% 冷却回复速度，+5%/7%/9%/11%/13% 施法频率；折算权重 = 冷却回复速度行普通提高%（`FlatTotal`）+ 2 × 额外净增益%（`(ExtraFactor−1)×100`），向下取整 ÷5 为档数。
- **60 级 1300021 搞快点搞快点**：施法动作仅说明；施法速度加成（「施法速度加成」行 + 「额外施法速度加成」行）的 50%/55%/60%/65%/70%（上限 +300%）以额外乘区作用于幻象伤害（不影响本体）。
- **60 级 1300022 去码头整点蓝条**：封印 25% 最大魔力（仅说明）；幻象不再有施法频率限制 → 改用本体核心技能每秒施法频率；每有 +4% 时空幻象施法频率（含 1300011 加成），额外 +1%/1.15%/1.3%/1.45%/1.6% 幻象伤害（按档数向下取整）。
- **75 级 1300031 我成幻象了**：无法释放核心技能（本体频率因子 0，仅幻象输出）；+1 幻象上限（共 2 个）；幻象伤害额外 -5%/-1%/+3%/+7%/+11%；-30% 移动速度计入移动速度行。
- **75 级 1300032 我没蓝了**：幻象施法消耗玩家魔力（仅说明）；最近每次消耗魔力额外 +5%/6.3%/7.5%/8.8%/+10% 你和时空幻象伤害，按满 10 次 = +50%~100% 通用额外伤害乘区（本体与幻象同享）。
- **追忆复苏**：「意念制导专家」（500200800，幻象消耗法术迸发时也为尤加消耗、额外 -20% 法术迸发击中伤害）与「第五宇宙速度」（500200900，额外 -99% 法术迸发充能速度、使用技能 100% 几率立即获得 2 层充能间隔 0.03 秒、额外 -20% 法术迸发击中伤害）登记为机制说明（0 值）。


## 91. 汐语·赛琳娜两系特性计算口径（2027-01-01）

- **与海潮同歌（基础 1700001）**：配置项「高歌状态」（默认勾选，高歌）决定吟游 / 高歌；接触海潮获得海潮效果，玩家额外 +15% 伤害 × 海潮效果倍率（本体与幻象 / 召唤物同享的通用额外乘区），海潮上的敌人受到额外伤害按基础 Lv1~5 +0/5/10/15/20% × 海潮效果倍率（直击 / 持续 / 召唤物承伤均生效）。
- **海潮效果倍率**：1 + 高歌 +80% + 1700011 海面下的抒情曲 min(上限 90/100/110/120/130%, 技能范围行净增益%) + 1700021 海沫的夜曲 min(5, 引导层数上限总额) × 16/18/20/22/24% + 高歌且 1700031 沉没一切的船歌 2 秒 × 35/45/55/65/75%（按持续 ≥2 秒满层） + 吟游且 1700032 流向远方的汐语 +60/70/80/90/100%。
- **海潮额外效果**：1700012 水波上的咏叹调对海潮上敌人额外 +10/13/16/19/22% 伤害（与基础敌人承伤相加后乘海潮效果倍率）；1700022 海潮的牧歌每在海潮上移动 1 米额外 +1/1.3/1.6/1.9/2.2% 伤害，按满 15 层 × 海潮效果倍率计入玩家额外伤害；高歌状态 -20% 攻击和施法速度、-20% 移动速度（额外乘区）；吟游 / 高歌形态切换、泡沫与吟游之歌、海潮持续时间 -50%/-40% 及人造月亮 +10% 技能范围 / +15% 技能效果持续时间仅说明；追忆复苏「海潮永不息」（500204000）：吟游视为高歌（含 +80% 海潮效果与 -20% 攻击施法速度），并取消高歌 -20% 移动速度惩罚。
- **与深海共舞（基础 1710001，树状）**：基础额外 -20/-15/-10/-5/+1% 地面技能伤害（仅所选技能带「地面」标签时生效）；核心地面技能跟随玩家与非核心地面技能无法造成伤害仅说明；Lv5 人造月亮「地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32%」由 `HeroTraitEffectBuilder` 通用特性文本解析覆盖技能自带每层数值（按「地面蓄能层数」行满层折算）。
- **45 / 60 / 75 级**：1710011 碎梦的螺旋（赤潮敌人额外 +35/45/55/65/75% 受到伤害）与 1710031 我所诅咒的乐园（不祥诅咒敌人额外 +10/15/20/25/30% 伤害）相加作为常驻敌人承伤乘区（直击 / 持续 / 召唤物）；1710012 层染的裙裾 +50/75/100/125/150% 地面蓄能回复速度，法术迸发上限增量同样作用于地面蓄能层数上限（最多 +2/2/3/3/3）；1710021 绝音断骨 +1 地面蓄能层数上限与 Lv2~5 +5/10/15/20% 魔力封印补偿；1710022 绯浸裙锋每封印 3% 生命（配置项「已封印生命」）额外 +1/1.2/1.4/1.6/1.8% 地面技能伤害；1710013 赤影、1710032 暴击值转持续时间与收割、1710041 舞步状态、追忆复苏「残忍红舞鞋」（500204700）登记为机制说明（0 值）。

## 92. 华贵辅助技能 Tier 档位与数值折算（2027-01-02）

- **Tier 文本**：`Skill.TierTexts`（Tier 0 最好，按升序）；`TierTextAt` 越界取最近档位；`EffectTextAt(level, tier)` = 基础描述 + 所选档位效果（普通辅助等同 `TextAt`）。148 个华贵辅助均有 3 档。
- **档位来源**：技能页第 3 辅助槽 Tier 下拉（`SkillNodeViewModel.SelectedSupportTierOption`）→ `SkillLoadout.SetSupportTier`（夹取 / 重置）；`CalculatorViewModel` 采集 `SupportTiers` 字典；`EffectiveSupportResolver` 写入 `EffectiveSupport.Tier`；`BuildDataTransfer` 导出 / 导入 `SkillSupportSnapshot.Tier`（旧快照 = Tier 0）。
- **Tier 行解析（`MagnificentSupportEffectParser`，在 `SupportDamageResolver` 中对 `TierTextAt(entry.Tier)` 逐行分流）**：
  - 无条件：「被辅助技能额外 ±N% 伤害 / 击中伤害」→ 额外伤害；「被辅助技能额外 ±N% 冷却回复速度 / 贯注速度 / 技能范围 / 投射物速度」→ 对应属性行；「被辅助技能召唤的召唤物额外 ±N% 伤害 / 生命」→ `SummonExtraDamageBonus` / `SummonMaxLife` 行。
  - 条件行：冰封敌人（`IsMonsterFrozen`，含召唤物版本）、周围只有一个敌人（`NearbyEnemyCount == 1`）、已损生命满上限 33% / 38% / 45%（`IsLifeNotFull`）、移动叠乘满层（`IsMoving`；`Stacked(per, cap, multiplicative: true)` = (1 + 每层% ÷ 100)^层数 − 1）、2 秒内 / 最近每释放一次叠层（满层加算 每层% × 次数）、每层引导层数（× `GuideLayerCount` = 引导层数上限行总值）、最近每产生 1 次爆炸满 20 次（技能范围 +2% × 20、额外伤害 每层% × 20）。
  - 距离衰减行（范围中心 / 8 米内越近）按上限计入；区间一律取上限；叠层默认加算、写明「叠乘」按叠乘。
  - 无法折算的机制行（技能替换、新触发、爆炸 / 幻影 / 连携起手技限定等）只登记 `SupportMechanicNote`，不计为已实现。
- **魔力封印补偿**：`ManaSealCalculator` 对被动行辅助读取 `EffectTextAt(supportLevel, entry.Tier)` 并解析 `PassiveSkillReservationInput.SupportTiers`（如「被辅助技能 -50% 魔力封印补偿」→ 狂猛 50% 固定保留变为 100%）；`ResolveAuraSupportEffect` 同样按档位拼接文本扫描光环效果。
- **登记与测试**：`docs/未实现技能库.MD` 新增「已实现：华贵辅助技能」11 个（`Focused_Slash_Duel_Magnificent`、`Flame_Slash_Immediate_Threat_Magnificent`、`Berserking_Blade_Desperation_Magnificent`、`Frost_Terra_Rime_Magnificent`、`Summon_Frost_Magus_Piercing_Cold_Magnificent`、`Scorching_Beam_Supercharge_Magnificent`、`Scorching_Beam_Shockwave_Magnificent`、`Lightning_Beam_Relentless_Magnificent`、`Thunder_Focus_Quickstep_Magnificent`、`Acuteness_Focus_Sharpening_Magnificent`、`Gale_Slash_Onslaught_Magnificent`），其余 137 个含机制行保持未实现；`MagnificentSupportAffixTests` 10 项。


## 93. 被动技能数值折算口径（2027-01-02）

- **适用范围**：`skills.json` `passive` 55 个（全部取 40 级满级文本）：光环 40、贯注 10、魔灵 5。技能页被动栏各行直接以效果行进入词缀列表（`BuildSkillGroups` pass 1 / 4 / 5），无需额外解析器。
- **光环被动**：光环行文本按实际光环效果缩放——`实际光环效果% = (100 + 通用光环效果% + 该光环专属% + 光环辅助普通%) × 光环辅助额外乘区 × 叠层额外乘区`；`AuraEffectBonus.ScaleText` 只缩放不含机制 token（「不受 / 该技能 / 被辅助技能 / 几率 / 上限 / 每 / 时， / 否则」）的行，其余原样展示且不放大。叠层行「每层增益使该技能额外 N% 光环效果，持续 T 秒，最多增加 M 次（不受光环效果影响）」按满层折算 `N% × M` 并入额外光环效果乘区（暴虐 / 精密暴虐 = 2.5% × 40 = +100%，与「前期光环效果」词缀 / 辅助乘区相乘），行文本本身不缩放。
- **贯注被动**：只有「激活贯注，获得增益：」下的数值行进入计算：`额外 N% 元素伤害` → 额外伤害行（`ExtraDamageBonus`，按元素筛选进 DPS）；`+N% 创伤 / 凋零 / 点燃几率` → 对应异常几率行；`附加 A - B 基础创伤 / 凋零 / 点燃伤害` → 异常基础点伤行（`DotTraumaFlat` / `DotWitherFlat` / `DotIgniteFlat`，并计入 `DotTotalFlat`）。贯注值获取 / 满值触发 / 技能伤害说明行与精密版「该技能额外 +4% 伤害」不参与计算（`IncludeInCalculation = false`，仅展示）。
- **魔灵被动**：仅「魔灵之源：」下的效果行参与计算；计算文本去掉「获得…之源，使召唤者」前缀后按 `魔灵之源效果倍率 = 1 + (Σ 词缀 / 辅助 / 宿命「+N% 魔灵之源效果」) ÷ 100` 放大每段第一个数值（按「，」分段），减伤行按「至多额外 -50%」封顶 50%。落点：攻击和法术暴击值 → `AttackBaseCritValue` / `SpellBaseCritValue`（固定值 +N）；「每秒回复 N% 最大生命和最大护盾」→ `RecoveryCalculator.LifeShieldRegenRegex`，同时进 `LifePercentRegen` 与 `ShieldExtraPercentRegen`；「攻击和施法速度」→ 普通攻速 / 施法速度（`AttackSpeed` / `CastsPerSecond`），「额外 +N% 伤害」→ 额外伤害行；「额外 -N% 受到的击中伤害」→ `HitDamageReduction`（`HitTakenLabel` 支持「击中」）；「额外 -N% 受到的持续伤害」→ `DotDamageReduction`。
- **标签限定数值行**：`近战技能 N% 暴击值` 仅所选主技能带「近战」标签时计入攻击 / 法术暴击值（百分比提高，`CustomLabel = 近战技能暴击值`）；`+N% 近战攻击速度` 仅「近战」主技能计入攻击速度行；`额外 N% 投射物造成的异常伤害` / `额外 N% 范围技能造成的异常伤害` 在 `DotDamageCalculator.CollectAnomalyDamageAffixes` 中按「投射物」/「范围」标签计入异常伤害独立乘区（普通「异常伤害」与「攻击造成的异常伤害」口径不变）。
- **登记口径**：只做数值折算、其余留未实现——仅「全部效果行均为可数值折算行、无未折算机制行」的 34 个光环被动登记已实现；含机制行的 21 个（激进号令 2：召唤物侵略性无对应计算行；暴虐 2：触发叠层描述；领域扩张 2：条件行中条件异常伤害行按条件分句跳过，其余条件行按常驻计入；贯注 10：贯注值机制；魔灵 5：召唤 / 重聚 / 技能列表）保留未实现，其数值行仍按上述口径参与计算。

## 94. 崇高辅助技能逐条实现口径（2027-01-02）

- **适用范围**：`skills.json` `supportType == "noble"` 165 个（全部带 3 档 TierTexts：Tier 0 最好）。解析入口 `NobleSupportEffectParser`（`TryApplyTier` / `TryApplyBase`），在 `SupportDamageResolver` 中对 Tier 行与基础行分流；识别的机制行登记为结构化 `NobleMechanicEffect`（`SupportDamageResult.NobleMechanics`），未识别行进 `MechanicNotes`。
- **条件口径（沿用华贵）**：条件从配置项 / 计算上下文 / 属性行取值（`SupportEffectContext` 新增 SkillRangePercent / ProjectileCount / SlashChance / ComboPoints / SummonArmor / IsUsingGun / MovementSpeedPercent 等 19 个字段，由 `CalculatorComputation.EnrichNobleSupportContext` 构造）；带上限按满层，距离衰减按上限，区间取上限，叠乘按 (1+每层%÷100)^层数−1 换算。
- **结构化机制消费点**：
  - 冷却时间覆盖（「被辅助技能现在拥有 N 秒冷却时间」）：`DpsCalculator` 每秒频率按 `1/N` 封顶；
  - 投射物数量固定（「被辅助技能发射的投射物数量固定为 N」）：`AffixStatCalculator.CalcProjectileCountRow` 按 N 封顶，公式说明标注；
  - 同目标霰弹衰减（「多条闪电链会以同一个敌人为目标…霰弹效应衰减系数为 N%」）：`DpsCalculator` 每次施放命中倍率 = 1 + 弹射次数 × (1 − N%)（仅非投射物技能）；`SkillShotProfileResolver` 对声明同目标的连锁技能也解析衰减快照；
  - 必定斩击（「被辅助技能必定斩击」）：斩击几率行按 100% 生效（上下文 SlashChance 与属性行覆盖双通道）；
  - 伤害幸运（「被辅助技能伤害幸运」）：经 `DamageLuckResolver` luckTexts 解析为 roll 2 次取高。
- **登记口径**：全部 165 个逐行折算或登记机制并消费，标为「已实现」（`gen_unimplemented_skills_md.py` 的 `NOBLE_SUPPORT_ALL_IMPLEMENTED`，判定口径第 8 条，已实现 414 → 579 / 766）。


## 95. 专属辅助（华贵 / 崇高）等级 Lv.1~5 与 Tier roll 值口径（2027-01-02）

- **等级**：华贵 / 崇高专属辅助（313 个）只有 Lv.1 ~ Lv.5，默认 Lv.5；每级使被辅助技能额外 +4% 伤害（`SkillRules.SpecialSupportMinLevel = 1` / `SpecialSupportMaxLevel = 5` / `SpecialSupportDefaultLevel = 5` / `SpecialSupportExtraDamagePerLevel = 4`）。`Skill.MaxLevel` 对专属辅助返回 5；`Skill.TextAt(level)` 走 `SpecialSupportTextAt`，把「被辅助技能额外 +N% 伤害」或「被辅助技能召唤的召唤物额外 +N% 伤害」行改写为 `Lv × 4%`（Lv.5 = +20%，与原满级文本一致）；无该行的「寒冰传送：履冰（崇高）」保持原文；`SkillLevelBonus.Resolve` 有效等级上限对该类技能为 5。
- **Tier roll 值**：Tier 档位文本里的括注数值区间（如 `(75–85)%`、`(-8–-6)%`、`(6.5–7.0)%`）与装备词缀保持一致支持 roll：`SkillTierRoll.ExtractRanges` 按出现顺序提取区间，`SkillTierRoll.RollValues` 生成可选值（整数区间跨度 ≤ 100 列全部整数，否则 10 等分取点，固定值无选项），`SkillTierRoll.Materialize(text, ratios)` 按比例 [0, 1] 线性插值替换为具体数值（缺省比例 / 超界按 1 = 上限满值，未传入的后续区间保持比例 1）；`Skill.TierTextAt(tier, rollRatios?)` / `EffectTextAt(level, tier, rollRatios?)` 接收比例，不传时返回含区间原文。
- **装配 / 透传 / 存档**：`SkillLoadout.GetSupportRolls` / `SetSupportRolls`（钳到 [0, 1]，空 = 满值；`SetSupportTier` 换档位与重放 / 清空辅助时 roll 复位为满值）；`EffectiveSupport.RollRatios` 由 `EffectiveSupportResolver`（`supportRolls`）、`SupportDamageResolver`、`ManaSealCalculator`（`PassiveSkillReservationInput.SupportRolls`）、`CalculatorComputation`（`CalculatorComputationInput.SupportRolls`）、`CalculatorViewModel` 采集透传；BD 快照 `SkillSupportSnapshot.Rolls` 导出 / 导入，旧快照缺省按满值。
- **界面**：技能页选中专属辅助时先弹出配置弹窗（等级 Lv.1~5 / T 阶 Tier 0~2 / roll 逐区间下拉 / 效果预览，默认 Lv.5、Tier 0、满值），确认后才写入 Loadout；已装配专属辅助卡片名称下显示「编辑」按钮（不再显示等级 / 档位下拉），点击以当前配置重新打开弹窗。


## 96. 导出 Excel 不再输出契灵「不生效」词条（2027-01-02）

- **用户反馈**：「计算页导出 excel 中，导出了契灵未生效词条；实际契灵不存在未生效词条」。
- **原因**：`EffectiveAffixExporter.AppendPactSpiritIneffective` 此前把两类并非契灵实际词条的内容补成「不生效」行：一是非当前契灵等级的外环历史档位差异行（升阶奖励表低等级数值，仅用于展示等级成长，不是当前生效词条）；二是已被命运替换的内/中环原节点（节点已被命运替换，原节点效果不存在，并非一条不生效词条）。
- **修复**：删除 `AppendPactSpiritIneffective` 及其调用，导出工作簿不再包含来源页签为「契灵」的「不生效」行；契灵当前等级外环属性与未被命运替换的契约盘节点仍经 `BuildAffixList.BuildPactSpiritGroups` 正常导出为「生效」行，已安装命运仍由「宿命」页签单独导出（未激活双生命运仍标「不生效」）。
- **同步**：更新 `EffectiveAffixExporter` 类注释与统计说明、计算页导出按钮 ToolTip；更新 `EffectiveAffixExportTests.ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns` 断言契灵无「不生效」行且不包含被替换节点/非当前等级外环说明。

## 97. 追忆复苏 +20% 基础属性加成的作用范围与稀有度（2027-01-02）

- **规则修正**：三档基底数值表不变（稀有 30 级 +70 / 卓越 40 级 +90 / 至臻 50 级 +110）；游戏内「追忆复苏概率获得的 +20% 基础属性加成」仅作用于**带有追忆复苏词缀的那件英雄追忆**，且仅**稀有（30 级）与卓越（40 级）**可获得，**至臻（50 级）不适用**。
- **Core**：`MemoryRules.BaseAttributeBonusRarities` / `CanHaveBaseAttributeBonus` 改为 Rare / Excellent；`MemoryState.CanHaveBaseAttributeBonus` 增加 `RevivalAffix is not null` 门禁；`SetBaseAttributeBonus20(true)` 对无复苏词缀或至臻追忆抛异常；`SetRevivalAffix(null)` 与 `SetRarity` 自动清除已开启的加成；`MemoryLoadout.SetRevivalAffix` 转移复苏词缀时随之清除原槽位加成，`RebuildBaseTraitMemory` 不再向 0 号基础特性槽复制该加成；`BuildDataTransfer.ApplyMemorySlot` 先应用复苏词缀再校验并应用 `BaseAttributeBonus20`，无复苏词缀 / 至臻存档标记忽略并写入警告。
- **App**：`MemoryEditorViewModel.CanSelectBaseAttributeBonus` 改绑 `memory.CanHaveBaseAttributeBonus`，`BaseAttributeBonusText` 按「未装配复苏词缀 / 0 号槽 / 至臻 / 可获得的稀有·卓越」分别给出提示；角色页底部说明同步。
- **App 基础词条候选数值**：`MemoryPickerCandidateViewModel` 新增稀有度参数，基础词条 `SampleText` 改用 `definition.TextAt(definition.TierIndexForRarity(rarity))` 与稀有度徽标（不再固定 `TextAt(0)` 显示至臻最高值 +110），固有 / 随机候选仍取最优档；选择器标题同步提示当前稀有度与等级。
- **测试与验证**：更新 `MemoryOptionalSlotsTests` 稀有度与复苏绑定断言，新增 `BaseAttributeBonus20_OnlyFollowsRevivedHeroMemory`；全量 Release **1805 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。


## 98. 未实现技能库：纯描述文本词条移至「无需实现」（2027-01-02）

- **用户口径**：「辅助激发技能。」「辅助位移技能。」「辅助被动技能。」「辅助光环技能。」等属于纯描述文本词条，不产生数值、也不属于待实现机制，应移至「无需实现」；同时列出其他类似的「辅助XX技能」词条一并列入无需实现。
- **修改**：`tools/gen_unimplemented_skills_md.py` 新增纯描述文本判定（`is_pure_description_line` / `strip_pure_description_segments`），识别 `辅助…技能。`、`无法辅助…`、`该技能只能安装在…`、`被辅助技能无法…` 等纯兼容 / 槽位限制说明行；重生成 `docs/未实现技能库.MD` 时从「已实现：普通辅助技能」的已实现效果列中剔除这些行，并在文末新增「无需实现：纯描述文本词条」节按词条原文归并列出（含出现技能数与技能 ID）；判定口径第 5 条补充说明。
- **结果**：生成「无需实现：纯描述文本词条」共 95+ 条（含辅助激发 / 位移 / 被动 / 光环 / 投射物 / 攻击 / 法术 / 召唤 / 防护 / 诅咒 / 连携 / 灵药 / 魔灵 / 智械 / 触媒槽位限制等全部类似纯描述行），各技能已实现效果列不再包含纯描述文本行。

## 99. 计算页技能模式：纠缠 / 迸发可选门槛（2027-01-02）

- **用户口径**：纠缠——选中技能必须装备了「法术纠缠」辅助技能时才允许选择，或者英雄特性为「最终之人」；迸发——玩家法术迸发层数上限不为 0。
- **Core 规则（`SkillModeRules.AllowedSpellModes`）**：非法术主动技能 `(false, false)`；`isUltimateOne && !isCoreActiveSkill`（最终之人被动 / 主动第 1 行以外技能）`(false, false)`；其余返回 `(isUltimateOne || hasSpellTangleSupport, spellBurstCapStacks > 0)`。
- **Core 计算**：`CalculatorComputation.Compute` 将 `SpellBurstCalculator.Resolve` 提前到技能模式判定之前；`hasSpellTangleSupport = TangleResolver.HasSpellTangleSupport(resolvedSupportLevels)`（有效辅助视图，含辅助槽与词缀授予）；`effectiveSpellMode` 仅在接受且满足门槛时取 `Tangle / Burst`，否则 `Normal`（纠缠模式不再在未装备法术纠缠且非最终之人时生效；迸发模式在层数上限 0 时回落普通）。
- **App**：`SkillModeOption.BuildSpellOptions(allowTangle, allowBurst)`（恒含普通），`SkillModeOption.Build` 末尾两个可选参数默认 true；`CalculatorViewModel._lastSpellBurstCapStacks` 取计算结果 `StatResults[CalcAffixStatRow.SpellBurstCapStacks].ResultValue`；`ApplySkillModeKind` 每次调用（技能切换与每次结果应用）按当前英雄（`HeroTraitSnapshot.Capture(_state)?.IsTheUltimateOne`）、选中技能辅助槽 `Spell_Tangle`（`HasSpellTangleSupportEquipped`）与层数上限重建 `SkillModeOptions`（`SequenceEqual` 未变不通知），当前模式失效时优先匹配保留其他维度 + 法术「普通」的组合，否则首项；`ApplyComputationResult` 检测 `_selectedSkillMode.SpellMode` 被回退时调用 `UpdateOutputGroupVisibility` 并 `ScheduleRefresh` 补算。

## 100. 角色页药香师药材三选一配置（2027-01-02）

- **界面**：`CharacterView.xaml` 在「英雄特性」卡片里、特性图标（节点图）上方新增药香师｜赛琪专属一行四组药材三选一下拉框（伤害 / 防御 / 功能·辛味通窍盐 / 特殊·复调甘草酊），仅 `SagePanel.IsVisible` 为真时显示；下拉样式 `SageHerbComboBoxStyle` 复用角色页 `RollComboBoxStyle`。
- **状态联动**：`CharacterViewModel` 新增 `SagePanel`（`SageTraitPanelViewModel`），与 `CalculatorViewModel.SagePanel` 共用同一 `BuildState.SageTraits`；订阅 `SageTraits.PropertyChanged` 与 `SelectedHeroId` 变化刷新，导入配置 `ReloadFromState` 同步刷新，`Dispose` 注销订阅。角色页与「计算」页任一处选择药材均实时双向同步并触发计算刷新。
- **验证**：全量 Release **1805 项**测试通过，App Release 编译 0 警告 0 错误。

## 101. 英雄追忆同类别互斥修正（2027-01-02）

- **规则修正**：用户确认「英雄追忆的固有词缀可以和随机词缀出同一条词缀」，但「两条固有词缀、两条随机词缀不会出现相同词条」。互斥范围由 2 固有 + 2 随机共 4 槽收敛为**同类别内互斥**：2 条固有之间、2 条随机之间不可同类型（同名 / 同属性键）；**固有与随机之间允许出现同一条词缀**；基础词条仍不参与。
- **Core**：`MemoryState.FindAffixOccupiedSlotLabel` 仅在 `slot == Inherent` 时遍历 `_inherent`、在 `slot == Random` 时遍历 `_random`；`SetInherent` / `SetRandom` 异常文案与 `BuildDataTransfer.ApplyMemoryArray` 导入注释同步；导入时仅丢弃同类别重复项。
- **App**：`MemoryViewModels` 的候选 `OccupiedSlotLabel` / `IsDuplicateBlocked` 注释与 `OpenPicker` 标题提示更新为「同类别 2 槽不重复同类词缀；固有与随机可出现同一条」。
- **测试**：`MemoryTests` 更新 `InherentAndRandomAffixes_CannotRepeatSameTypeWithinSameCategory` 与 `BuildDataTransfer_Import_DropsDuplicateMemoryAffixTypesWithinSameCategory`，覆盖固有与随机同名同属性键共存、同类别重复拒绝、同槽位重选与导入去重；全量 Release **1805 项**测试通过，App Release 编译 0 警告 0 错误。

## 102. 熔火贯注：火石（华贵）机制实现（2027-01-02）

- **用户口径**：① 携带「熔火贯注：火石（华贵）」（`Flame_Focus_Flint_Magnificent`）后，被动「熔火贯注」（`Flame_Focus` / `Precise_Flame_Focus`）视为持续技能；② 「熔火贯注」改用 tlidb「熔火打击」（https://tlidb.com/cn/Melting_Strike）描述：「向敌人坠落一颗陨石，落地后对半径 4 米内的敌人造成 20-20 法术火焰伤害，然后对这些敌人每秒造成 498 持续火焰伤害，持续 1 秒。该技能的基础暴击值为 0。」，基础持续火焰伤害 = 498。
- **Core 派生入口（新增 `src/TorchlightBuild.Core/Skills/FlameFocusFlintSkill.cs`）**：常量 `FlintSupportId / FlameFocusId / PreciseFlameFocusId / BaseDotFireDamage = 498 / MeltingStrikeDescription`；`IsFlameFocusPassive` / `IsFlintSupportId` / `IsFlintSupport` / `RowHasFlintSupport(loadout, passiveRow)`（遍历该被动行 5 个辅助槽）/ `TryBuildForPassiveRow(loadout, passiveRow)` / `BuildDerivedSkill(passive)` / `IsDerivedSkill(skill)`。派生技能视图保留原 id / 名称 / `SkillKind.Passive` / 原标签（范围、贯注、火焰、法术、力量、智慧、被动）与面板，追加「击中 / 持续 / 持续伤害」标签，`simpleText / detailsText` 替换为熔火打击原文（无成长表）。
- **计算模式（`SkillCalcModeRules.AllowedModesById`）**：`FlameFocusFlintSkill.IsDerivedSkill(skill)` → 仅 `[Dot]`（默认 `Dot`）；未携带火石的「熔火贯注」保持 `[Hit, Dot]`、默认 `Hit`。
- **持续点伤（`DotDamageCalculator.Calculate`）**：对派生技能放宽 `SkillDotRegex` 行的「敌人」排除词（仍保留「受到 / 召唤物」），使「然后对这些敌人每秒造成 498 持续火焰伤害」计入 `DotFireFlat`（贡献来源「技能描述 Lv.x」）；`IsDotSkill` 命中；派生技能带「持续」标签 → `StatusEffectResolver.IsDotSkill` 为真（折磨等持续向状态生效）。命中段「20-20 法术火焰伤害」按法术面板解析，不进入持续点伤池。
- **辅助增伤**：火石基础「被辅助技能额外 +20% 伤害」与所选 Tier 额外伤害（Tier 0 +(32–36)% / Tier 1 +(28–30)% / Tier 2 +(24–26)%，区间取上限 → ×1.36 / ×1.30 / ×1.26）× 基础 ×1.20 计入额外伤害乘区（`ExtraDamageBonus` 行），并随通用额外乘区作用于持续秒伤。
- **计算页（`CalculatorViewModel`）**：`ResolveSkillSelection` 被动循环中，若该行被动为熔火贯注 / 精密熔火贯注且辅助槽装备火石，追加派生选项（`CalculatorSkillOptionViewModel.DerivedSkill` / `IsFlintDerived`，显示位置后缀「· 熔火打击」）；`RunRefreshAsync` 以派生技能视图为该行 `SelectedSkill` 并照常读取该被动行 5 个辅助槽（含 Tier / rolls）；`ResolveSkillForMode` 返回派生视图使 `ApplyModeRulesForSkill` 将模式收敛为「持续」并作为默认模式；`ApplyComputationResult` 选项比较纳入 `IsFlintDerived`。
- **未折算（登记于 `docs/未实现技能库.MD` 华贵辅助「保留未实现的华贵辅助（部分机制已实现）」表）**：击败敌人时不再消耗贯注值或触发被辅助技能、被辅助技能不再产生爆炸而是发动熔火打击的触发机制、贯注值达 100 后其他技能击中消耗并触发被辅助技能、持续伤害状态无法扩散、基础暴击值为 0（`SkillInnateAffixResolver` 仅解析主动技能，派生技能为被动）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/FlameFocusFlintTests.cs` 6 项（派生视图标签 / 描述、模式仅持续 + 默认持续、装配行派生判定、498 火焰持续点伤与持续秒伤、火石 +20% × Tier 上限进入额外乘区、端到端状态装配）；全量 **1856 项**测试通过，Debug 构建 0 警告 0 错误。
- **文档**：`docs/未实现技能库.MD`（生成器新增 `MAGNIFICENT_SUPPORT_PARTIAL` 并重生成）、`AGENTS.md` 第 73 节、`docs/功能现状.md`、`docs/当前进度.md`。

## 103. 核心天赋「博闻强识」：主动技能槽装备贯注技能（2027-01-02）

- **用户口径**：「博闻强识机制实现，天赋点出博闻强识后，核心技能位可以带贯注技能」；按词缀原文生效范围覆盖全部主动技能 5 行（含第 1 行核心技能位）。
- **词缀原文（修正断行）**：天赋板 `Steel_Vanguard`（钢铁先锋）核心天赋 `c-24-2`（词缀 id `talent.Steel_Vanguard.c-24-2`），`talents.json` 描述由 `+50% 贯注技能魔力封印补偿允许在主动技能槽位装备贯注技能`（两段被合并）修正为三段：`额外 +100% 贯注技能伤害` / `+50% 贯注技能魔力封印补偿` / `允许在主动技能槽位装备贯注技能` + 备注 `（神格生效上限：1）`；`tools/fetch_tlidb_talent_trees.py` 的 `clean_text` 同步补换行规则。`divinity_slates.json` 中神格词条文本未改（属另一来源）。
- **解锁判定（新增 `src/TorchlightBuild.Core/Talents/TalentUnlockRules.cs`）**：常量 `BroadKnowledgeBoardId = "Steel_Vanguard"` / `BroadKnowledgeCoreId = "c-24-2"` / `BroadKnowledgeName = "博闻强识"` / `BroadKnowledgeAffixId` / `FocusTag = "贯注"` / `AllowFocusInActiveSlotsText`；`IsFocusSkill(skill)` = `SkillKind.Passive` 且带「贯注」标签（共 10 个：`Acuteness_Focus / Corrosion_Focus / Ice_Focus / Thunder_Focus / Flame_Focus` 及各自 `Precise_` 版）；`IsBroadKnowledgeSelected(allocation)` 同时校验天赋板 id 与核心天赋 id（其他天赋板的同名 `c-24-2` 不误触发）；`IsBroadKnowledgeSelected(loadout)` 遍历 4 个槽位；`AllowsFocusInActiveSlots(loadout)`；`CanEquipInActiveSlot(skill, unlocked)`。
- **技能装配（`SkillLoadout`）**：构造新增可选 `Func<bool>? focusInActiveSlotsUnlocked`（缺省恒未解锁，独立构造的技能栏只接受主动技能）；新增 `FocusInActiveSlotsUnlocked` 属性实时查询；`SetSkill` 主动行允许 `SkillKind.Active`，解锁后额外允许 `IsFocusSkill`（含第 1 行核心技能位），未解锁放贯注被动抛 `ArgumentException`（文案提示需点出天赋「博闻强识」），其余被动 / 辅助仍拒绝；新增 `RemoveFocusFromActiveSlotsIfLocked()`（未解锁时清空主动行中的贯注被动，`SetSkill(..., null)` 连带清空该行辅助槽，第 1 行使按默认技能回填）。
- **状态联动（`BuildState`）**：构造时把 `() => TalentUnlockRules.AllowsFocusInActiveSlots(_talents)` 传给 `SkillLoadout`；`NotifyTalentsChanged()` 先调用 `_skills.RemoveFocusFromActiveSlotsIfLocked()` 再通知属性变化（天赋加减点 / 取消核心 / 重置 / 导入后自动清理失去解锁的主动槽贯注）。
- **导入导出（`BuildDataTransfer.Import`）**：天赋块移至技能块之前（注释：天赋先于技能，确定博闻强识等解锁规则）；技能还原类型校验允许主动行中的贯注被动（已解锁时还原并照常恢复等级、辅助、Tier、Rolls）；未解锁时跳过该行并警告「主动技能栏第 N 行装备贯注技能「XX」需点出天赋「博闻强识」，已留空/默认。」（第 1 行回填默认主动技能）。
- **技能页（`SkillViewModel` / `SkillSlotRowViewModel`）**：已点出博闻强识时主动技能选择弹窗在主动技能列表末尾追加 10 个贯注被动（`PickerHintText` 提示「主动技能槽可装备贯注技能」）；监听 `BuildState.Talents` 变化，解锁状态切换时 `ReloadFromState()` 重新同步技能行；`SkillSlotRowViewModel.SkillLevelOptions` 改为随当前主技能动态重建（主动行放入贯注被动时上限 40 级，普通主动 21 级；缺省仍按行类型 21 / 40）。
- **词缀列表（`BuildAffixList.BuildSkillGroups`）**：贯注分段（pass 4）解锁后追加扫描主动 5 行（副标题「主动栏第 N 槽 · Lv.x」），数值增益行仍按 `IsFocusGainLine` 接入计算（额外元素伤害 / 异常几率 / 附加基础异常伤害）。
- **计算页（`CalculatorViewModel` / `SkillCalcModeRules`）**：`AllowedModesById` 对贯注被动返回仅 `[Buff]`（默认「增益」；携带火石的派生熔火打击仍优先判为仅 `[Dot]`）；`ResolveSkillSelection` 主动行选项对贯注被动按「被动」显示（`isAttack=false`、`kindText="被动"`，`IsPassive=false` 仍按主动行读取等级 / 辅助），主动行「熔火贯注 / 精密 熔火贯注」辅助槽携带火石时追加派生选项（`FlameFocusFlintSkill.TryBuildForRow(loadout, isPassive:false, row)`，位置「N号位 · 熔火打击」）；`ResolveSkillSelection` 保留原选择时同时比对 `IsFlintDerived`，避免刷新后从熔火打击派生选项（持续）被重置回普通熔火贯注（增益）；`RunRefreshAsync` 采集 `PassiveSkillReservationInput` 时，除被动 4 行外追加主动 5 行中的贯注被动（`IsActiveSlot: true`，等级按 `isCoreSkill: row == 0` 解析，辅助 / Tier / Rolls 读该主动行）；`ManaSealCalculator` 新增 `PassiveSkillReservationInput.IsActiveSlot`，为 true 时不参与「N 个被动技能栏被 N 级 XX 辅助」词缀授予辅助，但照常结算固定 20% 魔力封印与「+50% 贯注技能魔力封印补偿」（按技能「贯注」标签匹配）。
- **伤害词缀**：`额外 +100% 贯注技能伤害` 经通用标签解析按所选技能 `贯注` 标签生效（直击额外乘区 `ComputeExtraDamageByElement` / 持续链路 `CollectTaggedNormalDamageContributions`、`CollectTaggedDeepenContributions` 既有逻辑，未改代码）；`+50% 贯注技能魔力封印补偿` 由 `ManaSealCalculator` 按标签计入普通补偿乘区。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/TalentBroadKnowledgeTests.cs` 10 项（描述三段断行；仅 `Steel_Vanguard` + `c-24-2` 解锁；10 个贯注被动主动 5 行可装备且 40 级、非贯注被动 / 辅助仍拒绝；取消核心后主动槽清理与第 1 行默认技能回填；词缀列表主动栏分组与天赋板 2 核心词条；10 个贯注被动仅「增益」且火石派生仍仅「持续」；+100% 贯注技能伤害仅对贯注技能生效；主动槽贯注 20% 魔力封印 + 50% 补偿；`IsActiveSlot` 忽略被动行授予辅助；导入导出往返与未解锁警告）；`FlameFocusFlintTests` 中未携带火石的熔火贯注模式断言更新为仅「增益」；全量 **1866 项**测试通过，Debug 构建 0 警告 0 错误。

## 104. 计算页「贯注」菜单逐行建模（2027-01-02）

- **菜单显隐**：`CalculatorMenu.Focus` 仅在所选技能满足 `TalentUnlockRules.IsFocusSkill`（被动且带「贯注」标签，共 10 个：锐利 / 侵蚀 / 寒冰 / 雷霆 / 熔火贯注及精密版）时显示；普通计算模式位于「核心」之后，增益计算模式与「增益」菜单并列显示。
- **贯注速度**：`SpiritSourceChannelCalculator` 的 `ChannelSpeed.FlatTotal`，即词缀「+N% 贯注速度」与所选技能有效辅助「被辅助技能 +N% 贯注速度」的普通百分点之和（区间取上限、天赋按投入点数、辅助按等级与轮换覆盖率折算），不含额外乘区。
- **额外贯注速度**：`ChannelSpeed.ExtraFactor = Π(1 + 额外贯注速度% ÷ 100)`，含凡夫的梦「超凡状态下，额外 +(30-40)% 贯注速度」与华贵辅助「被辅助技能额外 +(24-36)% 贯注速度」。实际贯注速度倍率 = `(100 + 贯注速度合) ÷ 100 × 额外贯注速度乘积`。
- **额外贯注几率**：凡夫的梦传奇项链 `legendary.mortals-reverie.51527941`「触发贯注技能时有 (30-40)% 几率额外触发一次；对贯注速度加成的 50% 作用于额外触发几率」换算为 `min(100%, 基础几率 + 实际贯注速度净增益% × 转换比例%)`，按超凡状态生效口径；每秒触发次数乘 `(1 + 额外贯注几率 ÷ 100)` 的期望乘区。
- **每次贯注值**：按所选贯注技能描述基础获得贯注值 × 有效贯注速度倍率，封顶 100（超出 100 的溢出值无效）。寒冰贯注按技能描述「每 1% 贯注速度 +1% 获得的贯注值，最多 +200%」对倍率封顶 ×3。
- **每秒触发次数**：`充满次数 = ceil(100 ÷ 每次贯注值)`，`平均有效每次贯注值 = 100 ÷ 充满次数`，`有效充能速率 = 充能事件频率 × 平均有效每次贯注值`，`基本触发 = min(有效充能速率 ÷ 每次触发消耗, 1 ÷ 技能内置间隔, 触发动作频率)`，最后乘 `(1 + 额外贯注几率 ÷ 100)`。五系事件建模：锐利（近战击中 25 点 / 0.2 秒间隔 / 消耗 100）、侵蚀（定时每 0.1 秒 6.5 点 / 首颗法球满 100，稳态爆炸消耗 50 / 0.15 秒间隔）、寒冰（冰结敌人受伤 30 点 / 0.4 秒间隔 / 风暴每 0.5 秒消耗 45）、雷霆（每移动 2 米 5 点 / 消耗 100）、熔火（造成点燃 15 点 / 0.5 秒至多 3 次；带「熔火贯注：火石（华贵）」时满 100 后其他技能击中消耗 100，否则按击败消耗 40 并按每次击中击败 1 个敌人假设）。
- **溢出等价验证**：熔火贯注（火石）每次贯注值 99 → `ceil(100/99)=2` 次充能一次触发；每次 50 → `ceil(100/50)=2` 次充能一次触发，两者每秒触发次数相同，符合用户口径。
## 105. 熔火贯注专属火焰持续秒伤 / 独辟蹊径魔力保留 / 被动贯注辅助候选（2027-01-02）

- **熔火贯注火焰持续秒伤**（仅限 `Flame_Focus` / `Precise_Flame_Focus`，含火石派生）：`492 × 每秒触发次数 × (1 + 额外贯注几率) × 技能效果持续时间系数`。因「贯注」菜单「每秒触发次数」行 `TriggersPerSecond` 已等于 `基本触发次数 × (1 + 额外贯注几率 ÷ 100)`，实际实现取 `492 × TriggersPerSecond × (1 + 「技能效果持续时间」行净增益% ÷ 100)`，额外贯注几率不重复乘算。该数值直接并入主秒伤与「持续伤害秒伤」（`CalcAffixStatRow.ContinuousDps` / `DotCalculationResult.ContinuousDps`），不新增行位；明细公式与 tooltip 注明熔火贯注专属来源。
- **独辟蹊径魔力保留叠乘**：核心天赋「独辟蹊径」（巫妖 `Lich` · `c-24-2`，特征行「辅助技能魔力倍率固定为 95%」）生效时，每条带魔力保留的被动技能在补偿后保留比例基础上，按该行有效辅助条数 `n = effectiveSupports.Count` 乘 `0.95^n`（含词缀授予辅助，同名取等级高者；轮换辅助按一条计）。贡献明细记录「独辟蹊径魔力保留倍率」。
- **被动栏贯注技能辅助候选**：贯注被动（`TalentUnlockRules.IsFocusSkill`）在 `SkillSupportRules.CanSupport` 匹配 `SupportNeeds` / `SupportExcludes` 时，按其已带「法术」(6001100) 或「攻击」(6001090) 数值标签补齐主动技能通用标签 `6000200`（主动）与 `6001060`（击中/伤害），从而可选过载、附加火焰伤害、元素冲击、连续攻击、附加物理伤害等法术/攻击通用辅助；专属辅助绑定目标与第 3 / 第 5 辅助槽限制保持原样。技能页选辅助候选与 `SkillLoadout.SetSupport` 同步放行。

## 106. 连续攻击攻速口径修正（2027-01-02，覆盖第 1083 行旧口径）

- **用户口径**：「连续攻击并不提供频率倍率，连续攻击只提供 20% 攻击速度提高，是普通的 inc 攻速」。
- **新口径**：`MultistrikeCalculator.Evaluate` 的 `DamageMultiplier = 平均每轮攻击次数 × 平均计数伤害倍率`，不再乘 `(1 + 连续攻击攻速%)`；`AttackSpeedPercent`（默认 20% + 词缀 / 技能自带连续攻击攻速）由 `CalculatorComputation` 传入 `AffixStatCalculator.Calculate(multistrikeAttackSpeedPercent)`，以普通提高（`StatAffixContributionKind.Percent`）注入「每秒攻击速度」合成贡献，与「攻击速度」「攻击与施法速度」同池加算，并自动反映到「攻击速度加成」行。
- **DPS 注入**：`multistrikeHitFactor = multistrike.DamageMultiplier`（哨卫恒为 1），`multistrikeFrequencyFactor = 1.0`；`DpsResult.FrequencyPerSecond = DpsResult.Speed`，公式提示不再出现「连续攻击频率倍率」。
- **配套修正**：`SeethingSpiritCalculator.BuildRows` 补齐 `CalcAffixStatRow.SeethingSpiritAttackSpeed`（愠怒之灵攻速）；英雄独立算法启用时核心「基础每秒击中伤害」改名「本体基础秒伤」并注明未计入英雄特性专属倍率；`CharacterView.xaml` 的 `LevelBoxStyle` 改为 `Height=28`、`Padding=4,0`、`VerticalContentAlignment=Center` 并去掉各输入框 `Height=26` 覆盖，根治怒气 / 角色等级 / 怒影三个参数框数字裁剪；神格 / 天赋 / 词缀库矮搜索框同步归零垂直内边距。
- **验证**：Release 编译 0 警告 0 错误，全量 **1854 项**测试通过；详见 `AGENTS.md` 第 78 节。

## 107. 枪1 特殊弹药加入计算的期望模型（2027-01-02）

- **用户口径**：弹匣 6 发、空匣禁用投射物技能、每次装填 1 颗；装填间隔 `≤` 攻击间隔时可一直持续攻击，否则打空后等整匣装填完成；魔术射击期间装填间隔 1 帧 = 1/30 秒；顺序装填按已配置槽位顺序循环；每次攻击消耗 1 枚、魔术射击期间 3 枚（倾泻为整匣 6 枚），消耗特殊弹药才获得对应辅助加成（须匹配当前技能）与「消耗特殊弹药时」特性加成；伤害取期望值。
- **期望模型 `Core/Calculation/RangerSpecialAmmoModel.cs`**：`Evaluate` 计算普通 / 魔术射击的持续射击判定、射击覆盖率、魔术射击期望覆盖率、每发特殊弹药期望，并输出 `SlotExpectations`；循环槽仅含已解锁且已装辅助的槽位，按槽号 0→1→2 循环，每枚命中某槽概率 = 特殊弹药装填几率 ÷ 循环槽数，匹配门禁由 `SkillSupportRules.CanSupport` 判定；每次攻击期望生效次数 = 每槽概率 × 加权每发弹药消耗。`ToEffectiveSupports()` 将覆盖 >1 拆为覆盖率 1 的多条 + 小数条目，使额外乘区逐枚叠乘、普通增伤线性累加。
- **有效辅助来源**：`EffectiveSupport` 增加 `SourceLabel` / `SourceBadgeText` / `DisplayTitle` / `SourceBadge`，`AdditionalStatCalculator` 与 `SupportDamageResolver` 显示「特殊弹药」来源徽标；`CalculatorComputation` 在解析有效辅助前追加特殊弹药辅助并重算支持等级，`RangerOfGloryCalculator.Calculate` 接收模型输出逐槽期望明细；`CalculatorViewModel` 枪1 Tooltip 与 `docs/agents/core-rules.md` 7.13 同步。
- **验证**：新增 `RangerSpecialAmmoModelTests` 5 项，Release 编译 0 警告 0 错误，全量 **1901 项**测试通过；详见 `AGENTS.md` 第 80 节。
