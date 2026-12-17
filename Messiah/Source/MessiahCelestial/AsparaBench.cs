using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahCelestial
{
    // Every piece of apparel that has Aspara art (Textures/Aspara/Apparel/...) can also be made at the Celestial workbench.
    // New Aspara clothing is picked up automatically on the next game start.
    [StaticConstructorOnStartup]
    public static class CelestialBenchRecipes
    {
        static CelestialBenchRecipes()
        {
            ThingDef bench = DefDatabase<ThingDef>.GetNamedSilentFail("VM_CelestialWorkbench");
            if (bench == null) return;
            int added = 0;
            var skipped = new List<string>();
            var haveRecipe = new HashSet<ThingDef>();
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                ThingDef prod = r.ProducedThingDef;
                if (prod == null || !prod.IsApparel || !HasAsparaArt(prod)) continue;
                haveRecipe.Add(prod);
                if (r.recipeUsers == null) r.recipeUsers = new List<ThingDef>();
                if (!r.recipeUsers.Contains(bench)) { r.recipeUsers.Add(bench); added++; }
            }
            foreach (ThingDef t in DefDatabase<ThingDef>.AllDefsListForReading)
                if (t.IsApparel && !haveRecipe.Contains(t) && HasAsparaArt(t)) skipped.Add(t.defName);
            FieldInfo f = typeof(ThingDef).GetField("allRecipesCached", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) f.SetValue(bench, null);
            Log.Message("[Messiah] Celestial workbench: " + added + " Aspara clothing recipes added." +
                        (skipped.Count > 0 ? " No recipe exists for: " + string.Join(", ", skipped) : ""));
        }

        static bool HasAsparaArt(ThingDef t)
        {
            string p = t.apparel?.wornGraphicPath;
            if (string.IsNullOrEmpty(p)) return false;
            string b = "Aspara/Apparel/" + p;
            return ContentFinder<Texture2D>.Get(b + "_Female_south", false) != null
                || ContentFinder<Texture2D>.Get(b + "_south", false) != null;
        }
    }
}
