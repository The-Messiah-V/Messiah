using System;
using LudeonTK;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;
using UnityEngine;

namespace MessiahGene
{
    // Dev mode only: shortcuts for testing Godhead and Holy War.
    public static class GodDebug
    {
        static bool Ready() { if (!Godhead.Enabled) { Messages.Message("Godhead is off or Royalty is missing.", MessageTypeDefOf.RejectInput, false); return false; } return true; }

        [DebugAction("Messiah Godhead", "Fill all followers' devotion", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void FillDevotion()
        {
            if (!Ready()) return;
            foreach (var p in Godhead.Followers()) p.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel = 100f;
            if (GodheadGame.Inst.god != GodType.None) { GodheadGame.Inst.faith = Mathf.Max(GodheadGame.Inst.faith, Godhead.Combined()); Godhead.FillGrace(); }
            Messages.Message("Combined devotion: " + (int)Godhead.Combined(), MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction("Messiah Godhead", "Open the path", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void OpenPath() { if (Ready()) GodheadGame.Inst.pathOpen = true; }

        [DebugAction("Messiah Godhead", "Meet all milestones", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Milestones()
        {
            if (!Ready()) return;
            var c = GodheadGame.Inst.counts;
            foreach (var k in new[] { "beggarsFed", "joinersAccepted", "prisonersReleased", "outsidersTended", "raidsNoDeaths", "basesDestroyed", "colonistsRescued", "raidersKilled", "meditateHours", "researchDone", "partsInstalled", "childrenBorn", "gospelConverts" }) c[k] = 1000;
            for (int i = 0; i < 10; i++) if (!GodheadGame.Inst.loversSeen.Contains(-1000 - i)) GodheadGame.Inst.loversSeen.Add(-1000 - i);
            var m = Godhead.Messiah; var sk = m?.skills?.GetSkill(SkillDefOf.Intellectual); if (sk != null && sk.Level < 15) sk.Level = 15;
        }

        [DebugAction("Messiah Godhead", "Ascend as...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> Ascend()
        {
            var list = new List<DebugActionNode>();
            foreach (GodType t in new[] { GodType.Compassion, GodType.Guardian, GodType.Awakened, GodType.Machine, GodType.Tantric })
                list.Add(new DebugActionNode(Godhead.Label(t), DebugActionType.Action, () =>
                {
                    if (!Ready() || Godhead.Messiah == null) return;
                    var G = GodheadGame.Inst; G.pathOpen = true; G.god = GodType.None; G.grantedUpTo = 0;
                    Pawn mm = Godhead.Messiah;
                    foreach (var h in mm.health.hediffSet.hediffs.Where(h => h.def.defName.StartsWith("VM_God_")).ToList()) mm.health.RemoveHediff(h);
                    var mind = DefDatabase<TraitDef>.GetNamedSilentFail("VM_MachineMind");
                    var mt = mind == null ? null : mm.story.traits.GetTrait(mind);
                    if (mt != null) mm.story.traits.RemoveTrait(mt);
                    Godhead.Ascend(mm, t);
                }));
            return list;
        }

        [DebugAction("Messiah Godhead", "Female Messiah: start labor", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void FemLabor()
        {
            var m = DevotionUtil.Living; var h = m?.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PregnantHuman);
            if (h == null) { Log.Message("[Messiah] FEMBIRTH no pregnancy"); return; }
            h.Severity = 0.9999f;
            Log.Message("[Messiah] FEMBIRTH labor starting for " + m.LabelShort);
        }

        [DebugAction("Messiah Godhead", "Female Messiah: give birth now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void FemBirthNow()
        {
            var m = DevotionUtil.Living; var hp = m?.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PregnantHuman) as Hediff_Pregnant;
            if (hp == null) { Log.Message("[Messiah] FEMBIRTH no pregnancy"); return; }
            var outcome = RitualOutcomeEffectDefOf.ChildBirth.outcomeChances.OrderByDescending(o => o.positivityIndex).First();
            var mi = typeof(PregnancyUtility).GetMethod("ApplyBirthOutcome");
            var ps = mi.GetParameters(); var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                switch (ps[i].Name)
                {
                    case "outcome": args[i] = outcome; break;
                    case "quality": args[i] = 1f; break;
                    case "genes": args[i] = hp.geneSet?.GenesListForReading; break;
                    case "geneticMother": args[i] = hp.Mother ?? m; break;
                    case "birtherThing": args[i] = m; break;
                    case "father": args[i] = hp.Father; break;
                    default: args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null; break;
                }
            }
            var baby = mi.Invoke(null, args) as Pawn;
            if (m.health.hediffSet.hediffs.Contains(hp)) m.health.RemoveHediff(hp);
            Log.Message("[Messiah] FEMBIRTH born: " + (baby == null ? "none" : baby.LabelShort + " race " + baby.def.defName + " kind " + baby.kindDef.defName + " messiahGene " + Succession.HasGene(baby) + " father " + hp.Father?.LabelShort));
        }

        [DebugAction("Messiah Godhead", "Female Messiah: newborn report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void FemNewborn()
        {
            var m = DevotionUtil.Living;
            var kids = Find.CurrentMap.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && p.ageTracker.AgeBiologicalTicks < 60000 * 2).ToList();
            Log.Message("[Messiah] FEMBIRTH newborns: " + string.Join(", ", kids.Select(k => k.LabelShort + " race " + k.def.defName + " kind " + k.kindDef.defName + " mother " + (k.GetMother()?.LabelShort ?? "-") + " messiahGene " + Succession.HasGene(k))) + " | labor=" + (m?.health.hediffSet.GetFirstHediff<Hediff_Labor>() != null) + " pushing=" + (m?.health.hediffSet.GetFirstHediff<Hediff_LaborPushing>() != null) + " pregnant=" + (m?.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PregnantHuman) != null));
        }

        static bool FemHasThought(Pawn p, string n) { var l = new List<Thought>(); p.needs.mood.thoughts.GetAllMoodThoughts(l); return l.Any(t => t.def.defName == n); }
        [DebugAction("Messiah Godhead", "Female Messiah: conceive test", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void FemaleConceiveTest()
        {
            var m = DevotionUtil.Living; var sb = new System.Text.StringBuilder("[Messiah] FEMTEST ");
            if (!FemaleMessiah.IsFemaleMessiah(m)) { Log.Message(sb + "the Messiah is not a woman"); return; }
            var men = m.Map.mapPawns.FreeColonistsSpawned.Where(p => p.gender == Gender.Male && AgeGate.Adult(p)).Take(3).ToList();
            if (men.Count == 0) { Log.Message(sb + "no men"); return; }
            foreach (var man in men) FemaleMessiah.NoteInside(m, man);
            sb.Append("men=" + FemaleMessiah.MenInWindow(m, men[0]) + " chance=" + FemaleMessiah.BaseChance(FemaleMessiah.MenInWindow(m, men[0])).ToStringPercent());
            int hits = 0; for (int i = 0; i < 1000; i++) if (Rand.Chance(FemaleMessiah.BaseChance(FemaleMessiah.MenInWindow(m, men[0])))) hits++;
            sb.Append(" sim1000=" + hits);
            var old = m.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PregnantHuman); if (old != null) m.health.RemoveHediff(old);
            var h = (Hediff_Pregnant)HediffMaker.MakeHediff(HediffDefOf.PregnantHuman, m);
            h.SetParents(m, men[0], PregnancyUtility.GetInheritedGeneSet(men[0], m));
            m.health.AddHediff(h);
            FemaleMessiah.Tick();
            sb.Append(" | carrying=" + FemaleMessiah.Carrying(m) + " father=" + FemaleMessiah.FatherOf(m)?.LabelShort);
            sb.Append(" holyThought=" + (FemHasThought(m, "VM_HolyPregnancy")));
            var f = m.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p != m && p.Ideo == m.Ideo);
            if (f != null) { f.needs.mood.thoughts.situational.Notify_SituationalThoughtsDirty(); sb.Append(" followerThought=" + FemHasThought(f, "VM_MessiahWithChild")); }
            var aspara = HarmonyLib.AccessTools.TypeByName("AsparaFollow.BirthWatch");
            var w = aspara == null ? null : HarmonyLib.AccessTools.Field(aspara, "Inst").GetValue(null);
            if (w != null) sb.Append(" asparaDecided=" + HarmonyLib.AccessTools.Method(aspara, "Decided").Invoke(w, new object[] { m }) + " asparaChild=" + HarmonyLib.AccessTools.Method(aspara, "AsparaChild").Invoke(w, new object[] { m }));
            // traits by Messiah gender
            var cf = men[0];
            foreach (var n in new[] { VT.ChosenFather, VT.DevotedLover }) if (!cf.story.traits.HasTrait(VT.Def(n))) cf.story.traits.GainTrait(new Trait(VT.Def(n)));
            sb.Append(" | ChosenFather active=" + VT.Has(cf, VT.ChosenFather) + " DevotedLover active=" + VT.Has(cf, VT.DevotedLover));
            sb.Append(" ChosenVessel gate=" + VT.GenderOk(VT.ChosenVessel) + " CravesSeed gate=" + VT.GenderOk(VT.CravesSeed));
            cf.needs.mood.thoughts.situational.Notify_SituationalThoughtsDirty();
            sb.Append(" fatherJoy=" + FemHasThought(cf, "VM_ChosenFatherJoy") + " devoted=" + FemHasThought(cf, "VM_DevotedLoverThought"));
            sb.Append(" | pronouns: " + Godhead.Milestones(GodType.Machine, out string hint) + " '" + hint + "'");
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Make this pawn the Messiah", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void MakeMessiah(Pawn p)
        {
            if (p == null || !p.RaceProps.Humanlike || p.Faction != Faction.OfPlayer) return;
            if (!Succession.HasGene(p)) p.genes.AddGene(MDefOf.VM_Messiah, true);
            Succession.SetPrimary(p);
            Messages.Message(p.LabelShort + " is now the Messiah.", p, MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction("Messiah Godhead", "Play godhead animation...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> PlayAnim()
        {
            var list = new List<DebugActionNode>();
            foreach (var set in new[] { "ApotheosisCompassion", "ApotheosisGuardian", "ApotheosisAwakened", "ApotheosisMachine", "ApotheosisTantric", "Rebuild", "Phoenix", "Nirvana" })
            {
                string st = set;
                list.Add(new DebugActionNode(st, DebugActionType.Action, () => { if (Godhead.Messiah != null) GodAnim.Play(Godhead.Messiah, st, st == "Phoenix" || st == "Nirvana" ? 2f : 1f); }));
            }
            return list;
        }

        [DebugAction("Messiah Godhead", "Trait report (pools + Messiah)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void TraitReport()
        {
            string r = GodTraits.Report(Godhead.Messiah);
            Log.Message("[Messiah] TRAITREPORT\n" + r);
        }

        [DebugAction("Messiah Godhead", "Give test flaws (bad + social + psy traits, psylink)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void TestFlaws()
        {
            Pawn m = Godhead.Messiah; if (m == null) return;
            foreach (var tr in m.story.traits.allTraits.ToList()) if (GodTraits.Get(tr).v != GodTraits.V.Locked) m.story.traits.RemoveTrait(tr);
            foreach (var (n, d) in new[] { ("Abrasive", 0), ("Wimp", 0), ("PsychicSensitivity", 1), ("Industriousness", -2), ("Kind", 0) })
            {
                var def = DefDatabase<TraitDef>.GetNamedSilentFail(n);
                if (def != null && !m.story.traits.HasTrait(def) && !m.story.traits.allTraits.Any(x => x.def.ConflictsWith(def))) m.story.traits.GainTrait(new Trait(def, d, true));
            }
            if (ModsConfig.RoyaltyActive && m.GetPsylinkLevel() < 1) m.ChangePsylinkLevel(1, false);
            Log.Message("[Messiah] TESTFLAWS\n" + GodTraits.Report(m));
        }

        [DebugAction("Messiah Godhead", "Psy test: spend 10% psyfocus", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void PsyTest()
        {
            Pawn m = Godhead.Messiah; if (m?.psychicEntropy == null) return;
            float d0 = Godhead.Combined(), f0 = m.psychicEntropy.CurrentPsyfocus;
            m.psychicEntropy.OffsetPsyfocusDirectly(-0.1f);
            Log.Message("[Messiah] PSYTEST devotion " + d0 + " -> " + Godhead.Combined() + " | psyfocus " + f0 + " -> " + m.psychicEntropy.CurrentPsyfocus + " | sens " + m.GetStatValue(StatDefOf.PsychicSensitivity) + " | psylink " + m.GetPsylinkLevel() + " | psycasts " + (m.abilities?.abilities.Count(a => a.def.IsPsycast) ?? 0) + " | mood x" + (GodPassives.Is(GodType.Machine) ? GodPassives.MachineFeeling : 1f));
            if (m.abilities != null)
            {
                var sb = new System.Text.StringBuilder("[Messiah] PSYCASTS at devotion " + Godhead.Combined());
                foreach (var a in m.abilities.abilities.Where(a => a.def.IsPsycast)) sb.Append(" | " + a.def.defName + " cost " + GodPsy.Cost(a.def).ToString("0") + " can=" + a.CanCast.Accepted);
                float all = Godhead.Combined();
                if (GodPsy.Fuels(m) && all > 3f)
                {
                    Godhead.Spend(all - 3f); GodPsy.Dirty();
                    sb.Append("\n[Messiah] PSYCASTS at devotion " + Godhead.Combined() + " psyfocus " + m.psychicEntropy.CurrentPsyfocus);
                    foreach (var a in m.abilities.abilities.Where(a => a.def.IsPsycast)) sb.Append(" | " + a.def.defName + " can=" + a.CanCast.Accepted);
                }
                Log.Message(sb.ToString());
            }
        }

        [DebugAction("Messiah Godhead", "Make a human woman the Messiah", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void WomanMessiah()
        {
            Map map = Find.CurrentMap;
            Pawn p = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(x => x.def == ThingDefOf.Human && x.gender == Gender.Female && AgeGate.Adult(x));
            if (p == null)
            {
                p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, fixedGender: Gender.Female, fixedBiologicalAge: 25f, fixedChronologicalAge: 25f, forceGenerateNewPawn: true));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(map.Center, map, 6), map);
            }
            var gene = DefDatabase<GeneDef>.GetNamedSilentFail("VM_Messiah");
            if (gene != null && p.genes != null && !p.genes.HasActiveGene(gene)) p.genes.AddGene(gene, true);
            Succession.SetPrimary(p);
            p.apparel?.DestroyAll();
            CameraJumper.TryJump(p);
            Find.CameraDriver.SetRootSize(11f);
            Find.Selector.ClearSelection(); Find.Selector.Select(p);
            Log.Message("[Messiah] WOMANMESSIAH " + p.LabelShort + " body " + p.story.bodyType.defName);
        }

        [DebugAction("Messiah Godhead", "Breast marks: switch draw mode", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void BreastMode()
        {
            PawnRenderNode_GodBreast.mode = (PawnRenderNode_GodBreast.mode + 1) % 3; PawnRenderNode_GodBreast.logs = 0;
            Godhead.Messiah?.Drawer.renderer.SetAllGraphicsDirty();
            Log.Message("[Messiah] BREASTDIAG2 mode now " + PawnRenderNode_GodBreast.mode);
        }

        [DebugAction("Messiah Godhead", "Compat report (CE hooks, machines, nudity)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void CompatReport()
        {
            var sb = new System.Text.StringBuilder("[Messiah] COMPAT\n");
            sb.AppendLine("CE active=" + CE.Active + " hit " + CE.hitCalls + "/" + CE.hitBonus + " dodge " + CE.dodgeCalls + "/" + CE.dodgeBonus + " bullets " + CE.bulletCalls + "/" + CE.bulletDodged + " aim " + CE.aimCalls + "/" + CE.aimBonus + " (calls/with bonus)");
            foreach (var (t, mth) in new[] { ("CombatExtended.Verb_MeleeAttackCE", "GetHitChance"), ("CombatExtended.Verb_MeleeAttackCE", "GetDodgeChance"), ("CombatExtended.BulletCE", "Impact"), ("CombatExtended.Verb_LaunchProjectileCE", "get_AimingAccuracy") })
            {
                var ty = HarmonyLib.AccessTools.TypeByName(t); var mb = ty == null ? null : HarmonyLib.AccessTools.Method(ty, mth);
                var info = mb == null ? null : HarmonyLib.Harmony.GetPatchInfo(mb);
                bool ours = info != null && (info.Postfixes.Any(x => x.PatchMethod.DeclaringType.Namespace == "MessiahGene") || info.Prefixes.Any(x => x.PatchMethod.DeclaringType.Namespace == "MessiahGene"));
                sb.AppendLine("  " + t + "." + mth + " found=" + (mb != null) + " patchedByMessiah=" + ours);
            }
            sb.AppendLine("Machine races by name: " + string.Join(", ", DefDatabase<ThingDef>.AllDefsListForReading.Where(x => x.race != null && !x.race.IsMechanoid && MachineKin.RaceIs(x)).Select(x => x.defName)));
            sb.AppendLine("Mechanoid races: " + DefDatabase<ThingDef>.AllDefsListForReading.Count(x => x.race != null && x.race.IsMechanoid));
            sb.AppendLine("Android genes (VREA_): " + DefDatabase<GeneDef>.AllDefsListForReading.Count(x => x.defName.StartsWith("VREA_")));
            Pawn m = Godhead.Messiah;
            if (m != null)
            {
                var nmm = HarmonyLib.AccessTools.TypeByName("NudityMattersMore.InfoHelper"); var unc = nmm == null ? null : HarmonyLib.AccessTools.Method(nmm, "IsUncaring", new[] { typeof(Pawn) });
                var thoughts = new List<Thought>(); m.needs?.mood?.thoughts?.GetAllMoodThoughts(thoughts);
                sb.AppendLine("Nudity: " + m.LabelShort + " god=" + Godhead.IsGod(m) + " wornApparel=" + (m.apparel?.WornApparelCount ?? -1) + " NMM uncaring=" + (unc == null ? "n/a" : unc.Invoke(null, new object[] { m }).ToString()) + " nudeThoughts=[" + string.Join(",", thoughts.Where(t => t.def.defName.ToLower().Contains("naked") || t.def.defName.ToLower().Contains("nud") || t.def.defName.StartsWith("NMM")).Select(t => t.def.defName + ":" + t.MoodOffset())) + "]");
                sb.AppendLine("Holy war: active=" + HolyWar.Active + " queue=" + GodheadGame.Inst.warQueue.Count + " tracked=" + GodheadGame.Inst.warGoodwill.Count);
            }
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Holy war test: rival loses goodwill", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void WarTest()
        {
            var G = GodheadGame.Inst; int now = Find.TickManager.TicksGame;
            HolyWar.Tick(now);
            var sb = new System.Text.StringBuilder("[Messiah] WARTEST first look: active=" + HolyWar.Active + " queue=" + G.warQueue.Count + " tracked=" + G.warGoodwill.Count + " hostileRivals=" + Find.FactionManager.AllFactionsListForReading.Count(x => HolyWar.Rival(x) && x.HostileTo(Faction.OfPlayer)));
            HolyWar.Tick(now);
            sb.Append(" | second look, nothing changed: active=" + HolyWar.Active + " queue=" + G.warQueue.Count);
            var f = Find.FactionManager.AllFactionsListForReading.Where(x => HolyWar.Rival(x) && !x.def.permanentEnemy).OrderBy(x => x.GoodwillWith(Faction.OfPlayer)).FirstOrDefault();
            if (f != null)
            {
                int g0 = f.GoodwillWith(Faction.OfPlayer);
                f.TryAffectGoodwillWith(Faction.OfPlayer, f.HostileTo(Faction.OfPlayer) ? -5 : -(g0 + 80), false, false);
                HolyWar.Tick(now);
                sb.Append(" | " + f.Name + " " + g0 + " -> " + f.GoodwillWith(Faction.OfPlayer) + " hostile=" + f.HostileTo(Faction.OfPlayer) + " active=" + HolyWar.Active);
            }
            else sb.Append(" | no non-permanent rival faction to test");
            if (HolyWar.Active && f != null)
            {
                HolyWar.AddScore(500f, "test");
                sb.Append(" | after forced win: active=" + HolyWar.Active + " goodwill=" + f.GoodwillWith(Faction.OfPlayer) + " truce=" + HolyWar.Truce(f) + " yearsLeft=" + ((G.truceUntil.TryGetValue(f.loadID, out int u) ? u - now : 0) / (float)GenDate.TicksPerYear).ToString("0.0") + " canFightAgainNow=" + !HolyWar.Fought(f));
                int keep = G.truceUntil[f.loadID]; G.truceUntil[f.loadID] = now - 1;
                sb.Append(" | once the truce is over: canFightAgain=" + !HolyWar.Fought(f));
                G.truceUntil[f.loadID] = keep;
            }
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Spawn Forge and Cradle", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void SpawnForge()
        {
            Pawn m = Godhead.Messiah; if (m == null) return; Map map = m.Map; int dx = 3;
            foreach (var n in new[] { "VM_ArchotechForge", "VM_RepairCradle" })
            {
                var d = DefDatabase<ThingDef>.GetNamedSilentFail(n); if (d == null) { Log.Message("[Messiah] FORGE missing def " + n); continue; }
                try
                {
                    IntVec3 c = m.Position + new IntVec3(dx, 0, 3); dx += 5;
                    foreach (var cell in GenAdj.OccupiedRect(c, Rot4.North, d.size)) foreach (var t in cell.GetThingList(map).ToList()) if (!(t is Pawn)) t.Destroy();
                    var th = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null); th.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(th, c, map, Rot4.North);
                    Log.Message("[Messiah] FORGE spawned " + n + " size " + d.size + " graphic=" + (th.Graphic?.path ?? "null") + " tex=" + (th.Graphic?.MatSingle?.mainTexture != null));
                }
                catch (Exception e) { Log.Message("[Messiah] FORGE failed " + n + ": " + e.Message); }
            }
        }

        [DebugAction("Messiah Godhead", "Combat test: 4 raiders", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void CombatTest()
        {
            Pawn m = Godhead.Messiah; if (m == null) return; Map map = m.Map;
            var fac = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => x.def.defName == "Pirate") ?? Find.FactionManager.RandomEnemyFaction();
            var kinds = DefDatabase<PawnKindDef>.AllDefsListForReading.Where(k => k.defaultFactionDef == fac.def && k.RaceProps.Humanlike && k.combatPower < 120).ToList();
            int made = 0;
            for (int i = 0; i < 4 && kinds.Count > 0; i++)
            {
                try { var p = PawnGenerator.GeneratePawn(kinds.RandomElement(), fac); GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(m.Position + new IntVec3(i < 2 ? 2 : 14, 0, 0), map, 2), map); made++; } catch (Exception e) { Log.Message("[Messiah] COMBATTEST spawn failed: " + e.Message); }
            }
            foreach (var c in map.mapPawns.FreeColonistsSpawned) { if (c.drafter != null) c.drafter.Drafted = true; }
            Log.Message("[Messiah] COMBATTEST spawned " + made + " " + fac.Name + " raiders; colonists drafted " + map.mapPawns.FreeColonistsSpawned.Count);
        }

        [DebugAction("Messiah Godhead", "Holy war test: crusade from each modded faith", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void CrusadeTest()
        {
            var G = GodheadGame.Inst; Map map = Find.CurrentMap; var sb = new System.Text.StringBuilder("[Messiah] CRUSADETEST\n");
            string Mod(Def x) => x?.modContentPack == null ? "?" : (x.modContentPack.IsOfficialMod ? "vanilla" : x.modContentPack.Name);
            var rivals = Find.FactionManager.AllFactionsListForReading.Where(x => HolyWar.Rival(x)).ToList();
            sb.AppendLine("rival faiths: " + rivals.Count + " | from mods: " + string.Join(", ", rivals.Where(x => !x.def.modContentPack.IsOfficialMod).Select(x => x.def.defName + " (" + Mod(x.def) + ")").Distinct()));
            sb.AppendLine("war name: " + HolyWar.WarName + " | machine factions: " + string.Join(", ", Find.FactionManager.AllFactionsListForReading.Where(x => HolyWar.IsMachineFaction(x)).Select(x => x.def.defName + " (" + Mod(x.def) + (x.HostileTo(Faction.OfPlayer) ? ", hostile)" : ")"))));
            sb.AppendLine("memes in play from mods: " + string.Join(", ", Find.IdeoManager.IdeosListForReading.SelectMany(i => i.memes).Distinct().Where(m => !m.modContentPack.IsOfficialMod).Select(m => m.defName).Take(40)));
            var picks = rivals.Where(x => !x.def.modContentPack.IsOfficialMod && !x.def.hidden).GroupBy(x => x.def).Select(g => g.First()).OrderByDescending(x => x.def.defName.StartsWith("DankPyon") || x.def.defName.Contains("Medieval")).Take(5).ToList();
            if (picks.Count == 0) picks = rivals.Where(x => x.HostileTo(Faction.OfPlayer)).Take(1).ToList();
            foreach (var f in picks)
            {
                try
                {
                    if (!f.HostileTo(Faction.OfPlayer)) f.TryAffectGoodwillWith(Faction.OfPlayer, -200, false, false);
                    G.war = null; G.warIdeos.Remove(f.ideos.PrimaryIdeo.id);
                    HolyWar.Begin(f, true);
                    HolyWar.Crusade(map);
                    var ch = G.war?.champion;
                    sb.AppendLine("  " + f.Name + " [" + f.def.defName + ", " + Mod(f.def) + ", tech " + f.def.techLevel + "] raiders on map " + map.mapPawns.SpawnedPawnsInFaction(f).Count + " | champion " + (ch == null ? "NONE" : ch.LabelShort + " kind " + ch.kindDef.defName
                        + " | weapon " + (ch.equipment?.Primary == null ? "none" : ch.equipment.Primary.def.defName + " (" + Mod(ch.equipment.Primary.def) + ") " + CE.WeaponState(ch.equipment.Primary))
                        + " | wears " + string.Join(", ", ch.apparel.WornApparel.Select(a => a.def.defName + " (" + Mod(a.def) + ")")))
                        + " | spare ammo " + (ch == null ? 0 : ch.inventory.innerContainer.Where(t => t.def.defName.StartsWith("Ammo")).Sum(t => t.stackCount))
                        + " | guard " + (G.war?.guard.Count ?? 0) + " | machine strike: " + HolyWar.lastMachineStrike);
                    HolyWar.lastMachineStrike = "none";
                    foreach (var mf in Find.FactionManager.AllFactionsListForReading.Where(x => HolyWar.IsMachineFaction(x))) foreach (var r in map.mapPawns.SpawnedPawnsInFaction(mf).ToList()) r.Destroy();
                    foreach (var r in map.mapPawns.SpawnedPawnsInFaction(f).ToList()) r.Destroy();
                }
                catch (Exception e) { sb.AppendLine("  " + f.Name + " FAILED: " + e); }
            }
            G.war = null;
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Lost chalice 15 day test", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void ChaliceLossTest()
        {
            var sb = new System.Text.StringBuilder("[Messiah] CHALICETEST");
            string step = "start";
            try
            {
                step = "state"; var c = DevotionGame.Inst.chalice; Pawn m = Godhead.Messiah; int now = Find.TickManager.TicksGame - Find.TickManager.TicksGame % 250;
                sb.Append(" god=" + Godhead.IsGod(m) + " known=" + ChaliceUtil.Known);
                int stage0 = c.stage; bool ever0 = c.everOwned; var held0 = c.held; var holder0 = c.holder;
                step = "machine"; int partsBefore = m.health.hediffSet.hediffs.Count(h => (h.def.addedPartProps != null && h.def.addedPartProps.betterThanNatural) || h.def.defName.Contains("Implant") || h.def.defName.StartsWith("Bionic") || h.def.defName.StartsWith("Archotech"));
                sb.Append(" machineParts=" + partsBefore);
                step = "make"; c.everOwned = true; c.stage = ChaliceState.Held; if (c.held == null) c.held = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("VM_Chalice"));
                c.holder = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => HolyWar.Rival(x));
                var keep = Find.LetterStack.LettersListForReading.ToList();
                c.settlement = Find.WorldObjects.Settlements.Where(s => s.Faction == c.holder).OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(s.Tile, m.Tile)).FirstOrDefault();
                sb.Append(" holderSettlementTiles=" + (c.settlement == null ? -1 : (int)Find.WorldGrid.ApproxDistanceInTiles(c.settlement.Tile, m.Tile)) + " oneWayTravelDays=" + (c.settlement == null ? -1f : RimWorld.Planet.CaravanArrivalTimeEstimator.EstimatedTicksToArrive(m.MapHeld.Tile, c.settlement.Tile, null) / 60000f).ToString("0.0") + " deadlineDays=" + ChaliceUtil.DeadlineDays(c));
                step = "day0"; ChaliceUtil.LostCheck(c, now);
                step = "report0"; sb.Append(" | taken: lost=" + ChaliceUtil.Lost + " daysLeft=" + ChaliceUtil.LostDaysLeft);
                int dl = c.lostDeadline - now;
                step = "early"; ChaliceUtil.LostCheck(c, now + dl - 6 * 60000);
                sb.Append(" | 6 days before: warned=" + c.lostWarned + " stillGod=" + Godhead.IsGod(m));
                ChaliceUtil.LostCheck(c, now + dl - 4 * 60000);
                sb.Append(" | 4 days before: warned=" + c.lostWarned);
                int abil = m.abilities.abilities.Count(a => a.def.defName.StartsWith("VM_Ab_"));
                step = "deadline"; ChaliceUtil.LostCheck(c, now + dl);
                sb.Append(" | deadline: stillGod=" + Godhead.IsGod(m) + " godAbilities " + abil + " -> " + m.abilities.abilities.Count(a => a.def.defName.StartsWith("VM_Ab_")) + " godHediffs=" + m.health.hediffSet.hediffs.Count(h => h.def.defName.StartsWith("VM_God_")) + " usurper=" + (c.usurper?.Name ?? "none") + " leftNames=" + string.Join("/", m.health.hediffSet.hediffs.Where(h => (h.def.addedPartProps != null && h.def.addedPartProps.betterThanNatural) || h.def.defName.Contains("Implant") || h.def.defName.StartsWith("Bionic") || h.def.defName.StartsWith("Archotech")).Select(h => h.def.defName)) + " machinePartsLeft=" + m.health.hediffSet.hediffs.Count(h => (h.def.addedPartProps != null && h.def.addedPartProps.betterThanNatural) || h.def.defName.Contains("Implant") || h.def.defName.StartsWith("Bionic") || h.def.defName.StartsWith("Archotech")) + " missingParts=" + m.health.hediffSet.GetMissingPartsCommonAncestors().Count() + " machineMind=" + m.story.traits.allTraits.Any(t => t.def.defName == "VM_MachineMind"));
                step = "retry"; int tries = 0; int t0 = now + dl;
                for (int k = 1; k <= 8 && c.usurper == null; k++) { ChaliceUtil.LostCheck(c, t0 + k * ChaliceUtil.UsurpEveryDays * 60000); tries++; }
                sb.Append(" | thieves retried " + tries + " times at 15-day steps, risen=" + (c.usurper != null));
                step = "usurp"; int wins = 0;
                for (int i = 0; i < 1000; i++) { c.usurper = null; if (ChaliceUtil.UsurperAttempt(c)) wins++; }
                sb.Append(" | usurper roll: " + wins + " of 1000 drank and rose (chance " + ChaliceUtil.UsurpChance + ")");
                foreach (var l in Find.LetterStack.LettersListForReading.ToList()) if (!keep.Contains(l)) Find.LetterStack.RemoveLetter(l);
                c.usurper = null; c.holder = holder0; c.stage = stage0; c.everOwned = ever0; c.held = held0; c.lostSince = -1;
            }
            catch (Exception ex) { sb.Append(" | FAILED at " + step + ": " + ex); }
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Raid aims test: war, chalice, crusade", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void AimsSetup()
        {
            Pawn m = Godhead.Messiah; if (m == null) return; var G = GodheadGame.Inst; Map map = m.Map;
            var c = DevotionGame.Inst.chalice;
            if (c.thing == null || c.thing.Destroyed) { Find.Selector.ClearSelection(); Find.Selector.Select(m); ChaliceUtil.CheatGiveChalice(); }
            var f = Find.FactionManager.AllFactionsListForReading.Where(x => HolyWar.Rival(x) && x.HostileTo(Faction.OfPlayer) && x.def.techLevel >= TechLevel.Industrial).FirstOrDefault() ?? Find.FactionManager.AllFactionsListForReading.First(x => HolyWar.Rival(x) && x.HostileTo(Faction.OfPlayer));
            G.war = null; G.warIdeos.Remove(f.ideos.PrimaryIdeo.id);
            HolyWar.Begin(f, true); HolyWar.Crusade(map);
            // a second, larger wave of ordinary raiders from the same faith, so the rank and file can be watched too
            IncidentDefOf.RaidEnemy.Worker.TryExecute(new IncidentParms { target = map, faction = f, points = 1500f, forced = true, raidStrategy = RaidStrategyDefOf.ImmediateAttack });
            Log.Message("[Messiah] AIMS setup: war with " + f.Name + " champion=" + (G.war?.champion?.LabelShort ?? "none") + " guard=" + (G.war?.guard.Count ?? 0) + " raiders=" + map.mapPawns.SpawnedPawnsInFaction(f).Count + " chaliceOnMap=" + (c.thing != null && c.thing.Spawned));
        }

        [DebugAction("Messiah Godhead", "Raid aims report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void AimsReport()
        {
            var G = GodheadGame.Inst; var w = G.war; Pawn m = Godhead.Messiah; var c = DevotionGame.Inst.chalice;
            var sb = new System.Text.StringBuilder("[Messiah] AIMS report: messiah " + (m == null ? "none" : (m.Dead ? "dead" : m.Downed ? "downed" : "up")) + " | chalice stage " + c.stage + " onMap=" + (c.thing != null && c.thing.Spawned) + " holder=" + (c.holder?.Name ?? "-") + " lostDaysLeft=" + ChaliceUtil.LostDaysLeft + " | last orders: " + HolyWar.lastSteer);
            if (w != null)
            {
                var elite = new List<Pawn>(); if (w.champion != null) elite.Add(w.champion); elite.AddRange(w.guard);
                foreach (var p in elite) sb.Append("\n  " + (p == w.champion ? "champion " : "guard ") + p.LabelShort + (p.Dead ? " dead" : p.Downed ? " downed" : !p.Spawned ? " gone" : " job " + p.CurJobDef?.defName + " -> " + (p.CurJob?.targetA.Thing?.LabelShort ?? p.CurJob?.targetA.ToString())) + " weapon " + (p.equipment?.Primary?.def.defName ?? "none"));
                Map map = m?.MapHeld ?? Find.CurrentMap;
                sb.Append("\n  kidnap jobs: " + string.Join(", ", map.mapPawns.SpawnedPawnsInFaction(w.enemy).Where(r => r.CurJobDef == JobDefOf.Kidnap).Select(r => r.LabelShort + " -> " + r.CurJob.targetA.Thing?.LabelShort)));
            }
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Raid aims: down the Messiah and two Aspara", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void AimsDown()
        {
            Pawn m = Godhead.Messiah; if (m == null) return;
            HealthUtility.DamageUntilDowned(m, false);
            foreach (var a in m.Map.mapPawns.FreeColonistsSpawned.Where(x => x.def.defName == "Aspara" && !x.Downed && AgeGate.Adult(x)).Take(2).ToList()) HealthUtility.DamageUntilDowned(a, false);
            Log.Message("[Messiah] AIMS downed: messiah downed=" + m.Downed + " aspara downed=" + m.Map.mapPawns.FreeColonistsSpawned.Count(x => x.def.defName == "Aspara" && x.Downed));
        }

        static int balStart = -1; static float balDev;
        [DebugAction("Messiah Godhead", "Balance: start devotion clock", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void BalStart() { foreach (var f in Godhead.Followers()) f.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel = 30f; balStart = Find.TickManager.TicksGame; balDev = Godhead.Combined(); Log.Message("[Messiah] BALCLOCK start devotion " + balDev + " followers " + Godhead.Followers().Count()); }

        [DebugAction("Messiah Godhead", "Balance: full report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void BalReport()
        {
            var sb = new System.Text.StringBuilder("[Messiah] BALANCE\n");
            int f = Godhead.Followers().Count(); float now = Godhead.Combined();
            float days = balStart < 0 ? 0f : (Find.TickManager.TicksGame - balStart) / 60000f;
            float perDay = days > 0.05f ? (now - balDev) / days : -1f;
            sb.AppendLine("followers " + f + " devotion now " + now.ToString("0") + " | measured over " + days.ToString("0.00") + " days: " + (perDay < 0 ? "n/a" : perDay.ToString("0.0") + "/day (" + (f > 0 ? perDay / f : 0f).ToString("0.00") + " per follower)"));
            sb.AppendLine("Grace now " + Godhead.Grace.ToString("0") + "/" + Godhead.Cap + " refill " + Godhead.RefillPerDay.ToString("0") + "/day | faith " + GodheadGame.Inst.faith.ToString("0") + "\nability | cost | cooldown days | Grace/day if used on cooldown");
            float spamAll = 0f;
            foreach (var ab in DefDatabase<AbilityDef>.AllDefsListForReading.Where(x => x.defName.StartsWith("VM_Ab_")).OrderBy(x => x.defName))
            {
                var cc = ab.comps?.FirstOrDefault(x => x.GetType().Name.Contains("GodDevotionCost"));
                float cost = cc == null ? 0f : (float)(HarmonyLib.AccessTools.Field(cc.GetType(), "cost")?.GetValue(cc) ?? 0f);
                float cd = ab.cooldownTicksRange.TrueMax / 60000f;
                float rate = cd > 0 ? cost / cd : 0f; spamAll += rate;
                sb.AppendLine(ab.defName.Substring(6) + " | " + cost + " | " + cd.ToString("0.0") + " | " + rate.ToString("0.0"));
            }
            sb.AppendLine("psycast floor " + GodPsy.MinCost + " | psycasts: " + string.Join(", ", DefDatabase<AbilityDef>.AllDefsListForReading.Where(x => x.IsPsycast && x.level <= 6 && x.modContentPack != null && x.modContentPack.IsOfficialMod).OrderBy(x => x.level).Select(x => x.defName + " " + GodPsy.Cost(x).ToString("0"))));
            sb.AppendLine("stage thresholds " + string.Join(",", Godhead.Thresholds));
            var map = Find.CurrentMap; float pts = map == null ? 0 : StorytellerUtility.DefaultThreatPointsNow(map);
            sb.AppendLine("raid points now " + pts.ToString("0") + " | crusade " + (pts * 1.2f).ToString("0") + " | false-god crusade " + (pts * 1.8f).ToString("0") + " | machine strike " + Mathf.Max(pts * 0.6f, 200f).ToString("0"));
            Pawn m = Godhead.Messiah;
            if (m != null)
            {
                float gv = HolyWar_MessiahGear(m);
                sb.AppendLine("messiah gear value " + gv.ToString("0") + " -> champion budget " + Mathf.Max(1000f, gv).ToString("0") + ", guard budget " + (Mathf.Max(1000f, gv) * 0.6f).ToString("0"));
            }
            sb.AppendLine("chalice: usurp chance " + ChaliceUtil.UsurpChance + " every " + ChaliceUtil.UsurpEveryDays + " days -> chance a false god rises within 60 days " + (1f - Mathf.Pow(1f - ChaliceUtil.UsurpChance, 4)).ToString("0.00") + ", within a year " + (1f - Mathf.Pow(1f - ChaliceUtil.UsurpChance, 24)).ToString("0.00"));
            sb.AppendLine("holy war: defeated goodwill " + HolyWar.DefeatedGoodwill + ", truce " + HolyWar.DefeatedTruceYears + " years");
            Log.Message(sb.ToString());
        }
        static float HolyWar_MessiahGear(Pawn m) { var mi = HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("MessiahGene.ChampionGear"), "MessiahGearValue"); return mi == null ? -1f : (float)mi.Invoke(null, new object[] { m }); }

        [DebugAction("Messiah Godhead", "Grace and Faith test", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void GraceTest()
        {
            var G = GodheadGame.Inst; var sb = new System.Text.StringBuilder("[Messiah] GRACETEST " + Godhead.PowerName);
            int keep = G.stage;
            sb.Append(" | per stage cap/refill:");
            for (int s = 1; s <= 10; s++) { G.stage = s; sb.Append(" " + s + "=" + Godhead.Cap + "/" + Godhead.RefillPerDay.ToString("0")); }
            G.stage = keep;
            Godhead.FillGrace(); float g0 = Godhead.Grace;
            bool spent = Godhead.SpendGrace(60f); float g1 = Godhead.Grace;
            bool tooMuch = Godhead.SpendGrace(99999f);
            sb.Append(" | full " + g0 + ", spend 60 ok=" + spent + " -> " + g1 + ", overspend refused=" + !tooMuch);
            float before = Godhead.Grace; for (int h = 0; h < 24; h++) Godhead.GraceHour(); sb.Append(" | one day refill " + before.ToString("0") + " -> " + Godhead.Grace.ToString("0"));
            // spending powers never lowers the stage
            float faith0 = G.faith; int st0 = G.stage;
            foreach (var f in Godhead.Followers()) f.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel = 20f;
            int now = Find.TickManager.TicksGame;
            Godhead.FaithHour(now);
            sb.Append(" | devotion dropped to " + Godhead.Combined().ToString("0") + ": faith " + G.faith.ToString("0") + " stageFromFaith " + Godhead.StageFor(G.faith));
            Godhead.FaithHour(now + 14 * 60000); sb.Append(" | after 14 days below: faith " + G.faith.ToString("0"));
            Godhead.FaithHour(now + 15 * 60000); sb.Append(" | after 15 days: faith " + G.faith.ToString("0") + " stageFromFaith " + Godhead.StageFor(G.faith));
            foreach (var f in Godhead.Followers()) f.needs.TryGetNeed(DDefOf.VM_Devotion).CurLevel = 100f;
            G.faith = faith0; G.belowSince = -1; G.stage = st0; Godhead.FillGrace();
            // ability prices at stage 1 and 10
            var cheap = DefDatabase<AbilityDef>.GetNamedSilentFail("VM_Ab_Smite") ?? DefDatabase<AbilityDef>.GetNamedSilentFail("VM_Ab_Overload");
            Pawn m = Godhead.Messiah; var ab = m?.abilities?.abilities.FirstOrDefault(a => a.def.defName.StartsWith("VM_Ab_") && a.def.comps.Any(c => c is CompProperties_GodDevotionCost cc && cc.cost <= 12f));
            if (ab != null) { var comp = ab.comps.OfType<CompAbility_GodDevotionCost>().First(); G.stage = 1; float c1 = comp.Cost; G.stage = 10; float c10 = comp.Cost; G.stage = st0; sb.Append(" | " + ab.def.defName + " cost stage1 " + c1 + " stage10 " + c10); }
            Log.Message(sb.ToString());
        }

        [DebugAction("Messiah Godhead", "Set stage...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> SetStage()
        {
            var list = new List<DebugActionNode>();
            for (int s = 1; s <= 10; s++)
            {
                int st = s;
                list.Add(new DebugActionNode("Stage " + st, DebugActionType.Action, () =>
                {
                    var G = GodheadGame.Inst; if (!Ready() || G.god == GodType.None || Godhead.Messiah == null) return;
                    G.stage = st; G.faith = Mathf.Max(G.faith, Godhead.Thresholds[st - 1]); Godhead.ApplyStage(Godhead.Messiah);
                }));
            }
            return list;
        }

        [DebugAction("Messiah Godhead", "Reset ability cooldowns", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void ResetCooldowns()
        {
            var m = Godhead.Messiah; if (m?.abilities == null) return;
            foreach (var a in m.abilities.abilities) a.ResetCooldown();
        }

        [DebugAction("Messiah Godhead", "Holy War: start against...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static List<DebugActionNode> StartWar()
        {
            var list = new List<DebugActionNode>();
            foreach (var f in Find.FactionManager.AllFactionsListForReading.Where(f => HolyWar.Rival(f)))
                list.Add(new DebugActionNode(f.Name, DebugActionType.Action, () => { if (Ready() && !HolyWar.Active) HolyWar.Begin(f, true); }));
            return list;
        }

        [DebugAction("Messiah Godhead", "Holy War: crusade now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void CrusadeNow() { if (HolyWar.Active) HolyWar.War.nextCrusade = Find.TickManager.TicksGame; }

        [DebugAction("Messiah Godhead", "Holy War: score +50", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void ScoreUp() { HolyWar.AddScore(50f, "debug"); }

        [DebugAction("Messiah Godhead", "Holy War: score -50", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void ScoreDown() { HolyWar.AddScore(-50f, "debug"); }


        [DebugAction("Messiah Godhead", "Test setup: Messiah + 12 Aspara", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void TestSetup()
        {
            if (!Ready()) return;
            Map map = Find.CurrentMap;
            Pawn m = Godhead.Messiah;
            if (m == null)
            {
                m = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.gender == Gender.Male && AgeGate.Adult(p) && p.def.defName != "Aspara")
                    ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => AgeGate.Adult(p));
                if (m == null) { Log.Warning("[Messiah] test setup: no adult colonist"); return; }
                if (!MessiahUtil.IsMessiah(m)) m.genes.AddGene(MDefOf.VM_Messiah, true);
                Succession.SetPrimary(m);
            }
            if (!AgeGate.Adult(m)) { m.ageTracker.AgeBiologicalTicks = 25L * 3600000L; m.Drawer?.renderer?.SetAllGraphicsDirty(); }   // the test Messiah must be an adult
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Aspara_Colonist");
            if (kind == null) { Log.Warning("[Messiah] test setup: Aspara_Colonist missing"); return; }
            int have = Godhead.AsparaCount();
            for (int i = have; i < 12; i++)
            {
                var req = new PawnGenerationRequest(kind, Faction.OfPlayer, forceGenerateNewPawn: true, fixedBiologicalAge: 22f + i, fixedChronologicalAge: 22f + i, fixedGender: Gender.Female);
                Pawn a = PawnGenerator.GeneratePawn(req);
                GenSpawn.Spawn(a, CellFinder.RandomClosewalkCellNear(m.Position, map, 8), map);
                if (m.Ideo != null) a.ideo?.SetIdeo(m.Ideo);
            }
            FillDevotion(); OpenPath(); Milestones();
            Log.Message("[Messiah] test setup done: Messiah " + m.LabelShort + ", Zealots " + Godhead.ZealotCount() + ", Aspara " + Godhead.AsparaCount() + ", followers " + Godhead.Followers().Count() + ", devotion " + (int)Godhead.Combined());
        }

        [DebugAction("Messiah Godhead", "Self-test: all godheads + abilities", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void SelfTest()
        {
            if (!Ready()) return;
            if (Godhead.Messiah == null) TestSetup();
            Pawn m = Godhead.Messiah; if (m == null) return;
            Map map = m.Map;
            int ok = 0, fail = 0; var sb = new System.Text.StringBuilder();
            // a few hostiles to aim at
            var enemyFac = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.Hidden && !f.IsPlayer && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && f.def.basicMemberKind != null);
            var foes = new List<Pawn>();
            if (enemyFac != null)
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        var e = PawnGenerator.GeneratePawn(new PawnGenerationRequest(enemyFac.def.basicMemberKind, enemyFac, forceGenerateNewPawn: true));
                        GenSpawn.Spawn(e, CellFinder.RandomClosewalkCellNear(m.Position, map, 6), map); foes.Add(e);
                    }
                    catch (Exception ex) { sb.AppendLine("spawn foe: " + ex.Message); }
                }
            foreach (GodType t in new[] { GodType.Compassion, GodType.Guardian, GodType.Awakened, GodType.Tantric, GodType.Machine })
            {
                try
                {
                    var G = GodheadGame.Inst; G.pathOpen = true; G.god = GodType.None; G.grantedUpTo = 0;
                    m.abilities.abilities.RemoveAll(a => a.def.defName.StartsWith("VM_Ab_"));
                    Godhead.Ascend(m, t);
                    for (int st = 1; st <= 10; st++) { G.stage = st; Godhead.ApplyStage(m); }
                    sb.AppendLine(t + ": ascend + stages 1-10 OK, abilities " + m.abilities.abilities.Count(a => a.def.defName.StartsWith("VM_Ab_")));
                    ok++;
                }
                catch (Exception ex) { fail++; sb.AppendLine(t + " ascend/stage FAIL: " + ex); continue; }
                foreach (var ab in m.abilities.abilities.Where(a => a.def.defName.StartsWith("VM_Ab_")).ToList())
                {
                    var comp = ab.CompOfType<CompAbility_GodEffect>(); if (comp == null) continue;
                    FillDevotion(); ab.ResetCooldown();
                    var cands = new List<LocalTargetInfo>();
                    cands.AddRange(foes.Where(f => f.Spawned && !f.Dead).Select(f => (LocalTargetInfo)f));
                    if (!new[] { "Smite", "Terror", "Wrath", "Kneel", "Charm" }.Contains(comp.Props.effect)) cands.Insert(0, m);
                    cands.AddRange(map.mapPawns.FreeColonistsSpawned.Where(p => p != m).Select(p => (LocalTargetInfo)p));
                    cands.AddRange(map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).Select(c => (LocalTargetInfo)c));
                    cands.Add(m.Position);
                    LocalTargetInfo tgt = LocalTargetInfo.Invalid;
                    foreach (var c in cands) { bool v = false; try { v = comp.Valid(c, false); } catch { } if (v) { tgt = c; break; } }
                    if (!tgt.IsValid) { sb.AppendLine("  " + ab.def.defName + ": no valid target here (skipped)"); continue; }
                    try { comp.Apply(tgt, tgt); ok++; sb.AppendLine("  " + ab.def.defName + " -> " + ((tgt.HasThing ? tgt.Thing.ThingID : tgt.Cell.ToString())) + " OK"); }
                    catch (Exception ex) { fail++; sb.AppendLine("  " + ab.def.defName + " FAIL: " + ex); }
                }
            }
            // Compassionate One systems
            try
            {
                var G0 = GodheadGame.Inst; G0.god = GodType.None; G0.grantedUpTo = 0; G0.pathOpen = true;
                m.abilities.abilities.RemoveAll(a => a.def.defName.StartsWith("VM_Ab_"));
                Godhead.Ascend(m, GodType.Compassion);
                for (int st = 1; st <= 10; st++) { G0.stage = st; Godhead.ApplyStage(m); }
                var A = ArchoGame.Inst; A.mercy = 0; A.phoenixReadyTick = -1;
                var buddy = map.mapPawns.FreeColonistsSpawned.First(p => p != m && p.ageTracker.Adult);
                buddy.Position = m.Position; buddy.Notify_Teleported();
                CompassionGod.Tick(Find.TickManager.TicksGame);
                bool grace = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_SaintsGrace");
                sb.AppendLine("Saint's Grace on nearby colonist: " + (grace ? "OK" : "MISSING")); if (grace) ok++; else fail++;
                var finger = buddy.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == "Finger" && !buddy.health.hediffSet.PartIsMissing(p));
                if (finger != null) buddy.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, buddy, finger), finger);
                int missingBefore = buddy.health.hediffSet.GetMissingPartsCommonAncestors().Count;
                string mended = CompassionGod.Mend(buddy, 10);
                bool regrown = mended != null && (mended.StartsWith("cured") || buddy.health.hediffSet.GetMissingPartsCommonAncestors().Count < missingBefore);
                sb.AppendLine("Mend: " + mended + (regrown ? " OK" : " FAILED")); if (regrown) ok++; else fail++;
                Godhead.Count("beggarsFed", 4); Godhead.Count("prisonersReleased", 4);
                sb.AppendLine("Mercy from deeds: " + A.mercy + (A.mercy >= 24 ? " OK" : " WRONG")); if (A.mercy >= 24) ok++; else fail++;
                buddy.TakeDamage(new DamageInfo(DamageDefOf.Cut, 8f, 0f, -1f, null, buddy.RaceProps.body.corePart));
                float before = buddy.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
                CompassionGod.Wave(m);
                float after = buddy.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
                sb.AppendLine("Mercy Wave injuries " + before.ToString("0.0") + " -> " + after.ToString("0.0") + (after < before ? " OK" : " WRONG")); if (after < before) ok++; else fail++;
                CompassionGod.Stasis(m, buddy);
                bool st2 = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_MercyStasis");
                CompassionGod.Bless(m);
                bool bl = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_HealthBlessing");
                sb.AppendLine("Stasis " + st2 + ", Blessing " + bl + (st2 && bl ? " OK" : " FAILED")); if (st2 && bl) ok++; else fail++;
                buddy.health.RemoveHediff(buddy.health.hediffSet.hediffs.First(h => h.def.defName == "VM_MercyStasis"));
                buddy.Kill(null);
                int raised = CompassionGod.Phoenix(m);
                sb.AppendLine("Phoenix raised " + raised + (raised >= 1 && !buddy.Dead ? " OK" : " FAILED")); if (raised >= 1 && !buddy.Dead) ok++; else fail++;
                // Guardian, Awakened and Tantric systems (same buddy)
                foreach (var t in new[] { GodType.Guardian, GodType.Awakened, GodType.Tantric })
                {
                    G0.god = GodType.None; G0.grantedUpTo = 0;
                    m.abilities.abilities.RemoveAll(a => a.def.defName.StartsWith("VM_Ab_"));
                    Godhead.Ascend(m, t);
                    for (int st = 1; st <= 10; st++) { G0.stage = st; Godhead.ApplyStage(m); }
                    OtherGodsTick.Tick();
                    string body = t == GodType.Guardian ? "VM_BastionBody" : t == GodType.Awakened ? "VM_SeerCore" : "VM_DivineBody";
                    bool hasBody = m.health.hediffSet.hediffs.Any(h => h.def.defName == body && h.Severity >= 10);
                    sb.AppendLine(t + " body " + body + ": " + (hasBody ? "OK" : "MISSING")); if (hasBody) ok++; else fail++;
                }
                // Guardian
                G0.god = GodType.Guardian;
                buddy.Position = m.Position; buddy.Notify_Teleported();
                A.aegis = 0; for (int i = 0; i < 60; i++) GuardianGod.Tick();
                float aegisBefore = A.aegis;
                float hpBefore = buddy.health.summaryHealth.SummaryHealthPercent;
                buddy.TakeDamage(new DamageInfo(DamageDefOf.Cut, 10f, 0f, -1f, null, buddy.RaceProps.body.corePart));
                bool soaked = A.aegis < aegisBefore && buddy.health.summaryHealth.SummaryHealthPercent >= hpBefore;
                sb.AppendLine("Aegis " + aegisBefore.ToString("0") + " -> " + A.aegis.ToString("0") + ", hit soaked " + soaked + (soaked ? " OK" : " FAILED")); if (soaked) ok++; else fail++;
                A.wallReadyTick = -1; int walled = GuardianGod.Wall(m);
                bool wall = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_HeavensWall");
                sb.AppendLine("Heaven's Wall covered " + walled + (wall ? " OK" : " FAILED")); if (wall) ok++; else fail++;
                // Awakened
                G0.god = GodType.Awakened; FillDevotion();
                AwakenedGod.Link(m, buddy);
                bool link = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_MindLink");
                A.nirvanaReadyTick = -1; int frozen = AwakenedGod.Nirvana(m);
                sb.AppendLine("Mind Link " + link + ", Nirvana froze " + frozen + (link && frozen >= 0 ? " OK" : " FAILED")); if (link && frozen >= 0) ok++; else fail++;
                // Tantric
                G0.god = GodType.Tantric;
                if (!G0.loversSeen.Contains(buddy.thingIDNumber)) G0.loversSeen.Add(buddy.thingIDNumber);
                TantricGod.Tick();
                bool bond = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_UnionBond") && m.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_UnionStrength");
                A.blessedLovers.Clear();
                var best = buddy.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).First(); int lvl = best.Level;
                bool blessed = TantricGod.Bless(m, buddy) && (best.Level > lvl || lvl >= 20);
                bool twice = !TantricGod.Bless(m, buddy);
                TantricGod.AfterBliss(m);
                bool ecstasy = buddy.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_Ecstasy");
                sb.AppendLine("Union bond " + bond + ", blessed " + blessed + " (once only " + twice + "), ecstasy " + ecstasy + (bond && blessed && twice && ecstasy ? " OK" : " FAILED")); if (bond && blessed && twice && ecstasy) ok++; else fail++;
                // back to a stage 10 Machine God for the machine checks
                G0.god = GodType.None; G0.grantedUpTo = 0;
                m.abilities.abilities.RemoveAll(a => a.def.defName.StartsWith("VM_Ab_"));
                Godhead.Ascend(m, GodType.Machine);
                for (int st = 1; st <= 10; st++) { G0.stage = st; Godhead.ApplyStage(m); }
            }
            catch (Exception ex) { fail++; sb.AppendLine("Compassion systems FAIL: " + ex); }
            // Machine God systems (runs while he is still a stage 10 Machine God)
            try
            {
                var A = ArchoGame.Inst; A.procs.Clear(); A.uploadReadyTick = -1;
                MachineGod.Tick(Find.TickManager.TicksGame);
                bool frame = m.health.hediffSet.hediffs.Any(h => h.def.defName == "VM_ArchoFrame" && h.Severity >= 10);
                sb.AppendLine("Archotech frame tier 10: " + (frame ? "OK" : "MISSING")); if (frame) ok++; else fail++;
                var brain = m.RaceProps.body.AllParts.First(p => p.def.defName == "Torso");
                float hp = brain.def.GetMaxHealth(m), baseHp = brain.def.hitPoints * m.HealthScale;
                sb.AppendLine("Torso max HP " + hp.ToString("0") + " vs normal " + baseHp.ToString("0") + (hp > baseHp * 1.6f ? " OK" : " WRONG")); if (hp > baseHp * 1.6f) ok++; else fail++;
                foreach (var pr in MachineGod.Procs) MachineGod.Toggle(pr);
                MachineGod.Tick(Find.TickManager.TicksGame);
                sb.AppendLine("Core budget " + MachineGod.Budget(m) + ", running: " + string.Join(", ", A.procs) + " (used " + MachineGod.Used() + ")"); ok++;
                var arm = m.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == "Arm" && !m.health.hediffSet.PartIsMissing(p) && !m.health.hediffSet.HasDirectlyAddedPartFor(p))
                          ?? m.RaceProps.body.AllParts.First(p => p.def.defName == "Leg");
                m.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, m, arm), arm);
                MachineGod.RebuildOne(m);
                bool regrown = !m.health.hediffSet.PartIsMissing(arm);
                sb.AppendLine("Cradle rebuild (matrix) of " + arm.Label + ": " + (regrown ? "OK" : "FAILED")); if (regrown) ok++; else fail++;
                var forge = DefDatabase<ThingDef>.GetNamedSilentFail("VM_ArchotechForge");
                int recipes = forge?.AllRecipes?.Count ?? 0;
                sb.AppendLine("Archotech Forge def " + (forge != null ? "OK" : "MISSING") + ", recipes " + recipes); if (forge != null && recipes == 3) ok++; else fail++;
                // still fosters devotion at stage 10: a gloomy follower near him keeps gaining
                var fol = Godhead.Followers().FirstOrDefault(p => p != m && p.Spawned && p.Map == m.Map);
                if (fol != null)
                {
                    fol.Position = m.Position; fol.Notify_Teleported();
                    if (fol.needs.mood != null) fol.needs.mood.CurLevel = 0.05f;
                    var need = DevotionUtil.NeedOf(fol); need.CurLevel = 50f;
                    for (int i = 0; i < 40; i++) need.NeedInterval();
                    bool fosters = need.CurLevel >= 50f;
                    sb.AppendLine("Stage 10 Machine God fosters devotion in an unhappy follower: 50 -> " + need.CurLevel.ToString("0.0") + (fosters ? " OK" : " FAILED")); if (fosters) ok++; else fail++;
                }
                // Mind Upload: kill him, then restore
                m.Kill(null);
                bool queued = A.resurrectAt > 0 && A.uploaded == m;
                MachineGod.Restore();
                bool back = !m.Dead;
                sb.AppendLine("Mind upload queued " + queued + ", restored " + back + (queued && back ? " OK" : " FAILED")); if (queued && back) ok++; else fail++;
                bool cooldown = A.uploadReadyTick > Find.TickManager.TicksGame;
                sb.AppendLine("Mind upload cooldown set: " + cooldown); if (cooldown) ok++; else fail++;
                // body destroyed: he must be rebuilt from the backup
                A.uploadReadyTick = -1;
                m.Kill(null);
                var c = m.Corpse; if (c != null && !c.Destroyed) c.Destroy();
                bool held = A.uploaded == m && !m.Discarded;
                MachineGod.Restore();
                bool rebuilt = !m.Dead && m.Spawned && GodPassives.Is(GodType.Machine);
                sb.AppendLine("Body destroyed: backup kept " + held + ", rebuilt " + rebuilt + " at " + (m.Spawned ? m.Position.ToString() : "nowhere") + (held && rebuilt ? " OK" : " FAILED")); if (held && rebuilt) ok++; else fail++;
                // Repair cradle: no natural healing, cradle only for him, then put him in it hurt
                bool noHeal = m.GetStatValue(StatDefOf.InjuryHealingFactor) == 0f;
                sb.AppendLine("Machine natural healing factor 0: " + noHeal); if (noHeal) ok++; else fail++;
                var cdef = DefDatabase<ThingDef>.GetNamed("VM_RepairCradle");
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(m.Position, map, 6, c => GenConstruct.CanPlaceBlueprintAt(cdef, c, Rot4.South, map).Accepted);
                var cradle = (Building_Bed)GenSpawn.Spawn(ThingMaker.MakeThing(cdef), cell, map, Rot4.South);
                cradle.SetFaction(Faction.OfPlayer);
                var pw = cradle.TryGetComp<CompPowerTrader>(); if (pw != null) pw.PowerOn = true;   // test only: no grid here
                var other0 = map.mapPawns.FreeColonistsSpawned.First(p => p != m);
                ArchoGame.Inst.procs.Clear();   // no Repair Swarm: only the cradle may heal him here
                var cutDef = DefDatabase<HediffDef>.GetNamed("Cut");
                foreach (var part in m.RaceProps.body.AllParts.Where(p => p.def.defName == "Torso" || p.def.defName == "Stomach").Take(2))
                { var cut = (Hediff_Injury)HediffMaker.MakeHediff(cutDef, m, part); cut.Severity = 6f; m.health.AddHediff(cut, part); cut.Tended(1f, 1f); }
                bool forHim = RestUtility.IsValidBedFor(cradle, m, m, false), forOther = RestUtility.IsValidBedFor(cradle, other0, other0, false);
                sb.AppendLine("Cradle valid for him " + forHim + ", for others " + forOther + (forHim && !forOther ? " OK" : " FAILED")); if (forHim && !forOther) ok++; else fail++;
                var fing = m.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == "Finger" && !m.health.hediffSet.PartIsMissing(p));
                if (fing != null) m.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, m, fing), fing);
                ArchoGame.Inst.cradleBuildTicks = 0;
                cradleMissingStart = m.health.hediffSet.GetMissingPartsCommonAncestors().Count;
                m.jobs.StartJob(JobMaker.MakeJob(JobDefOf.LayDown, cradle), JobCondition.InterruptForced);
                cradleTestPawn = m; cradleTestStart = m.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
                sb.AppendLine("Cradle test started: " + cradleTestStart.ToString("0.0") + " injury. Run time and use 'Cradle test result'.");

            }
            catch (Exception ex) { fail++; sb.AppendLine("Machine systems FAIL: " + ex); }
            // stage follows Faith (peak devotion), not spending
            try
            {
                var G = GodheadGame.Inst; G.faith = Mathf.Max(G.faith, Godhead.Thresholds[Mathf.Clamp(G.stage - 1, 0, 9)]); int before = G.stage;
                Godhead.SpendGrace(Math.Min(60f, Godhead.Grace));
                G.lastStageCheck = Find.TickManager.TicksGame - 5 * 60000 - 1;
                Godhead.HourTick(Find.TickManager.TicksGame);
                bool good = G.stage == Godhead.StageFor(G.faith) && G.stage >= before;
                sb.AppendLine("Stage follows Faith: " + before + " -> " + G.stage + " (faith stage " + Godhead.StageFor(G.faith) + ") " + (good ? "OK" : "WRONG"));
                if (good) ok++; else fail++;
            }
            catch (Exception ex) { fail++; sb.AppendLine("Stage step FAIL: " + ex); }
            // Holy War: victory then defeat
            try
            {
                var rival = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => HolyWar.Rival(f));
                if (rival == null) sb.AppendLine("Holy War: no rival-faith faction (skipped)");
                else
                {
                    if (!HolyWar.Active) HolyWar.Begin(rival, true);
                    sb.AppendLine("Holy War begin vs " + rival.Name + ": " + HolyWar.Active);
                    HolyWar.AddScore(100f, "selftest"); sb.AppendLine("  victory path ended: " + !HolyWar.Active); ok++;
                    var rival2 = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => HolyWar.Rival(f) && f != rival) ?? rival;
                    GodheadGame.Inst.warIdeos.Clear(); GodheadGame.Inst.truceUntil.Clear();
                    HolyWar.Begin(rival2, true);
                    HolyWar.AddScore(-100f, "selftest"); sb.AppendLine("  defeat path ended: " + !HolyWar.Active); ok++;
                }
            }
            catch (Exception ex) { fail++; sb.AppendLine("Holy War FAIL: " + ex); }
            Log.Message("[Messiah] SELF-TEST ok " + ok + " fail " + fail + "\n" + sb);
        }

        [DebugAction("Messiah Godhead", "Balance report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void BalanceReport()
        {
            if (!Ready()) return;
            if (Godhead.Messiah == null) TestSetup();
            Pawn m = Godhead.Messiah; if (m == null) return;
            var G = GodheadGame.Inst; var sb = new System.Text.StringBuilder();
            sb.AppendLine("god stage | survive | melee | ranged | dodge | speed | work | armorS | dmgTaken | partHP | heal | psy | learn");
            StatDef S(string n) => DefDatabase<StatDef>.GetNamedSilentFail(n);
            float V(string n) { var s = S(n); return s == null ? 0f : m.GetStatValue(s); }
            foreach (var t in new[] { GodType.None, GodType.Compassion, GodType.Guardian, GodType.Awakened, GodType.Tantric, GodType.Machine })
                foreach (int stage in new[] { 5, 10 })
                {
                    if (t == GodType.None && stage == 10) continue;
                    foreach (var h in m.health.hediffSet.hediffs.Where(h => h.def.defName.StartsWith("VM_") && h.def.defName != "VM_Godhood").ToList()) m.health.RemoveHediff(h);
                    m.abilities.abilities.RemoveAll(a => a.def.defName.StartsWith("VM_Ab_"));
                    G.god = GodType.None; G.grantedUpTo = 0;
                    if (t != GodType.None)
                    {
                        Godhead.Ascend(m, t);
                        for (int st = 1; st <= stage; st++) { G.stage = st; Godhead.ApplyStage(m); }
                        if (t == GodType.Tantric) { for (int i = 0; i < 4; i++) if (!G.loversSeen.Contains(-2000 - i)) G.loversSeen.Add(-2000 - i); }
                        Godhead.EnsureHediffs(m);
                        CompassionGod.Tick(Find.TickManager.TicksGame);
                        OtherGodsTick.Tick(); MachineGod.Tick(Find.TickManager.TicksGame);
                        if (t == GodType.Tantric) GodKit.Set(m, "VM_UnionStrength", 4);
                        if (t == GodType.Machine) { ArchoGame.Inst.procs.Clear(); ArchoGame.Inst.procs.Add("Combat"); MachineGod.Tick(Find.TickManager.TicksGame); }
                    }
                    float partHP = m.RaceProps.body.corePart.def.GetMaxHealth(m) / (m.RaceProps.body.corePart.def.hitPoints * m.HealthScale);
                    float dmg = V("IncomingDamageFactor"), armor = Mathf.Clamp01(V("ArmorRating_Sharp")), dodge = Mathf.Clamp(V("MeleeDodgeChance"), 0f, 0.95f);
                    float survive = partHP / Mathf.Max(0.05f, dmg) / Mathf.Max(0.15f, 1f - armor * 0.75f) / Mathf.Max(0.2f, 1f - dodge * 0.5f);
                    sb.AppendLine(t + " " + stage + " | " + survive.ToString("0.00") + " | " + V("MeleeDPS").ToString("0.0") + " | " + V("ShootingAccuracyPawn").ToString("0.00") + " | " + V("MeleeDodgeChance").ToString("0.00") + " | " + V("MoveSpeed").ToString("0.0") + " | " + V("WorkSpeedGlobal").ToString("0.00") + " | " + armor.ToString("0.00") + " | " + dmg.ToString("0.00") + " | " + partHP.ToString("0.0") + " | " + V("InjuryHealingFactor").ToString("0.0") + " | " + V("PsychicSensitivity").ToString("0.0") + " | " + V("GlobalLearningFactor").ToString("0.0"));
                }
            Log.Message("[Messiah] BALANCE\n" + sb);
        }


        static Pawn cradleTestPawn; static float cradleTestStart; static int cradleMissingStart;
        [DebugAction("Messiah Godhead", "Cradle test result", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void CradleResult()
        {
            var m = cradleTestPawn; if (m == null) { Log.Message("[Messiah] CRADLE no test running"); return; }
            float now = m.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
            var bed = m.CurrentBed();
            int miss = m.health.hediffSet.GetMissingPartsCommonAncestors().Count;
            Log.Message("[Messiah] CRADLE missing parts " + cradleMissingStart + " -> " + miss + (miss < cradleMissingStart ? " rebuilt OK" : " none rebuilt yet (6 game hours needed)"));
            Log.Message("[Messiah] CRADLE in " + (bed?.def.defName ?? "no bed") + ", injury " + cradleTestStart.ToString("0.0") + " -> " + now.ToString("0.0") + (bed != null && bed.def.defName == "VM_RepairCradle" && now < cradleTestStart - 3f ? " OK" : " FAILED"));
        }


        [DebugAction("Messiah Godhead", "Look at the Messiah", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void LookAt()
        {
            var m = Godhead.Messiah; if (m == null || !m.Spawned) return;
            if (m.drafter != null) m.drafter.Drafted = true;
            if (m.jobs != null) m.jobs.StopAll();
            if (m.apparel != null) foreach (var ap in m.apparel.WornApparel.ToList()) m.apparel.TryDrop(ap);
            m.Rotation = Rot4.South; m.Drawer.renderer.SetAllGraphicsDirty();
            CameraJumper.TryJumpAndSelect(m);
            Find.CameraDriver.SetRootPosAndSize(m.DrawPos, 4f);
        }


        [DebugAction("Messiah Godhead", "Turn the Messiah", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Turn() { var m = Godhead.Messiah; if (m == null) return; m.Rotation = m.Rotation.Rotated(RotationDirection.Clockwise); m.Drawer.renderer.SetAllGraphicsDirty(); }

        [DebugAction("Messiah Godhead", "Show godhead status", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        static void Status()
        {
            var G = GodheadGame.Inst; if (G == null) return;
            string s = "Enabled " + Godhead.Enabled + ", path " + G.pathOpen + ", god " + G.god + " stage " + G.stage + ", devotion " + (int)Godhead.Combined() + ", Zealots " + Godhead.ZealotCount() + ", Aspara " + Godhead.AsparaCount()
                + "\nScores: " + string.Join(", ", G.scores.Select((v, i) => ((GodType)i) + " " + v.ToString("0")))
                + "\nVows broken: " + string.Join(", ", G.brokenVows.Select(i => ((GodType)i).ToString()))
                + "\nCounts: " + string.Join(", ", G.counts.Select(kv => kv.Key + " " + kv.Value))
                + (HolyWar.Active ? "\nHoly War vs " + HolyWar.War.enemy.Name + " score " + HolyWar.War.score : "");
            Log.Message("[Messiah] " + s);
            Find.WindowStack.Add(new Dialog_MessageBox(s));
        }
    }
}
