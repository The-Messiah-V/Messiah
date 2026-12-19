using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // ================= Trait helpers =================
    public static class VT
    {
        // Harem
        public const string Possessive = "VM_Possessive", Sharing = "VM_Sharing", GoldDigger = "VM_GoldDigger", Homewrecker = "VM_Homewrecker";
        // Faith
        public const string MessianicFaith = "VM_MessianicFaith", Heretic = "VM_Heretic", ChosenVessel = "VM_ChosenVessel", LivingSacrifice = "VM_LivingSacrifice";
        // Sexual
        public const string Yielding = "VM_Yielding", Dominant = "VM_Dominant", Ravenous = "VM_Ravenous", CravesSeed = "VM_CravesSeed";
        // For a woman as the Messiah (men only)
        public const string ChosenFather = "VM_ChosenFather", DevotedLover = "VM_DevotedLover";
        // Messiah only
        public const string Radiant = "VM_Radiant", GoodShepherd = "VM_GoodShepherd", SilverTongue = "VM_SilverTongue", MiracleWorker = "VM_MiracleWorker",
            Beloved = "VM_Beloved", FertileBlessing = "VM_FertileBlessing", HealingTouch = "VM_HealingTouch", BoundlessAppetite = "VM_BoundlessAppetite", JealousGod = "VM_JealousGod";

        public static readonly string[] MessiahGood = { Radiant, GoodShepherd, SilverTongue, MiracleWorker, Beloved, FertileBlessing, HealingTouch };
        public static readonly string[] MessiahBad = { BoundlessAppetite, JealousGod };
        public static readonly string[] Normal = { Possessive, Sharing, GoldDigger, Homewrecker, MessianicFaith, Heretic, ChosenVessel, LivingSacrifice, Yielding, Dominant, Ravenous, CravesSeed, ChosenFather, DevotedLover };
        public static IEnumerable<string> All => Normal.Concat(MessiahGood).Concat(MessiahBad);
        public static bool MessiahOnly(TraitDef d) => d != null && (MessiahGood.Contains(d.defName) || MessiahBad.Contains(d.defName));
        public static bool granting;   // true only while the Messiah's own roll hands one out

        static readonly Dictionary<string, TraitDef> defs = new Dictionary<string, TraitDef>();
        public static TraitDef Def(string n)
        {
            if (!defs.TryGetValue(n, out var d)) { d = DefDatabase<TraitDef>.GetNamedSilentFail(n); defs[n] = d; }
            return d;
        }

        public static bool On(string n) => !MessiahMod.S.traitsOff.Contains(n);

        public static bool Has(Pawn p, string n)
        {
            if (p?.story?.traits == null || !On(n) || !GenderOk(n)) return false;
            var d = Def(n); return d != null && p.story.traits.HasTrait(d);
        }

        // Traits about carrying the Messiah's child only work for a male Messiah; the fathering ones only for a female Messiah.
        public static bool GenderOk(string n)
        {
            if (n != ChosenVessel && n != CravesSeed && n != ChosenFather && n != DevotedLover) return true;
            bool fem = MessiahUtil.Fem(DevotionUtil.Living);
            return (n == ChosenFather || n == DevotedLover) ? fem : !fem;
        }

        public static int Degree(Pawn p, string n)
        {
            if (p?.story?.traits == null || !On(n)) return 0;
            var d = Def(n); if (d == null) return 0;
            var t = p.story.traits.GetTrait(d); return t?.Degree ?? 0;
        }

        // Messiah-only traits: the living Messiah (or harem head) holding it.
        public static bool MessiahHas(string n)
        {
            var m = DevotionUtil.Living;
            return m != null && Has(m, n);
        }

        // Rolled once when someone becomes the Messiah: 90% a good one, 10% a bad one (by default).
        public static void RollFor(Pawn m)
        {
            var S = MessiahMod.S;
            if (m?.story?.traits == null || !S.messiahTraitRoll) return;
            if (All.Where(x => MessiahGood.Contains(x) || MessiahBad.Contains(x)).Any(x => Has(m, x))) return;   // already has one
            bool bad = Rand.Chance(S.messiahBadTraitChance);
            var pool = (bad ? MessiahBad : MessiahGood).Where(On).Select(Def).Where(d => d != null && !m.story.traits.HasTrait(d)).ToList();
            if (pool.Count == 0) pool = (bad ? MessiahGood : MessiahBad).Where(On).Select(Def).Where(d => d != null).ToList();
            if (pool.Count == 0) return;
            var def = pool.RandomElement();
            granting = true;
            try { m.story.traits.GainTrait(new Trait(def, 0, true)); } finally { granting = false; }
            Find.LetterStack.ReceiveLetter("The Messiah: " + def.degreeDatas[0].label.CapitalizeFirst(),
                m.LabelShort + " has shown a new side as the Messiah: " + def.degreeDatas[0].label + ".\n\n" + def.degreeDatas[0].description.Formatted(m.Named("PAWN")).Resolve(),
                bad ? LetterDefOf.NeutralEvent : LetterDefOf.PositiveEvent, m);
        }
    }

    // Messiah only traits never show up on a pawn by chance when it is generated.
    // Anything else, such as a character editor or dev mode, can give them to anyone.
    [HarmonyPatch(typeof(TraitSet), nameof(TraitSet.GainTrait))]
    public static class Patch_MessiahOnlyTraits
    {
        static bool Prefix(Trait trait) => VT.granting || trait == null || !TraitGen.active || !VT.MessiahOnly(trait.def);
    }

    // ================= Who can roll the regular traits =================
    // The 11 harem and faith traits only show up on pawns of a faith with the Harem meme. Heretic only shows up outside one.
    // Pawns who already have a trait keep it. Without Ideology none of them show up.
    public static class TraitGen
    {
        [System.ThreadStatic] public static Ideo genIdeo;
        [System.ThreadStatic] public static bool active;

        public static bool Allowed(string defName)
        {
            if (!VT.Normal.Contains(defName)) return true;
            if (!ModsConfig.IdeologyActive) return false;
            bool harem = HaremUtil.HasMeme(genIdeo);
            return defName == VT.Heretic ? !harem : harem;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), "GenerateTraits")]
    public static class Patch_TraitGenStart
    {
        static void Prefix(Pawn pawn, PawnGenerationRequest request)
        {
            TraitGen.active = true;
            TraitGen.genIdeo = pawn?.Ideo ?? request.FixedIdeo ?? request.Faction?.ideos?.PrimaryIdeo;
        }
        static System.Exception Finalizer(System.Exception __exception) { TraitGen.active = false; TraitGen.genIdeo = null; return __exception; }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GenerateTraitsFor))]
    public static class Patch_TraitGenFor
    {
        static void Prefix(Pawn pawn, out bool __state)
        {
            __state = TraitGen.active;
            if (!TraitGen.active) { TraitGen.active = true; TraitGen.genIdeo = pawn?.Ideo ?? pawn?.Faction?.ideos?.PrimaryIdeo; }
        }
        static System.Exception Finalizer(bool __state, System.Exception __exception) { if (!__state) { TraitGen.active = false; TraitGen.genIdeo = null; } return __exception; }
    }

    [HarmonyPatch(typeof(TraitDef), nameof(TraitDef.GetGenderSpecificCommonality))]
    public static class Patch_TraitCommonality
    {
        static void Postfix(TraitDef __instance, ref float __result)
        {
            if (TraitGen.active && __result > 0f && !TraitGen.Allowed(__instance.defName)) __result = 0f;
        }
    }

    // ================= Faith traits =================

    // Messianic Faith: can't be talked out of the Messiah's faith.
    [HarmonyPatch(typeof(Pawn_IdeoTracker), nameof(Pawn_IdeoTracker.IdeoConversionAttempt))]
    public static class Patch_MessianicFaithNoConvert
    {
        static bool Prefix(Pawn_IdeoTracker __instance, ref bool __result, ref float certaintyReduction)
        {
            var p = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
            certaintyReduction *= Heretic.ConversionFactor(p);
            var m = DevotionUtil.Living;
            if (p != null && m != null && p.Ideo == m.Ideo && VT.Has(p, VT.MessianicFaith)) { __result = false; return false; }
            return true;
        }
    }

    // Heretic: dislikes faith leaders and moral guides of any faith, and the Messiah most of all.
    public class ThoughtWorker_HereticOpinion : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!VT.Has(p, VT.Heretic) || other == null || !other.RaceProps.Humanlike) return false;
            if (MessiahUtil.IsMessiah(other) && other == DevotionUtil.Living) return ThoughtState.ActiveAtStage(0);
            var role = other.Ideo?.GetRole(other);
            if (role == null) return false;
            if (role.def == PreceptDefOf.IdeoRole_Leader) return ThoughtState.ActiveAtStage(1);
            if (role.def == PreceptDefOf.IdeoRole_Moralist) return ThoughtState.ActiveAtStage(2);
            return false;
        }
    }

    public static class Heretic
    {
        // Every conversion attempt on a heretic is half as strong, whatever faith it comes from.
        public static float ConversionFactor(Pawn p) => VT.Has(p, VT.Heretic) ? 0.5f : 1f;

        // Stable per pawn and thought: the same thought is always either cancelled or not, so the number doesn't flicker.
        public static bool Coin(Pawn p, Def d) => ((p.thingIDNumber * 397) ^ d.shortHash) % 2 == 0;
    }

    // Heretic: half of their own faith's good feelings simply don't land.
    [HarmonyPatch(typeof(ThoughtHandler), nameof(ThoughtHandler.MoodOffsetOfGroup))]
    public static class Patch_HereticPreceptMood
    {
        static void Postfix(ThoughtHandler __instance, Thought group, ref float __result)
        {
            if (__result <= 0f || group?.sourcePrecept == null) return;
            var p = __instance.pawn;
            if (VT.Has(p, VT.Heretic) && Heretic.Coin(p, group.def)) __result = 0f;
        }
    }

    // Heretic: sitting through any ritual grates on them, half the time.
    [HarmonyPatch(typeof(LordJob_Ritual), nameof(LordJob_Ritual.ApplyOutcome))]
    public static class Patch_HereticRitual
    {
        static void Postfix(LordJob_Ritual __instance, bool cancelled)
        {
            if (cancelled) return;
            var td = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_SatThroughRitual");
            var pawns = __instance.lord?.ownedPawns; if (td == null || pawns == null) return;
            foreach (var p in pawns.ToList())
                if (VT.Has(p, VT.Heretic) && Rand.Chance(0.5f)) p.needs?.mood?.thoughts?.memories?.TryGainMemory(td);
        }
    }

    // Heretic: a slave of a Harem faith drags their feet.
    public class StatPart_HereticSlave : StatPart
    {
        public static bool Applies(Pawn p)
        {
            if (p == null || !p.IsSlave || !VT.Has(p, VT.Heretic)) return false;
            var f = p.Faction?.ideos; if (f == null) return false;
            return f.AllIdeos.Any(HaremUtil.HasMeme);
        }
        public override void TransformValue(StatRequest req, ref float val) { if (Applies(req.Thing as Pawn)) val -= 0.2f; }
        public override string ExplanationPart(StatRequest req) => Applies(req.Thing as Pawn) ? "Heretic slave of a Harem faith: -20%" : null;
    }

    // Heretic: enjoys seeing the Messiah brought down.
    public class ThoughtWorker_HereticGloat : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!VT.Has(p, VT.Heretic)) return false;
            var m = DevotionUtil.Living;
            return m != null && m.Downed && m.MapHeld != null && m.MapHeld == p.MapHeld;
        }
    }

    // Chosen Vessel: extra joy while carrying the Messiah's child.
    public class ThoughtWorker_ChosenVessel : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => VT.Has(p, VT.ChosenVessel) && Pregnancies.Carrying(p);
    }

    // Chosen Vessel: a child of the Messiah born to them always carries the gene (as a dormant heir).
    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.ApplyBirthOutcome))]
    public static class Patch_ChosenVesselBirth
    {
        static void Postfix(Thing __result, Pawn geneticMother, Pawn father)
        {
            try
            {
                var baby = __result as Pawn;
                if (baby?.genes == null || geneticMother == null || father == null) return;
                bool vessel = VT.Has(geneticMother, VT.ChosenVessel) && Pregnancies.IsMessiahFather(father);
                bool chosenFather = VT.Has(father, VT.ChosenFather) && FemaleMessiah.IsFemaleMessiah(geneticMother);
                if (!vessel && !chosenFather) return;
                if (!Succession.HasGene(baby)) baby.genes.AddGene(MDefOf.VM_Messiah, false);
            }
            catch (System.Exception e) { Log.Warning("[Messiah] Chosen Vessel: " + e.Message); }
        }
    }

    // Living Sacrifice: hurt defending the Messiah feels right.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class Patch_LivingSacrificeHurt
    {
        static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt <= 0f || !VT.Has(__instance, VT.LivingSacrifice) || __instance.Dead) return;
            var m = DevotionUtil.Living;
            if (m == null || m == __instance || !m.Spawned || m.Map != __instance.MapHeld) return;
            var inst = dinfo.Instigator;
            if (inst == null || inst.Faction == null || !inst.Faction.HostileTo(__instance.Faction)) return;
            if (!__instance.PositionHeld.InHorDistOf(m.Position, 10f)) return;
            var td = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_BledForTheMessiah");
            if (td != null) __instance.needs?.mood?.thoughts?.memories?.TryGainMemory(td, m);
        }
    }

    // ================= Sexual traits =================

    // Craves the Messiah's Seed: happy while carrying the Messiah's child, restless when it has been too long.
    public class ThoughtWorker_CravesSeed : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!VT.Has(p, VT.CravesSeed) || DevotionUtil.Living == null) return false;
            if (Pregnancies.Carrying(p)) return ThoughtState.ActiveAtStage(0);
            var g = TraitGame.Inst; if (g == null) return false;
            int last = g.LastCarried(p);
            return Find.TickManager.TicksGame - last > 15 * 60000 ? ThoughtState.ActiveAtStage(1) : false;
        }
    }

    // ================= Harem traits =================

    // Sharing: likes a full household.
    public class ThoughtWorker_SharingHousehold : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!VT.Has(p, VT.Sharing) || !HaremUtil.IsWife(p)) return false;
            int others = HaremUtil.Wives().Count - 1;
            if (others <= 0) return false;
            return ThoughtState.ActiveAtStage(Mathf.Min(others, 5) - 1);
        }
    }

    // Gold Digger: opinion of the harem head follows the colony's wealth.
    public class ThoughtWorker_GoldDiggerOpinion : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn p, Pawn other)
        {
            if (!VT.Has(p, VT.GoldDigger) || !HaremUtil.IsHead(other)) return false;
            float w = TraitGame.ColonyWealth();
            int stage = w < 50000f ? 0 : w < 150000f ? 1 : w < 400000f ? 2 : 3;
            return ThoughtState.ActiveAtStage(stage);
        }
    }

    public class ThoughtWorker_GoldDiggerConsort : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => VT.Has(p, VT.GoldDigger) && HaremUtil.IsConsort(p);
    }

    // ================= Messiah: Healing Touch =================
    [HarmonyPatch(typeof(TendUtility), nameof(TendUtility.DoTend))]
    public static class Patch_HealingTouch
    {
        static void Prefix(Pawn doctor, Pawn patient, out List<Hediff> __state)
        {
            __state = null;
            if (doctor == null || patient?.health == null || !VT.Has(doctor, VT.HealingTouch) || !MessiahUtil.IsMessiah(doctor)) return;
            __state = patient.health.hediffSet.hediffs.Where(h => h.TendableNow()).ToList();
        }

        static void Postfix(Pawn doctor, Pawn patient, List<Hediff> __state)
        {
            if (__state == null || __state.Count == 0) return;
            float chance = MessiahMod.S.healingTouchChance, sick = MessiahMod.S.healingTouchSickChance;
            int healed = 0, immune = 0;
            foreach (var h in __state)
            {
                if (h == null || !patient.health.hediffSet.hediffs.Contains(h) || h.TendableNow()) continue;   // not tended this time
                if (h is Hediff_Injury) { if (Rand.Chance(chance)) { patient.health.RemoveHediff(h); healed++; } }
                else if (h.TryGetComp<HediffComp_Immunizable>() != null && Rand.Chance(sick))
                {
                    patient.health.immunity.TryAddImmunityRecord(h.def, h.def);
                    var rec = patient.health.immunity.GetImmunityRecord(h.def);
                    if (rec != null) { rec.immunity = 1f; immune++; }
                }
            }
            if (healed > 0 || immune > 0)
            {
                string what = healed > 0 && immune > 0 ? "closed a wound and drove out a sickness" : healed > 0 ? (healed == 1 ? "closed a wound" : "closed " + healed + " wounds") : "drove out a sickness";
                Messages.Message(doctor.LabelShort + "'s touch " + what + " in " + patient.LabelShort + ".", patient, MessageTypeDefOf.PositiveEvent);
            }
        }
    }

    // ================= Messiah: Jealous God =================
    public static class JealousGod
    {
        static readonly Dictionary<int, int> last = new Dictionary<int, int>();
        // A spouse of the Messiah had sex with someone else.
        public static void Check(Pawn spouse, Pawn partner)
        {
            var m = DevotionUtil.Living;
            if (m == null || spouse == null || partner == null || partner == m || spouse == m) return;
            if (!VT.Has(m, VT.JealousGod) || m.relations == null || !m.relations.DirectRelationExists(PawnRelationDefOf.Spouse, spouse)) return;
            int now = Find.TickManager.TicksGame;
            if (last.TryGetValue(spouse.thingIDNumber, out int t) && now - t < 2500) return;
            last[spouse.thingIDNumber] = now;
            var td = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_StrayedFromMe");
            if (td != null) m.needs?.mood?.thoughts?.memories?.TryGainMemory(td, spouse);
            var n = DevotionUtil.NeedOf(spouse); if (n != null) n.CurLevel -= MessiahMod.S.jealousGodDevotionLoss;
            Messages.Message(m.LabelShort + " knows " + spouse.LabelShort + " lay with " + partner.LabelShort + ", and does not forgive it.", spouse, MessageTypeDefOf.NegativeEvent);
        }
    }

    // ================= Tracking, Homewrecker, Gold Digger =================
    public class TraitGame : GameComponent
    {
        public static TraitGame Inst;
        Dictionary<int, int> lastCarried = new Dictionary<int, int>();
        Dictionary<int, int> lastCalm = new Dictionary<int, int>();
        List<int> k1, v1, k2, v2;
        public int LastCalm(Pawn p) => lastCalm.TryGetValue(p.thingIDNumber, out int t) ? t : -1;
        public void SetCalm(Pawn p) => lastCalm[p.thingIDNumber] = Find.TickManager.TicksGame;

        public TraitGame(Game g) { Inst = this; }
        public override void FinalizeInit() { Inst = this; }

        public int LastCarried(Pawn p)
        {
            if (!lastCarried.TryGetValue(p.thingIDNumber, out int t)) { t = Find.TickManager.TicksGame; lastCarried[p.thingIDNumber] = t; }
            return t;
        }

        public static float ColonyWealth()
        {
            float w = 0f;
            foreach (var map in Find.Maps) if (map.IsPlayerHome) w += map.wealthWatcher.WealthTotal;
            return w;
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 1) return;   // hourly
            foreach (var map in Find.Maps)
            {
                foreach (var p in map.mapPawns.FreeColonistsAndPrisonersSpawned)
                    if (VT.Has(p, VT.CravesSeed) && Pregnancies.Carrying(p)) lastCarried[p.thingIDNumber] = now;
                foreach (var p in map.mapPawns.FreeColonistsAndPrisonersSpawned)
                    if (VT.Has(p, VT.DevotedLover) && FemaleMessiah.FatherOf(FemaleMessiah.Living) == p) lastCarried[p.thingIDNumber] = now;
                // Chosen Vessel: any newborn of the Messiah and a Chosen Vessel gets the gene, whatever pregnancy system made it.
                foreach (var b in map.mapPawns.AllPawnsSpawned)
                {
                    if (b.genes == null || !b.RaceProps.Humanlike || b.ageTracker.AgeBiologicalTicks > 60000 * 3) continue;
                    var mom = b.GetMother(); var dad = b.GetFather();
                    if (mom == null || dad == null) continue;
                    bool vessel = VT.Has(mom, VT.ChosenVessel) && Pregnancies.IsMessiahFather(dad);
                    bool chosenFather = VT.Has(dad, VT.ChosenFather) && FemaleMessiah.IsFemaleMessiah(mom);
                    if (!vessel && !chosenFather) continue;
                    if (!Succession.HasGene(b)) b.genes.AddGene(MDefOf.VM_Messiah, false);
                }
            }

            if (now % 60000 != 1) return;  // daily
            var h = HaremUtil.Head;
            if (!HaremUtil.Usable(h)) return;
            // Gold Digger: walks out on a poor household.
            if (TraitGame.ColonyWealth() < MessiahMod.S.goldDiggerLeaveWealth)
                foreach (var w in HaremUtil.Wives().Where(x => VT.Has(x, VT.GoldDigger)).ToList())
                {
                    h.relations.RemoveDirectRelation(PawnRelationDefOf.Spouse, w);
                    h.relations.AddDirectRelation(PawnRelationDefOf.ExSpouse, w);
                    Find.LetterStack.ReceiveLetter("Left the household", w.LabelShort + " has divorced " + h.LabelShort + ". The colony is too poor for " + w.gender.GetObjective() + " taste.", LetterDefOf.NegativeEvent, new LookTargets(w, h));
                }
            // Homewrecker: may talk their own way into the household.
            if (h.Spawned)
                foreach (var p in h.Map.mapPawns.FreeColonistsSpawned.ToList())
                {
                    if (p == h || !VT.Has(p, VT.Homewrecker) || HaremUtil.IsWife(p)) continue;
                    if (!AgeGate.Adult(p) || !HaremUtil.GenderFits(h, p) || !HaremUtil.AttractedTo(p, h)) continue;
                    if (!Rand.Chance(MessiahMod.S.homewreckerDailyChance)) continue;
                    HaremMarriage.Marry(h, p, true);
                    break;
                }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref lastCarried, "lastCarried", LookMode.Value, LookMode.Value, ref k1, ref v1);
            Scribe_Collections.Look(ref lastCalm, "lastCalm", LookMode.Value, LookMode.Value, ref k2, ref v2);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { lastCarried = lastCarried ?? new Dictionary<int, int>(); lastCalm = lastCalm ?? new Dictionary<int, int>(); }
        }
    }
}
