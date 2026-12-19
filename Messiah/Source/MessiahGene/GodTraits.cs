using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // Gods are above nudity: Nudity Matters More treats any godhead as uncaring.
    [HarmonyPatch]
    static class Patch_GodNudityNMM
    {
        static MethodBase target;
        static bool Prepare()
        {
            if (!ModsConfig.IsActive("dord.nuditymattersmore")) return false;
            var t = AccessTools.TypeByName("NudityMattersMore.InfoHelper");
            target = t == null ? null : AccessTools.Method(t, "IsUncaring", new[] { typeof(Pawn) });
            return target != null;
        }
        static MethodBase TargetMethod() => target;
        static void Postfix(Pawn __0, ref bool __result)
        {
            if (!__result && Godhead.Enabled && Godhead.IsGod(__0)) __result = true;
        }
    }

    // Vanilla "naked" thought never applies to a godhead.
    [HarmonyPatch(typeof(ThoughtWorker_PsychologicallyNude), "CurrentStateInternal")]
    static class Patch_GodNakedThought
    {
        static void Postfix(Pawn p, ref ThoughtState __result)
        {
            if (Godhead.Enabled && Godhead.IsGod(p)) __result = ThoughtState.Inactive;
        }
    }

    // Every trait of every loaded mod is sorted into: good (can be handed out), bad (gets replaced), neutral (left alone), locked (never touched).
    // Traits reviewed by hand are in the table. Anything else is sorted by what its def does.
    public static class GodTraits
    {
        public enum V { Neutral, Good, GoodAwakened, GoodMachine, Bad, Locked }
        public struct Score { public V v; public bool social, psy, emotional, messiah, auto; }

        const string Table = "Nudist 0 0;Bloodlust 0 0;Kind 0 PA s;Psychopath 0 0;Cannibal 0 0;Abrasive 0 N s;TooSmart 0 0;Brawler 0 0;Masochist 0 0;NightOwl 0 0;Greedy 0 N;Jealous 0 N;Ascetic 0 0;Gay 0 L;Bisexual 0 L;Asexual 0 L;AnnoyingVoice 0 N s;CreepyBreathing 0 N s;Pyromaniac 0 N;Wimp 0 N;Nimble 0 P;FastLearner 0 P;SlowLearner 0 N;Undergrounder 0 P;Transhumanist 0 PM;BodyPurist 0 0;DislikesMen 0 N s;DislikesWomen 0 N s;GreatMemory 0 P;Tough 0 P;TorturedArtist 0 N;Gourmand 0 N;QuickSleeper 0 P;SpeedOffset -1 N;SpeedOffset 1 P;SpeedOffset 2 P;DrugDesire 2 N;DrugDesire 1 N;DrugDesire -1 0;NaturalMood 2 PA e;NaturalMood 1 PA e;NaturalMood -1 N;NaturalMood -2 N;Nerves 2 P;Nerves 1 P;Nerves -1 N;Nerves -2 N;Neurotic 1 0;Neurotic 2 0;Industriousness 2 P;Industriousness 1 P;Industriousness -1 N;Industriousness -2 N;PsychicSensitivity 2 PA p;PsychicSensitivity 1 PA p;PsychicSensitivity -1 N p;PsychicSensitivity -2 N p;ShootingAccuracy 1 0;ShootingAccuracy -1 0;Beauty 2 PA s;Beauty 1 PA s;Beauty -1 N s;Beauty -2 N s;Immunity 1 P;Immunity -1 N;Delicate 0 N;Recluse 0 N s;PerfectMemory 0 P;Occultist 0 0;Joyous 0 PA s;BodyMastery 0 L;Disturbing 0 N s;VoidFascination 0 N;BS_Giant 0 L;VFEP_WarcasketTrait 0 L;VFEP_Shellcasket 0 L;OLWC_WarcasketTrait_Overlord 0 L;MDWC_WarcasketTrait_Medic 0 L;HPWC_WarcasketTrait_Hemophage 0 L;Hygienic 2 0;Hygienic 1 0;Hygienic -1 N;Hygienic -2 N;AG_Beauty 2 PA s;AG_Beauty -2 N s;VPE_Thrall 0 L;AM_Ahimsa 0 L;HAR_Xenophobia 1 N s;HAR_Xenophobia -1 0 s;Xenophobia 1 N s;Xenophobia -1 0 s;Passioned_Learning 0 P;Very_Passioned_Learning 0 P;BS_AnimalFriend 0 P;BS_AlcoholAddict 0 N;BS_Gentle 0 PA s;BS_InsultProof 0 P;BS_Unpretentious 0 P;Gigantism 0 L;Large 0 L;Small 0 L;Dwarfism 0 L;AIRobot_BaseTrait 1 L;VRE_Flirty 0 0 s;VRE_Distressed 0 N;Polyglot 0 P;LivingInTheLight 0 L;MNSurvivorFormDarknessA 0 L;MNSurvivorFormDarknessA 1 L;VCEF_Fisherman 0 0;VME_Elder 0 L;PE_LowTechProficiency 0 L;PE_FirearmProficiency 0 L;PE_HighTechProficiency 0 L;PE_AnimalRidingProficiency 0 L;PE_AutomobileDrivingProficiency 0 L;PE_AerialPilotingProficiency 0 L;PE_OrbitalPilotingProficiency 0 L;PE_MuteProficiency 0 L;PE_BasicSpeechProficiency 0 L;PE_FluentSpeechProficiency 0 L;VTE_AbsentMinded 0 N;VTE_Eccentric 0 P;VTE_Perfectionist 0 0;VTE_Coward 0 N;VTE_Brave 0 P;VTE_Clumsy 0 N;VTE_HeatInclined 0 P;VTE_ColdInclined 0 P;VTE_HeavySleeper 0 0;VTE_Neat 0 P;VTE_Slob 0 N;VTE_Workaholic 0 0;VTE_IronStomach 0 P;VTE_AnimalLover 0 0;VTE_AnimalHater 0 0;VTE_BigBoned 0 N;VTE_Rebel 0 N;VTE_Submissive 0 N;VTE_Vengeful 0 N s;VTE_Technophobe 0 N;VTE_FunLoving 0 PA e;VTE_Dunce 0 N;VTE_MartialArtist 0 P;VTE_Snob 0 0 s;VTE_Squeamish 0 N;VTE_Anxious 0 N s;VTE_Insatiable 0 L;VTE_Prude 0 L;VTE_CouchPotato 0 0;VTE_CatPerson 0 0;VTE_DogPerson 0 0;VTE_Prodigy 0 0;VTE_Menagerist 0 P;VTE_ChildOfSea 0 0;VTE_ChildOfMountain 0 0;VTE_MadSurgeon 0 0;VTE_DrunkenMaster 0 0;VTE_Kleptomaniac 0 N;VTE_Stoner 0 N;VTE_Lush 0 N;VTE_Wanderlust 0 N;VTE_Insomniac 0 N;VTE_WorldWeary 0 N;VTE_Desensitized 0 PM;VTE_RefinedPalate 0 0;VTE_Academian 0 P;VTE_Groundbreaker 0 P;VTE_Gastronomist 0 P;VTE_Ecologist 0 P;VTE_Tycoon 0 PA s;VTE_ThickSkinned 0 P;VTE_ThinSkinned 0 N;VTE_Schizoid 0 N;SupremeMelee_QuickReflexes 1 P;SupremeMelee_QuickReflexes 2 P;Rapist 0 L;Necrophiliac 0 L;Zoophile 0 L;Nymphomaniac 0 L;Cumpilation_LikesCumflation 0 L;NMM_Prude 0 L;NMM_Exhibitionist 0 L;NMM_Voyeur 0 L;ST_Manipulative 0 0 s;ST_Naive 0 N;ST_Narcissist 0 N;ST_HealthNut 0 0;ST_Emotional 0 N e;ST_Paranoid 0 N;ST_Goofball 0 PA s;ST_Loyal 0 P;ST_PartyAnimal 0 0 s;ST_Insane 0 N;ST_Proper 0 PA s;ST_Grumpy 0 N s;ST_Shy 0 N s;ST_Materialistic 0 N;ST_Vegan 0 0;ST_Devout 0 PA;ST_Procrastinator 0 0;ST_NonCommital 0 N;ST_HighMaintenance 0 N;ST_FamilyOriented 0 PA s;ST_SteadyHands 0 P;ST_Daredevil 0 0;ST_Chatterbox 0 0 s;ST_Bookworm 0 P;ST_Handy 0 P;ST_Virtuoso 0 P;ST_TechWhiz 0 P;ST_Gambler 0 0;ST_Childish 0 N;ST_Nosy 0 N s;ST_HugePower 0 P;ST_Observant 0 P;ST_Zen 0 PA;ST_Submissive 0 N;ST_DrunkenMaster 0 0;ST_Insomniac 0 N;VM_Possessive 0 L;VM_Sharing 0 L;VM_GoldDigger 0 L;VM_Homewrecker 0 L;VM_MessianicFaith 0 L;VM_Heretic 0 L;VM_ChosenVessel 0 L;VM_LivingSacrifice 0 L;VM_Yielding 1 L;VM_Yielding 2 L;VM_Dominant 0 L;VM_Ravenous 0 L;VM_CravesSeed 0 L;VM_Radiant 0 PA k;VM_GoodShepherd 0 PA k;VM_SilverTongue 0 PA k;VM_MiracleWorker 0 PA k;VM_Beloved 0 PA k;VM_FertileBlessing 0 PA k;VM_HealingTouch 0 PA k;VM_BoundlessAppetite 0 N k;VM_JealousGod 0 N k;VM_MachineMind 0 L;Aspara_LotusGardener 0 L;Aspara_TempleCook 0 L;Aspara_PrayerBeads 0 L;Aspara_RestfulSleeper 0 L;Aspara_PilgrimsEndurance 0 L;Aspara_GentleHands 0 L;Aspara_AlmsGiver 0 L;Aspara_TempleArtisan 0 L;Aspara_MountainHands 0 L;Aspara_BeastWhisperer 0 L;Aspara_MountainSpirit 0 L;Aspara_SutraCopyist 0 L;Aspara_IronPalm 0 L;Aspara_LotusBlade 0 L;Aspara_VajraBody 0 L;Aspara_Mindful 0 L;Aspara_CompassionateHealer 0 L;Aspara_Bodhisattva 0 L;Aspara_StillMind 0 L;Aspara_ContentMonk 0 L;Aspara_Enlightened 0 L;Aspara_Immovable 0 L;Aspara_DreamedOf 0 L;Aspara_Neglected 0 L";
        static Dictionary<string, Score> table;
        static readonly HashSet<string> LowerIsBetter = new HashSet<string> { "MentalBreakThreshold", "RestFallRateFactor", "AimingDelayFactor", "IncomingDamageFactor", "FoodPoisonChance", "PawnTrapSpringChance", "Flammability", "MeleeCooldownFactor", "RangedCooldownFactor", "JoyFallRateFactor", "StaggerDurationFactor", "PsychicEntropyGain", "ToxicEnvironmentResistance_Inverse", "BedHungerRateFactor", "EquipDelay", "HungerRateMultiplier", "RawNutritionFactor", "CancerRate", "SocialFightChance" };
        static readonly HashSet<string> Ignore = new HashSet<string> { "CertaintyLossFactor", "MarketValue" };
        static readonly HashSet<string> SocialStats = new HashSet<string> { "SocialImpact", "PawnBeauty", "NegotiationAbility", "TradePriceImprovement", "ConversionPower", "SuppressionPower", "ArrestSuccessChance", "BondAnimalChanceFactor" };
        static readonly string[] SexWords = { "sex", "rape", "rapist", "nympho", "zoophil", "necrophil", "fetish", "lewd", "cum", "exhibition", "voyeur", "prude", "gay", "bisexual", "asexual", "lesbian", "straight", "hetero", "homo", "virgin", "slut", "lust" };

        static void Load()
        {
            table = new Dictionary<string, Score>();
            foreach (var row in Table.Split(';'))
            {
                var p = row.Split(' ');
                if (p.Length < 3) continue;
                var s = new Score();
                switch (p[2]) { case "P": s.v = V.Good; break; case "PA": s.v = V.GoodAwakened; break; case "PM": s.v = V.GoodMachine; break; case "N": s.v = V.Bad; break; case "L": s.v = V.Locked; break; default: s.v = V.Neutral; break; }
                if (p.Length > 3) { s.social = p[3].Contains("s"); s.psy = p[3].Contains("p"); s.emotional = p[3].Contains("e"); s.messiah = p[3].Contains("k"); }
                table[p[0] + "|" + p[1]] = s;
            }
        }

        public static Score Get(TraitDef def, int degree)
        {
            if (table == null) Load();
            if (table.TryGetValue(def.defName + "|" + degree, out var s)) return s;
            return Auto(def, def.degreeDatas.FirstOrDefault(d => d.degree == degree));
        }
        public static Score Get(Trait t) => Get(t.def, t.Degree);

        static Score Auto(TraitDef def, TraitDegreeData d)
        {
            var s = new Score { auto = true, v = V.Neutral };
            if (d == null) { s.v = V.Locked; return s; }
            string text = (def.defName + " " + d.label).ToLowerInvariant();
            bool sexual = SexWords.Any(w => text.Contains(w));
            var mods = new List<(string stat, bool good)>();
            if (d.statOffsets != null) foreach (var m in d.statOffsets) if (m?.stat != null && !Ignore.Contains(m.stat.defName) && m.value != 0f) mods.Add((m.stat.defName, (m.value > 0f) != LowerIsBetter.Contains(m.stat.defName)));
            if (d.statFactors != null) foreach (var m in d.statFactors) if (m?.stat != null && !Ignore.Contains(m.stat.defName) && m.value != 1f) mods.Add((m.stat.defName, (m.value > 1f) != LowerIsBetter.Contains(m.stat.defName)));
            if (d.skillGains != null) foreach (var g in d.skillGains) if (g != null && g.amount != 0) mods.Add(("skill", g.amount > 0));
            if (d.painFactor != 1f) mods.Add(("pain", d.painFactor < 1f));
            if (d.painOffset != 0f) mods.Add(("pain", d.painOffset < 0f));
            if (d.hungerRateFactor != 1f) mods.Add(("hunger", d.hungerRateFactor < 1f));
            if (d.socialFightChanceFactor != 1f) mods.Add(("SocialFightChance", d.socialFightChanceFactor < 1f));
            if (mods.Any(m => m.stat.IndexOf("Sex", StringComparison.OrdinalIgnoreCase) >= 0 || m.stat == "Vulnerability")) sexual = true;
            s.social = mods.Any(m => SocialStats.Contains(m.stat) || m.stat == "SocialFightChance");
            s.psy = mods.Any(m => m.stat.StartsWith("Psychic") || m.stat.StartsWith("Meditation") || m.stat.Contains("Psyfocus")) || (d.allowedMeditationFocusTypes != null && d.allowedMeditationFocusTypes.Count > 0) || text.Contains("psy");
            bool forcedBreaks = d.randomMentalState != null || (d.theOnlyAllowedMentalBreaks != null && d.theOnlyAllowedMentalBreaks.Count > 0) || d.randomDiseaseMtbDays > 0f;
            bool special = sexual || (def.modExtensions != null && def.modExtensions.Count > 0) || def.GetGenderSpecificCommonality(Gender.Male) <= 0f && def.GetGenderSpecificCommonality(Gender.Female) <= 0f || def.disabledWorkTags != WorkTags.None || (def.disabledWorkTypes != null && def.disabledWorkTypes.Count > 0);
            if (special) { s.v = V.Locked; return s; }
            bool anyGood = mods.Any(m => m.good), anyBad = mods.Any(m => !m.good);
            if (forcedBreaks || (anyBad && !anyGood)) s.v = V.Bad;
            else if (anyGood && !anyBad) s.v = V.Good;
            return s;
        }

        static bool InPool(Score s, GodType god)
        {
            if (god == GodType.Machine) return (s.v == V.Good || s.v == V.GoodMachine) && !s.social && !s.psy && !s.emotional && !s.messiah;
            return s.v == V.Good || s.v == V.GoodAwakened;
        }

        static bool Replace(Score s, GodType god)
        {
            if (s.v == V.Locked) return false;
            if (s.v == V.Bad) return true;
            return god == GodType.Machine && !s.messiah && (s.social || s.psy);
        }

        public static List<(TraitDef def, int deg)> Pool(Pawn m, GodType god)
        {
            var list = new List<(TraitDef, int)>();
            foreach (var def in DefDatabase<TraitDef>.AllDefsListForReading)
            {
                if (def.degreeDatas == null || def.defName == "VM_MachineMind") continue;
                foreach (var d in def.degreeDatas)
                {
                    if (!InPool(Get(def, d.degree), god)) continue;
                    if (m != null)
                    {
                        var tr = m.story.traits;
                        if (tr.HasTrait(def)) continue;
                        if (tr.allTraits.Any(x => x.def.ConflictsWith(def) || def.ConflictsWith(x.def))) continue;
                        if (def.requiredWorkTags != WorkTags.None && m.WorkTagIsDisabled(def.requiredWorkTags)) continue;
                        if (def.requiredWorkTypes != null && def.requiredWorkTypes.Any(w => m.WorkTypeIsDisabled(w))) continue;
                        if (VT.All.Contains(def.defName) && !VT.On(def.defName)) continue;
                    }
                    list.Add((def, d.degree));
                }
            }
            return list;
        }

        static string Lbl(TraitDef def, int deg) => def.DataAtDegree(deg).label;

        // Hands out one good trait. Each trait def is as likely as any other, however many degrees it has.
        public static string GrantOne(Pawn m, GodType god)
        {
            var pool = Pool(m, god);
            if (pool.Count == 0) return null;
            bool was = VT.granting; VT.granting = true; granting = true;
            try
            {
                // Another mod can refuse a trait (some are tied to a race), so try a few before giving up.
                foreach (var def in pool.Select(p => p.def).Distinct().InRandomOrder().Take(8))
                {
                    var pick = pool.Where(p => p.def == def).RandomElement();
                    var nt = new Trait(pick.def, pick.deg, true) { pawn = m };
                    m.story.traits.GainTrait(nt);
                    if (m.story.traits.HasTrait(pick.def)) return Lbl(pick.def, pick.deg);
                }
            }
            finally { VT.granting = was; granting = false; }
            return null;
        }
        public static bool granting;

        public static void OnAscend(Pawn m, GodType god)
        {
            if (m?.story?.traits == null || (god != GodType.Machine && god != GodType.Awakened)) return;
            var sb = new StringBuilder();
            foreach (var tr in m.story.traits.allTraits.ToList())
            {
                if (tr.def.defName == "VM_MachineMind" || !Replace(Get(tr), god)) continue;
                if (tr.sourceGene != null) continue;   // a gene's trait would only come straight back
                string old = tr.Label;
                m.story.traits.RemoveTrait(tr);
                string got = GrantOne(m, god);
                sb.AppendLine("  " + old + (got != null ? "  ->  " + got : "  (removed)"));
            }
            if (god == GodType.Machine)
            {
                var mind = DefDatabase<TraitDef>.GetNamedSilentFail("VM_MachineMind");
                if (mind != null && !m.story.traits.HasTrait(mind)) { m.story.traits.GainTrait(new Trait(mind, 0, true) { pawn = m }); sb.AppendLine("  gained: " + Lbl(mind, 0)); }
                StripPsy(m, true);
            }
            if (sb.Length > 0)
                Find.LetterStack.ReceiveLetter(god == GodType.Machine ? "Remade by the machine" : "Awakened",
                    (god == GodType.Machine ? m.LabelShort + "'s mind has been rebuilt. What was petty or weak in it is gone." : m.LabelShort + " has let go of every flaw.") + "\n\n" + sb.ToString().TrimEnd(), LetterDefOf.PositiveEvent, m);
        }

        // Awakened One: one more good trait at stage 5 and at stage 10.
        public static void AwakenedMilestone(Pawn m)
        {
            if (m?.story?.traits == null) return;
            string got = GrantOne(m, GodType.Awakened);
            if (got != null) Find.LetterStack.ReceiveLetter("A new virtue", m.LabelShort + " has grown as the Awakened One and gained a new trait: " + got + ".", LetterDefOf.PositiveEvent, m);
        }

        // ---------------- Machine God: nothing psychic ----------------
        public static bool IsMachine(Pawn p) => p != null && Godhead.Enabled && Godhead.IsGod(p) && GodPassives.Is(GodType.Machine);
        static readonly string[] PsyHediffs = { "PsychicAmplifier", "VPE_PsycastAbilityImplant" };

        public static void StripPsy(Pawn m, bool tell)
        {
            if (m?.health == null) return;
            bool any = false;
            foreach (var h in m.health.hediffSet.hediffs.Where(h => PsyHediffs.Contains(h.def.defName)).ToList()) { m.health.RemoveHediff(h); any = true; }
            if (m.abilities != null)
                foreach (var a in m.abilities.abilities.Where(a => a.def.IsPsycast).ToList()) { m.abilities.RemoveAbility(a.def); any = true; }
            if (m.story?.traits != null)
                foreach (var tr in m.story.traits.allTraits.Where(t => t.sourceGene == null && Get(t).psy && Get(t).v != V.Locked).ToList()) { m.story.traits.RemoveTrait(tr); any = true; }
            if (any && tell) Messages.Message(m.LabelShort + " is a machine now. Everything psychic in " + m.gender.GetObjective() + " has gone silent.", m, MessageTypeDefOf.NeutralEvent, false);
        }

        public static string Report(Pawn m)
        {
            var sb = new StringBuilder();
            foreach (var god in new[] { GodType.Machine, GodType.Awakened })
            {
                var pool = Pool(null, god);
                sb.AppendLine("== " + god + " pool: " + pool.Count + " ==");
                foreach (var p in pool.OrderBy(p => p.def.modContentPack?.Name).ThenBy(p => p.def.defName)) sb.AppendLine("  " + (p.def.modContentPack?.Name ?? "?") + " | " + p.def.defName + " " + p.deg + " | " + Lbl(p.def, p.deg) + (Get(p.def, p.deg).auto ? " | AUTO" : ""));
            }
            sb.AppendLine("== sorted automatically (not in the reviewed table) ==");
            foreach (var def in DefDatabase<TraitDef>.AllDefsListForReading)
                if (def.degreeDatas != null) foreach (var d in def.degreeDatas) { var s = Get(def, d.degree); if (s.auto) sb.AppendLine("  " + (def.modContentPack?.Name ?? "?") + " | " + def.defName + " " + d.degree + " | " + d.label + " | " + s.v + (s.social ? " social" : "") + (s.psy ? " psy" : "")); }
            if (m?.story?.traits != null)
            {
                sb.AppendLine("== " + m.LabelShort + " now ==");
                foreach (var t in m.story.traits.allTraits) { var s = Get(t); sb.AppendLine("  " + t.def.defName + " " + t.Degree + " | " + t.Label + " | " + s.v + (s.social ? " social" : "") + (s.psy ? " psy" : "")); }
                sb.AppendLine("  PsychicSensitivity=" + m.GetStatValue(StatDefOf.PsychicSensitivity) + " psylink=" + m.GetPsylinkLevel() + " psycasts=" + (m.abilities?.abilities.Count(a => a.def.IsPsycast) ?? 0) + " psyfocus=" + (m.psychicEntropy?.CurrentPsyfocus ?? -1f) + " devotion=" + Godhead.Combined());
            }
            return sb.ToString();
        }
    }

    // The Machine God never gains a psychic trait.
    [HarmonyPatch(typeof(TraitSet), nameof(TraitSet.GainTrait))]
    static class Patch_MachineNoPsyTrait
    {
        static readonly AccessTools.FieldRef<TraitSet, Pawn> fPawn = AccessTools.FieldRefAccess<TraitSet, Pawn>("pawn");
        static bool Prefix(TraitSet __instance, Trait trait)
        {
            if (trait == null || trait.sourceGene != null) return true;
            Pawn p = fPawn(__instance);
            if (!GodTraits.IsMachine(p)) return true;
            var s = GodTraits.Get(trait);
            return !(s.psy && s.v != GodTraits.V.Locked);
        }
    }

    // The Machine God cannot take a psylink.
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.ChangePsylinkLevel))]
    static class Patch_MachineNoPsylink
    {
        static bool Prefix(Pawn pawn, int levelOffset)
        {
            if (levelOffset <= 0 || !GodTraits.IsMachine(pawn)) return true;
            Messages.Message("The Machine God cannot hold a psylink.", pawn, MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(CompUseEffect_InstallImplant), nameof(CompUseEffect_InstallImplant.CanBeUsedBy))]
    static class Patch_MachineNoNeuroformer
    {
        static void Postfix(CompUseEffect_InstallImplant __instance, Pawn p, ref AcceptanceReport __result)
        {
            if (__result.Accepted && __instance.Props.hediffDef == HediffDefOf.PsychicAmplifier && GodTraits.IsMachine(p)) __result = "The Machine God cannot hold a psylink.";
        }
    }

    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.GainAbility))]
    static class Patch_MachineNoPsycast
    {
        static bool Prefix(Pawn_AbilityTracker __instance, AbilityDef def) => !(def != null && def.IsPsycast && GodTraits.IsMachine(__instance.pawn));
    }
    // Nudity Matters More thoughts, good or bad, do not reach a godhead.
    [HarmonyPatch(typeof(ThoughtUtility), nameof(ThoughtUtility.CanGetThought))]
    static class Patch_GodNoNudityThoughts
    {
        static void Postfix(Pawn pawn, ThoughtDef def, ref bool __result)
        {
            if (__result && def != null && def.defName.StartsWith("NMM_") && Godhead.Enabled && Godhead.IsGod(pawn)) __result = false;
        }
    }
}
