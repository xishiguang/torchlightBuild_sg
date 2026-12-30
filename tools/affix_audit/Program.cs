using System.Text;
using System.Text.Json;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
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
    CharacterBlur: true, CharacterBarrier: true);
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
    Ctx.Make("p2-dot-status-all", dotSkill, "装备", "武器1", "武器1 · 武器1", "T1", w: wDot, statuses: allStatuses, bl: blessings4, calcMode: DamageCalcMode.Dot),
    Ctx.Make("p2-status-all-chromatic", chromatic, "装备", "武器1", localItem, "T1", w: wFire, statuses: allStatuses, bl: blessings4, armor: 8000, res: 60, frost: true, para: true, lucky: true, stationary: true, near: true, hasCurse: true),
    // 召唤物模式专项（T-04/T-05）：召唤机械警卫（智械）与召唤火焰之灵（魔灵 / 火焰）
    Ctx.Make("p2-summon-machine-guard", summonSkill, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-fire-magus", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, bl: blessings4, calcMode: DamageCalcMode.Summon),
    Ctx.Make("p2-summon-fire-magus-status-all", fireMagus, "装备", "武器1", localItem, "T1", w: wPhys, statuses: allStatuses, bl: blessings4, calcMode: DamageCalcMode.Summon),
};

// 标签技能等级：防护 / 激发 / 贯注 / 魔灵 / 灵药 / 战吼 / 哨卫 / 智械 / 被动（+N XX技能等级 类词缀）
foreach (string levelTag in new[] { "防护", "激发", "贯注", "魔灵", "灵药", "战吼", "哨卫", "智械", "被动" })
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

string[] baselines = contexts.Select(c =>
{
    var g0 = new BuildAffixGroup(c.SourceTab, c.Badge, c.ItemTitle, "", "#FFFFFF", Array.Empty<BuildAffixLine>());
    return c.Compute(new BuildAffixList(new[] { g0 }, new[] { new BuildAffixTab(c.SourceTab, new[] { g0 }) }, 1, 0, 0));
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
    var lines = e.EffectText.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(l => new BuildAffixLine("词条", "", e.Name, l.Trim(), IsEmpty: false))
        .Where(l => l.Text.Length > 0)
        .ToList();
    if (lines.Count == 0) lines.Add(new BuildAffixLine("词条", "", e.Name, e.EffectText, IsEmpty: false));

    for (int c = 0; c < contexts.Count; c++)
    {
        var ctx = contexts[c];
        var ctxLines = lines.Select(l => l with { TierBadge = ctx.TierBadge }).ToList();
        var g = new BuildAffixGroup(ctx.SourceTab, ctx.Badge, ctx.ItemTitle, "", "#FFFFFF", ctxLines);
        var list = new BuildAffixList(new[] { g }, new[] { new BuildAffixTab(ctx.SourceTab, new[] { g }) }, 1, ctxLines.Count, 0);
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
    DamageCalcMode CalcMode = DamageCalcMode.Hit)
{
    private static readonly JsonSerializerOptions Opt = new();

    public static Ctx Make(string name, Skill? sk, string tab = "装备", string badge = "测试", string item = "测试物品", string tier = "T1",
        int row = 0, AttackWeaponSnapshot? w = null, AttackWeaponSnapshot? ow = null, HeroTraitSnapshot? hero = null,
        BlessingSnapshot? bl = null, double armor = GameConstants.DefaultMonsterArmor, double res = GameConstants.DefaultMonsterResistancePercent,
        SkillHitMode mode = SkillHitMode.OneProjectile, bool frost = false, bool para = false, int paraStacks = 10, bool lucky = false, bool superLucky = false,
        SpecialSkillDefinition? special = null, bool stationary = false, bool near = true, bool hasCurse = false, IReadOnlyList<(Skill, int)>? supports = null,
        StatusConfig? statuses = null, DamageCalcMode calcMode = DamageCalcMode.Hit)
        => new(name, sk, 20, row, w, ow, hero, bl, armor, res, mode, frost, para, paraStacks, lucky, superLucky, special, stationary, near, hasCurse, tab, badge, item, tier, supports, statuses, calcMode);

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

        var r = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Skill?.Id, Row, Skill, Level, weapon,
            Blessings, Armor, Res, Mode, Supports, Frost, Hero,
            Lucky, SuperLucky, Para, ParaStacks, Offhand, Special,
            IsStationary: Stationary, IsNearEnemyCombat: Near, HasActiveCurseSkill: HasCurse,
            SpellBurstTriggersPerSecond: 5,
            Statuses: Statuses,
            CalcMode: CalcMode));
        return JsonSerializer.Serialize(new
        {
            R = r with { AffixList = BuildAffixList.Empty },
            Caps = BlessingSegmentEvaluator.ComputeCaps(list),
            Lv = Skill is null ? null : SkillLevelResolver.Resolve(Skill, Level, allSources: SkillLevelResolver.CollectSources(list), isCoreSkill: Row == 0),
        }, Opt);
    }
}
