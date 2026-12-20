using RimWorld;
using Verse;

namespace MessiahGene
{
    // Scenario part: the colony starts with the Chalice of the Messiah beside them.
    public class ScenPart_StartingChalice : ScenPart
    {
        public override string Summary(Scenario scen) => "Start with the Chalice of the Messiah.";

        public override void PostGameStart()
        {
            var g = DevotionGame.Inst;
            Map map = Find.AnyPlayerHomeMap;
            if (g == null || map == null) return;
            if (g.chalice == null) g.chalice = new ChaliceState();
            var c = g.chalice;
            if (c.thing != null && !c.thing.Destroyed) return;
            Thing t = ChaliceUtil.MakeChalice();
            IntVec3 at = MapGenerator.PlayerStartSpot.IsValid ? MapGenerator.PlayerStartSpot : map.Center;
            GenPlace.TryPlaceThing(t, at, map, ThingPlaceMode.Near);
            c.thing = t; c.held = null; c.holder = null; c.settlement = null;
            c.stage = ChaliceState.Owned; c.everOwned = true; c.located = true; c.cooldownUntil = -1;
            ChaliceUtil.AcquiredLetter(t, true);
        }
    }
}
