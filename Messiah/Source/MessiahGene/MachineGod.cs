using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MessiahGene
{
    // ---------------- Machine God: the Archotech Sovereign ----------------
    // Archotech frame, Core processes, mech archochips, Mech Communion, Archotech Forge, Mind Upload.
    public class ArchoGame : GameComponent
    {
        public static ArchoGame Inst;
        public List<string> procs = new List<string>();
        public int uploadReadyTick = -1;      // Mind Upload cooldown
        public int resurrectAt = -1;           // pending upload restore
        public Pawn uploaded;                  // the dead god waiting to be restored
        public Map homeMap;
        public float mercy;                    // Compassionate One: Mercy pool
        public int phoenixReadyTick = -1;
        public float aegis;                    // Guardian: Aegis shield pool
        public int wallReadyTick = -1, nirvanaReadyTick = -1;
        public List<int> blessedLovers = new List<int>();
        public int cradleBuildTicks;           // progress toward rebuilding the next lost part

        public ArchoGame(Game g) { Inst = this; }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref procs, "procs", LookMode.Value);
            Scribe_Values.Look(ref uploadReadyTick, "uploadReadyTick", -1);
            Scribe_Values.Look(ref resurrectAt, "resurrectAt", -1);
            Scribe_References.Look(ref uploaded, "uploaded");
            Scribe_References.Look(ref homeMap, "homeMap");
            Scribe_Values.Look(ref mercy, "mercy");
            Scribe_Values.Look(ref phoenixReadyTick, "phoenixReadyTick", -1);
            Scribe_Values.Look(ref aegis, "aegis");
            Scribe_Values.Look(ref wallReadyTick, "wallReadyTick", -1);
            Scribe_Values.Look(ref nirvanaReadyTick, "nirvanaReadyTick", -1);
            Scribe_Collections.Look(ref blessedLovers, "blessedLovers", LookMode.Value);
            Scribe_Values.Look(ref cradleBuildTicks, "cradleBuildTicks");
            if (blessedLovers == null) blessedLovers = new List<int>();
            if (procs == null) procs = new List<string>();
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (resurrectAt >= 0 && now >= resurrectAt) { try { MachineGod.Restore(); } catch (Exception e) { Log.Error("[Messiah] mind upload: " + e); resurrectAt = -1; } }
            GodAnim.Tick();
            if (now % 30 == 7) { try { GodSkin.UpdateEyes(Godhead.Messiah); } catch (Exception e) { Log.ErrorOnce("[Messiah] god eyes: " + e, 7741035); } }
            if (now % 250 == 60) { try { HolyWar.Steer(); } catch (Exception e) { Log.ErrorOnce("[Messiah] raid aims: " + e, 7741061); } }
            if (now % 250 != 130) return;
            OtherGodsTick.Tick();
            try { CompassionGod.Tick(now); } catch (Exception e) { Log.ErrorOnce("[Messiah] compassion: " + e, 7741033); }
            try { MachineGod.Tick(now); } catch (Exception e) { Log.ErrorOnce("[Messiah] machine god: " + e, 7741031); }
            if (now % 60000 == 1380) { try { CompassionGod.Daily(); } catch (Exception e) { Log.ErrorOnce("[Messiah] compassion daily: " + e, 7741034); } }
            if (now % 60000 == 1380) { try { MachineGod.Daily(); } catch (Exception e) { Log.ErrorOnce("[Messiah] machine god daily: " + e, 7741032); } }
        }
    }

    public static class MachineGod
    {
        public const int UploadCooldown = 60 * 60000;
        static ArchoGame A => ArchoGame.Inst;

        public class Proc { public string key, label, desc, icon, hediff; public int cost; }
        public static readonly Proc[] Procs =
        {
            new Proc { key = "Combat",  cost = 2, hediff = "VM_Proc_Combat",      icon = "UI/Godhead/Gizmos/VM_Gz_CombatPrediction",            label = "Combat Prediction", desc = "Predicts every incoming blow and shot. Better aim, melee hit and dodge." },
            new Proc { key = "Fab",     cost = 1, hediff = "VM_Proc_Fabrication", icon = "UI/Godhead/Gizmos/VM_Gz_Fabrication",   label = "Fabrication",       desc = "Turns spare cycles to work. Much faster work and crafting." },
            new Proc { key = "Overmind",cost = 2, hediff = null,                  icon = "UI/Godhead/Gizmos/VM_Gz_Overmind",    label = "Overmind",          desc = "Drives every mech he oversees directly. Their archochips run 3 tiers higher." },
            new Proc { key = "Repair",  cost = 1, hediff = null,                  icon = "UI/Godhead/Gizmos/VM_Gz_RepairSwarm", label = "Repair Swarm",      desc = "Nanites repair the Machine God and every mech under its command, a little at a time." },
        };

        public static Pawn God => GodPassives.Is(GodType.Machine) ? Godhead.Messiah : null;
        public static int Stage => GodheadGame.Inst?.stage ?? 0;
        public static bool On(string key) => God != null && A != null && A.procs.Contains(key);

        public static IEnumerable<Pawn> Mechs(Pawn g)
        {
            if (g?.mechanitor == null) return Enumerable.Empty<Pawn>();
            return g.mechanitor.OverseenPawns.Where(p => p != null && !p.Dead);
        }

        // Budget: 1 + a third of his stage + one per 4 mechs he oversees, max 6.
        public static int Budget(Pawn g) => Mathf.Min(6, 1 + Stage / 3 + Mechs(g).Count() / 4);
        public static int Used() => A == null ? 0 : Procs.Where(p => A.procs.Contains(p.key)).Sum(p => p.cost);

        public static void Toggle(Proc p)
        {
            if (A.procs.Contains(p.key)) A.procs.Remove(p.key);
            else if (Used() + p.cost <= Budget(God)) A.procs.Add(p.key);
            else Messages.Message("Not enough processing budget for " + p.label + ".", MessageTypeDefOf.RejectInput, false);
        }

        static void Set(Pawn p, string hediff, float sev, bool want)
        {
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(hediff); if (d == null || p?.health == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(d);
            if (!want) { if (h != null) p.health.RemoveHediff(h); return; }
            if (h == null) h = p.health.AddHediff(d);
            if (h.Severity != sev) h.Severity = sev;
        }

        public static void Tick(int now)
        {
            Pawn g = Godhead.Messiah;
            GodSkin.Update(g);
            bool machine = g != null && GodPassives.Is(GodType.Machine);
            if (!machine)
            {
                if (g != null) { Set(g, "VM_ArchoFrame", 1, false); foreach (var pr in Procs) if (pr.hediff != null) Set(g, pr.hediff, 1, false); }
                return;
            }
            if (g.Dead) return;
            Set(g, "VM_ArchoFrame", Stage, true);

            // budget can shrink (fewer mechs, lower stage): drop processes from the end until it fits
            while (Used() > Budget(g) && A.procs.Count > 0) A.procs.RemoveAt(A.procs.Count - 1);
            foreach (var pr in Procs) if (pr.hediff != null) Set(g, pr.hediff, Stage, A.procs.Contains(pr.key));

            int chip = Stage + (On("Overmind") ? 3 : 0);
            foreach (var m in Mechs(g).ToList())
            {
                Set(m, "VM_ArchoChip", chip, true);
                if (On("Repair")) HealOne(m, 2f);
            }
            if (On("Repair")) HealOne(g, 1f);
            RepairCradle.Repair(g);
        }

        static void HealOne(Pawn p, float amount)
        {
            var inj = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).FirstOrDefault();
            if (inj != null) inj.Heal(amount);
        }

        public static void Daily() { }   // lost parts are rebuilt in the repair cradle now (see RepairCradle)

        // Rebuilds one lost part. With the Regeneration Matrix (stage 7+) limbs and eyes come back archotech.
        public static BodyPartRecord RebuildOne(Pawn g)
        {
            var missing = g.health.hediffSet.GetMissingPartsCommonAncestors().FirstOrDefault();
            if (missing == null) return null;
            var part = missing.Part;
            g.health.RestorePart(part);
            if (Stage >= 7)
            {
                string arch = part.def.defName == "Arm" || part.def.defName == "Shoulder" ? "ArchotechArm" : part.def.defName == "Leg" ? "ArchotechLeg" : part.def.defName == "Eye" ? "ArchotechEye" : null;
                var hd = arch == null ? null : DefDatabase<HediffDef>.GetNamedSilentFail(arch);
                if (hd != null)
                {
                    var target = part.def.defName == "Shoulder" ? part.GetDirectChildParts().FirstOrDefault(c => c.def.defName == "Arm") ?? part : part;
                    g.health.AddHediff(HediffMaker.MakeHediff(hd, g, target), target);
                }
            }
            Messages.Message(g.LabelShort + "'s repair cradle has rebuilt " + MessiahUtil.His(g) + " " + part.Label + ".", g, MessageTypeDefOf.PositiveEvent);
            return part;
        }

        // Mech Communion (stage 6+): a mech taken with Command stays his if he has the bandwidth.
        public static bool TryKeep(Pawn mech)
        {
            Pawn g = God; if (g == null || Stage < 6 || g.mechanitor == null || mech == null || mech.Dead) return false;
            int cost = (int)mech.GetStatValue(StatDefOf.BandwidthCost);
            if (mech.GetOverseer() != g) return false;
            if (g.mechanitor.TotalBandwidth - g.mechanitor.UsedBandwidth < 0) return false; // already counted while borrowed
            Messages.Message(mech.LabelShort + " has joined the Machine God for good.", mech, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        // Mind Upload (stage 10): his mind is backed up. When he dies he returns 12 hours later, once every
        // 60 days. If his body survived he wakes in it; if it was destroyed he is rebuilt from the backup
        // at the colony (his archotech parts are part of the backup).
        public static void OnDeath(Pawn p)
        {
            if (A == null || p == null) return;   // caller checked he was a stage 10 Machine God before he died
            int now = Find.TickManager.TicksGame;
            if (A.uploadReadyTick > now) return;
            A.uploaded = p; A.resurrectAt = now + 30000; A.uploadReadyTick = now + UploadCooldown;
            A.homeMap = p.MapHeld;
            Find.LetterStack.ReceiveLetter("Mind upload", p.LabelShort + "'s mind was backed up as " + MessiahUtil.His(p) + " body failed. In 12 hours " + MessiahUtil.He(p) + " returns: in " + MessiahUtil.His(p) + " own body if it survives, or in a new archotech body if it does not.", LetterDefOf.NeutralEvent, p.Corpse ?? (LookTargets)p);
        }

        public static bool Holding(Pawn p) => A != null && A.uploaded != null && A.uploaded == p;

        public static void Restore()
        {
            var p = A.uploaded; A.resurrectAt = -1; A.uploaded = null;
            if (p == null || !p.Dead) return;
            var corpse = p.Corpse;
            bool body = corpse != null && !corpse.Destroyed && corpse.SpawnedOrAnyParentSpawned;
            if (!body && corpse != null && !corpse.Destroyed) { corpse.InnerPawn = null; corpse.Destroy(); } // body lost off-map: rebuild instead
            if (!ResurrectionUtility.TryResurrect(p)) return;
            if (!body)
            {
                Map map = (A.homeMap != null && Find.Maps.Contains(A.homeMap)) ? A.homeMap : Find.Maps.FirstOrDefault(m => m.IsPlayerHome) ?? Find.AnyPlayerHomeMap;
                if (map == null) { Log.Warning("[Messiah] mind upload: no home map to rebuild on"); return; }
                Thing forge = map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamedSilentFail("VM_ArchotechForge") ?? ThingDefOf.Wall).FirstOrDefault(t => t.def.defName == "VM_ArchotechForge");
                IntVec3 at = forge != null ? forge.InteractionCell : DropCellFinder.TradeDropSpot(map);
                if (p.IsWorldPawn()) Find.WorldPawns.RemovePawn(p);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(at, map, 2), map);
            }
            GodAnim.Play(p, "Rebuild");
            DevotionGame.Inst.primaryDeathTick = -1;
            DevotionGame.Inst.riseTick = -1;
            DevotionUtil.RefreshCache(true);
            DevotionUtil.RestoreDeathLosses();   // his death cost the faithful nothing in the end
            Find.LetterStack.ReceiveLetter("Mind restored", body ? p.LabelShort + "'s mind has returned to " + MessiahUtil.His(p) + " body." : p.LabelShort + "'s body was destroyed. " + MessiahUtil.He(p).CapitalizeFirst() + " has been rebuilt from " + MessiahUtil.His(p) + " backup" + " and stands again.", LetterDefOf.PositiveEvent, p);
        }
    }

    // While his backup waits, the game must not throw his record away when his body is destroyed.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Discard))]
    public static class Patch_KeepUpload
    {
        static bool Prefix(Pawn __instance)
        {
            if (!MachineGod.Holding(__instance)) return true;
            if (!__instance.IsWorldPawn()) Find.WorldPawns.PassToWorld(__instance, PawnDiscardDecideMode.KeepForever);
            return false;
        }
    }

    public class Gizmo_Proc : Command_Toggle { }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_MachineGizmos
    {
        static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (var g in __result) yield return g;
            if (__instance != MachineGod.God || __instance.Faction != Faction.OfPlayerSilentFail || ArchoGame.Inst == null) yield break;
            int budget = MachineGod.Budget(__instance), used = MachineGod.Used();
            foreach (var p in MachineGod.Procs)
            {
                var pr = p;
                yield return new Command_Toggle
                {
                    defaultLabel = pr.label + " (" + pr.cost + ")",
                    defaultDesc = pr.desc + "\n\nCore budget: " + used + " / " + budget + " used. Budget grows with " + MessiahUtil.His(Godhead.Messiah) + " stage and the mechs " + MessiahUtil.He(Godhead.Messiah) + " oversees.",
                    icon = ContentFinder<Texture2D>.Get(pr.icon, false) ?? BaseContent.BadTex,
                    isActive = () => ArchoGame.Inst.procs.Contains(pr.key),
                    toggleAction = () => MachineGod.Toggle(pr)
                };
            }
        }
    }

    // Archotech frame: his body parts take more punishment as the stages rise (+7% per stage).
    [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
    public static class Patch_ArchoPartHealth
    {
        static void Postfix(Pawn pawn, ref float __result)
        {
            if (pawn == null || GodheadGame.Inst == null || GodheadGame.Inst.god != GodType.Machine) return;
            if (pawn != DevotionUtil.Living) return;
            __result *= 1f + 0.07f * GodheadGame.Inst.stage;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_MindUpload
    {
        static void Prefix(Pawn __instance, out bool __state) { __state = Godhead.Enabled && __instance == Godhead.Messiah && GodPassives.Is(GodType.Machine, 10); }
        static void Postfix(Pawn __instance, bool __state) { if (__state && __instance.Dead) MachineGod.OnDeath(__instance); }
    }

    // Archotech Forge: only the Machine God can work its bills.
    [HarmonyPatch(typeof(Bill), nameof(Bill.PawnAllowedToStartAnew))]
    public static class Patch_ForgeOnlyGod
    {
        static void Postfix(Bill __instance, Pawn p, ref bool __result)
        {
            if (!__result || __instance.recipe == null || !__instance.recipe.defName.StartsWith("VM_Forge_")) return;
            if (p != MachineGod.God) { __result = false; JobFailReason.Is("Only the Machine God can work the Archotech Forge."); }
        }
    }

    public class PlaceWorker_ArchoForge : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef def, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (!GodPassives.Is(GodType.Machine, 4)) return "Requires a Machine God of stage 4 or higher.";
            return true;
        }
    }
}

namespace MessiahGene
{
    // ---------------- Repair cradle ----------------
    // The Machine God's body does not heal on its own (InjuryHealingFactor 0). Lying in his powered
    // repair cradle he is repaired fast; in the field only the Repair Swarm core process mends him.
    public static class RepairCradle
    {
        public const string Def = "VM_RepairCradle";
        public static bool Is(Thing t) => t != null && t.def.defName == Def;

        // Called every 250 ticks from MachineGod.Tick. ~24 HP an hour at stage 1, ~48 at stage 10.
        public static bool Repair(Pawn g)
        {
            var bed = g.CurrentBed();
            if (!Is(bed)) return false;
            var power = bed.TryGetComp<CompPowerTrader>();
            if (power != null && !power.PowerOn) return false;
            // lost parts: one per day in the cradle, one every 6 hours once the Regeneration Matrix (stage 7) runs
            if (g.health.hediffSet.GetMissingPartsCommonAncestors().Any())
            {
                ArchoGame.Inst.cradleBuildTicks += 250;
                int need = (GodheadGame.Inst?.stage ?? 1) >= 7 ? 15000 : 60000;
                if (ArchoGame.Inst.cradleBuildTicks >= need) { ArchoGame.Inst.cradleBuildTicks = 0; MachineGod.RebuildOne(g); }
            }
            else ArchoGame.Inst.cradleBuildTicks = 0;
            float budget = 2f + 0.2f * (GodheadGame.Inst?.stage ?? 1);
            foreach (var inj in g.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).OrderByDescending(h => h.Severity).ToList())
            {
                if (budget <= 0f) break;
                float take = UnityEngine.Mathf.Min(inj.Severity, budget); inj.Heal(take); budget -= take;
            }
            return true;
        }
    }

    // Only the Machine God may use the cradle.
    [HarmonyLib.HarmonyPatch(typeof(RestUtility), nameof(RestUtility.IsValidBedFor))]
    public static class Patch_CradleOnlyGod
    {
        static void Postfix(Thing bedThing, Pawn sleeper, ref bool __result)
        {
            if (__result && RepairCradle.Is(bedThing) && sleeper != MachineGod.God) __result = false;
        }
    }

    public class PlaceWorker_RepairCradle : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef def, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (!GodPassives.Is(GodType.Machine)) return "Requires a Machine God.";
            return true;
        }
    }
}

namespace MessiahGene
{
    // The archotech forge only shows in the Architect menu while a Machine God of stage 4 or higher lives; the repair cradle while any Machine God lives.
    [HarmonyLib.HarmonyPatch(typeof(Designator_Build), nameof(Designator_Build.Visible), HarmonyLib.MethodType.Getter)]
    public static class ArchoForgeHidden
    {
        public static void Postfix(Designator_Build __instance, ref bool __result)
        {
            if (!__result) return;
            var d = __instance.PlacingDef as ThingDef;
            if (d != null && d.defName == "VM_ArchotechForge" && !GodPassives.Is(GodType.Machine, 4)) __result = false;
            if (d != null && d.defName == "VM_RepairCradle" && !GodPassives.Is(GodType.Machine)) __result = false;   // the cradle only shows once there is a Machine God
        }
    }
}
