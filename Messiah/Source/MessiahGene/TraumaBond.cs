using HarmonyLib;
using RimWorld;
using System.Linq;
using Verse;

namespace MessiahGene
{
    [DefOf]
    public static class TBDefOf
    {
        public static HediffDef VM_TraumaBond;
        public static ThoughtDef VM_TraumaBondNear;
        public static ThoughtDef VM_TraumaBondMissing;
        public static ThoughtDef VM_TraumaBondGrief;
        public static ThoughtDef VM_TraumaBondDevoted;
        static TBDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(TBDefOf)); }
    }

    public class Hediff_TraumaBond : HediffWithComps
    {
        public Pawn bondedTo;
        public int lastNearTick = -1;
        public int lastHurtTick = -1;
        public int kindCount;
        public override string LabelInBrackets => bondedTo != null ? bondedTo.LabelShort : base.LabelInBrackets;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref bondedTo, "bondedTo");
            Scribe_Values.Look(ref lastNearTick, "lastNearTick", -1);
            Scribe_Values.Look(ref lastHurtTick, "lastHurtTick", -1);
            Scribe_Values.Look(ref kindCount, "kindCount", 0);
        }
    }

    public static class TraumaBondUtil
    {
        public const float ExtremeBroken = 0.5f;
        const int Day = 60000;
        static MSettings S => MessiahMod.S;

        static HediffDef BrokenDef => DefDatabase<HediffDef>.GetNamedSilentFail("FeelingBroken");

        public static Hediff_TraumaBond BondOf(Pawn p) =>
            p?.health?.hediffSet?.GetFirstHediffOfDef(TBDefOf.VM_TraumaBond) as Hediff_TraumaBond;

        // Called each time the Messiah rapes someone.
        public static void Check(Pawn victim, Pawn messiah)
        {
            if (!S.bondEnabled || victim?.health == null || messiah == null) return;
            int now = Find.TickManager.TicksGame;
            var bond = BondOf(victim);
            if (bond != null)
            {
                if (bond.bondedTo == messiah) { bond.lastHurtTick = now; bond.kindCount = 0; }
                return;
            }
            var brokenDef = BrokenDef; if (brokenDef == null) return;
            var broken = victim.health.hediffSet.GetFirstHediffOfDef(brokenDef);
            if (broken == null || broken.Severity < ExtremeBroken) return;      // must be extremely broken
            // will only exists for prisoners; colonists and slaves are not blocked by it
            if (S.bondNeedsZeroWill && victim.IsPrisoner && victim.guest != null && victim.guest.will > 0f) return;
            if (!Rand.Chance(S.bondChance)) return;

            bond = (Hediff_TraumaBond)HediffMaker.MakeHediff(TBDefOf.VM_TraumaBond, victim);
            bond.bondedTo = messiah; bond.lastNearTick = now; bond.lastHurtTick = now;
            victim.health.AddHediff(bond);
            broken.Severity = ExtremeBroken - 0.01f; // Trauma Bond replaces Extremely Broken
            Find.LetterStack.ReceiveLetter("Trauma bond", $"{victim.LabelShort} has formed a trauma bond with {messiah.LabelShort}.\n\nThey feel drawn to {messiah.LabelShort}, are calmer near them, and are more open to their faith. Being apart makes them anxious.", LetterDefOf.PositiveEvent, new LookTargets(victim, messiah));
        }

        public static void NotifyKindness(Pawn a, Pawn b)
        {
            var bond = BondOf(a); if (bond != null && bond.bondedTo == b) bond.kindCount++;
            bond = BondOf(b); if (bond != null && bond.bondedTo == a) bond.kindCount++;
        }

        static void End(Pawn p, Hediff_TraumaBond b, string label, string msg, LetterDef type)
        {
            p.health.RemoveHediff(b);
            Find.LetterStack.ReceiveLetter(label, msg, type, new LookTargets(p));
        }

        public static void Tick(Map map)
        {
            int now = Find.TickManager.TicksGame;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p.Dead || p.health == null) continue;
                var b = BondOf(p);
                if (b == null) continue;
                var m = b.bondedTo;
                var mem = p.needs?.mood?.thoughts?.memories;
                if (m == null) { p.health.RemoveHediff(b); continue; }

                // keep "Feeling broken" from going past "broken" while bonded
                var brokenDef = BrokenDef;
                var br = brokenDef != null ? p.health.hediffSet.GetFirstHediffOfDef(brokenDef) : null;
                if (br != null && br.Severity >= ExtremeBroken) br.Severity = ExtremeBroken - 0.01f;

                // Grief
                if (m.Dead)
                {
                    mem?.TryGainMemory(TBDefOf.VM_TraumaBondGrief, m);
                    End(p, b, "Trauma bond broken", $"{p.LabelShort} is devastated by {m.LabelShort}'s death. The trauma bond is broken.", LetterDefOf.NegativeEvent);
                    continue;
                }

                if (b.lastNearTick < 0) b.lastNearTick = now;
                if (b.lastHurtTick < 0) b.lastHurtTick = now;
                bool near = m.Spawned && m.Map == map && p.Position.InHorDistOf(m.Position, S.bondRadius);
                if (near)
                {
                    b.lastNearTick = now;
                    var ex = mem?.GetFirstMemoryOfDef(TBDefOf.VM_TraumaBondNear);
                    if (ex != null) ex.Renew(); else mem?.TryGainMemory(TBDefOf.VM_TraumaBondNear, m);
                }
                else if (now - b.lastNearTick > S.freeDays * Day)
                {
                    End(p, b, "Trauma bond ended", $"{p.LabelShort} has finally broken free of the trauma bond with {m.LabelShort}.", LetterDefOf.NeutralEvent);
                    continue;
                }
                else if (now - b.lastNearTick > S.missDays * Day && mem != null)
                {
                    var ex = mem.GetFirstMemoryOfDef(TBDefOf.VM_TraumaBondMissing);
                    if (ex != null) ex.Renew(); else mem.TryGainMemory(TBDefOf.VM_TraumaBondMissing, m);
                }

                // Healing: treated well for long enough turns the bond into real devotion
                if (now - b.lastHurtTick >= S.healDays * Day && b.kindCount >= S.healKindness)
                {
                    mem?.TryGainMemory(TBDefOf.VM_TraumaBondDevoted, m);
                    End(p, b, "Trauma bond healed", $"{p.LabelShort}'s trauma bond with {m.LabelShort} has healed into genuine devotion.", LetterDefOf.PositiveEvent);
                }
            }
        }
    }

    // Easy convert: only toward the bonded one's ideoligion, and only a modest boost
    // (stacks on top of anything else that converts, e.g. Sexual Gospel, so keep it small).
    [HarmonyPatch(typeof(Pawn_IdeoTracker), nameof(Pawn_IdeoTracker.IdeoConversionAttempt))]
    public static class Patch_TraumaBondConvert
    {
        public static void Prefix(Pawn ___pawn, ref float certaintyReduction, Ideo initiatorIdeo)
        {
            var b = TraumaBondUtil.BondOf(___pawn);
            if (b?.bondedTo != null && initiatorIdeo != null && b.bondedTo.Ideo == initiatorIdeo)
                certaintyReduction *= MessiahMod.S.bondConvertFactor;
        }
    }
}
