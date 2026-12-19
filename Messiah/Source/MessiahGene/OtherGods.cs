using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // Shared helpers for the godhead build-outs.
    public static class GodKit
    {
        public const int Season = 15 * 60000;
        public static int Stage => GodheadGame.Inst?.stage ?? 0;
        public static Pawn GodOf(GodType t) => GodPassives.Is(t) ? Godhead.Messiah : null;

        public static Hediff Set(Pawn p, string hediff, float sev, int ticks = -1)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null || p?.health == null) return null;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d) ?? p.health.AddHediff(d);
            if (h.Severity != sev) h.Severity = sev;
            if (ticks > 0) { var dis = h.TryGetComp<HediffComp_Disappears>(); if (dis != null) dis.ticksToDisappear = ticks; }
            return h;
        }
        public static void Remove(Pawn p, string hediff)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null || p?.health == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d); if (h != null) p.health.RemoveHediff(h);
        }
        public static bool Ready(ref int readyTick, string what)
        {
            int now = Find.TickManager.TicksGame;
            if (readyTick > now) { Messages.Message(what + " is ready again in " + (readyTick - now).ToStringTicksToPeriod() + ".", MessageTypeDefOf.RejectInput, false); return false; }
            readyTick = now + Season; return true;
        }
        public static Texture2D Icon(string path) => ContentFinder<Texture2D>.Get(path, false) ?? BaseContent.BadTex;
    }

    // ---------------- Guardian of Heaven: the Bastion ----------------
    public static class GuardianGod
    {
        static ArchoGame A => ArchoGame.Inst;
        public static Pawn God => GodKit.GodOf(GodType.Guardian);
        public const float AegisRadius = 6f;

        public static IEnumerable<Pawn> Ward(Pawn g) =>
            g.Map.mapPawns.FreeColonistsSpawned.Where(p => p != g && p.Position.InHorDistOf(g.Position, AegisRadius));

        // Aegis: a shared shield over everyone near him. Bigger with every follower he stands among.
        public static float AegisMax(Pawn g) => 20f + 4f * GodKit.Stage + 8f * Ward(g).Count();

        public static void Tick()
        {
            Pawn g = God; if (g == null || g.Dead || !g.Spawned) return;
            GodKit.Set(g, "VM_BastionBody", GodKit.Stage);
            float max = AegisMax(g);
            A.aegis = Mathf.Min(max, A.aegis + 1f + 0.2f * GodKit.Stage);   // per 250 ticks
        }

        // Called from the god damage hook: Aegis soaks hits on his followers before they land.
        public static void Absorb(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (absorbed || A == null || A.aegis <= 0f || dinfo.Def == null || !dinfo.Def.harmsHealth) return;
            Pawn g = God; if (g == null || !g.Spawned || victim == g || victim.Map != g.Map || victim.Faction != Faction.OfPlayerSilentFail || !victim.Position.InHorDistOf(g.Position, AegisRadius)) return;
            float amt = dinfo.Amount;
            if (A.aegis >= amt) { A.aegis -= amt; absorbed = true; }
            else { dinfo.SetAmount(amt - A.aegis); A.aegis = 0f; }
            GodFx.Burst(victim.Position, victim.Map, "VM_Fx_Aegis", 1.6f);
        }

        // Melee blows that strike him can stun the attacker (4% per stage).
        public static void Struck(Pawn victim, DamageInfo dinfo)
        {
            if (victim != God || !(dinfo.Instigator is Pawn att) || att.Dead || dinfo.Weapon != null && !dinfo.Weapon.IsMeleeWeapon && dinfo.Weapon != ThingDefOf.Human) return;
            if (!att.Position.AdjacentTo8WayOrInside(victim.Position)) return;
            if (Rand.Chance(0.04f * GodKit.Stage)) att.stances?.stunner?.StunFor(90 + 10 * GodKit.Stage, victim);
        }

        // Heaven's Wall (stage 10, once a season): for 6 hours no follower within his aura can die.
        public static int Wall(Pawn g)
        {
            if (!GodKit.Ready(ref A.wallReadyTick, "Heaven's Wall")) return -1;
            int n = 0;
            foreach (var p in g.Map.mapPawns.FreeColonistsSpawned.Where(p => p.Position.InHorDistOf(g.Position, AegisRadius * 2f)).ToList()) { GodKit.Set(p, "VM_HeavensWall", 1, 15000); n++; }
            GodFx.Burst(g.Position, g.Map, "VM_Fx_Wall", AegisRadius * 2f);
            Messages.Message("Heaven's Wall: for 6 hours, none of the " + n + " under " + g.LabelShort + "'s protection can die.", g, MessageTypeDefOf.PositiveEvent, false);
            return n;
        }
    }

    // ---------------- Awakened One: the Seer ----------------
    public static class AwakenedGod
    {
        static ArchoGame A => ArchoGame.Inst;
        public static Pawn God => GodKit.GodOf(GodType.Awakened);
        public const float LinkCost = 25f;

        public static void Tick()
        {
            Pawn g = God; if (g == null || g.Dead) return;
            GodKit.Set(g, "VM_SeerCore", GodKit.Stage);
        }

        // Mind Link: a follower shares his mind for a day: learns and works far faster.
        public static void Link(Pawn g, Pawn t)
        {
            if (t == null || t == g) return;
            if (!Godhead.SpendGrace(LinkCost)) { Messages.Message("Not enough " + Godhead.PowerName + " (" + LinkCost + ").", MessageTypeDefOf.RejectInput, false); return; }
            GodKit.Set(t, "VM_MindLink", GodKit.Stage, 60000);
            GodFx.Burst(t.Position, t.Map, "VM_Fx_Nirvana", 1.5f);
        }

        // Nirvana (stage 10, once a season): time stops for everyone but the faithful for 20 seconds.
        public static int Nirvana(Pawn g)
        {
            if (!GodKit.Ready(ref A.nirvanaReadyTick, "Nirvana")) return -1;
            int frozen = 0;
            foreach (var p in g.Map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && p.HostileTo(Faction.OfPlayerSilentFail)).ToList()) { p.stances?.stunner?.StunFor(1200, g, false); frozen++; }
            foreach (var p in g.Map.mapPawns.FreeColonistsSpawned.ToList()) GodKit.Set(p, "VM_NirvanaHaste", 1, 1200);
            GodFx.Burst(g.Position, g.Map, "VM_Fx_Nirvana", 15f);
            GodAnim.Play(g, "Nirvana", 2f);
            Messages.Message(g.LabelShort + " steps outside of time. " + frozen + " enemies are frozen.", g, MessageTypeDefOf.PositiveEvent, false);
            return frozen;
        }
    }

    // ---------------- Tantric God: the Divine Lover ----------------
    public static class TantricGod
    {
        static ArchoGame A => ArchoGame.Inst;
        public static Pawn God => GodKit.GodOf(GodType.Tantric);

        // Lovers he has bonded with (he has made love to them) who are alive in his colony.
        public static List<Pawn> Bonded(Pawn g)
        {
            var seen = GodheadGame.Inst.loversSeen;
            return PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep.Where(p => p != g && seen.Contains(p.thingIDNumber) && AgeGate.Adult(p)).ToList();
        }

        public static void Tick()
        {
            Pawn g = God; if (g == null || g.Dead) return;
            GodKit.Set(g, "VM_DivineBody", GodKit.Stage);
            var bonded = Bonded(g);
            if (bonded.Count > 0) GodKit.Set(g, "VM_UnionStrength", Mathf.Min(10, bonded.Count)); else GodKit.Remove(g, "VM_UnionStrength");
            foreach (var p in bonded) GodKit.Set(p, "VM_UnionBond", GodKit.Stage);
        }

        // One blessing per lover, ever: their best skill rises 4 levels and becomes a burning passion.
        public static bool Bless(Pawn g, Pawn t)
        {
            if (t == null || A.blessedLovers.Contains(t.thingIDNumber)) { Messages.Message("Each lover can be blessed only once.", MessageTypeDefOf.RejectInput, false); return false; }
            var sk = t.skills?.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault();
            if (sk == null) return false;
            sk.Level = Mathf.Min(20, sk.Level + 4); sk.passion = Passion.Major;
            A.blessedLovers.Add(t.thingIDNumber);
            FleckMaker.ThrowMetaIcon(t.Position, t.Map, FleckDefOf.Heart);
            Messages.Message(g.LabelShort + " blessed " + t.LabelShort + ": " + sk.def.label + " rises to " + sk.Level + ".", t, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // Ecstasy (stage 10): after Bliss, his bonded lovers fight at their peak for a day.
        public static void AfterBliss(Pawn g)
        {
            if (g != God || GodKit.Stage < 10) return;
            foreach (var p in Bonded(g)) GodKit.Set(p, "VM_Ecstasy", 1, 60000);
        }
    }

    // ---------------- ticking, gizmos, hooks ----------------
    public static class OtherGodsTick
    {
        public static void Tick()
        {
            try { GuardianGod.Tick(); } catch (Exception e) { Log.ErrorOnce("[Messiah] guardian: " + e, 7741041); }
            try { AwakenedGod.Tick(); } catch (Exception e) { Log.ErrorOnce("[Messiah] awakened: " + e, 7741042); }
            try { TantricGod.Tick(); } catch (Exception e) { Log.ErrorOnce("[Messiah] tantric: " + e, 7741043); }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_OtherGodGizmos
    {
        static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (var x in __result) yield return x;
            if (ArchoGame.Inst == null || __instance.Faction != Faction.OfPlayerSilentFail || !__instance.Spawned || __instance != Godhead.Messiah) yield break;
            Pawn g = __instance; int st = GodKit.Stage;
            if (g == GuardianGod.God)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Aegis " + (int)ArchoGame.Inst.aegis + " / " + (int)GuardianGod.AegisMax(g),
                    defaultDesc = "A shared shield over every colonist within " + GuardianGod.AegisRadius + " tiles of " + MessiahUtil.Him(Godhead.Messiah) + ". It soaks hits before they land and recharges on its own. The more followers around " + MessiahUtil.Him(Godhead.Messiah) + ", the bigger it grows.",
                    icon = GodKit.Icon("UI/Godhead/Gizmos/VM_Gz_Aegis"), action = () => { }
                };
                if (st >= 10) yield return new Command_Action
                {
                    defaultLabel = "Heaven's Wall", icon = GodKit.Icon("UI/Godhead/Gizmos/VM_Gz_HeavensWall"),
                    defaultDesc = "Once a season. For 6 hours, no colonist within " + (GuardianGod.AegisRadius * 2f) + " tiles of " + MessiahUtil.Him(Godhead.Messiah) + " can die. They are downed instead.",
                    action = () => GuardianGod.Wall(g)
                };
            }
            if (g == AwakenedGod.God)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Mind Link (" + AwakenedGod.LinkCost + ")", icon = GodKit.Icon("UI/Godhead/Gizmos/VM_Gz_MindLink"),
                    defaultDesc = "Costs " + AwakenedGod.LinkCost + " Grace. A colonist shares " + MessiahUtil.His(Godhead.Messiah) + " mind for a day: they learn and work far faster.",
                    action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetBuildings = false, validator = t => t.Thing is Pawn p && p != g && p.Faction == Faction.OfPlayerSilentFail && p.RaceProps.Humanlike }, t => AwakenedGod.Link(g, t.Thing as Pawn), g)
                };
                if (st >= 10) yield return new Command_Action
                {
                    defaultLabel = "Nirvana", icon = GodKit.Icon("UI/Godhead/Gizmos/VM_Gz_Nirvana"),
                    defaultDesc = "Once a season. Time stops for every enemy on the map for 20 seconds while " + MessiahUtil.His(Godhead.Messiah) + " colonists move freely.",
                    action = () => AwakenedGod.Nirvana(g)
                };
            }
            if (g == TantricGod.God)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Bless lover (" + TantricGod.Bonded(g).Count + " bonded)", icon = GodKit.Icon("UI/Godhead/Gizmos/VM_Gz_BlessLover"),
                    defaultDesc = "Once per lover, ever. Their best skill rises 4 levels and becomes a burning passion. Bonded lovers also share " + MessiahUtil.His(Godhead.Messiah) + " strength while they live in the colony.",
                    action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetBuildings = false, validator = t => t.Thing is Pawn p && p != g && GodheadGame.Inst.loversSeen.Contains(p.thingIDNumber) && AgeGate.Adult(p) }, t => TantricGod.Bless(g, t.Thing as Pawn), g)
                };
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class Patch_AegisAbsorb
    {
        static void Postfix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            try { GuardianGod.Absorb(__instance, ref dinfo, ref absorbed); } catch (Exception e) { Log.ErrorOnce("[Messiah] aegis: " + e.Message, 7741044); }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class Patch_BastionRiposte
    {
        static void Postfix(Pawn __instance, DamageInfo dinfo) { try { GuardianGod.Struck(__instance, dinfo); } catch { } }
    }
}
