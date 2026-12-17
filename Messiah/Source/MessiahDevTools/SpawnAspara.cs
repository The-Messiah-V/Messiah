using LudeonTK;
using RimWorld;
using Verse;

namespace MessiahGene.Dev
{
    public static class MessiahDebugActions
    {
        [DebugAction("Messiah", "Spawn Aspara", false, false, false, false, false, 0, false, actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnAspara()
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Aspara_Colonist");
            if (kind == null)
            {
                Messages.Message("Aspara race mod is not loaded.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map map = Find.CurrentMap;
            IntVec3 cell = UI.MouseCell();
            if (map == null || !cell.InBounds(map) || !cell.Standable(map)) return;
            PawnGenerationRequest req = new PawnGenerationRequest(kind, Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true, mustBeCapableOfViolence: false, fixedGender: Gender.Female);
            Pawn pawn = PawnGenerator.GeneratePawn(req);
            GenSpawn.Spawn(pawn, cell, map);
        }
    }
}
