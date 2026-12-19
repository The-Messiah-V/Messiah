using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using System;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // Dev tools for recording showcase clips: a fresh human Messiah alone on screen, then the full transformation.
    public class ShowcaseGC : GameComponent
    {
        public static int ascendAt = -1; public static GodType pending;
        public static int growNext = -1, growStage;
        public static List<Ability> casts = new List<Ability>(); public static int castNext = -1;
        public ShowcaseGC(Game g) { }
        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (growNext >= 0 && now >= growNext) Showcase.GrowStep();
            if (castNext >= 0 && now >= castNext) Showcase.CastStep();
            if (ascendAt < 0 || Find.TickManager.TicksGame < ascendAt) return;
            ascendAt = -1;
            var m = Godhead.Messiah; if (m == null) return;
            var G = GodheadGame.Inst; G.faith = Mathf.Max(G.faith, Godhead.Thresholds[9]);
            Godhead.Ascend(m, pending, false);
            m.Rotation = Rot4.South; m.Drawer.renderer.SetAllGraphicsDirty();
        }
    }

    public static class Showcase
    {
        public static float CamSize = 6f;

        static void Stage(Pawn m)
        {
            if (m.drafter != null) m.drafter.Drafted = true;
            m.jobs?.StopAll();
            if (m.apparel != null) foreach (var ap in m.apparel.WornApparel.ToList()) m.apparel.Remove(ap);
            if (m.equipment != null) m.equipment.DestroyAllEquipment();
            m.Rotation = Rot4.South; m.Drawer.renderer.SetAllGraphicsDirty();
            Find.Selector.ClearSelection();
            Find.CameraDriver.SetRootPosAndSize(m.DrawPos, CamSize);
        }

        // A reachable, unfogged cell well out of frame.
        static IntVec3 Away(IntVec3 c, Map map)
        {
            for (int r = 22; r < 60; r += 4)
                if (CellFinder.TryFindRandomCellNear(c, map, r, x => x.Standable(map) && !x.Fogged(map) && !x.InHorDistOf(c, 18f) && map.reachability.CanReach(c, x, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors)), out var to)) return to;
            return c;
        }

        // A clean dark slate floor around her: no plants, rocks or items.
        static void BuildStage(IntVec3 c, Map map)
        {
            var floor = DefDatabase<TerrainDef>.GetNamedSilentFail("FlagstoneSlate");
            foreach (var cell in CellRect.CenteredOn(c, 9).ClipInsideMap(map))
            {
                foreach (var t in cell.GetThingList(map).ToList()) if (!(t is Pawn) && t.def.destroyable) t.Destroy();
                if (floor != null && !cell.Impassable(map)) map.terrainGrid.SetTerrain(cell, floor);
                map.roofGrid.SetRoof(cell, null);
            }
        }

        // Everyone else steps well out of frame and waits there.
        static void ClearStage(Pawn m)
        {
            var map = m.Map; IntVec3 c = m.Position;
            foreach (var p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == m || !p.Position.InHorDistOf(c, 14f)) continue;
                if (p.Faction != Faction.OfPlayer) { if (!p.RaceProps.Humanlike) p.Destroy(); continue; }
                IntVec3 to = Away(c, map);
                p.jobs?.StopAll(); p.Position = to; p.Notify_Teleported();
                if (p.drafter != null) p.drafter.Drafted = true;
            }
        }

        [DebugAction("Messiah Godhead", "Showcase: fresh human Messiah...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> Fresh()
        {
            var list = new List<DebugActionNode>();
            foreach (var g in new[] { Gender.Female, Gender.Male })
            {
                var gg = g;
                list.Add(new DebugActionNode(gg == Gender.Female ? "Woman" : "Man", DebugActionType.Action, () =>
                {
                    var old = Godhead.Messiah ?? DevotionUtil.Living;
                    var map = Find.CurrentMap; IntVec3 c = old != null && old.Spawned && !old.Position.Fogged(map) ? old.Position : Find.CameraDriver.MapPosition;
                    c = CellFinder.RandomClosewalkCellNear(c, map, 3);
                    var req = new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, fixedGender: gg, fixedBiologicalAge: 26f, fixedChronologicalAge: 26f, forceGenerateNewPawn: true, allowAddictions: false, mustBeCapableOfViolence: true);
                    var p = PawnGenerator.GeneratePawn(req);
                    p.story.hairDef = HairDefOf.Bald;
                    if (p.style != null) { p.style.beardDef = BeardDefOf.NoBeard; }
                    if (old != null && old.Spawned) { old.jobs?.StopAll(); old.Position = Away(c, map); old.Notify_Teleported(); if (old.drafter != null) old.drafter.Drafted = true; }
                    BuildStage(c, map);
                    GenSpawn.Spawn(p, c, map);
                    if (!Succession.HasGene(p)) p.genes.AddGene(MDefOf.VM_Messiah, true);
                    Succession.SetPrimary(p);
                    var G = GodheadGame.Inst; G.god = GodType.None; G.stage = 0; G.grantedUpTo = 0; G.pathOpen = true;
                    ClearStage(p); Stage(p);
                }));
            }
            return list;
        }

        [DebugAction("Messiah Godhead", "Showcase: transform into...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> Transform()
        {
            var list = new List<DebugActionNode>();
            foreach (GodType t in new[] { GodType.Compassion, GodType.Guardian, GodType.Awakened, GodType.Machine, GodType.Tantric })
            {
                var tt = t;
                list.Add(new DebugActionNode(Godhead.Label(tt), DebugActionType.Action, () =>
                {
                    var m = Godhead.Messiah; if (m == null) return;
                    Stage(m);
                    GodAnim.Play(m, "Apotheosis" + tt);
                    ShowcaseGC.pending = tt; ShowcaseGC.ascendAt = Find.TickManager.TicksGame + 161;   // at the flash
                }));
            }
            return list;
        }

        // Stage 1 to 10, one stage every 1.5 seconds, each with a small burst of light.
        [DebugAction("Messiah Godhead", "Showcase: grow stage 1 to 10", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Grow()
        {
            var m = Godhead.Messiah; var G = GodheadGame.Inst; if (m == null || G.god == GodType.None) return;
            foreach (var h in m.health.hediffSet.hediffs.Where(h => h.def.defName.StartsWith("VM_GodEye_") || (h.def.defName.StartsWith("VM_") && h.def.defName.Contains("Skin"))).ToList()) m.health.RemoveHediff(h);
            G.stage = 1; G.grantedUpTo = 0; Godhead.ApplyStage(m); m.Drawer.renderer.SetAllGraphicsDirty();
            Stage(m);
            ShowcaseGC.growStage = 1; ShowcaseGC.growNext = Find.TickManager.TicksGame + 90;
        }

        public static void GrowStep()
        {
            var m = Godhead.Messiah; var G = GodheadGame.Inst;
            if (m == null || !m.Spawned || ShowcaseGC.growStage >= 10) { ShowcaseGC.growNext = -1; return; }
            ShowcaseGC.growStage++;
            G.stage = ShowcaseGC.growStage; G.faith = Mathf.Max(G.faith, Godhead.Thresholds[G.stage - 1]); Godhead.ApplyStage(m);
            m.Drawer.renderer.SetAllGraphicsDirty();
            FleckMaker.Static(m.DrawPos, m.Map, FleckDefOf.PsycastSkipFlashEntry, 1.2f + G.stage * 0.08f);
            ShowcaseGC.growNext = ShowcaseGC.growStage >= 10 ? -1 : Find.TickManager.TicksGame + 90;
        }

        // Every godhead power, cheapest to ultimate, one every 2 seconds, on the nearest enemy (or the Messiah herself).
        [DebugAction("Messiah Godhead", "Showcase: power demo", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Powers()
        {
            var m = Godhead.Messiah; if (m?.abilities == null) return;
            ShowcaseGC.casts = m.abilities.abilities.Where(a => a.def.defName.StartsWith("VM_Ab_")).ToList();
            GodheadGame.Inst.grace = 9999f;
            ShowcaseGC.castNext = Find.TickManager.TicksGame + 30;
        }

        public static void CastStep()
        {
            var m = Godhead.Messiah;
            if (m == null || !m.Spawned || ShowcaseGC.casts.Count == 0) { ShowcaseGC.castNext = -1; return; }
            var a = ShowcaseGC.casts[0]; ShowcaseGC.casts.RemoveAt(0);
            try
            {
                Pawn foe = m.Map.mapPawns.AllPawnsSpawned.Where(p => p.HostileTo(m) && !p.Dead && !p.Downed).OrderBy(p => p.Position.DistanceToSquared(m.Position)).FirstOrDefault();
                Pawn friend = m.Map.mapPawns.FreeColonistsSpawned.Where(p => p != m).OrderBy(p => p.Position.DistanceToSquared(m.Position)).FirstOrDefault();
                var tp = a.verb?.targetParams;
                LocalTargetInfo t = m;
                if (tp != null && !tp.canTargetSelf)
                {
                    if (foe != null && tp.canTargetPawns && a.verb.CanHitTarget(foe)) t = foe;
                    else if (friend != null && tp.canTargetPawns) t = friend;
                    else if (foe != null) t = foe.Position;
                    else t = m.Position + IntVec3.North * 3;
                }
                GodheadGame.Inst.grace = 9999f;
                a.ResetCooldown();
                a.Activate(t, t);
                Messages.Message(a.def.LabelCap, m, MessageTypeDefOf.SilentInput, false);
            }
            catch (System.Exception e) { Log.Warning("[Messiah] showcase cast " + a.def.defName + ": " + e.Message); }
            ShowcaseGC.castNext = ShowcaseGC.casts.Count == 0 ? -1 : Find.TickManager.TicksGame + 120;
        }

        // Four raiders close by, for the power demo.
        [DebugAction("Messiah Godhead", "Showcase: raiders close by", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Raiders()
        {
            var m = Godhead.Messiah; if (m == null) return; var map = m.Map;
            var fac = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => x.def.defName == "Pirate") ?? Find.FactionManager.RandomEnemyFaction();
            var kinds = DefDatabase<PawnKindDef>.AllDefsListForReading.Where(k => k.defaultFactionDef == fac.def && k.RaceProps.Humanlike && k.combatPower < 120).ToList();
            for (int i = 0; i < 4 && kinds.Count > 0; i++)
            {
                var p = PawnGenerator.GeneratePawn(kinds.RandomElement(), fac);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(m.Position + new IntVec3(-4 + i * 3, 0, 5), map, 1), map);
            }
        }


        // A fortified camp around the Messiah, defenders on the sandbags, and a real Holy War crusade
        // (champion, guard and faction gear) arriving just outside the gate.
        [DebugAction("Messiah Godhead", "Showcase: holy war on a fortified camp", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void WarCamp()
        {
            var m = Godhead.Messiah; if (m == null || !m.Spawned) return; var map = m.Map; IntVec3 c = m.Position;
            var floor = DefDatabase<TerrainDef>.GetNamedSilentFail("FlagstoneSlate");
            var wall = ThingDefOf.Wall; var stone = DefDatabase<ThingDef>.GetNamedSilentFail("BlocksGranite") ?? ThingDefOf.WoodLog;
            var sandbag = DefDatabase<ThingDef>.GetNamedSilentFail("Sandbags"); var torch = DefDatabase<ThingDef>.GetNamedSilentFail("TorchLamp");
            const int R = 9;
            foreach (var cell in CellRect.CenteredOn(c, R + 3).ClipInsideMap(map))
            {
                foreach (var t in cell.GetThingList(map).ToList()) if (!(t is Pawn) && t.def.destroyable) t.Destroy();
                map.roofGrid.SetRoof(cell, null);
                if (cell.InHorDistOf(c, R + 0.5f) && floor != null && !cell.Impassable(map)) map.terrainGrid.SetTerrain(cell, floor);
            }
            // walls on the square edge, a 3-wide gate on the east side
            foreach (var cell in CellRect.CenteredOn(c, R).EdgeCells)
            {
                if (cell.x == c.x + R && Mathf.Abs(cell.z - c.z) <= 1) continue;
                if (!cell.InBounds(map) || cell.GetFirstPawn(map) != null) continue;
                var w = ThingMaker.MakeThing(wall, stone); w.SetFaction(Faction.OfPlayer); GenSpawn.Spawn(w, cell, map);
            }
            // sandbag line facing the gate
            if (sandbag != null)
                for (int dz = -3; dz <= 3; dz++)
                {
                    var cell = new IntVec3(c.x + 4, 0, c.z + dz);
                    if (cell.InBounds(map) && cell.GetFirstPawn(map) == null) { var sb = ThingMaker.MakeThing(sandbag, sandbag.MadeFromStuff ? ThingDefOf.Cloth : null); sb.SetFaction(Faction.OfPlayer); GenSpawn.Spawn(sb, cell, map); }
                }
            if (torch != null)
                foreach (var d in new[] { new IntVec3(-R + 1, 0, -R + 1), new IntVec3(-R + 1, 0, R - 1), new IntVec3(R - 1, 0, R - 1), new IntVec3(R - 1, 0, -R + 1) })
                { var cell = c + d; if (cell.InBounds(map) && cell.Standable(map)) { var t = ThingMaker.MakeThing(torch, torch.MadeFromStuff ? ThingDefOf.WoodLog : null); t.SetFaction(Faction.OfPlayer); GenSpawn.Spawn(t, cell, map); } }
            // defenders: up to six colonists behind the sandbags, armed, drafted
            var guards = map.mapPawns.FreeColonistsSpawned.Where(p => p != m && p.RaceProps.Humanlike && !p.WorkTagIsDisabled(WorkTags.Violent)).Take(6).ToList();
            while (guards.Count < 5)
            {
                var g = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, mustBeCapableOfViolence: true, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
                GenSpawn.Spawn(g, c, map); guards.Add(g);
            }
            var gun = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i]; g.jobs?.StopAll();
                g.Position = new IntVec3(c.x + 3, 0, c.z - 3 + i * 6 / Mathf.Max(1, guards.Count - 1)); g.Notify_Teleported();
                if (gun != null && g.equipment != null && g.equipment.Primary == null) g.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(gun));
                if (g.drafter != null) g.drafter.Drafted = true;
                g.Rotation = Rot4.East;
            }
            if (m.drafter != null) m.drafter.Drafted = true;
            // the war: a rival faith if there is one, else any hostile faction with people
            if (!HolyWar.Active)
            {
                var f = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => HolyWar.Rival(x) && x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction)
                     ?? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => !x.IsPlayer && !x.defeated && x.HostileTo(Faction.OfPlayer) && x.def.humanlikeFaction && !x.Hidden);
                if (f == null) { Messages.Message("No hostile faction for a Holy War.", MessageTypeDefOf.RejectInput, false); return; }
                HolyWar.Begin(f, true);
            }
            var before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
            HolyWar.Crusade(map);
            // bring the crusade to the gate instead of the map edge
            IntVec3 muster = c + new IntVec3(R + 14, 0, 0);
            foreach (var p in map.mapPawns.AllPawnsSpawned.Where(p => !before.Contains(p) && p.HostileTo(Faction.OfPlayer)).ToList())
            {
                p.Position = CellFinder.RandomClosewalkCellNear(muster, map, 6); p.Notify_Teleported();
            }
            Find.Selector.ClearSelection();
        }

        [DebugAction("Messiah Godhead", "Showcase: frame the Messiah", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Frame() { var m = Godhead.Messiah; if (m != null) { BuildStage(m.Position, m.Map); ClearStage(m); Stage(m); } }

        [DebugAction("Messiah Godhead", "Showcase: camera closer", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Closer() { CamSize = Mathf.Max(2f, CamSize - 1f); Frame(); }

        [DebugAction("Messiah Godhead", "Showcase: camera farther", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Farther() { CamSize += 1f; Frame(); }
    }
}
