using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    [DefOf]
    public static class MSexDefOf
    {
        public static ThoughtDef VM_MessiahUnion;
        public static ThoughtDef VM_MessiahUnionOpinion;
        static MSexDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MSexDefOf)); }
    }

    public static class SexLogic
    {
        static MSettings S => MessiahMod.S;

        // The Favored Consort within range of the Messiah boosts devotion from lovin' with him.
        public static float ConsortAura(Pawn messiah, Pawn lover = null)
        {
            var c = HaremUtil.Consort();
            if (c != null && lover != null && VT.Has(lover, VT.Sharing) && !c.Dead) return S.consortAuraMult;   // Sharing: from any distance
            if (c == null || messiah == null || !c.Spawned || c.Map != messiah.MapHeld) return 1f;
            return c.Position.InHorDistOf(messiah.PositionHeld, S.consortAuraRadius) ? S.consortAuraMult : 1f;
        }

        // ---- Union: same-ideoligion partner of the Messiah ----
        public static void Union(Pawn lover, Pawn messiah, float opinion)
        {
            if (lover != null && messiah != null && lover != messiah && MessiahUtil.IsMessiah(messiah)) DevotionUtil.Gain(lover, S.dGainLovin * ConsortAura(messiah, lover), messiah, GainSource.Lovin);
            if (lover != null && HaremUtil.IsHead(messiah) && HaremUtil.IsWife(lover)) HaremGame.Inst?.NoteSex(lover);
            if (!S.unionEnabled || lover == null || messiah == null || lover == messiah) return;
            if (!MessiahUtil.IsMessiah(messiah) || !lover.RaceProps.Humanlike) return;
            if (lover.Ideo == null || lover.Ideo != messiah.Ideo) return;
            var mem = lover.needs?.mood?.thoughts?.memories; if (mem == null) return;
            mem.TryGainMemory(MSexDefOf.VM_MessiahUnion, messiah);
            var t = (Thought_MemorySocial)ThoughtMaker.MakeThought(MSexDefOf.VM_MessiahUnionOpinion);
            t.opinionOffset = opinion;
            mem.TryGainMemory(t, messiah);
        }

        // ---- Gospel: conversion through sex ----
        public static void Gospel(Pawn convert, Pawn preacher, float satisfaction)
        {
            if (!S.gospelEnabled || !ModsConfig.IdeologyActive) return;
            if (convert == null || preacher == null || convert == preacher) return;
            if (!convert.RaceProps.Humanlike || convert.ideo == null || preacher.Ideo == null) return;
            if (!AgeGate.Adult(convert) || convert.Ideo == preacher.Ideo) return;
            if (VT.Has(convert, VT.Heretic)) return;                                    // heretics never bend

            // Satisfaction as RJW intends it for this act (see RjwHook).
            float sat = Mathf.Max(Mathf.Max(0f, satisfaction) * S.satMult, S.minSat);
            if (sat <= 0f) return;
            float mult = 1f;
            var brokenDef = DefDatabase<HediffDef>.GetNamedSilentFail("FeelingBroken");
            var broken = brokenDef != null ? convert.health.hediffSet.GetFirstHediffOfDef(brokenDef) : null;
            if (broken != null) mult += (broken.CurStageIndex + 1) * S.brokenBonusPerStage;
            var cath = DefDatabase<ThoughtDef>.GetNamedSilentFail("Catharsis");
            bool catharsis = cath != null && convert.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(cath) != null;
            if (catharsis) mult *= S.catharsisMult;
            if (VT.Has(preacher, VT.SilverTongue)) mult *= 1.25f;
            if (VT.Degree(convert, VT.Yielding) >= 2) mult *= 1.5f;
            var enticed = DefDatabase<HediffDef>.GetNamedSilentFail("VM_Enticed");
            if (enticed != null && convert.health.hediffSet.HasHediff(enticed)) mult *= S.enticeGospelMult;

            Ideo before = convert.Ideo;
            // Never more than a vanilla convert attempt by this preacher on this pawn would take (x the setting)...
            float amount = sat * S.certaintyPerSat * mult;
            float cap = InteractionWorker_ConvertIdeoAttempt.CertaintyReduction(preacher, convert) * S.gospelVanillaCap;
            if (cap > 0f) amount = Mathf.Min(amount, cap);
            if (Prefs.DevMode) Log.Message($"[Messiah] Gospel {preacher.LabelShort} -> {convert.LabelShort}: sat {satisfaction:0.00}->{sat:0.00}, mult {mult:0.00}, cap {cap:0.000}, catharsis {catharsis}, certainty -{amount:0.000}");
            bool converted = convert.ideo.IdeoConversionAttempt(amount, preacher.Ideo, true);
            if (converted) GodDeeds.Converted();
            if (converted)
                Find.LetterStack.ReceiveLetter("Converted by the Messiah", $"{convert.LabelShort} has abandoned {before.name} and now follows {preacher.Ideo.name}, brought to the faith by {preacher.LabelShort}.", LetterDefOf.PositiveEvent, new LookTargets(convert, preacher));
            else if (S.gospelMessages)
                Messages.Message($"{convert.LabelShort}'s certainty in {before.name} shaken by {preacher.LabelShort} ({convert.ideo.Certainty.ToStringPercent()} left).", convert, MessageTypeDefOf.SilentInput, false);
        }
    }

#if !STEAM
    // ===================== RimJobWorld path (only if RJW is loaded) =====================
    [StaticConstructorOnStartup]
    public static class RjwHook
    {
        public static bool Active;
        static FieldInfo fPawn, fPartner, fRape, fRapist, fRevese, fCondom, fKey, fReceiver;
        static MethodInfo hasPenisF, hasPenisI;
        static MethodInfo isHero, sexSat, circumstance;
        static HediffDef broken;
        public static bool IsBroken(Pawn p) { broken = broken ?? DefDatabase<HediffDef>.GetNamedSilentFail("FeelingBroken"); return broken != null && p?.health?.hediffSet?.GetFirstHediffOfDef(broken) != null; }

        // The satisfaction RJW hands out for this act (before the sex need bar clamps at full).
        // willing = work it out as if the act were consensual.
        static float Intended(object props, Pawn pawn, float baseSat, bool willing)
        {
            try
            {
                float ps = Mathf.Max(sexSat != null ? (float)sexSat.Invoke(null, new object[] { pawn }) : 1f, 0.1f);
                bool wasRape = (bool)fRape.GetValue(props);
                if (willing && wasRape) fRape.SetValue(props, false);
                float circ;
                try { circ = circumstance != null ? (float)circumstance.Invoke(null, new object[] { props }) : 1f; }
                finally { if (willing && wasRape) fRape.SetValue(props, true); }
                return Mathf.Max(0f, baseSat * ps * circ);
            }
            catch { return baseSat; }
        }
        public static void PostBirthPostfix(Pawn mother) { try { Pregnancies.Born(mother); } catch { } }
        static MSettings S => MessiahMod.S;

        static RjwHook()
        {
            var satisfy = AccessTools.Method("rjw.SexUtility:SatisfyPersonal");
            var props = AccessTools.TypeByName("rjw.SexProps");
            if (satisfy == null || props == null) return; // no RJW: vanilla path is used
            Active = true;
            fPawn = AccessTools.Field(props, "pawn"); fPartner = AccessTools.Field(props, "partner"); fRape = AccessTools.Field(props, "isRape");
            fRapist = AccessTools.Field(props, "isRapist"); fRevese = AccessTools.Field(props, "isRevese");
            fCondom = AccessTools.Field(props, "usedCondom"); fReceiver = AccessTools.Field(props, "isReceiver"); fKey = AccessTools.Field(props, "dictionaryKey");
            hasPenisF = AccessTools.Method("rjw.Genital_Helper:has_penis_fertile"); hasPenisI = AccessTools.Method("rjw.Genital_Helper:has_penis_infertile");
            isHero = AccessTools.Method("rjw.PawnDesignations_Hero:IsDesignatedHero");
            sexSat = AccessTools.Method("rjw.xxx:get_sex_satisfaction");
            circumstance = AccessTools.Method("rjw.SexUtility:get_satisfaction_circumstance_multiplier");
            var h = new Harmony("Volomon.MessiahGene.RJW");
            h.Patch(satisfy, prefix: new HarmonyMethod(typeof(RjwHook), nameof(Prefix)), postfix: new HarmonyMethod(typeof(RjwHook), nameof(Postfix)));
            var postBirth = AccessTools.Method("rjw.Hediff_BasePregnancy:PostBirth");
            if (postBirth != null) h.Patch(postBirth, postfix: new HarmonyMethod(typeof(RjwHook), nameof(PostBirthPostfix)));
            var victim = AccessTools.Method("rjw.AfterSexUtility:think_about_sex_Victim");
            if (victim != null) h.Patch(victim, prefix: new HarmonyMethod(typeof(RjwHook), nameof(VictimPrefix)));
        }

        static bool HasPenis(Pawn p)
        {
            try { return (hasPenisF != null && (bool)hasPenisF.Invoke(null, new object[] { p, null })) || (hasPenisI != null && (bool)hasPenisI.Invoke(null, new object[] { p, null })); }
            catch { return true; }
        }

        // From the follower's side of the act: did the Messiah penetrate them and finish inside?
        static bool MessiahCameInside(Pawn lover, Pawn messiah, object props)
        {
            bool reverse = fRevese != null && (bool)fRevese.GetValue(props);
            bool receiver = fReceiver != null && (bool)fReceiver.GetValue(props);
            bool messiahPenetrates = receiver ? !reverse : reverse;
            bool condom = fCondom != null && (bool)fCondom.GetValue(props);
            return messiahPenetrates && !condom && HasPenis(messiah) && SexActs.CumInside(fKey?.GetValue(props) as InteractionDef);
        }

        // From the partner's side: did the partner penetrate the Messiah and finish inside her?
        static bool PartnerCameInside(Pawn partner, Pawn messiah, object props)
        {
            bool reverse = fRevese != null && (bool)fRevese.GetValue(props);
            bool receiver = fReceiver != null && (bool)fReceiver.GetValue(props);
            bool messiahPenetrates = receiver ? !reverse : reverse;
            bool condom = fCondom != null && (bool)fCondom.GetValue(props);
            return !messiahPenetrates && !condom && HasPenis(partner) && SexActs.CumInside(fKey?.GetValue(props) as InteractionDef);
        }

        static void MessiahRaped(Pawn messiah, Pawn rapist, object props)
        {
            if (!S.rapedMoodEnabled) return;
            if (messiah.story?.traits?.HasTrait(DefDatabase<TraitDef>.GetNamedSilentFail("Masochist")) == true) return;   // a masochist is not hurt by it
            var def = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_MessiahRaped"); if (def == null) return;
            bool reverse = fRevese != null && (bool)fRevese.GetValue(props);   // the Messiah was the one penetrating
            bool condom = fCondom != null && (bool)fCondom.GetValue(props);
            var act = fKey?.GetValue(props) as InteractionDef;
            bool inside = !reverse && !condom && HasPenis(rapist) && SexActs.CumInside(act);
            bool follower = rapist.Ideo != null && rapist.Ideo == messiah.Ideo;   // an unbeliever is worse (stages 2 and 3)
            int stage = (inside ? 1 : 0) + (follower || def.stages.Count < 4 ? 0 : 2);
            var t = (Thought_Memory)ThoughtMaker.MakeThought(def, stage);
            if (messiah.relations != null && messiah.relations.DirectRelationExists(PawnRelationDefOf.Spouse, rapist))
                t.moodPowerFactor = 0.5f;   // by a spouse: half as bad
            messiah.needs?.mood?.thoughts?.memories?.TryGainMemory(t, rapist);
        }

        static bool IsHero(Pawn p) { try { return isHero != null && (bool)isHero.Invoke(null, new object[] { p }); } catch { return false; } }

        static Need SexNeed(Pawn p)
        {
            var list = p?.needs?.AllNeeds; if (list == null) return null;
            foreach (var n in list) if (n.GetType().Name == "Need_Sex") return n;
            return null;
        }

        public static void Prefix(float satisfaction, out float __state) { __state = satisfaction; }

        // RJW calls SatisfyPersonal once per participant; props.pawn is the one being satisfied.
        static MethodInfo forPartner;
        static object PartnerProps(object props)
        {
            try { forPartner = forPartner ?? AccessTools.Method(props.GetType(), "GetForPartner"); return forPartner?.Invoke(props, null) ?? props; }
            catch { return props; }
        }

        // RJW calls SatisfyPersonal once per participant, at that participant's orgasm; props.pawn is the one finishing.
        // Everything the Messiah gives his partner runs from HIS finish, which always happens.
        // (A partner who never finishes - an unwilling prisoner, for one - used to get nothing.)
        public static void Postfix(object props, float __state)
        {
            try
            {
                Pawn self = fPawn.GetValue(props) as Pawn;
                Pawn other = fPartner.GetValue(props) as Pawn;
                if (self == null || other == null || self == other) return;
                if (self.Dead || other.Dead) return; // corpses: nobody was violated, nothing to give
                if (!AgeGate.Adult(self) || !AgeGate.Adult(other)) return; // adults only, always
                bool rape = (bool)fRape.GetValue(props);
                bool selfIsRapist = rape && fRapist != null && (bool)fRapist.GetValue(props);

                if (MessiahUtil.IsMessiah(self))
                {
                    // The Messiah was raped: mood loss, heavier if the rapist came inside. No bonuses for the rapist.
                    if (rape && !selfIsRapist) { MessiahRaped(self, other, props); return; }
                    if (MessiahUtil.IsMessiah(other)) return;
                    object pp = PartnerProps(props);
                    // A pawn the Messiah has broken no longer resists him: to this mod, they are willing.
                    bool willing = rape && (IsBroken(other) || VT.Has(other, VT.Yielding));
                    float sat = Intended(pp, other, __state, willing);
                    if (!rape && VT.Has(other, VT.Dominant)) sat *= 1.25f;
                    DevotionGame.Inst?.AddLover(other);        // anyone who has had sex with the Messiah uses the lover cap
                    GodDeeds.Lovin(self, other, rape);
                    Flips.MarkPartner(other, self);
                    if (rape) TraumaBondUtil.Check(other, self);
                    SexLogic.Union(other, self, Mathf.Clamp(Mathf.Round(sat * S.unionOpinionPerSat), 1f, S.unionOpinionMax));
                    if (S.gospelByMessiah) SexLogic.Gospel(other, self, sat);
                    return;
                }

                if (MessiahUtil.IsMessiah(other))
                {
                    // Partner's own finish: only what needs their side of the act.
                    Flips.MarkPartner(self, other);
                    if (!selfIsRapist && self.Ideo != null && self.Ideo == other.Ideo && MessiahCameInside(self, other, props))
                        Flips.GiveFilled(self, other);
                    if (PartnerCameInside(self, other, props)) FemaleMessiah.NoteInside(other, self);
                    return;
                }

                JealousGod.Check(self, other);                                         // a spouse of a Jealous God Messiah strayed
                if (S.gospelByHero && IsHero(other))
                    SexLogic.Gospel(self, other, Intended(props, self, __state, false));
            }
            catch (Exception e) { Log.ErrorOnce("[Messiah] " + e, 0x3e551a); }
        }

        // Same-ideoligion victims of the Messiah get none of RJW's victim thoughts.
        public static bool VictimPrefix(Pawn pawn, Pawn partner, ref ThoughtDef __result) => true; // flips handle these now
    }

#endif
    // ===================== Vanilla path (only if RJW is NOT loaded) =====================
    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new Type[] { typeof(Thought_Memory), typeof(Pawn) })]
    public static class Patch_VanillaLovin
    {
        public static void Postfix(MemoryThoughtHandler __instance, Thought_Memory newThought, Pawn otherPawn)
        {
            if (RjwHook.Active || newThought?.def != ThoughtDefOf.GotSomeLovin || otherPawn == null) return;
            if (!AgeGate.Adult(__instance.pawn) || !AgeGate.Adult(otherPawn)) return;
            var S = MessiahMod.S;
            if (!MessiahUtil.IsMessiah(otherPawn)) return;
            if (MessiahUtil.IsMessiah(otherPawn)) DevotionGame.Inst?.AddLover(__instance.pawn);
            GodDeeds.Lovin(otherPawn, __instance.pawn, false);
            SexLogic.Union(__instance.pawn, otherPawn, S.unionOpinionVanilla);
            if (S.gospelByMessiah) SexLogic.Gospel(__instance.pawn, otherPawn, S.vanillaLovinSat);
        }
    }

#if !STEAM
    // ===================== Rape penalty shield =====================
    // Sorts every RJW sex act into "cum inside" / "cum outside" by its sex type, once at startup.
    // Unclear or unknown types count as inside.
    [StaticConstructorOnStartup]
    public static class SexActs
    {
        static readonly HashSet<string> Outside = new HashSet<string>
        { "Handjob", "Footjob", "Boobjob", "Fingering", "Scissoring", "Masturbation", "MutualMasturbation", "Fisting", "Rimming", "Cunnilingus" };
        static readonly Dictionary<InteractionDef, bool> inside = new Dictionary<InteractionDef, bool>();

        static SexActs()
        {
            int nIn = 0, nOut = 0;
            foreach (var d in DefDatabase<InteractionDef>.AllDefsListForReading)
            {
                if (d.modExtensions == null) continue;
                foreach (var ext in d.modExtensions)
                {
                    if (ext.GetType().Name != "SexInteractionExtension") continue;
                    string type = ext.GetType().GetField("rjwSextype")?.GetValue(ext) as string ?? "";
                    bool i = !Outside.Contains(type);
                    inside[d] = i; if (i) nIn++; else nOut++;
                }
            }
            if (inside.Count > 0) Log.Message($"[Messiah] Sorted {inside.Count} sex acts: {nIn} cum inside, {nOut} cum outside.");
        }

        public static bool CumInside(InteractionDef act) => act == null || !inside.TryGetValue(act, out bool i) || i;
    }
#endif
}
