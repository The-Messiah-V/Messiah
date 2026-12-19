using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;

namespace MessiahGene
{
    [DefOf]
    public static class FDefOf
    {
#if !STEAM
        public static ThoughtDef VM_TakenByMessiah;
        public static ThoughtDef VM_FirstTimeMessiah;
        public static ThoughtDef VM_FilledByMessiah;
        public static ThoughtDef VM_LayWithMessiah;
#endif
        public static ThoughtDef VM_ConceivedMessiahChild;
        public static ThoughtDef VM_CarryingMessiahChild;
        public static ThoughtDef VM_LostMessiahChild;
        public static ThoughtDef VM_BoreMessiahChild;
#if !STEAM
        public static ThoughtDef VM_TurnedAwayByMessiah;
        public static ThoughtDef VM_HadToTurnAway;
#endif
        static FDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(FDefOf)); }
    }

    // Sex-related negatives become small positives when the Messiah is the partner or father,
    // for followers of the Messiah's faith only. Everyone else keeps the normal thoughts.
    public static class Flips
    {
#if !STEAM
        static readonly HashSet<string> Taken = new HashSet<string> { "GotRaped", "GotAnalRaped", "GotAnalRapedByFemale", "GotRapedUnconscious", "MasochistGotRapedUnconscious", "BeenRaped_NotSubmissive", "BeenRaped_Submissive" };
        static readonly HashSet<string> FirstTime = new HashSet<string> { "UnfortunateLostVirginity", "Virgin_Precious_Taken", "Virgin_Precious_Taken_Forcefully" };
        static readonly HashSet<string> CameInside = new HashSet<string> { "CameInsideF", "CameInsideFLowFert", "HaterCameInsideF", "HaterCameInsideFEstrus", "HaterCameInsideFSafe" };
        static readonly HashSet<string> Ordinary = new HashSet<string> { "Sex_NonPromiscuous" };
#endif
        static readonly HashSet<string> PregnancyNeg = new HashSet<string> { "Pregnancy_Horrible_Pregnant", "UnwantedPregnancy", "UnwantedPregnancyMild" };
        static readonly Dictionary<int, (Pawn messiah, int tick)> recent = new Dictionary<int, (Pawn, int)>();
        static readonly Dictionary<int, int> lastFilled = new Dictionary<int, int>();
        static bool busy;

        public static void MarkPartner(Pawn p, Pawn messiah) { if (p != null) recent[p.thingIDNumber] = (messiah, Find.TickManager.TicksGame); }

        static bool Negative(ThoughtDef d)
        {
            if (d?.stages == null) return false;
            foreach (var st in d.stages) if (st != null && (st.baseMoodEffect < 0f || st.baseOpinionOffset < 0f)) return true;
            return false;
        }

        static Pawn MessiahPartner(Pawn thinker, Pawn other)
        {
            if (other != null && other != thinker && MessiahUtil.IsMessiah(other)) return other;
            if (recent.TryGetValue(thinker.thingIDNumber, out var r) && Find.TickManager.TicksGame - r.tick <= 2500) return r.messiah;
            return null;
        }

        static bool SameFaith(Pawn a, Pawn m) => a?.Ideo != null && m != null && a.Ideo == m.Ideo;

        static void Gain(Pawn p, ThoughtDef def, Pawn other)
        {
            var mem = p.needs?.mood?.thoughts?.memories; if (mem == null || def == null) return;
            busy = true;
            try { mem.TryGainMemory(def, other); } finally { busy = false; }
        }

#if !STEAM
        public static void GiveFilled(Pawn p, Pawn messiah)
        {
            int now = Find.TickManager.TicksGame;
            if (lastFilled.TryGetValue(p.thingIDNumber, out int t) && now - t < 600) return; // RJW + menstruation report the same act
            lastFilled[p.thingIDNumber] = now;
            Gain(p, FDefOf.VM_FilledByMessiah, messiah);
        }

#endif
        // true = the original thought is handled (replaced or dropped)
        public static bool Handle(Pawn thinker, ThoughtDef def, Pawn other)
        {
            if (busy || thinker == null || def == null || !MessiahMod.S.blockRapeDebuffs || !ModsConfig.IdeologyActive) return false;
            string n = def.defName;

            // Miscarriage / stillbirth of the Messiah's child: keep vanilla's thought, add ours on top
            if (n.IndexOf("Miscarr", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Stillbirth", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (Pregnancies.Carrying(thinker)) { Gain(thinker, FDefOf.VM_LostMessiahChild, Pregnancies.FatherOf(thinker)); Pregnancies.Forget(thinker); }
                return false;
            }
            // Live birth of the Messiah's child: keep vanilla's thought, add ours on top
            if (n == "BabyBorn") { Pregnancies.Born(thinker); return false; }
            if (PregnancyNeg.Contains(n)) return Pregnancies.Carrying(thinker) || (FemaleMessiah.IsFemaleMessiah(thinker) && FemaleMessiah.Carrying(thinker)); // drop the pregnancy negatives for the Messiah's child

#if !STEAM
            if (!AgeGate.Adult(thinker)) return false; // adults only, always
            var m = MessiahPartner(thinker, other);
            if (m == null || m == thinker || !(SameFaith(thinker, m) || VT.Has(thinker, VT.Yielding))) return false;

            if (FirstTime.Contains(n))
            {
                Gain(thinker, FDefOf.VM_FirstTimeMessiah, m);
                var g = DevotionGame.Inst;
                if (g != null && !g.firstTimers.Contains(thinker.thingIDNumber))
                { g.firstTimers.Add(thinker.thingIDNumber); DevotionUtil.Gain(thinker, MessiahMod.S.dOneTime, m, GainSource.OneTime); }
                return true;
            }
            if (CameInside.Contains(n)) { GiveFilled(thinker, m); return true; }
            if (Ordinary.Contains(n)) { Gain(thinker, FDefOf.VM_LayWithMessiah, m); return true; }
            if (Taken.Contains(n) || (n.IndexOf("rap", StringComparison.OrdinalIgnoreCase) >= 0 && Negative(def)))
            { Gain(thinker, FDefOf.VM_TakenByMessiah, m); return true; }
#endif
            return false;
        }
    }

    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new Type[] { typeof(Thought_Memory), typeof(Pawn) })]
    public static class Patch_FlipMemory
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(MemoryThoughtHandler __instance, Thought_Memory newThought, Pawn otherPawn)
        {
            try { return !Flips.Handle(__instance.pawn, newThought?.def, otherPawn ?? (newThought as Thought_MemorySocial)?.otherPawn); }
            catch { return true; }
        }
    }

    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new Type[] { typeof(ThoughtDef), typeof(Pawn), typeof(Precept) })]
    public static class Patch_FlipMemoryDef
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(MemoryThoughtHandler __instance, ThoughtDef def, Pawn otherPawn)
        {
            try { return !Flips.Handle(__instance.pawn, def, otherPawn); }
            catch { return true; }
        }
    }

    // ---- Pregnancies by the Messiah (vanilla Biotech and RJW) ----
    public static class Pregnancies
    {
        static readonly Dictionary<int, Pawn> carrying = new Dictionary<int, Pawn>(); // mother id -> father

        public static bool Carrying(Pawn p) => p != null && carrying.ContainsKey(p.thingIDNumber);
        public static Pawn FatherOf(Pawn p) => p != null && carrying.TryGetValue(p.thingIDNumber, out var f) ? f : null;
        public static void Forget(Pawn p) { if (p != null) carrying.Remove(p.thingIDNumber); }

        static Pawn Father(Hediff h)
        {
            try
            {
                var t = h.GetType();
                var prop = AccessTools.Property(t, "Father");
                if (prop != null && prop.PropertyType == typeof(Pawn)) return prop.GetValue(h) as Pawn;
                var fld = AccessTools.Field(t, "father");
                if (fld != null && fld.FieldType == typeof(Pawn)) return fld.GetValue(h) as Pawn;
            }
            catch { }
            return null;
        }

        public static bool IsMessiahFather(Pawn f)
        {
            var g = DevotionGame.Inst; if (f == null || g == null) return false;
            return f == g.primary || g.messiahIds.Contains(f.thingIDNumber);
        }

        // Birth of the Messiah's child (vanilla BabyBorn thought, or RJW's own pregnancy PostBirth)
        public static void Born(Pawn mother)
        {
            if (mother == null || !Carrying(mother)) return;
            var f = FatherOf(mother);
            Forget(mother);
            if (!MessiahMod.S.blockRapeDebuffs) return;
            mother.needs?.mood?.thoughts?.memories?.TryGainMemory(FDefOf.VM_BoreMessiahChild, f);
            DevotionUtil.Gain(mother, MessiahMod.S.dOneTime, f, GainSource.OneTime);
        }

        public static void Tick()
        {
            var g = DevotionGame.Inst; if (g == null || !ModsConfig.IdeologyActive) return;
            if (g.primary != null && !g.messiahIds.Contains(g.primary.thingIDNumber)) g.messiahIds.Add(g.primary.thingIDNumber);
            var stillCarrying = new HashSet<int>();
            foreach (var p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                if (!p.RaceProps.Humanlike || p.health == null || p.Ideo == null || IsMessiahFather(p) || !AgeGate.Adult(p)) continue;
                foreach (var h in p.health.hediffSet.hediffs)
                {
                    var f = Father(h);
                    if (IsMessiahFather(f) && !g.seenPregnancies.Contains("asp_" + h.GetUniqueLoadID())) { g.seenPregnancies.Add("asp_" + h.GetUniqueLoadID()); AsparaMod.MaleRoll(p, f, h); }
                    if (!IsMessiahFather(f) || f.Ideo == null || p.Ideo != f.Ideo) continue;
                    stillCarrying.Add(p.thingIDNumber);
                    carrying[p.thingIDNumber] = f;
                    string hid = h.GetUniqueLoadID();
                    if (!g.seenPregnancies.Contains(hid))
                    {
                        g.seenPregnancies.Add(hid);
                        p.needs?.mood?.thoughts?.memories?.TryGainMemory(FDefOf.VM_ConceivedMessiahChild, f);
                        DevotionUtil.Gain(p, MessiahMod.S.dOneTime, f, GainSource.OneTime);
                    }
                    break;
                }
            }
            foreach (var id in carrying.Keys.ToList()) if (!stillCarrying.Contains(id)) carrying.Remove(id);
        }
    }

    public class ThoughtWorker_CarryingMessiahChild : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => Pregnancies.Carrying(p);
    }
}
