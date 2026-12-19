using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    [DefOf]
    public static class MDefOf
    {
        public static GeneDef VM_Messiah;
        public static ThoughtDef VM_BlessedPresence;
        public static ThoughtDef VM_MessiahKindness;
        static MDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MDefOf)); }
    }

    public static class MessiahUtil
    {
        public static bool IsMessiah(Pawn p) => p?.genes != null && p.genes.HasActiveGene(MDefOf.VM_Messiah);
        // Pronouns for the Messiah (or any pawn): she/her when female, he/him otherwise.
        public static bool Fem(Pawn p) => p != null && p.gender == Gender.Female;
        public static string He(Pawn p) => Fem(p) ? "she" : "he";
        public static string Him(Pawn p) => Fem(p) ? "her" : "him";
        public static string His(Pawn p) => Fem(p) ? "her" : "his";
        public static string Himself(Pawn p) => Fem(p) ? "herself" : "himself";
    }

    [StaticConstructorOnStartup]
    public static class Init
    {
        static Init() { new Harmony("Volomon.MessiahGene").PatchAll(typeof(Init).Assembly); }
    }

    // Aura: runs from a map component so it works no matter how genes tick in this version.
    public class MapComponent_Messiah : MapComponent
    {
        public MapComponent_Messiah(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0) return;
            TraumaBondUtil.Tick(map);
            var pawns = map.mapPawns.AllPawnsSpawned;
            var messiahs = pawns.Where(p => !p.Dead && !p.Downed && MessiahUtil.IsMessiah(p)).ToList();
            if (messiahs.Count == 0) return;
            foreach (Pawn m in messiahs)
            {
                if (MessiahMod.S.devotionEnabled) DevotionUtil.TryTithe(m, map);
                if (RjwHook.Active && m == DevotionUtil.Living) Desire.Tick(map, m);
                foreach (Pawn other in pawns.ToList())
                {
                    if (other == m || other.Dead || !other.RaceProps.Humanlike) continue;
                    bool radiant = VT.Has(m, VT.Radiant);
                    if (!other.Position.InHorDistOf(m.Position, MessiahMod.S.auraRadius * (radiant ? 1.5f : 1f))) continue;
                    if (MessiahMod.S.auraNeedsSight && !GenSight.LineOfSight(m.Position, other.Position, map)) continue;

                    var mem = other.needs?.mood?.thoughts?.memories;
                    // The blessing of his presence is for his followers (everyone, if Ideology is off).
                    bool follower = !ModsConfig.IdeologyActive || m.Ideo == null || other.Ideo == m.Ideo;
                    if (mem != null && follower)
                    {
                        var existing = mem.GetFirstMemoryOfDef(MDefOf.VM_BlessedPresence);
                        if (existing != null) existing.Renew();
                        else { mem.TryGainMemory(MDefOf.VM_BlessedPresence, m); existing = mem.GetFirstMemoryOfDef(MDefOf.VM_BlessedPresence); }
                        if (existing != null && radiant) existing.durationTicksOverride = MDefOf.VM_BlessedPresence.DurationTicks * 2;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_InteractionsTracker), nameof(Pawn_InteractionsTracker.TryInteractWith))]
    public static class Patch_Interact
    {
        static readonly HashSet<string> Negative = new HashSet<string> { "Insult", "Slight", "KindWords_Insult", "Breakup" };

        public static void Postfix(bool __result, Pawn ___pawn, Pawn recipient, InteractionDef intDef)
        {
            if (!__result || ___pawn == null || recipient == null || intDef == null) return;
            bool bad = IsNegative(intDef);
            if (HaremUtil.IsHead(___pawn) && HaremUtil.IsWife(recipient)) { if (bad) HaremGame.Inst?.NoteBad(recipient); else HaremGame.Inst?.NoteGood(recipient); }
            if (HaremUtil.IsHead(recipient) && HaremUtil.IsWife(___pawn)) { if (bad) HaremGame.Inst?.NoteBad(___pawn); else HaremGame.Inst?.NoteGood(___pawn); }
            if (bad)
            {
                if (MessiahUtil.IsMessiah(___pawn) && intDef.defName.Contains("Insult")) { var n = DevotionUtil.NeedOf(recipient); if (n != null) n.CurLevel -= MessiahMod.S.dLossInsult; }
                return;
            }
            TraumaBondUtil.NotifyKindness(___pawn, recipient);
            if (MessiahUtil.IsMessiah(___pawn)) DevotionUtil.Gain(recipient, MessiahMod.S.dGainInteraction, ___pawn, GainSource.Interaction);
            if (MessiahUtil.IsMessiah(recipient)) DevotionUtil.Gain(___pawn, MessiahMod.S.dGainInteraction, recipient, GainSource.Interaction);
            if (MessiahUtil.IsMessiah(___pawn)) Gain(recipient, ___pawn);
            if (MessiahUtil.IsMessiah(recipient)) Gain(___pawn, recipient);
        }

        static bool IsNegative(InteractionDef d)
        {
            if (Negative.Contains(d.defName)) return true;
            if (d.socialFightBaseChance > 0f) return true;
            var t = d.recipientThought;
            if (t?.stages != null && t.stages.Count > 0 && (t.stages[0].baseOpinionOffset < 0f || t.stages[0].baseMoodEffect < 0f)) return true;
            return false;
        }

        static void Gain(Pawn who, Pawn messiah)
        {
            if (who == messiah || !who.RaceProps.Humanlike) return;
            var t = (Thought_Memory)ThoughtMaker.MakeThought(MDefOf.VM_MessiahKindness);
            if (VT.Has(messiah, VT.SilverTongue) && t is Thought_MemorySocial ts) ts.opinionOffset = MDefOf.VM_MessiahKindness.stages[0].baseOpinionOffset * 2f;
            who.needs?.mood?.thoughts?.memories?.TryGainMemory(t, messiah);
        }
    }
}
