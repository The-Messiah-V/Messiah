using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    [DefOf]
    public static class DDefOf
    {
        public static NeedDef VM_Devotion;
        public static HediffDef VM_DevotionTier;
        public static HediffDef VM_MartyrsFury;
        public static ThoughtDef VM_DevotionMood;
        public static ThoughtDef VM_MessiahDied;
        public static ThoughtDef VM_HeHasRisen;
        public static AbilityDef VM_OrdainProphet;
        public static AbilityDef VM_ThirdDay;
        public static ThingDef VM_Chalice;
        public static SitePartDef VM_ChaliceTemple;
        public static SitePartDef VM_ChaliceStash;
        public static QuestScriptDef VM_Quest_ChaliceTemple;
        public static QuestScriptDef VM_Quest_ChaliceCamp;
        static DDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(DDefOf)); }
    }

    public enum GainSource { Other, Near, Interaction, Lovin, Ritual, Calm, Kill, OneTime }

    // Dormant extra carriers: only the current Messiah's gene is active (works for old saves too).
    [HarmonyPatch(typeof(Gene), nameof(Gene.Active), MethodType.Getter)]
    public static class Patch_GeneActive
    {
        public static void Postfix(Gene __instance, ref bool __result)
        {
            if (__result && __instance.def == MDefOf.VM_Messiah && !Succession.AllowActive(__instance.pawn)) __result = false;
        }
    }

    // ---------------- World state ----------------
    public class DevotionGame : GameComponent
    {
        public static DevotionGame Inst;

        // succession
        public Pawn primary;              // the one Messiah (alive, or dead awaiting succession / third day)
        public int primaryDeathTick = -1;
        public int lastIdeoId = -1;       // faith of the last Messiah (devotion keeps its value for this faith)
        public List<int> thirdDayUsed = new List<int>();
        public List<int> zealotsAtDeath = new List<int>();
        public List<int> lovers = new List<int>();            // ever had sex with the Messiah (lover cap)
        public List<int> firstTimers = new List<int>();       // got the one-time "first time" devotion
        public List<int> lossIds = new List<int>(); public List<float> lossAmts = new List<float>(); // death losses, returned on rising
        public List<string> seenPregnancies = new List<string>();
        public List<int> messiahIds = new List<int>();        // every pawn who has been the Messiah (their children stay blessed)
        [Unsaved] public bool pregInit;
        public int secondLossTick = -1;                       // when the "did not rise" loss lands
        public int lastDownPenaltyDay = -1;
        public bool IsLover(Pawn p) => p != null && lovers.Contains(p.thingIDNumber);
        public void AddLover(Pawn p) { if (p != null && !lovers.Contains(p.thingIDNumber)) lovers.Add(p.thingIDNumber); }
        public int riseTick = -1;         // The Third Day pending

        // missionaries / prophet
        public List<MissionMark> marks = new List<MissionMark>();
        public Pawn prophet; public int prophetReturnTick = -1; public int prophetIdeoId = -1;
        public Dictionary<int, int> recentTier = new Dictionary<int, int>(); // pawn id -> tier when need removed
        Dictionary<int, int> tithed = new Dictionary<int, int>();
        HashSet<int> downed = new HashSet<int>();

        // chalice
        public ChaliceState chalice = new ChaliceState();

        public DevotionGame(Game g) { Inst = this; }

        public override void ExposeData()
        {
            Scribe_References.Look(ref primary, "primary");
            Scribe_Values.Look(ref primaryDeathTick, "primaryDeathTick", -1);
            Scribe_Values.Look(ref lastIdeoId, "lastIdeoId", -1);
            Scribe_Collections.Look(ref thirdDayUsed, "thirdDayUsed", LookMode.Value);
            Scribe_Values.Look(ref riseTick, "riseTick", -1);
            Scribe_Collections.Look(ref zealotsAtDeath, "zealotsAtDeath", LookMode.Value);
            Scribe_Collections.Look(ref lovers, "lovers", LookMode.Value);
            Scribe_Collections.Look(ref firstTimers, "firstTimers", LookMode.Value);
            Scribe_Collections.Look(ref lossIds, "lossIds", LookMode.Value);
            Scribe_Collections.Look(ref lossAmts, "lossAmts", LookMode.Value);
            Scribe_Collections.Look(ref seenPregnancies, "seenPregnancies", LookMode.Value);
            Scribe_Collections.Look(ref messiahIds, "messiahIds", LookMode.Value);
            Scribe_Values.Look(ref secondLossTick, "secondLossTick", -1);
            Scribe_Values.Look(ref lastDownPenaltyDay, "lastDownPenaltyDay", -1);
            Scribe_Collections.Look(ref marks, "marks", LookMode.Deep);
            Scribe_References.Look(ref prophet, "prophet", true);
            Scribe_Values.Look(ref prophetReturnTick, "prophetReturnTick", -1);
            Scribe_Values.Look(ref prophetIdeoId, "prophetIdeoId", -1);
            Scribe_Deep.Look(ref chalice, "chalice");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (thirdDayUsed == null) thirdDayUsed = new List<int>();
                if (zealotsAtDeath == null) zealotsAtDeath = new List<int>();
                if (seenPregnancies == null) seenPregnancies = new List<string>(); if (messiahIds == null) messiahIds = new List<int>(); if (lovers == null) lovers = new List<int>(); if (firstTimers == null) firstTimers = new List<int>();
                if (lossIds == null) lossIds = new List<int>(); if (lossAmts == null) lossAmts = new List<float>();
                if (marks == null) marks = new List<MissionMark>();
                if (chalice == null) chalice = new ChaliceState();
            }
            Inst = this;
        }

        public bool AlreadyTithed(Pawn p) => tithed.ContainsKey(p.thingIDNumber);
        public void MarkTithed(Pawn p) => tithed[p.thingIDNumber] = Find.TickManager.TicksGame;

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            Desire.TickPending();
            if (now % 60 != 0) return;
            Succession.Tick(now);
            DevotionUtil.SecondLossTick(now);
            if (now % 2500 == 0 || !pregInit) { pregInit = true; Pregnancies.Tick(); try { FemaleMessiah.Tick(); } catch (System.Exception e) { Log.ErrorOnce("[Messiah] female Messiah: " + e, 0x5f3a11); } }
            ThirdDay.Tick(now);
            Prophet.Tick(now);
            ChaliceUtil.Tick(now);
            if (!MessiahMod.S.devotionEnabled) return;

            var m = DevotionUtil.Living;
            if (m != null)
            {
                bool isDown = m.Downed && !m.Dead;
                if (isDown && downed.Add(m.thingIDNumber)) DevotionUtil.OnMessiahDowned(m);
                else if (!isDown) downed.Remove(m.thingIDNumber);
            }
            DevotionUtil.UpdateFury();

            if (now % 2500 == 0)
            {
                foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.ToList())
                    if (p.RaceProps.Humanlike && p.needs != null && (p.Faction == Faction.OfPlayer || p.IsPrisonerOfColony || p.IsSlaveOfColony))
                        p.needs.AddOrRemoveNeedsAsAppropriate();
                foreach (var k in tithed.Where(kv => now - kv.Value > 600000).Select(kv => kv.Key).ToList()) tithed.Remove(k);
                foreach (var k in recentTier.Keys.ToList()) if (Rand.Chance(0.02f)) recentTier.Remove(k);
            }
        }
    }

    // ---------------- Succession: one Messiah at a time ----------------
    public static class Succession
    {
        static DevotionGame G => DevotionGame.Inst;
        const int Day = 60000;

        public static bool AllowActive(Pawn p)
        {
            var g = G; if (g == null || p == null) return true;
            if (g.primary == null) return g.primaryDeathTick < 0; // first carrier: tick claims within a second
            return g.primary == p;
        }


        public static bool HasGene(Pawn p) => p?.genes != null && p.genes.GenesListForReading.Any(x => x.def == MDefOf.VM_Messiah);

        public static bool LivingMessiahExists => G?.primary != null && !G.primary.Dead;
        public static bool Blocked => LivingMessiahExists || (G != null && G.riseTick >= 0);

        public static void SetPrimary(Pawn p, string msg = null)
        {
            if (G == null || p == null) return;
            G.primary = p; G.primaryDeathTick = -1;
            if (!G.messiahIds.Contains(p.thingIDNumber)) G.messiahIds.Add(p.thingIDNumber);
            if (p.Ideo != null) G.lastIdeoId = p.Ideo.id;
            DevotionUtil.RefreshCache(true);
            try { VT.RollFor(p); } catch (System.Exception e) { Log.Warning("[Messiah] Messiah trait: " + e.Message); }
            if (msg != null) Find.LetterStack.ReceiveLetter("Messiah", msg, LetterDefOf.PositiveEvent, p);
        }

        public static void NotifyDied(Pawn p)
        {
            if (G == null || G.primary != p) return;
            G.primaryDeathTick = Find.TickManager.TicksGame;
            if (p.Ideo != null) G.lastIdeoId = p.Ideo.id;
        }

        public static void Tick(int now)
        {
            var g = G; if (g == null) return;
            if (g.primary != null && g.primary.Discarded) g.primary = null;

            // First Messiah (old saves / gene from any source with no record): claim the first carrier
            if (g.primary == null && g.primaryDeathTick < 0)
            {
                var c = Carriers().FirstOrDefault();
                if (c != null) SetPrimary(c);
                return;
            }
            // Dead Messiah: after 1 day (and no Third Day pending), a dormant carrier awakens
            bool dead = g.primary == null || g.primary.Dead;
            if (dead && g.riseTick < 0 && g.primaryDeathTick >= 0 && now - g.primaryDeathTick >= Day && now % 2500 == 0)
            {
                var next = PickSuccessor();
                if (next != null)
                {
                    var old = g.primary;
                    SetPrimary(next, $"{next.LabelShort} has awakened as the new Messiah{(old != null ? $", succeeding {old.LabelShort}" : "")}.");
                }
            }
        }

        static IEnumerable<Pawn> Carriers() =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive
                .Where(p => p.Faction == Faction.OfPlayer && p.RaceProps.Humanlike && HasGene(p));

        static Pawn PickSuccessor()
        {
            Ideo faith = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i.id == G.lastIdeoId);
            var list = Carriers().Where(p => p != G.primary).ToList();
            if (faith != null) list = list.Where(p => p.Ideo == faith).ToList();
            var rule = faith ?? list.FirstOrDefault()?.Ideo;
            list = list.Where(p => GenderAllowed(p, rule)).ToList();
            return list.OrderByDescending(p => DevotionUtil.NeedOf(p)?.CurLevel ?? 0f)
                       .ThenByDescending(p => p.ageTracker.AgeBiologicalTicks).FirstOrDefault();
        }

        // Ideology's Male/Female Supremacy memes (vanilla DLC). Ignored without Ideology.
        public static bool GenderAllowed(Pawn p, Ideo ideo)
        {
            if (!ModsConfig.IdeologyActive || ideo == null) return true;
            var male = DefDatabase<MemeDef>.GetNamedSilentFail("MaleSupremacy");
            var female = DefDatabase<MemeDef>.GetNamedSilentFail("FemaleSupremacy");
            if (male != null && ideo.HasMeme(male)) return p.gender == Gender.Male;
            if (female != null && ideo.HasMeme(female)) return p.gender == Gender.Female;
            return true;
        }
    }

    public static class DevotionUtil
    {
        static MSettings S => MessiahMod.S;
        static Pawn living; static int cacheTick = -1;

        // The one living Messiah (or null).
        public static Pawn Living { get { RefreshCache(); return living; } }

        public static void RefreshCache(bool force = false)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (force) cacheTick = -1;
            if (cacheTick >= 0 && now >= cacheTick && now - cacheTick < 60) return;
            cacheTick = now;
            var p = DevotionGame.Inst?.primary;
            living = (p != null && !p.Dead && !p.Discarded && MessiahUtil.IsMessiah(p)) ? p : null;
        }

        // The faith devotion belongs to: the living Messiah's, else the last Messiah's.
        public static Ideo DevotionIdeo
        {
            get
            {
                var l = Living; if (l != null) return l.Ideo;
                int id = DevotionGame.Inst?.lastIdeoId ?? -1; if (id < 0) return null;
                return Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i.id == id);
            }
        }

        public static Pawn MessiahFor(Pawn p)
        {
            var m = Living;
            return (m != null && p != null && m != p && p.Ideo != null && m.Ideo == p.Ideo) ? m : null;
        }

        public static Need_Devotion NeedOf(Pawn p) => p?.needs?.TryGetNeed(DDefOf.VM_Devotion) as Need_Devotion;

        public static int Tier(Pawn p)
        {
            var n = NeedOf(p); if (n == null || MessiahFor(p) == null) return 0;
            return n.Tier;
        }

        public static bool IsLeader(Pawn m) => m?.Ideo?.GetRole(m)?.def == PreceptDefOf.IdeoRole_Leader;

        // Gains get the leader bonus; losses do not. Lovin' and interactions are capped (RJW balance).
        public static void Gain(Pawn p, float amount, Pawn messiah = null, GainSource src = GainSource.Other)
        {
            if (!S.devotionEnabled) return;
            var n = NeedOf(p); if (n == null) return;
            messiah = messiah ?? MessiahFor(p);
            if (messiah == null || messiah.Ideo != p.Ideo) return;
            int now = Find.TickManager.TicksGame;
            if (amount > 0f)
            {
                if (VT.Has(p, VT.MessianicFaith)) amount *= 1.5f;
                if (src == GainSource.Interaction && VT.Has(messiah, VT.SilverTongue)) amount *= 2f;
                if (src == GainSource.Lovin && (VT.Has(p, VT.Ravenous) || VT.Has(p, VT.Possessive))) amount *= 1.5f;
            }
            else if (amount < 0f && VT.Has(messiah, VT.GoodShepherd)) amount *= 0.5f;
            bool uncapped = amount > 0f && HaremUtil.IsConsort(p);   // the Favored Consort has no positive caps
            if (src == GainSource.Lovin && !uncapped)
            {
                if (n.lastLovinTick >= 0 && now - n.lastLovinTick < S.dLovinCooldownHours * 2500f) return;
                n.lastLovinTick = now;
            }
            int day = now / 60000;
            if (n.gainDay != day) { n.gainDay = day; n.gainedToday = 0f; n.killsToday = 0f; n.interactionsToday = 0; }
            if (src == GainSource.Interaction && !uncapped)
            {
                if (n.interactionsToday >= S.dInteractionsPerDay) return;
                n.interactionsToday++;
            }
            if (amount > 0f && IsLeader(messiah)) amount *= S.dLeaderMult;
            if (amount > 0f && !uncapped)
            {
                if (src == GainSource.Kill)
                {
                    amount = Mathf.Min(amount, S.capKill - n.killsToday); if (amount <= 0f) return;
                    n.killsToday += amount;
                }
                else if (src != GainSource.OneTime)   // everything repeatable shares the daily cap
                {
                    float cap = DevotionGame.Inst != null && (DevotionGame.Inst.IsLover(p) || HaremUtil.IsWife(p)) ? S.capLover : S.capOther;
                    amount = Mathf.Min(amount, cap - n.gainedToday); if (amount <= 0f) return;
                    n.gainedToday += amount;
                }
            }
            n.CurLevel += amount;
        }

        public static List<Pawn> FollowersOf(Ideo ideo) =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.Where(p => p.Ideo == ideo && NeedOf(p) != null).ToList();

        public static void OnMessiahDowned(Pawn m)
        {
            var g = DevotionGame.Inst; int dday = Find.TickManager.TicksGame / 60000;
            if (g != null && g.lastDownPenaltyDay != dday)
            {
                g.lastDownPenaltyDay = dday;
                foreach (var f in FollowersOf(m.Ideo)) NeedOf(f).CurLevel -= S.dLossDowned * (VT.Has(m, VT.GoodShepherd) ? 0.5f : 1f);
            }
            if (m.MapHeld == null) return;
            int count = 0;
            foreach (var z in m.MapHeld.mapPawns.AllPawnsSpawned.ToList())
            {
                if (z == m || z.Dead || z.Ideo != m.Ideo || Tier(z) < 4) continue;
                count++;
                var hs = z.health.hediffSet;
                foreach (var inj in hs.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList())
                    if (Rand.Chance(S.furyHealChance)) z.health.RemoveHediff(inj);
                foreach (var h in hs.hediffs.Where(h => h.Bleeding).ToList())
                    if (h.TendableNow(true)) h.Tended(1f, 1f);
                if (z.needs?.mood != null) z.needs.mood.CurLevel = 1f;
            }
            if (count > 0)
                Messages.Message($"{m.LabelShort} has fallen! {count} zealot(s) are seized by Martyr's Fury.", m, MessageTypeDefOf.NeutralEvent);
        }

        public static void UpdateFury()
        {
            var m = Living;
            foreach (Map map in Find.Maps)
            {
                bool downHere = m != null && m.Downed && m.MapHeld == map;
                foreach (var z in map.mapPawns.AllPawnsSpawned.ToList())
                {
                    if (z.health == null || !z.RaceProps.Humanlike) continue;
                    var fury = z.health.hediffSet.GetFirstHediffOfDef(DDefOf.VM_MartyrsFury);
                    bool want = downHere && z != m && z.Ideo == m.Ideo && Tier(z) >= 4;
                    if (want && fury == null) z.health.AddHediff(DDefOf.VM_MartyrsFury);
                    else if (!want && fury != null) z.health.RemoveHediff(fury);
                }
            }
        }

        public static void OnMessiahDied(Pawn m)
        {
            if (!S.devotionEnabled) return;
            if (DevotionGame.Inst != null)
                DevotionGame.Inst.zealotsAtDeath = FollowersOf(m.Ideo).Where(f => NeedOf(f).Tier >= 4).Select(f => f.thingIDNumber).ToList();
            var gs = DevotionGame.Inst;
            if (gs != null) { gs.lossIds.Clear(); gs.lossAmts.Clear(); gs.secondLossTick = Find.TickManager.TicksGame + 3 * 60000; }
            foreach (var f in FollowersOf(m.Ideo))
            {
                var n = NeedOf(f);
                float before = n.CurLevel;
                n.CurLevel -= n.Tier >= 4 ? S.dDeathLossZealot : S.dDeathLossOther;
                if (gs != null) { gs.lossIds.Add(f.thingIDNumber); gs.lossAmts.Add(before - n.CurLevel); }
                f.needs?.mood?.thoughts?.memories?.TryGainMemory(DDefOf.VM_MessiahDied, m);
            }
        }

        // He rose: everyone gets back exactly what his death cost them.
        public static void RestoreDeathLosses()
        {
            var g = DevotionGame.Inst; if (g == null) return;
            for (int i = 0; i < g.lossIds.Count; i++)
            {
                int id = g.lossIds[i];
                var p = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.FirstOrDefault(x => x.thingIDNumber == id);
                var n = NeedOf(p); if (n != null) n.CurLevel += g.lossAmts[i];
            }
            g.lossIds.Clear(); g.lossAmts.Clear(); g.secondLossTick = -1;
        }

        // Not risen within 3 days of death (and no rising pending): everyone loses again.
        public static void SecondLossTick(int now)
        {
            var g = DevotionGame.Inst; if (g == null || g.secondLossTick < 0 || now < g.secondLossTick) return;
            if (g.riseTick >= 0) return;                 // a Third Day is pending: wait for it
            g.secondLossTick = -1;
            var ideo = DevotionIdeo; if (ideo == null) return;
            foreach (var f in FollowersOf(ideo)) NeedOf(f).CurLevel -= S.dDeathSecondLoss;
            var gloat = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_FalseMessiahDead");
            if (gloat != null) foreach (var map in Find.Maps) foreach (var h in map.mapPawns.AllPawnsSpawned.Where(x => VT.Has(x, VT.Heretic)).ToList()) h.needs?.mood?.thoughts?.memories?.TryGainMemory(gloat);
            g.lossIds.Clear(); g.lossAmts.Clear();
            Messages.Message("The Messiah has not risen. The faithful despair.", MessageTypeDefOf.NegativeEvent);
        }

        // ---- Tithe: friendly visitors of his faith ----
        public static void TryTithe(Pawn messiah, Map map)
        {
            if (!S.titheEnabled || messiah.Faction != Faction.OfPlayer || DevotionGame.Inst == null) return;
            foreach (var v in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (v.Dead || v.Downed || !v.RaceProps.Humanlike || v.Faction == null || v.Faction == Faction.OfPlayer) continue;
                if (v.HostileTo(Faction.OfPlayer) || v.IsPrisoner || v.IsSlave) continue;
                if (v.Ideo == null || v.Ideo != messiah.Ideo) continue;
                if (v.GetTraderCaravanRole() != TraderCaravanRole.None || v.trader?.traderKind != null) continue;
                if (!v.Position.InHorDistOf(messiah.Position, S.dNearRadius)) continue;
                if (DevotionGame.Inst.AlreadyTithed(v)) continue;
                DevotionGame.Inst.MarkTithed(v);
                if (!Rand.Chance(S.titheChance)) continue;

                bool food = Rand.Chance(S.titheFoodChance);
                string what = null;
                if (food)
                {
                    var stacks = v.inventory?.innerContainer?.Where(t => t.def.IsNutritionGivingIngestible && t.def.ingestible.HumanEdible).ToList();
                    int total = stacks?.Sum(t => t.stackCount) ?? 0;
                    int toDrop = total / 2;
                    if (toDrop > 0)
                    {
                        int dropped = 0;
                        foreach (var t in stacks)
                        {
                            if (dropped >= toDrop) break;
                            int c = Mathf.Min(t.stackCount, toDrop - dropped);
                            if (v.inventory.innerContainer.TryDrop(t, v.Position, map, ThingPlaceMode.Near, c, out Thing _)) dropped += c;
                        }
                        what = "half of their food";
                    }
                    else food = false;
                }
                if (!food)
                {
                    var def = new[] { ThingDefOf.Silver, ThingDefOf.Gold, ThingDefOf.Jade }.RandomElement();
                    float value = Rand.Range(S.titheMaxValue * 0.5f, S.titheMaxValue);
                    int count = Mathf.Max(1, Mathf.FloorToInt(value / Mathf.Max(0.01f, def.BaseMarketValue)));
                    var t = ThingMaker.MakeThing(def); t.stackCount = Mathf.Min(count, def.stackLimit);
                    GenPlace.TryPlaceThing(t, v.Position, map, ThingPlaceMode.Near);
                    what = $"{t.stackCount}x {def.label}";
                }
                Messages.Message($"{v.LabelShort} offers a tithe to {messiah.LabelShort}: {what}.", v, MessageTypeDefOf.PositiveEvent);
            }
        }
    }

    public class Need_Devotion : Need
    {
        public int lastWithTick = -1;
        public int lastLovinTick = -1, interactionDay = -1, interactionsToday, gainDay = -1;
        public float gainedToday, killsToday;
        static readonly string[] Names = { "None", "Follower", "Devotee", "Disciple", "Zealot" };
        static MSettings S => MessiahMod.S;

        public Need_Devotion(Pawn p) : base(p)
        {
            threshPercents = new List<float> { 0.25f, 0.5f, 0.7f, 0.9f };
        }

        public override float MaxLevel => 100f;
        public override int GUIChangeArrow => 0;
        public int Tier => CurLevel >= 90f ? 4 : CurLevel >= 70f ? 3 : CurLevel >= 50f ? 2 : CurLevel >= 25f ? 1 : 0;
        public string TierName => Names[Tier];

        public override void SetInitialLevel() { CurLevel = 0f; }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastWithTick, "lastWithTick", -1);
            Scribe_Values.Look(ref lastLovinTick, "lastLovinTick", -1);
            Scribe_Values.Look(ref gainDay, "gainDay", -1); Scribe_Values.Look(ref gainedToday, "gainedToday", 0f); Scribe_Values.Look(ref killsToday, "killsToday", 0f);
        }

        public override string GetTipString()
        {
            string s = base.GetTipString() + "\n\nTier: " + TierName;
            if (DevotionUtil.MessiahFor(pawn) == null) s += "\n(No living Messiah: devotion is frozen.)";
            return s;
        }

        public override void NeedInterval()
        {
            if (IsFrozen || !S.devotionEnabled) return;
            var m = DevotionUtil.MessiahFor(pawn);
            if (m == null) { SyncHediff(0); return; }
            int now = Find.TickManager.TicksGame;
            if (lastWithTick < 0) lastWithTick = now;
            const float hours = 150f / 2500f;
            float mood = pawn.needs?.mood?.CurLevelPercentage ?? 0.5f;

            bool sameMap = pawn.MapHeld != null && pawn.MapHeld == m.MapHeld;
            bool together = sameMap || (pawn.GetCaravan() != null && pawn.GetCaravan() == m.GetCaravan());
            if (together) lastWithTick = now;

            // a stage 10 Machine God gives no comfort, but his followers serve his purpose regardless of mood
            bool machine = GodPassives.Is(GodType.Machine, 10) && m == Godhead.Messiah;
            if (sameMap && pawn.Spawned && m.Spawned && pawn.Position.InHorDistOf(m.Position, S.dNearRadius) && (mood >= S.dNearMoodMin || machine))
                DevotionUtil.Gain(pawn, S.dGainNearPerHour * hours, m, GainSource.Near);
            // low mood: scales from nothing at the threshold to the full loss at 0% mood
            float shepherd = VT.Has(m, VT.GoodShepherd) ? 0.5f : 1f;
            if (sameMap && !machine && mood < S.dLowMoodMax && S.dLowMoodMax > 0f)
                CurLevel -= shepherd * S.dLowMoodMaxLossPerDay * ((S.dLowMoodMax - mood) / S.dLowMoodMax) * (150f / 60000f);
            // away from him: flat loss per day after the grace period; Zealots and trauma-bonded are exempt
            if (!together && Tier < 4 && now - lastWithTick > S.dAbsenceDays * 60000f && TraumaBondUtil.BondOf(pawn) == null && !VT.Has(pawn, VT.MessianicFaith))
                CurLevel -= shepherd * S.dLossAbsencePerDay * (150f / 60000f);

            SyncHediff(Tier);
        }

        void SyncHediff(int tier)
        {
            var hs = pawn.health?.hediffSet; if (hs == null) return;
            var h = hs.GetFirstHediffOfDef(DDefOf.VM_DevotionTier);
            if (tier <= 0) { if (h != null) pawn.health.RemoveHediff(h); return; }
            if (h == null) { h = HediffMaker.MakeHediff(DDefOf.VM_DevotionTier, pawn); h.Severity = tier; pawn.health.AddHediff(h); }
            else if (Mathf.Abs(h.Severity - tier) > 0.01f) h.Severity = tier;
        }

        public override void OnNeedRemoved()
        {
            base.OnNeedRemoved();
            if (DevotionGame.Inst != null && Tier > 0) DevotionGame.Inst.recentTier[pawn.thingIDNumber] = Tier;
            var h = pawn.health?.hediffSet?.GetFirstHediffOfDef(DDefOf.VM_DevotionTier);
            if (h != null) pawn.health.RemoveHediff(h);
        }
    }

    public class ThoughtWorker_Devotion : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (GodPassives.Is(GodType.Machine, 10)) return ThoughtState.Inactive; // the emotionless machine gives no comfort
            int t = DevotionUtil.Tier(p);
            return t > 0 ? ThoughtState.ActiveAtStage(t - 1) : ThoughtState.Inactive;
        }
    }

    // ---------------- Patches ----------------
    [HarmonyPatch(typeof(Pawn_NeedsTracker), "ShouldHaveNeed")]
    public static class Patch_ShouldHaveNeed
    {
        public static void Postfix(NeedDef nd, Pawn ___pawn, ref bool __result)
        {
            if (nd != DDefOf.VM_Devotion) return;
            var p = ___pawn;
            __result = false;
            // During save loading the world/faction manager does not exist yet; the need is added on the next refresh.
            if (Current.Game?.World?.factionManager == null || Find.IdeoManager == null || DevotionGame.Inst == null) return;
            if (MessiahMod.S == null || !MessiahMod.S.devotionEnabled || p?.RaceProps == null) return;
            __result = p.RaceProps.Humanlike && !MessiahUtil.IsMessiah(p)
                && (p.Faction == Faction.OfPlayer || p.IsPrisonerOfColony || p.IsSlaveOfColony)
                && p.Ideo != null && p.Ideo == DevotionUtil.DevotionIdeo;
        }
    }

    [HarmonyPatch(typeof(Pawn_InteractionsTracker), nameof(Pawn_InteractionsTracker.SocialFightChance))]
    public static class Patch_NoFightWithHim
    {
        public static void Postfix(Pawn ___pawn, Pawn initiator, ref float __result)
        {
            if (__result <= 0f) return;
            if ((MessiahUtil.IsMessiah(initiator) && DevotionUtil.Tier(___pawn) >= 2) ||
                (MessiahUtil.IsMessiah(___pawn) && DevotionUtil.Tier(initiator) >= 2)) __result = 0f;
        }
    }

    [HarmonyPatch(typeof(PrisonBreakUtility), nameof(PrisonBreakUtility.CanParticipateInPrisonBreak))]
    public static class Patch_NoPrisonBreak
    {
        public static void Postfix(Pawn pawn, ref bool __result) { if (__result && DevotionUtil.Tier(pawn) >= 3) __result = false; }
    }

    [HarmonyPatch(typeof(SlaveRebellionUtility), nameof(SlaveRebellionUtility.CanParticipateInSlaveRebellion))]
    public static class Patch_NoSlaveRebellion
    {
        public static void Postfix(Pawn pawn, ref bool __result) { if (__result && DevotionUtil.Tier(pawn) >= 3) __result = false; }
    }

    // Zealot: +10% shooting hit chance
    [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitFactorFromShooter))]
    public static class Patch_ZealotAim
    {
        // Runs first so Yayo's Combat, which recalculates this value in its own postfix, counts the bonus once and not twice.
        [HarmonyPriority(Priority.First)]
        public static void Postfix(Thing caster, ref float __result)
        {
            if (caster is Pawn p && DevotionUtil.Tier(p) >= 4) __result = Mathf.Min(1f, __result + MessiahMod.S.zealotAim);
        }
    }

    // Melee: final hit / dodge chances (the stats themselves are scores run through a curve,
    // so flat offsets there barely move the result). Zealot +10 / +5 points, Martyr's Fury +20 / +20.
    public static class MeleeBonus
    {
        public static float Hit(Pawn p) { if (p == null) return 0f; float b = DevotionUtil.Tier(p) >= 4 ? 0.10f : 0f; if (p.health?.hediffSet?.HasHediff(DDefOf.VM_MartyrsFury) == true) b += 0.20f; return b; }
        public static float Dodge(Pawn p) { if (p == null) return 0f; float b = DevotionUtil.Tier(p) >= 4 ? 0.05f : 0f; if (p.health?.hediffSet?.HasHediff(DDefOf.VM_MartyrsFury) == true) b += 0.20f; return b; }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
    public static class Patch_ZealotMeleeHit
    {
        public static void Postfix(Verb_MeleeAttack __instance, ref float __result)
        { if (__result < 1f) __result = Mathf.Min(1f, __result + MeleeBonus.Hit(__instance.CasterPawn)); }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetDodgeChance")]
    public static class Patch_ZealotDodge
    {
        public static void Postfix(LocalTargetInfo target, ref float __result)
        { if (__result > 0f && target.Thing is Pawn p) __result = Mathf.Min(0.95f, __result + MeleeBonus.Dodge(p)); }
    }

    // Ritual or speech he leads: +devotion for everyone who attended
    [HarmonyPatch(typeof(LordJob_Ritual), nameof(LordJob_Ritual.ApplyOutcome))]
    public static class Patch_RitualDevotion
    {
        public static void Postfix(LordJob_Ritual __instance, bool cancelled)
        {
            if (cancelled) return;
            var org = __instance.Organizer;
            if (org == null || !MessiahUtil.IsMessiah(org)) return;
            foreach (var p in __instance.PawnsToCountTowardsPresence.ToList())
                if (p != org) DevotionUtil.Gain(p, MessiahMod.S.dGainRitual, org, GainSource.Ritual);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_MessiahDeath
    {
        public static void Prefix(Pawn __instance, out bool __state) { __state = !__instance.Dead && MessiahUtil.IsMessiah(__instance); }
        public static void Postfix(Pawn __instance, bool __state)
        {
            if (!__state || !__instance.Dead) return;
            Succession.NotifyDied(__instance);
            DevotionUtil.OnMessiahDied(__instance);
            DevotionUtil.RefreshCache(true);
        }
    }

    // The Messiah kills an enemy: every follower on that map gains (own daily kill cap, outside the normal cap).
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_MessiahKill
    {
        public static void Prefix(Pawn __instance, DamageInfo? dinfo, out Pawn __state)
        {
            __state = null;
            try
            {
                var killer = dinfo?.Instigator as Pawn;
                if (killer != null && !__instance.Dead && killer != __instance && MessiahUtil.IsMessiah(killer)
                    && killer.Faction == Faction.OfPlayer && __instance.HostileTo(Faction.OfPlayer)) __state = killer;
            }
            catch { }
        }
        public static void Postfix(Pawn __instance, Pawn __state)
        {
            if (__state == null || !__instance.Dead || __state.MapHeld == null) return;
            foreach (var f in __state.MapHeld.mapPawns.AllPawnsSpawned.ToList())
                if (f != __state && f.Ideo == __state.Ideo) DevotionUtil.Gain(f, MessiahMod.S.dGainKill, __state, GainSource.Kill);
        }
    }
}
