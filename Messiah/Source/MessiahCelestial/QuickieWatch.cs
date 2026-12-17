using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MessiahCelestial
{
    // RJW's quickie walks both pawns to a private spot, but the partner's walk can be dropped
    // for her own needs. If the Messiah is waiting on a quickie and his partner wandered off,
    // send her back. After three tries, cancel his wait.
    public class QuickieWatch : GameComponent
    {
        readonly Dictionary<int, int> recalls = new Dictionary<int, int>();
        static GeneDef messiah;

        public QuickieWatch(Game game) { }

        static bool Fine(Job j) => j != null && (j.def.defName == "GettingQuickie" || j.def == JobDefOf.Goto || j.def == JobDefOf.Wait || j.def.defName.StartsWith("Sex") || j.def.defName.Contains("Lovin"));

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 60 != 0) return;
            if (messiah == null) messiah = DefDatabase<GeneDef>.GetNamedSilentFail("VM_Messiah");
            if (messiah == null) return;
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn m in map.mapPawns.FreeColonistsSpawned)
                {
                    Job j = m.CurJob;
                    if (j == null || j.def.defName != "Quickie" || m.genes == null || !m.genes.HasActiveGene(messiah))
                    { recalls.Remove(m.thingIDNumber); continue; }
                    Pawn p = j.targetA.Pawn;
                    if (p == null || !p.Spawned || p.Map != map || Fine(p.CurJob)) continue;
                    if (p.Downed || p.Drafted || p.InMentalState || !p.Awake()) { m.jobs.EndCurrentJob(JobCondition.Incompletable); continue; }
                    recalls.TryGetValue(m.thingIDNumber, out int n);
                    if (n >= 3) { m.jobs.EndCurrentJob(JobCondition.Incompletable); recalls.Remove(m.thingIDNumber); continue; }
                    recalls[m.thingIDNumber] = n + 1;
                    IntVec3 dest = m.pather.MovingNow ? m.pather.Destination.Cell : m.Position;
                    p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Goto, dest), JobCondition.InterruptForced);
                }
            }
        }
    }
}
