using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI.Group;

namespace MessiahGene
{
    // Quietly records the Messiah's deeds before he becomes a god. Nothing here runs when Godhead is off.
    public static class GodDeeds
    {
        static bool On => Godhead.Enabled && GodheadGame.Inst.god == GodType.None;
        static bool Colonist(Pawn p) => p != null && p.Faction == Faction.OfPlayerSilentFail && p.RaceProps.Humanlike;

        // Called from the Messiah's lovin' hooks (adults only, already checked there).
        public static void Lovin(Pawn messiah, Pawn partner, bool rape)
        {
            if (!Godhead.Enabled || messiah != Godhead.Messiah || partner == null) return;
            var G = GodheadGame.Inst;
            G.lastLovinTick = Find.TickManager.TicksGame;
            if (G.god != GodType.None) { if (!rape) GodPassives.AfterLovin(messiah, partner); return; }
            if (rape) { Godhead.BreakVow(GodType.Awakened); return; }
            if (partner.Faction == Faction.OfPlayerSilentFail && !G.loversSeen.Contains(partner.thingIDNumber))
            {
                G.loversSeen.Add(partner.thingIDNumber);
                Godhead.Score(GodType.Tantric, 5f);
            }
            else Godhead.Score(GodType.Tantric, 1f);
        }

        public static void Converted() { if (On) { Godhead.Count("gospelConverts"); Godhead.Score(GodType.Tantric, 4f); } }

        // ---- raids ----
        static readonly HashSet<int> raidCounted = new HashSet<int>();
        static int raidKills, raidStart = -1, raidDeaths; static bool raidDeath;
        public static void HourCheck(Map map)
        {
            if (!On || map == null || !map.IsPlayerHome) return;
            bool hostiles = map.attackTargetsCache.TargetsHostileToColony.Any(t => t.Thing is Pawn p && !p.Downed && !p.Dead && p.Spawned && GenHostility.IsActiveThreatToPlayer(t));
            if (hostiles && raidStart < 0) { raidStart = Find.TickManager.TicksGame; raidDeath = false; raidKills = 0; raidDeaths = 0; }
            else if (!hostiles && raidStart >= 0)
            {
                if (!raidDeath) { Godhead.Count("raidsNoDeaths"); Godhead.Score(GodType.Guardian, 5f); }
                // Guardian vow: raiders killed two or more of his people and he never fought.
                Pawn m = Godhead.Messiah;
                if (raidDeaths >= 2 && m != null && m.mindState.lastAttackTargetTick < raidStart) Godhead.BreakVow(GodType.Guardian);
                raidStart = -1;
            }
        }

        public static void Killed(Pawn victim, DamageInfo? dinfo)
        {
            if (!Godhead.Enabled || victim == null) return;
            Pawn killer = dinfo?.Instigator as Pawn;
            Pawn m = Godhead.Messiah;
            if (GodheadGame.Inst.god != GodType.None) return;
            if (m != null && killer == m && victim.RaceProps.Humanlike)
            {
                if (DevotionGame.Inst != null && DevotionGame.Inst.IsLover(victim)) Godhead.BreakVow(GodType.Tantric);
                if (victim.GetFather() == m || victim.GetMother() == m) Godhead.BreakVow(GodType.Tantric);
                if (m.InMentalState && !victim.HostileTo(Faction.OfPlayerSilentFail)) Godhead.BreakVow(GodType.Awakened);
            }
            if (Colonist(victim) && raidStart >= 0) { raidDeath = true; raidDeaths++; Godhead.Score(GodType.Guardian, -5f); }
            if (victim.HostileTo(Faction.OfPlayerSilentFail) && victim.RaceProps.Humanlike && Colonist(killer))
            {
                Godhead.Count("raidersKilled");
                if (raidKills++ < 20) Godhead.Score(GodType.Guardian, 1f);
            }
        }

        // Harm to a peaceful visitor or ally by the colony.
        public static void Harmed(Pawn victim, DamageInfo dinfo)
        {
            if (!On || victim == null || victim.Faction == null || victim.Faction == Faction.OfPlayerSilentFail) return;
            if (!(dinfo.Instigator is Pawn a) || a.Faction != Faction.OfPlayerSilentFail) return;
            if (victim.HostileTo(Faction.OfPlayerSilentFail) || victim.IsPrisoner) return;
            Godhead.BreakVow(GodType.Compassion);
            if (!victim.Faction.IsPlayer && victim.Faction.PlayerRelationKind == FactionRelationKind.Ally) Godhead.BreakVow(GodType.Guardian);
        }

        public static readonly HashSet<string> WisdomDrugs = new HashSet<string> { "Smokeleaf", "Ambrosia" };
        public static void Addicted(Pawn p, Hediff h)
        {
            if (!On || p != Godhead.Messiah || !(h is Hediff_Addiction add)) return;
            string chem = add.Chemical?.defName ?? "";
            if (WisdomDrugs.Contains(chem) || chem.IndexOf("shroom", StringComparison.OrdinalIgnoreCase) >= 0 || chem.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0) return;
            Godhead.BreakVow(GodType.Awakened);
            Godhead.Score(GodType.Awakened, -5f);
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    public static class Patch_GodResearch
    {
        static void Postfix(ResearchProjectDef proj)
        {
            if (!Godhead.Enabled || GodheadGame.Inst.god != GodType.None) return;
            Godhead.Count("researchDone"); Godhead.Score(GodType.Awakened, 2f);
            if (proj?.defName != null && (proj.defName.Contains("Mech") || proj.defName.Contains("Bionic") || proj.defName.Contains("Prosthe"))) Godhead.Score(GodType.Machine, 3f);
        }
    }

    [HarmonyPatch(typeof(GenGuest), nameof(GenGuest.PrisonerRelease))]
    public static class Patch_GodRelease
    {
        static void Postfix(Pawn p)
        {
            if (!Godhead.Enabled || (GodheadGame.Inst.god != GodType.None && GodheadGame.Inst.god != GodType.Compassion) || p == null || p.Dead) return;
            Godhead.Count("prisonersReleased"); Godhead.Score(GodType.Compassion, 4f);
        }
    }

    [HarmonyPatch(typeof(ExecutionUtility), nameof(ExecutionUtility.DoExecutionByCut))]
    public static class Patch_GodExecution
    {
        static void Postfix() { Godhead.BreakVow(GodType.Compassion); Godhead.Score(GodType.Compassion, -10f); }
    }

    [HarmonyPatch(typeof(TendUtility), nameof(TendUtility.DoTend))]
    public static class Patch_GodTend
    {
        static void Postfix(Pawn doctor, Pawn patient)
        {
            if (!Godhead.Enabled || (GodheadGame.Inst.god != GodType.None && GodheadGame.Inst.god != GodType.Compassion) || doctor?.Faction != Faction.OfPlayerSilentFail || patient == null || patient.Faction == Faction.OfPlayerSilentFail || !patient.RaceProps.Humanlike) return;
            Godhead.Count("outsidersTended"); Godhead.Score(GodType.Compassion, 1f);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
    public static class Patch_GodJoin
    {
        static void Prefix(Pawn __instance, out bool __state) { __state = Current.ProgramState == ProgramState.Playing && Godhead.Enabled && __instance.Faction != Faction.OfPlayerSilentFail && !__instance.IsPrisoner && !__instance.IsSlave; }
        static void Postfix(Pawn __instance, Faction newFaction, bool __state)
        {
            if (!__state || newFaction != Faction.OfPlayerSilentFail || !__instance.RaceProps.Humanlike) return;
            if (!Godhead.Enabled || (GodheadGame.Inst.god != GodType.None && GodheadGame.Inst.god != GodType.Compassion) || Current.ProgramState != ProgramState.Playing) return;
            Godhead.Count("joinersAccepted"); Godhead.Score(GodType.Compassion, 5f);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_GodKill
    {
        static void Prefix(Pawn __instance, DamageInfo? dinfo) { try { GodDeeds.Killed(__instance, dinfo); HolyWar.Killed(__instance, dinfo); } catch (Exception e) { Log.Warning("[Messiah] godhead deed: " + e.Message); } }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class Patch_GodHarm
    {
        static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt > 0f) GodDeeds.Harmed(__instance, dinfo);
        }
    }

    [HarmonyPatch(typeof(Pawn_GuestTracker), nameof(Pawn_GuestTracker.CapturedBy))]
    public static class Patch_GodArrest
    {
        static readonly AccessTools.FieldRef<Pawn_GuestTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_GuestTracker, Pawn>("pawn");
        static void Prefix(Pawn_GuestTracker __instance, Faction by)
        {
            Pawn p = fPawn(__instance);
            if (by == Faction.OfPlayerSilentFail) HolyWar.Captured(p);
            if (by != Faction.OfPlayerSilentFail || p == null || p.Faction == null || p.Faction == Faction.OfPlayerSilentFail || p.HostileTo(Faction.OfPlayerSilentFail)) return;
            Godhead.BreakVow(GodType.Compassion);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff), new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class Patch_GodAddiction
    {
        static readonly AccessTools.FieldRef<Pawn_HealthTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_HealthTracker, Pawn>("pawn");
        static void Postfix(Pawn_HealthTracker __instance, Hediff hediff) { if (hediff is Hediff_Addiction) GodDeeds.Addicted(fPawn(__instance), hediff); }
    }

    [HarmonyPatch(typeof(SettlementDefeatUtility), nameof(SettlementDefeatUtility.CheckDefeated))]
    public static class Patch_GodBase
    {
        static void Prefix(Settlement factionBase, out bool __state) { __state = factionBase != null && !factionBase.Destroyed; }
        static void Postfix(Settlement factionBase, bool __state)
        {
            if (!__state || factionBase == null || !factionBase.Destroyed || !Godhead.Enabled) return;
            HolyWar.SettlementDestroyed(factionBase);
            if (GodheadGame.Inst.god != GodType.None) return;
            Godhead.Count("basesDestroyed"); Godhead.Score(GodType.Guardian, 10f);
        }
    }

    [HarmonyPatch]
    public static class Patch_GodParts
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Recipe_InstallArtificialBodyPart), nameof(Recipe_Surgery.ApplyOnPawn));
            yield return AccessTools.Method(typeof(Recipe_InstallImplant), nameof(Recipe_Surgery.ApplyOnPawn));
        }
        static void Postfix(Pawn pawn, RecipeDef ___recipe)
        {
            if (Current.ProgramState != ProgramState.Playing || !Godhead.Enabled || pawn?.Faction != Faction.OfPlayerSilentFail) return;
            var hd = ___recipe?.addsHediff;
            if (hd == null || !(hd.defName.Contains("Bionic") || hd.defName.Contains("Archotech"))) return;
            if (GodPassives.Is(GodType.Machine)) { DevotionUtil.Gain(pawn, 5f, GodPassives.God, GainSource.Other); return; }
            if (GodheadGame.Inst.god != GodType.None) return;
            Godhead.Count("partsInstalled"); Godhead.Score(GodType.Machine, 5f);
        }
    }

    // A beggar or pilgrim got everything they asked for.
    [HarmonyPatch(typeof(LordToil_WaitForItems), nameof(LordToil_WaitForItems.HasAllRequestedItems), MethodType.Getter)]
    public static class Patch_GodBeggar
    {
        static readonly HashSet<int> done = new HashSet<int>();
        static void Postfix(LordToil_WaitForItems __instance, bool __result)
        {
            if (!__result || __instance.lord == null || !done.Add(__instance.lord.loadID)) return;
            if (!Godhead.Enabled || (GodheadGame.Inst.god != GodType.None && GodheadGame.Inst.god != GodType.Compassion)) return;
            Godhead.Count("beggarsFed"); Godhead.Score(GodType.Compassion, 5f);
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.ApplyBirthOutcome))]
    public static class Patch_GodBirth
    {
        static void Postfix(Thing __result, Pawn geneticMother, Pawn father)
        {
            if (!Godhead.Enabled || GodheadGame.Inst.god != GodType.None || !(__result is Pawn)) return;
            Pawn m = Godhead.Messiah; if (m == null) return;
            if (father == m || geneticMother == m) { Godhead.Count("childrenBorn"); Godhead.Score(GodType.Tantric, 5f); }
        }
    }

    // Hourly checks that need a map: raids and mechs.
    public class GodMapTicker : MapComponent
    {
        public GodMapTicker(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2500 != 7 || !Godhead.Enabled) return;
            GodDeeds.HourCheck(map);
            if (now % 60000 == 7 + 2500 * 0 && map.IsPlayerHome && GodheadGame.Inst.god == GodType.None)
            {
                int mechs = Godhead.MechsControlled();
                if (mechs > 0) Godhead.Score(GodType.Machine, mechs);
            }
        }
    }
}
