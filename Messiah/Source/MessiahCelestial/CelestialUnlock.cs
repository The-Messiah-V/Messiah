using RimWorld;
using Verse;

namespace MessiahCelestial
{
    // Unlocks the Celestial workbench research the moment a colonist carries the Messiah gene.
    public class GameComponent_CelestialUnlock : GameComponent
    {
        public GameComponent_CelestialUnlock(Game game) { }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0) return;
            ResearchProjectDef proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("VM_CelestialWorkbench");
            if (proj == null || proj.IsFinished) return;
            GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail("VM_Messiah");
            if (gene == null) return;
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (p.genes != null && p.genes.HasActiveGene(gene))
                {
                    Find.ResearchManager.FinishProject(proj, false, p, false);
                    Find.LetterStack.ReceiveLetter("Celestial workbench revealed",
                        p.LabelShort + " has revealed the design of the Celestial workbench to the colony. It can now be built.",
                        LetterDefOf.PositiveEvent, p);
                    return;
                }
            }
        }
    }
}
