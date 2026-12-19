using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // ================= Core rules =================
    // The harem belongs to the living Messiah, or (with no living Messiah) the leader of the player's faith,
    // but only when that faith has the Harem meme. Members are simply the head's living spouses.
    public static class HaremUtil
    {
        static MSettings S => MessiahMod.S;
        static MemeDef meme; static bool memeLooked;
        public static MemeDef Meme { get { if (!memeLooked) { meme = DefDatabase<MemeDef>.GetNamedSilentFail("VM_Harem"); memeLooked = true; } return meme; } }
        static PreceptDef consortDef; static bool consortLooked;
        public static PreceptDef ConsortDef { get { if (!consortLooked) { consortDef = DefDatabase<PreceptDef>.GetNamedSilentFail("VM_FavoredConsort"); consortLooked = true; } return consortDef; } }

        public static bool HasMeme(Ideo i) => Meme != null && i != null && i.HasMeme(Meme);

        static Pawn headCache; static int headTick = -1;
        public static Pawn Head
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (headTick >= 0 && now >= headTick && now - headTick < 60) return headCache;
                headTick = now; headCache = FindHead();
                return headCache;
            }
        }

        static Pawn FindHead()
        {
            if (Meme == null || !ModsConfig.IdeologyActive) return null;
            if (Current.ProgramState != ProgramState.Playing || Find.World == null) return null;   // nothing to do while setting up a new game
            var m = DevotionUtil.Living;
            if (m != null) return HasMeme(m.Ideo) ? m : null;
            var ideo = Faction.OfPlayerSilentFail?.ideos?.PrimaryIdeo;
            if (!HasMeme(ideo)) return null;
            foreach (var r in ideo.RolesListForReading)
                if (r.def == PreceptDefOf.IdeoRole_Leader) { var p = r.ChosenPawnSingle(); if (p != null && !p.Dead) return p; }
            return null;
        }

        public static bool IsHead(Pawn p) => p != null && p == Head;
        public enum Attraction { Nobody, Opposite, Same, Both }

        // Orientation: RJW's own orientation when RJW is installed (it can roll orientations that have no trait),
        // otherwise vanilla's Gay, Bisexual and Asexual traits.
        static System.Type rjwComp; static System.Reflection.FieldInfo rjwOri; static bool rjwLooked;
        static readonly Dictionary<int, (int tick, Attraction a)> attrCache = new Dictionary<int, (int, Attraction)>();
        public static Attraction AttractionOf(Pawn p)
        {
            if (p == null) return Attraction.Nobody;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (attrCache.TryGetValue(p.thingIDNumber, out var c0) && now >= c0.tick && now - c0.tick < 2500) return c0.a;
            var res = AttractionRaw(p);
            attrCache[p.thingIDNumber] = (now, res);
            return res;
        }

        static Attraction AttractionRaw(Pawn p)
        {
            if (!rjwLooked)
            {
                rjwLooked = true;
                rjwComp = GenTypes.GetTypeInAnyAssembly("rjw.CompRJW");
                rjwOri = rjwComp != null ? AccessTools.Field(rjwComp, "orientation") : null;
            }
            if (rjwOri != null && p.AllComps != null)
            {
                foreach (var c in p.AllComps)
                {
                    if (c.GetType() != rjwComp) continue;
                    string o = rjwOri.GetValue(c)?.ToString();
                    switch (o)
                    {
                        case "Asexual": return Attraction.Nobody;
                        case "Heterosexual": case "MostlyHeterosexual": return Attraction.Opposite;
                        case "Homosexual": case "MostlyHomosexual": return Attraction.Same;
                        case "Pansexual": case "Bisexual": case "LeaningHeterosexual": case "LeaningHomosexual": return Attraction.Both;
                    }
                    break;   // "None": not set yet, fall back to traits
                }
            }
            var t = p.story?.traits;
            if (t == null) return Attraction.Opposite;
            if (t.HasTrait(TraitDefOf.Asexual)) return Attraction.Nobody;
            if (t.HasTrait(TraitDefOf.Bisexual)) return Attraction.Both;
            if (t.HasTrait(TraitDefOf.Gay)) return Attraction.Same;
            return Attraction.Opposite;
        }

        public static bool AttractedTo(Pawn who, Pawn other)
        {
            if (who == null || other == null || other.gender == Gender.None) return false;
            switch (AttractionOf(who))
            {
                case Attraction.Both: return true;
                case Attraction.Same: return other.gender == who.gender;
                case Attraction.Opposite: return other.gender != who.gender;
                default: return false;
            }
        }

        public static bool Asexual(Pawn p) => p != null && AttractionOf(p) == Attraction.Nobody;

        // Can this head have a harem at all?
        public static bool Usable(Pawn head) => head != null && !Asexual(head);

        public static bool IsWife(Pawn p)
        {
            var h = Head;
            return h != null && p != null && p != h && !p.Dead && Usable(h) && h.relations != null && h.relations.DirectRelationExists(PawnRelationDefOf.Spouse, p);
        }

        public static List<Pawn> Wives()
        {
            var h = Head; if (!Usable(h) || h.relations == null) return new List<Pawn>();
            return h.GetSpouses(false).Where(w => w != null && !w.Dead).ToList();
        }

        // "wife" or "husband", depending on the pawn's sex.
        public static string SpouseWord(Pawn p) => p != null && p.gender == Gender.Male ? "husband" : "wife";

        public static bool CoWives(Pawn a, Pawn b) => a != null && b != null && a != b && IsWife(a) && IsWife(b);

        // Genders the head can take, from orientation.
        public static bool GenderFits(Pawn head, Pawn p) => AttractedTo(head, p);

        public static string GendersText(Pawn head)
        {
            if (head == null) return "nobody";
            switch (AttractionOf(head))
            {
                case Attraction.Both: return "men and women";
                case Attraction.Same: return head.gender == Gender.Male ? "men" : "women";
                case Attraction.Opposite: return head.gender == Gender.Male ? "women" : "men";
                default: return "nobody (asexual)";
            }
        }

        public static Pawn Consort()
        {
            var h = Head; if (h?.Ideo == null || ConsortDef == null) return null;
            foreach (var r in h.Ideo.RolesListForReading)
                if (r.def == ConsortDef) { var p = r.ChosenPawnSingle(); return (p != null && !p.Dead) ? p : null; }
            return null;
        }
        public static bool IsConsort(Pawn p) => p != null && p == Consort();
    }

    // ================= No spouse or lover limit for the head =================
    [HarmonyPatch]
    public static class Patch_HeadSpouseLimit
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var s = typeof(SpouseRelationUtility); var l = typeof(LovePartnerRelationUtility);
            foreach (var m in new[] {
                AccessTools.Method(s, "GetHistoryEventForSpouseCount", new[] { typeof(Pawn) }),
                AccessTools.Method(s, "GetHistoryEventForSpouseCountPlusOne"),
                AccessTools.Method(s, "GetHistoryEventForSpouseAndFianceCountPlusOne"),
                AccessTools.Method(l, "GetHistoryEventLoveRelationCount"),
                AccessTools.Method(l, "GetHistoryEventForLoveRelationCountPlusOne") })
                if (m != null) yield return m;
        }
        static void Postfix(Pawn pawn, ref HistoryEventDef __result)
        {
            if (HaremUtil.Usable(HaremUtil.Head) && HaremUtil.IsHead(pawn)) __result = HistoryEventDefOf.GotMarried_SpouseCount_OneOrFewer;
        }
    }

    // ================= No jealousy between co-wives, or toward the head =================
    [HarmonyPatch(typeof(LovePartnerRelationUtility), nameof(LovePartnerRelationUtility.GetMostDislikedNonPartnerBedOwner))]
    public static class Patch_CoWifeSharedBed
    {
        static void Postfix(Pawn p, ref Pawn __result)
        {
            if (__result == null || !HaremUtil.IsWife(p)) return;
            if (!HaremUtil.CoWives(p, __result)) return;
            // Look for someone else in the bed who is not a co-wife.
            var bed = p.ownership?.OwnedBed; Pawn worst = null; int worstOp = 0;
            if (bed != null)
                foreach (var o in bed.OwnersForReading)
                {
                    if (o == p || HaremUtil.CoWives(p, o) || LovePartnerRelationUtility.LovePartnerRelationExists(p, o)) continue;
                    int op = p.relations.OpinionOf(o);
                    if (worst == null || op < worstOp) { worst = o; worstOp = op; }
                }
            __result = worst != null && worstOp < 0 ? worst : null;
        }
    }

    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new[] { typeof(Thought_Memory), typeof(Pawn) })]
    public static class Patch_NoCheatingThoughts
    {
        static bool Prefix(MemoryThoughtHandler __instance, Thought_Memory newThought, Pawn otherPawn)
        {
            if (newThought?.def == null || otherPawn == null) return true;
            var n = newThought.def.defName;
            if (n != "CheatedOnMe" && n != "CheatedOnMeMood") return true;
            var me = __instance.pawn;
            if (VT.Has(me, VT.Possessive)) return true;                                  // Possessive spouses still get jealous
            if (HaremUtil.IsWife(me) && (HaremUtil.IsHead(otherPawn) || HaremUtil.CoWives(me, otherPawn))) return false;
            return true;
        }
    }

    // ================= Wives work faster =================
    public class StatPart_HaremWife : StatPart
    {
        bool Applies(StatRequest req, out Pawn p)
        {
            p = req.Thing as Pawn;
            if (p == null || MessiahMod.S.wifeWorkSpeed <= 0f || !HaremUtil.IsWife(p)) return false;
            var h = HaremUtil.Head;
            return h != null && h.MapHeld != null && h.MapHeld == p.MapHeld;
        }
        public override void TransformValue(StatRequest req, ref float val) { if (Applies(req, out _)) val += MessiahMod.S.wifeWorkSpeed; }
        public override string ExplanationPart(StatRequest req)
            => Applies(req, out _) ? "Married to " + HaremUtil.Head.LabelShort + ": +" + MessiahMod.S.wifeWorkSpeed.ToStringPercent() : null;
    }

    [StaticConstructorOnStartup]
    public static class HaremStartup
    {
        static HaremStartup()
        {
            var st = StatDefOf.WorkSpeedGlobal;
            if (st != null) { if (st.parts == null) st.parts = new List<StatPart>(); st.parts.Add(new StatPart_HaremWife { parentStat = st }); st.parts.Add(new StatPart_HereticSlave { parentStat = st }); }
        }
    }

    // ================= Envy =================
    public class ThoughtWorker_HaremEnvy : ThoughtWorker
    {
        static readonly HashSet<string> calmTraits = new HashSet<string>();

        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (MessiahMod.S.envyMood >= 0f) return false;
            var h = HaremUtil.Head;
            if (!HaremUtil.Usable(h) || p == h || !p.RaceProps.Humanlike || p.Ideo != h.Ideo) return false;
            if (!AgeGate.Adult(p)) return false;
            if (!HaremUtil.GenderFits(h, p)) return false;
            if (!HaremUtil.AttractedTo(p, h)) return false;                                // they have to actually want him
            if (p.relations == null || p.GetSpouseCount(false) > 0) return false;          // married (to him or anyone else)
            if (p.story?.traits != null && p.story.traits.allTraits.Any(t => calmTraits.Contains(t.def.defName))) return false;
            if (p.gender == Gender.Female && ModsConfig.BiotechActive && StatDefOf.Fertility != null && p.GetStatValue(StatDefOf.Fertility) <= 0f) return false;
            if (HaremUtil.Wives().Count == 0) return false;
            if (p.MapHeld == null || p.MapHeld != h.MapHeld) return false;
            if (VT.Has(h, VT.Beloved)) return false;                                     // nobody resents a Beloved Messiah
            return ThoughtState.ActiveAtStage(VT.Has(p, VT.Homewrecker) ? 1 : 0);
        }
    }

    // ================= Tracking and catfights =================
    public class HaremGame : GameComponent
    {
        public static HaremGame Inst;
        public Dictionary<int, int> lastSexDay = new Dictionary<int, int>();
        public Dictionary<int, int> lastGoodDay = new Dictionary<int, int>();
        public Dictionary<int, int> lastBadDay = new Dictionary<int, int>();
        public int asexualWarnedId = -1;
        List<int> k1, k2, k3; List<int> v1, v2, v3;

        public HaremGame(Game g) { Inst = this; }
        public override void FinalizeInit() { Inst = this; }

        static int Today => Find.TickManager.TicksGame / 60000;
        public void NoteSex(Pawn wife) { if (wife != null) lastSexDay[wife.thingIDNumber] = Today; }
        public void NoteGood(Pawn wife) { if (wife != null) lastGoodDay[wife.thingIDNumber] = Today; }
        public void NoteBad(Pawn wife) { if (wife != null) lastBadDay[wife.thingIDNumber] = Today; }

        bool Neglected(Pawn w)
        {
            int d = Today, id = w.thingIDNumber;
            bool sex = lastSexDay.TryGetValue(id, out int s) && s == d;
            bool good = lastGoodDay.TryGetValue(id, out int g) && g == d;
            bool bad = lastBadDay.TryGetValue(id, out int b) && b == d;
            // Ravenous spouses, and spouses of a Boundless Appetite Messiah, feel neglected without sex that day, whatever else happened.
            if (VT.Has(w, VT.Ravenous) || VT.MessiahHas(VT.BoundlessAppetite)) return !sex || bad;
            return !sex || !good || bad;
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 0) return;     // once an in-game hour
            EnsureRitual();
            var h = HaremUtil.Head;
            if (h == null) return;
            if (HaremUtil.Asexual(h))
            {
                if (asexualWarnedId != h.thingIDNumber)
                {
                    asexualWarnedId = h.thingIDNumber;
                    Find.LetterStack.ReceiveLetter("No harem possible",
                        h.LabelShort + " is asexual, so the faith's harem cannot exist. Nobody counts as part of the harem until someone who is not asexual leads the faith.",
                        LetterDefOf.NegativeEvent, h);
                }
                return;
            }
            TryCatfight(now);
        }

        // Faiths that took the Harem meme mid-game (or were made this session) get the Taking a Consort ritual.
        static void EnsureRitual()
        {
            var def = DefDatabase<PreceptDef>.GetNamedSilentFail("VM_TakeConsortRitual");
            if (def?.ritualPatternBase == null || Find.FactionManager?.OfPlayer?.ideos == null) return;
            foreach (var ideo in Faction.OfPlayer.ideos.AllIdeos)
            {
                if (!HaremUtil.HasMeme(ideo) || ideo.PreceptsListForReading.Any(p => p.def == def)) continue;
                try
                {
                    var r = (Precept_Ritual)PreceptMaker.MakePrecept(def);
                    ideo.AddPrecept(r, true, null, def.ritualPatternBase);
                    Log.Message("[Messiah] Added the Taking a Consort ritual to " + ideo.name + ".");
                }
                catch (System.Exception e) { Log.Warning("[Messiah] Could not add the Taking a Consort ritual: " + e.Message); }
            }
        }

        void TryCatfight(int now)
        {
            float daily = MessiahMod.S.catfightChance; if (daily <= 0f) return;
            if (VT.Has(HaremUtil.Head, VT.Beloved)) return;                              // the household simply accepts a Beloved Messiah
            var wives = HaremUtil.Wives().Where(w => w.Spawned && !w.Downed && !w.InMentalState && w.Awake() && !HaremUtil.IsConsort(w) && DevotionUtil.Tier(w) < 4 && !VT.Has(w, VT.Sharing)).ToList();
            if (wives.Count < 2) return;
            float hourly = daily / 24f;
            foreach (var a in wives.InRandomOrder())
            {
                bool possessive = VT.Has(a, VT.Possessive);
                if (!possessive && !Neglected(a)) continue;
                foreach (var b in wives)
                {
                    if (a == b || a.Map != b.Map) continue;
                    if (a.relations.OpinionOf(b) >= 0 || b.relations.OpinionOf(a) >= 0) continue;   // they must dislike each other
                    if (!a.interactions.SocialFightPossible(b)) continue;
                    if (!Rand.Chance(possessive ? hourly * 2f : hourly)) continue;
                    a.interactions.StartSocialFight(b);
                    return;
                }
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref lastSexDay, "lastSexDay", LookMode.Value, LookMode.Value, ref k1, ref v1);
            Scribe_Collections.Look(ref lastGoodDay, "lastGoodDay", LookMode.Value, LookMode.Value, ref k2, ref v2);
            Scribe_Collections.Look(ref lastBadDay, "lastBadDay", LookMode.Value, LookMode.Value, ref k3, ref v3);
            Scribe_Values.Look(ref asexualWarnedId, "asexualWarnedId", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                lastSexDay = lastSexDay ?? new Dictionary<int, int>(); lastGoodDay = lastGoodDay ?? new Dictionary<int, int>(); lastBadDay = lastBadDay ?? new Dictionary<int, int>();
            }
        }
    }

    // ================= Favored Consort =================
    public class RoleRequirement_HaremWife : RoleRequirement
    {
        public override string GetLabel(Precept_Role role) => "a spouse of the Messiah (or of the leader if there is no Messiah)";
        // The game re-checks this on load and every so often. Don't strip the role over a moment where the Messiah
        // can't be looked up (loading a save, or the Messiah lying dead waiting to rise).
        public override bool Met(Pawn p, Precept_Role role)
        {
            if (p == null) return false;
            if (Current.ProgramState != ProgramState.Playing || Scribe.mode != LoadSaveMode.Inactive || DevotionGame.Inst == null) return true;
            if (HaremUtil.IsWife(p)) return true;
            var m = DevotionGame.Inst.primary;
            if (m != null && m.Dead && m.relations != null && m.relations.DirectRelationExists(PawnRelationDefOf.Spouse, p)) return true;
            return HaremUtil.Head == null && p.relations != null && p.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Spouse && r.otherPawn != null && !r.otherPawn.Dead);
        }
    }

    public class CompProperties_ConsortCalm : CompProperties_AbilityEffect { public CompProperties_ConsortCalm() { compClass = typeof(CompAbilityEffect_ConsortCalm); } }
    public class CompAbilityEffect_ConsortCalm : CompAbilityEffect
    {
        float Chance => Mathf.Clamp01((parent.pawn.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) * MessiahMod.S.calmPerSocial);

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            var p = target.Pawn;
            if (p == null || !HaremUtil.IsWife(p) || p == parent.pawn)
            { if (throwMessages) Messages.Message("Only works on the Messiah's other spouses.", p, MessageTypeDefOf.RejectInput, false); return false; }
            if (!p.InMentalState)
            { if (throwMessages) Messages.Message(p.LabelShort + " is not having a mental break.", p, MessageTypeDefOf.RejectInput, false); return false; }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) => "Chance to calm: " + Chance.ToStringPercent();

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            var p = target.Pawn; if (p == null || !p.InMentalState) return;
            if (Rand.Chance(Chance))
            {
                p.MentalState.RecoverFromState();
                Messages.Message(parent.pawn.LabelShort + " calmed " + p.LabelShort + " down.", p, MessageTypeDefOf.PositiveEvent);
            }
            else Messages.Message(parent.pawn.LabelShort + " could not calm " + p.LabelShort + " down.", p, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class CompProperties_ConsortEntice : CompProperties_AbilityEffect { public CompProperties_ConsortEntice() { compClass = typeof(CompAbilityEffect_ConsortEntice); } }
    public class CompAbilityEffect_ConsortEntice : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            var p = target.Pawn; var h = HaremUtil.Head;
            if (p == null || h == null || p == h || p == parent.pawn || !p.RaceProps.Humanlike || !AgeGate.Adult(h)) return false;
            if (!AgeGate.Adult(p))
            { if (throwMessages) Messages.Message("Only works on adults.", p, MessageTypeDefOf.RejectInput, false); return false; }
            if (!HaremUtil.GenderFits(h, p))
            { if (throwMessages) Messages.Message(h.LabelShort + " is only interested in " + HaremUtil.GendersText(h) + ".", p, MessageTypeDefOf.RejectInput, false); return false; }
            if (HaremUtil.IsWife(p))
            { if (throwMessages) Messages.Message(p.LabelShort + " is already married to " + HaremUtil.Head.LabelShort + ".", p, MessageTypeDefOf.RejectInput, false); return false; }
            return base.Valid(target, throwMessages);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        { var h = HaremUtil.Head; return h == null ? null : "Works on " + HaremUtil.GendersText(h) + " only"; }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            var p = target.Pawn; var h = HaremUtil.Head; if (p == null || h == null) return;
            var td = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_EnticedByConsort");
            if (td != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(td, h);
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail("VM_Enticed");
            if (hd != null && !p.health.hediffSet.HasHediff(hd)) p.health.AddHediff(hd);
            Messages.Message(parent.pawn.LabelShort + " has enticed " + p.LabelShort + " toward " + h.LabelShort + ".", p, MessageTypeDefOf.PositiveEvent);
        }
    }

    // ================= Taking a Consort ritual =================
    public class RitualRole_HaremWife : RitualRole
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            reason = null;
            if (!HaremUtil.IsWife(p) || HaremUtil.IsConsort(p)) { if (!skipReason) reason = "Must be one of the Messiah's spouses (not the Favored Consort)."; return false; }
            return true;
        }
        public override bool AppliesToRole(Precept_Role role, out string reason, Precept_Ritual ritual = null, Pawn p = null, bool skipReason = false) { reason = null; return false; }
    }

    public class RitualRole_Groom : RitualRole
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            reason = null;
            if (!HaremUtil.IsHead(p)) { if (!skipReason) reason = "Must be the Messiah (or the leader if there is no Messiah)."; return false; }
            return true;
        }
        public override bool AppliesToRole(Precept_Role role, out string reason, Precept_Ritual ritual = null, Pawn p = null, bool skipReason = false) { reason = null; return false; }
    }

    public class RitualRole_Bride : RitualRole
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            reason = null; var h = HaremUtil.Head;
            if (h == null || !HaremUtil.Usable(h) || !AgeGate.Adult(h)) { if (!skipReason) reason = "There is no one to marry into."; return false; }
            if (!p.RaceProps.Humanlike || !AgeGate.Adult(p)) { if (!skipReason) reason = "Must be an adult."; return false; }
            if (p == h || HaremUtil.IsWife(p)) { if (!skipReason) reason = p.LabelShort + " is already part of the household."; return false; }
            if (!HaremUtil.GenderFits(h, p)) { if (!skipReason) reason = h.LabelShort + " is only interested in " + HaremUtil.GendersText(h) + "."; return false; }
            return true;
        }
        public override bool AppliesToRole(Precept_Role role, out string reason, Precept_Ritual ritual = null, Pawn p = null, bool skipReason = false) { reason = null; return false; }
    }

    // The ritual is added to every faith as a hidden precept; only show it at ritual spots for Harem faiths.
    [HarmonyPatch(typeof(Precept_Ritual), nameof(Precept_Ritual.ShouldShowGizmo))]
    public static class Patch_TakeConsortGizmo
    {
        static void Postfix(Precept_Ritual __instance, ref bool __result)
        {
            if (__result && __instance.def.defName == "VM_TakeConsortRitual" && !HaremUtil.HasMeme(__instance.ideo)) __result = false;
        }
    }

    public class RitualBehaviorWorker_TakeConsort : RitualBehaviorWorker
    {
        public RitualBehaviorWorker_TakeConsort() { }
        public RitualBehaviorWorker_TakeConsort(RitualBehaviorDef def) : base(def) { }

        public override string CanStartRitualNow(TargetInfo target, Precept_Ritual ritual, Pawn selectedPawn = null, Dictionary<string, Pawn> forcedForRole = null)
        {
            var h = HaremUtil.Head;
            if (h == null || h.Ideo != ritual.ideo) return "There is no Messiah or leader of this faith to marry.";
            if (HaremUtil.Asexual(h)) return h.LabelShort + " is asexual and cannot keep a harem.";
            if (HaremUtil.Consort() == null) return "Needs a Favored Consort.";
            if (HaremUtil.Wives().Count(w => !HaremUtil.IsConsort(w)) < 1) return "Needs the Favored Consort and one other spouse.";
            if (h.MapHeld == null || h.MapHeld != target.Map) return h.LabelShort + " has to be here for the marriage.";
            return base.CanStartRitualNow(target, ritual, selectedPawn, forcedForRole);
        }

        public override void PostCleanup(LordJob_Ritual ritual)
        {
            Pawn consort = ritual.PawnWithRole("consort"), bride = ritual.PawnWithRole("bride");
            if (bride != null && bride.IsPrisonerOfColony && consort != null)
            {
                WorkGiver_Warden_TakeToBed.TryTakePrisonerToBed(bride, consort);
                bride.guest.WaitInsteadOfEscapingFor(1250);
            }
        }
    }

    public class RitualOutcomeEffectWorker_TakeConsort : RitualOutcomeEffectWorker_FromQuality
    {
        public RitualOutcomeEffectWorker_TakeConsort() { }
        public RitualOutcomeEffectWorker_TakeConsort(RitualOutcomeEffectDef def) : base(def) { }

        // How strongly the bride feels about it, by outcome (terrible, boring, good, unforgettable).
        static readonly float[] BlessedScale = { 0.5f, 1f, 1.5f, 2f };
        static readonly float[] ForcedScale = { 1.5f, 1f, 0.75f, 0.5f };

        protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual, RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
        {
            extraOutcomeDesc = null;
            var bride = jobRitual.PawnWithRole("bride"); var h = HaremUtil.Head;
            if (bride == null || h == null || bride.Dead) return;
            int i = Mathf.Clamp(def.outcomeChances.IndexOf(outcome), 0, 3);
            extraOutcomeDesc = HaremMarriage.Marry(h, bride, false, BlessedScale[i], ForcedScale[i], false);
            letterLookTargets = new LookTargets(bride, h);
        }
    }

    public static class HaremMarriage
    {
        public static string Marry(Pawn head, Pawn bride, bool willing = false, float blessedScale = 1f, float forcedScale = 1f, bool sendLetter = true)
        {
            // A forced marriage: end any other love relations the bride has.
            bool wasMarried = bride.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Spouse && r.otherPawn != head && !r.otherPawn.Dead);
            foreach (var r in bride.relations.DirectRelations.ToList())
            {
                if (r.otherPawn == head) continue;
                if (r.def == PawnRelationDefOf.Spouse) { bride.relations.RemoveDirectRelation(r); bride.relations.AddDirectRelation(PawnRelationDefOf.ExSpouse, r.otherPawn); }
                else if (r.def == PawnRelationDefOf.Lover || r.def == PawnRelationDefOf.Fiance) { bride.relations.RemoveDirectRelation(r); bride.relations.AddDirectRelation(PawnRelationDefOf.ExLover, r.otherPawn); }
            }
            if (head.relations.DirectRelationExists(PawnRelationDefOf.Lover, bride)) head.relations.RemoveDirectRelation(PawnRelationDefOf.Lover, bride);
            if (head.relations.DirectRelationExists(PawnRelationDefOf.Fiance, bride)) head.relations.RemoveDirectRelation(PawnRelationDefOf.Fiance, bride);
            if (!head.relations.DirectRelationExists(PawnRelationDefOf.Spouse, bride)) head.relations.AddDirectRelation(PawnRelationDefOf.Spouse, bride);

            bool faithful = willing || (bride.Ideo != null && bride.Ideo == head.Ideo);
            var td = DefDatabase<ThoughtDef>.GetNamedSilentFail(faithful ? "VM_TakenAsConsortBlessed" : "VM_TakenAsConsortForced");
            if (td != null && bride.needs?.mood != null)
            {
                var m = (Thought_Memory)ThoughtMaker.MakeThought(td);
                m.moodPowerFactor = faithful ? blessedScale : forcedScale;
                bride.needs.mood.thoughts.memories.TryGainMemory(m, head);
            }
            var torn = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_TornFromSpouse");
            if (wasMarried && !willing && torn != null) bride.needs?.mood?.thoughts?.memories?.TryGainMemory(torn, head);
            string role = HaremUtil.SpouseWord(bride);
            string pro = bride.gender.GetPronoun();
            string text = bride.LabelShort + " has been made " + head.LabelShort + "'s " + role + ".";
            if (willing) text += " " + pro.CapitalizeFirst() + " went after it " + (bride.gender == Gender.Male ? "himself" : bride.gender == Gender.Female ? "herself" : "themselves") + " and got what " + pro + " wanted.";
            else if (faithful) text += " As a follower of the faith, " + pro + " is honored by it.";
            else text += " " + pro.CapitalizeFirst() + " does not share the faith and resents being forced into it.";
            if (wasMarried) text += " " + pro.CapitalizeFirst() + " was already married, and that marriage is now over.";
            if (sendLetter)
                Find.LetterStack.ReceiveLetter(faithful ? "Taken as a " + role : "Forced marriage", text,
                    faithful ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, new LookTargets(bride, head));
            return text;
        }
    }
}
