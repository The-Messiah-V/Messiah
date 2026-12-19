using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MessiahGene
{
    // ---------------- Devotion cost ----------------
    public class CompProperties_GodDevotionCost : CompProperties_AbilityEffect
    {
        public float cost;
        public CompProperties_GodDevotionCost() { compClass = typeof(CompAbility_GodDevotionCost); }
    }

    public class CompAbility_GodDevotionCost : CompAbilityEffect
    {
        public new CompProperties_GodDevotionCost Props => (CompProperties_GodDevotionCost)props;
        // Attachment: the Tantric God pays 25% more after 3 days without lovin'.
        public float Cost
        {
            get
            {
                var G = GodheadGame.Inst;
                float c = Props.cost;
                // small powers get cheaper as he rises: full price at stage 1, half at stage 10
                if (G != null && Props.cost <= 12f) c = Mathf.Max(1f, Mathf.Round(c * Mathf.Lerp(1f, 0.8f, (G.stage - 1) / 9f)));
                if (G != null && G.god == GodType.Tantric && (G.lastLovinTick < 0 || Find.TickManager.TicksGame - G.lastLovinTick > 3 * 60000)) c *= 1.25f;
                return c;
            }
        }
        public override bool GizmoDisabled(out string reason)
        {
            if (!Godhead.Enabled) { reason = "Godhead is turned off."; return true; }
            if (Godhead.Grace < Cost) { reason = "Needs " + Mathf.CeilToInt(Cost) + " " + Godhead.PowerName + "."; return true; }
            reason = null; return false;
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { Godhead.SpendGrace(Cost); }
        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) => Godhead.PowerName + ": " + Mathf.CeilToInt(Cost);
    }

    // ---------------- Effects ----------------
    public class CompProperties_GodEffect : CompProperties_AbilityEffect
    {
        public string effect;
        public float radius;
        public CompProperties_GodEffect() { compClass = typeof(CompAbility_GodEffect); }
    }

    public class CompAbility_GodEffect : CompAbilityEffect
    {
        public new CompProperties_GodEffect Props => (CompProperties_GodEffect)props;
        Pawn Caster => parent.pawn;
        Map Map => Caster.Map;
        const int Hour = 2500, Day = 60000;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            switch (Props.effect)
            {
                case "Raise":
                    if (!(target.Thing is Corpse c) || !c.InnerPawn.RaceProps.Humanlike) { if (throwMessages) Messages.Message("Target a dead person.", MessageTypeDefOf.RejectInput, false); return false; }
                    return true;
                case "Dharma":
                    if (p == null || p.Faction != Faction.OfPlayerSilentFail || !p.RaceProps.Humanlike) return false;
                    if (GodheadGame.Inst.dharmaUsed.Contains(p.thingIDNumber)) { if (throwMessages) Messages.Message(p.LabelShort + " has already been taught.", MessageTypeDefOf.RejectInput, false); return false; }
                    return true;
                case "Remake":
                    if (p == null || p.Faction != Faction.OfPlayerSilentFail || !p.RaceProps.Humanlike) return false;
                    if (GodheadGame.Inst.remakeUsed.Contains(p.thingIDNumber)) { if (throwMessages) Messages.Message(p.LabelShort + " has already been remade.", MessageTypeDefOf.RejectInput, false); return false; }
                    return true;
                case "Embrace":
                    return p != null && p != Caster && p.RaceProps.Humanlike && AgeGate.Adult(p) && p.Faction == Faction.OfPlayerSilentFail;
                case "Kneel":
                case "Charm":
                    return p != null && p.RaceProps.Humanlike && p.HostileTo(Caster) && !p.Downed;
                case "Insight":
                case "Mend":
                    return p != null && p.RaceProps.Humanlike && !p.HostileTo(Caster);
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            try { Do(target); }
            catch (Exception e) { Log.Warning("[Messiah] " + Props.effect + " failed: " + e.Message); }
        }

        IEnumerable<Pawn> PawnsAround(IntVec3 c, float r) =>
            GenRadial.RadialDistinctThingsAround(c, Map, r, true).OfType<Pawn>().Where(p => p.Spawned && !p.Dead).ToList();
        IEnumerable<Pawn> Allies(IntVec3 c, float r) => PawnsAround(c, r).Where(p => p.Faction == Faction.OfPlayerSilentFail || (p.Faction != null && !p.HostileTo(Faction.OfPlayerSilentFail) && p.RaceProps.Humanlike));
        IEnumerable<Pawn> Enemies(IntVec3 c, float r) => PawnsAround(c, r).Where(p => p.HostileTo(Faction.OfPlayerSilentFail));
        static void Give(Pawn p, string hediff) { var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null) return; var old = p.health.hediffSet.GetFirstHediffOfDef(d); if (old != null) p.health.RemoveHediff(old); p.health.AddHediff(d); }
        static void Mood(Pawn p, string thought) { var d = DefDatabase<ThoughtDef>.GetNamedSilentFail(thought); if (d != null) p.needs?.mood?.thoughts?.memories?.TryGainMemory(d); }
        static void HealMost(Pawn p, float fraction)
        {
            foreach (var inj in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i => !i.IsPermanent()).ToList())
                inj.Heal(inj.Severity * fraction + 0.01f);
        }
        static void TendAll(Pawn p)
        {
            foreach (var h in p.health.hediffSet.hediffs.Where(h => h.TendableNow()).ToList()) h.Tended(1f, 1f);
        }
        void Flash(IntVec3 c, float scale = 2f) { FleckMaker.Static(c, Map, FleckDefOf.PsycastAreaEffect, scale); }
        void Bolt(Pawn victim, int dmg)
        {
            // Visual and sound of a lightning strike, but damage only lands on the chosen enemy.
            Map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningFlash(Map));
            FleckMaker.ThrowLightningGlow(victim.DrawPos, Map, 2f);
            SoundDefOf.Thunder_OnMap.PlayOneShot(new TargetInfo(victim.Position, Map));
            victim.TakeDamage(new DamageInfo(DamageDefOf.Flame, dmg, 1f, -1f, Caster));
            if (!victim.Dead) victim.stances?.stunner?.StunFor(120, Caster);
        }

        void Do(LocalTargetInfo target)
        {
            Pawn t = target.Pawn;
            IntVec3 cell = target.Cell.IsValid ? target.Cell : Caster.Position;
            switch (Props.effect)
            {
                // ---- Compassionate One ----
                case "Mend": HealMost(t, 0.9f); Flash(t.Position, 1.5f); break;
                case "Calm":
                    foreach (var p in Allies(Caster.Position, 10f))
                    {
                        if (p.InMentalState) p.MentalState.RecoverFromState();
                        Give(p, "VM_CalmBlessing");
                    }
                    Flash(Caster.Position, 10f); break;
                case "ThousandArms":
                    foreach (var p in Allies(Caster.Position, 12f)) { TendAll(p); HealMost(p, 0.5f); }
                    Flash(Caster.Position, 12f); break;
                case "Plenty":
                    {
                        int n = Mathf.Max(4, PawnsFinder.AllMaps_FreeColonists.Count() * 4);
                        var meal = ThingMaker.MakeThing(ThingDefOf.MealSimple); meal.stackCount = n;
                        GenPlace.TryPlaceThing(meal, Caster.Position, Map, ThingPlaceMode.Near);
                        Flash(Caster.Position, 3f); break;
                    }
                case "Raise":
                    {
                        Pawn dead = (target.Thing as Corpse)?.InnerPawn;
                        if (dead != null && ResurrectionUtility.TryResurrect(dead))
                            Messages.Message(dead.LabelShort + " has been raised.", dead, MessageTypeDefOf.PositiveEvent);
                        break;
                    }
                // ---- Guardian of Heaven ----
                case "Smite": if (t != null) Bolt(t, 30); else { Map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningFlash(Map)); } break;
                case "Terror":
                    foreach (var p in Enemies(Caster.Position, 8f).Where(p => p.RaceProps.Humanlike && !p.Downed))
                        p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.PanicFlee, null, true);
                    Flash(Caster.Position, 8f); break;
                case "Bulwark":
                    {
                        var d = DefDatabase<ThingDef>.GetNamedSilentFail("BulletShieldPsychic");
                        if (d != null) GenSpawn.Spawn(ThingMaker.MakeThing(d), Caster.Position, Map);
                        break;
                    }
                case "Kneel":
                    t.equipment?.DropAllEquipment(t.Position, true);
                    Give(t, "VM_Kneeling"); break;
                case "Wrath":
                    {
                        var foes = Enemies(cell, 8f).Where(p => !p.Downed).Take(10).ToList();
                        foreach (var p in foes) Bolt(p, 35);
                        break;
                    }
                // ---- Awakened One ----
                case "Insight": Give(t, "VM_Insight"); Flash(t.Position, 1.5f); break;
                case "Stillness":
                    foreach (var p in Enemies(cell, 4f)) p.stances?.stunner?.StunFor(600, Caster);
                    Flash(cell, 4f); break;
                case "Visions":
                    GodheadGame.Inst.visionsUntil = Find.TickManager.TicksGame + 3 * Day;
                    Messages.Message(Caster.LabelShort + " sees what is coming. The next major threat in the next 3 days will be foretold.", Caster, MessageTypeDefOf.PositiveEvent);
                    break;
                case "Dharma":
                    {
                        var sk = t.skills?.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => (int)s.passion).ThenBy(s => s.Level).FirstOrDefault();
                        if (sk != null) { sk.Level = Mathf.Min(20, sk.Level + 2); GodheadGame.Inst.dharmaUsed.Add(t.thingIDNumber); Messages.Message(t.LabelShort + " has been taught the Dharma (" + sk.def.label + " +2).", t, MessageTypeDefOf.PositiveEvent); }
                        break;
                    }
                case "Enlightenment":
                    foreach (var p in Map.mapPawns.FreeColonistsSpawned) { Give(p, "VM_Enlightened"); Mood(p, "VM_EnlightenedMood"); }
                    Flash(Caster.Position, 20f); break;
                // ---- Machine God ----
                case "Overload":
                    GenExplosion.DoExplosion(cell, Map, 4.9f, DamageDefOf.EMP, Caster, ignoredThings: Map.mapPawns.FreeColonistsSpawned.Cast<Thing>().ToList()); break;
                case "Command": TakeMechs(8f, int.MaxValue, Day, 1.8f); break;
                case "Remake": Remake(t); break;
                case "Chassis": Give(Caster, "VM_HardenedChassis"); break;
                case "Singularity":
                    {
                        int free = Caster.mechanitor == null ? 0 : Mathf.Max(0, Caster.mechanitor.TotalBandwidth - Caster.mechanitor.UsedBandwidth);
                        TakeMechs(25f, free * 2, 2 * Hour, 99f);
                        foreach (var p in Enemies(Caster.Position, 25f).Where(p => MachineKin.Is(p))) p.stances?.stunner?.StunFor(1800, Caster);
                        foreach (var b in GenRadial.RadialDistinctThingsAround(Caster.Position, Map, 25f, true).OfType<Building_Turret>().Where(b => b.HostileTo(Faction.OfPlayerSilentFail)).ToList())
                            b.TakeDamage(new DamageInfo(DamageDefOf.EMP, 50, 0f, -1f, Caster));
                        Flash(Caster.Position, 25f); break;
                    }
                // ---- Tantric God ----
                case "Embrace":
                    FillSex(t); Mood(t, "VM_Embraced");
                    FleckMaker.ThrowMetaIcon(t.Position, Map, FleckDefOf.Heart); break;
                case "Charm":
                    t.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, null, true);
                    FleckMaker.ThrowMetaIcon(t.Position, Map, FleckDefOf.Heart); break;
                case "Blessed": Give(Caster, "VM_BlessedConception"); break;
                case "Union":
                    foreach (var p in Map.mapPawns.FreeColonistsSpawned.Where(p => AgeGate.Adult(p)))
                    {
                        Mood(p, "VM_RiteOfUnion");
                        if (p.needs?.TryGetNeed(DDefOf.VM_Devotion) is Need n) n.CurLevel = Mathf.Min(n.MaxLevel, n.CurLevel + 10f);
                        FleckMaker.ThrowMetaIcon(p.Position, Map, FleckDefOf.Heart);
                    }
                    break;
                case "Bliss": Bliss(); break;
            }
        }

        static void FillSex(Pawn p)
        {
            var sex = DefDatabase<NeedDef>.GetNamedSilentFail("Sex");
            var n = sex != null ? p.needs?.TryGetNeed(sex) : null;
            if (n != null) n.CurLevel = n.MaxLevel;
        }

        void Bliss()
        {
            var adults = Map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead && AgeGate.Adult(p)).ToList();
            var cam = Find.CameraDriver.MapPosition;
            var sound = DefDatabase<SoundDef>.GetNamedSilentFail("Cum");
            int played = 0;
            foreach (var p in adults.OrderBy(p => p.Position.DistanceToSquared(cam)))
            {
                FillSex(p);
                if (p.HostileTo(Faction.OfPlayerSilentFail)) { p.stances?.stunner?.StunFor(480, Caster); Give(p, "VM_Dazed"); }
                else { p.stances?.stunner?.StunFor(120, Caster, false, false); Mood(p, "VM_Bliss"); }
                FleckMaker.ThrowMetaIcon(p.Position, Map, FleckDefOf.Heart);
                if (sound != null && played < 8 && Map == Find.CurrentMap) { sound.PlayOneShot(new TargetInfo(p.Position, Map)); played++; }
            }
            TantricGod.AfterBliss(Caster);
        }

        void TakeMechs(float radius, int bandwidthLimit, int duration, float maxSize)
        {
            if (Caster.mechanitor == null) return;
            int used = 0;
            foreach (var mech in Enemies(Caster.Position, radius).Where(p => p.RaceProps.IsMechanoid && !p.Downed).OrderBy(p => p.GetStatValue(StatDefOf.BandwidthCost)))
            {
                int cost = Mathf.CeilToInt(mech.GetStatValue(StatDefOf.BandwidthCost));
                if (used + cost > bandwidthLimit) continue;
                if (mech.BodySize > maxSize && !Rand.Chance(0.5f)) continue; // large mechs resist
                used += cost;
                GodMechs.Take(mech, Caster, duration);
            }
        }

        static readonly string[] RemakeParts = { "BionicArm", "BionicLeg", "BionicEye", "BionicEar", "BionicSpine", "BionicHeart", "BionicStomach" };
        void Remake(Pawn p)
        {
            foreach (var name in RemakeParts.InRandomOrder())
            {
                var hd = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (hd == null || p.health.hediffSet.hediffs.Any(h => h.def == hd)) continue;
                GodGains.ImplantOne(p, name);
                GodheadGame.Inst.remakeUsed.Add(p.thingIDNumber);
                Messages.Message(p.LabelShort + " has been remade.", p, MessageTypeDefOf.PositiveEvent);
                return;
            }
            Messages.Message(p.LabelShort + " has nothing left to remake.", p, MessageTypeDefOf.RejectInput, false);
        }
    }

    // Mechs taken by Command Machines or Singularity go back to their faction when time runs out.
    public static class GodMechs
    {
        public static void Take(Pawn mech, Pawn god, int duration)
        {
            var G = GodheadGame.Inst;
            G.takenMechs.Add(mech); G.takenFactions.Add(mech.Faction); G.takenUntil.Add(Find.TickManager.TicksGame + duration);
            mech.SetFaction(Faction.OfPlayerSilentFail);
            if (ModsConfig.BiotechActive && god.mechanitor != null && mech.GetOverseer() == null)
                god.relations.AddDirectRelation(PawnRelationDefOf.Overseer, mech);
        }
        public static void Tick(int now)
        {
            var G = GodheadGame.Inst;
            for (int i = G.takenMechs.Count - 1; i >= 0; i--)
            {
                if (G.takenUntil[i] > now) continue;
                Pawn m = G.takenMechs[i]; Faction f = G.takenFactions[i];
                G.takenMechs.RemoveAt(i); G.takenFactions.RemoveAt(i); G.takenUntil.RemoveAt(i);
                if (m == null || m.Dead || m.Destroyed) continue;
                if (MachineGod.TryKeep(m)) continue;
                var ov = m.GetOverseer();
                if (ov != null) ov.relations.TryRemoveDirectRelation(PawnRelationDefOf.Overseer, m);
                m.SetFaction(f != null && !f.defeated ? f : Faction.OfMechanoids);
                Messages.Message(m.LabelShort + " has broken free of the Machine God.", m, MessageTypeDefOf.NegativeEvent);
            }
        }
    }

    // ---------------- Holy power fuels psycasts ----------------
    // A god has no psyfocus of his own. His psyfocus bar is the followers' devotion (200 devotion = a full bar),
    // and anything that spends psyfocus (vanilla psycasts, Vanilla Psycasts Expanded, other mods) spends devotion.
    // Neural heat still applies. The Machine God is not psychic at all.
    public static class GodPsy
    {
        public const float PerFocus = 100f;   // 100 Grace is one full vanilla psyfocus bar
        public static readonly AccessTools.FieldRef<Pawn_PsychicEntropyTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_PsychicEntropyTracker, Pawn>("pawn");
        public static bool Fuels(Pawn p) => Godhead.Enabled && Godhead.IsGod(p) && !GodPassives.Is(GodType.Machine);
        public const float MinCost = 5f;   // the cheapest psycasts would otherwise cost 2-6 devotion, far below his own abilities
        public static float Cost(AbilityDef d) => Mathf.Max(MinCost, d.PsyfocusCost * PerFocus);
        static int cacheTick = -1; static float cache;
        public static float Focus()
        {
            int t = Find.TickManager.TicksGame;
            if (t != cacheTick) { cacheTick = t; cache = Mathf.Clamp01(Godhead.Grace / PerFocus); }
            return cache;
        }
        public static void Dirty() { cacheTick = -1; }
    }

    [HarmonyPatch(typeof(Psycast), nameof(Psycast.CanCast), MethodType.Getter)]
    public static class Patch_GodPsyCanCast
    {
        static void Postfix(Psycast __instance, ref AcceptanceReport __result)
        {
            if (!GodPsy.Fuels(__instance.pawn)) return;
            if (__result.Accepted && Godhead.Grace < GodPsy.Cost(__instance.def)) __result = new AcceptanceReport("Needs " + Mathf.CeilToInt(GodPsy.Cost(__instance.def)) + " Grace.");
        }
    }

    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.CurrentPsyfocus), MethodType.Getter)]
    public static class Patch_GodPsyfocus
    {
        static void Postfix(Pawn_PsychicEntropyTracker __instance, ref float __result) { if (GodPsy.Fuels(GodPsy.fPawn(__instance))) __result = GodPsy.Focus(); }
    }

    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.OffsetPsyfocusDirectly))]
    public static class Patch_GodPsyfocusSpend
    {
        static bool Prefix(Pawn_PsychicEntropyTracker __instance, float offset)
        {
            if (offset >= 0f || !GodPsy.Fuels(GodPsy.fPawn(__instance))) return true;
            Godhead.SpendGrace(Mathf.Min(Mathf.Max(GodPsy.MinCost, -offset * GodPsy.PerFocus), Godhead.Grace));
            GodPsy.Dirty();
            return false;
        }
    }

    // ---------------- Visions: big threats are foretold and delayed 6 hours ----------------
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    public static class Patch_GodVisions
    {
        static bool Prefix(IncidentWorker __instance, IncidentParms parms, ref bool __result)
        {
            var G = GodheadGame.Inst;
            if (G == null || !Godhead.Enabled || G.visionsUntil < Find.TickManager.TicksGame) return true;
            var def = __instance.def;
            if (def?.category != IncidentCategoryDefOf.ThreatBig || parms.forced || !(parms.target is Map map) || !map.IsPlayerHome) return true;
            G.visionsUntil = -1;
            parms.forced = true;
            Find.Storyteller.incidentQueue.Add(def, Find.TickManager.TicksGame + 6 * 2500, parms);
            Find.LetterStack.ReceiveLetter("Vision: " + def.LabelCap, "The Awakened One has seen it: " + def.label + " will come in about 6 hours.", LetterDefOf.ThreatBig);
            __result = true;
            return false;
        }
    }
}
