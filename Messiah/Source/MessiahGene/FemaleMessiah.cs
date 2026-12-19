using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    [DefOf]
    public static class FemDefOf
    {
        [MayRequire("Ludeon.RimWorld.Biotech")] public static ThoughtDef VM_HolyPregnancy;
        [MayRequire("Ludeon.RimWorld.Biotech")] public static ThoughtDef VM_MessiahWithChild;
        static FemDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(FemDefOf)); }
    }

    // A woman as the Messiah: her own holy pregnancy, and the chance her child is born an Aspara.
    public static class FemaleMessiah
    {
        public const float AsparaBase = 0.30f, AsparaPerMan = 0.05f;   // 30% at least, plus 5% for each man who finished inside her in her fertile window
        public const int FertileWindowTicks = 3 * 60000;

        // Messiah id -> (man id -> last tick he finished inside her)
        static readonly Dictionary<int, Dictionary<int, int>> inside = new Dictionary<int, Dictionary<int, int>>();
        static readonly Dictionary<int, Pawn> carrying = new Dictionary<int, Pawn>();   // Messiah id -> father

        public static Pawn Living => DevotionUtil.Living;
        public static bool IsFemaleMessiah(Pawn p) => p != null && p.gender == Gender.Female && MessiahUtil.IsMessiah(p);
        public static bool LivingIsFemale => MessiahUtil.Fem(Living);
        public static bool Carrying(Pawn messiah) => messiah != null && carrying.ContainsKey(messiah.thingIDNumber);
        public static Pawn FatherOf(Pawn messiah) => messiah != null && carrying.TryGetValue(messiah.thingIDNumber, out var f) ? f : null;

        // RJW: a man finished inside the female Messiah.
        public static void NoteInside(Pawn messiah, Pawn man)
        {
            if (!IsFemaleMessiah(messiah) || man == null || man == messiah || man.gender != Gender.Male) return;
            if (!inside.TryGetValue(messiah.thingIDNumber, out var d)) inside[messiah.thingIDNumber] = d = new Dictionary<int, int>();
            d[man.thingIDNumber] = Find.TickManager.TicksGame;
        }

        // How many different men finished inside her in the days before she conceived (the father always counts).
        public static int MenInWindow(Pawn messiah, Pawn father)
        {
            int now = Find.TickManager.TicksGame;
            var set = new HashSet<int>();
            if (inside.TryGetValue(messiah.thingIDNumber, out var d))
                foreach (var kv in d) if (now - kv.Value <= FertileWindowTicks) set.Add(kv.Key);
            if (father != null) set.Add(father.thingIDNumber);
            return Math.Max(1, set.Count);
        }

        public static float BaseChance(int men) => Mathf.Min(1f, AsparaBase + AsparaPerMan * men);

        public static float AsparaChance(Pawn messiah, Pawn father)
        {
            float c = BaseChance(MenInWindow(messiah, father));
            var bd = DefDatabase<HediffDef>.GetNamedSilentFail("VM_BlessedConception");
            var bc = bd == null ? null : messiah.health.hediffSet.GetFirstHediffOfDef(bd);
            if (bc != null) { c = Mathf.Min(1f, c * 2f); messiah.health.RemoveHediff(bc); }
            return c;
        }

        static Hediff PregnancyOf(Pawn p, out Pawn father)
        {
            father = null;
            foreach (var h in p.health.hediffSet.hediffs)
            {
                if (h is HediffWithParents hp && (h is Hediff_Pregnant || h is Hediff_Labor || h is Hediff_LaborPushing)) { father = hp.Father; return h; }
                var t = h.GetType();
                if (t.FullName != null && t.FullName.StartsWith("rjw.") && t.Name.Contains("Pregnancy"))
                {
                    try { father = Traverse.Create(h).Field("father").GetValue<Pawn>(); } catch { }
                    return h;
                }
            }
            return null;
        }

        // every in-game hour
        // With RJW Menstruation, a female Messiah ovulates twice as many eggs, so twins and more come far more often.
        // The gene is given while she is the Messiah and taken away again if she stops being one.
        static GeneDef twinGene; static bool twinLooked;
        static void Multiples(Pawn living)
        {
            if (!twinLooked) { twinLooked = true; twinGene = DefDatabase<GeneDef>.GetNamedSilentFail("Menstruation_DoubleOvulation"); }
            var g = DevotionGame.Inst; if (twinGene == null || g == null) return;
            foreach (var p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep)
            {
                if (p.genes == null) continue;
                string key = "twin_" + p.GetUniqueLoadID();
                bool given = g.seenPregnancies.Contains(key);
                bool want = p == living && IsFemaleMessiah(p);
                if (want && !given && !p.genes.HasActiveGene(twinGene)) { p.genes.AddGene(twinGene, true); g.seenPregnancies.Add(key); }
                else if (!want && given)
                {
                    var gene = p.genes.GetGene(twinGene); if (gene != null) p.genes.RemoveGene(gene);
                    g.seenPregnancies.Remove(key);
                }
            }
        }

        public static void Tick()
        {
            var m = Living;
            try { Multiples(m); } catch (Exception e) { Log.Warning("[Messiah] multiples: " + e.Message); }
            if (!IsFemaleMessiah(m)) { carrying.Clear(); return; }
            var preg = PregnancyOf(m, out Pawn father);
            if (preg == null) { carrying.Remove(m.thingIDNumber); return; }
            carrying[m.thingIDNumber] = father;
            var g = DevotionGame.Inst; if (g == null) return;
            string hid = "fem_" + preg.GetUniqueLoadID();
            if (g.seenPregnancies.Contains(hid)) return;
            g.seenPregnancies.Add(hid);
            Conceived(m, father, preg);
        }

        static void Conceived(Pawn m, Pawn father, Hediff preg)
        {
            int men = MenInWindow(m, father);
            float chance = AsparaChance(m, father);
            bool aspara = AsparaMod.Available && !AsparaMod.IsAspara(m) && Rand.Chance(chance);
            if (aspara) AsparaMod.MakeAspara(m, father, preg);
            if (inside.TryGetValue(m.thingIDNumber, out var d)) d.Clear();

            // her followers rejoice
            if (m.Ideo != null)
                foreach (var p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep)
                {
                    if (p == m || p.Ideo != m.Ideo || !AgeGate.Adult(p)) continue;
                    DevotionUtil.Gain(p, MessiahMod.S.dOneTime * 0.5f, m, GainSource.OneTime);
                }
            string who = father != null ? " by " + father.LabelShort : "";
            string text = m.LabelShort + ", the Messiah, is with child" + who + ". Her faithful rejoice, and she feels none of the usual burdens of pregnancy.";
            if (AsparaMod.Available)
                text += aspara ? "\n\nThe child she carries is an Aspara." : "\n\nThe child she carries is not an Aspara this time (" + chance.ToStringPercent() + " chance from " + men + (men == 1 ? " man" : " men") + " in her fertile days).";
            Find.LetterStack.ReceiveLetter("The Messiah is with child", text, LetterDefOf.PositiveEvent, m);
        }
    }

    // Reaches into the Aspara mod (if loaded) to make the female Messiah's child an Aspara.
    public static class AsparaMod
    {
        static bool init; static Type birth, watch; static System.Reflection.MethodInfo replace, decide, isAspara; static System.Reflection.FieldInfo inst;
        static void Init()
        {
            if (init) return; init = true;
            birth = AccessTools.TypeByName("AsparaFollow.Birth"); watch = AccessTools.TypeByName("AsparaFollow.BirthWatch");
            var kids = AccessTools.TypeByName("AsparaFollow.Kids");
            if (birth == null || watch == null) return;
            replace = AccessTools.Method(birth, "ReplaceBabies"); decide = AccessTools.Method(watch, "Decide");
            inst = AccessTools.Field(watch, "Inst"); isAspara = kids == null ? null : AccessTools.Method(kids, "IsAspara");
        }
        public static bool Available { get { Init(); return decide != null && inst != null && DefDatabase<PawnKindDef>.GetNamedSilentFail("Aspara_Colonist") != null; } }
        public const float AsparaModChance = 0.25f;   // what the Aspara mod itself rolls for the Messiah's child
        public const float MaleMin = 0.30f;

        // The male Messiah's child: at least 30% (more for a Tantric God). Rolled here before the Aspara mod's own 25%,
        // or topped up after it if the Aspara mod already rolled "no".
        public static void MaleRoll(Pawn mother, Pawn father, Hediff preg)
        {
            try
            {
                Init();
                if (!Available || mother == null || IsAspara(mother)) return;
                var w = inst.GetValue(null); if (w == null) return;
                float c = Mathf.Max(MaleMin, Godhead.AsparaChance(father, MaleMin));
                var decided = AccessTools.Method(watch, "Decided"); var child = AccessTools.Method(watch, "AsparaChild");
                bool already = decided != null && (bool)decided.Invoke(w, new object[] { mother });
                bool roll;
                if (!already) roll = Rand.Chance(c);
                else if (child != null && (bool)child.Invoke(w, new object[] { mother })) return;
                else roll = Rand.Chance(Mathf.Clamp01((c - AsparaModChance) / (1f - AsparaModChance)));
                decide.Invoke(w, new object[] { mother, roll });
                if (roll) replace?.Invoke(null, new object[] { preg, mother, father });
            }
            catch (Exception e) { Log.Warning("[Messiah] Aspara roll: " + e.Message); }
        }

        public static bool IsAspara(Pawn p) { Init(); try { return isAspara != null ? (bool)isAspara.Invoke(null, new object[] { p }) : p.def.defName == "Aspara"; } catch { return p.def.defName == "Aspara"; } }
        public static void MakeAspara(Pawn mother, Pawn father, Hediff preg)
        {
            try
            {
                Init();
                var w = inst.GetValue(null); if (w == null) return;
                decide.Invoke(w, new object[] { mother, true });               // vanilla birth: born Aspara
                replace?.Invoke(null, new object[] { preg, mother, father });  // babies made in advance (RJW): swapped now
            }
            catch (Exception e) { Log.Warning("[Messiah] Aspara child: " + e.Message); }
        }
    }

    // Her own pregnancy: no pregnancy mood penalties, and a holy joy of her own.
    public class ThoughtWorker_HolyPregnancy : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => FemaleMessiah.IsFemaleMessiah(p) && FemaleMessiah.Carrying(p);
    }

    // Followers are glad while the Messiah carries a child.
    public class ThoughtWorker_MessiahWithChild : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            var m = FemaleMessiah.Living;
            return m != null && p != m && p.Ideo != null && p.Ideo == m.Ideo && FemaleMessiah.IsFemaleMessiah(m) && FemaleMessiah.Carrying(m);
        }
    }

    // Chosen Father: extra joy while the Messiah carries his child.
    public class ThoughtWorker_ChosenFather : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => VT.Has(p, VT.ChosenFather) && FemaleMessiah.FatherOf(FemaleMessiah.Living) == p;
    }

    // Devoted Lover: very happy while she carries his child, restless when it has been too long.
    public class ThoughtWorker_DevotedLover : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!VT.Has(p, VT.DevotedLover) || FemaleMessiah.Living == null) return false;
            if (FemaleMessiah.FatherOf(FemaleMessiah.Living) == p) return ThoughtState.ActiveAtStage(0);
            var g = TraitGame.Inst; if (g == null) return false;
            return Find.TickManager.TicksGame - g.LastCarried(p) > 15 * 60000 ? ThoughtState.ActiveAtStage(1) : false;
        }
    }
}
