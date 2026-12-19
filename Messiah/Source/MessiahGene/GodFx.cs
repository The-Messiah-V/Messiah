using RimWorld;
using Verse;

namespace MessiahGene
{
    // The godheads' own visual effects (holy light, shields, mandalas). Falls back to the vanilla psycast flash.
    public static class GodFx
    {
        public static void Burst(IntVec3 c, Map map, string fleck, float scale)
        {
            if (map == null || !c.IsValid) return;
            var d = DefDatabase<FleckDef>.GetNamedSilentFail(fleck) ?? FleckDefOf.PsycastAreaEffect;
            FleckMaker.Static(c, map, d, scale);
        }
    }
}
