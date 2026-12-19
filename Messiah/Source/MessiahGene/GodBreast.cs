using System.Linq;
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // Godhead markings on Sized Apparel breasts. Sized Apparel draws each breast as its own render node; we add a
    // child node under it that draws the godhead's pattern tile clipped to that breast's current texture, so one tile
    // fits every size, body type and facing. Only loads when Sized Apparel is active.
    public class PawnRenderNode_GodBreast : PawnRenderNode
    {
        public PawnRenderNode breast, nipple; public string maskPath; public static float lift = 0.05f;
        public PawnRenderNode_GodBreast(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree) : base(pawn, props, tree) { }
        public static int mode = 2, logs; public Color markColor = Color.white;
        public override Graphic GraphicFor(Pawn pawn)
        {
            string mask = maskPath;
            try { if (mask.NullOrEmpty()) mask = breast?.GraphicFor(pawn)?.path; } catch { }
            Graphic g = null;
            if (!props.texPath.NullOrEmpty())
            {
                if (mode == 2)
                {
                    // Redraw the breast itself with the tile as its colour mask: red areas keep the skin colour, green areas take the godhead's colour.
                    // The breast's own texture gives the shape and shading, so one tile fits every size and pose.
                    // Full-colour plating (Machine God, last tier): a baked copy of this exact breast texture, plated, drawn as is.
                    string pg = null; int pt = 0;
                    foreach (var h in pawn.health.hediffSet.hediffs) { string d = h.def.defName; int k = d.IndexOf("Skin"); if (d.StartsWith("VM_") && k > 3) { pg = d.Substring(3, k - 3); int.TryParse(d.Substring(k + 4), out pt); } }
                    string plate = mask.NullOrEmpty() || pg == null ? null : "Godhead/" + pg + "/Plate/" + mask.Substring(mask.LastIndexOf('/') + 1);
                    if (plate != null && pt >= 3 && ContentFinder<Texture2D>.Get(plate + "_south", false) != null)
                        g = GraphicDatabase.Get<Graphic_Multi>(plate, ShaderDatabase.Cutout, Vector2.one, Color.white);
                    else if (!mask.NullOrEmpty())
                    {
                        Color skin = Color.white; try { skin = breast.GraphicFor(pawn)?.Color ?? pawn.story.SkinColor; } catch { skin = pawn.story.SkinColor; }
                        g = GraphicDatabase.Get<Graphic_Multi>(mask, ShaderDatabase.CutoutComplex, Vector2.one, skin, markColor, null, props.texPath);
                    }
                }
                else if (mode == 1) g = GraphicDatabase.Get<Graphic_Multi>(props.texPath, ShaderDatabase.Cutout, Vector2.one, Color.white);
                else if (!mask.NullOrEmpty()) g = GraphicDatabase.Get<Graphic_Multi>(props.texPath, ShaderDatabase.CutoutSkinOverlay, Vector2.one, Color.white, Color.white, null, mask);
            }
            if (pawn.gender == Gender.Female && logs < 12)
            {
                logs++;
                if (Prefs.DevMode) Log.Message("[Messiah] BREASTDIAG2 mode=" + mode + " tag=" + props.parentTagDef?.defName + " tile=" + props.texPath + " mask=" + (mask ?? "null") + " maskTex=" + (mask == null ? "-" : (ContentFinder<Texture2D>.Get(mask + "_south", false) != null).ToString())
                    + " g=" + (g != null) + " mat=" + (g?.MatSouth?.mainTexture?.name ?? "null") + " parent=" + (parent?.GetType().Name ?? "null") + " mesh=" + props.overrideMeshSize + " breastMesh=" + breast?.Props?.overrideMeshSize + " breastLayer=" + breast?.Props?.baseLayer);
            }
            return g;
        }
    }

    public class PawnRenderNodeWorker_GodBreast : PawnRenderNodeWorker
    {
        static int canLogs, layerLogs;
        static PawnRenderNode Breast(PawnRenderNode n) => (n as PawnRenderNode_GodBreast)?.breast;
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            var b = Breast(node); if (b == null || !base.CanDrawNow(node, parms)) { if (canLogs < 4 && parms.pawn.gender == Gender.Female) { canLogs++; if (Prefs.DevMode) Log.Message("[Messiah] BREASTDIAG2 candraw base=false b=" + (b != null)); } return false; }
            bool r = b.Worker.CanDrawNow(b, parms);
            if (canLogs < 4 && parms.pawn.gender == Gender.Female) { canLogs++; if (Prefs.DevMode) Log.Message("[Messiah] BREASTDIAG2 candraw=" + r + " graphic=" + (node.PrimaryGraphic != null) + " layer=" + LayerFor(node, parms) + " breastLayerNow=" + b.Worker.LayerFor(b, parms)); }
            return r;
        }
        public override float LayerFor(PawnRenderNode node, PawnDrawParms parms)
        {
            var b = Breast(node); if (b == null) return base.LayerFor(node, parms);
            // Sit clearly above the breast and, when there is one, below its nipple layer. A 0.01 step is too small for the depth buffer.
            float bl = b.Worker.LayerFor(b, parms);
            var nip = (node as PawnRenderNode_GodBreast)?.nipple;
            float nl = nip == null ? float.MinValue : nip.Worker.LayerFor(nip, parms);
            float r = nl > bl + 0.02f ? (bl + nl) * 0.5f : bl + PawnRenderNode_GodBreast.lift;
            if (layerLogs < 3 && parms.pawn.gender == Gender.Female) { layerLogs++; if (Prefs.DevMode) Log.Message("[Messiah] BREASTDIAG3 breastLayer=" + bl + " nippleLayer=" + (nip == null ? "none" : nl.ToString()) + " mine=" + r + " facing=" + parms.facing); }
            return r;
        }
        protected override Vector3 PivotFor(PawnRenderNode node, PawnDrawParms parms) => Vector3.zero;   // the breast node's own pivot is already applied
    }

    [HarmonyPatch]
    static class Patch_GodBreast
    {
        static MethodBase target; static FieldInfo fPart, fPartOf, fGraphic; static int diagN; static string tileGod;
        static Color ColorFor(string god)
        {
            switch (god)
            {
                case "Compassion": return new Color(1f, 0.82f, 0.35f);
                case "Guardian": return new Color(0.62f, 0.78f, 1f);
                case "Awakened": return new Color(0.72f, 0.52f, 1f);
                case "Machine": return new Color(0.30f, 0.92f, 0.86f);
                case "Tantric": return new Color(1f, 0.50f, 0.76f);
                default: return Color.white;
            }
        }
        static bool Prepare()
        {
            var comp = AccessTools.TypeByName("SizedApparel.ApparelRecorderComp");
            var node = AccessTools.TypeByName("SizedApparel.SizedApparelRenderNode");
            var part = AccessTools.TypeByName("SizedApparel.SizedApparelBodyPart");
            if (comp == null || node == null || part == null) return false;
            target = AccessTools.Method(comp, "CompRenderNodes");
            fPart = AccessTools.Field(node, "part"); fPartOf = AccessTools.Field(part, "bodyPartOf"); fGraphic = AccessTools.Field(part, "coloredGraphic");
            return target != null && fPart != null && fPartOf != null;
        }
        static MethodBase TargetMethod() => target;

        // Which tile: Godhead/<God>/Breast_T<n>, from the skin-mark hediff the godhead currently has.
        static string TileFor(Pawn p)
        {
            if (p?.health?.hediffSet == null) return null;
            foreach (var h in p.health.hediffSet.hediffs)
            {
                string d = h.def.defName;
                if (!d.StartsWith("VM_") || !d.Contains("Skin")) continue;
                string god = d.Substring(3, d.IndexOf("Skin") - 3), tier = d.Substring(d.IndexOf("Skin") + 4);
                tileGod = god; int tt; int.TryParse(tier, out tt);
                for (int t = tt; t >= 1; t--)
                {
                    string path = "Godhead/" + god + "/Breast_T" + t;
                    if (ContentFinder<Texture2D>.Get(path + "_south", false) != null) return path;
                }
                if (ContentFinder<Texture2D>.Get("Godhead/Breast/Proto_south", false) != null) return "Godhead/Breast/Proto";
            }
            return null;
        }

        static void Postfix(ThingComp __instance, ref List<PawnRenderNode> __result)
        {
            try
            {
                if (__result == null || !Godhead.Enabled) return;
                Pawn p = __instance.parent as Pawn;
                if (p == null || p != Godhead.Messiah) return;
                string tile = TileFor(p); if (tile == null) return;
                var add = new List<PawnRenderNode>();
                foreach (var n in __result)
                {
                    if (n == null || !fPart.DeclaringType.IsInstanceOfType(n)) continue;
                    object part = fPart.GetValue(n);
                    if (part == null || n.Props?.tagDef == null) continue;
                    if (fPartOf.GetValue(part)?.ToString() != "Breasts" || !n.Props.tagDef.defName.StartsWith("Breasts")) continue;
                    var g = fGraphic?.GetValue(part) as Graphic;
                    var props = new PawnRenderNodeProperties
                    {
                        debugLabel = "Godhead breast marks",
                        nodeClass = typeof(PawnRenderNode_GodBreast),
                        workerClass = typeof(PawnRenderNodeWorker_GodBreast),
                        texPath = tile,
                        parentTagDef = n.Props.tagDef,
                        overrideMeshSize = n.Props.overrideMeshSize,
                        pawnType = PawnRenderNodeProperties.RenderNodePawnType.Any,
                    };
                    var child = new PawnRenderNode_GodBreast(p, props, p.Drawer.renderer.renderTree) { breast = n, maskPath = g?.path, markColor = ColorFor(tileGod), nipple = __result.FirstOrDefault(x => x?.Props?.tagDef != null && x.Props.tagDef.defName == n.Props.tagDef.defName.Replace("Breasts", "Nipples")) };
                    add.Add(child);
                }
                if (p.gender == Gender.Female && diagN < 3) { diagN++; if (Prefs.DevMode) Log.Message("[Messiah] BREASTDIAG2 postfix nodes=" + __result.Count + " added=" + add.Count + " tile=" + tile + " masks=" + string.Join(",", add.Select(x => ((PawnRenderNode_GodBreast)x).maskPath ?? "null"))); }
                __result.AddRange(add);
            }
            catch (Exception e) { Log.ErrorOnce("[Messiah] godhead breast marks: " + e.Message, 7741037); }
        }
    }
}
