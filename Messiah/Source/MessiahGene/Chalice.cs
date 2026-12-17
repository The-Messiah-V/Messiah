using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace MessiahGene
{
    public class ChaliceState : IExposable
    {
        public const int None = 0, AtTemple = 1, Owned = 2, Held = 3;
        public int stage;
        public bool everOwned;
        public bool located;            // "located" wording (cheat without chalice / no thief settlement)
        public Thing thing;             // the chalice while it is on a map / in a caravan
        public Thing held;              // the chalice while a faction holds it off-map
        public Faction holder;
        public Quest quest;
        public int cooldownUntil = -1;
        public int lastRollDay = -1, rollStartDay = -1;
        public Settlement settlement;   // a stolen chalice is kept inside this settlement

        public void ExposeData()
        {
            Scribe_Values.Look(ref stage, "stage");
            Scribe_Values.Look(ref everOwned, "everOwned");
            Scribe_Values.Look(ref located, "located");
            Scribe_Deep.Look(ref held, "held");
            if (held == null) Scribe_References.Look(ref thing, "thing");
            Scribe_References.Look(ref holder, "holder");
            Scribe_References.Look(ref quest, "quest");
            Scribe_Values.Look(ref cooldownUntil, "cooldownUntil", -1);
            Scribe_Values.Look(ref lastRollDay, "lastRollDay", -1);
            Scribe_Values.Look(ref rollStartDay, "rollStartDay", -1);
            Scribe_References.Look(ref settlement, "settlement");
        }
    }

    public static class ChaliceUtil
    {
        static MSettings S => MessiahMod.S;
        static ChaliceState C => DevotionGame.Inst?.chalice;
        const int Day = 60000;

        // ---------- making / anointing ----------
        public static Thing MakeChalice()
        {
            Ideo ideo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
            if (ModsConfig.IdeologyActive && ideo != null)
            {
                try
                {
                    var precept = ideo.PreceptsListForReading.OfType<Precept_Relic>().FirstOrDefault(r => r.ThingDef == DDefOf.VM_Chalice);
                    if (precept == null)
                    {
                        precept = (Precept_Relic)PreceptMaker.MakePrecept(PreceptDefOf.IdeoRelic);
                        ideo.AddPrecept(precept, true);          // add first: setting the thing needs the precept to belong to the faith
                        precept.ThingDef = DDefOf.VM_Chalice;
                    }
                    return precept.GenerateRelic();
                }
                catch (System.Exception e) { Log.Warning("[Messiah] Could not make the chalice a relic, using a plain chalice: " + e.Message); }
            }
            return ThingMaker.MakeThing(DDefOf.VM_Chalice);
        }

        public static void Anoint(Pawn p, bool fromChalice)
        {
            if (p?.genes == null) return;
            if (!Succession.HasGene(p)) p.genes.AddGene(MDefOf.VM_Messiah, false);
            Succession.SetPrimary(p);
            if (!fromChalice || p.MapHeld == null) return;
            foreach (var w in p.MapHeld.mapPawns.AllPawnsSpawned.ToList())
            {
                if (w == p || w.Ideo != p.Ideo || !w.Position.InHorDistOf(p.PositionHeld, 12f)) continue;
                DevotionUtil.Gain(w, S.chaliceAttendDevotion, p, GainSource.OneTime);
                w.needs?.mood?.thoughts?.memories?.TryGainMemory(DDefOf.VM_HeHasRisen, p);
            }
            Find.LetterStack.ReceiveLetter("The Messiah is anointed", $"{p.LabelShort} has drunk from the chalice and is now the Messiah.", LetterDefOf.PositiveEvent, p);
        }

        // Dev shortcut: drop the Chalice next to the selected colonist (or in the middle of the current map).
        public static void CheatGiveChalice()
        {
            var c = C; var map = Find.CurrentMap;
            if (c == null || map == null) { Messages.Message("Load a game first.", MessageTypeDefOf.RejectInput, false); return; }
            if (c.thing != null && !c.thing.Destroyed)
            { Messages.Message("You already have the Chalice.", c.thing, MessageTypeDefOf.RejectInput, false); return; }
            var p = Find.Selector?.SingleSelectedThing as Pawn;
            IntVec3 at = (p != null && p.Spawned && p.Map == map) ? p.Position : map.Center;
            var t = c.held ?? MakeChalice();
            c.held = null; c.holder = null; c.settlement = null;
            GenPlace.TryPlaceThing(t, at, map, ThingPlaceMode.Near);
            bool first = !c.everOwned;
            c.thing = t; c.stage = ChaliceState.Owned; c.everOwned = true; c.located = true; c.cooldownUntil = -1;
            AcquiredLetter(t, first);
        }

        // Dev shortcut: start the Chalice quest right now.
        public static void CheatStartQuest()
        {
            var c = C;
            if (c == null || Find.World == null) { Messages.Message("Load a game first.", MessageTypeDefOf.RejectInput, false); return; }
            if (c.thing != null && !c.thing.Destroyed) { Messages.Message("You already have the Chalice.", c.thing, MessageTypeDefOf.RejectInput, false); return; }
            if (c.quest != null && (c.quest.State == QuestState.NotYetAccepted || c.quest.State == QuestState.Ongoing))
            { Messages.Message("A Chalice quest is already running. Check the Quests tab.", MessageTypeDefOf.RejectInput, false); return; }
            c.quest = null; c.cooldownUntil = -1; c.rollStartDay = -1;
            if (c.stage == ChaliceState.Held && c.held != null) TryStartHeld();
            else { c.stage = ChaliceState.None; TryStartTemple(); }
            if (c.quest == null) Messages.Message("Could not start the Chalice quest right now (no suitable place was found).", MessageTypeDefOf.RejectInput, false);
        }

        // A letter with a jump button so nobody can miss the Chalice.
        public static void AcquiredLetter(Thing t, bool first)
        {
            string title = first ? "The Chalice of the Messiah" : "The Chalice is back";
            string text = (first ? "You have the Chalice of the Messiah. " : "The Chalice of the Messiah is back in your hands. ")
                + "Whoever drinks from it becomes the Messiah, the living god of your faith.\n\n"
                + "How to use it: select the pawn you want, then right click the Chalice and pick Drink from the chalice.\n\n"
                + "Who can drink: it only works when there is no living Messiah and no heir has woken up. If your faith has a leader, only the leader can drink. If it has no leader, any adult believer can.\n\n"
                + "Everyone who watches the anointing gains devotion. The Chalice can't be damaged or destroyed, and if someone steals it you can track it down and take it back.";
            Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.PositiveEvent, new LookTargets(t));
        }

        // ---------- theft ----------
        public static void CheckCarriedOff(Pawn p)
        {
            var c = C; if (c?.thing == null || p == null || p.Faction == Faction.OfPlayer) return;
            Thing t = c.thing;
            bool carried = p.carryTracker?.CarriedThing == t || (p.inventory?.innerContainer?.Contains(t) ?? false);
            if (!carried) return;
            t.holdingOwner?.Remove(t);
            c.held = t; c.thing = null; c.stage = ChaliceState.Held; c.located = false;
            c.holder = p.Faction; c.cooldownUntil = -1;
            if (c.quest != null && c.quest.State == QuestState.Ongoing) c.quest.End(QuestEndOutcome.Fail, false);
            c.quest = null;

        }

        // ---------- per-tick bookkeeping ----------
        public static void Tick(int now)
        {
            var c = C; if (c == null || now % 250 != 0 || !S.chaliceEnabled) return;
            int day = now / Day;

            if (c.quest != null)
            {
                // Declined (dismissed) before the chalice was won: end it, cooldown, then the build-up restarts.
                if (c.quest.dismissed && c.stage != ChaliceState.Owned && (c.quest.State == QuestState.NotYetAccepted || c.quest.State == QuestState.Ongoing))
                {
                    c.quest.End(QuestEndOutcome.Unknown, false);
                    c.quest = null;
                    c.cooldownUntil = now + Mathf.RoundToInt(S.questCooldownYears * 60f * Day);
                    c.rollStartDay = -1;
                    if (c.stage == ChaliceState.AtTemple) c.stage = ChaliceState.None;
                    Messages.Message("The trail of the Chalice goes cold. Perhaps it will surface again in time.", MessageTypeDefOf.NeutralEvent, false);
                }
                // Ended some other way (e.g. its world object vanished): offer it again, no penalty.
                else if (c.quest.State != QuestState.NotYetAccepted && c.quest.State != QuestState.Ongoing)
                {
                    if (c.quest.State != QuestState.EndedSuccess && c.stage == ChaliceState.AtTemple) c.stage = ChaliceState.None;
                    c.quest = null;
                }
            }

            // chalice on a map / in a caravan
            if (c.thing != null)
            {
                if (c.thing.Destroyed)
                {
                    // its map was discarded (you left without it): nothing is lost, it will be there next visit
                    c.thing = null;
                    if (c.stage == ChaliceState.Held) c.held = MakeChalice();
                }
                else if (InPlayerHands(c.thing) && c.stage != ChaliceState.Owned)
                {
                    bool first = !c.everOwned;
                    c.stage = ChaliceState.Owned; c.everOwned = true; c.holder = null; c.located = false; c.settlement = null;
                    EndQuest(QuestEndOutcome.Success);
                    AcquiredLetter(c.thing, first);
                }
            }

            // a stolen chalice whose settlement is gone: it is moved to another settlement
            if (c.stage == ChaliceState.Held && c.settlement != null && c.settlement.Destroyed && c.thing == null)
            {
                c.settlement = null;
                if (c.quest != null && (c.quest.State == QuestState.NotYetAccepted || c.quest.State == QuestState.Ongoing)) c.quest.End(QuestEndOutcome.Unknown, false);
                c.quest = null;
            }

            if (c.quest != null || now < c.cooldownUntil) return;

            if (c.stage == ChaliceState.Held && c.held != null) { TryStartHeld(); return; }

            // temple: chance starts at 0% and grows each day up to the cap
            if (c.stage == ChaliceState.None && !c.everOwned && day != c.lastRollDay)
            {
                c.lastRollDay = day;
                if (c.rollStartDay < 0) c.rollStartDay = day;
                float chance = Mathf.Min(S.questChanceMax, S.questRampPerDay * (day - c.rollStartDay));
                if (Rand.Chance(chance)) { TryStartTemple(); if (c.quest != null || c.stage != ChaliceState.None) c.rollStartDay = -1; }
            }
        }

        static void EndQuest(QuestEndOutcome o)
        {
            var c = C;
            if (c.quest != null && (c.quest.State == QuestState.Ongoing || c.quest.State == QuestState.NotYetAccepted)) c.quest.End(o);
            if (o == QuestEndOutcome.Success) c.quest = null;
        }

        static bool InPlayerHands(Thing t)
        {
            if (t.MapHeld != null && t.MapHeld.IsPlayerHome) return true;
            var holderPawn = (t.ParentHolder as Pawn_InventoryTracker)?.pawn ?? (t.ParentHolder as Pawn_CarryTracker)?.pawn;
            if (holderPawn != null && holderPawn.Faction == Faction.OfPlayer && (holderPawn.GetCaravan() != null || holderPawn.MapHeld?.IsPlayerHome == true)) return true;
            return false;
        }

        static void Announce(Quest q, string gold, string title, string text, LookTargets look)
        {
            Find.TickManager.Pause();
            Messages.Message(gold, look, MessageTypeDefOf.PositiveEvent, false);
            Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.PositiveEvent, look, null, q);
        }

        public static void TryStartTemple()
        {
            // No Anomaly, or no room for the temple even 32 tiles out: use the guarded camp instead.
            if (!ModsConfig.AnomalyActive || !QuestNode_Root_ChaliceTemple.FindTile(out _)) { var c = C; c.held = MakeChalice(); c.stage = ChaliceState.Held; c.located = true; TryStartHeld(); return; }
            var slate = new Slate();
            slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(Find.World));
            var q = QuestUtility.GenerateQuestAndMakeAvailable(DDefOf.VM_Quest_ChaliceTemple, slate);
            if (q == null) return;
            C.quest = q;
            Announce(q, "A rumor of the Chalice has reached your colony.", "Whispers of the Chalice", Lore.Temple, new LookTargets(slate.Get<Site>("site")));
        }

        // Located (cheat / no Anomaly): a guarded camp. Stolen: inside the thief's own settlement.
        public static void TryStartHeld()
        {
            var c = C;
            var s = PickSettlement(c.holder);
            if (s == null) return;
            c.holder = s.Faction;
            var slate = new Slate();
            slate.Set("settlement", s);
            slate.Set("holderFaction", s.Faction);
            if (c.located)
            {
                slate.Set("points", Mathf.Clamp(StorytellerUtility.DefaultThreatPointsNow(Find.World) * 0.6f, 300f, 2500f));
                var q = QuestUtility.GenerateQuestAndMakeAvailable(DDefOf.VM_Quest_ChaliceCamp, slate);
                if (q == null) return;
                c.quest = q;
                Announce(q, "The Chalice of the Messiah has been found.", "The Chalice Is Found", Lore.Located(s.Faction), new LookTargets(slate.Get<Site>("site")));
            }
            else
            {
                c.settlement = s;
                var q = QuestUtility.GenerateQuestAndMakeAvailable(DefDatabase<QuestScriptDef>.GetNamed("VM_Quest_ChaliceSettlement"), slate);
                if (q == null) return;
                c.quest = q;
                Announce(q, "The Chalice has been taken.", "The Chalice Is Stolen", Lore.Stolen(s.Faction, s), new LookTargets(s));
            }
        }

        // For the cheat (old name)
        public static void TryStartCamp() => TryStartHeld();

        // The thief's nearest settlement; otherwise, of the 5 nearest settlements (plus ties), the one whose faction likes you least.
        static Settlement PickSettlement(Faction thief)
        {
            var home = Find.AnyPlayerHomeMap?.Tile ?? PlanetTile.Invalid;
            if (!home.Valid) return null;
            var all = Find.WorldObjects.Settlements
                .Where(x => x.Faction != null && !x.Faction.IsPlayer && !x.Faction.def.hidden && x.Faction.def.humanlikeFaction)
                .Select(x => new { s = x, d = Find.WorldGrid.ApproxDistanceInTiles(home, x.Tile) })
                .OrderBy(x => x.d).ToList();
            if (all.Count == 0) return null;
            if (thief != null)
            {
                var own = all.FirstOrDefault(x => x.s.Faction == thief);
                if (own != null) return own.s;
            }
            int n = Mathf.Min(5, all.Count);
            float cutoff = all[n - 1].d;
            var near = all.Where(x => x.d <= cutoff + 0.01f).Select(x => x.s).ToList();
            return near.OrderBy(x => x.Faction.GoodwillWith(Faction.OfPlayer)).First();
        }

        public static void PlaceInMap(Thing t, Map map)
        {
            IntVec3 c = map.Center;
            if (!CellFinder.TryFindRandomCellNear(map.Center, map, 40, x => x.Standable(map) && x.Roofed(map) && x.GetRoom(map) != null && !x.GetRoom(map).PsychologicallyOutdoors, out c))
                CellFinder.TryFindRandomCellNear(map.Center, map, 10, x => x.Standable(map), out c);
            GenPlace.TryPlaceThing(t, c, map, ThingPlaceMode.Near);
        }

        public static void Notify_MapGenerated(Map map, MapParent parent)
        {
            var c = C;
            if (c == null || c.stage != ChaliceState.Held || c.located || c.settlement == null || parent != c.settlement) return;
            var t = TakeHeldForMap(); if (t != null) PlaceInMap(t, map);
        }

        // Hand the held chalice to a newly generated camp map.
        public static Thing TakeHeldForMap()
        {
            var c = C; if (c?.held == null) return null;
            var t = c.held; c.held = null; c.thing = t;
            return t;
        }

        public static Thing MakeForTemple()
        {
            var c = C; if (c == null) return null;
            var t = MakeChalice(); c.thing = t; c.stage = ChaliceState.AtTemple;
            return t;
        }
    }

    // ---------- Drinking ----------
    public class CompUseEffect_DrinkChalice : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (Succession.Blocked) return "Only one Messiah may live at a time.";
            if (p.Faction != Faction.OfPlayer || p.IsSlave || p.ageTracker.AgeBiologicalYears < AgeGate.MinAge) return "Must be an adult colonist (18+).";
            if (ModsConfig.IdeologyActive && p.Ideo != null)
            {
                var leaderRole = p.Ideo.RolesListForReading.FirstOrDefault(r => r.def == PreceptDefOf.IdeoRole_Leader);
                var leader = leaderRole?.ChosenPawnSingle();
                if (leader != null && !leader.Dead && leader != p) return $"Only the leader ({leader.LabelShort}) may drink.";
            }
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            if (Succession.Blocked) return;
            ChaliceUtil.Anoint(usedBy, true);
        }
    }

    // ---------- Quests ----------
    // The site goes on the world map the moment the quest appears, so the letter and the Quests tab can both jump to it.
    public static class ChaliceSiteUtil
    {
        public static void Place(Quest quest, Site site)
        {
            if (!site.Spawned) Find.WorldObjects.Add(site);
            quest.AddPart(new QuestPart_ChaliceSite { site = site });
        }
    }

    public class QuestPart_ChaliceSite : QuestPart
    {
        public WorldObject site;

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                foreach (var t in base.QuestLookTargets) yield return t;
                if (site != null && site.Spawned) yield return site;
            }
        }

        // Quest over and nobody is there: take the marker off the map.
        public override void Cleanup()
        {
            base.Cleanup();
            if (site != null && site.Spawned && !site.Destroyed && !(site is MapParent mp && mp.HasMap)) site.Destroy();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref site, "site");
        }
    }
    public class QuestNode_Root_ChaliceTemple : QuestNode
    {
        // Within 8 tiles of the colony if there is room, otherwise as close as possible: 12, 24, then 32 tiles.
        public static bool FindTile(out PlanetTile tile)
        {
            foreach (int max in new[] { 8, 12, 24, 32 })
                if (TileFinder.TryFindNewSiteTile(out tile, 2, max)) return true;
            tile = PlanetTile.Invalid;
            return false;
        }

        protected override bool TestRunInt(Slate slate) => ModsConfig.AnomalyActive && FindTile(out _);

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest; Slate slate = QuestGen.slate;
            float points = slate.Get("points", 500f);
            FindTile(out PlanetTile tile);
            Faction horax = Find.FactionManager.FirstFactionOfDef(FactionDefOf.HoraxCult);
            if (horax == null)
            {
                horax = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(FactionDefOf.HoraxCult));
                Find.FactionManager.Add(horax);
            }
            var parms = new SitePartParams { points = points, threatPoints = points };
            Site site = QuestGen_Sites.GenerateSite(Gen.YieldSingle(new SitePartDefWithParams(DDefOf.VM_ChaliceTemple, parms)), tile, horax);
            ChaliceSiteUtil.Place(quest, site);
            slate.Set("site", site);
            slate.Set("horax", horax);
        }
    }

    public class QuestNode_Root_ChaliceCamp : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => slate.Get<Settlement>("settlement") != null;

        protected override void RunInt()
        {
            Quest quest = QuestGen.quest; Slate slate = QuestGen.slate;
            var s = slate.Get<Settlement>("settlement");
            float points = slate.Get("points", 500f);
            if (!TileFinder.TryFindPassableTileWithTraversalDistance(s.Tile, 1, 4, out PlanetTile tile, t => !Find.WorldObjects.AnyWorldObjectAt(t)))
                TileFinder.TryFindNewSiteTile(out tile, s.Tile, 1, 6);
            var parts = new List<SitePartDefWithParams>
            {
                new SitePartDefWithParams(DefDatabase<SitePartDef>.GetNamed("Outpost"), new SitePartParams { points = points, threatPoints = points }),
                new SitePartDefWithParams(DDefOf.VM_ChaliceStash, new SitePartParams())
            };
            Site site = QuestGen_Sites.GenerateSite(parts, tile, s.Faction);
            ChaliceSiteUtil.Place(quest, site);
            slate.Set("site", site);
            slate.Set("holderFaction", s.Faction);
            slate.Set("verb", slate.Get("located", false) ? "has been located" : "has been tracked down");
        }
    }

    // ---------- Map generation ----------
    public class GenStep_ChaliceStash : GenStep
    {
        public override int SeedPart => 74120913;
        public override void Generate(Map map, GenStepParams parms)
        {
            var t = ChaliceUtil.TakeHeldForMap(); if (t == null) return;
            ChaliceUtil.PlaceInMap(t, map);
        }
    }

    public class GenStep_ChaliceTemple : GenStep
    {
        public override int SeedPart => 88231407;
        static MSettings S => MessiahMod.S;

        public override void Generate(Map map, GenStepParams parms)
        {
            Faction horax = map.ParentFaction ?? Find.FactionManager.FirstFactionOfDef(FactionDefOf.HoraxCult);
            IntVec3 center = map.Center;
            CellFinder.TryFindRandomCellNear(map.Center, map, 12, x => x.Standable(map) && !x.Roofed(map) && x.GetTerrain(map).affordances?.Contains(TerrainAffordanceDefOf.Heavy) == true, out center);
            BuildTemple(map, center);

            var chalice = ChaliceUtil.MakeForTemple();
            if (chalice != null) GenPlace.TryPlaceThing(chalice, center, map, ThingPlaceMode.Near);

            // Threat check: home threat points and the gear of whoever is arriving
            float points = Find.AnyPlayerHomeMap != null ? StorytellerUtility.DefaultThreatPointsNow(Find.AnyPlayerHomeMap) : 500f;
            TechLevel tech = TechLevel.Neolithic;
            foreach (var car in Find.WorldObjects.Caravans.Where(x => x.IsPlayerControlled && x.Tile == map.Tile))
                foreach (var p in car.PawnsListForReading) tech = Max(tech, GearTech(p));
            if (tech == TechLevel.Neolithic)
                foreach (var p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists) tech = Max(tech, GearTech(p));
            bool strong = points >= S.wardenStrongPoints || tech >= TechLevel.Spacer;

            var kUnder = DefDatabase<PawnKindDef>.GetNamedSilentFail("Horaxian_Underthrall");
            var kGun = DefDatabase<PawnKindDef>.GetNamedSilentFail("Horaxian_Gunner");
            var kHigh = DefDatabase<PawnKindDef>.GetNamedSilentFail("Horaxian_Highthrall");
            var guards = new List<PawnKindDef>();
            if (!strong)
            {
                int extra = Mathf.Max(0, (PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Count - 6) / 3);
                for (int i = 0; i < 4 + extra; i++) guards.Add(kUnder);
                guards.Add(kGun);
            }
            else
            {
                float budget = points * 0.25f, spent = 0f;
                while (spent < budget && guards.Count < 20)
                {
                    var k = Rand.Bool ? kUnder : kGun; guards.Add(k); spent += k?.combatPower ?? 60f;
                }
            }

            var lordPawns = new List<Pawn>();
            foreach (var k in guards.Where(k => k != null))
            {
                var g = PawnGenerator.GeneratePawn(k, horax);
                if (CellFinder.TryFindRandomCellNear(center, map, 9, x => x.Standable(map), out IntVec3 at)) { GenSpawn.Spawn(g, at, map); lordPawns.Add(g); }
            }
            if (kHigh != null)
            {
                var w = PawnGenerator.GeneratePawn(kHigh, horax);
                MakeWarden(w, strong);
                GenSpawn.Spawn(w, CellFinder.RandomClosewalkCellNear(center, map, 2), map);
                lordPawns.Add(w);
            }
            if (lordPawns.Count > 0)
                LordMaker.MakeNewLord(horax, new LordJob_DefendPoint(center, 8f, 14f), map, lordPawns);
        }

        static TechLevel Max(TechLevel a, TechLevel b) => (int)a >= (int)b ? a : b;

        static TechLevel GearTech(Pawn p)
        {
            TechLevel t = TechLevel.Neolithic;
            if (p.equipment?.Primary != null) t = Max(t, p.equipment.Primary.def.techLevel);
            if (p.apparel != null) foreach (var a in p.apparel.WornApparel) t = Max(t, a.def.techLevel);
            return t;
        }

        static void MakeWarden(Pawn w, bool strong)
        {
            if (w.Name is NameTriple n) w.Name = new NameTriple(n.First, "Chalice Warden", n.Last);
            else w.Name = new NameSingle("Chalice Warden");
            if (strong) return; // the real Highthrall, as the cult made him

            // Medieval-balanced Warden: horaxian gladius, no metalblood, keeps death refusal
            w.equipment?.DestroyAllEquipment();
            var gdef = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Gladius");
            if (gdef != null)
            {
                var g = (ThingWithComps)ThingMaker.MakeThing(gdef, ThingDefOf.Steel);
                g.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Good, ArtGenerationContext.Outsider);
                var style = DefDatabase<ThingStyleDef>.GetNamedSilentFail("Horaxian_Gladius");
                if (style != null) g.StyleDef = style;
                w.equipment.AddEquipment(g);
            }
            var mb = DefDatabase<HediffDef>.GetNamedSilentFail("Metalblood");
            var h = mb != null ? w.health.hediffSet.GetFirstHediffOfDef(mb) : null;
            if (h != null) w.health.RemoveHediff(h);
            var melee = w.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null && melee.Level < 12) melee.Level = 12;
        }

        static void BuildTemple(Map map, IntVec3 c)
        {
            var rect = CellRect.CenteredOn(c, 6, 5).ClipInsideMap(map);
            var floor = DefDatabase<TerrainDef>.GetNamedSilentFail("TileGranite");
            foreach (var cell in rect.ExpandedBy(1).ClipInsideMap(map))
                foreach (var t in cell.GetThingList(map).ToList())
                    if (t.def.destroyable && !(t is Pawn)) t.Destroy();
            foreach (var cell in rect)
            {
                if (floor != null) map.terrainGrid.SetTerrain(cell, floor);
                bool edge = cell.x == rect.minX || cell.x == rect.maxX || cell.z == rect.minZ || cell.z == rect.maxZ;
                if (!edge) { map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed); continue; }
                bool door = cell.z == rect.minZ && cell.x == rect.CenterCell.x;
                var def = door ? ThingDefOf.Door : ThingDefOf.Wall;
                var b = ThingMaker.MakeThing(def, ThingDefOf.BlocksGranite);
                b.SetFaction(map.ParentFaction);
                GenSpawn.Spawn(b, cell, map);
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
            }
        }
    }

    public class QuestNode_Root_ChaliceSettlement : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => slate.Get<Settlement>("settlement") != null;
        protected override void RunInt() { }
    }

    // Chalice sites stay on the world map until the chalice is won, even if you leave.
    [HarmonyLib.HarmonyPatch(typeof(Site), nameof(Site.ShouldRemoveMapNow))]
    public static class Patch_KeepChaliceSite
    {
        public static void Postfix(Site __instance, ref bool alsoRemoveWorldObject)
        {
            var c = DevotionGame.Inst?.chalice;
            if (c == null || c.stage == ChaliceState.Owned) return;
            if (__instance.parts.Any(p => p.def == DDefOf.VM_ChaliceTemple || p.def == DDefOf.VM_ChaliceStash)) alsoRemoveWorldObject = false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap))]
    public static class Patch_StolenChaliceInSettlement
    {
        public static void Postfix(Map __result, MapParent parent)
        {
            try { if (__result != null) ChaliceUtil.Notify_MapGenerated(__result, parent); }
            catch (System.Exception e) { Log.Warning("[Messiah] " + e.Message); }
        }
    }

    public static class Lore
    {
        public const string Temple =
            "A half-starved pilgrim staggered into the colony at dusk, clutching a strip of cloth stained with old wine. Before the fever took his voice, he spoke of a stone temple in the wilds where hooded figures chant to something that is not there, and of a golden cup set upon their altar.\n\n" +
            "\"They do not drink from it,\" he whispered. \"They are afraid to. But they will not let anyone else near it. The one who guards it does not sleep, and does not stay dead.\"\n\n" +
            "Your people know the old stories. Whoever drinks from the Chalice of the Messiah is reborn as the living god of their faith.\n\n" +
            "The temple is marked on your map. It will wait for you.";

        public static string Located(Faction f) =>
            $"A trader passing through spoke too freely over a shared meal. {f.Name} have something they guard more closely than their own leaders: a golden chalice, older than any of their banners, kept under watch at a camp near one of their settlements.\n\n" +
            "They do not know what it is. They only know that men will pay, and fight, for it.\n\n" +
            "Your faithful know exactly what it is: the Chalice of the Messiah. It must not stay in unbelieving hands.\n\n" +
            "The camp is marked on your map. They are not going anywhere.";

        public static string Stolen(Faction f, Settlement s) =>
            $"The Chalice of the Messiah is gone, carried off by {f.Name}. Scouts followed the trail to {s.LabelCap}, where it now sits behind their walls.\n\n" +
            "The faithful are restless. Every day the Chalice sits among strangers is a day their faith is mocked.\n\n" +
            "The settlement is marked on your map.";
    }
}
