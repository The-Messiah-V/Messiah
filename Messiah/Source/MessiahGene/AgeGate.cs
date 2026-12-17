using RimWorld;
using Verse;

namespace MessiahGene
{
    // Everything romantic or sexual in this mod is for adults 18 and over.
    // The base game treats 13 as an adult life stage, so the life stage alone is not enough.
    public static class AgeGate
    {
        public const int MinAge = 18;
        public static bool Adult(Pawn p) =>
            p != null && p.DevelopmentalStage == DevelopmentalStage.Adult &&
            p.ageTracker != null && p.ageTracker.AgeBiologicalYears >= MinAge;
    }
}
