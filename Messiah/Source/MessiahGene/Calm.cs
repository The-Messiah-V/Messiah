using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // Right click a pawn in a mental break with the Messiah selected: "Calm [name]".
    // Once per in-game day for each pawn. This is the Messiah's own job and menu entry, so it sits beside
    // any other mod's calm or counsel options instead of replacing them.
    public class FloatMenuOptionProvider_MessiahCalm : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Pawn target, FloatMenuContext context)
        {
            var m = context.FirstSelectedPawn;
            if (m == null || target == null || target == m || !target.InMentalState || !target.RaceProps.Humanlike) return null;
            if (CalmUtil.IsCatfight(target)) return null;                               // the Messiah stays out of catfights
            if (!MessiahUtil.IsMessiah(m) || m != DevotionUtil.Living) return null;
            string label = "Talk " + target.LabelShort + " down";
            int left = CalmUtil.TicksUntilReady(target);
            if (left > 0) return new FloatMenuOption(label + " (tried today, ready in " + left.ToStringTicksToPeriod() + ")", null);
            if (!m.CanReach(target, PathEndMode.Touch, Danger.Deadly)) return new FloatMenuOption(label + " (can't reach)", null);
            float chance = CalmUtil.Chance(m, target);
            return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label + " (" + chance.ToStringPercent() + " chance)", () =>
            {
                var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("VM_MessiahCalm"), target);
                m.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }, MenuOptionPriority.High, null, target), m, target);
        }
    }

    public static class CalmUtil
    {
        public static float Chance(Pawn m, Pawn target)
        {
            bool spouse = target != null && m.relations != null && m.relations.DirectRelationExists(PawnRelationDefOf.Spouse, target);
            float c = spouse ? MessiahMod.S.spouseCalmChance : MessiahMod.S.breakChance;
            return UnityEngine.Mathf.Clamp01(c * (VT.Has(m, VT.MiracleWorker) ? 1.5f : 1f));
        }

        // A catfight: two of the Messiah's spouses in a social fight with each other. The Messiah stays out of those.
        public static bool IsCatfight(Pawn p) => p?.MentalState is MentalState_SocialFighting sf && HaremUtil.CoWives(p, sf.otherPawn);

        public static int TicksUntilReady(Pawn p)
        {
            var g = TraitGame.Inst; if (g == null) return 0;
            int last = g.LastCalm(p); if (last < 0) return 0;
            return UnityEngine.Mathf.Max(0, last + 60000 - Find.TickManager.TicksGame);
        }

        public static void Try(Pawn m, Pawn target)
        {
            if (target == null || !target.InMentalState || IsCatfight(target) || TicksUntilReady(target) > 0) return;
            TraitGame.Inst?.SetCalm(target);
            string state = target.MentalStateDef?.label ?? "mental break";
            if (Rand.Chance(Chance(m, target)))
            {
                target.MentalState.RecoverFromState();
                if (!target.InMentalState)
                {
                    Messages.Message(m.LabelShort + " talked " + target.LabelShort + " down from " + state + ".", target, MessageTypeDefOf.PositiveEvent);
                    DevotionUtil.Gain(target, MessiahMod.S.dGainCalm, m, GainSource.Calm);
                    return;
                }
            }
            Messages.Message(m.LabelShort + " could not reach " + target.LabelShort + " this time. Try again tomorrow.", target, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class JobDriver_MessiahCalm : JobDriver
    {
        Pawn Target => (Pawn)job.GetTarget(TargetIndex.A).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !Target.InMentalState);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            var talk = ToilMaker.MakeToil("MessiahCalm");
            talk.defaultCompleteMode = ToilCompleteMode.Delay;
            talk.defaultDuration = 120;
            talk.initAction = () => pawn.rotationTracker.FaceTarget(Target);
            talk.tickAction = () => pawn.rotationTracker.FaceTarget(Target);
            talk.WithProgressBarToilDelay(TargetIndex.A);
            yield return talk;
            yield return Toils_General.Do(() => CalmUtil.Try(pawn, Target));
        }
    }
}
