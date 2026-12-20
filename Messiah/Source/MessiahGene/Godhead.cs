using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    public enum GodType { None = 0, Compassion = 1, Guardian = 2, Awakened = 3, Machine = 4, Tantric = 5 }

    // ---------------- Saved state ----------------
    public class GodheadGame : GameComponent
    {
        public static GodheadGame Inst;
        public bool pathOpen;
        public GodType god = GodType.None;
        public int stage;
        public int lastStageCheck = -1;
        public float grace = -1f;             // Grace (Charge for the Machine God): what he spends on his powers
        public float faith;                   // highest combined devotion reached: sets the stage
        public int belowSince = -1;           // tick devotion fell below what his stage needs
        public List<float> scores = new List<float> { 0f, 0f, 0f, 0f, 0f, 0f };
        public Dictionary<string, int> counts = new Dictionary<string, int>();
        public List<int> brokenVows = new List<int>();
        public List<int> dharmaUsed = new List<int>();
        public List<int> remakeUsed = new List<int>();
        public List<int> loversSeen = new List<int>();
        public int lastLovinTick = -1;
        public int grantedUpTo;               // highest stage whose one-time gains were given
        public int visionsUntil = -1;
        public List<Pawn> takenMechs = new List<Pawn>();
        public List<Faction> takenFactions = new List<Faction>();
        public List<int> takenUntil = new List<int>();
        public HolyWarState war;
        public List<int> warIdeos = new List<int>();
        public List<Faction> warQueue = new List<Faction>();
        public Dictionary<int, bool> wasHostile = new Dictionary<int, bool>();
        public Dictionary<int, int> warGoodwill = new Dictionary<int, int>();
        List<int> wgK; List<int> wgV;
        public Dictionary<int, int> truceUntil = new Dictionary<int, int>();
        public List<int> convertedFactions = new List<int>();
        List<int> whK; List<bool> whV; List<int> tuK; List<int> tuV;
        List<string> ckeys; List<int> cvals;

        public GodheadGame(Game g) { Inst = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref pathOpen, "pathOpen");
            Scribe_Values.Look(ref god, "god", GodType.None);
            Scribe_Values.Look(ref stage, "stage");
            Scribe_Values.Look(ref lastStageCheck, "lastStageCheck", -1);
            Scribe_Values.Look(ref lastLovinTick, "lastLovinTick", -1);
            Scribe_Values.Look(ref grantedUpTo, "grantedUpTo");
            Scribe_Collections.Look(ref scores, "scores", LookMode.Value);
            Scribe_Collections.Look(ref counts, "counts", LookMode.Value, LookMode.Value, ref ckeys, ref cvals);
            Scribe_Collections.Look(ref brokenVows, "brokenVows", LookMode.Value);
            Scribe_Collections.Look(ref dharmaUsed, "dharmaUsed", LookMode.Value);
            Scribe_Collections.Look(ref remakeUsed, "remakeUsed", LookMode.Value);
            Scribe_Collections.Look(ref loversSeen, "loversSeen", LookMode.Value);
            Scribe_Values.Look(ref visionsUntil, "visionsUntil", -1);
            Scribe_Collections.Look(ref takenMechs, "takenMechs", LookMode.Reference);
            Scribe_Collections.Look(ref takenFactions, "takenFactions", LookMode.Reference);
            Scribe_Collections.Look(ref takenUntil, "takenUntil", LookMode.Value);
            Scribe_Deep.Look(ref war, "holyWar");
            Scribe_Collections.Look(ref warIdeos, "warIdeos", LookMode.Value);
            Scribe_Collections.Look(ref warQueue, "warQueue", LookMode.Reference);
            Scribe_Collections.Look(ref wasHostile, "wasHostile", LookMode.Value, LookMode.Value, ref whK, ref whV);
            Scribe_Values.Look(ref grace, "grace", -1f);
            Scribe_Values.Look(ref faith, "faith");
            Scribe_Values.Look(ref belowSince, "belowSince", -1);
            Scribe_Collections.Look(ref warGoodwill, "warGoodwill", LookMode.Value, LookMode.Value, ref wgK, ref wgV);
            Scribe_Collections.Look(ref truceUntil, "truceUntil", LookMode.Value, LookMode.Value, ref tuK, ref tuV);
            Scribe_Collections.Look(ref convertedFactions, "convertedFactions", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (scores == null || scores.Count < 6) scores = new List<float> { 0f, 0f, 0f, 0f, 0f, 0f };
                if (stage >= 1 && faith < Godhead.Thresholds[Mathf.Clamp(stage - 1, 0, 9)]) faith = Godhead.Thresholds[Mathf.Clamp(stage - 1, 0, 9)]; // older saves had no Faith
                if (counts == null) counts = new Dictionary<string, int>();
                if (brokenVows == null) brokenVows = new List<int>();
                if (dharmaUsed == null) dharmaUsed = new List<int>();
                if (remakeUsed == null) remakeUsed = new List<int>();
                if (loversSeen == null) loversSeen = new List<int>();
                if (warIdeos == null) warIdeos = new List<int>();
                if (warQueue == null) warQueue = new List<Faction>(); warQueue.RemoveAll(f => f == null);
                if (wasHostile == null) wasHostile = new Dictionary<int, bool>();
                if (warGoodwill == null) warGoodwill = new Dictionary<int, int>();
                if (truceUntil == null) truceUntil = new Dictionary<int, int>();
                if (convertedFactions == null) convertedFactions = new List<int>();
                if (war != null && war.enemy == null) war = null;
                if (takenMechs == null || takenFactions == null || takenUntil == null || takenMechs.Count != takenUntil.Count || takenFactions.Count != takenUntil.Count)
                { takenMechs = new List<Pawn>(); takenFactions = new List<Faction>(); takenUntil = new List<int>(); }
            }
            Inst = this;
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 250 == 0 && takenMechs.Count > 0) GodMechs.Tick(now);
            if (now % 250 == 0 && Godhead.Enabled && god != GodType.None) { try { GodPassives.Tick(now); } catch (Exception e) { Log.ErrorOnce("[Messiah] godhead passives: " + e, 7741021); } }
            if (now % 60000 == 1250 && Godhead.Enabled && god != GodType.None) { try { GodPassives.Daily(); } catch (Exception e) { Log.ErrorOnce("[Messiah] godhead daily: " + e, 7741022); } }
            if (now % 2500 != 0 || !Godhead.Enabled) return;
            Godhead.HourTick(now);
        }
    }

    // ---------------- Core logic ----------------
    public static class Godhead
    {
        public static readonly int[] Thresholds = { 400, 510, 620, 730, 840, 960, 1070, 1180, 1290, 1400 };
        const int Day = 60000;
        static GodheadGame G => GodheadGame.Inst;

        public static bool Enabled => MessiahMod.S != null && MessiahMod.S.godheadEnabled && ModsConfig.RoyaltyActive && G != null;

        public static bool Available(GodType t) => t != GodType.Machine || ModsConfig.BiotechActive;

        public static IEnumerable<Pawn> Followers()
        {
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep)
                if (p.needs?.TryGetNeed(DDefOf.VM_Devotion) != null) yield return p;
        }

        public static float Combined() => Followers().Sum(p => p.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel);

        public static int ZealotCount() => Followers().Count(p => DevotionUtil.NeedOf(p)?.Tier >= 4);

        public static int AsparaCount() =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep.Count(p => p.def.defName == "Aspara" && p.ageTracker.Adult);

        // Takes devotion evenly from followers. Returns false (and takes nothing) when there is not enough.
        public static bool Spend(float amount)
        {
            var list = Followers().ToList();
            float total = list.Sum(p => p.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel);
            if (total < amount || amount <= 0f) return amount <= 0f;
            foreach (Pawn p in list)
            {
                var n = p.needs.TryGetNeed(DDefOf.VM_Devotion);
                n.CurLevel = Mathf.Max(0f, n.CurLevel - amount * (n.CurLevel / total));
            }
            return true;
        }

        public static int StageFor(float devotion)
        {
            int s = 1;
            for (int i = 0; i < Thresholds.Length; i++) if (devotion >= Thresholds[i]) s = i + 1;
            return s;
        }

        public static Pawn Messiah => DevotionUtil.Living;
        public static bool IsGod(Pawn p) => G != null && G.god != GodType.None && p != null && p == Messiah;

        // ---- deeds, milestones, vows ----
        public static void Count(string key, int n = 1)
        {
            if (Enabled && G.god == GodType.Compassion) CompassionGod.OnDeed(key, n);
            if (!Enabled || G.god != GodType.None) return;
            G.counts.TryGetValue(key, out int v); G.counts[key] = v + n;
        }
        public static int Get(string key) { if (G == null) return 0; G.counts.TryGetValue(key, out int v); return v; }
        public static void Score(GodType t, float amt) { if (Enabled && G.god == GodType.None) G.scores[(int)t] += amt; }
        public static void BreakVow(GodType t)
        {
            if (!Enabled || G.god != GodType.None || G.brokenVows.Contains((int)t)) return;
            G.brokenVows.Add((int)t);
        }

        public static bool MachineBlockedByBelief()
        {
            var ideo = Messiah?.Ideo; if (ideo == null) return false;
            var trans = DefDatabase<MemeDef>.GetNamedSilentFail("Transhumanist");
            if (trans?.exclusionTags != null && ideo.memes.Any(m => m != trans && m.exclusionTags != null && m.exclusionTags.Intersect(trans.exclusionTags).Any())) return true;
            // Any body-modification precept that is not the approving one rejects the machine, including ones added by other mods.
            return ideo.PreceptsListForReading.Any(p => p.def.issue != null && p.def.issue.defName == "BodyModification" && !p.def.defName.Contains("Approved"));
        }

        public static bool Milestones(GodType t, out string hint)
        {
            Pawn m = Messiah; hint = null;
            switch (t)
            {
                case GodType.Compassion:
                    hint = MessiahUtil.His(m).CapitalizeFirst() + " compassion is not yet proven.";
                    return Get("beggarsFed") >= 3 && Get("joinersAccepted") >= 3 && Get("prisonersReleased") >= 5 && Get("outsidersTended") >= 12;
                case GodType.Guardian:
                    hint = MessiahUtil.He(m).CapitalizeFirst() + " has not yet proven " + MessiahUtil.Himself(m) + " a protector.";
                    return Get("raidsNoDeaths") >= 10 && Get("basesDestroyed") >= 2 && (Get("colonistsRescued") >= 3 || Get("raidersKilled") >= 100);
                case GodType.Awakened:
                    hint = MessiahUtil.His(m).CapitalizeFirst() + " mind has not yet awakened.";
                    return Get("meditateHours") >= 200 && Get("researchDone") >= 40 && (m?.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) >= 15;
                case GodType.Machine:
                    hint = "The machine has not yet claimed " + MessiahUtil.Him(m) + ".";
                    return Get("partsInstalled") >= 5 && MechsControlled() >= 2 && m != null && MechanitorUtility.IsMechanitor(m);
                case GodType.Tantric:
                    hint = MessiahUtil.His(m).CapitalizeFirst() + " union with the faithful is not yet complete.";
                    return G.loversSeen.Count >= 10 && Get("childrenBorn") >= 5 && Get("gospelConverts") >= 5;
            }
            return false;
        }

        public static int MechsControlled()
        {
            Pawn m = Messiah;
            if (m?.mechanitor == null) return 0;
            return m.mechanitor.ControlledPawns?.Count ?? 0;
        }

        public static bool Qualifies(GodType t, out string reason)
        {
            reason = null;
            if (!Available(t)) { reason = "Needs Biotech."; return false; }
            if (G.brokenVows.Contains((int)t)) { reason = MessiahUtil.His(Messiah).CapitalizeFirst() + " vow on this path is broken."; return false; }
            if (t == GodType.Machine && MachineBlockedByBelief()) { reason = MessiahUtil.His(Messiah).CapitalizeFirst() + " faith rejects the machine."; return false; }
            if (!Milestones(t, out string hint)) { reason = hint; return false; }
            return true;
        }

        static readonly string[] Leanings = { null, "Charity", null, null, "Transhumanist", null };
        static bool Has(string n, params string[] words) { foreach (var w in words) if (n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        public static float Leaning(GodType t)
        {
            float s = G.scores[(int)t];
            var ideo = Messiah?.Ideo;
            if (ideo != null)
            {
                bool lean = false;
                foreach (var meme in ideo.memes)
                {
                    string n = meme.defName;
                    // Vanilla memes plus the matching ones from popular ideology mods, by name.
                    if (t == GodType.Compassion && Has(n, "Charit", "Compassion", "Pacifis", "Guilty", "Healer", "Altruis")) lean = true;
                    if (t == GodType.Guardian && (n == "Supremacist" || n == "Raider" || Has(n, "Crusad", "Militar", "Warrior", "Knight", "Templar", "Inquisit", "Honor", "Honour", "Imperial"))) lean = true;
                    if (t == GodType.Machine && (n == "Transhumanist" || Has(n, "Mechanoid", "Technocra", "Machine", "Cyber", "Android", "Gestalt", "Singularit"))) lean = true;
                    if (t == GodType.Awakened && Has(n, "Mystic", "Monast", "Enlighten", "Ascetic", "Psychic", "Psyker")) lean = true;
                    if (t == GodType.Tantric && Has(n, "Hedonis", "Lust", "Fertil", "FreeLove")) lean = true;
                }
                if (t == GodType.Awakened && ideo.PreceptsListForReading.Any(p => p.def.defName.Contains("Ascetic") || p.def.defName.Contains("Meditation"))) lean = true;
                if (t == GodType.Tantric && ideo.PreceptsListForReading.Any(p => p.def.defName.Contains("Lovin") || p.def.defName.Contains("Promiscu") || p.def.defName.Contains("Sex"))) lean = true;
                if (lean) s *= 1.25f;
            }
            return s;
        }

        // ---- hourly ----
        public static void HourTick(int now)
        {
            if (!G.pathOpen && ZealotCount() >= 3 && Combined() >= 500f)
            {
                G.pathOpen = true;
                Find.LetterStack.ReceiveLetter("The path to godhood", "The faithful have gathered, and three of them burn as Zealots. The path to godhood is open to the Messiah.\n\nWith the Chalice in hand, " + MessiahUtil.He(Messiah) + " may hold the Apotheosis rite.", LetterDefOf.PositiveEvent, Messiah);
            }
            Pawn m = Messiah;
            if (m != null && G.god == GodType.None)
            {
                if (m.CurJobDef == JobDefOf.Meditate) Count("meditateHours");
            }
            if (G.god == GodType.None || m == null) return;
            EnsureHediffs(m);
            try { HolyWar.Tick(now); } catch (Exception e) { Log.ErrorOnce("[Messiah] holy war: " + e, 7741023); }
            FaithHour(now);
            GraceHour();
            if (G.lastStageCheck < 0 || now - G.lastStageCheck >= 5 * Day)
            {
                G.lastStageCheck = now;
                int target = StageFor(G.faith);
                if (target > G.stage) G.stage++;
                else if (target < G.stage) G.stage--;
                G.stage = Mathf.Clamp(G.stage, 1, 10);
                ApplyStage(m);
            }
        }

        public static HediffDef GodHediff(GodType t) => DefDatabase<HediffDef>.GetNamedSilentFail("VM_God_" + t);

        public static void EnsureHediffs(Pawn m)
        {
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail("VM_Godhood");
            if (hd != null && !m.health.hediffSet.HasHediff(hd)) m.health.AddHediff(hd);
            var gh = GodHediff(G.god);
            if (gh == null) return;
            Hediff h = m.health.hediffSet.GetFirstHediffOfDef(gh);
            if (h == null) { h = m.health.AddHediff(gh); }
            h.Severity = G.stage;
        }

        // The godhead ends: its powers, markings and stage are gone. The path stays open, so he can ascend again later.
        public static void Fall(Pawn m, string why)
        {
            if (m == null || G.god == GodType.None) return;
            string was = Label(G.god); bool machine = G.god == GodType.Machine;
            G.god = GodType.None; G.stage = 0; G.grantedUpTo = 0; G.war = null; G.warQueue.Clear();
            foreach (var h in m.health.hediffSet.hediffs.Where(h => h.def.defName.StartsWith("VM_God_") || h.def.defName.StartsWith("VM_GodEye_") || (h.def.defName.StartsWith("VM_") && h.def.defName.Contains("Skin"))).ToList()) m.health.RemoveHediff(h);
            if (m.abilities != null) foreach (var a in m.abilities.abilities.Where(a => a.def.defName.StartsWith("VM_Ab_")).ToList()) m.abilities.RemoveAbility(a.def);
            if (machine) MachineRevert(m);
            var mind = DefDatabase<TraitDef>.GetNamedSilentFail("VM_MachineMind"); var mt = mind == null ? null : m.story?.traits?.GetTrait(mind);
            if (mt != null) m.story.traits.RemoveTrait(mt);
            m.Drawer?.renderer?.SetAllGraphicsDirty();
            Find.LetterStack.ReceiveLetter("The godhead has fallen", m.LabelShort + " is no longer the " + was + ". " + why + (machine ? "\n\nThe machine in " + MessiahUtil.Him(m) + " has failed. Every machine part is gone and " + MessiahUtil.His(m) + " body is flesh again." : "\n\nThe godhead's powers and markings are gone. What was already given (implants, skills, traits) stays.") + " The path is still open: with the Chalice back, " + m.LabelShort + " can ascend again.", LetterDefOf.NegativeEvent, m);
        }

        // The Machine God falls back into flesh: every bionic, archotech and machine implant comes out and natural parts grow back.
        static readonly string[] MachineHediffs = { "MechlinkImplant", "ArchotechEye", "BionicEar", "BionicJaw", "BionicTongue", "ArchotechArm", "RemoteShielderImplant", "ArchotechLeg", "BionicSpine",
            "BionicHeart", "DetoxifierLung", "DetoxifierKidney", "RemoteRepairerImplant", "NuclearStomach", "ArmorskinGland", "Neurocalculator", "LearningAssistant", "ControlSublinkImplant",
            "CircadianHalfCycler", "StoneskinGland", "VacskinGland", "VM_ArchotechCore" };
        public static int MachineRevert(Pawn m)
        {
            int n = 0;
            foreach (var h in m.health.hediffSet.hediffs.Where(h => MachineHediffs.Contains(h.def.defName) || (h.def.defName.StartsWith("VM_") && (h.def.defName.Contains("Archochip") || h.def.defName.Contains("Core") || h.def.defName.Contains("Frame")))).ToList())
            {
                var part = h.Part; m.health.RemoveHediff(h); n++;
                if (part != null && h.def.addedPartProps != null) m.health.RestorePart(part);
            }
            // RJW parts: bionic and archotech go back to natural, keeping their size
            foreach (var h in m.health.hediffSet.hediffs.Where(h => h.Part != null && (h.def.defName.StartsWith("Bionic") || h.def.defName.StartsWith("Archotech"))
                && (h.def.defName.EndsWith("Penis") || h.def.defName.EndsWith("Vagina") || h.def.defName.EndsWith("Anus") || h.def.defName.EndsWith("Breasts"))).ToList())
            {
                string nat = h.def.defName.Replace("Archotech", "").Replace("Bionic", "");
                var hd = DefDatabase<HediffDef>.GetNamedSilentFail(nat); if (hd == null) continue;
                var part = h.Part; float sev = h.Severity; m.health.RemoveHediff(h);
                var nh = HediffMaker.MakeHediff(hd, m, part); nh.Severity = sev; m.health.AddHediff(nh, part); n++;
            }
            return n;
        }

        // ---------------- Faith, Grace and Charge ----------------
        // Faith: the most combined devotion his followers have ever held. It sets his stage, so spending power never costs a stage.
        // If devotion stays below what his stage needs for a season, Faith falls back one stage.
        public const int FaithDecayDays = 15;
        public static void FaithHour(int now)
        {
            float cur = Combined();
            if (cur > G.faith) G.faith = cur;
            int need = G.stage >= 1 ? Thresholds[Mathf.Clamp(G.stage - 1, 0, 9)] : 0;
            if (G.stage > 1 && cur < need)
            {
                if (G.belowSince < 0) G.belowSince = now;
                else if (now - G.belowSince >= FaithDecayDays * Day)
                {
                    G.faith = Mathf.Min(G.faith, Thresholds[G.stage - 2]);
                    G.belowSince = now;
                    Messages.Message("The faithful have drifted. " + Messiah?.LabelShort + "'s godhead is weakening.", Messiah, MessageTypeDefOf.NegativeEvent, false);
                }
            }
            else G.belowSince = -1;
        }
        // Lowers Faith (used by acts of the whole faith, like declaring war). Never below what followers hold now.
        public static void LowerFaith(float amount) { G.faith = Mathf.Max(Combined(), G.faith - amount); }

        // Grace grows with the stage: a bigger bar and a faster refill. A devoted flock refills it fully, a neglected one at half speed.
        static readonly float[] GraceCap = { 30, 40, 45, 55, 60, 75, 80, 100, 110, 130 };
        static readonly float[] GraceDay = { 10, 12, 14, 16, 18, 20, 22, 24, 26, 28 };
        public static float Cap => G == null || G.stage < 1 ? 30f : GraceCap[Mathf.Clamp(G.stage, 1, 10) - 1];
        public static float RefillPerDay
        {
            get
            {
                if (G == null || G.stage < 1) return 0f;
                int n = Followers().Count(); if (n == 0) return 0f;
                float avg = Combined() / (n * 100f);
                return GraceDay[Mathf.Clamp(G.stage, 1, 10) - 1] * (0.5f + 0.5f * Mathf.Clamp01(avg));
            }
        }
        public static float Grace { get { if (G == null) return 0f; if (G.grace < 0f) G.grace = Cap; return Mathf.Min(G.grace, Cap); } }
        public static string PowerName => G != null && G.god == GodType.Machine ? "Charge" : "Grace";
        public static void GraceHour() { G.grace = Mathf.Min(Cap, Grace + RefillPerDay / 24f); }
        public static bool SpendGrace(float amount) { if (amount <= 0f) return true; if (Grace < amount) return false; G.grace = Grace - amount; return true; }
        public static void FillGrace() { G.grace = Cap; }

        public static void Ascend(Pawn m, GodType t) => Ascend(m, t, true);
        public static void Ascend(Pawn m, GodType t, bool anim)
        {
            G.god = t; G.stage = 1; G.lastStageCheck = Find.TickManager.TicksGame;
            G.faith = Mathf.Max(G.faith, Combined()); G.belowSince = -1;
            int target = StageFor(G.faith);
            G.stage = Mathf.Clamp(target, 1, 10);
            G.grace = Cap;
            ApplyStage(m);
            if (t == GodType.Machine) GodPassives.AddTranshumanistMeme(m);
            GodTraits.OnAscend(m, t);
            if (anim) GodAnim.Play(m, "Apotheosis" + t);
            Find.LetterStack.ReceiveLetter("Apotheosis", m.LabelShort + " has ascended as the " + Label(t) + ".", LetterDefOf.PositiveEvent, m);
        }

        public static void ApplyStage(Pawn m)
        {
            EnsureHediffs(m);
            for (int s = G.grantedUpTo + 1; s <= G.stage; s++) GodGains.Grant(m, G.god, s);
            if (G.stage > G.grantedUpTo) G.grantedUpTo = G.stage;
        }

        public static string Label(GodType t)
        {
            switch (t)
            {
                case GodType.Compassion: return "Compassionate One";
                case GodType.Guardian: return "Guardian of Heaven";
                case GodType.Awakened: return "Awakened One";
                case GodType.Machine: return "Machine God";
                case GodType.Tantric: return "Tantric God";
            }
            return "";
        }

        public static GodType Leaning()
        {
            GodType best = GodType.None; float bs = -1f;
            foreach (GodType t in Enum.GetValues(typeof(GodType)))
            {
                if (t == GodType.None || !Qualifies(t, out _)) continue;
                float s = Leaning(t); if (s > bs) { bs = s; best = t; }
            }
            return best;
        }

        // Called by the Aspara mod when it rolls whether the Messiah's child is an Aspara.
        public static float AsparaChance(Pawn father, float baseChance)
        {
            if (!Enabled || G.god != GodType.Tantric || father == null || father != Messiah) return baseChance;
            float c = G.stage >= 10 ? 0.40f : G.stage >= 8 ? 0.35f : G.stage >= 5 ? 0.30f : baseChance;
            var bd = DefDatabase<HediffDef>.GetNamedSilentFail("VM_BlessedConception");
            var bc = bd == null ? null : father.health.hediffSet.GetFirstHediffOfDef(bd);
            if (bc != null) { c = Mathf.Min(1f, c * 2f); father.health.RemoveHediff(bc); }
            return c;
        }

        public static bool ChaliceNear(Pawn m) =>
            m.Map != null && m.Map.listerThings.ThingsOfDef(DDefOf.VM_Chalice).Any();
    }

    // ---------------- One-time gains per stage ----------------
    public static class GodGains
    {
        static readonly Dictionary<GodType, string[]> Abilities = new Dictionary<GodType, string[]>
        {
            { GodType.Compassion, new[] { "Mend", "Calm", "ThousandArms", "Plenty", "Raise" } },
            { GodType.Guardian, new[] { "Smite", "Terror", "Bulwark", "Kneel", "Wrath" } },
            { GodType.Awakened, new[] { "Insight", "Stillness", "Visions", "Dharma", "Enlightenment" } },
            { GodType.Machine, new[] { "Overload", "Command", "Remake", "Chassis", "Singularity" } },
            { GodType.Tantric, new[] { "Embrace", "Charm", "Blessed", "Union", "Bliss" } },
        };

        public static void Grant(Pawn m, GodType t, int s)
        {
            if (s % 2 == 0 && Abilities.TryGetValue(t, out var ab))
            {
                var a = DefDatabase<AbilityDef>.GetNamedSilentFail("VM_Ab_" + ab[s / 2 - 1]);
                if (a != null && m.abilities != null && m.abilities.GetAbility(a) == null) m.abilities.GainAbility(a);
            }
            try
            {
                switch (t)
                {
                    case GodType.Compassion:
                        if (s == 1) Implant(m, "HealingEnhancer");
                        if (s == 3) Implant(m, "Immunoenhancer");
                        if (s == 5) Implant(m, "Coagulator");
                        Psy(m, s, new Dictionary<int, (int lvl, string[] casts)> { { 2, (1, new[] { "Painblock" }) }, { 4, (2, new[] { "WordOfSerenity" }) }, { 6, (3, new[] { "WordOfJoy" }) }, { 8, (4, new string[0]) }, { 10, (6, new[] { "WordOfInspiration" }) } });
                        break;
                    case GodType.Guardian:
                        Psy(m, s, new Dictionary<int, (int, string[])> { { 2, (1, new[] { "Stun" }) }, { 4, (2, new[] { "Wallraise" }) }, { 6, (3, new[] { "Berserk" }) }, { 8, (4, new string[0]) }, { 10, (6, new[] { "Flashstorm" }) } });
                        break;
                    case GodType.Awakened:
                        if (s == 2) Implant(m, "PsychicSensitizer");
                        if (s == 2 || s == 5) RaiseSkill(m, SkillDefOf.Intellectual, s == 2 ? 15 : 20);
                        if (s == 5 || s == 10) GodTraits.AwakenedMilestone(m);
                        Psy(m, s, new Dictionary<int, (int, string[])> { { 1, (1, new[] { "Skip" }) }, { 4, (3, new[] { "Invisibility", "ChaosSkip" }) }, { 6, (4, new[] { "Farskip" }) }, { 8, (5, new[] { "MassChaosSkip" }) }, { 10, (6, new[] { "Neuroquake" }) } });
                        break;
                    case GodType.Machine:
                        if (s == 1) Implant(m, "MechlinkImplant");
                        if (s == 2) Implant(m, "ArchotechEye");
                        if (s == 3) { Implant(m, "BionicEar"); Implant(m, "BionicJaw"); Implant(m, "BionicTongue"); RjwParts(m, "Bionic"); }
                        if (s == 4) { Implant(m, "ArchotechArm"); Implant(m, "RemoteShielderImplant"); }
                        if (s == 5) { Implant(m, "ArchotechLeg"); Implant(m, "BionicSpine"); }
                        if (s == 6) { Implant(m, "BionicHeart"); Implant(m, "DetoxifierLung"); Implant(m, "DetoxifierKidney"); Implant(m, "RemoteRepairerImplant"); }
                        if (s == 7) { Implant(m, "NuclearStomach"); Implant(m, "ArmorskinGland"); }
                        if (s == 8) { Implant(m, "Neurocalculator"); Implant(m, "LearningAssistant"); Implant(m, "ControlSublinkImplant"); RjwParts(m, "Archotech"); }
                        if (s == 9) { Implant(m, "CircadianHalfCycler"); Implant(m, "StoneskinGland"); Implant(m, "VacskinGland"); }
                        if (s == 10) Implant(m, "VM_ArchotechCore", "Brain");
                        break;
                    case GodType.Tantric:
                        if (s == 1) Implant(m, "LoveEnhancer");
                        Psy(m, s, new Dictionary<int, (int, string[])> { { 2, (1, new[] { "Beckon" }) }, { 4, (2, new[] { "WordOfTrust" }) }, { 6, (3, new[] { "WordOfLove" }) }, { 8, (4, new[] { "VertigoPulse" }) }, { 10, (6, new[] { "WordOfInspiration" }) } });
                        if (s == 5 || s == 10) GrowPenis(m);
                        break;
                }
            }
            catch (Exception e) { Log.Warning("[Messiah] godhead gain failed at stage " + s + ": " + e.Message); }
        }

        static void Psy(Pawn m, int s, Dictionary<int, (int lvl, string[] casts)> table)
        {
            if (!ModsConfig.RoyaltyActive || !table.TryGetValue(s, out var e)) return;
            int cur = m.GetPsylinkLevel();
            if (e.lvl > cur) m.ChangePsylinkLevel(e.lvl - cur, false);
            foreach (var c in e.casts)
            {
                var a = DefDatabase<AbilityDef>.GetNamedSilentFail(c);
                if (a != null && m.abilities != null && m.abilities.GetAbility(a) == null) m.abilities.GainAbility(a);
            }
        }

        static void RaiseSkill(Pawn m, SkillDef sk, int lvl)
        {
            var r = m.skills?.GetSkill(sk); if (r == null) return;
            if (r.Level < lvl) r.Level = lvl;
            if (r.passion < Passion.Major) r.passion = Passion.Major;
        }

        // Installs a part or implant into the slots its own install recipe uses. Skips parts that already have it.
        public static void Implant(Pawn m, string hediffName, string fallbackPart = null)
        {
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail(hediffName);
            if (hd == null) return;
            var recipe = DefDatabase<RecipeDef>.AllDefs.FirstOrDefault(r => r.addsHediff == hd && r.appliedOnFixedBodyParts != null && r.appliedOnFixedBodyParts.Count > 0);
            var partDefs = recipe?.appliedOnFixedBodyParts?.ToList() ?? new List<BodyPartDef>();
            if (partDefs.Count == 0 && hd.defaultInstallPart != null) partDefs.Add(hd.defaultInstallPart);
            if (partDefs.Count == 0) { var bp = DefDatabase<BodyPartDef>.GetNamedSilentFail(fallbackPart ?? "Brain"); if (bp != null) partDefs.Add(bp); }
            if (partDefs.Count == 0) { if (!m.health.hediffSet.HasHediff(hd)) m.health.AddHediff(hd); return; }
            foreach (var pd in partDefs)
                foreach (var part in m.RaceProps.body.GetPartsWithDef(pd))
                {
                    if (m.health.hediffSet.hediffs.Any(h => h.def == hd && h.Part == part)) continue;
                    if (hd.addedPartProps != null) m.health.RestorePart(part, null, false);
                    m.health.AddHediff(HediffMaker.MakeHediff(hd, m, part), part);
                }
        }

        // One part only (Remake): the first matching slot that does not already have it.
        public static void ImplantOne(Pawn m, string hediffName)
        {
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail(hediffName); if (hd == null) return;
            var recipe = DefDatabase<RecipeDef>.AllDefs.FirstOrDefault(r => r.addsHediff == hd && r.appliedOnFixedBodyParts != null && r.appliedOnFixedBodyParts.Count > 0);
            if (recipe == null) return;
            foreach (var pd in recipe.appliedOnFixedBodyParts)
                foreach (var part in m.RaceProps.body.GetPartsWithDef(pd))
                {
                    if (m.health.hediffSet.hediffs.Any(h => h.def == hd && h.Part == part)) continue;
                    if (hd.addedPartProps != null) m.health.RestorePart(part, null, false);
                    m.health.AddHediff(HediffMaker.MakeHediff(hd, m, part), part);
                    return;
                }
        }

        static Hediff Penis(Pawn m) => m.health.hediffSet.hediffs.FirstOrDefault(h => h.Part != null && h.Part.def.defName == "Genitals" && h.def.defName.IndexOf("Penis", StringComparison.OrdinalIgnoreCase) >= 0);

        // Replaces the Messiah's RJW parts with bionic or archotech ones (RJW only; nothing happens without it).
        // Penis, vagina and anus for any Messiah; breasts too when the Messiah is female.
        // Penis and breasts keep their size; vagina and anus come out one step tighter.
        static void RjwParts(Pawn m, string tier)
        {
            Swap(m, "Penis", tier + "Penis", false);
            Swap(m, "Vagina", tier + "Vagina", true);
            Swap(m, "Anus", tier + "Anus", true);
            if (m.gender == Gender.Female) Swap(m, "Breasts", tier + "Breasts", false);
        }

        static void Swap(Pawn m, string kind, string defName, bool tighten)
        {
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail(defName); if (hd == null) return;
            var olds = m.health.hediffSet.hediffs.Where(h => h.Part != null && h.def != hd && h.def.defName.IndexOf(kind, StringComparison.OrdinalIgnoreCase) >= 0
                && (h.Part.def.defName == "Genitals" || h.Part.def.defName == "Anus" || h.Part.def.defName == "Chest")
                && !h.def.defName.StartsWith("VM_")).ToList();
            foreach (var old in olds)
            {
                var part = old.Part; float sev = old.Severity;
                if (tighten) sev = Mathf.Max(0.01f, sev - 0.2f);
                m.health.RemoveHediff(old);
                var h = HediffMaker.MakeHediff(hd, m, part); h.Severity = sev;
                m.health.AddHediff(h, part);
            }
        }

        // RJW stores size as severity; one size step is about 0.2.
        static void GrowPenis(Pawn m)
        {
            var p = Penis(m); if (p == null) return;
            p.Severity = Mathf.Min(p.def.maxSeverity > 0f ? p.def.maxSeverity : 1.01f, p.Severity + 0.2f);
        }
    }

    // ---------------- Patches ----------------
    [HarmonyPatch(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.BiologicalTicksPerTick), MethodType.Getter)]
    public static class Patch_GodNoAging
    {
        static readonly AccessTools.FieldRef<Pawn_AgeTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_AgeTracker, Pawn>("pawn");
        static void Postfix(Pawn_AgeTracker __instance, ref float __result)
        {
            if (Godhead.Enabled && Godhead.IsGod(fPawn(__instance))) __result = 0f;
        }
    }

    // Devotion bar and the rite button on the Messiah.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_GodGizmos
    {
        static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (var g in __result) yield return g;
            if (!Godhead.Enabled || __instance != Godhead.Messiah || !__instance.IsColonistPlayerControlled) yield break;
            var G = GodheadGame.Inst;
            if (G.god != GodType.None) yield return new Gizmo_Devotion();
            if (ChaliceUtil.Known)
            {
                var find = new Command_Action
                {
                    defaultLabel = "Find the Chalice",
                    defaultDesc = "Jump to where the Chalice of the Messiah is now." + (ChaliceUtil.Lost && ChaliceUtil.LostDaysLeft >= 0 ? "\n\nIt has been taken. " + ChaliceUtil.LostDaysLeft + " days left to win it back before the godhead falls." : ""),
                    icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_FindChalice", false) ?? DefDatabase<ThingDef>.GetNamedSilentFail("VM_Chalice")?.uiIcon ?? BaseContent.BadTex,
                    action = () => { var w = ChaliceUtil.Where(); if (w.IsValid) CameraJumper.TryJumpAndSelect(w.TryGetPrimaryTarget()); else Messages.Message("Nobody knows where the Chalice is right now.", MessageTypeDefOf.RejectInput, false); }
                };
                yield return find;
            }
            if (G.god != GodType.None && !HolyWar.Active)
            {
                var targets = Find.FactionManager.AllFactionsListForReading.Where(f => HolyWar.Rival(f) && f.HostileTo(Faction.OfPlayerSilentFail) && !HolyWar.Fought(f) && !HolyWar.Truce(f)).ToList();
                var dec = new Command_Action
                {
                    defaultLabel = "Declare " + HolyWar.WarName,
                    defaultDesc = "Declare a " + HolyWar.WarName + " on a hostile faction of another faith. Costs " + HolyWar.DeclareDevotion + " of the followers' devotion. Each faith can be fought only once.",
                    icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_DeclareHolyWar", false) ?? BaseContent.BadTex,
                    action = () => Find.WindowStack.Add(new FloatMenu(targets.Select(f => new FloatMenuOption(f.Name + " (" + f.ideos.PrimaryIdeo.name + ")", () => { if (Godhead.Spend(HolyWar.DeclareDevotion)) { Godhead.LowerFaith(HolyWar.DeclareDevotion * 0.25f); HolyWar.Begin(f, true); } })).ToList()))
                };
                if (targets.Count == 0) dec.Disable("No hostile faction of another faith to fight.");
                else if (Godhead.Combined() < HolyWar.DeclareDevotion) dec.Disable("Needs " + HolyWar.DeclareDevotion + " devotion.");
                yield return dec;
            }
            if (HolyWar.Active)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Offer truce (" + HolyWar.War.enemy.Name + ", score " + Mathf.RoundToInt(HolyWar.War.score) + ")",
                    defaultDesc = "End the " + HolyWar.WarName + " with no winner. Costs " + HolyWar.PeaceSilver + " silver and " + HolyWar.PeaceDevotion + " devotion. That faith can never be fought again.",
                    icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_OfferTruce", false) ?? BaseContent.BadTex,
                    action = HolyWar.OfferPeace
                };
            }
            if (G.pathOpen && G.god == GodType.None)
            {
                var cmd = new Command_Action
                {
                    defaultLabel = "Apotheosis rite",
                    defaultDesc = "Hold the rite that makes the Messiah a god. Needs the Chalice on this map.",
                    icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_Apotheosis", false) ?? BaseContent.BadTex,
                    action = () => Find.WindowStack.Add(new Dialog_Apotheosis(__instance))
                };
                if (!Godhead.ChaliceNear(__instance)) cmd.Disable("The Chalice must be on this map.");
                yield return cmd;
            }
        }
    }

    [StaticConstructorOnStartup]
    public class Gizmo_Devotion : Gizmo
    {
        static readonly Texture2D Fill = SolidColorMaterials.NewSolidColorTexture(new Color(1f, 0.8f, 0.3f));
        static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(new Color(0.1f, 0.1f, 0.1f));
        static readonly Texture2D FillMachine = SolidColorMaterials.NewSolidColorTexture(new Color(0.3f, 0.9f, 0.85f));
        public Gizmo_Devotion() { Order = -90f; }
        public override float GetWidth(float maxWidth) => 140f;
        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect r = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawWindowBackground(r);
            Rect inner = r.ContractedBy(6f);
            var G = GodheadGame.Inst;
            float gr = Godhead.Grace, cap = Godhead.Cap;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), Godhead.Label(G.god) + " " + G.stage);
            Rect bar = new Rect(inner.x, inner.y + 22f, inner.width, 20f);
            Widgets.FillableBar(bar, Mathf.Clamp01(gr / cap), G.god == GodType.Machine ? FillMachine : Fill, Empty, true);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, Godhead.PowerName + " " + Mathf.FloorToInt(gr) + " / " + Mathf.RoundToInt(cap));
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(inner.x, inner.y + 44f, inner.width, 18f), "+" + Mathf.RoundToInt(Godhead.RefillPerDay) + " a day" + (G.stage < 10 ? " | next stage " + Godhead.Thresholds[G.stage] : ""));
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(r, Godhead.PowerName + ": what " + (Godhead.Messiah?.LabelShort ?? "the Messiah") + " spends on godhead powers" + (G.god == GodType.Machine ? "" : " and psycasts") + ". It refills every day from the followers' devotion: a devoted flock refills it fully, a neglected one at half speed. Higher stages hold more and refill faster.\n\nFaith: " + Mathf.RoundToInt(G.faith) + ", the most devotion the followers have ever held together. Faith sets the stage, so using powers never costs a stage. If devotion stays below what the stage needs for " + Godhead.FaithDecayDays + " days, Faith falls back one stage.\n\nFollowers' devotion now: " + Mathf.RoundToInt(Godhead.Combined()) + ".");
            return new GizmoResult(GizmoState.Clear);
        }
    }

    public class Dialog_Apotheosis : Window
    {
        readonly Pawn m;
        public override Vector2 InitialSize => new Vector2(560f, 640f);
        public Dialog_Apotheosis(Pawn m) { this.m = m; doCloseX = true; forcePause = true; absorbInputAroundWindow = true; }
        public override void DoWindowContents(Rect r)
        {
            var l = new Listing_Standard(); l.Begin(r);
            Text.Font = GameFont.Medium; l.Label("The Apotheosis"); Text.Font = GameFont.Small; l.GapLine();
            GodType lean = Godhead.Leaning();
            float best = lean == GodType.None ? 0f : Godhead.Leaning(lean);
            bool any = false;
            foreach (GodType t in Enum.GetValues(typeof(GodType)))
            {
                if (t == GodType.None) continue;
                bool ok = Godhead.Qualifies(t, out string reason);
                if (!ok && (reason == null || !Godhead.Available(t))) continue;
                Rect row = l.GetRect(72f); l.Gap(4f);
                var tex = (m.gender == Gender.Female ? ContentFinder<Texture2D>.Get("Godhead/Portraits/Portrait_" + t + "_F", false) : null) ?? ContentFinder<Texture2D>.Get("Godhead/Portraits/Portrait_" + t, false);
                if (!ok) GUI.color = new Color(1f, 1f, 1f, 0.45f);
                if (tex != null) GUI.DrawTexture(new Rect(row.x, row.y, 72f, 72f), tex);
                GUI.color = Color.white;
                Rect rest = new Rect(row.x + 82f, row.y, row.width - 82f, row.height);
                if (!ok) { GUI.color = Color.gray; Widgets.Label(rest, Godhead.Label(t) + "\n" + reason); GUI.color = Color.white; continue; }
                any = true;
                bool tied = best > 0f && Godhead.Leaning(t) >= best * 0.999f;
                string label = Godhead.Label(t) + (t == lean || tied ? "  (Your path)" : "");
                // Only his path, or a tie with it, can be chosen.
                if (t == lean || tied)
                {
                    if (Widgets.ButtonText(new Rect(rest.x, rest.y + 18f, rest.width, 36f), "Ascend as the " + label))
                    {
                        Godhead.Ascend(m, t); Close();
                    }
                }
                else Widgets.Label(new Rect(rest.x, rest.y + 26f, rest.width, 24f), label);
            }
            if (!any) l.Label(m.LabelShort + " is not ready.");
            l.Gap();
            if (l.ButtonText("Not yet")) Close();
            l.End();
        }
    }
}
