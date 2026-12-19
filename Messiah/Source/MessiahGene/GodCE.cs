using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // Combat Extended replaces the vanilla shooting and melee code, so the bonuses that hook vanilla never run under it.
    // These do the same jobs on Combat Extended's own classes. They are skipped when it is not loaded.
    public static class CE
    {
        public static bool Active => ModsConfig.IsActive("CETeam.CombatExtended");
        public static MethodBase M(string type, string method, params Type[] args)
        {
            if (!Active) return null;
            var t = AccessTools.TypeByName(type);
            if (t == null) return null;
            return args.Length == 0 ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
        }
        // Combat Extended measures sharp armor in mm of steel and blunt armor in MPa, not percent.
        public const float SharpScale = 15f, BluntScale = 40f;
        // Under Combat Extended a freshly made gun has an empty magazine and its owner carries no ammunition.
        // Fill the magazine and hand over four spare magazines, so a Holy War champion can actually shoot.
        public static string ArmWeapon(Pawn p, ThingWithComps gun)
        {
            if (!Active || gun == null) return "no CE";
            try
            {
                var comp = gun.AllComps.FirstOrDefault(x => x.GetType().Name == "CompAmmoUser");
                if (comp == null) return "no ammo comp";
                var t = comp.GetType();
                int mag = (int)(AccessTools.Property(t, "MagSize")?.GetValue(comp) ?? 0);
                bool uses = (bool)(AccessTools.Property(t, "UseAmmo")?.GetValue(comp) ?? false);
                AccessTools.Method(t, "ResetAmmoCount")?.Invoke(comp, new object[] { null });
                var ammo = AccessTools.Property(t, "CurrentAmmo")?.GetValue(comp) as ThingDef;
                int given = 0;
                if (uses && ammo != null && mag > 0 && p?.inventory != null)
                {
                    var th = ThingMaker.MakeThing(ammo); th.stackCount = Mathf.Min(mag * 4, Mathf.Max(1, ammo.stackLimit));
                    given = th.stackCount; p.inventory.innerContainer.TryAdd(th);
                }
                return "mag " + (AccessTools.Property(t, "CurMagCount")?.GetValue(comp) ?? "?") + "/" + mag + " ammo " + (ammo?.defName ?? "none") + " spare " + given;
            }
            catch (Exception e) { return "failed: " + e.Message; }
        }
        public static string WeaponState(ThingWithComps gun)
        {
            var comp = gun?.AllComps.FirstOrDefault(x => x.GetType().Name == "CompAmmoUser"); if (comp == null) return "-";
            var t = comp.GetType(); return "mag " + AccessTools.Property(t, "CurMagCount")?.GetValue(comp) + "/" + AccessTools.Property(t, "MagSize")?.GetValue(comp);
        }
        public static int hitCalls, hitBonus, dodgeCalls, dodgeBonus, bulletCalls, bulletDodged, aimCalls, aimBonus;
    }

    // Zealot +10 points and Martyr's Fury +20 points to melee hit chance.
    [HarmonyPatch]
    static class Patch_CE_MeleeHit
    {
        static MethodBase target;
        static bool Prepare() { target = CE.M("CombatExtended.Verb_MeleeAttackCE", "GetHitChance"); return target != null; }
        static MethodBase TargetMethod() => target;
        static void Postfix(Verb __instance, ref float __result)
        { CE.hitCalls++; float b = MeleeBonus.Hit(__instance.CasterPawn); if (b > 0f) CE.hitBonus++; if (__result < 1f) __result = Mathf.Min(1f, __result + b); }
    }

    // Zealot +5 points and Martyr's Fury +20 points to melee dodge chance.
    [HarmonyPatch]
    static class Patch_CE_MeleeDodge
    {
        static MethodBase target;
        static bool Prepare() { target = CE.M("CombatExtended.Verb_MeleeAttackCE", "GetDodgeChance"); return target != null; }
        static MethodBase TargetMethod() => target;
        static void Postfix(Pawn __0, ref float __result)
        { CE.dodgeCalls++; if (__0 != null && MeleeBonus.Dodge(__0) > 0f) CE.dodgeBonus++; if (__result > 0f && __0 != null) __result = Mathf.Min(0.95f, __result + MeleeBonus.Dodge(__0)); }
    }

    // Guardian: bullets miss him more often.
    [HarmonyPatch]
    static class Patch_CE_GodRangedDodge
    {
        static MethodBase target;
        static bool Prepare() { target = CE.M("CombatExtended.BulletCE", "Impact", typeof(Thing)); return target != null; }
        static MethodBase TargetMethod() => target;
        static void Prefix(ref Thing __0)
        {
            CE.bulletCalls++;
            if (!(__0 is Pawn g) || g != GodPassives.God || !GodPassives.Is(GodType.Guardian, 3)) return;
            int s = GodheadGame.Inst.stage;
            float chance = s >= 9 ? 0.30f : s >= 6 ? 0.20f : 0.10f;
            if (Rand.Chance(chance)) { CE.bulletDodged++; MoteMaker.ThrowText(g.DrawPos, g.Map, "TextMote_Dodge".Translate(), 1.9f); __0 = null; }
        }
    }

    // Zealot: steadier aim (the vanilla version is +10% hit chance).
    [HarmonyPatch]
    static class Patch_CE_ZealotAim
    {
        static MethodBase target;
        static bool Prepare()
        {
            if (!CE.Active) return false;
            var t = AccessTools.TypeByName("CombatExtended.Verb_LaunchProjectileCE");
            target = t == null ? null : AccessTools.PropertyGetter(t, "AimingAccuracy");
            return target != null;
        }
        static MethodBase TargetMethod() => target;
        static void Postfix(Verb __instance, ref float __result)
        {
            CE.aimCalls++;
            if (__instance.CasterPawn is Pawn p && DevotionUtil.Tier(p) >= 4) { CE.aimBonus++; __result = Mathf.Min(1.5f, __result * (1f + MessiahMod.S.zealotAim)); }
        }
    }

    // The armor that godheads, blessings and auras give is written in vanilla percent. Under Combat Extended it is rescaled once at startup.
    [StaticConstructorOnStartup]
    static class CEArmorScale
    {
        static CEArmorScale()
        {
            if (!CE.Active) return;
            int n = 0;
            try
            {
                foreach (var d in DefDatabase<HediffDef>.AllDefsListForReading)
                {
                    if (d.stages == null || !d.defName.StartsWith("VM_")) continue;
                    foreach (var st in d.stages)
                    {
                        if (st.statOffsets == null) continue;
                        foreach (var m in st.statOffsets)
                        {
                            if (m?.stat == null) continue;
                            if (m.stat.defName == "ArmorRating_Sharp") { m.value *= CE.SharpScale; n++; }
                            else if (m.stat.defName == "ArmorRating_Blunt") { m.value *= CE.BluntScale; n++; }
                        }
                    }
                }
                Log.Message("[Messiah] Combat Extended found: rescaled " + n + " armor values and switched on the Combat Extended versions of the melee and bullet bonuses.");
            }
            catch (Exception e) { Log.Warning("[Messiah] Combat Extended armor rescale failed: " + e.Message); }
        }
    }
    // What the Machine God treats as a machine: vanilla and modded mechanoids, and the androids and robots of the popular android mods
    // (Vanilla Races Expanded - Android, Androids, Android Tiers / Mechanical Humanlikes, Misc. Robots, Rim-Robots).
    public static class MachineKin
    {
        static readonly string[] RaceWords = { "android", "droid", "robot", "synth", "ATR_", "MHC_", "AIRobot", "Tier" };
        static readonly Dictionary<ThingDef, bool> raceCache = new Dictionary<ThingDef, bool>();
        public static bool RaceIs(ThingDef d) => Race(d);
        static bool Race(ThingDef d)
        {
            if (!raceCache.TryGetValue(d, out bool r))
            {
                string n = d.defName;
                r = d.race != null && (d.race.IsMechanoid || (n != "Human" && RaceWords.Any(w => w == "Tier" ? (n.StartsWith("Android") && n.EndsWith("Tier")) : n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)));
                raceCache[d] = r;
            }
            return r;
        }
        public static bool Is(Pawn p)
        {
            if (p?.def == null) return false;
            if (Race(p.def)) return true;
            var genes = p.genes?.GenesListForReading;
            if (genes != null) for (int i = 0; i < genes.Count; i++) if (genes[i].def.defName.StartsWith("VREA_") && genes[i].Active) return true;
            return false;
        }
    }
}
