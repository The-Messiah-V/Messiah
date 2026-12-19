using Verse.AI;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MessiahGene
{
    // ---------------- Holy War (gods only) ----------------
    public class HolyWarState : IExposable
    {
        public Faction enemy;
        public bool declaredByUs;
        public float score;
        public int start;
        public int nextCrusade = -1;
        public int nextAllyStrike = -1;
        public Pawn champion;
        public List<Pawn> guard = new List<Pawn>();
        public bool crusadeOnMap;

        public void ExposeData()
        {
            Scribe_References.Look(ref enemy, "enemy");
            Scribe_Values.Look(ref declaredByUs, "declaredByUs");
            Scribe_Values.Look(ref score, "score");
            Scribe_Values.Look(ref start, "start");
            Scribe_Values.Look(ref nextCrusade, "nextCrusade", -1);
            Scribe_Values.Look(ref nextAllyStrike, "nextAllyStrike", -1);
            Scribe_References.Look(ref champion, "champion", true);
            Scribe_Values.Look(ref crusadeOnMap, "crusadeOnMap");
            Scribe_Collections.Look(ref guard, "guard", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { if (guard == null) guard = new List<Pawn>(); guard.RemoveAll(x => x == null); }
        }
    }

    public static class HolyWar
    {
        const int Day = 60000;
        // The Machine God's war is not a war of faith: other faiths and rogue machines move to destroy a false machine.
        public static bool MachineWar => GodPassives.Is(GodType.Machine);
        public static string WarName => MachineWar ? "Machine Purge" : "Holy War";
        public static string Raid => MachineWar ? "purge strike" : "crusade";
        public static string RaidCap => MachineWar ? "Purge strike" : "Crusade";
        public const int DefeatedGoodwill = 25, DefeatedTruceYears = 3;
        public const int MaxDays = 60, DeclareDevotion = 300, TributeSilver = 1500, PeaceSilver = 1000, PeaceDevotion = 100;
        static GodheadGame G => GodheadGame.Inst;
        public static HolyWarState War => G?.war;
        public static bool Active => War?.enemy != null;
        static Pawn God => GodPassives.God;
        static Ideo Faith => God?.Ideo;

        public static bool Rival(Faction f) =>
            f != null && !f.IsPlayer && !f.Hidden && !f.defeated && f.def.humanlikeFaction && f.ideos?.PrimaryIdeo != null && Faith != null && f.ideos.PrimaryIdeo != Faith;
        static int IdeoId(Faction f) => f.ideos.PrimaryIdeo.id;
        // A faith is fought once, except one that was beaten: when its three-year truce runs out it can go to war again.
        public static bool Fought(Faction f) => G.warIdeos.Contains(IdeoId(f)) && !(G.convertedFactions.Contains(f.loadID) && !Truce(f));
        public static bool Truce(Faction f) => f != null && G.truceUntil.TryGetValue(f.loadID, out int until) && until > Find.TickManager.TicksGame;

        // ---- hourly ----
        public static void Tick(int now)
        {
            if (God == null) return;
            // A rival faith starts a war only when its opinion of the colony drops further while it is hostile.
            // Where each faction stood when he became a godhead is only written down, never acted on.
            foreach (var f in Find.FactionManager.AllFactionsListForReading)
            {
                if (!Rival(f)) continue;
                int gw = f.GoodwillWith(Faction.OfPlayerSilentFail);
                if (G.warGoodwill.TryGetValue(f.loadID, out int last) && gw < last && f.HostileTo(Faction.OfPlayerSilentFail)
                    && !Fought(f) && !Truce(f) && !G.warQueue.Contains(f) && War?.enemy != f) G.warQueue.Add(f);
                G.warGoodwill[f.loadID] = gw;
            }
            if (!Active)
            {
                G.warQueue.RemoveAll(f => f == null || f.defeated || !f.HostileTo(Faction.OfPlayerSilentFail) || Fought(f));
                if (G.warQueue.Count > 0) { var f = G.warQueue[0]; G.warQueue.RemoveAt(0); Begin(f, false); }
                return;
            }
            var w = War;
            if (w.enemy.defeated) { End(true); return; }
            Map home = God.MapHeld ?? Find.AnyPlayerHomeMap;
            if (home != null && now >= w.nextCrusade && !w.crusadeOnMap) Crusade(home);
            if (w.crusadeOnMap && home != null && !home.mapPawns.SpawnedPawnsInFaction(w.enemy).Any(p => !p.Downed && !p.Dead && !p.IsPrisoner))
            {
                w.crusadeOnMap = false; AddScore(15f, "A " + HolyWar.Raid + " was repelled");
                w.nextCrusade = now + Rand.RangeInclusive(5, 8) * Day;
            }
            if (w.declaredByUs && now >= w.nextAllyStrike)
            {
                w.nextAllyStrike = now + 10 * Day;
                if (Allies().Any()) AddScore(10f, Allies().First().Name + " struck at " + w.enemy.Name);
            }
            if (w.score >= 100f) End(true);
            else if (w.score <= -100f) End(false);
            else if (now - w.start >= MaxDays * Day) End(w.score >= 0f);
        }

        static IEnumerable<Faction> Allies() => Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && f.ideos?.PrimaryIdeo == Faith && !f.HostileTo(Faction.OfPlayerSilentFail));

        public static void Begin(Faction f, bool byUs)
        {
            G.war = new HolyWarState { enemy = f, declaredByUs = byUs, start = Find.TickManager.TicksGame, nextCrusade = Find.TickManager.TicksGame + 3 * Day, nextAllyStrike = Find.TickManager.TicksGame + 10 * Day };
            if (!G.warIdeos.Contains(IdeoId(f))) G.warIdeos.Add(IdeoId(f));
            string who = byUs ? God.LabelShort + " has declared a " + HolyWar.WarName + " on " + f.Name + "." : f.Name + " has declared a " + HolyWar.WarName + " on " + God.LabelShort + " and his faith.";
            Find.LetterStack.ReceiveLetter(HolyWar.WarName, who + "\n\n" + HolyWar.RaidCap + "s will come every 5 to 8 days, each led by a champion. Repel them, slay or take their champions and break their settlements. The war ends at full victory or defeat, or after " + MaxDays + " days.", LetterDefOf.ThreatBig);
        }

        // ---- what the raiders are after (every 250 ticks) ----
        // The champion and his guard have one aim: kill the Messiah, or take the Chalice. With the Messiah down, dead or away they go
        // straight for the Chalice and carry it off the map. The rest of the raid fights as usual, and carries off downed Aspara when it can.
        public static string lastSteer = "", lastMachineStrike = "none";
        public static void Steer()
        {
            if (!Active || War.enemy == null) return;
            var w = War; Pawn god = God;
            var elite = new List<Pawn>(); if (w.champion != null) elite.Add(w.champion); elite.AddRange(w.guard);
            var sb = new System.Text.StringBuilder();
            foreach (var p in elite)
            {
                if (p == null || !p.Spawned || p.Dead || p.Downed || p.InMentalState || p.Faction != w.enemy) continue;
                Map map = p.Map;
                Thing chalice = DevotionGame.Inst?.chalice?.thing;
                bool godUp = god != null && god.Spawned && god.Map == map && !god.Downed && !god.Dead;
                bool carrying = chalice != null && (p.carryTracker?.CarriedThing == chalice || (p.inventory?.innerContainer?.Contains(chalice) ?? false));
                if (carrying) { sb.Append(p.LabelShort + ":carrying "); continue; }
                bool chaliceHere = chalice != null && !chalice.Destroyed && chalice.Spawned && chalice.Map == map;
                if (!godUp && chaliceHere)
                {
                    if (p.CurJobDef == JobDefOf.Steal && p.CurJob.targetA.Thing == chalice) { sb.Append(p.LabelShort + ":stealing "); continue; }
                    if (!p.CanReserveAndReach(chalice, PathEndMode.ClosestTouch, Danger.Deadly)) { sb.Append(p.LabelShort + ":cannot reach chalice "); continue; }
                    if (!RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) continue;
                    var job = JobMaker.MakeJob(JobDefOf.Steal, chalice, exit); job.count = 1;
                    p.jobs.StartJob(job, JobCondition.InterruptForced);
                    sb.Append(p.LabelShort + ":steal ");
                }
                else if (godUp)
                {
                    if (p.CurJob != null && p.CurJob.targetA.Thing == god && (p.CurJobDef == JobDefOf.AttackMelee || p.CurJobDef == JobDefOf.AttackStatic)) { sb.Append(p.LabelShort + ":on him "); continue; }
                    p.mindState.enemyTarget = god;
                    bool ranged = p.equipment?.Primary != null && p.equipment.Primary.def.IsRangedWeapon;
                    if (!ranged) { if (p.CanReach(god, PathEndMode.Touch, Danger.Deadly)) { p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.AttackMelee, god), JobCondition.InterruptForced); sb.Append(p.LabelShort + ":melee him "); } }
                    else
                    {
                        var verb = p.TryGetAttackVerb(god);
                        if (verb != null && verb.CanHitTarget(god)) { var j = JobMaker.MakeJob(JobDefOf.AttackStatic, god); j.maxNumStaticAttacks = 3; j.expiryInterval = 500; p.jobs.StartJob(j, JobCondition.InterruptForced); sb.Append(p.LabelShort + ":shoot him "); }
                        else if (p.CurJobDef != JobDefOf.Goto && CellFinder.TryFindRandomReachableNearbyCell(god.Position, map, 8f, TraverseParms.For(p), c => c.Standable(map), null, out IntVec3 near))
                        { var j = JobMaker.MakeJob(JobDefOf.Goto, near); j.locomotionUrgency = LocomotionUrgency.Sprint; j.expiryInterval = 400; p.jobs.StartJob(j, JobCondition.InterruptForced); sb.Append(p.LabelShort + ":close in "); }
                    }
                }
            }
            // the rank and file: one in ten looks, each time, for a downed Aspara to carry off
            Map home = god?.MapHeld ?? Find.AnyPlayerHomeMap;
            if (home != null)
            {
                var downed = home.mapPawns.FreeColonistsSpawned.Where(a => a.def.defName == "Aspara" && a.Downed && !a.Dead).ToList();
                if (downed.Count > 0)
                    foreach (var r in home.mapPawns.SpawnedPawnsInFaction(w.enemy).Where(r => r.RaceProps.Humanlike && !r.Downed && !r.InMentalState && !elite.Contains(r) && r.CurJobDef != JobDefOf.Kidnap).ToList())
                    {
                        if (!Rand.Chance(0.10f)) continue;
                        var v = downed.Where(a => r.CanReserveAndReach(a, PathEndMode.ClosestTouch, Danger.Deadly)).OrderBy(a => a.Position.DistanceToSquared(r.Position)).FirstOrDefault();
                        if (v == null || !RCellFinder.TryFindBestExitSpot(r, out IntVec3 exit)) continue;
                        var job = JobMaker.MakeJob(JobDefOf.Kidnap, v, exit); job.count = 1;
                        r.jobs.StartJob(job, JobCondition.InterruptForced);
                        sb.Append(r.LabelShort + ":kidnap " + v.LabelShort + " ");
                    }
            }
            if (sb.Length > 0) lastSteer = sb.ToString();
        }

        public static bool IsMachineFaction(Faction f)
        {
            if (f?.def == null) return false;
            if (f == Faction.OfMechanoids) return true;
            var kinds = f.def.pawnGroupMakers?.SelectMany(g => g.options ?? new List<PawnGenOption>()).Select(o => o.kind).Where(k => k?.race != null).Distinct().ToList();
            if (kinds == null || kinds.Count == 0) return false;
            return kinds.Count(k => k.race.race != null && (k.race.race.IsMechanoid || MachineKin.RaceIs(k.race))) * 2 >= kinds.Count;
        }

        public static void Crusade(Map map)
        {
            var w = War;
            var parms = new IncidentParms { target = map, faction = w.enemy, points = StorytellerUtility.DefaultThreatPointsNow(map) * (DevotionGame.Inst?.chalice?.usurper == w.enemy ? 1.8f : 1.2f), forced = true, raidStrategy = RaidStrategyDefOf.ImmediateAttack };
            var before = new HashSet<Pawn>(map.mapPawns.SpawnedPawnsInFaction(w.enemy));
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) { w.nextCrusade = Find.TickManager.TicksGame + Day; return; }
            w.crusadeOnMap = true;
            var arrivals = map.mapPawns.SpawnedPawnsInFaction(w.enemy).Where(p => !before.Contains(p) && p.RaceProps.Humanlike).ToList();
            var champ = arrivals.OrderByDescending(p => p.kindDef.combatPower).FirstOrDefault();
            if (champ != null) MakeChampion(champ);
            // His personal guard: the next best fighters, better armed than the rest. Up to three.
            w.guard.Clear();
            if (champ != null)
                foreach (var gd in arrivals.Where(p => p != champ && !p.WorkTagIsDisabled(WorkTags.Violent)).OrderByDescending(p => p.kindDef.combatPower).Take(Mathf.Clamp(arrivals.Count / 4, 1, 3)))
                {
                    w.guard.Add(gd);
                    try { ChampionGear.Equip(gd, God, 0.6f); } catch (Exception e) { Log.Warning("[Messiah] guard gear: " + e.Message); }
                }
            if (MachineWar)
            {
                // Rogue machines join every strike against the Machine God: a hostile mechanoid or android faction, vanilla or from a mod.
                var machines = Find.FactionManager.AllFactionsListForReading.Where(f => f != w.enemy && !f.IsPlayer && !f.defeated && f.HostileTo(Faction.OfPlayerSilentFail) && IsMachineFaction(f)).ToList();
                if (machines.Count > 0)
                {
                    // some modded machine factions cannot field a raid on every map: try them in turn until one comes
                    foreach (var mf in machines.InRandomOrder())
                    {
                    var mp = new IncidentParms { target = map, faction = mf, points = Mathf.Max(parms.points * 0.5f, 200f), forced = true, raidStrategy = RaidStrategyDefOf.ImmediateAttack };
                    bool came = false;
                    try { if (came = IncidentDefOf.RaidEnemy.Worker.TryExecute(mp)) { Messages.Message("Rogue machines of " + mf.Name + " have joined the " + Raid + ".", MessageTypeDefOf.ThreatBig); lastMachineStrike = mf.def.defName + " " + map.mapPawns.SpawnedPawnsInFaction(mf).Count + " pawns"; } }
                    catch (Exception e) { Log.Warning("[Messiah] machine strike: " + e.Message); }
                    if (came) break;
                    }
                }
            }
            foreach (var ally in Allies().Take(1))
            {
                var help = new IncidentParms { target = map, faction = ally, points = parms.points * 0.5f, forced = true, raidArrivalModeForQuickMilitaryAid = true };
                IncidentDefOf.RaidFriendly.Worker.TryExecute(help);
            }
        }

        // A champion is a real champion: the best gear the loaded mods offer, matched to the Messiah's own gear value,
        // but never above what his home faction's technology can make.
        static void MakeChampion(Pawn p)
        {
            War.champion = p;
            p.Name = p.Name is NameTriple t ? new NameTriple(t.First, "Champion", t.Last) : p.Name;
            try { ChampionGear.Equip(p, God); } catch (Exception e) { Log.Warning("[Messiah] champion gear: " + e.Message); }
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail("VM_Champion");
            if (hd != null) p.health.AddHediff(hd);
            Messages.Message(p.LabelShort + " leads the " + HolyWar.Raid + ".", p, MessageTypeDefOf.ThreatBig);
        }

        public static void AddScore(float v, string why)
        {
            if (!Active) return;
            War.score = Mathf.Clamp(War.score + v, -100f, 100f);
            Messages.Message(HolyWar.WarName + ": " + why + " (" + (v > 0 ? "+" : "") + v + ", now " + Mathf.RoundToInt(War.score) + ").", v >= 0 ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeEvent, false);
            if (War.score >= 100f) End(true);
            else if (War.score <= -100f) End(false);
        }

        static void End(bool victory)
        {
            var w = War; G.war = null;
            Faction f = w.enemy;
            if (victory)
            {
                foreach (var p in Godhead.Followers()) DevotionUtil.Gain(p, 20f, God, GainSource.Other);
                int gw = f.GoodwillWith(Faction.OfPlayerSilentFail);
                // A beaten faith is left well disposed: its goodwill is lifted to a clear positive, not just to zero.
                if (gw < DefeatedGoodwill) f.TryAffectGoodwillWith(Faction.OfPlayerSilentFail, DefeatedGoodwill - gw, false, false);
                if (!G.convertedFactions.Contains(f.loadID)) G.convertedFactions.Add(f.loadID);
                foreach (var p in Find.WorldPawns.AllPawnsAlive.Where(p => p.Faction == f && p.ideo != null && p.RaceProps.Humanlike).ToList())
                    if (Rand.Chance(0.25f)) p.ideo.SetIdeo(Faith);
                G.truceUntil[f.loadID] = Find.TickManager.TicksGame + DefeatedTruceYears * GenDate.TicksPerYear;
                Map map = God.MapHeld ?? Find.AnyPlayerHomeMap;
                if (map != null)
                {
                    var silver = ThingMaker.MakeThing(ThingDefOf.Silver); silver.stackCount = TributeSilver;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { silver }, forbid: false);
                }
                Mood("VM_HolyVictory");
                Find.LetterStack.ReceiveLetter(HolyWar.WarName + " won", f.Name + " has been defeated. They pay a tribute of " + TributeSilver + " silver, a quarter of their people now follow " + Faith.name + ", and they cannot raid or wage war on you for " + DefeatedTruceYears + " years.", LetterDefOf.PositiveEvent);
            }
            else
            {
                foreach (var p in Godhead.Followers()) { var n = p.needs.TryGetNeed(DDefOf.VM_Devotion); n.CurLevel = Mathf.Max(0f, n.CurLevel - 15f); }
                Mood("VM_HolyDefeat");
                Map map = God?.MapHeld ?? Find.AnyPlayerHomeMap;
                bool canPay = map != null && TradeUtility.ColonyHasEnoughSilver(map, TributeSilver);
                if (canPay)
                {
                    var letter = (ChoiceLetter_HolyTribute)LetterMaker.MakeLetter(DefDatabase<LetterDef>.GetNamed("VM_HolyTributeLetter"));
                    letter.Label = HolyWar.WarName + " lost";
                    letter.Text = f.Name + " has won. They demand a tribute of " + TributeSilver + " silver. Refuse, and another " + HolyWar.Raid + " will come.";
                    letter.enemy = f; letter.map = map;
                    Find.LetterStack.ReceiveLetter(letter);
                }
                else
                {
                    Find.LetterStack.ReceiveLetter(HolyWar.WarName + " lost", f.Name + " has won. The colony cannot pay their tribute, and another " + HolyWar.Raid + " is coming.", LetterDefOf.ThreatBig);
                    Punish(f, map);
                }
            }
        }

        public static void Punish(Faction f, Map map)
        {
            if (map == null || f == null || f.defeated) return;
            var parms = new IncidentParms { target = map, faction = f, points = StorytellerUtility.DefaultThreatPointsNow(map) * 1.3f, forced = true };
            Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, Find.TickManager.TicksGame + 3 * Day, parms);
        }

        static void Mood(string thought)
        {
            var d = DefDatabase<ThoughtDef>.GetNamedSilentFail(thought); if (d == null) return;
            foreach (var p in Godhead.Followers()) p.needs?.mood?.thoughts?.memories?.TryGainMemory(d);
        }

        public static void OfferPeace()
        {
            Map map = God?.MapHeld;
            if (!Active || map == null) return;
            if (!TradeUtility.ColonyHasEnoughSilver(map, PeaceSilver) || Godhead.Combined() < PeaceDevotion) { Messages.Message("A truce needs " + PeaceSilver + " silver and " + PeaceDevotion + " devotion.", MessageTypeDefOf.RejectInput, false); return; }
            TradeUtility.LaunchSilver(map, PeaceSilver); Godhead.Spend(PeaceDevotion); Godhead.LowerFaith(PeaceDevotion * 0.25f);
            var f = War.enemy; G.war = null;
            Find.LetterStack.ReceiveLetter("Truce", "The " + HolyWar.WarName + " with " + f.Name + " has ended in a truce.", LetterDefOf.NeutralEvent);
        }

        // ---- score hooks ----
        public static void Killed(Pawn victim, DamageInfo? dinfo)
        {
            if (!Active || victim == null) return;
            var w = War;
            if (victim == w.champion) { AddScore(25f, "Their champion has fallen"); w.champion = null; return; }
            if (victim.Faction == Faction.OfPlayerSilentFail && victim.RaceProps.Humanlike && dinfo?.Instigator?.Faction == w.enemy) AddScore(-10f, victim.LabelShort + " was killed");
        }
        public static void Captured(Pawn p) { if (Active && p == War.champion) { AddScore(35f, "Their champion was taken"); War.champion = null; } }
        public static void ConvertedTo(Pawn p, Ideo ideo)
        {
            if (!Active || p == null || ideo == null) return;
            if (p.Faction == Faction.OfPlayerSilentFail && ideo == War.enemy.ideos?.PrimaryIdeo) AddScore(-15f, p.LabelShort + " turned to their faith");
            if (p == War.champion && ideo == Faith) { AddScore(35f, "Their champion has converted"); War.champion = null; }
        }
        public static void Downed(Pawn p) { if (Active && p == God) AddScore(-20f, "The Messiah was downed"); }
        public static void SettlementDestroyed(Settlement s) { if (Active && s?.Faction == War.enemy) AddScore(40f, s.Label + " was destroyed"); }
    }

    public static class ChampionGear
    {
        static float Value(Thing t) => t == null ? 0f : t.MarketValue * t.stackCount;

        // What the Messiah carries right now: worn apparel plus his weapon.
        public static float MessiahGearValue(Pawn m)
        {
            if (m == null) return 1500f;
            float v = 0f;
            if (m.apparel != null) v += m.apparel.WornApparel.Sum(a => Value(a));
            if (m.equipment?.Primary != null) v += Value(m.equipment.Primary);
            return v;
        }

        static bool TechOk(ThingDef d, TechLevel cap) => d.techLevel == TechLevel.Undefined ? cap >= TechLevel.Industrial : d.techLevel <= cap;
        static float Armor(ThingDef d, ThingDef stuff) => d.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp, stuff) + 0.6f * d.GetStatValueAbstract(StatDefOf.ArmorRating_Blunt, stuff) + 0.2f * d.GetStatValueAbstract(StatDefOf.ArmorRating_Heat, stuff);
        static float Price(ThingDef d, ThingDef stuff) => d.GetStatValueAbstract(StatDefOf.MarketValue, stuff) * 1.25f; // excellent quality

        static ThingDef BestStuff(ThingDef d, TechLevel cap, float budget)
        {
            if (!d.MadeFromStuff) return null;
            var stuffs = GenStuff.AllowedStuffsFor(d, cap).Where(s => Price(d, s) <= budget).ToList();
            if (stuffs.Count == 0) return GenStuff.DefaultStuffFor(d);
            return stuffs.OrderByDescending(s => Armor(d, s)).First();
        }

        // What a faction's own soldiers are issued, read from its pawn kinds. A champion is dressed and armed from this first,
        // so a medieval house fields a knight and a pirate band fields a pirate, whatever other mods are loaded.
        static HashSet<string> Tags(Faction f, bool weapons)
        {
            var set = new HashSet<string>();
            var kinds = f?.def?.pawnGroupMakers?.SelectMany(g => (g.options ?? new List<PawnGenOption>()).Concat(g.guards ?? new List<PawnGenOption>())).Select(o => o.kind).Where(k => k != null).Distinct();
            if (kinds != null) foreach (var k in kinds) { var t = weapons ? k.weaponTags : k.apparelTags; if (t != null) set.UnionWith(t); }
            return set;
        }
        static HashSet<string> anyApparelTags, anyWeaponTags;
        static HashSet<string> AnyTags(bool weapons)
        {
            if (anyApparelTags == null)
            {
                anyApparelTags = new HashSet<string>(); anyWeaponTags = new HashSet<string>();
                foreach (var k in DefDatabase<PawnKindDef>.AllDefsListForReading.Where(k => k.RaceProps != null && k.RaceProps.Humanlike))
                { if (k.apparelTags != null) anyApparelTags.UnionWith(k.apparelTags); if (k.weaponTags != null) anyWeaponTags.UnionWith(k.weaponTags); }
            }
            return weapons ? anyWeaponTags : anyApparelTags;
        }
        // Thrown and single-use weapons, and suits that only work inside another mod's own system, are no gear for a champion.
        static bool SoldierWeapon(ThingDef d) => !d.defName.Contains("Grenade") && !d.weaponTags.Any(t => t.Contains("Grenade")) && !(d.Verbs != null && d.Verbs.Any(v => v.verbClass != null && v.verbClass.Name.Contains("OneUse")))
            && !(d.thingCategories != null && d.thingCategories.Any(c => c.defName.Contains("Grenade")));
        static bool SoldierApparel(ThingDef d) => !d.defName.Contains("Warcasket") && !d.apparel.tags.Any(t => t.Contains("Warcasket"));

        public static void Equip(Pawn p, Pawn messiah, float share = 1f)
        {
            var ownApparel = Tags(p.Faction, false); var ownWeapons = Tags(p.Faction, true);
            TechLevel cap = p.Faction?.def?.techLevel ?? TechLevel.Industrial;
            float budget = Mathf.Max(1000f, MessiahGearValue(messiah)) * share;
            float armorBudget = budget * 0.6f, weaponBudget = budget * 0.4f;

            // ---- armor: strongest pieces that fit together, within budget and tech ----
            if (p.apparel != null)
            {
                var chosen = new List<(ThingDef def, ThingDef stuff)>();
                var cands = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.IsApparel && d.apparel != null && !d.apparel.tags.NullOrEmpty()
                        && TechOk(d, cap) && ApparelUtility.HasPartsToWear(p, d) && d.apparel.CorrectGenderForWearing(p.gender)
                        && d.apparel.developmentalStageFilter.Has(DevelopmentalStage.Adult) && d.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp, GenStuff.DefaultStuffFor(d)) > 0.05f && SoldierApparel(d) && d.apparel.tags.Any(t => AnyTags(false).Contains(t)))
                    .Select(d => { var s = BestStuff(d, cap, armorBudget); return (def: d, stuff: s, armor: Armor(d, s), price: Price(d, s)); })
                    .OrderByDescending(c => c.armor).ToList();
                var themed = cands.Where(c => c.def.apparel.tags.Any(t => ownApparel.Contains(t))).ToList();
                if (themed.Count >= 2) cands = themed;
                float spent = 0f;
                foreach (var c in cands)
                {
                    if (spent + c.price > armorBudget) continue;
                    if (chosen.Any(x => !ApparelUtility.CanWearTogether(x.def, c.def, p.RaceProps.body))) continue;
                    chosen.Add((c.def, c.stuff)); spent += c.price;
                }
                foreach (var (def, stuff) in chosen)
                {
                    var a = (Apparel)ThingMaker.MakeThing(def, stuff);
                    a.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Outsider);
                    p.apparel.Wear(a, false);
                }
            }

            // ---- weapon: the best one he can use, within budget and tech ----
            if (p.equipment != null && !p.WorkTagIsDisabled(WorkTags.Violent))
            {
                bool melee = p.skills != null && p.skills.GetSkill(SkillDefOf.Melee).Level > p.skills.GetSkill(SkillDefOf.Shooting).Level + 3;
                var w = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.IsWeapon && d.equipmentType == EquipmentType.Primary && !d.destroyOnDrop
                        && !d.weaponTags.NullOrEmpty() && TechOk(d, cap) && (melee ? d.IsMeleeWeapon : d.IsRangedWeapon) && d.GetCompProperties<CompProperties_Biocodable>() == null && SoldierWeapon(d) && d.weaponTags.Any(t => AnyTags(true).Contains(t)))
                    .Select(d => { var s = BestStuff(d, cap, weaponBudget); return (def: d, stuff: s, price: Price(d, s)); })
                    .Where(c => c.price <= weaponBudget)
                    .OrderByDescending(c => c.def.weaponTags.Any(t => ownWeapons.Contains(t))).ThenByDescending(c => c.price).FirstOrDefault();
                if (w.def != null)
                {
                    p.equipment.DestroyAllEquipment();
                    var g = (ThingWithComps)ThingMaker.MakeThing(w.def, w.stuff);
                    g.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Outsider);
                    p.equipment.AddEquipment(g);
                    CE.ArmWeapon(p, g);
                }
            }
        }
    }

    public class ChoiceLetter_HolyTribute : ChoiceLetter
    {
        public Faction enemy; public Map map;
        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                yield return new DiaOption("Pay " + HolyWar.TributeSilver + " silver")
                {
                    action = () => { if (map != null && TradeUtility.ColonyHasEnoughSilver(map, HolyWar.TributeSilver)) TradeUtility.LaunchSilver(map, HolyWar.TributeSilver); else HolyWar.Punish(enemy, map); Find.LetterStack.RemoveLetter(this); },
                    resolveTree = true
                };
                yield return new DiaOption("Refuse")
                {
                    action = () => { HolyWar.Punish(enemy, map); Find.LetterStack.RemoveLetter(this); },
                    resolveTree = true
                };
            }
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref enemy, "enemy");
            Scribe_References.Look(ref map, "map");
        }
    }

    // ---------------- Patches ----------------
    // A beaten faith cannot raid while its truce lasts.
    [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), nameof(IncidentWorker_RaidEnemy.FactionCanBeGroupSource))]
    public static class Patch_HolyTruceRaids
    {
        static void Postfix(Faction f, ref bool __result) { if (__result && GodheadGame.Inst != null && HolyWar.Truce(f)) __result = false; }
    }

    // A quarter of a beaten faith's newly generated people follow the Messiah.
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_HolyConverts
    {
        static void Postfix(Pawn __result)
        {
            var G = GodheadGame.Inst;
            if (Current.ProgramState != ProgramState.Playing || G == null || G.convertedFactions.Count == 0 || __result?.Faction == null || __result.ideo == null || !G.convertedFactions.Contains(__result.Faction.loadID)) return;
            var faith = Godhead.Messiah?.Ideo;
            if (faith != null && Rand.Chance(0.25f)) __result.ideo.SetIdeo(faith);
        }
    }

    [HarmonyPatch(typeof(Pawn_IdeoTracker), nameof(Pawn_IdeoTracker.SetIdeo))]
    public static class Patch_HolyIdeoChange
    {
        static readonly AccessTools.FieldRef<Pawn_IdeoTracker, Pawn> fPawn = AccessTools.FieldRefAccess<Pawn_IdeoTracker, Pawn>("pawn");
        static void Postfix(Pawn_IdeoTracker __instance, Ideo ideo) { try { HolyWar.ConvertedTo(fPawn(__instance), ideo); } catch { } }
    }
}
