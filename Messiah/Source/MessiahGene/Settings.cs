using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    public class MSettings : ModSettings
    {
        // Presence aura
        public float auraRadius = 7f, auraMood = 5f, auraHours = 12f, breakChance = 0.25f, spouseCalmChance = 0.35f;
        public bool auraNeedsSight = true;
        // Kindness
        public float kindOpinion = 3f; public int kindStacks = 10; public float kindDays = 20f;
        // Union (sex with the Messiah, same ideoligion)
        public bool unionEnabled = true, unionIncludesRape = true;
        public float unionMood = 10f; public int unionMoodStacks = 3;
        public float unionOpinionPerSat = 15f, unionOpinionMax = 15f, unionOpinionVanilla = 6f; public int unionOpinionStacks = 5; public float unionOpinionDays = 20f;
        public bool blockRapeDebuffs = true;
        // Trauma bond
        public bool bondEnabled = true, bondNeedsZeroWill = true;
        public float bondChance = 0.25f, bondRadius = 15f, bondMood = 6f, bondMoodHours = 6f;
        public float missDays = 2f, missMood = -5f, freeDays = 30f, healDays = 20f; public int healKindness = 10;
        public float griefMood = -15f, griefDays = 15f, devotedOpinion = 25f, bondConvertFactor = 1.25f;
        // Gospel (conversion through sex)
        public bool gospelEnabled = true, gospelByMessiah = true, gospelByHero = true, gospelIncludesRape = true, gospelMessages = true;
        public float gospelVanillaCap = 1f;
        public float certaintyPerSat = 0.75f, satMult = 1f, minSat = 0f, brokenBonusPerStage = 0.5f, catharsisMult = 2f, vanillaLovinSat = 0.4f;

        // Devotion
        public bool devotionEnabled = true;
        public float dNearRadius = 10f, dNearMoodMin = 0.70f, dGainNearPerHour = 0.5f;
        public float dGainInteraction = 1f, dGainLovin = 3f, dGainRitual = 5f, dGainCalm = 5f, dLeaderMult = 1.25f;
        public float dLowMoodMax = 0.30f, dLowMoodMaxLossPerDay = 10f, dAbsenceDays = 1f, dLossAbsencePerDay = 1f;
        public float capLover = 4f, capOther = 2f, dGainKill = 1f, capKill = 3f, dOneTime = 10f;
        public float dLossInsult = 3f, dLossDowned = 5f, dDeathLossZealot = 10f, dDeathLossOther = 25f, dDeathSecondLoss = 10f, dDeathMood = -12f, dDeathDays = 10f;
        // flipped / pregnancy / rejection thoughts
        public float tTaken = 8f, tFirstTime = 30f, tFilled = 4f, tLayWith = 5f, tConceived = 30f, tCarrying = 8f, tLost = -20f, tRejectedOpinion = -5f;
        public float tierMood1 = 2f, tierMood2 = 3f, tierMood3 = 4f, tierMood4 = 5f;
        public float zealotAim = 0.10f, furyHealChance = 0.25f;
        public bool titheEnabled = true;
        public float titheChance = 0.25f, titheFoodChance = 0.5f, titheMaxValue = 300f;
        public float dLovinCooldownHours = 6f; public int dInteractionsPerDay = 5;
        // Faith spreading / prophet / third day
        public bool prophetEnabled = true, thirdDayEnabled = true;
        public float markChance = 0.05f, markChanceMax = 0.25f, prophetDays = 15f, prophetDeathChance = 0.10f, prophetReturnDevotion = 10f;
        public int prophetVisits = 3;
        public float thirdDayDevotion = 15f;
        public int askNotice = 0; // 0 None, 1 Each ask, 2 Yes only, 3 No only, 4 Rape only
        public bool desireEnabled = true, rapedMoodEnabled = true; public float rapedMoodOutside = -10f, rapedMoodInside = -20f; public float desireCooldownHours = 4f, dLossRejected = 3f;
        // Chalice
        public bool chaliceEnabled = true, cheatGivesChalice = true;
        // Godhead
        public bool godheadEnabled = true;
        public float questRampPerDay = 0.001f, questChanceMax = 0.5f, questCooldownYears = 1.5f, wardenStrongPoints = 1500f, chaliceAttendDevotion = 10f;

        static readonly HarmonyLib.AccessTools.FieldRef<TraitDef, float> fCom = HarmonyLib.AccessTools.FieldRefAccess<TraitDef, float>("commonality");
        static readonly HarmonyLib.AccessTools.FieldRef<TraitDef, float> fComF = HarmonyLib.AccessTools.FieldRefAccess<TraitDef, float>("commonalityFemale");
        static readonly Dictionary<string, (float, float)> baseCommonality = new Dictionary<string, (float, float)>();
        public HashSet<string> traitsOff = new HashSet<string>();
        public bool messiahTraitRoll = true;
        public float messiahBadTraitChance = 0.10f, healingTouchChance = 0.25f, healingTouchSickChance = 0.10f, jealousGodDevotionLoss = 5f, goldDiggerLeaveWealth = 30000f, homewreckerDailyChance = 0.05f;
        public float wifeWorkSpeed = 0.10f, envyMood = -3f, catfightChance = 0.10f;
        public float consortAuraRadius = 10f, consortAuraMult = 1.5f, calmPerSocial = 0.0375f, enticeGospelMult = 2f;
        public float takenBlessedMood = 8f, takenForcedMood = -15f, tornMood = -20f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref devotionEnabled, "devotionEnabled", true);
            Scribe_Values.Look(ref dNearRadius, "dNearRadius2", 10f); Scribe_Values.Look(ref dNearMoodMin, "dNearMoodMin", 0.70f); Scribe_Values.Look(ref dGainNearPerHour, "dGainNearPerHour", 0.5f);
            Scribe_Values.Look(ref dGainInteraction, "dGainInteraction", 1f); Scribe_Values.Look(ref dGainLovin, "dGainLovin", 3f); Scribe_Values.Look(ref dGainRitual, "dGainRitual", 5f);
            Scribe_Values.Look(ref dGainCalm, "dGainCalm", 5f); Scribe_Values.Look(ref dLeaderMult, "dLeaderMult", 1.25f);
            Scribe_Values.Look(ref dLowMoodMax, "dLowMoodMax2", 0.30f); Scribe_Values.Look(ref dLowMoodMaxLossPerDay, "dLowMoodMaxLossPerDay", 10f);
            Scribe_Values.Look(ref capLover, "capLover", 4f); Scribe_Values.Look(ref capOther, "capOther", 2f); Scribe_Values.Look(ref dGainKill, "dGainKill", 1f); Scribe_Values.Look(ref capKill, "capKill", 3f); Scribe_Values.Look(ref dOneTime, "dOneTime", 10f);
            Scribe_Values.Look(ref tTaken, "tTaken2", 8f); Scribe_Values.Look(ref tFirstTime, "tFirstTime", 30f); Scribe_Values.Look(ref tFilled, "tFilled2", 4f); Scribe_Values.Look(ref tLayWith, "tLayWith2", 5f);
            Scribe_Values.Look(ref tConceived, "tConceived", 30f); Scribe_Values.Look(ref tCarrying, "tCarrying2", 8f); Scribe_Values.Look(ref tLost, "tLost", -20f); Scribe_Values.Look(ref tRejectedOpinion, "tRejectedOpinion", -5f);
            Scribe_Values.Look(ref dAbsenceDays, "dAbsenceDays2", 1f); Scribe_Values.Look(ref dLossAbsencePerDay, "dLossAbsencePerDay2", 1f);
            Scribe_Values.Look(ref dLossInsult, "dLossInsult", 3f); Scribe_Values.Look(ref dLossDowned, "dLossDowned2", 5f);
            Scribe_Values.Look(ref dDeathLossZealot, "dDeathLossZealot", 10f); Scribe_Values.Look(ref dDeathLossOther, "dDeathLossOther", 25f); Scribe_Values.Look(ref dDeathSecondLoss, "dDeathSecondLoss", 10f);
            Scribe_Values.Look(ref dDeathMood, "dDeathMood", -12f); Scribe_Values.Look(ref dDeathDays, "dDeathDays", 10f);
            Scribe_Values.Look(ref tierMood1, "tierMood1", 2f); Scribe_Values.Look(ref tierMood2, "tierMood2", 3f); Scribe_Values.Look(ref tierMood3, "tierMood3", 4f); Scribe_Values.Look(ref tierMood4, "tierMood4", 5f);
            Scribe_Values.Look(ref zealotAim, "zealotAim", 0.10f); Scribe_Values.Look(ref furyHealChance, "furyHealChance", 0.25f);
            Scribe_Values.Look(ref titheEnabled, "titheEnabled", true); Scribe_Values.Look(ref titheChance, "titheChance", 0.25f);
            Scribe_Values.Look(ref titheFoodChance, "titheFoodChance", 0.5f); Scribe_Values.Look(ref titheMaxValue, "titheMaxValue", 300f);
            Scribe_Values.Look(ref dLovinCooldownHours, "dLovinCooldownHours", 6f); Scribe_Values.Look(ref dInteractionsPerDay, "dInteractionsPerDay", 5);
            Scribe_Values.Look(ref prophetEnabled, "prophetEnabled", true); Scribe_Values.Look(ref thirdDayEnabled, "thirdDayEnabled", true);
            Scribe_Values.Look(ref markChance, "markChance", 0.05f); Scribe_Values.Look(ref markChanceMax, "markChanceMax", 0.25f);
            Scribe_Values.Look(ref prophetDays, "prophetDays", 15f); Scribe_Values.Look(ref prophetDeathChance, "prophetDeathChance", 0.10f);
            Scribe_Values.Look(ref prophetReturnDevotion, "prophetReturnDevotion", 10f); Scribe_Values.Look(ref prophetVisits, "prophetVisits", 3);
            Scribe_Values.Look(ref thirdDayDevotion, "thirdDayDevotion", 15f);
            Scribe_Values.Look(ref desireEnabled, "desireEnabled3", true); Scribe_Values.Look(ref askNotice, "askNotice", 0);
            Scribe_Values.Look(ref rapedMoodEnabled, "rapedMoodEnabled", true); Scribe_Values.Look(ref rapedMoodOutside, "rapedMoodOutside", -10f); Scribe_Values.Look(ref rapedMoodInside, "rapedMoodInside", -20f); Scribe_Values.Look(ref desireCooldownHours, "desireCooldownHours", 4f); Scribe_Values.Look(ref dLossRejected, "dLossRejected", 3f);
            Scribe_Values.Look(ref godheadEnabled, "godheadEnabled", true);
            Scribe_Values.Look(ref chaliceEnabled, "chaliceEnabled", true); Scribe_Values.Look(ref cheatGivesChalice, "cheatGivesChalice", true);
            Scribe_Values.Look(ref questRampPerDay, "questRampPerDay", 0.001f); Scribe_Values.Look(ref questChanceMax, "questChanceMax", 0.5f); Scribe_Values.Look(ref questCooldownYears, "questCooldownYears2", 1.5f);
            Scribe_Values.Look(ref wardenStrongPoints, "wardenStrongPoints", 1500f); Scribe_Values.Look(ref chaliceAttendDevotion, "chaliceAttendDevotion", 10f);
            Scribe_Values.Look(ref auraRadius, "auraRadius", 7f); Scribe_Values.Look(ref auraMood, "auraMood2", 5f);
            Scribe_Values.Look(ref auraHours, "auraHours", 12f); Scribe_Values.Look(ref breakChance, "breakChance2", 0.25f); Scribe_Values.Look(ref spouseCalmChance, "spouseCalmChance", 0.35f);
            Scribe_Values.Look(ref auraNeedsSight, "auraNeedsSight", true);
            Scribe_Values.Look(ref kindOpinion, "kindOpinion", 3f); Scribe_Values.Look(ref kindStacks, "kindStacks", 10); Scribe_Values.Look(ref kindDays, "kindDays", 20f);
            Scribe_Values.Look(ref unionEnabled, "unionEnabled", true); Scribe_Values.Look(ref unionIncludesRape, "unionIncludesRape", true);
            Scribe_Values.Look(ref unionMood, "unionMood2", 10f); Scribe_Values.Look(ref unionMoodStacks, "unionMoodStacks", 3);
            Scribe_Values.Look(ref unionOpinionPerSat, "unionOpinionPerSat", 15f); Scribe_Values.Look(ref unionOpinionMax, "unionOpinionMax", 15f);
            Scribe_Values.Look(ref unionOpinionVanilla, "unionOpinionVanilla", 6f); Scribe_Values.Look(ref unionOpinionStacks, "unionOpinionStacks", 5);
            Scribe_Values.Look(ref unionOpinionDays, "unionOpinionDays", 20f); Scribe_Values.Look(ref blockRapeDebuffs, "blockRapeDebuffs", true);
            Scribe_Values.Look(ref bondEnabled, "bondEnabled", true); Scribe_Values.Look(ref bondNeedsZeroWill, "bondNeedsZeroWill", true);
            Scribe_Values.Look(ref bondChance, "bondChance", 0.25f); Scribe_Values.Look(ref bondRadius, "bondRadius", 15f);
            Scribe_Values.Look(ref bondMood, "bondMood", 6f); Scribe_Values.Look(ref bondMoodHours, "bondMoodHours", 6f);
            Scribe_Values.Look(ref missDays, "missDays", 2f); Scribe_Values.Look(ref missMood, "missMood", -5f);
            Scribe_Values.Look(ref freeDays, "freeDays", 30f); Scribe_Values.Look(ref healDays, "healDays", 20f); Scribe_Values.Look(ref healKindness, "healKindness", 10);
            Scribe_Values.Look(ref griefMood, "griefMood", -15f); Scribe_Values.Look(ref griefDays, "griefDays", 15f);
            Scribe_Values.Look(ref devotedOpinion, "devotedOpinion", 25f); Scribe_Values.Look(ref bondConvertFactor, "bondConvertFactor", 1.25f);
            Scribe_Values.Look(ref gospelEnabled, "gospelEnabled", true); Scribe_Values.Look(ref gospelByMessiah, "gospelByMessiah", true);
            Scribe_Values.Look(ref gospelByHero, "gospelByHero", true); Scribe_Values.Look(ref gospelIncludesRape, "gospelIncludesRape", true);
            Scribe_Values.Look(ref gospelMessages, "gospelMessages", true);
            Scribe_Values.Look(ref gospelVanillaCap, "gospelVanillaCap", 1f); Scribe_Values.Look(ref certaintyPerSat, "certaintyPerSat", 0.75f); Scribe_Values.Look(ref satMult, "satMult", 1f); Scribe_Values.Look(ref minSat, "minSat3", 0f);
            Scribe_Values.Look(ref brokenBonusPerStage, "brokenBonusPerStage", 0.5f); Scribe_Values.Look(ref catharsisMult, "catharsisMult", 2f);
            Scribe_Values.Look(ref vanillaLovinSat, "vanillaLovinSat", 0.4f);
            Scribe_Collections.Look(ref traitsOff, "traitsOff", LookMode.Value); if (traitsOff == null) traitsOff = new HashSet<string>();
            Scribe_Values.Look(ref messiahTraitRoll, "messiahTraitRoll", true); Scribe_Values.Look(ref messiahBadTraitChance, "messiahBadTraitChance", 0.10f);
            Scribe_Values.Look(ref healingTouchChance, "healingTouchChance", 0.25f); Scribe_Values.Look(ref healingTouchSickChance, "healingTouchSickChance", 0.10f); Scribe_Values.Look(ref jealousGodDevotionLoss, "jealousGodDevotionLoss", 5f);
            Scribe_Values.Look(ref goldDiggerLeaveWealth, "goldDiggerLeaveWealth", 30000f); Scribe_Values.Look(ref homewreckerDailyChance, "homewreckerDailyChance", 0.05f);
            Scribe_Values.Look(ref wifeWorkSpeed, "wifeWorkSpeed", 0.10f); Scribe_Values.Look(ref envyMood, "envyMood", -3f); Scribe_Values.Look(ref catfightChance, "catfightChance", 0.10f);
            Scribe_Values.Look(ref consortAuraRadius, "consortAuraRadius", 10f); Scribe_Values.Look(ref consortAuraMult, "consortAuraMult", 1.5f);
            Scribe_Values.Look(ref calmPerSocial, "calmPerSocial", 0.0375f); Scribe_Values.Look(ref enticeGospelMult, "enticeGospelMult", 2f);
            Scribe_Values.Look(ref takenBlessedMood, "takenBlessedMood", 8f); Scribe_Values.Look(ref takenForcedMood, "takenForcedMood", -15f); Scribe_Values.Look(ref tornMood, "tornMood", -20f);
        }

        // Push the numbers that live in defs (thought values, stacks, durations).
        public void ApplyToDefs()
        {
            void Set(string def, float mood, float opinion, float days, int stacks)
            {
                var d = DefDatabase<ThoughtDef>.GetNamedSilentFail(def); if (d == null) return;
                if (d.stages != null && d.stages.Count > 0) { d.stages[0].baseMoodEffect = mood; d.stages[0].baseOpinionOffset = opinion; }
                if (days > 0f) d.durationDays = days;
                if (stacks > 0) d.stackLimit = stacks;
            }
            Set("VM_BlessedPresence", auraMood, 0f, auraHours / 24f, 1);
            Set("VM_MessiahKindness", 0f, kindOpinion, kindDays, kindStacks);
            Set("VM_MessiahUnion", unionMood, 0f, 1f, unionMoodStacks);
            Set("VM_MessiahUnionOpinion", 0f, 10f, unionOpinionDays, unionOpinionStacks);
#if !STEAM
            Set("VM_TraumaBondNear", bondMood, 0f, bondMoodHours / 24f, 1);
            Set("VM_TraumaBondMissing", missMood, 0f, 0.25f, 1);
            Set("VM_TraumaBondGrief", griefMood, 0f, griefDays, 1);
            Set("VM_TraumaBondDevoted", 0f, devotedOpinion, 60f, 1);
#endif
            Set("VM_MessiahDied", dDeathMood, 0f, dDeathDays, 1);
#if !STEAM
            Set("VM_TakenByMessiah", tTaken, 0f, 3f, 100);
            Set("VM_FirstTimeMessiah", tFirstTime, 0f, 10f, 1);
            Set("VM_FilledByMessiah", tFilled, 0f, 3f, 5);
            Set("VM_LayWithMessiah", tLayWith, 0f, 1f, 1);
#endif
            Set("VM_ConceivedMessiahChild", tConceived, 0f, 10f, 1);
            Set("VM_LostMessiahChild", tLost, 0f, 20f, 1);
            var carry = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_CarryingMessiahChild");
            if (carry?.stages != null && carry.stages.Count > 0) carry.stages[0].baseMoodEffect = tCarrying;
#if !STEAM
            Set("VM_TakenAsConsortBlessed", takenBlessedMood, 0f, 10f, 1); Set("VM_TakenAsConsortForced", takenForcedMood, 0f, 10f, 1); Set("VM_HaremEnvy", envyMood, 0f, 0f, 0);
            { var ev = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_HaremEnvy"); if (ev?.stages != null && ev.stages.Count > 1) ev.stages[1].baseMoodEffect = envyMood * 2f; }
            foreach (var tn in VT.All)
            {
                var td = DefDatabase<TraitDef>.GetNamedSilentFail(tn); if (td == null) continue;
                if (!baseCommonality.ContainsKey(tn)) baseCommonality[tn] = (fCom(td), fComF(td));
                var bc = baseCommonality[tn];
                fCom(td) = traitsOff.Contains(tn) ? 0f : bc.Item1;
                fComF(td) = traitsOff.Contains(tn) ? (bc.Item2 >= 0f ? 0f : bc.Item2) : bc.Item2;
            } Set("VM_TornFromSpouse", tornMood, 0f, 10f, 1);
            var mr = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_MessiahRaped");
            if (mr?.stages != null && mr.stages.Count >= 2) { mr.stages[0].baseMoodEffect = rapedMoodOutside; mr.stages[1].baseMoodEffect = rapedMoodInside; if (mr.stages.Count >= 4) { mr.stages[2].baseMoodEffect = rapedMoodOutside * 1.5f; mr.stages[3].baseMoodEffect = rapedMoodInside * 1.5f; } }
#endif
            var dm = DefDatabase<ThoughtDef>.GetNamedSilentFail("VM_DevotionMood");
            if (dm?.stages != null && dm.stages.Count >= 4)
            { dm.stages[0].baseMoodEffect = tierMood1; dm.stages[1].baseMoodEffect = tierMood2; dm.stages[2].baseMoodEffect = tierMood3; dm.stages[3].baseMoodEffect = tierMood4; }
        }
    }

    public class MessiahMod : Mod
    {
        public static MSettings S;
        int tab, lastTab = -1;
        Vector2 scroll;
        readonly System.Collections.Generic.Dictionary<string, float> contentH = new System.Collections.Generic.Dictionary<string, float>();
        public MessiahMod(ModContentPack p) : base(p) { S = GetSettings<MSettings>(); }
        public override string SettingsCategory() => "Messiah";
        public override void WriteSettings() { base.WriteSettings(); S.ApplyToDefs(); }

#if !STEAM
        static readonly (string id, string name, string author, string why)[] RjwRecs =
        {
            ("rjw.sexperience.ideology", "RJW Sexperience Ideology", "amevarashi", "Promiscuous / Rape precepts that let followers ask the Messiah; virginity and 'ordinary sex' blessings"),
            ("rjw.menstruation", "RJW Menstruation Cycle", "lutepickle", "'came inside' and unwanted-pregnancy thoughts that become blessings"),
        };
        public static readonly string[] AskNoticeNames = { "None", "Each ask", "Yes only", "No only", "Rape only" };
#endif
        const float RowH = 26f;
        static void Row(Listing_Standard l, string label, string value, ref float v, float min, float max, float round)
        {
            Rect r = l.GetRect(RowH);
            var tip = Tips.Get(label); if (tip != null) TooltipHandler.TipRegion(r, tip);
            Rect left = r.LeftPart(0.55f), right = r.RightPart(0.43f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(left, label + ": " + value);
            Text.Anchor = TextAnchor.UpperLeft;
            float nv = Widgets.HorizontalSlider(new Rect(right.x, right.y + 6f, right.width, 16f), v, min, max);
            v = round > 0f ? Mathf.Round(nv / round) * round : nv;
            l.Gap(2f);
        }
        static void F(Listing_Standard l, string label, ref float v, float min, float max, string fmt = "0")
        { Row(l, label, v.ToString(fmt), ref v, min, max, fmt == "0" ? 1f : 0.01f); }
        static void I(Listing_Standard l, string label, ref int v, int min, int max)
        { float f = v; Row(l, label, v.ToString(), ref f, min, max, 1f); v = Mathf.RoundToInt(f); }
        static void P(Listing_Standard l, string label, ref float v)
        { Row(l, label, v.ToStringPercent(), ref v, 0f, 1f, 0.01f); }
        static void C(Listing_Standard l, string label, ref bool v) { l.CheckboxLabeled(label, ref v, Tips.Get(label)); }
        static bool Radio(Listing_Standard l, string label, bool on)
        { float y = l.CurHeight; bool hit = l.RadioButton(label, on); var t = Tips.Get(label); if (t != null) TooltipHandler.TipRegion(new Rect(0f, y, l.ColumnWidth, l.CurHeight - y), t); return hit; }
        static void TipLast(Listing_Standard l, float y, string label)
        { var t = Tips.Get(label); if (t != null) TooltipHandler.TipRegion(new Rect(0f, y, l.ColumnWidth, l.CurHeight - y), t); }

        static string SectionTitle(string s)
        {
            switch (s)
            {
                case "Presence": return "Presence";
                case "Kindness": return "Kindness";
                case "Union": return "After lovin'";
                case "Blessings": return "Blessings";
                case "Asking": return "Followers asking for lovin'";
                case "Devotion": return "Gaining devotion";
                case "Losses": return "Losing devotion";
                case "Faith": return "Prophet and the Third Day";
                case "Chalice": return "Chalice";
                default: return s;
            }
        }

        public override void DoSettingsWindowContents(Rect r)
        {
#if STEAM
            const bool rjw = false;
#else
            bool rjw = RjwHook.Active;
            // Only list what is missing for full features; nothing when everything is installed.
            Text.Font = GameFont.Tiny;
            foreach (var rec in RjwRecs)
            {
                if (ModsConfig.IsActive(rec.id) || ModsConfig.IsActive(rec.id + "_steam")) continue;
                var old = GUI.color; GUI.color = new Color(1f, 0.35f, 0.35f);
                Widgets.Label(new Rect(r.x, r.y, r.width, 18f), "Add " + rec.name + " by " + rec.author + " for: " + rec.why);
                GUI.color = old;
                r = new Rect(r.x, r.y + 18f, r.width, r.height - 18f);
            }
            Text.Font = GameFont.Small;
            r = new Rect(r.x, r.y + 4f, r.width, r.height - 4f);
#endif
            var groups = new System.Collections.Generic.List<(string name, string[] secs)>
            {
                ("Messiah", new[] { "Presence", "Kindness" }),
                ("Lovin'", rjw ? new[] { "Union", "Blessings", "Asking" } : new[] { "Union", "Blessings" }),
                ("Gospel", new[] { "Gospel" }),
            };
#if !STEAM
            if (rjw) groups.Add(("Trauma bond", new[] { "Trauma bond" }));
#endif
            groups.Add(("Devotion", new[] { "Devotion", "Losses" }));
            groups.Add(("Rewards", new[] { "Tiers & tithe" }));
            groups.Add(("Faith", new[] { "Faith", "Chalice" }));
            if (ModsConfig.IdeologyActive) groups.Add(("Harem", new[] { "Harem" }));
            groups.Add(("Traits", new[] { "Traits" }));
            groups.Add(("Godhead", new[] { "Godhead" }));
            var tabs = groups.Select(g => g.name).ToList();
            if (tab >= tabs.Count) tab = 0;

            int perRow = 6, rows = (tabs.Count + perRow - 1) / perRow;
            float bw = r.width / perRow;
            for (int i = 0; i < tabs.Count; i++)
            {
                Rect br = new Rect(r.x + (i % perRow) * bw, r.y + (i / perRow) * 32f, bw - 4f, 30f);
                if (i == tab) Widgets.DrawHighlightSelected(br);
                if (Widgets.ButtonText(br, tabs[i])) tab = i;
            }
            float top = rows * 32f + 8f;
            Rect body = new Rect(r.x, r.y + top, r.width, r.height - top - 40f);
            if (tab != lastTab) { scroll = Vector2.zero; lastTab = tab; }
            contentH.TryGetValue(tabs[tab], out float ch);
            bool needScroll = ch > body.height;
            Rect view = new Rect(0f, 0f, body.width - (needScroll ? 16f : 0f), Mathf.Max(ch, body.height));
            if (needScroll) Widgets.BeginScrollView(body, ref scroll, view);
            else Widgets.BeginGroup(body);
            // Very tall listing rect: Listing_Standard would otherwise wrap overflow into an unseen second column.
            var l = new Listing_Standard(); l.Begin(new Rect(0f, 0f, view.width, 100000f));
            var secs = groups[tab].secs;
            for (int si = 0; si < secs.Length; si++)
            {
            if (secs.Length > 1)
            {
                if (si > 0) l.Gap(8f);
                Text.Font = GameFont.Medium; l.Label(SectionTitle(secs[si])); Text.Font = GameFont.Small;
                l.GapLine(4f);
            }
            switch (secs[si])
            {
                case "Presence":
                    F(l, "Aura radius (tiles)", ref S.auraRadius, 1f, 30f);
                    F(l, "Aura mood", ref S.auraMood, 0f, 40f);
                    F(l, "Aura mood lasts (hours)", ref S.auraHours, 1f, 48f);
                    C(l, "Aura needs line of sight", ref S.auraNeedsSight);
                    P(l, "Chance to talk someone down from a mental break", ref S.breakChance);
                    P(l, "...if they're the Messiah's spouse", ref S.spouseCalmChance);
                    break;
                case "Kindness":
                    F(l, "Opinion per good interaction", ref S.kindOpinion, 0f, 20f);
                    I(l, "Max stacks", ref S.kindStacks, 1, 20);
                    F(l, "Lasts (days)", ref S.kindDays, 1f, 60f);
                    break;
                case "Union":
                    C(l, "Enabled (lovin' with the Messiah, same ideoligion)", ref S.unionEnabled);
                    F(l, "Union mood", ref S.unionMood, 0f, 40f);
                    I(l, "Union mood max stacks", ref S.unionMoodStacks, 1, 10);
                    if (rjw)
                    {
                        F(l, "Opinion per point of satisfaction", ref S.unionOpinionPerSat, 0f, 100f);
                        F(l, "Max opinion per encounter", ref S.unionOpinionMax, 1f, 50f);
                    }
                    else F(l, "Opinion per lovin'", ref S.unionOpinionVanilla, 0f, 50f);
                    I(l, "Opinion max stacks", ref S.unionOpinionStacks, 1, 20);
                    F(l, "Opinion lasts (days)", ref S.unionOpinionDays, 1f, 60f);
                    break;
#if !STEAM
                case "Trauma bond":
                    C(l, "Enabled", ref S.bondEnabled);
                    C(l, "Prisoners need 0 will", ref S.bondNeedsZeroWill);
                    P(l, "Chance per rape while extremely broken", ref S.bondChance);
                    F(l, "Near radius (tiles)", ref S.bondRadius, 1f, 40f);
                    F(l, "Near mood", ref S.bondMood, 0f, 30f);
                    F(l, "Near mood lasts (hours)", ref S.bondMoodHours, 1f, 24f);
                    F(l, "Separation anxiety after (days)", ref S.missDays, 0.5f, 15f, "0.0");
                    F(l, "Separation anxiety mood", ref S.missMood, -20f, 0f);
                    F(l, "Breaks free after apart (days)", ref S.freeDays, 5f, 120f);
                    F(l, "Heals after unhurt (days)", ref S.healDays, 5f, 120f);
                    I(l, "...and good interactions needed", ref S.healKindness, 1, 50);
                    F(l, "Devoted opinion when healed", ref S.devotedOpinion, 0f, 60f);
                    F(l, "Grief mood if the Messiah dies", ref S.griefMood, -40f, 0f);
                    F(l, "Grief lasts (days)", ref S.griefDays, 1f, 60f);
                    F(l, "Conversion boost toward the Messiah's ideoligion (x)", ref S.bondConvertFactor, 1f, 3f, "0.00");
                    break;
#endif
                case "Gospel":
                    C(l, "Enabled (conversion through lovin')", ref S.gospelEnabled);
                    C(l, "Messiah gene carriers spread it", ref S.gospelByMessiah);
                    if (rjw)
                    {
                        C(l, "RJW Hero spreads it", ref S.gospelByHero);
                    }
                    C(l, "Show messages", ref S.gospelMessages);
                    F(l, "Certainty lost per point of satisfaction", ref S.certaintyPerSat, 0.1f, 3f, "0.00");
                    if (rjw)
                    {
                        F(l, "Satisfaction multiplier", ref S.satMult, 0f, 5f, "0.00");
                        F(l, "Minimum satisfaction counted", ref S.minSat, 0f, 1f, "0.00");
                        F(l, "Broken bonus per 'feeling broken' stage", ref S.brokenBonusPerStage, 0f, 2f, "0.00");
                    }
                    else F(l, "Satisfaction per lovin'", ref S.vanillaLovinSat, 0f, 1f, "0.00");
                    F(l, "Catharsis multiplier", ref S.catharsisMult, 1f, 5f, "0.00");
                    F(l, "Max per encounter (x a vanilla convert attempt)", ref S.gospelVanillaCap, 0.25f, 5f, "0.00");
                    break;
                case "Devotion":
                    C(l, "Enabled (followers of the living Messiah's faith)", ref S.devotionEnabled);
                    F(l, "Devotion near radius (tiles)", ref S.dNearRadius, 1f, 20f);
                    P(l, "Mood needed to gain near the Messiah", ref S.dNearMoodMin);
                    F(l, "Gain per hour near the Messiah", ref S.dGainNearPerHour, 0f, 5f, "0.00");
                    F(l, "Gain: good interaction", ref S.dGainInteraction, 0f, 10f, "0.0");
                    F(l, "Gain: lovin'", ref S.dGainLovin, 0f, 20f, "0.0");
                    F(l, "...counts once per (hours)", ref S.dLovinCooldownHours, 0f, 24f);
                    I(l, "Interactions that count per day", ref S.dInteractionsPerDay, 1, 30);
                    F(l, "Gain: ritual/speech the Messiah leads", ref S.dGainRitual, 0f, 30f, "0.0");
                    F(l, "Gain: calmed out of a break", ref S.dGainCalm, 0f, 30f, "0.0");
                    F(l, "Gain multiplier if the Messiah is leader", ref S.dLeaderMult, 1f, 3f, "0.00");
                    F(l, "Daily gain cap: lovers", ref S.capLover, 0.5f, 20f, "0.0");
                    F(l, "Daily gain cap: everyone else", ref S.capOther, 0.5f, 20f, "0.0");
                    F(l, "Gain per enemy the Messiah kills (outside the cap)", ref S.dGainKill, 0f, 5f, "0.0");
                    F(l, "...kill gain max per day", ref S.capKill, 0f, 20f, "0.0");
                    F(l, "One-time moments (first time, conception, anointing)", ref S.dOneTime, 0f, 50f);
                    break;
                case "Losses":
                    P(l, "Low mood below", ref S.dLowMoodMax);
                    F(l, "...loss per day at 0% mood (scales down to the threshold)", ref S.dLowMoodMaxLossPerDay, 0f, 30f, "0.0");
                    F(l, "Away grace (days)", ref S.dAbsenceDays, 0f, 10f, "0.0");
                    F(l, "Loss per day away after that (Zealots exempt)", ref S.dLossAbsencePerDay, 0f, 10f, "0.0");
                    F(l, "Insulted by the Messiah", ref S.dLossInsult, 0f, 20f, "0.0");
                    F(l, "The Messiah goes down (everyone, once per day)", ref S.dLossDowned, 0f, 50f);
                    F(l, "Messiah's death: Zealots lose", ref S.dDeathLossZealot, 0f, 100f);
                    F(l, "Messiah's death: everyone else loses", ref S.dDeathLossOther, 0f, 100f);
                    F(l, "Not risen within 3 days: everyone loses again", ref S.dDeathSecondLoss, 0f, 100f);
                    F(l, "Messiah's death: mood", ref S.dDeathMood, -40f, 0f);
                    F(l, "Messiah's death: mood lasts (days)", ref S.dDeathDays, 1f, 60f);
                    break;
                case "Blessings":
                    C(l, rjw ? "Sex-related negatives become blessings when the Messiah is the partner (same faith)" : "Pregnancy by the Messiah is a blessing (same faith)", ref S.blockRapeDebuffs);
                    if (rjw)
                    {
                        F(l, "Taken by the Messiah (replaces rape thoughts, 3 days)", ref S.tTaken, 0f, 30f);
                        F(l, "Gave my first time to the Messiah (10 days)", ref S.tFirstTime, 0f, 60f);
                        F(l, "The Messiah filled me (3 days)", ref S.tFilled, 0f, 20f);
                        F(l, "Lay with the Messiah (replaces 'ordinary sex', 1 day)", ref S.tLayWith, 0f, 20f);
                    }
                    F(l, "Conceived the Messiah's child (10 days)", ref S.tConceived, 0f, 60f);
                    F(l, "Carrying the Messiah's child (while pregnant)", ref S.tCarrying, 0f, 20f);
                    F(l, "Lost the Messiah's child (20 days)", ref S.tLost, -60f, 0f);
                    if (rjw) F(l, "Turned away by the Messiah: opinion", ref S.tRejectedOpinion, -30f, 0f);
                    break;
                case "Tiers & tithe":
                    F(l, "Follower mood", ref S.tierMood1, 0f, 20f);
                    F(l, "Devotee mood", ref S.tierMood2, 0f, 20f);
                    F(l, "Disciple mood", ref S.tierMood3, 0f, 20f);
                    F(l, "Zealot mood", ref S.tierMood4, 0f, 20f);
                    P(l, "Zealot shooting hit chance bonus", ref S.zealotAim);
                    P(l, "Martyr's Fury: chance per wound to heal", ref S.furyHealChance);
                    C(l, "Tithes from friendly visitors", ref S.titheEnabled);
                    P(l, "Tithe chance", ref S.titheChance);
                    P(l, "...food instead of valuables", ref S.titheFoodChance);
                    F(l, "Valuables worth up to (silver)", ref S.titheMaxValue, 50f, 2000f);
                    break;
                case "Faith":
                    C(l, "Prophet ability (needs Ideology)", ref S.prophetEnabled);
                    F(l, "Prophet trip (days)", ref S.prophetDays, 3f, 60f);
                    I(l, "Factions visited per trip", ref S.prophetVisits, 1, 8);
                    P(l, "Chance the prophet never returns", ref S.prophetDeathChance);
                    F(l, "Prophet devotion on return", ref S.prophetReturnDevotion, 0f, 50f);
                    P(l, "New pawns following the faith, per mark", ref S.markChance);
                    P(l, "...maximum per faction", ref S.markChanceMax);
                    C(l, "The Third Day (a Zealot's sacrifice resurrects the Messiah)", ref S.thirdDayEnabled);
                    F(l, "Devotion when the Messiah rises", ref S.thirdDayDevotion, 0f, 50f);
                    break;
                case "Asking":
#if !STEAM
                    if (rjw)
                    {
                        C(l, "Horny followers ask the Messiah for lovin' (Promiscuous, or rape Acceptable/Proud)", ref S.desireEnabled);
                        F(l, "...at most once per (hours, per follower)", ref S.desireCooldownHours, 1f, 48f);
                        F(l, "Devotion lost when the Messiah says no", ref S.dLossRejected, 0f, 20f, "0.0");
                        {
                            Rect nr = l.GetRect(26f); TooltipHandler.TipRegion(nr, Tips.Get("Notices when asked for lovin':"));
                            Text.Anchor = TextAnchor.MiddleLeft; Widgets.Label(nr.LeftPart(0.55f), "Notices when asked for lovin':"); Text.Anchor = TextAnchor.UpperLeft;
                            if (Widgets.ButtonText(nr.RightPart(0.43f), AskNoticeNames[S.askNotice]))
                            {
                                var opts = new System.Collections.Generic.List<FloatMenuOption>();
                                for (int i = 0; i < AskNoticeNames.Length; i++) { int k = i; opts.Add(new FloatMenuOption(AskNoticeNames[k], () => S.askNotice = k)); }
                                Find.WindowStack.Add(new FloatMenu(opts));
                            }
                            l.Gap(2f);
                        }
                        C(l, "The Messiah loses mood when raped", ref S.rapedMoodEnabled);
                        F(l, "...mood (no cum inside)", ref S.rapedMoodOutside, -40f, 0f);
                        F(l, "...mood (came inside)", ref S.rapedMoodInside, -40f, 0f);
                    }
#endif
                    break;
                case "Godhead":
                    if (!ModsConfig.RoyaltyActive) { l.Label("Godhead needs Royalty. It stays off without it."); break; }
                    C(l, "Godhead enabled", ref S.godheadEnabled);
                    l.Label("When off, there is no rite, no devotion bar, no deeds tracking and no god powers.");
                    break;
                case "Chalice":
                    C(l, "Chalice quests enabled", ref S.chaliceEnabled);
                    F(l, "Daily chance grows by (% per day)", ref S.questRampPerDay, 0f, 0.02f, "0.000");
                    P(l, "...up to a daily chance of", ref S.questChanceMax);
                    F(l, "Cooldown after declining (years)", ref S.questCooldownYears, 0f, 10f, "0.0");
                    F(l, "Real Highthrall Warden at threat points", ref S.wardenStrongPoints, 300f, 6000f);
                    F(l, "Devotion for witnesses of the anointing", ref S.chaliceAttendDevotion, 0f, 50f);
                    l.Gap(10f);
                    if (Current.Game == null) l.Label("Load a game to use the cheat.");
                    else
                    {
                        float yc = l.CurHeight;
                        bool cheat = l.ButtonText("Cheat: give me the Chalice");
                        TipLast(l, yc, "Cheat: give me the Chalice");
                        if (cheat) ChaliceUtil.CheatGiveChalice();
                        float yq = l.CurHeight;
                        bool quest = l.ButtonText("Cheat: start the Chalice quest");
                        TipLast(l, yq, "Cheat: start the Chalice quest");
                        if (quest) ChaliceUtil.CheatStartQuest();
                    }
                    break;
                case "Traits":
                    l.Label("New traits for regular pawns, plus traits only the Messiah can get. The regular ones only show up on new pawns from a faith with the Harem meme, except Heretic, which only shows up outside one. Untick a trait to stop it showing up and turn off what it does. Hover a trait to see what it does.");
                    l.Gap(6f);
                    C(l, "The Messiah gets a trait of their own when they rise", ref S.messiahTraitRoll);
                    P(l, "Chance that trait is a bad one", ref S.messiahBadTraitChance);
                    P(l, "Healing Touch: chance a tended wound closes", ref S.healingTouchChance);
                    P(l, "Healing Touch: chance a tended sickness gives immunity", ref S.healingTouchSickChance);
                    F(l, "Jealous God: devotion a straying spouse loses", ref S.jealousGodDevotionLoss, 0f, 30f);
                    F(l, "Gold Digger: leaves if colony wealth drops below", ref S.goldDiggerLeaveWealth, 0f, 200000f, "0");
                    P(l, "Homewrecker: daily chance to talk their way into the household", ref S.homewreckerDailyChance);
                    l.Gap(6f);
                    foreach (var grp in new[] { ("Regular pawns", VT.Normal), ("Messiah only, good", VT.MessiahGood), ("Messiah only, bad", VT.MessiahBad) })
                    {
                        Text.Font = GameFont.Medium; l.Label(grp.Item1); Text.Font = GameFont.Small;
                        foreach (var tn in grp.Item2)
                        {
                            var td = VT.Def(tn); if (td == null) continue;
                            bool on = !S.traitsOff.Contains(tn), was = on;
                            var dd = td.degreeDatas[td.degreeDatas.Count - 1];
                            string tip = string.Join("\n\n", td.degreeDatas.Select(x => x.label.CapitalizeFirst() + ": " + x.description.Replace("{PAWN_nameDef}", "This pawn").Replace("[PAWN_nameDef]", "This pawn").Replace("{PAWN_pronoun}", "they").Replace("{PAWN_possessive}", "their").Replace("{PAWN_objective}", "them")));
                            l.CheckboxLabeled(string.Join(" / ", td.degreeDatas.Select(x => x.label.CapitalizeFirst())), ref on, tip);
                            if (on != was) { if (on) S.traitsOff.Remove(tn); else S.traitsOff.Add(tn); S.ApplyToDefs(); }
                        }
                        l.Gap(6f);
                    }
                    break;
                case "Harem":
                    l.Label("The Harem meme lets the Messiah (or the leader, if there is no Messiah) marry without limit, and those spouses are the harem. Only genders that fit the Messiah's orientation count, and an asexual Messiah cannot keep a harem.");
                    l.Gap(6f);
                    P(l, "Spouses work faster by", ref S.wifeWorkSpeed);
                    F(l, "Envy mood for unmarried followers", ref S.envyMood, -20f, 0f);
                    P(l, "Catfight chance per day", ref S.catfightChance);
                    F(l, "Favored Consort aura radius (tiles)", ref S.consortAuraRadius, 1f, 30f);
                    F(l, "Favored Consort aura devotion multiplier", ref S.consortAuraMult, 1f, 5f, "0.00");
                    P(l, "Calm chance per point of Social", ref S.calmPerSocial);
                    F(l, "Entice: faith loss multiplier", ref S.enticeGospelMult, 1f, 5f, "0.00");
                    F(l, "Taken as a spouse: mood if same faith", ref S.takenBlessedMood, 0f, 40f);
                    F(l, "Taken as a spouse: mood if other faith", ref S.takenForcedMood, -40f, 0f);
                    F(l, "Taken as a spouse: extra mood if already married", ref S.tornMood, -40f, 0f);
                    break;
            }
            }
            contentH[tabs[tab]] = l.CurHeight + 4f;
            l.End();
            if (needScroll) Widgets.EndScrollView();
            else Widgets.EndGroup();

            if (Widgets.ButtonText(new Rect(r.x, r.yMax - 32f, 180f, 30f), "Reset all to defaults"))
            {
                var d = new MSettings();
                foreach (var f in typeof(MSettings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    f.SetValue(S, f.GetValue(d));
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class ApplyOnStartup { static ApplyOnStartup() { MessiahMod.S.ApplyToDefs(); } }
}
