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
    // ---------------- Compassionate One: the Living Saint ----------------
    // Saint's Grace aura (followers near him slowly heal what medicine can't), the Mercy pool (charged by
    // saving lives, spent on Mercy Wave / Stasis / Blessing of Health), and the Phoenix capstone.
    public static class CompassionGod
    {
        public const float MercyCap = 30f;
        public const int PhoenixCooldown = 15 * 60000;  // once a season
        static ArchoGame A => ArchoGame.Inst;
        public static Pawn God => GodPassives.Is(GodType.Compassion) ? Godhead.Messiah : null;
        static int Stage => GodheadGame.Inst?.stage ?? 0;
        public static float Radius => 4f + Stage * 0.6f;    // 4.6 at stage 1, 10 at stage 10

        public static void AddMercy(float n)
        {
            if (A == null || God == null) return;
            A.mercy = Mathf.Min(MercyCap, A.mercy + n);
        }

        // Every life he (or his colony) saves after ascension charges the Mercy pool.
        public static void OnDeed(string key, int n)
        {
            switch (key)
            {
                case "outsidersTended": AddMercy(1f * n); break;
                case "prisonersReleased": AddMercy(3f * n); break;
                case "beggarsFed": AddMercy(3f * n); break;
                case "joinersAccepted": AddMercy(3f * n); break;
            }
        }

        static void Set(Pawn p, string hediff, float sev)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d) ?? p.health.AddHediff(d);
            h.Severity = sev;
            var dis = h.TryGetComp<HediffComp_Disappears>(); if (dis != null) dis.ticksToDisappear = 400;
        }

        public static IEnumerable<Pawn> Flock(Pawn g) =>
            g.Map.mapPawns.FreeColonistsAndPrisonersSpawned.Where(p => p != g && p.RaceProps.Humanlike && p.Position.InHorDistOf(g.Position, Radius));

        public static void Tick(int now)
        {
            Pawn g = God; if (g == null || !g.Spawned || g.Dead) return;
            var d = DefDatabase<HediffDef>.GetNamedSilentFail("VM_LivingSaint");
            if (d != null) { var h = g.health.hediffSet.GetFirstHediffOfDef(d) ?? g.health.AddHediff(d); h.Severity = Stage; }
            foreach (var p in Flock(g).ToList()) Set(p, "VM_SaintsGrace", Stage);
        }

        // Once a day, everyone touched by Saint's Grace gets one thing mended:
        // a scar (stage 1+), a lost part (stage 5+), a chronic illness (stage 8+).
        public static void Daily()
        {
            if (God == null) return;
            var d = DefDatabase<HediffDef>.GetNamedSilentFail("VM_SaintsGrace");
            foreach (var p in PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => d != null && p.health.hediffSet.HasHediff(d)).ToList()) Mend(p, Stage);
        }

        public static string Mend(Pawn p, int stage)
        {
            if (stage >= 8)
            {
                var chronic = p.health.hediffSet.hediffs.FirstOrDefault(h => h.def.chronic && h.def.isBad);
                if (chronic != null) { p.health.RemoveHediff(chronic); return "cured " + chronic.LabelBase; }
            }
            if (stage >= 5)
            {
                var missing = p.health.hediffSet.GetMissingPartsCommonAncestors().FirstOrDefault(m => !p.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(m.Part));
                if (missing != null) { p.health.RestorePart(missing.Part); return "regrew " + missing.Part.Label; }
            }
            var scar = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(h => h.IsPermanent());
            if (scar != null) { p.health.RemoveHediff(scar); return "healed " + scar.Label; }
            return null;
        }

        // ---- Mercy spending ----
        public const float WaveCost = 8f, StasisCost = 4f, BlessCost = 6f;

        public static bool Spend(float cost)
        {
            if (A.mercy < cost) { Messages.Message("Not enough Mercy (" + (int)A.mercy + " / " + cost + ").", MessageTypeDefOf.RejectInput, false); return false; }
            A.mercy -= cost; return true;
        }

        // Mercy Wave: heals every ally around him by a large amount and stops all bleeding.
        public static void Wave(Pawn g)
        {
            if (!Spend(WaveCost)) return;
            float r = Radius * 1.5f;
            foreach (var p in g.Map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && (p == g || !p.HostileTo(g)) && p.RaceProps.Humanlike && p.Position.InHorDistOf(g.Position, r)).ToList())
            {
                float budget = 10f + Stage * 4f;
                foreach (var inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).ToList())
                {
                    if (budget <= 0) break;
                    float take = Mathf.Min(inj.Severity, budget); inj.Heal(take); budget -= take;
                }
                foreach (var b in p.health.hediffSet.hediffs.Where(h => h.Bleeding && h.TendableNow()).ToList()) b.Tended(1f, 1f);
            }
            GodFx.Burst(g.Position, g.Map, "VM_Fx_Grace", r);
            Messages.Message(g.LabelShort + " releases a wave of mercy.", g, MessageTypeDefOf.PositiveEvent, false);
        }

        // Stasis: a dying ally cannot die, bleed or feel pain for a day, or until treated.
        public static void Stasis(Pawn g, Pawn t)
        {
            if (t == null || !Spend(StasisCost)) return;
            Set(t, "VM_MercyStasis", 1);
            var h = t.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("VM_MercyStasis"));
            var dis = h?.TryGetComp<HediffComp_Disappears>(); if (dis != null) dis.ticksToDisappear = 60000;
            GodFx.Burst(t.Position, t.Map, "VM_Fx_Grace", 1.5f);
        }

        // Blessing of Health: every colonist on the map fights off disease and infection far faster for 3 days.
        public static void Bless(Pawn g)
        {
            if (!Spend(BlessCost)) return;
            foreach (var p in g.Map.mapPawns.FreeColonistsSpawned.ToList())
            {
                Set(p, "VM_HealthBlessing", 1);
                var h = p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("VM_HealthBlessing"));
                var dis = h?.TryGetComp<HediffComp_Disappears>(); if (dis != null) dis.ticksToDisappear = 3 * 60000;
            }
            Messages.Message(g.LabelShort + " blesses the colony with health.", g, MessageTypeDefOf.PositiveEvent, false);
        }

        // Phoenix (stage 10, once a season): every colonist who died on this map in the last 3 days rises,
        // and every broken mind on the map is made whole.
        public static int Phoenix(Pawn g)
        {
            int now = Find.TickManager.TicksGame;
            if (A.phoenixReadyTick > now) { Messages.Message("Phoenix is ready again in " + (A.phoenixReadyTick - now).ToStringTicksToPeriod() + ".", MessageTypeDefOf.RejectInput, false); return -1; }
            A.phoenixReadyTick = now + PhoenixCooldown;
            int raised = 0;
            foreach (var c in g.Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>().ToList())
            {
                var p = c.InnerPawn;
                if (p == null || !p.RaceProps.Humanlike || p.Faction != Faction.OfPlayerSilentFail || c.Age > 3 * 60000) continue;
                if (ResurrectionUtility.TryResurrect(p)) raised++;
            }
            foreach (var p in g.Map.mapPawns.FreeColonistsSpawned.Where(p => p.InMentalState).ToList()) p.MentalState.RecoverFromState();
            GodFx.Burst(g.Position, g.Map, "VM_Fx_Grace", 12f);
            GodAnim.Play(g, "Phoenix", 2f);
            Find.LetterStack.ReceiveLetter("Phoenix", g.LabelShort + " called the fallen back." + (raised > 0 ? " " + raised + " rose again." : "") + " Every troubled mind on the map is at peace.", LetterDefOf.PositiveEvent, g);
            return raised;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_CompassionGizmos
    {
        static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (var g in __result) yield return g;
            Pawn god = CompassionGod.God;
            if (__instance != god || __instance.Faction != Faction.OfPlayerSilentFail || ArchoGame.Inst == null || !__instance.Spawned) yield break;
            string pool = "\n\nMercy: " + (int)ArchoGame.Inst.mercy + " / " + (int)CompassionGod.MercyCap + ". Mercy is earned by tending outsiders, releasing prisoners, feeding beggars and taking in refugees.";
            yield return new Command_Action
            {
                defaultLabel = "Mercy Wave (" + CompassionGod.WaveCost + ")",
                defaultDesc = "Heals the wounds of every ally around " + MessiahUtil.Him(Godhead.Messiah) + " and stops all bleeding." + pool,
                icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_MercyWave", false) ?? BaseContent.BadTex,
                action = () => CompassionGod.Wave(god)
            };
            yield return new Command_Action
            {
                defaultLabel = "Stasis (" + CompassionGod.StasisCost + ")",
                defaultDesc = "Holds a dying ally for a day: no bleeding, no pain, and they cannot die. Ends early once their wounds are treated." + pool,
                icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_Stasis", false) ?? BaseContent.BadTex,
                action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetPawns = true, canTargetBuildings = false, validator = t => t.Thing is Pawn p && p.RaceProps.Humanlike && !p.HostileTo(god) },
                    t => CompassionGod.Stasis(god, t.Thing as Pawn), god)
            };
            yield return new Command_Action
            {
                defaultLabel = "Blessing of Health (" + CompassionGod.BlessCost + ")",
                defaultDesc = "Every colonist on the map fights off disease and infection far faster for 3 days." + pool,
                icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_BlessingOfHealth", false) ?? BaseContent.BadTex,
                action = () => CompassionGod.Bless(god)
            };
            if (GodheadGame.Inst.stage >= 10)
                yield return new Command_Action
                {
                    defaultLabel = "Phoenix",
                    defaultDesc = "Once a season. Every colonist who died on this map in the last 3 days rises, and every broken mind on the map is made whole.",
                    icon = ContentFinder<Texture2D>.Get("UI/Godhead/Gizmos/VM_Gz_Phoenix", false) ?? BaseContent.BadTex,
                    action = () => CompassionGod.Phoenix(god)
                };
        }
    }

    // Stasis ends early once the patient is properly tended.
    [HarmonyPatch(typeof(TendUtility), nameof(TendUtility.DoTend))]
    public static class Patch_StasisEndsOnTend
    {
        static void Postfix(Pawn doctor, Pawn patient)
        {
            if (patient?.health == null) return;
            var d = DefDatabase<HediffDef>.GetNamedSilentFail("VM_MercyStasis"); if (d == null) return;
            var h = patient.health.hediffSet.GetFirstHediffOfDef(d);
            if (h != null && !patient.health.hediffSet.hediffs.Any(x => x.Bleeding)) patient.health.RemoveHediff(h);
            if (doctor != null && doctor == CompassionGod.God && patient != doctor) CompassionGod.AddMercy(0.5f);
        }
    }
}
