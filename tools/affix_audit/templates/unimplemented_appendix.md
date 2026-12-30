## 五、附：特殊实现与部分实现说明

以下词条没有按常规方式被列入上面的「未实现清单」，但使用时仍有细节需要注意：

1. **追忆复苏 6 条「基础特性新增基础特性槽位」**（`memory_revival.500101600 / 500101601 / 500101700 / 500101701 / 500101800 / 500101801`）：
   - 已实现的部分：由 `MemoryLoadout.BaseTraitSlotRevivalSource` 识别标记文本 `基础特性新增基础特性槽位`，解锁 0 号基础特性追忆槽（`CanEnableBaseTraitMemory`），槽内追忆的基础词条与随机词条进入角色词缀列表参与计算。
   - 未完全实现的部分：0 号槽数值惩罚在 `MemoryLoadout.SetBaseTraitMemoryEnabled` 中**固定写死为 `MemoryRules.ArtificialMoonValueScale`（-60%）**，没有使用词条本身的 `(-60–-55)%` 等区间 roll 值；且词缀文本后半句不参与 `AffixStatCalculator` 解析。
2. **追忆复苏 3 条专属机制词缀**（已通过 `HeroTraitSnapshot.SelectedRevivalAffixId` 开关接入计算，在怒影/荣光游侠特性快照下开启后计算结果会发生变化，且有专项单测）：
   - `memory_revival.500200300` **先古憎恶**（怒影）：`SeethingSpiritCalculator` 实现灵体生命消耗、触发「歇斯底里」回怒与玩家受击伤害加成；但文本里其它子句不走通用词缀解析。
   - `memory_revival.500200400` **目击星坠的荒原**（怒影）：改变愠怒之灵可用技能范围（远程投射物）、灵体投射物 +1、远程技能回怒与返回机制等。
   - `memory_revival.500202800` **皇家军火库**（荣光游侠）：按华贵 / 崇高辅助数量提供投射物速度与投射物伤害加成（在 `RangerOfGloryTraitCalculator` 中处理）。
3. **未参与 ≠ 全部未实装游戏功能**：本清单只衡量「是否进入本工具『计算』Tab 的数值结算」。例如部分位移 / 击退 / 非战斗特效在游戏里属于功能性效果，本来就不体现在面板 DPS / 生存数值中；在本工具中它们同样归为「未参与计算」。
