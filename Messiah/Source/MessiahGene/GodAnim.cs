using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MessiahGene
{
    // Short frame-by-frame light animations for the godheads' big moments (Apotheosis, Mind Upload rebuild,
    // Phoenix, Nirvana), drawn over the pawn the same way as the Aspara ascension lotus.
    public static class GodAnim
    {
        static readonly int[] FrameStart = { 0, 40, 80, 120, 160, 175, 190, 205 };
        static readonly float[] FrameScale = { 1.2f, 1.6f, 2.0f, 2.4f, 3.2f, 3.4f, 3.6f, 3.8f };
        const int Flash = 160, End = 220;

        class Run { public Pawn pawn; public IntVec3 cell; public Map map; public string set; public int start; public float size; }
        static readonly List<Run> runs = new List<Run>();
        static readonly Dictionary<string, FleckDef[]> sets = new Dictionary<string, FleckDef[]>();

        static FleckDef[] Frames(string set)
        {
            if (!sets.TryGetValue(set, out var f))
            {
                f = new FleckDef[8];
                for (int i = 0; i < 8; i++) f[i] = DefDatabase<FleckDef>.GetNamedSilentFail("VM_Anim_" + set + "_" + (i + 1));
                sets[set] = f;
            }
            return f;
        }

        // size scales the whole animation (1 = around one pawn; bigger for map-wide moments).
        public static void Play(Pawn p, string set, float size = 1f)
        {
            if (p == null || !p.Spawned) return;
            runs.Add(new Run { pawn = p, cell = p.Position, map = p.Map, set = set, start = Find.TickManager.TicksGame + 1, size = size });
        }

        public static void Tick()
        {
            if (runs.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                Run r = runs[i];
                try
                {
                    int t = now - r.start;
                    if (t < 0) continue;
                    Map map = r.pawn != null && r.pawn.Spawned ? r.pawn.Map : r.map;
                    if (map == null || t >= End) { runs.RemoveAt(i); continue; }
                    Vector3 pos = r.pawn != null && r.pawn.Spawned ? r.pawn.DrawPos : r.cell.ToVector3Shifted();
                    var frames = Frames(r.set);
                    for (int f = 0; f < 8; f++)
                        if (t == FrameStart[f] && frames[f] != null) FleckMaker.Static(pos, map, frames[f], (r.set == "Rebuild" ? 2.2f : FrameScale[f]) * r.size);   // the rebuilt body keeps one size
                    if (t < Flash && t % 9 == 0) FleckMaker.ThrowMicroSparks(pos + new Vector3(Rand.Range(-0.8f, 0.8f), 0f, Rand.Range(-0.8f, 0.8f)) * r.size, map);
                    if (t == Flash)
                    {
                        FleckMaker.Static(pos, map, FleckDefOf.PsycastSkipFlashEntry, 3f * r.size);
                        FleckMaker.ThrowLightningGlow(pos, map, 4f * r.size);
                        (DefDatabase<SoundDef>.GetNamedSilentFail("VM_Snd_" + r.set) ?? SoundDefOf.PsychicSootheGlobal).PlayOneShotOnCamera(map);
                    }
                }
                catch (Exception e) { runs.RemoveAt(i); Log.ErrorOnce("[Messiah] godhead animation: " + e, 7741036); }
            }
        }
    }
}
