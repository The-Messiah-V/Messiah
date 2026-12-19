using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // Overlays drawn on the god's own skin, masked by his body/head texture (the way Ideology tattoos are),
    // so one set of art fits every vanilla body type, head and xenotype. Not used on HAR races.
    public class PawnRenderNode_GodSkinBody : PawnRenderNode
    {
        public PawnRenderNode_GodSkinBody(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree) : base(pawn, props, tree) { }
        public override GraphicMeshSet MeshSetFor(Pawn pawn) => HumanlikeMeshPoolUtility.GetHumanlikeBodySetForPawn(pawn);
        public override Graphic GraphicFor(Pawn pawn)
        {
            if (pawn.story?.bodyType == null || props.texPath.NullOrEmpty()) return null;
            // The Female body type has its own fitted marking sheets (…_F); other body types use the standard ones.
            string path = props.texPath;
            if (pawn.story.bodyType == BodyTypeDefOf.Female && ContentFinder<Texture2D>.Get(path + "_F_south", false) != null) path += "_F";
            return GraphicDatabase.Get<Graphic_Multi>(path, ShaderDatabase.CutoutSkinOverlay, Vector2.one, Color.white, Color.white, null, pawn.story.bodyType.bodyNakedGraphicPath);
        }
    }

    public class PawnRenderNode_GodSkinHead : PawnRenderNode
    {
        public PawnRenderNode_GodSkinHead(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree) : base(pawn, props, tree) { }
        public override GraphicMeshSet MeshSetFor(Pawn pawn) => HumanlikeMeshPoolUtility.GetHumanlikeHairSetForPawn(pawn);
        public override Graphic GraphicFor(Pawn pawn)
        {
            if (pawn.story?.headType == null || props.texPath.NullOrEmpty()) return null;
            return GraphicDatabase.Get<Graphic_Multi>(props.texPath, ShaderDatabase.CutoutSkinOverlay, Vector2.one, Color.white, Color.white, null, pawn.story.headType.graphicPath);
        }
    }

    // The game only draws graphics for visible hediffs. The godhead skin hediffs stay hidden from the health tab,
    // so their overlays are added to the pawn's render tree here instead.
    public class DynamicPawnRenderNodeSetup_GodSkin : DynamicPawnRenderNodeSetup
    {
        public override bool HumanlikeOnly => true;
        public override IEnumerable<(PawnRenderNode node, PawnRenderNode parent)> GetDynamicNodes(Pawn pawn, PawnRenderTree tree)
        {
            var list = pawn.health?.hediffSet?.hediffs;
            if (list == null) yield break;
            foreach (Hediff h in list)
            {
                if (h.Visible || !h.def.HasDefinedGraphicProperties || !h.def.defName.StartsWith("VM_") || !h.def.defName.Contains("Skin")) continue;
                foreach (PawnRenderNodeProperties p in h.def.RenderNodeProperties)
                {
                    if (!tree.ShouldAddNodeToTree(p)) continue;
                    var node = (PawnRenderNode)Activator.CreateInstance(p.nodeClass, pawn, p, tree);
                    node.hediff = h; node.bodyPart = h.Part;
                    yield return (node, null);
                }
            }
        }
    }

    public static class GodSkin
    {
        static string Key(GodType t) => t == GodType.Machine ? "Machine" : t == GodType.Compassion ? "Compassion" : t == GodType.Guardian ? "Guardian" : t == GodType.Awakened ? "Awakened" : t == GodType.Tantric ? "Tantric" : null;
        static readonly GodType[] All = { GodType.Compassion, GodType.Guardian, GodType.Awakened, GodType.Machine, GodType.Tantric };

        static bool Eligible(Pawn g) => g != null && g.health != null && g == Godhead.Messiah && g.def == ThingDefOf.Human;

        // Markings: Machine has 3 tiers (stages 1-3, 4-7, 8-10); the others 2 tiers (stages 1-5, 6-10). Vanilla humans (any xenotype) only.
        public static void Update(Pawn g)
        {
            if (g == null || g.health == null) return;
            var G = GodheadGame.Inst; int st = G?.stage ?? 0;
            GodType cur = Eligible(g) && G != null ? G.god : GodType.None;
            bool changed = false;
            foreach (var t in All)
            {
                string k = Key(t); int n = t == GodType.Machine ? 3 : 2;
                int want = t != cur ? -1 : t == GodType.Machine ? (st >= 8 ? 2 : st >= 4 ? 1 : 0) : (st >= 6 ? 1 : 0);
                for (int i = 0; i < n; i++)
                {
                    var d = DefDatabase<HediffDef>.GetNamedSilentFail("VM_" + k + "Skin" + (i + 1)); if (d == null) continue;
                    var h = g.health.hediffSet.GetFirstHediffOfDef(d);
                    if (i == want && h == null) { g.health.AddHediff(d); changed = true; }
                    else if (i != want && h != null) { g.health.RemoveHediff(h); changed = true; }
                }
            }
            if (changed && g.Spawned) g.Drawer.renderer.SetAllGraphicsDirty();
            UpdateEyes(g);
        }

        // Glowing godhead irises, drawn by Bionic Irises for Facial Animation when it is installed (harmless otherwise).
        // The Machine God's eyes always glow (red while drafted); the other godheads' eyes glow only while drafted.
        public static void UpdateEyes(Pawn g)
        {
            if (g == null || g.health == null || g.RaceProps?.body == null) return;
            var G = GodheadGame.Inst;
            GodType cur = Eligible(g) && G != null ? G.god : GodType.None;
            string want = cur == GodType.None ? null
                : cur == GodType.Machine ? "VM_GodEye_Machine" + (g.Drafted ? "Combat" : "")
                : g.Drafted ? "VM_GodEye_" + Key(cur) : null;   // the other godheads' eyes only blaze in battle
            var hs = g.health.hediffSet;
            for (int i = hs.hediffs.Count - 1; i >= 0; i--)
            {
                var h = hs.hediffs[i];
                if (h.def.defName.StartsWith("VM_GodEye_") && (h.def.defName != want || h.Part == null || hs.PartIsMissing(h.Part))) g.health.RemoveHediff(h);
            }
            if (want == null) return;
            var d = DefDatabase<HediffDef>.GetNamedSilentFail(want); if (d == null) return;
            foreach (var part in g.RaceProps.body.GetPartsWithTag(BodyPartTagDefOf.SightSource))
            {
                if (hs.PartIsMissing(part)) continue;
                bool has = false;
                foreach (var h in hs.hediffs) if (h.def == d && h.Part == part) { has = true; break; }
                if (!has) g.health.AddHediff(d, part);
            }
        }
    }

    // Bionic Irises tints an iris's glow layer with the pawn's natural eye colour; godhead irises keep their own colour.
    [HarmonyLib.HarmonyPatch]
    static class Patch_GodIrisGlow
    {
        static System.Reflection.MethodBase target;
        static bool Prepare()
        {
            if (!ModsConfig.IsActive("neztech.fabioniciris")) return false;
            var t = HarmonyLib.AccessTools.TypeByName("BionicIrises.BionicIrisUtility");
            target = t == null ? null : HarmonyLib.AccessTools.Method(t, "Replace");
            return target != null;
        }
        static System.Reflection.MethodBase TargetMethod() => target;
        static void Prefix(Def iris, ref Color accent) { if (iris != null && iris.defName.StartsWith("VM_Iris_")) accent = Color.white; }
    }
}
