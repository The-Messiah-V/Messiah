using RimWorld;
using Verse;

namespace MessiahGene
{
    // Once per colony or save: tells the player that Godhead needs the Aspara mod.
    public class GodheadNotice : GameComponent
    {
        bool shown;
        int wait = -1;

        public GodheadNotice(Game game) { }

        public override void ExposeData() { Scribe_Values.Look(ref shown, "asparaNoticeShown", false); }
        public override void StartedNewGame() { wait = 300; }
        public override void LoadedGame() { wait = 300; }

        public override void GameComponentTick()
        {
            if (shown || wait < 0) return;
            if (--wait > 0) return;
            wait = -1;
            if (MessiahMod.S == null || !MessiahMod.S.godheadEnabled || !ModsConfig.RoyaltyActive) return;
            shown = true;
            bool aspara = ModsConfig.IsActive("Volomon.Aspara");
            string text = aspara
                ? "Your Messiah can become a god.\n\nOnce your followers reach 500 devotion together and at least 3 adult Aspara live in your colony, the path to Godhead opens. Then hold the Apotheosis rite with the Chalice in hand.\n\nThe Aspara mod is installed, so Godhead is open to you."
                : "Your Messiah can become a god, but Godhead needs the Aspara mod.\n\nThe path to Godhead only opens once your followers reach 500 devotion together and at least 3 adult Aspara live in your colony. The Aspara mod is not installed, so Godhead can't be reached in this game.\n\nGet Aspara by The_Messiah on LoversLab to use it, or turn Godhead off in Messiah's mod settings.";
            Find.LetterStack.ReceiveLetter("Messiah: Godhead needs Aspara", text, aspara ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent);
        }
    }
}
