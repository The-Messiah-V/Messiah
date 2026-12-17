#if STEAM
using Verse;
namespace MessiahGene
{
    public static class RjwHook { public static bool Active => false; }
    public static class Desire { public static void TickPending() { } public static void Tick(Map map, Pawn m) { } }
    public static class TraumaBondUtil
    {
        public static void Tick(Map map) { }
        public static void NotifyKindness(Pawn a, Pawn b) { }
        public static object BondOf(Pawn p) => null;
    }
}
#endif
