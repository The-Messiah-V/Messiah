using RimWorld;
using Verse;

namespace MessiahGene
{
    // Learning helper lessons (top right of the screen) for the Messiah's big features.
    // Each one is offered when it becomes relevant; the game shows it until the player has read it.
    public class GodheadNotice : GameComponent
    {
        public GodheadNotice(Game game) { }

        static ConceptDef C(string n) => DefDatabase<ConceptDef>.GetNamedSilentFail(n);
        static void Teach(string n) { var c = C(n); if (c != null && !PlayerKnowledgeDatabase.IsComplete(c)) LessonAutoActivator.TeachOpportunity(c, OpportunityType.Important); }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 600 != 0) return;
            try
            {
                var m = DevotionUtil.Living;
                if (m == null) return;
                Teach("VM_Learn_Messiah");
                if (ModsConfig.IdeologyActive && m.Ideo != null) Teach("VM_Learn_Devotion");
                if (Godhead.Enabled)
                {
                    Teach("VM_Learn_Godhead");
                    if (Godhead.IsGod(m)) { Teach("VM_Learn_Grace"); Teach("VM_Learn_HolyWar"); }
                }
            }
            catch { }
        }
    }
}
