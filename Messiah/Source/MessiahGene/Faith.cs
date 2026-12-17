using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // ---------------- Missionary marks ----------------
    public class MissionMark : IExposable
    {
        public int factionId, ideoId; public float count;
        public void ExposeData()
        {
            Scribe_Values.Look(ref factionId, "factionId");
            Scribe_Values.Look(ref ideoId, "ideoId");
            Scribe_Values.Look(ref count, "count");
        }
    }

    public static class Missions
    {
        static MSettings S => MessiahMod.S;

        public static void AddMark(Faction f, Ideo ideo, float amount)
        {
            var g = DevotionGame.Inst;
            if (g == null || f == null || ideo == null || f.IsPlayer || f.def.hidden) return;
            var m = g.marks.FirstOrDefault(x => x.factionId == f.loadID && x.ideoId == ideo.id);
            if (m == null) { m = new MissionMark { factionId = f.loadID, ideoId = ideo.id }; g.marks.Add(m); }
            m.count += amount;
        }

        public static float ChanceFor(Faction f, out Ideo ideo)
        {
            ideo = null; var g = DevotionGame.Inst; if (g == null || f == null) return 0f;
            MissionMark best = null;
            foreach (var m in g.marks) if (m.factionId == f.loadID && (best == null || m.count > best.count)) best = m;
            if (best == null) return 0f;
            int id = best.ideoId;
            ideo = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i.id == id);
            return ideo == null ? 0f : Mathf.Min(best.count * S.markChance, S.markChanceMax);
        }

        public static int TierOf(Pawn p)
        {
            int t = DevotionUtil.NeedOf(p)?.Tier ?? 0;
            if (t == 0 && DevotionGame.Inst != null && DevotionGame.Inst.recentTier.TryGetValue(p.thingIDNumber, out int r)) t = r;
            return t;
        }
    }

    // New pawns of a marked faction may spawn following his faith.
    [HarmonyPatch(typeof(FactionIdeosTracker), nameof(FactionIdeosTracker.GetRandomIdeoForNewPawn))]
    public static class Patch_MissionSpawnIdeo
    {
        public static void Postfix(Faction ___faction, ref Ideo __result)
        {
            if (!ModsConfig.IdeologyActive || ___faction == null || ___faction.IsPlayer) return;
            float c = Missions.ChanceFor(___faction, out Ideo ideo);
            if (c > 0f && Rand.Chance(c)) __result = ideo;
        }
    }

    // Disciples and Zealots who leave (released, sold, gifted) carry the faith to their faction.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExitMap))]
    public static class Patch_ExitMap
    {
        public static void Prefix(Pawn __instance)
        {
            var p = __instance;
            ChaliceUtil.CheckCarriedOff(p);
            if (p.Faction == null || p.Faction.IsPlayer || !p.RaceProps.Humanlike) return;
            if (Missions.TierOf(p) < 3) return;
            var ideo = DevotionUtil.DevotionIdeo; if (ideo == null || p.Ideo != ideo) return;
            Missions.AddMark(p.Faction, ideo, p.Faction.HostileTo(Faction.OfPlayer) ? 0.5f : 1f);
            DevotionGame.Inst?.recentTier.Remove(p.thingIDNumber);
        }
    }

    // ---------------- The Prophet ----------------
    public class CompProperties_OrdainProphet : CompProperties_AbilityEffect
    { public CompProperties_OrdainProphet() { compClass = typeof(CompAbilityEffect_OrdainProphet); } }

    public class CompAbilityEffect_OrdainProphet : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            reason = null;
            var g = DevotionGame.Inst;
            if (g?.prophet != null) { reason = "A prophet is already out in the world."; return true; }
            if (parent.pawn.ageTracker.AgeBiologicalYears < 13) { reason = "Too young to ordain a prophet."; return true; }
            return false;
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            var p = target.Pawn;
            if (p == null || p == parent.pawn || p.Faction != Faction.OfPlayer || p.IsSlave || p.Downed || p.ageTracker.AgeBiologicalYears < 13)
            { if (throwMessages) Messages.Message("Must target a free adult colonist.", MessageTypeDefOf.RejectInput, false); return false; }
            if (DevotionUtil.Tier(p) < 3)
            { if (throwMessages) Messages.Message("Only a Disciple or Zealot can become a prophet.", MessageTypeDefOf.RejectInput, false); return false; }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            var p = target.Pawn; if (p == null) return;
            Prophet.Depart(p, parent.pawn);
        }
    }

    public static class Prophet
    {
        static MSettings S => MessiahMod.S;
        static DevotionGame G => DevotionGame.Inst;

        public static void Depart(Pawn p, Pawn messiah)
        {
            if (G == null) return;
            G.prophet = p; G.prophetIdeoId = messiah.Ideo?.id ?? -1;
            G.prophetReturnTick = Find.TickManager.TicksGame + Mathf.RoundToInt(S.prophetDays * 60000f);
            Find.LetterStack.ReceiveLetter("Prophet sets out",
                $"{p.LabelShort} has been ordained by {messiah.LabelShort} and sets out to spread the faith. Expect them back in about {S.prophetDays:0} days.",
                LetterDefOf.NeutralEvent);
            if (p.Spawned) p.DeSpawn();
            if (!p.IsWorldPawn()) Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
        }

        public static void Tick(int now)
        {
            var g = G; if (g?.prophet == null || g.prophetReturnTick < 0 || now < g.prophetReturnTick) return;
            var p = g.prophet;
            g.prophet = null; g.prophetReturnTick = -1;
            if (p.Dead || p.Discarded) return;
            var ideo = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i.id == g.prophetIdeoId) ?? p.Ideo;

            var report = new StringBuilder();
            foreach (var f in TargetFactions(S.prophetVisits)) Visit(f, ideo, report);

            if (Rand.Chance(S.prophetDeathChance))
            {
                Find.LetterStack.ReceiveLetter("Prophet lost",
                    $"{p.LabelShort} never returned from their mission.\n\n{report}", LetterDefOf.NegativeEvent);
                if (!p.Dead) p.Kill(null);
                return;
            }
            var map = Find.AnyPlayerHomeMap;
            if (map == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 cell, map, 0.5f)) { g.prophetReturnTick = now + 2500; g.prophet = p; return; }
            if (p.IsWorldPawn()) Find.WorldPawns.RemovePawn(p);
            GenSpawn.Spawn(p, cell, map);
            DevotionUtil.Gain(p, S.prophetReturnDevotion, null, GainSource.OneTime);
            Find.LetterStack.ReceiveLetter("Prophet returns", $"{p.LabelShort} has returned from their mission.\n\n{report}", LetterDefOf.PositiveEvent, p);
        }

        static IEnumerable<Faction> TargetFactions(int n)
        {
            var home = Find.AnyPlayerHomeMap?.Tile ?? PlanetTile.Invalid;
            return Find.WorldObjects.Settlements
                .Where(s => s.Faction != null && !s.Faction.IsPlayer && !s.Faction.def.hidden && s.Faction.def.humanlikeFaction)
                .OrderBy(s => home.Valid ? Find.WorldGrid.ApproxDistanceInTiles(home, s.Tile) : 0f)
                .Select(s => s.Faction).Distinct().Take(n).ToList();
        }

        // Ideology "Diversity of thought": intense / moderate / mild bigotry.
        static void Visit(Faction f, Ideo ideo, StringBuilder report)
        {
            var their = f.ideos?.PrimaryIdeo;
            bool Has(string def) => their != null && their.PreceptsListForReading.Any(x => x.def.defName == def);
            float backlash; int goodwill; float marks = 1f;
            if (Has("IdeoDiversity_Abhorrent")) { backlash = 0.50f; goodwill = 15; }
            else if (Has("IdeoDiversity_Horrible")) { backlash = 0.30f; goodwill = 10; }
            else if (Has("IdeoDiversity_Disapproved")) { backlash = 0.15f; goodwill = 5; }
            else if (Has("IdeoDiversity_Exalted")) { backlash = 0f; goodwill = 0; marks = 2f; }
            else if (Has("IdeoDiversity_Approved")) { backlash = 0f; goodwill = 0; }
            else { backlash = 0.05f; goodwill = 5; }
            if (their != null && their == ideo) { report.AppendLine($"- {f.Name}: already share the faith."); return; }
            if (Rand.Chance(backlash))
            {
                f.TryAffectGoodwillWith(Faction.OfPlayer, -goodwill, false, false);
                report.AppendLine($"- {f.Name}: rejected the preaching. Goodwill -{goodwill}.");
                return;
            }
            if (f.HostileTo(Faction.OfPlayer)) marks *= 0.5f;
            Missions.AddMark(f, ideo, marks);
            float c = Missions.ChanceFor(f, out _);
            report.AppendLine($"- {f.Name}: listened. About {c.ToStringPercent()} of their new people may now follow the faith.");
        }
    }

    // ---------------- The Third Day ----------------
    public class CompProperties_ThirdDay : CompProperties_AbilityEffect
    { public CompProperties_ThirdDay() { compClass = typeof(CompAbilityEffect_ThirdDay); } }

    public class CompAbilityEffect_ThirdDay : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            reason = null;
            if (!ThirdDay.Available(out reason)) return true;
            return false;
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) => ThirdDay.Sacrifice(parent.pawn);
    }

    public static class ThirdDay
    {
        static DevotionGame G => DevotionGame.Inst;
        static MSettings S => MessiahMod.S;

        public static bool Available(out string reason)
        {
            reason = null; var g = G;
            if (g == null || !S.thirdDayEnabled) { reason = "Disabled."; return false; }
            var m = g.primary;
            if (m == null || !m.Dead) { reason = "The Messiah lives."; return false; }
            if (g.riseTick >= 0) { reason = "The faithful are already waiting."; return false; }
            if (m.Corpse == null || m.Corpse.Destroyed) { reason = $"{m.Possessive().CapitalizeFirst()} body is gone."; return false; }
            return true;
        }

        public static void Sacrifice(Pawn zealot)
        {
            if (!Available(out _)) return;
            var m = G.primary;
            G.riseTick = Find.TickManager.TicksGame + 3 * 60000;
            Find.LetterStack.ReceiveLetter("The Third Day",
                $"{zealot.LabelShort} has given their life for {m.LabelShort}. On the third day, {m.ProSubj()} will rise.\n\nKeep {m.Possessive()} body safe.",
                LetterDefOf.NeutralEvent, m.Corpse);
            zealot.Kill(null);
        }

        public static void Tick(int now)
        {
            var g = G; if (g == null) return;
            UpdateAbilities(now);
            if (g.riseTick < 0) return;
            var m = g.primary;
            var corpse = m?.Corpse;
            if (m == null || corpse == null || corpse.Destroyed)
            {
                g.riseTick = -1;
                Find.LetterStack.ReceiveLetter("The Third Day fails", $"{m.LabelShort}'s body was lost. {m.ProSubj().CapitalizeFirst()} will not rise.", LetterDefOf.NegativeEvent);
                return;
            }
            var rot = corpse.TryGetComp<CompRottable>(); if (rot != null) rot.RotProgress = 0f;
            if (now < g.riseTick) return;
            g.riseTick = -1;
            if (ResurrectionUtility.TryResurrect(m))
            {
                g.primaryDeathTick = -1;
                DevotionUtil.RefreshCache(true);
                DevotionUtil.RestoreDeathLosses();
                foreach (var f in DevotionUtil.FollowersOf(m.Ideo))
                {
                    DevotionUtil.NeedOf(f).CurLevel += S.thirdDayDevotion;
                    f.needs?.mood?.thoughts?.memories?.TryGainMemory(DDefOf.VM_HeHasRisen, m);
                }
                Find.LetterStack.ReceiveLetter($"{m.ProSubj().CapitalizeFirst()} has risen", $"On the third day, {m.LabelShort} has risen.", LetterDefOf.PositiveEvent, m);
            }
        }

        // Zealots get the ability only while it can be used; the Messiah keeps Ordain Prophet.
        static void UpdateAbilities(int now)
        {
            if (now % 250 != 0) return;
            bool avail = Available(out _);
            var ideo = DevotionUtil.DevotionIdeo;
            var living = DevotionUtil.Living;
            foreach (var p in PawnsFinder.AllMaps_FreeColonistsSpawned.ToList())
            {
                if (p.abilities == null) continue;
                bool zealot = avail && ideo != null && p.Ideo == ideo && (DevotionGame.Inst.zealotsAtDeath.Contains(p.thingIDNumber) || VT.Has(p, VT.LivingSacrifice));
                bool has = p.abilities.GetAbility(DDefOf.VM_ThirdDay) != null;
                if (zealot && !has) p.abilities.GainAbility(DDefOf.VM_ThirdDay);
                else if (!zealot && has) p.abilities.RemoveAbility(DDefOf.VM_ThirdDay);

                bool prophet = MessiahMod.S.prophetEnabled && ModsConfig.IdeologyActive && p == living;
                bool hasP = p.abilities.GetAbility(DDefOf.VM_OrdainProphet) != null;
                if (prophet && !hasP) p.abilities.GainAbility(DDefOf.VM_OrdainProphet);
                else if (!prophet && hasP) p.abilities.RemoveAbility(DDefOf.VM_OrdainProphet);
            }
        }
    }
}
