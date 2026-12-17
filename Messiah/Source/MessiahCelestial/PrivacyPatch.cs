using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MessiahCelestial
{
    // RJW looks for a private spot when anyone could see the couple. Spouses and people of the
    // same ideology don't count as onlookers.
    [StaticConstructorOnStartup]
    public static class PrivacyPatch
    {
        static PrivacyPatch()
        {
            try
            {
                var m = AccessTools.Method("rjw.CasualSex_Helper:MightBeSeen");
                var h = new Harmony("Volomon.Messiah.Privacy");
                if (m != null) h.Patch(m, prefix: new HarmonyMethod(typeof(PrivacyPatch), nameof(Prefix)));
                var sc = AccessTools.Method("rjw.CasualSex_Helper:ScoreSexSpot");
                if (sc != null) h.Patch(sc, postfix: new HarmonyMethod(typeof(PrivacyPatch), nameof(ScorePostfix)));
            }
            catch (Exception e) { Log.Warning("[Messiah] privacy patch failed: " + e.Message); }
        }

        // RJW scores candidate spots with no regard for distance, so couples can cross the map for a slightly
        // better one. Take a point off for every 2 tiles of walking (being seen costs 30, bad temperature 20).
        public static void ScorePostfix(IntVec3 cell, Pawn pawn, ref int __result)
        {
            if (pawn == null || !pawn.Spawned) return;
            __result -= (int)((cell - pawn.Position).LengthHorizontal / 2f);
        }

        static bool Trusted(Pawn x, Pawn a)
        {
            if (a == null) return false;
            if (x.ageTracker == null || x.ageTracker.AgeBiologicalYears < 18) return false;   // anyone under 18 always counts as an onlooker
            if (a.relations != null && (a.relations.DirectRelationExists(PawnRelationDefOf.Spouse, x) || a.relations.DirectRelationExists(PawnRelationDefOf.Fiance, x))) return true;
            return a.Ideo != null && x.Ideo == a.Ideo;
        }

        public static void Prefix(ref List<Pawn> otherPawns, Pawn pawn, Pawn partner)
        {
            if (otherPawns == null || otherPawns.Count == 0) return;
            var keep = new List<Pawn>(otherPawns.Count);
            foreach (Pawn x in otherPawns)
                if (!(Trusted(x, pawn) || Trusted(x, partner))) keep.Add(x);
            otherPawns = keep;
        }
    }
}
