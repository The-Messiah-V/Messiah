using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace MessiahGene
{
    // Thermo Dress used to be part of Messiah and is now its own mod.
    // This stub stays so saves made with Messiah 1.1.0 still load cleanly: it reads the old data once,
    // puts every colonist it had undressed back in their normal outfit, unlocks any clothes it forced on,
    // and then does nothing. It never writes anything back to the save.
    public class ThermoTracker : GameComponent
    {
        Dictionary<Pawn, ApparelPolicy> original = new Dictionary<Pawn, ApparelPolicy>();
        HashSet<Apparel> forcedByUs = new HashSet<Apparel>();
        Dictionary<Pawn, int> lastSwitch = new Dictionary<Pawn, int>();
        HashSet<Pawn> excluded = new HashSet<Pawn>();
        List<Pawn> tmpP, tmpP2; List<ApparelPolicy> tmpO; List<int> tmpI;

        public ThermoTracker(Game g) { }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) return;   // nothing left to save
            Scribe_Collections.Look(ref original, "original", LookMode.Reference, LookMode.Reference, ref tmpP, ref tmpO);
            Scribe_Collections.Look(ref lastSwitch, "lastSwitch", LookMode.Reference, LookMode.Value, ref tmpP2, ref tmpI);
            Scribe_Collections.Look(ref forcedByUs, "forcedByUs", LookMode.Reference);
            Scribe_Collections.Look(ref excluded, "excluded", LookMode.Reference);
        }

        public override void FinalizeInit()
        {
            try
            {
                int restored = 0;
                if (original != null)
                    foreach (var kv in original.ToList())
                    {
                        var p = kv.Key; var o = kv.Value;
                        if (p == null || p.Dead || p.outfits == null || o == null) continue;
                        if (!Current.Game.outfitDatabase.AllOutfits.Contains(o)) continue;
                        p.outfits.CurrentApparelPolicy = o;
                        if (p.mindState != null) p.mindState.nextApparelOptimizeTick = Find.TickManager.TicksGame;
                        restored++;
                    }
                if (forcedByUs != null)
                    foreach (var a in forcedByUs.ToList())
                    {
                        var w = a?.Wearer;
                        if (w?.outfits?.forcedHandler != null) w.outfits.forcedHandler.SetForced(a, false);
                    }
                if (restored > 0) Log.Message("[Messiah] Thermo Dress is now a separate mod. Put " + restored + " colonist(s) back in their normal outfit.");
            }
            catch (System.Exception e) { Log.Warning("[Messiah] Old Thermo Dress cleanup: " + e.Message); }
            original?.Clear(); forcedByUs?.Clear(); lastSwitch?.Clear(); excluded?.Clear();
        }
    }
}
