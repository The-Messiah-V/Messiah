using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // Combat passives, sex bonuses and the daily effects of each godhead.
    public static class GodPassives
    {
        static GodheadGame G => GodheadGame.Inst;
        public static Pawn God => Godhead.Enabled && G.god != GodType.None ? Godhead.Messiah : null;
        public static bool Is(GodType t, int minStage = 1) => God != null && G.god == t && G.stage >= minStage;
        static float Lerp(float a, float b) => Mathf.Lerp(a, b, (G.stage - 1) / 9f);
        const int Day = 60000;
        public static float MachineFeeling => G == null ? 1f : Mathf.Clamp01(1f - G.stage / 10f);
        public static int lastRaidWon = -1;
        public static float vowPenalty;
        static bool hadHostiles;
        static int cheatDeathTick = -99999;

        static void Aura(Pawn p, string hediff, int severity)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d);
            if (h == null) h = p.health.AddHediff(d);
            h.Severity = severity;
            var dis = h.TryGetComp<HediffComp_Disappears>();
            if (dis != null) dis.ticksToDisappear = 400;
        }

        static bool Hostiles(Map map) => map.attackTargetsCache.TargetsHostileToColony.Any(t => t.Thing is Pawn p && !p.Downed && !p.Dead && GenHostility.IsActiveThreatToPlayer(t));

        // every 250 ticks
        public static void Tick(int now)
        {
            Pawn g = God; if (g == null || !g.Spawned) return;
            if (Is(GodType.Machine)) GodTraits.StripPsy(g, true);
            Map map = g.Map;
            bool hostiles = Hostiles(map);
            if (hadHostiles && !hostiles)
            {
                lastRaidWon = now; vowPenalty = 0f;
                if (Is(GodType.Guardian, 8))
                    foreach (var f in Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && f.PlayerRelationKind == FactionRelationKind.Ally))
                        f.TryAffectGoodwillWith(Faction.OfPlayerSilentFail, 10, true, true);
            }
            hadHostiles = hostiles;
            var near = GenRadial.RadialDistinctThingsAround(g.Position, map, 8f, true).OfType<Pawn>().Where(p => p != g && !p.Dead).ToList();
            switch (G.god)
            {
                case GodType.Compassion:
                    {
                        float r = Lerp(3f, 8f);
                        foreach (var p in near.Where(p => p.Downed && p.Faction == Faction.OfPlayerSilentFail && p.Position.InHorDistOf(g.Position, r)))
                            foreach (var b in p.health.hediffSet.hediffs.Where(h => h.Bleeding && h.TendableNow()).ToList()) b.Tended(0.5f, 0.5f);
                        break;
                    }
                case GodType.Guardian:
                    {
                        int sev = G.stage >= 9 ? 3 : G.stage >= 5 ? 2 : 1;
                        foreach (var p in GenRadial.RadialDistinctThingsAround(g.Position, map, 6f, true).OfType<Pawn>().Where(p => p != g && p.Faction == Faction.OfPlayerSilentFail && p.RaceProps.Humanlike))
                            Aura(p, "VM_GuardianAura", sev);
                        break;
                    }
                case GodType.Awakened:
                    {
                        float r = Lerp(2f, 6f);
                        foreach (var p in near.Where(p => p.HostileTo(Faction.OfPlayerSilentFail) && p.Position.InHorDistOf(g.Position, r))) Aura(p, "VM_Foresight", G.stage);
                        break;
                    }
                case GodType.Machine:
                    {
                        foreach (var p in GenRadial.RadialDistinctThingsAround(g.Position, map, 8f, true).OfType<Pawn>().Where(p => p != g && p.Faction == Faction.OfPlayerSilentFail && MachineKin.Is(p)))
                        {
                            Aura(p, "VM_HiveMind", G.stage);
                            foreach (var inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) inj.Heal(0.5f);
                        }
                        if (G.stage >= 8)
                            foreach (var p in near.Where(p => p.Faction == Faction.OfPlayerSilentFail && p.RaceProps.Humanlike)) Aura(p, "VM_TargetingLink", 1);
                        break;
                    }
                case GodType.Tantric:
                    {
                        float r = G.stage >= 10 ? 6f : G.stage >= 5 ? 4f : 3f;
                        int sev = G.stage >= 10 ? 3 : G.stage >= 5 ? 2 : 1;
                        foreach (var p in near.Where(p => p.HostileTo(Faction.OfPlayerSilentFail) && p.RaceProps.Humanlike && AgeGate.Adult(p) && p.Position.InHorDistOf(g.Position, r))) Aura(p, "VM_Allured", sev);
                        if (G.stage >= 9 && hostiles)
                            foreach (var p in GenRadial.RadialDistinctThingsAround(g.Position, map, 6f, true).OfType<Pawn>().Where(p => p != g && G.loversSeen.Contains(p.thingIDNumber)))
                                Aura(p, "VM_LoverResolve", 1);
                        break;
                    }
            }
        }

        // once a day
        public static void Daily()
        {
            Pawn g = God; if (g == null) return;
            if (Is(GodType.Compassion, 5))
            {
                var missing = g.health.hediffSet.GetMissingPartsCommonAncestors().FirstOrDefault();
                if (missing != null) g.health.RestorePart(missing.Part);
                var scar = g.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(h => h.IsPermanent());
                if (scar != null) g.health.RemoveHediff(scar);
            }
            if (Is(GodType.Machine) && g.Spawned)
            {
                float chance = Lerp(0.02f, 0.10f);
                var trans = DefDatabase<TraitDef>.GetNamedSilentFail("Transhumanist");
                var purist = DefDatabase<TraitDef>.GetNamedSilentFail("BodyPurist");
                foreach (var p in GenRadial.RadialDistinctThingsAround(g.Position, g.Map, 10f, true).OfType<Pawn>().Where(p => p != g && p.Faction == Faction.OfPlayerSilentFail && p.RaceProps.Humanlike && p.story?.traits != null))
                {
                    if (!Rand.Chance(chance)) continue;
                    var pur = purist == null ? null : p.story.traits.GetTrait(purist);
                    if (pur != null) { p.story.traits.RemoveTrait(pur); continue; }
                    if (trans != null && !p.story.traits.HasTrait(trans) && !p.story.traits.allTraits.Any(t => t.def.ConflictsWith(trans)))
                    {
                        VT.granting = true;
                        try { p.story.traits.GainTrait(new Trait(trans)); } finally { VT.granting = false; }
                        Messages.Message(p.LabelShort + " has come to see the beauty of the machine.", p, MessageTypeDefOf.NeutralEvent);
                    }
                }
            }
            if (Is(GodType.Awakened) && g.ownership?.OwnedBed?.GetRoom() is Room room && room.GetStat(RoomStatDefOf.Impressiveness) > 100f)
            {
                var d = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_Detachment");
                if (d != null) g.needs?.mood?.thoughts?.memories?.TryGainMemory(d);
            }
        }

        // Adds the Transhumanist meme when nothing in his ideoligion clashes with it.
        public static void AddTranshumanistMeme(Pawn g)
        {
            var ideo = g?.Ideo; var trans = DefDatabase<MemeDef>.GetNamedSilentFail("Transhumanist");
            if (ideo == null || trans == null || ideo.memes.Contains(trans) || Godhead.MachineBlockedByBelief()) return;
            ideo.memes.Add(trans);
            ideo.RecachePrecepts();
        }

        // ---- sex bonuses (adults only; the caller already checked) ----
        public static void AfterLovin(Pawn god, Pawn partner)
        {
            if (God == null || god != God || partner == null) return;
            int s = G.stage;
            switch (G.god)
            {
                case GodType.Compassion:
                    if (s >= 3) Heal(partner, 0.8f);
                    if (s >= 7)
                    {
                        foreach (var h in partner.health.hediffSet.hediffs.Where(h => h.def.makesSickThought || h.def.lethalSeverity > 0f && h is HediffWithComps && !(h is Hediff_Injury) && h.def.isBad && h.def.tendable).ToList()) partner.health.RemoveHediff(h);
                        var scar = partner.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(h => h.IsPermanent());
                        if (scar != null) partner.health.RemoveHediff(scar);
                    }
                    if (s >= 10) { var missing = partner.health.hediffSet.GetMissingPartsCommonAncestors().FirstOrDefault(); if (missing != null) partner.health.RestorePart(missing.Part); }
                    break;
                case GodType.Guardian:
                    if (s >= 3) Give(partner, s >= 7 ? "VM_WarriorsVigor2" : "VM_WarriorsVigor");
                    if (s >= 10 && lastRaidWon > 0 && Find.TickManager.TicksGame - lastRaidWon < Day)
                        DevotionUtil.Gain(partner, MessiahMod.S.dGainLovin * 2f, god, GainSource.Other);
                    break;
                case GodType.Awakened:
                    if (s >= 3)
                    {
                        Give(partner, "VM_TantricLearning");
                        if (partner.psychicEntropy != null && partner.HasPsylink) partner.psychicEntropy.OffsetPsyfocusDirectly(0.2f);
                    }
                    if (s >= 7) { var sk = partner.skills?.skills.Where(x => !x.TotallyDisabled).OrderByDescending(x => x.Level).FirstOrDefault(); sk?.Learn(4000f, true); }
                    if (s >= 10 && Rand.Chance(0.25f)) partner.mindState?.inspirationHandler?.TryStartInspiration(DefDatabase<InspirationDef>.AllDefs.Where(i => i.Worker.InspirationCanOccur(partner)).RandomElementWithFallback());
                    break;
                case GodType.Machine:
                    if (s >= 3) FillSex(partner);
                    if (s >= 8) Mood(partner, "VM_MachineLove");
                    break;
                case GodType.Tantric:
                    if (s >= 2) Mood(partner, s >= 7 ? "VM_TantricLovin2" : "VM_TantricLovin");
                    if (s >= 4) Give(partner, "VM_Afterglow");
                    if (s >= 6) Heal(god, 1f);
                    if (s >= 7) DevotionUtil.Gain(partner, MessiahMod.S.dGainLovin, god, GainSource.Other);
                    break;
            }
        }

        static void Heal(Pawn p, float f) { foreach (var i in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).ToList()) i.Heal(i.Severity * f + 0.01f); }
        static void Give(Pawn p, string hediff) { var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null) return; var old = p.health.hediffSet.GetFirstHediffOfDef(d); if (old != null) p.health.RemoveHediff(old); p.health.AddHediff(d); }
        static void Mood(Pawn p, string thought) { var d = DefDatabase<ThoughtDef>.GetNamedSilentFail(thought); if (d != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(d); }
        static void FillSex(Pawn p) { var sex = DefDatabase<NeedDef>.GetNamedSilentFail("Sex"); var n = sex != null ? p.needs?.TryGetNeed(sex) : null; if (n != null) n.CurLevel = n.MaxLevel; }

        // ---- damage ----
        static bool redirecting;
        public static void PreDamage(Pawn victim, ref DamageInfo dinfo, ref bool absorbed)
        {
            Pawn g = God; if (g == null || absorbed || dinfo.Amount <= 0f) return;
            // Awakened: once per fight, a hit that would bring him down misses.
            if (victim == g && G.god == GodType.Awakened && g.health.summaryHealth.SummaryHealthPercent < 0.4f && Find.TickManager.TicksGame - cheatDeathTick > Day)
            {
                cheatDeathTick = Find.TickManager.TicksGame; absorbed = true;
                MoteMaker.ThrowText(g.DrawPos, g.Map, "Foreseen", 2f); return;
            }
            // Guardian: allies within 1 tile pass part of the damage to him.
            if (!redirecting && victim != g && G.god == GodType.Guardian && g.Spawned && victim.Spawned && victim.Map == g.Map && victim.Faction == Faction.OfPlayerSilentFail
                && victim.Position.InHorDistOf(g.Position, 1.5f) && !g.Downed)
            {
                float pct = Lerp(0.10f, 0.50f) * (1f - vowPenalty);
                float moved = dinfo.Amount * pct;
                if (moved < 0.5f) return;
                dinfo.SetAmount(dinfo.Amount - moved);
                redirecting = true;
                try { g.TakeDamage(new DamageInfo(dinfo.Def, moved, dinfo.ArmorPenetrationInt, dinfo.Angle, dinfo.Instigator)); }
                finally { redirecting = false; }
            }
        }

        public static void PostDamage(Pawn victim, DamageInfo dinfo, float dealt)
        {
            Pawn g = God; if (g == null || victim != g || dealt <= 0f || !g.Spawned) return;
            if (G.god == GodType.Compassion)
            {
                float r = Lerp(3f, 8f);
                foreach (var p in GenRadial.RadialDistinctThingsAround(g.Position, g.Map, r, true).OfType<Pawn>().Where(p => p != g && p.Faction == Faction.OfPlayerSilentFail))
                    foreach (var i in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).Take(3).ToList()) i.Heal(dealt * 0.5f);
            }
        }

        public static void Downed(Pawn p)
        {
            if (God == null || G.god != GodType.Guardian || p.Faction != Faction.OfPlayerSilentFail || !p.RaceProps.Humanlike || p == God) return;
            if (p.Spawned && Hostiles(p.Map)) vowPenalty = Mathf.Min(0.8f, vowPenalty + 0.2f);
        }
    }

    // ---------------- Patches ----------------
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class Patch_GodPreDamage
    {
        static void Postfix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            try { GodPassives.PreDamage(__instance, ref dinfo, ref absorbed); } catch (Exception e) { Log.Warning("[Messiah] god damage: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class Patch_GodPostDamage
    {
        static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt) { try { GodPassives.PostDamage(__instance, dinfo, totalDamageDealt); } catch { } }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
    public static class Patch_GodDowned
    {
        static readonly AccessTools.FieldRef<Pawn_HealthTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_HealthTracker, Pawn>("pawn");
        static void Postfix(Pawn_HealthTracker __instance) { try { GodPassives.Downed(fPawn(__instance)); HolyWar.Downed(fPawn(__instance)); } catch { } }
    }

    // Guardian: dodging a melee blow strikes back.
    [HarmonyPatch(typeof(Verb_MeleeAttack), "SoundDodge")]
    public static class Patch_GodCounter
    {
        static void Postfix(Verb_MeleeAttack __instance, Thing target)
        {
            if (!(target is Pawn g) || g != GodPassives.God || !GodPassives.Is(GodType.Guardian) || g.Downed) return;
            Pawn attacker = __instance.CasterPawn; if (attacker == null || attacker.Dead) return;
            float dmg = 10f * g.GetStatValue(StatDefOf.MeleeDamageFactor);
            attacker.TakeDamage(new DamageInfo(DamageDefOf.Blunt, dmg, 0.2f, -1f, g));
            MoteMaker.ThrowText(g.DrawPos, g.Map, "Counter", 1.9f);
        }
    }

    // Guardian: bullets miss him more often.
    [HarmonyPatch(typeof(Bullet), "Impact")]
    public static class Patch_GodRangedDodge
    {
        static void Prefix(ref Thing hitThing)
        {
            if (!(hitThing is Pawn g) || g != GodPassives.God || !GodPassives.Is(GodType.Guardian, 3)) return;
            int s = GodheadGame.Inst.stage;
            float chance = s >= 9 ? 0.30f : s >= 6 ? 0.20f : 0.10f;
            if (Rand.Chance(chance)) { MoteMaker.ThrowText(g.DrawPos, g.Map, "TextMote_Dodge".Translate(), 1.9f); hitThing = null; }
        }
    }

    // Machine God: hostile mechs do not pick him first. Tantric God (stage 9+): a fifth of enemies pass him over.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
    public static class Patch_GodThreat
    {
        static void Postfix(Pawn __instance, IAttackTargetSearcher disabledFor, ref bool __result)
        {
            if (__result || disabledFor == null || __instance != GodPassives.God) return;
            Pawn seeker = disabledFor.Thing as Pawn; if (seeker == null) return;
            int now = Find.TickManager.TicksGame;
            if (GodPassives.Is(GodType.Machine) && MachineKin.Is(seeker) && now - __instance.mindState.lastAttackTargetTick > 600) __result = true;
            else if (GodPassives.Is(GodType.Tantric, 9) && seeker.RaceProps.Humanlike && (seeker.thingIDNumber + now / 2500) % 5 == 0) __result = true;
        }
    }

    // Machine God: moods reach him less at every stage (90% at stage 1 down to 10% at stage 9). Stage 10 is emotionless.
    [HarmonyPatch(typeof(ThoughtHandler), nameof(ThoughtHandler.TotalMoodOffset))]
    public static class Patch_GodEmotionless
    {
        static void Postfix(ThoughtHandler __instance, ref float __result) { if (__instance.pawn == GodPassives.God && GodPassives.Is(GodType.Machine)) __result *= GodPassives.MachineFeeling; }
    }

    // Machine God stage 10 gives no Messiah mood buffs. Tantric God stage 3+ never feels jealousy.
    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new[] { typeof(Thought_Memory), typeof(Pawn) })]
    public static class Patch_GodNoBuffs
    {
        static readonly HashSet<string> Buffs = new HashSet<string> { "VM_BlessedPresence", "VM_MessiahKindness", "VM_MessiahUnion", "VM_MessiahUnionOpinion", "VM_TakenByMessiah", "VM_FirstTimeMessiah", "VM_FilledByMessiah", "VM_LayWithMessiah", "VM_TakenAsConsortBlessed" };
        static bool Prefix(MemoryThoughtHandler __instance, Thought_Memory newThought)
        {
            if (newThought?.def == null || GodPassives.God == null) return true;
            if (GodPassives.Is(GodType.Machine, 10) && Buffs.Contains(newThought.def.defName) && __instance.pawn != GodPassives.God) return false;
            if (__instance.pawn == GodPassives.God && GodPassives.Is(GodType.Tantric, 3))
            {
                string n = newThought.def.defName;
                if (n.Contains("Jealous") || n.Contains("HaremEnvy") || n.Contains("Cheated")) return false;
            }
            return true;
        }
    }
}
