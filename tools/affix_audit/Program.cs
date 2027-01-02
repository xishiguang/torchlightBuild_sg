using System.Text;
using System.Text.Json;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Skills;

// 词缀库参与检测器（T-01 固化版）：
// 把词缀库（AffixCatalogBuilder.Build）的每条词缀依次放入多组计算上下文，比较 CalculatorComputation.Compute /
// SkillLevelResolver.Resolve / BlessingSegmentEvaluator.ComputeCaps 与空词缀基线是否完全一致（序列化对比）。
// 至少一组上下文产生差异 → Participated=true（已实现）；全部上下文无差异 → Participated=false（未实现）。
// 用法：dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release [输出 json 路径]
// 默认输出：tools/affix_audit/out/current_report.json

Console.OutputEncoding = Encoding.UTF8;
string repoRoot = FindRepoRoot();
string outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(repoRoot, "tools", "affix_audit", "out", "current_report.json");
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
var jsonOpt = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

// ==================== 全词缀库多上下文参与检测 ====================
var db = SkillDatabase.Default;
Skill Req(string id) => db.Find(id) ?? db.ActiveSkills.First();

var meleePhys = db.ActiveSkills.First(s => s.HasTag("近战") && s.HasTag("物理") && !s.HasTag("引导"));
var meleeAttack = db.ActiveSkills.First(s => s.HasTag("近战") && s.HasTag("攻击") && !s.HasTag("引导"));
var rangedProjAttack = db.ActiveSkills.First(s => s.HasTag("投射物") && s.HasTag("攻击") && !s.HasTag("近战"));
var chromatic = Req("Chromatic_Shot");
var fireSpell = db.ActiveSkills.First(s => s.HasTag("法术") && s.HasTag("火焰") && !s.HasTag("持续"));
var coldSpell = db.ActiveSkills.First(s => s.HasTag("法术") && s.HasTag("冰冷") && !s.HasTag("持续"));
var lightSpell = db.ActiveSkills.First(s => s.HasTag("法术") && s.HasTag("闪电") && !s.HasTag("持续"));
var corrSpell = db.ActiveSkills.FirstOrDefault(s => s.HasTag("法术") && s.HasTag("腐蚀")) ?? chromatic;
var dotSkill = db.ActiveSkills.First(s => DotDamageCalculator.IsDotSkill(s, 20));
var curseSkill = db.ActiveSkills.First(s => s.HasTag("诅咒"));
var summonSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("召唤")) ?? chromatic;
var fireMagus = db.Find("Summon_Fire_Magus") ?? summonSkill;
var aoeSpell = db.ActiveSkills.First(s => s.HasTag("范围") && s.HasTag("法术") && !s.HasTag("持续"));
var channelSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("引导")) ?? meleePhys;
var beamSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("射线")) ?? coldSpell;
var chainSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("连锁")) ?? lightSpell;
var lobSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("抛射")) ?? fireSpell;
var groundSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("地面")) ?? fireSpell;
var swingSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("挥斩")) ?? meleePhys;
var phantomSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("影袭")) ?? meleeAttack;
var dualWieldSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag("双持")) ?? meleeAttack;

var wPhys = new AttackWeaponSnapshot("测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());
var wFire = new AttackWeaponSnapshot("测试法杖", new[] { "80 - 120 火焰伤害", "1.4 攻击速度", "300 暴击值" }, Array.Empty<WeaponAffixText>());
var wDot = new AttackWeaponSnapshot("武器1", new[] { "150 - 150 物理伤害", "1.5 攻击速度", "500 暴击值" }, new[]
{
    new WeaponAffixText("前缀", "该装备附加 100 - 120 点火焰伤害"),
    new WeaponAffixText("后缀", "+90% 该装备物理伤害"),
});
var allStatuses = new StatusConfig(
    MonsterParalysisControl: true, MonsterFrail: true,
    MonsterFireInfiltration: true, MonsterLightningInfiltration: true, MonsterColdInfiltration: true,
    CharacterSpellAggression: true, CharacterAttackAggression: true, CharacterFerocity: true,
    CharacterProfane: true, CharacterTorment: true, CharacterFightingWill: true,
    CharacterBlur: true, CharacterBarrier: true, CharacterSwift: true);
var supportsSample = new List<(Skill, int)>
{
    (Req("Multiple_Projectiles"), 20), (Req("Spell_Concentration"), 20), (Req("Grudge"), 20), (Req("Aura_Amplification"), 20),
};

var blessings4 = new BlessingSnapshot(true, 4, true, 4, true, 4);
var heroAnger = BuildHero("Anger", rage: 100, berserk: true);
var heroSeething = BuildHero("Seething_Silhouette", rage: 100, berserk: true);
var heroRanger = BuildHero("Ranger_of_Glory");
var heroSage = BuildHero("Licorice_Note");
var heroWisdom = BuildHero("Wisdom_of_The_Gods", divineFull: true);
var heroLethal = BuildHero("Lethal_Flash");
var heroZealot = BuildHero("Zealot_of_War");
var heroWind = BuildHero("Wind_Stalker");

// 部位限定防御词缀（T-10）审计用装备分组：为「从胸甲 / 从头盔 / 从盾牌 / 从所有防具获得」提供目标装备与基础防御值。
static BuildAffixGroup ExtraEquipGroup(string badge, string title, string subtitle, EquipmentCategory category, params string[] texts)
{
    var lines = texts.Select(t => new BuildAffixLine("词条", "", "固定测试", t, IsEmpty: false)).ToArray();
    return new BuildAffixGroup("装备", badge, title, subtitle, "#FFFFFF", lines) { Category = category };
}
var extraChestGroup = ExtraEquipGroup("胸甲", "胸甲 · 测试胸甲", "胸甲", EquipmentCategory.Chest,
    "+100 该装备护甲值", "+100 该装备闪避值", "+100 该装备护盾");
var extraHelmetGroup = ExtraEquipGroup("头盔", "头盔 · 测试头盔", "头盔", EquipmentCategory.Head,
    "+100 该装备护甲值", "+100 该装备闪避值", "+100 该装备护盾");
var extraShieldGroup = ExtraEquipGroup("武器2", "武器2 · 测试盾牌", "盾牌", EquipmentCategory.Shield,
    "+100 该装备护甲值", "+100 该装备闪避值", "+100 该装备护盾");
// 2027-01-01：鞋子分组（审计「如果装备了鞋子，额外 N% 伤害和召唤物伤害」）
var extraBootsGroup = ExtraEquipGroup("鞋子", "鞋子 · 测试鞋子", "鞋子", EquipmentCategory.Boots,
    "+100 该装备护甲值", "+100 该装备闪避值", "+100 该装备护盾");

string localItem = "武器1 · 测试武器";
string localFireItem = "武器1 · 测试法杖";

var contexts = new List<Ctx>
{
    Ctx.Make("p1-melee-weapon", meleePhys, "装备", "武器1", localItem, "T1", w: wPhys, supports: supportsSample),
    Ctx.Make("p1-talent-points", meleePhys, "天赋", "中型天赋", "神射手 · 中型", "3/3 点", w: wPhys),
    Ctx.Make("p1-talent-t1", fireSpell, "天赋", "小型天赋", "知识之神", "T1", w: wFire),
    Ctx.Make("p1-chromatic-projspell", chromatic, "装备", "武器1", localItem, "T1", w: wFire, supports: supportsSample),
    Ctx.Make("p1-proj-attack-allhit", rangedProjAttack, "装备", "武器1", localItem, "T1", w: wPhys, mode: SkillHitMode.AllProjectiles),
    Ctx.Make("p1-proj-spell-allhit", chromatic, "天赋", "传奇中型", "神射手", "3/3 点", w: wFire, mode: SkillHitMode.AllProjectiles),
    Ctx.Make("p1-fire-spell", fireSpell, "装备", "武器1", localFireItem, "T1", w: wFire),
    Ctx.Make("p1-cold-spell", coldSpell, "装备", "武器1", localFireItem, "T1", w: wFire),
    Ctx.Make("p1-light-spell", lightSpell, "装备", "武器1", localFireItem, "T1", w: wFire),
    Ctx.Make("p1-corr-spell", corrSpell, "天赋", "核心天赋", "巫妖", "3/3 点", w: wFire),
    Ctx.Make("p1-dot", dotSkill, "天赋", "中型天赋", "异能者", "3/3 点", w: wFire, calcMode: DamageCalcMode.Dot),
    Ctx.Make("p1-curse-hascurse", curseSkill, "天赋", "传奇中型", "先知", "3/3 点", w: wFire, hasCurse: true),
    Ctx.Make("p1-summon", summonSkill, "天赋", "中型天赋", "机械之神", "3/3 点", w: wPhys, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p1-aoe-spell", aoeSpell, "天赋", "传奇中型", "知识之神", "3/3 点", w: wFire),
    Ctx.Make("p1-channel", channelSkill, "天赋", "中型天赋", "游侠", "3/3 点", w: wPhys),
    Ctx.Make("p1-beam", beamSkill, "天赋", "中型天赋", "魔导师", "3/3 点", w: wFire),
    Ctx.Make("p1-swing", swingSkill, "天赋", "中型天赋", "巨力之神", "3/3 点", w: wPhys),
    Ctx.Make("p1-all-on-near0", meleePhys, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, armor: 8000, res: 60, frost: true, para: true, lucky: true, superLucky: true, stationary: true, near: false, hasCurse: true),
    Ctx.Make("p1-all-on-near1", chromatic, "天赋", "传奇中型", "神射手", "3/3 点", w: wFire, bl: blessings4, armor: 8000, res: 60, frost: true, para: true, lucky: true, superLucky: true, near: true, hasCurse: true),
    Ctx.Make("p1-generic-source", aoeSpell, "通用", "通用", "通用词条", "T1", w: wFire),
    Ctx.Make("p1-row1-skill", chromatic, "天赋", "中型天赋", "知识之神", "3/3 点", row: 1, w: wFire),
    Ctx.Make("p1-local-fireweapon", fireSpell, "装备", "前缀", localFireItem, "T1", w: wFire),
    Ctx.Make("p1-dualwield-offhand", dualWieldSkill, "装备", "后缀", "武器2 · 测试武器", "T1", w: wPhys, ow: wPhys),
    Ctx.Make("p1-phantom-skill", phantomSkill, "天赋", "中型天赋", "影舞者", "3/3 点", w: wPhys),
    Ctx.Make("p1-chain-skill", chainSkill, "天赋", "中型天赋", "元素使", "3/3 点", w: wFire),
    Ctx.Make("p1-lob-skill", lobSkill, "天赋", "中型天赋", "爆破", "3/3 点", w: wFire),
    Ctx.Make("p1-ground-skill", groundSkill, "天赋", "中型天赋", "大地", "3/3 点", w: wFire),
    Ctx.Make("p1-hero-anger", meleePhys, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroAnger, special: SpecialSkillDatabase.Burst),
    Ctx.Make("p1-hero-anger-burst-skill", chromatic, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroAnger, special: SpecialSkillDatabase.Burst),
    Ctx.Make("p1-hero-seething", meleeAttack, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroSeething),
    Ctx.Make("p1-hero-ranger", rangedProjAttack, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroRanger),
    Ctx.Make("p1-hero-sage", fireSpell, "装备", "武器1", localFireItem, "T1", w: wFire, hero: heroSage),
    Ctx.Make("p1-hero-wisdom-full", chromatic, "装备", "武器1", localItem, "T1", w: wFire, hero: heroWisdom, bl: blessings4),
    Ctx.Make("p1-hero-lethal", meleeAttack, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroLethal),
    Ctx.Make("p1-hero-zealot", meleePhys, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroZealot),
    Ctx.Make("p1-hero-wind", rangedProjAttack, "装备", "武器1", localItem, "T1", w: wPhys, hero: heroWind),
    Ctx.Make("p1-curse-badge-skill", chromatic, "技能", "诅咒", "胆怯", "Lv.20", w: wFire, hasCurse: true),
    Ctx.Make("p1-aura-badge-skill", chromatic, "技能", "光环", "精准投射", "Lv.20", w: wFire),
    Ctx.Make("p1-skill-source-inspire", chromatic, "技能", "激发", "公牛之怒", "Lv.20", w: wPhys),
    Ctx.Make("p1-high-mitigation", fireSpell, "装备", "前缀", localFireItem, "T1", w: wFire, armor: 12000, res: 75),
    Ctx.Make("p1-memory-badge", chromatic, "角色", "追忆", "本源的追忆", "至臻", w: wFire),
    Ctx.Make("p1-revival-badge", chromatic, "角色", "追忆复苏", "本源复苏", "T1", w: wFire, hero: heroSeething),
    Ctx.Make("p1-rev-special-1", chromatic, "角色", "追忆复苏", "本源复苏", "T1", w: wPhys, hero: BuildHero("Seething_Silhouette", "500200300")),
    Ctx.Make("p1-rev-special-2", chromatic, "角色", "追忆复苏", "本源复苏", "T1", w: wPhys, hero: BuildHero("Seething_Silhouette", "500200400")),
    Ctx.Make("p1-rev-special-3", rangedProjAttack, "角色", "追忆复苏", "本源复苏", "T1", w: wPhys, hero: BuildHero("Ranger_of_Glory", "500202800")),
    Ctx.Make("p1-summon-bless", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p1-melee-pure-attack", meleeAttack, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4),
    Ctx.Make("p1-cold-proj-attack", rangedProjAttack, "天赋", "传奇中型", "神射手", "3/3 点", w: wPhys, frost: true, bl: blessings4),
    Ctx.Make("p1-far-only", rangedProjAttack, "天赋", "传奇中型", "神射手", "3/3 点", w: wPhys, near: false, stationary: true),
    Ctx.Make("p1-skilllevel-row0-core", chromatic, "装备", "武器1", localItem, "T1", row: 0, w: wFire, hasCurse: true),
    Ctx.Make("p1-skill-tab-skilllevel", chromatic, "技能", "辅助", "辅助", "Lv.20", row: 0, w: wFire, supports: supportsSample),
    Ctx.Make("p2-dot-skill", dotSkill, "天赋", "中型天赋", "异能者", "3/3 点", w: wDot, calcMode: DamageCalcMode.Dot),
    Ctx.Make("p2-dot-status-all", dotSkill, "装备", "武器1", "武器1 · 武器1", "T1", w: wDot, statuses: allStatuses, bl: blessings4, calcMode: DamageCalcMode.Dot,
        extraLines: new[] { "造成持续伤害时，收割 0.5 秒持续伤害" }),
    // 异常伤害专项：持续模式下携带三类异常基础点伤，使「异常伤害 / 额外异常伤害 / 异常伤害加深」可被检测。
    Ctx.Make("p2-dot-anomaly", dotSkill, "天赋", "中型天赋", "异能者", "3/3 点", w: wDot, calcMode: DamageCalcMode.Dot,
        statuses: new StatusConfig(MonsterIgnited: true, MonsterTrauma: true, MonsterWithered: true),
        extraLines: new[] { "附加 100 - 100 基础点燃伤害", "附加 100 - 100 基础创伤伤害", "附加 100 - 100 基础凋零伤害", "造成持续伤害时，收割 0.5 秒持续伤害" }),
    Ctx.Make("p2-status-all-chromatic", chromatic, "装备", "武器1", localItem, "T1", w: wFire, statuses: allStatuses, bl: blessings4, armor: 8000, res: 60, frost: true, para: true, lucky: true, stationary: true, near: true, hasCurse: true),
    // 召唤物模式专项（T-04/T-05）：召唤机械警卫（智械）与召唤火焰之灵（魔灵 / 火焰）
    Ctx.Make("p2-summon-machine-guard", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-fire-magus", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-fire-magus-status-all", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, statuses: allStatuses, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-ailment-chance-conversion", chromatic, "天赋", "核心天赋", "测试天赋", "24 门槛", w: wFire,
        extraLines: new[] { "+50% 点燃几率", "+50% 凋零几率", "+50% 创伤几率" }),
    Ctx.Make("p2-summon-frost-magus", Req("Summon_Frost_Magus"), "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-thunder-magus", Req("Summon_Thunder_Magus"), "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-erosion-magus", Req("Summon_Erosion_Magus"), "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-rock-magus", Req("Summon_Rock_Magus"), "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    // 免疫专项：携带 +100% 腐蚀抗性，使「每有 1% 有效腐蚀抗性，+1% 几率避免元素异常状态」等抗性换算词缀可被检测。
    Ctx.Make("p2-immunity-erosion-res", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+100% 腐蚀抗性" }),
    // 纠缠专项（2026-12-30；2027-01-01 技能模式口径：纠缠增伤由法术技能模式「纠缠」触发，不再由「法术纠缠」辅助自动视为纠缠）
    Ctx.Make("p1-tangle-supported", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        supports: supportsSample.Concat(new[] { (Req("Spell_Tangle"), 20) }).ToList(),
        spellMode: SpellSkillMode.Tangle),
    // 部位限定审计专项（T-10）：分别携带胸甲 / 头盔 / 盾牌目标装备（含该装备基础防御值）
    Ctx.Make("p3-slot-chest", chromatic, "天赋", "中型天赋", "测试天赋", "T1", w: wFire,
        extraGroups: new[] { extraChestGroup }),
    Ctx.Make("p3-slot-helmet", chromatic, "天赋", "中型天赋", "测试天赋", "T1", w: wFire,
        extraGroups: new[] { extraHelmetGroup }),
    Ctx.Make("p3-slot-shield", chromatic, "装备", "武器2", "武器2 · 测试盾牌", "T1", w: wPhys,
        extraGroups: new[] { extraShieldGroup }),
    // 核心天赋专项上下文（2026-12-30）
    Ctx.Make("p1-bond", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, hasBond: true, bondStacks: 4),
    Ctx.Make("p2-resources", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        recentManaConsumed: 100, sealedMana: 1000, sealedLife: 1000),
    Ctx.Make("p2-recovery", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+10% 生命返还", "+10% 护盾返还" }),
    Ctx.Make("p2-elixir", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        elixirSkills: new[] { new ElixirRegenSkillSnapshot("Life_Tonic", "生命药水", 20, Req("Life_Tonic").TextAt(20)) }),
    Ctx.Make("p1-true-flame", fireSpell, "装备", "武器1", localItem, "T1", w: wFire,
        statuses: new StatusConfig(MonsterIgnited: true), extraLines: new[] { "+100 每秒施加加剧值" }),
    Ctx.Make("p1-curse-omen", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "对被诅咒的敌人，+30% 伤害" }),
    Ctx.Make("p1-gale-wind", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+50% 投射物速度" }),
    Ctx.Make("p1-combo-skill", db.ActiveSkills.First(s => s.HasTag("连携")), "装备", "武器1", localItem, "T1", w: wPhys),
    Ctx.Make("p2-recent-summon-skill", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, recentIntelligentConstructSkillCast: true, recentMagusSkillCast: true),
    Ctx.Make("p2-summon-dominance", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, dominance: 10),
    Ctx.Make("p2-mana-seal-magus", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon,
        passiveSkills: new[] { new PassiveSkillReservationInput("Summon_Fire_Magus", 20, Array.Empty<(string, int)>()) }),
    Ctx.Make("p2-mana-seal-passives", fireSpell, "装备", "武器1", localItem, "T1", w: wPhys,
        passiveSkills: new[]
        {
            new PassiveSkillReservationInput("Steadfast", 20, Array.Empty<(string, int)>()),
            new PassiveSkillReservationInput("Nimbleness", 20, Array.Empty<(string, int)>()),
            new PassiveSkillReservationInput("Energy_Fortress", 20, Array.Empty<(string, int)>()),
            new PassiveSkillReservationInput("Thunder_Focus", 20, Array.Empty<(string, int)>()),
        }),
    Ctx.Make("p2-fortitude", fireSpell, "装备", "武器1", localItem, "T1", w: wPhys,
        hasFortitude: true, fortitudeStacks: 3),
    Ctx.Make("p1-focus-skill", Req("Acuteness_Focus"), "装备", "武器1", localItem, "T1", w: wPhys),
    Ctx.Make("p1-core-spell-hit", chromatic, "技能", "主动", "技能", "Lv.20", w: wFire,
        extraLines: new[] { "使用核心法术技能时，+(5-8)% 几率额外触发一次" }),
    Ctx.Make("p2-evasion-spell", chromatic, "装备", "胸甲", "测试胸甲", "T1", w: wFire,
        extraLines: new[] { "+5000 闪避值" }),
    // 2027-01-01：闪避值阈值专项（「至少拥有 100000 点闪避值时，暴击值增加 700」）
    Ctx.Make("p2-evasion-threshold", chromatic, "装备", "胸甲", "测试胸甲", "T1", w: wFire,
        extraLines: new[] { "+120000 闪避值" }),
    // 2027-01-01：法术迸发充能速度换算专项（「每 N% 法术迸发充能速度，法术迸发释放的技能额外 M% 击中伤害，最多 K%」）
    Ctx.Make("p2-burst-conversion", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+50% 法术迸发充能速度", "+2 法术迸发上限" }),
    // 2027-01-01：属性阈值附加点伤专项（「至少有 600 点智慧时，附加 N - M 点冰冷伤害」，与「法术附加」同口径按阈值判定）
    Ctx.Make("p2-high-attributes", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+900 智慧" }),
    // 2027-01-01：「每 N% 加剧效果，+M 每秒施加加剧值」专项（需要加剧效果与每秒加剧值基数）
    Ctx.Make("p2-aggravation-effect", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        statuses: new StatusConfig(MonsterIgnited: true), extraLines: new[] { "+100 每秒施加加剧值", "+30% 加剧效果" }),
    // 2027-01-01：鞋子专项（「如果装备了鞋子，额外 N% 伤害和召唤物伤害」）
    Ctx.Make("p3-slot-boots", chromatic, "天赋", "中型天赋", "测试天赋", "T1", w: wFire,
        extraGroups: new[] { extraBootsGroup }),
    Ctx.Make("p3-slot-boots-summon", summonSkill, "天赋", "中型天赋", "测试天赋", "T1", w: wPhys,
        calcMode: DamageCalcMode.Summon, extraGroups: new[] { extraBootsGroup }),
    Ctx.Make("p2-armor", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+5000 护甲值" }),
    // 2027-01-01：统御值阈值 / 召唤物数量阈值与每拥有一个召唤物、魔灵强化与终极技能模式、移动类触发词缀
    Ctx.Make("p2-summon-construct-count", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, dominance: 80, summonCount: 9),
    Ctx.Make("p2-summon-magus-enhanced", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, magusMode: MagusSkillMode.Enhanced),
    Ctx.Make("p2-summon-magus-ultimate", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, magusMode: MagusSkillMode.Ultimate),
    Ctx.Make("p2-move-stationary", rangedProjAttack, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        stationary: true, extraLines: new[] { "+500 最大护盾" }),
    Ctx.Make("p2-move-stationary-dot", chromatic, "装备", "武器1", localItem, "T1", w: wFire, bl: blessings4,
        calcMode: DamageCalcMode.Dot, stationary: true,
        statuses: new StatusConfig(MonsterIgnited: true, MonsterTrauma: true, MonsterWithered: true),
        extraLines: new[] { "附加 100 - 100 基础点燃伤害", "附加 100 - 100 基础创伤伤害", "附加 100 - 100 基础凋零伤害", "造成持续伤害时，收割 0.5 秒持续伤害" }),
    Ctx.Make("p2-move-moving", chromatic, "装备", "武器1", localItem, "T1", w: wFire, bl: blessings4,
        isMoving: true, extraLines: new[] { "+500 最大护盾" }),
    // 2027-01-02：格挡转化 / 命名光环与魔力封印补偿 / 回复技能（增益与灵药）
    Ctx.Make("p2-block-conversion", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+20% 攻击格挡率", "+20% 法术格挡率" }),
    Ctx.Make("p2-aura-named", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, buildAuraGroups: true,
        passiveSkills: new[]
        {
            new PassiveSkillReservationInput("Radical_Order", 20, Array.Empty<(string, int)>(), 0),
            new PassiveSkillReservationInput("Fearless", 20, Array.Empty<(string, int)>(), 1),
            new PassiveSkillReservationInput("Precise_Projectiles", 20, Array.Empty<(string, int)>(), 2),
            new PassiveSkillReservationInput("Deep_Pain", 20, Array.Empty<(string, int)>(), 3),
            new PassiveSkillReservationInput("Spell_Amplification", 20, Array.Empty<(string, int)>(), 4),
            new PassiveSkillReservationInput("Cruelty", 20, Array.Empty<(string, int)>(), 5),
            new PassiveSkillReservationInput("Erosion_Amplification", 20, Array.Empty<(string, int)>(), 6),
        }),
    Ctx.Make("p2-buff-reply", Req("Resurrection_Warcry"), "装备", "武器1", localItem, "T1", w: wFire,
        calcMode: DamageCalcMode.Buff),
    Ctx.Make("p2-elixir-reply", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        elixirSkills: new[] { new ElixirRegenSkillSnapshot("Life_Tonic", "生命药水", 20, Req("Life_Tonic").TextAt(20)) },
        extraLines: new[] { "+30% 技能效果持续时间", "+20% 灵药效果" }),
    // 2027-01-02：冰封敌人专项（「+100 冰结值上限」使冰结值达到 100 冰封阈值，配合「怪物被冰结」触发「对冰封的敌人」类词缀）
    Ctx.Make("p2-frozen-enemy", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        frost: true, extraLines: new[] { "+100 冰结值上限" }),
    // 2027-01-02：麻痹层数未满专项（配置层数 5 < 上限 10，使「额外施加 N 层麻痹」可被检测）
    Ctx.Make("p2-paralysis-low", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        para: true, paraStacks: 5),
    // 2027-01-02：条件类词缀开关（生命未满 / 移动回复 / 法术迸发充能 / 屏障 / 迷踪 / 周围敌人数量 / 劳合召唤物 / 聚能层数 / 层数收割 / 护盾未满 / 返还间隔）
    Ctx.Make("p3-life-not-full", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        isLifeNotFull: true, extraLines: new[] { "+500 最大生命", "+500 最大护盾" }),
    Ctx.Make("p3-moving-regen", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        isMoving: true, extraLines: new[] { "+500 最大生命", "+500 最大护盾" }),
    Ctx.Make("p3-spell-burst-charging", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        isSpellBurstCharging: true, extraLines: new[] { "+500 最大生命", "+500 最大护盾" }),
    Ctx.Make("p3-barrier-recovery", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        statuses: new StatusConfig(CharacterBarrier: true),
        extraLines: new[] { "+500 最大生命", "+500 最大护盾", "+20% 生命返还" }),
    Ctx.Make("p3-regain-interval", chromatic, "装备", "武器1", localItem, "T1", w: wFire,
        extraLines: new[] { "+500 最大生命", "+500 最大护盾", "+20% 生命返还" }),
    Ctx.Make("p3-blur-dot", dotSkill, "装备", "武器1", localItem, "T1", w: wDot,
        statuses: new StatusConfig(MonsterIgnited: true, MonsterTrauma: true, MonsterWithered: true, CharacterBlur: true),
        calcMode: DamageCalcMode.Dot,
        extraLines: new[]
        {
            "附加 100 - 100 基础点燃伤害", "附加 100 - 100 基础创伤伤害", "附加 100 - 100 基础凋零伤害",
            "+100 每秒施加加剧值", "造成持续伤害时，收割 0.5 秒持续伤害",
        }),
    Ctx.Make("p3-enemy-count-dot", dotSkill, "装备", "武器1", localItem, "T1", w: wDot,
        statuses: new StatusConfig(MonsterIgnited: true),
        calcMode: DamageCalcMode.Dot, nearbyEnemyCount: 5,
        extraLines: new[] { "附加 100 - 100 基础点燃伤害", "+100 每秒施加加剧值" }),
    Ctx.Make("p3-barrier-dot", dotSkill, "装备", "武器1", localItem, "T1", w: wDot,
        statuses: new StatusConfig(MonsterIgnited: true, CharacterBarrier: true),
        calcMode: DamageCalcMode.Dot,
        extraLines: new[] { "附加 100 - 100 基础点燃伤害", "+100 每秒施加加剧值" }),
    Ctx.Make("p3-summon-conditional", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        calcMode: DamageCalcMode.Summon, isLifeOrShieldAtLeastHalf: true, recentExcitationSkillCast: true,
        extraLines: new[] { "+500 最大生命", "+500 最大护盾" }),
    Ctx.Make("p3-summon-focus-stacks", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys,
        bl: new BlessingSnapshot(true, 8, false, 0, false, 0) { AutoFocusStacks = false },
        calcMode: DamageCalcMode.Summon, extraLines: new[] { "+4 层聚能祝福层数上限" }),
    Ctx.Make("p3-reap-per-blessing", dotSkill, "装备", "武器1", localItem, "T1", w: wDot, bl: blessings4,
        calcMode: DamageCalcMode.Dot,
        extraLines: new[] { "附加 100 - 100 基础点燃伤害", "+100 每秒施加加剧值" }),
    Ctx.Make("p3-shield-not-full", meleeAttack, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4,
        isShieldNotFull: true),
};

// 标签技能等级：防护 / 激发 / 贯注 / 魔灵 / 灵药 / 战吼 / 哨卫 / 智械 / 被动（+N XX技能等级 类词缀）
foreach (string levelTag in new[] { "防护", "激发", "贯注", "魔灵", "灵药", "战吼", "回复", "位移", "哨卫", "智械", "被动" })
{
    Skill? tagSkill = db.ActiveSkills.FirstOrDefault(s => s.HasTag(levelTag))
        ?? db.PassiveSkills.FirstOrDefault(s => s.HasTag(levelTag))
        ?? db.SupportSkills.FirstOrDefault(s => s.HasTag(levelTag));
    if (tagSkill is not null)
    {
        contexts.Add(Ctx.Make($"p2-skill-tag-{levelTag}", tagSkill, "技能", levelTag, levelTag, "Lv.20", w: wFire));
    }
}

var slotUnlockIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "memory_revival.500101600", "memory_revival.500101601", "memory_revival.500101700", "memory_revival.500101701", "memory_revival.500101800", "memory_revival.500101801",
};
// 「+2 英雄特性等级」是追忆固有词条：实际生效链路为 MemoryState.TraitLevelFlat → BuildState.TraitRankFor
// （按追忆槽位绑定对应特性加等级），不是把文本放进 BuildAffixList 就能触发的通用词缀；
// 审计时按「特殊实现」登记（对应测试 HeroTraitLevelAffixTests 已固化）。
var memoryTraitLevelIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "memory.origin.inherent.trait-level", "memory.discipline.inherent.trait-level", "memory.progress.inherent.trait-level",
};
// 依赖 BuildAffixListBuilder（BuildState → 技能页 / 装备页分组）才能观测的实现：
// - 专属光环效果「X% AA光环效果」：需 BuildSkillGroups 把效果放大到对应已装备光环技能行；
// - 被动光环行授予辅助（无首之冕）：需 BuildSkillGroups 对被动行合并词缀授予辅助并放大光环效果。
// 手工单分组词缀列表无法触发这些链路，按「特殊实现」登记（AuraEffectBonusTests / GrantedSupportAffixTests 已固化）。
var builderDependentSpecialIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["equipment.belt.corrosion.60062311"] = "special-aura-specific",
    ["equipment.belt.corrosion.60062312"] = "special-aura-specific",
    ["equipment.belt.corrosion.60062316"] = "special-aura-specific",
    ["equipment.belt.corrosion.60062317"] = "special-aura-specific",
    ["legendary.decaying-blessing.51527431"] = "special-aura-specific",
    ["legendary.headless-crown.51425031"] = "special-passive-aura-grant",
    ["legendary.headless-crown.51425041"] = "special-passive-aura-grant",
};

// 依赖配置页层数状态（入定 / 王权 / 樊笼）的「层数来源」词缀（2027-01-01 用户口径）：
// 这类词缀描述的是「如何获得层数」，实现口径为「配置页层数直接生效，不按词缀自动改层数」，
// 因此计算输出随配置页勾选与层数变化，而不随词缀文本变化，按特殊实现登记。
var configLayerStateSpecialIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["legendary.supreme-throne.51340841"] = "special-config-layer-state",
    ["legendary.circular-clearing.52230251"] = "special-config-layer-state",
};
// 「英雄的多谋」在 App 层由 SpecialSkillDatabase.ForHero(heroId, SelectedRevivalAffixId) 把爆裂替换为爆裂术，
// 不走 Core 词缀文本解析；审计按特殊实现登记（对应 AngerTraitTests 已固化）。
var revivalAppSwitchSpecialIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["memory_revival.500200100"] = "special-revival-burst-spell",
};

string[] baselines = contexts.Select(c =>
{
    var extraLines = (c.ExtraLines ?? Array.Empty<string>())
        .Select(t => new BuildAffixLine("词条", "", "固定测试", t, IsEmpty: false))
        .ToArray();
    var g0 = new BuildAffixGroup(c.SourceTab, c.Badge, c.ItemTitle, "", "#FFFFFF", extraLines);
    var groups = new List<BuildAffixGroup>();
    if (c.ExtraGroups is { Count: > 0 }) groups.AddRange(c.ExtraGroups);
    groups.Add(g0);
    return c.Compute(new BuildAffixList(groups, new[] { new BuildAffixTab(c.SourceTab, groups) }, groups.Count, extraLines.Length, 0));
}).ToArray();

var catalog = AffixCatalogBuilder.Build().ToList();
var results = new EntryResult[catalog.Count];

var sw = System.Diagnostics.Stopwatch.StartNew();
Parallel.For(0, catalog.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
{
    var e = catalog[i];
    if (slotUnlockIds.Contains(e.Id))
    {
        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, "special-slot-unlock", true);
        return;
    }
    if (memoryTraitLevelIds.Contains(e.Id))
    {
        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, "special-memory-trait-level", true);
        return;
    }
    if (builderDependentSpecialIds.TryGetValue(e.Id, out string? specialVia))
    {
        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, specialVia, true);
        return;
    }
    if (configLayerStateSpecialIds.TryGetValue(e.Id, out string? layerVia))
    {
        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, layerVia, true);
        return;
    }
    if (revivalAppSwitchSpecialIds.TryGetValue(e.Id, out string? revivalVia))
    {
        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, revivalVia, true);
        return;
    }
    // 追忆复苏词缀不是把文本放进 BuildAffixList 生效，而是装配到英雄追忆后由 HeroTraitSnapshot.SelectedRevivalAffixId
    // 触发 MemoryRevivalCalculator / 英雄特性 / 特殊技能模块。因此按「装配该复苏词条 vs 不装配」比较计算输出。
    if (e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel
        && e.Id.StartsWith("memory_revival.", StringComparison.Ordinal))
    {
        string revivalId = e.Id["memory_revival.".Length..];
        MemoryRevivalAffixDefinition? revivalDef = MemoryRevivalDatabase.Default.Find(revivalId);
        if (revivalDef is null)
        {
            results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, false, "", false);
            return;
        }

        bool participated = false;
        string via = string.Empty;
        foreach (Ctx ctx in contexts)
        {
            if (ctx.Hero is null)
            {
                continue;
            }

            HeroTraitSnapshot hero = ctx.Hero;
            if (!MemoryRevivalRules.IsUsableBy(revivalDef, hero.HeroName, hero.TraitName))
            {
                continue;
            }

            var extraLines = (ctx.ExtraLines ?? Array.Empty<string>())
                .Select(t => new BuildAffixLine("词条", "", "固定测试", t, IsEmpty: false))
                .ToArray();
            var g0 = new BuildAffixGroup(ctx.SourceTab, ctx.Badge, ctx.ItemTitle, "", "#FFFFFF", extraLines);
            var groups = new List<BuildAffixGroup>();
            if (ctx.ExtraGroups is { Count: > 0 }) groups.AddRange(ctx.ExtraGroups);
            groups.Add(g0);
            var list = new BuildAffixList(groups, new[] { new BuildAffixTab(ctx.SourceTab, groups) },
                groups.Count, extraLines.Length, 0);

            Ctx without = ctx with { Hero = hero with { SelectedRevivalAffixId = string.Empty } };
            Ctx with = ctx with { Hero = hero with { SelectedRevivalAffixId = revivalId } };
            if (without.Compute(list) != with.Compute(list))
            {
                participated = true;
                via = ctx.Name + " · 追忆复苏装配";
                break;
            }
        }

        // 部分复苏词缀需要特定条件开关（冰结 / 创伤 / 生命护盾 ≥50% / 最近释放核心技能 / 周围敌人数 / 腐蚀加成）才折算虚拟词缀，
        // 126 组通用上下文未必同时满足；以 MemoryRevivalCalculator 的权威覆盖分类兜底判定。
        if (!participated)
        {
            MemoryRevivalEffects effects = MemoryRevivalCalculator.Evaluate(revivalDef, new MemoryRevivalContext(
                Intelligence: 1000,
                NearbyEnemyCount: 5,
                IsMonsterFrostbitten: true,
                IsMonsterTrauma: true,
                IsLifeOrShieldAtLeastHalf: true,
                RecentCoreSkillCast: true));
            if (effects.Coverage != MemoryRevivalCoverage.MechanismOnly)
            {
                participated = true;
                via = "MemoryRevivalCalculator · " + effects.Coverage;
            }
        }

        results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags,
            participated, via, false);
        return;
    }
    var lines = e.EffectText.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(l => new BuildAffixLine("词条", "", e.Name, l.Trim(), IsEmpty: false))
        .Where(l => l.Text.Length > 0)
        .ToList();
    if (lines.Count == 0) lines.Add(new BuildAffixLine("词条", "", e.Name, e.EffectText, IsEmpty: false));

    for (int c = 0; c < contexts.Count; c++)
    {
        var ctx = contexts[c];
        var ctxLines = lines.Select(l => l with { TierBadge = ctx.TierBadge }).ToList();
        if (ctx.ExtraLines is { Count: > 0 })
        {
            ctxLines.AddRange(ctx.ExtraLines.Select(t => new BuildAffixLine("词条", "", "固定测试", t, IsEmpty: false)));
        }
        var g = new BuildAffixGroup(ctx.SourceTab, ctx.Badge, ctx.ItemTitle, "", "#FFFFFF", ctxLines);
        var ctxGroups = new List<BuildAffixGroup> { g };
        if (ctx.ExtraGroups is { Count: > 0 }) ctxGroups.AddRange(ctx.ExtraGroups);
        var list = new BuildAffixList(ctxGroups, new[] { new BuildAffixTab(ctx.SourceTab, ctxGroups) }, ctxGroups.Count, ctxLines.Count, 0);
        if (ctx.Compute(list) != baselines[c])
        {
            results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, true, ctx.Name, false);
            return;
        }
    }
    results[i] = new EntryResult(i, e.Id, e.Name, e.Library, e.Category, e.TierText, e.EffectText, e.IsExtra, e.Tags, false, "", false);
});
sw.Stop();
Console.WriteLine($"Elapsed: {sw.Elapsed.TotalSeconds:F1}s, contexts={contexts.Count}");

File.WriteAllText(outputPath,
    JsonSerializer.Serialize(results.Select(r => new
    {
        index = r.Index, Id = r.Id, Name = r.Name, Library = r.Library, Category = r.Category, TierText = r.TierText,
        EffectText = r.EffectText, IsExtra = r.IsExtra, Tags = r.Tags, Participated = r.Participated, Via = r.Via, SpecialExcluded = r.SpecialExcluded,
    }), jsonOpt), new UTF8Encoding(false));
File.WriteAllText(Path.Combine(Path.GetDirectoryName(outputPath)!, Path.GetFileNameWithoutExtension(outputPath) + ".meta.json"),
    JsonSerializer.Serialize(new { contexts = contexts.Count, total = results.Length, un = results.Count(x => !x.Participated), generatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") }, jsonOpt),
    new UTF8Encoding(false));

foreach (var grp in results.GroupBy(r => r.Library))
{
    int total = grp.Count();
    int un = grp.Count(x => !x.Participated);
    Console.WriteLine($"{grp.Key}: total={total} participated={total - un} un={un}");
}
Console.WriteLine($"TOTAL un = {results.Count(x => !x.Participated)} / {results.Length}");
Console.WriteLine($"Report: {outputPath}");

static string FindRepoRoot()
{
    foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TorchlightBuild.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
    }

    throw new InvalidOperationException("找不到仓库根目录（TorchlightBuild.sln）；请在仓库内运行或传入输出路径。");
}

static HeroTraitSnapshot? BuildHero(string heroId, string? revivalId = null, double rage = 100, bool berserk = true, bool divineFull = false)
{
    var hero = HeroDatabase.Default.Find(heroId)!;
    var st = new BuildState { SelectedHeroId = heroId, Level = 95, Rage = rage, IsBerserk = berserk, DivineGiftConsumedFocusStacks = divineFull ? 5 : 0 };
    var sel = new HeroTraitSelection(hero, st.Level, st.IsMemoryCarried);
    sel.SelectDefaults();
    st.HeroTraits = sel;
    if (revivalId is not null && MemoryRevivalDatabase.Default.Find(revivalId) is { } rev)
    {
        foreach (MemoryKind kind in new[] { MemoryKind.Origin, MemoryKind.Discipline, MemoryKind.Progress })
        {
            st.Memories.SetRevivalAffix(kind, rev);
            var s0 = HeroTraitSnapshot.Capture(st);
            if (s0 is not null && s0.SelectedRevivalAffixId == revivalId) return s0;
        }
        st.Memories.SetRevivalAffix(MemoryKind.Origin, null);
    }
    var snap = HeroTraitSnapshot.Capture(st);
    return snap is null ? null : snap with { SelectedRevivalAffixId = revivalId ?? snap.SelectedRevivalAffixId };
}

sealed record EntryResult(
    int Index, string Id, string Name, string Library, string Category, string TierText, string EffectText,
    bool IsExtra, IReadOnlyList<string> Tags, bool Participated, string Via, bool SpecialExcluded);

sealed record Ctx(
    string Name, Skill? Skill, int Level, int Row, AttackWeaponSnapshot? Weapon, AttackWeaponSnapshot? Offhand,
    HeroTraitSnapshot? Hero, BlessingSnapshot? Blessings, double Armor, double Res, SkillHitMode Mode,
    bool Frost, bool Para, int ParaStacks, bool Lucky, bool SuperLucky, SpecialSkillDefinition? Special,
    bool Stationary, bool Near, bool HasCurse, string SourceTab, string Badge, string ItemTitle, string TierBadge,
    IReadOnlyList<(Skill Support, int Level)>? Supports = null, StatusConfig? Statuses = null,
    DamageCalcMode CalcMode = DamageCalcMode.Hit, IReadOnlyList<string>? ExtraLines = null,
    IReadOnlyList<BuildAffixGroup>? ExtraGroups = null,
    double RecentManaConsumed = 0, double SealedMana = 0, double SealedLife = 0,
    bool HasBond = false, int BondStacks = 0,
    bool RecentIntelligentConstructSkillCast = false, bool RecentMagusSkillCast = false,
    IReadOnlyList<ElixirRegenSkillSnapshot>? ElixirSkills = null,
    double Dominance = 0,
    IReadOnlyList<PassiveSkillReservationInput>? PassiveSkills = null,
    bool HasFortitude = false, int FortitudeStacks = 0,
    bool IsMoving = false, int SummonCount = 0, MagusSkillMode MagusMode = MagusSkillMode.Normal,
    SpellSkillMode SpellMode = SpellSkillMode.Normal,
    bool BuildAuraGroups = false,
    bool IsLifeNotFull = false, bool IsManaNotFull = false, bool IsShieldNotFull = false,
    bool IsSpellBurstCharging = false, bool RecentExcitationSkillCast = false,
    bool IsLifeOrShieldAtLeastHalf = false, bool RecentCoreSkillCast = false, int NearbyEnemyCount = 1)
{
    private static readonly JsonSerializerOptions Opt = new();

    public static Ctx Make(string name, Skill? sk, string tab = "装备", string badge = "测试", string item = "测试物品", string tier = "T1",
        int row = 0, AttackWeaponSnapshot? w = null, AttackWeaponSnapshot? ow = null, HeroTraitSnapshot? hero = null,
        BlessingSnapshot? bl = null, double armor = GameConstants.DefaultMonsterArmor, double res = GameConstants.DefaultMonsterResistancePercent,
        SkillHitMode mode = SkillHitMode.OneProjectile, bool frost = false, bool para = false, int paraStacks = 10, bool lucky = false, bool superLucky = false,
        SpecialSkillDefinition? special = null, bool stationary = false, bool near = true, bool hasCurse = false, IReadOnlyList<(Skill, int)>? supports = null,
        StatusConfig? statuses = null, DamageCalcMode calcMode = DamageCalcMode.Hit, IReadOnlyList<string>? extraLines = null,
        IReadOnlyList<BuildAffixGroup>? extraGroups = null,
        double recentManaConsumed = 0, double sealedMana = 0, double sealedLife = 0,
        bool hasBond = false, int bondStacks = 0,
        bool recentIntelligentConstructSkillCast = false, bool recentMagusSkillCast = false,
        IReadOnlyList<ElixirRegenSkillSnapshot>? elixirSkills = null,
        double dominance = 0,
        IReadOnlyList<PassiveSkillReservationInput>? passiveSkills = null,
        bool hasFortitude = false, int fortitudeStacks = 0,
        bool isMoving = false, int summonCount = 0, MagusSkillMode magusMode = MagusSkillMode.Normal,
        SpellSkillMode spellMode = SpellSkillMode.Normal,
        bool buildAuraGroups = false,
        bool isLifeNotFull = false, bool isManaNotFull = false, bool isShieldNotFull = false,
        bool isSpellBurstCharging = false, bool recentExcitationSkillCast = false,
        bool isLifeOrShieldAtLeastHalf = false, bool recentCoreSkillCast = false, int nearbyEnemyCount = 1)
        => new(name, sk, 20, row, w, ow, hero, bl, armor, res, mode, frost, para, paraStacks, lucky, superLucky, special, stationary, near, hasCurse, tab, badge, item, tier, supports, statuses, calcMode, extraLines, extraGroups, recentManaConsumed, sealedMana, sealedLife, hasBond, bondStacks, recentIntelligentConstructSkillCast, recentMagusSkillCast, elixirSkills, dominance, passiveSkills, hasFortitude, fortitudeStacks, isMoving, summonCount, magusMode, spellMode, buildAuraGroups, isLifeNotFull, isManaNotFull, isShieldNotFull, isSpellBurstCharging, recentExcitationSkillCast, isLifeOrShieldAtLeastHalf, recentCoreSkillCast, nearbyEnemyCount);

    public string Compute(BuildAffixList list)
    {
        // 武器1 局部词缀（「该装备附加」「该装备物理%」等）由武器快照 LocalLines 读取：把词缀文本直接注入后再复测
        AttackWeaponSnapshot? weapon = Weapon;
        if (Weapon is not null && ItemTitle.Contains("武器1", StringComparison.Ordinal))
        {
            var localLines = list.Groups.SelectMany(g => g.Lines)
                .Where(l => !l.IsEmpty && l.Text.Contains("该装备", StringComparison.Ordinal))
                .Select(l => new WeaponAffixText(string.IsNullOrEmpty(l.SlotLabel) ? "词缀" : l.SlotLabel, l.Text))
                .ToList();
            if (localLines.Count > 0)
            {
                weapon = Weapon with { LocalLines = Weapon.LocalLines.Concat(localLines).ToList() };
            }
        }

        // 命名光环专属词缀（「X% AA光环效果」「额外 Y% AA魔力封印补偿」）在 BuildSkillGroups 构建光环技能组时放大效果文本：
        // 审计上下文手工构造分组不经过 BuildAffixListBuilder，这里按同样口径为 PassiveSkills 中的光环技能生成放大后的效果分组。
        BuildAffixList effectiveList = list;
        if (BuildAuraGroups && PassiveSkills is { Count: > 0 })
        {
            IReadOnlyList<AuraEffectModifier> specificAuraEffects = AuraEffectBonus.CollectSpecific(list);
            StatAffixResult genericAuraEffect = AffixStatCalculator.CalculateAuraEffect(list);
            var auraGroups = new List<BuildAffixGroup>();
            foreach (PassiveSkillReservationInput ps in PassiveSkills)
            {
                if (SkillDatabase.Default.Find(ps.SkillId) is not { } passiveSkill || !passiveSkill.HasTag("光环"))
                {
                    continue;
                }

                double specificPercent = AuraEffectBonus.SumForSkill(specificAuraEffects, passiveSkill.Name);
                double factor = AuraEffectBonus.ResolveFactor(genericAuraEffect, specificPercent);
                var auraLines = passiveSkill.TextAt(ps.Level)
                    .Split('\n')
                    .Select(l => l.Trim())
                    .Where(l => l.Length > 0 && !l.EndsWith('：') && !l.EndsWith(':') && !l.Contains("失去该", StringComparison.Ordinal))
                    .Select((text, i) => new BuildAffixLine($"效果 {i + 1}", $"Lv.{ps.Level}", passiveSkill.Name,
                        AuraEffectBonus.ScaleText(text, factor), IsEmpty: false))
                    .ToList();
                if (auraLines.Count > 0)
                {
                    auraGroups.Add(new BuildAffixGroup("技能", "光环", passiveSkill.Name,
                        $"被动栏第 {ps.Row + 1} 槽 · Lv.{ps.Level}", "#58C6FF", auraLines));
                }
            }

            if (auraGroups.Count > 0)
            {
                var allGroups = list.Groups.Concat(auraGroups).ToList();
                effectiveList = new BuildAffixList(allGroups, list.Tabs, list.ItemCount + auraGroups.Count,
                    list.AffixCount + auraGroups.Sum(g => g.AffixCount), list.EmptySlotCount);
            }
        }

        var r = CalculatorComputation.Compute(new CalculatorComputationInput(
            effectiveList, 95, 90, 100, 100, 100, Skill?.Id, Row, Skill, Level, weapon,
            Blessings, Armor, Res, Mode, Supports, Frost, Hero,
            Lucky, SuperLucky, Para, ParaStacks, Offhand, Special,
            IsStationary: Stationary, IsNearEnemyCombat: Near, HasActiveCurseSkill: HasCurse,
            SpellBurstTriggersPerSecond: 5,
            Statuses: Statuses,
            CalcMode: CalcMode,
            RecentManaConsumed: RecentManaConsumed,
            SealedMana: SealedMana,
            SealedLife: SealedLife,
            HasBond: HasBond,
            BondStacks: BondStacks,
            RecentIntelligentConstructSkillCast: RecentIntelligentConstructSkillCast,
            RecentMagusSkillCast: RecentMagusSkillCast,
            ElixirSkills: ElixirSkills,
            Dominance: Dominance,
            PassiveSkills: PassiveSkills,
            HasFortitude: HasFortitude,
            FortitudeStacks: FortitudeStacks,
            IsMoving: IsMoving,
            SummonCount: SummonCount,
            MagusSkillMode: MagusMode,
            SpellSkillMode: SpellMode,
            IsLifeNotFull: IsLifeNotFull,
            IsManaNotFull: IsManaNotFull,
            IsShieldNotFull: IsShieldNotFull,
            IsSpellBurstCharging: IsSpellBurstCharging,
            RecentExcitationSkillCast: RecentExcitationSkillCast,
            IsLifeOrShieldAtLeastHalf: IsLifeOrShieldAtLeastHalf,
            RecentCoreSkillCast: RecentCoreSkillCast,
            NearbyEnemyCount: NearbyEnemyCount));
        return JsonSerializer.Serialize(new
        {
            R = r with { AffixList = BuildAffixList.Empty },
            Caps = BlessingSegmentEvaluator.ComputeCaps(list),
            Lv = Skill is null ? null : SkillLevelResolver.Resolve(Skill, Level, allSources: SkillLevelResolver.CollectSources(list), isCoreSkill: Row == 0),
        }, Opt);
    }
}
