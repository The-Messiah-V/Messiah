using HarmonyLib;
using RimWorld;
using System.Reflection;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // Steel shows the bed exactly as drawn; other materials tint the frame by their color.
    [HarmonyPatch]
    public static class HaremBedColor
    {
        static MethodBase TargetMethod() => AccessTools.PropertyGetter(typeof(Building_Bed), "DrawColor");

        static readonly FieldInfo paint = AccessTools.Field(typeof(Building), "paintColorDef");
        static bool Painted(Thing t) => paint != null && t is Building && paint.GetValue(t) != null;

        static void Postfix(Thing __instance, ref Color __result)
        {
            if (__instance.def.defName == "VM_HaremBed" && __instance.Stuff == ThingDefOf.Steel && !Painted(__instance))
                __result = Color.white;
        }
    }
}
