using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using UnityEngine;

namespace MessiahGene
{
    [DefOf]
    public static class DesireDefOf
    {
        public static InteractionDef VM_AskMessiahForLovin;
        public static JobDef VM_SeekMessiah;
        static DesireDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(DesireDefOf)); }
    }

    // Followers of the Messiah's faith seek him out when horny (RJW only).
    public static class Desire
    {
        static MSettings S => MessiahMod.S;
        static MethodInfo mHorny, mCanRape, mCanGetRaped;
        static bool looked;
        static JobDef quickie, rape;
        static readonly Dictionary<int, int> nextTry = new Dictionary<int, int>();
        public static readonly Dictionary<int, bool> outcome = new Dictionary<int, bool>();

        static void Look()
        {
            if (looked) return; looked = true;
            var xxx = AccessTools.TypeByName("rjw.xxx");
            if (xxx == null) return;
            mHorny = AccessTools.Method(xxx, "is_hornyorfrustrated", new[] { typeof(Pawn) });
            mCanRape = AccessTools.Method(xxx, "can_rape", new[] { typeof(Pawn), typeof(bool) });
            mCanGetRaped = AccessTools.Method(xxx, "can_get_raped", new[] { typeof(Pawn) });
            quickie = DefDatabase<JobDef>.GetNamedSilentFail("Quickie");
            rape = DefDatabase<JobDef>.GetNamedSilentFail("RandomRape");
        }

        public static bool Available { get { Look(); return mHorny != null && quickie != null; } }

        static bool Call(MethodInfo m, params object[] a) { try { return m != null && (bool)m.Invoke(null, a); } catch { return false; } }

        // RJW Sexperience Ideology precepts
        static bool Has(Ideo i, string def) => i != null && i.PreceptsListForReading.Any(p => p.def.defName == def);
        public static bool Promiscuous(Ideo i) => Has(i, "Sex_Promiscuous");
        public static bool RapeOk(Ideo i) => Has(i, "Rape_Acceptable") || Has(i, "Rape_Honorable");

        public static void Tick(Map map, Pawn messiah)
        {
            if (!S.desireEnabled || !Available || messiah == null || !messiah.Spawned || InSex(messiah)) return;
            var ideo = messiah.Ideo;
            if (!Promiscuous(ideo) && !RapeOk(ideo)) return;          // neither: normal behaviour
            if (!AgeGate.Adult(messiah)) return;                        // 18+ only
            if (messiah.Downed || !messiah.Awake() || messiah.InMentalState || messiah.Drafted) return;
            if (SleepHours(messiah)) return;   // nobody asks during the Messiah's scheduled sleep
            if (InRitual(messiah)) return;     // nor during a ritual or gathering
            int now = Find.TickManager.TicksGame;
            foreach (var p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (!p.RaceProps.Humanlike || !(p.IsColonist || p.IsPrisonerOfColony || p.IsSlaveOfColony)) continue;
                if (p == messiah || p.Ideo != ideo || DevotionUtil.NeedOf(p) == null) continue;
                if (nextTry.TryGetValue(p.thingIDNumber, out int t) && now < t) continue;
                if (p.Downed || p.Drafted || p.InMentalState || !p.Awake() || !AgeGate.Adult(p)) continue;
                if (p.relations.OpinionOf(messiah) < 0) continue;
                if (VT.Has(p, VT.Dominant)) continue;                                   // too proud to ask
                var cur = p.CurJob;
                if (cur != null && (cur.playerForced || !cur.def.casualInterruptible || cur.def == DesireDefOf.VM_SeekMessiah || cur.def == quickie || cur.def == rape)) continue;
                if (!Call(mHorny, p)) continue;
                if (!p.CanReach(messiah, PathEndMode.Touch, Danger.Some)) continue;
                if (InRitual(p)) continue;
                if (!InArea(p, messiah.Position) || !InArea(messiah, p.Position)) continue;   // respect both pawns' allowed areas
                nextTry[p.thingIDNumber] = now + (int)(S.desireCooldownHours * 2500f * (VT.Has(p, VT.Ravenous) ? 0.5f : 1f));
                p.jobs.StartJob(JobMaker.MakeJob(DesireDefOf.VM_SeekMessiah, messiah), JobCondition.InterruptForced);
            }
        }

        static MethodInfo mFrustrated, mHornyOnly;
        // Romance chance x asker's beauty x the Messiah's sex drive x the Messiah's boredom, capped at 100%.
        public static float AcceptChance(Pawn asker, Pawn messiah, float baseChance)
        {
            Look();
            float beauty = 0f; try { beauty = asker.GetStatValue(StatDefOf.PawnBeauty); } catch { }
            float f = Mathf.Clamp(1f + 0.15f * beauty, 0.7f, 1.3f);
            if (mFrustrated == null) { var xxx = AccessTools.TypeByName("rjw.xxx"); mFrustrated = AccessTools.Method(xxx, "is_frustrated", new[] { typeof(Pawn) }); mHornyOnly = AccessTools.Method(xxx, "is_horny", new[] { typeof(Pawn) }); }
            if (Call(mFrustrated, messiah)) f *= 1.5f; else if (Call(mHornyOnly, messiah)) f *= 1.25f;
            float joy = messiah.needs?.joy?.CurLevelPercentage ?? 1f;
            f *= 1f + 0.5f * (1f - joy);
            return Mathf.Clamp01(baseChance * f);
        }

        // Quickies this mod started, by initiator id -> tick. Used to stop RJW starting them at a distance.
        public static readonly Dictionary<int, int> ourQuickies = new Dictionary<int, int>();

        public static bool InSex(Pawn p)
        {
            for (var t = p?.jobs?.curDriver?.GetType(); t != null; t = t.BaseType)
                if (t.FullName == "rjw.JobDriver_Sex") return true;
            return false;
        }

        // Taking part in (or watching) a ritual, party or other gathering.
        public static bool InRitual(Pawn p)
        {
            var lj = p?.GetLord()?.LordJob;
            return lj is LordJob_Ritual || lj is LordJob_Joinable_Gathering;
        }

        public static bool SleepHours(Pawn p)
        {
            try { return p.timetable?.CurrentAssignment == TimeAssignmentDefOf.Sleep; } catch { return false; }
        }

        // True if the cell is inside the pawn's allowed area (or the pawn has no restriction).
        public static bool InArea(Pawn p, IntVec3 c)
        {
            try
            {
                var area = p.playerSettings?.EffectiveAreaRestrictionInPawnCurrentMap;
                return area == null || area[c];
            }
            catch { return true; }
        }

        static bool MessiahFree(Pawn messiah, Pawn p)
        {
            if (!InArea(messiah, p.Position) || !InArea(p, messiah.Position)) return false;
            if (SleepHours(messiah)) return false;
            if (InRitual(messiah) || InRitual(p)) return false;
            if (messiah.Drafted || messiah.Downed || !messiah.Awake() || messiah.InMentalState) return false;
            var cur = messiah.CurJob;
            if (cur != null && (cur.playerForced || cur.def == quickie || cur.def == rape)) return false;
            if (InSex(messiah)) return false;   // never interrupt any RJW act (rape, prisoner rape, lovin', quickie...)
            if (messiah.needs?.rest != null && messiah.needs.rest.CurLevelPercentage < 0.15f) return false; // about to sleep
            return messiah.CanReach(p, PathEndMode.Touch, Danger.Some);
        }

        // After the interaction: on yes the Messiah initiates (RJW then handles prisoners in their cell correctly);
        // rape if rejected and allowed.
        static readonly List<(Pawn messiah, Pawn p, int tick)> pending = new List<(Pawn, Pawn, int)>();

        // Called every tick
        public static void TickPending()
        {
            if (pending.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var (m, p, t) = pending[i];
                if (now <= t) continue;
                pending.RemoveAt(i);
                try
                {
                    if (m == null || p == null || !m.Spawned || !p.Spawned || m.Map != p.Map || !MessiahFree(m, p)) continue;
                    ourQuickies[m.thingIDNumber] = now;
                    m.jobs.StartJob(JobMaker.MakeJob(quickie, p), JobCondition.InterruptForced);
                }
                catch (Exception e) { Log.Warning("[Messiah] could not start quickie: " + e.Message); }
            }
        }

        public static Job FollowUp(Pawn p, Pawn messiah, bool accepted)
        {
            int n = S.askNotice;
            if (accepted)
            {
                if (!MessiahFree(messiah, p)) return null;   // busy: "not right now", no penalty
                if (n == 1 || n == 2) Messages.Message($"{messiah.LabelShort} accepted {p.LabelShort}'s request for lovin'.", p, MessageTypeDefOf.NeutralEvent);
                // Start the Messiah's quickie on the next tick, after the follower's ask job has ended.
                // Starting it here (inside the follower's toil) let RJW hand the follower its receiver job,
                // which our own job ending then cancelled: no receiver = no animation.
                pending.Add((messiah, p, Find.TickManager.TicksGame));
                return JobMaker.MakeJob(JobDefOf.Wait, 600);   // the follower waits; RJW moves them if needed
            }
            if (n == 1 || n == 3) Messages.Message($"{messiah.LabelShort} turned down {p.LabelShort}'s request for lovin'.", p, MessageTypeDefOf.NegativeEvent);
            if (rape != null && RapeOk(p.Ideo) && Call(mCanRape, p, false) && Call(mCanGetRaped, messiah))
            {
                if (n == 1 || n == 4) Messages.Message($"{p.LabelShort} would not take no for an answer from {messiah.LabelShort}.", p, MessageTypeDefOf.NegativeEvent);
                return JobMaker.MakeJob(rape, messiah);
            }
            return null;
        }
    }

    public class InteractionWorker_AskMessiah : InteractionWorker
    {
        public override float RandomSelectionWeight(Pawn initiator, Pawn recipient) => 0f; // only started by the seek job

        public override void Interacted(Pawn initiator, Pawn recipient, List<RulePackDef> extraSentencePacks, out string letterText, out string letterLabel, out LetterDef letterDef, out LookTargets lookTargets)
        {
            letterText = null; letterLabel = null; letterDef = null; lookTargets = null;
            float baseChance = InteractionWorker_RomanceAttempt.SuccessChance(initiator, recipient);
            bool mismatch = baseChance <= 0f;                     // orientation (or other hard block): no chance at all
            bool ok = !mismatch && (VT.Has(recipient, VT.BoundlessAppetite) || Rand.Value < Desire.AcceptChance(initiator, recipient, baseChance));
            Desire.outcome[initiator.thingIDNumber] = ok;
            if (ok) { extraSentencePacks.Add(RulePackDefOf.Sentence_RomanceAttemptAccepted); return; }

            // The asker: turned away (softened; almost nothing when there was never a chance)
            var t = (Thought_MemorySocial)ThoughtMaker.MakeThought(FDefOf.VM_TurnedAwayByMessiah);
            t.opinionOffset = mismatch ? -1f : MessiahMod.S.tRejectedOpinion;
            initiator.needs?.mood?.thoughts?.memories?.TryGainMemory(t, recipient);
            // The Messiah never loses opinion or mood for turning someone away.
            extraSentencePacks.Add(RulePackDefOf.Sentence_RomanceAttemptRejected);
            var n = DevotionUtil.NeedOf(initiator); if (n != null) n.CurLevel -= mismatch ? 1f : MessiahMod.S.dLossRejected;
        }
    }

    public class JobDriver_SeekMessiah : JobDriver
    {
        Pawn Messiah => (Pawn)job.GetTarget(TargetIndex.A).Thing;
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => Messiah.Downed || !Messiah.Awake());
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            var ask = ToilMaker.MakeToil("AskMessiah");
            ask.defaultCompleteMode = ToilCompleteMode.Delay;
            ask.defaultDuration = 600;
            ask.tickAction = () =>
            {
                if (pawn.IsHashIntervalTick(30) && pawn.interactions.TryInteractWith(Messiah, DesireDefOf.VM_AskMessiahForLovin))
                {
                    bool ok = Desire.outcome.TryGetValue(pawn.thingIDNumber, out bool r) && r;
                    Desire.outcome.Remove(pawn.thingIDNumber);
                    var next = Desire.FollowUp(pawn, Messiah, ok);
                    if (next != null) pawn.jobs.jobQueue.EnqueueFirst(next);
                    ReadyForNextToil();
                }
            };
            yield return ask;
        }
    }

    [StaticConstructorOnStartup]
    public static class QuickieGuard
    {
        static QuickieGuard()
        {
            var start = AccessTools.Method("rjw.JobDriver_SexBaseInitiator:Start");
            if (start != null) new Harmony("Volomon.MessiahGene.QuickieGuard").Patch(start, prefix: new HarmonyMethod(typeof(QuickieGuard), nameof(Prefix)));
        }

        public static bool Prefix(JobDriver __instance)
        {
            try
            {
                var p = __instance.pawn;
                if (p == null || !Desire.ourQuickies.TryGetValue(p.thingIDNumber, out int t)) return true;
                Desire.ourQuickies.Remove(p.thingIDNumber);
                if (Find.TickManager.TicksGame - t > 20000) return true;
                var partner = Traverse.Create(__instance).Property("Partner").GetValue<Pawn>();
                if (partner != null && partner.Spawned && p.Spawned && partner.Map == p.Map && partner.Position.DistanceTo(p.Position) <= 1.9f) return true;
                // not together: cancel instead of long-distance sex
                if (partner?.jobs?.curDriver != null && partner.CurJob?.def?.defName == "GettingQuickie") partner.jobs.EndCurrentJob(JobCondition.Incompletable);
                p.jobs.EndCurrentJob(JobCondition.Incompletable);
                return false;
            }
            catch { return true; }
        }
    }

}
