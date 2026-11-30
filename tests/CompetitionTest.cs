// Competition on existing buildings (Social/Competition.cs): arcade matches and arguments at the water cooler. Run with
// the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background -Instance <name> -Save B5_E1_SO.sav
//   oniprobe.ps1 test tests\CompetitionTest.cs OniTests.CompetitionTest.Run "setup;play" -Background -Instance <name>
//   oniprobe.ps1 send screenshot ...    (two players at the arcade)
//   oniprobe.ps1 test tests\CompetitionTest.cs OniTests.CompetitionTest.Run "match;rules" ...
//   then "cooler", then "chat;rates;off;cleanup" (each call stays within the harness's 120 s)
// Steps (';'-separated):
//   setup    carve a sealed 14x6 lab (an empty site, tests/LabSites.cs) with an Arcade Cabinet (x4) and a Water Cooler
//            (x10); three non-Bionic Duplicants A, B, C, their Dupe Life records fresh, kept for the later steps
//   play     A and B friends, on an all-Recreation schedule, the arcade powered by hand (no wire) and the cooler
//            dry: runs until both seats play, then pauses with the camera on the cabinet (screenshot)
//   match    plays on until the match is decided: one match counted, a log line naming both, Won/Lost events, the
//            match memory, no shared-break memory of today, the pair's match cycle, no Dupe Life morale
//   rules    ResolveMatch with set rolls on A and B: win chance from Athletics, the sore chance by standing (friends,
//            neutral, low, falling, rival) and streak, the memory each way and its value, the tie step (memories sum)
//   cooler   C rival of A, every roll 0 (RollOverride), cooler filled, arcade off: the two talk at the cooler and argue
//            (memory, events, log line, their lines count as disagreements)
//   chat     A and B friends with every roll 0.5: they chat and do not argue; ConsiderArgument's chances by standing, once a pair and a Duplicant a cycle
//   rates    a simulated 40-Duplicant colony over 100 cycles (two at a cooler at a time): arguments and sore matches
//            per cycle and per Duplicant
//   off      Social off at run time: two players finish a session together, no match is counted, nothing logged
//   cleanup  schedules back, ties none, the roll override cleared; Dupe Life's state as before the test
//            (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Core;
using DupeLife.Life;
using DupeLife.Social;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class CompetitionTest
    {
        private const int LabW = 14, LabH = 6, ArcadeX = 4, CoolerX = 10;
        private static readonly int[][] Interiors = { new[] { 1, 1, 12, 4 } };
        private static string StateFile => Path.Combine(Kit.StateDir, "competition.txt");

        private static int labX, labY;
        private static MinionIdentity a, b, c;
        private static GameObject arcade, cooler;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Competition " + arg, o);
            SaveLife("CompetitionTest", o, arg);
            Restore();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                IEnumerator e = null;
                try
                {
                    switch (step)
                    {
                        case "setup": e = Setup(o, r); break;
                        case "play": e = Play(o, r); break;
                        case "match": e = Match(o, r); break;
                        case "rules": Rules(o, r); break;
                        case "cooler": e = Cooler(o, r); break;
                        case "chat": e = Chat(o, r); break;
                        case "rates": Rates(o, r); break;
                        case "off": e = Off(o, r); break;
                        case "keep": break;
                        case "cleanup": Cleanup(o); break;
                        default: r.Check(false, "known step " + step); break;
                    }
                }
                catch (Exception ex)
                {
                    r.Check(false, "step " + step, ex.ToString());
                }
                if (e == null) continue;
                while (true)
                {
                    object cur;
                    try
                    {
                        if (!e.MoveNext()) break;
                        cur = e.Current;
                    }
                    catch (Exception ex)
                    {
                        r.Check(false, "step " + step, ex.ToString());
                        break;
                    }
                    yield return cur;
                }
            }
            Competition.RollOverride = null;
            r.Summary();
        }

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        private static string Name(MinionIdentity m) => m == null ? "" : m.GetProperName();

        private static void Restore()
        {
            if (!File.Exists(StateFile)) return;
            string[] v = File.ReadAllText(StateFile).Trim().Split('|');
            labX = int.Parse(v[0]);
            labY = int.Parse(v[1]);
            a = DupeByKey(v[2]);
            b = DupeByKey(v[3]);
            c = DupeByKey(v[4]);
            arcade = Grid.Objects[L(ArcadeX, 1), (int)ObjectLayer.Building];
            cooler = Grid.Objects[L(CoolerX, 1), (int)ObjectLayer.Building];
        }

        // ---- Lab ----

        private static IEnumerator Setup(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();
            if (!r.Require(d.Count >= 3, "three non-Bionic Duplicants", d.Count.ToString())) yield break;
            a = d[0];
            b = d[1];
            c = d[2];
            ResetLife(a, b, c);
            if (File.Exists(StateFile)) File.Delete(StateFile);
            HashSet<int> skip = new HashSet<int>();
            bool empty = false;
            for (int attempt = 0; attempt < 6 && !empty; attempt++)
            {
                if (!r.Require(FindPlace(a, skip, out labX, out labY), "lab place found")) yield break;
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append("  A=").Append(Name(a)).Append(" B=").Append(Name(b)).Append(" C=").Append(Name(c)).Append('\n');
                int[] deleted = new int[1];
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted, ring: SimHashes.SuperInsulator);
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted, ring: SimHashes.SuperInsulator);
                List<string> foreign = ForeignObjects(labX, labY, LabW, LabH);
                empty = foreign.Count == 0;
                if (!empty)
                {
                    o.Append("  site holds ").Append(string.Join(", ", foreign)).Append(": next site\n");
                    skip.Add(Grid.XYToCell(labX, labY));
                }
            }
            if (!r.Require(empty, "an empty site within 6 tries")) yield break;
            ClearWildPlants(labX, labY, LabW, LabH);
            File.WriteAllText(StateFile, labX + "|" + labY + "|" + DupeKey(a) + "|" + DupeKey(b) + "|" + DupeKey(c));
            arcade = Build("ArcadeMachine", L(ArcadeX, 1), o, "x" + ArcadeX);
            cooler = Build("WaterCooler", L(CoolerX, 1), o, "x" + CoolerX);
            foreach (MinionIdentity m in new[] { a, b, c })
            {
                SetSchedule(m, false);
                Teleport(m, 7);
            }
            yield return RunFor(2f, 2, Power);
            r.Check(arcade != null && cooler != null, "arcade and cooler built");
        }

        /// <summary>
        /// The arcade counts as powered (no wire in the lab): taken off the circuit manager and the energy sim, which
        /// set an unwired consumer back to unpowered every tick (and cancel the cabinet's chores with it), then marked
        /// powered.
        /// </summary>
        private static void Power()
        {
            if (arcade != null && arcade.TryGetComponent(out EnergyConsumer ec) && !ec.IsPowered)
            {
                Game.Instance.circuitManager.Disconnect(ec, false);
                Game.Instance.energySim.RemoveEnergyConsumer(ec);
                ec.SetConnectionStatus(CircuitManager.ConnectionStatus.Powered);
            }
        }

        private static void Unpower()
        {
            if (arcade != null && arcade.TryGetComponent(out EnergyConsumer ec))
                ec.SetConnectionStatus(CircuitManager.ConnectionStatus.NotConnected);
        }

        private static bool FindPlace(MinionIdentity d, HashSet<int> skip, out int x0, out int y0)
        {
            int world = d.GetMyWorldId();
            Vector2I at = Grid.PosToXY(d.transform.position);
            WorldContainer wc = ClusterManager.Instance.GetWorld(world);
            List<Vector2I> list = new List<Vector2I>();
            for (int y = (int)wc.minimumBounds.y + 4; y <= (int)wc.maximumBounds.y - 4 - LabH; y += 2)
                for (int x = (int)wc.minimumBounds.x + 4; x <= (int)wc.maximumBounds.x - 4 - LabW; x += 2)
                    list.Add(new Vector2I(x, y));
            list.Sort((p, q) => (Math.Abs(p.x - at.x) + Math.Abs(p.y - at.y)).CompareTo(Math.Abs(q.x - at.x) + Math.Abs(q.y - at.y)));
            foreach (Vector2I p in list)
            {
                if (!skip.Contains(Grid.XYToCell(p.x, p.y)) && Fits(p.x, p.y, world))
                {
                    x0 = p.x;
                    y0 = p.y;
                    return true;
                }
            }
            x0 = y0 = -1;
            return false;
        }

        private static bool Fits(int x0, int y0, int w)
        {
            if (x0 < 10 || y0 < 10) return false;
            for (int y = y0 - 2; y < y0 + LabH + 2; y++)
                for (int x = x0 - 2; x < x0 + LabW + 2; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    if (Grid.Temperature[cell] > 318f || Grid.Temperature[cell] < 263f || Grid.Element[cell].IsLiquid) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static void FreshAir()
        {
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                {
                    int cell = L(x, y);
                    if (!Grid.Solid[cell] && Grid.Element[cell].IsGas)
                        SimMessages.ReplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                }
        }

        private static void Teleport(MinionIdentity m, int x)
        {
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPosCBC(L(x, 1), Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().UpdateProbe(true);
        }

        private static Schedule FindOrAdd(string name, ScheduleGroup group)
        {
            Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
            if (s != null) return s;
            s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name);
            for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
            return s;
        }

        private static void SetSchedule(MinionIdentity m, bool relax)
        {
            Schedulable s = m.GetComponent<Schedulable>();
            Schedule now = ScheduleManager.Instance.GetSchedule(s);
            Schedule want = relax ? FindOrAdd("CompetitionRelax", Db.Get().ScheduleGroups.Recreation) : FindOrAdd("CompetitionWait", Db.Get().ScheduleGroups.Worktime);
            if (now == want) return;
            if (now != null && !now.name.StartsWith("Competition"))
                File.AppendAllText(StateFile + ".schedules", DupeKey(m) + "|" + now.name + "\n");
            now?.Unassign(s);
            want.Assign(s);
        }

        private static void Release(MinionIdentity m)
        {
            SetSchedule(m, false);
            m.GetComponent<ChoreDriver>().StopChore();
        }

        private static readonly string[] RecEffects = { "RecentlyPlayedArcade", "PlayedArcade", "RecentlySocialized", "Socialized", "ArcadePlaying" };

        private static void Fresh(MinionIdentity m)
        {
            FillDupe(m);
            Effects fx = m.GetComponent<Effects>();
            foreach (string id in RecEffects)
                if (fx.HasEffect(id)) fx.Remove(id);
        }

        // ---- Ties ----

        private static PairData Pair(MinionIdentity x, MinionIdentity y) => SocialLedger.Instance.Get(x, y);

        /// <summary>Sets the pair's tie and a bond that holds: the bond's target (one memory) equals it, unless <paramref name="target"/> says otherwise.</summary>
        private static PairData SetPair(MinionIdentity x, MinionIdentity y, Tie tie, float bond, float? target = null)
        {
            PairData p = Pair(x, y);
            p.Tie = tie;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            p.MatchWinner = 0;
            p.MatchStreak = 0;
            float baseline = float.IsNaN(p.Compatibility) ? 0f : p.Compatibility * Tuning.CompatibilityWeight;
            p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.FlewTogether, Value = (target ?? bond) - baseline, Start = SocialLedger.Now });
            return p;
        }

        private static float Sum(PairData p) => p.MemorySum(SocialLedger.Now);

        /// <summary>The pair's baseline from compatibility: memories hold the rest of a set bond.</summary>
        private static float Baseline(MinionIdentity x, MinionIdentity y)
        {
            PairData p = Pair(x, y);
            return float.IsNaN(p.Compatibility) ? 0f : p.Compatibility * Tuning.CompatibilityWeight;
        }

        private static bool Met(MinionIdentity m, LifeEvent e)
        {
            LifeRecord rec = LifeRecord.Of(m);
            return rec != null && rec.TodayRaw.Contains((int)e);
        }

        private static void Forget(MinionIdentity m, params LifeEvent[] events)
        {
            LifeRecord rec = LifeRecord.Of(m);
            if (rec == null) return;
            // TodayRaw is the record's own list: the test takes events back out to see them noted again.
            List<int> today = (List<int>)rec.TodayRaw;
            foreach (LifeEvent e in events) today.Remove((int)e);
        }

        private static string Doing(MinionIdentity m)
        {
            Chore ch = m.GetComponent<ChoreDriver>().GetCurrentChore();
            return ch == null ? "idle" : ch.choreType.Id + " " + ch.GetType().Name;
        }

        private static int LogCount(LogKind kind) => SocialLedger.Instance.Log.Count(e => e.Kind == kind);

        private static readonly string[] MoraleAttributes = { "QualityOfLife", "QualityOfLifeExpectation" };

        /// <summary>Dupe Life adds nothing to morale: no Dupe Life effect on the Duplicant, no morale modifier of ours.</summary>
        private static void NoMorale(MinionIdentity m, Report r)
        {
            Effects fx = m.GetComponent<Effects>();
            r.Check(fx.GetTimeLimitedEffects().All(e => !e.effect.Id.StartsWith("DupeLife")), Name(m) + ": no Dupe Life effect");
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(m);
            bool ours = false;
            for (int i = 0; i < morale.Modifiers.Count; i++)
            {
                string desc = morale.Modifiers[i].GetDescription() ?? "";
                if (desc.IndexOf("Dupe", StringComparison.OrdinalIgnoreCase) >= 0 || desc.IndexOf("match", StringComparison.OrdinalIgnoreCase) >= 0
                    || desc.IndexOf("argu", StringComparison.OrdinalIgnoreCase) >= 0) ours = true;
            }
            r.Check(!ours, Name(m) + ": no morale modifier from a match or an argument");
            foreach (Effect e in Db.Get().effects.resources.Where(e => e.Id.StartsWith("DupeLife_")))
                r.Check(e.SelfModifiers.All(x => !MoraleAttributes.Contains(x.AttributeId)), "effect " + e.Id + " leaves morale alone");
        }

        // ---- Arcade ----

        private static ArcadeMachine Cabinet => arcade != null ? arcade.GetComponent<ArcadeMachine>() : null;

        private static IEnumerator Play(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && arcade != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            SetPair(a, b, Tie.Friend, 55f);
            Storage store = cooler.GetComponent<Storage>();
            store.ConsumeAllIgnoringDisease();
            FreshAir();
            Fresh(a);
            Fresh(b);
            Teleport(a, 2);
            Teleport(b, 6);
            yield return RunFor(1f, 2, Power);
            SetSchedule(a, true);
            SetSchedule(b, true);
            bool[] ok = new bool[1];
            yield return RunUntil(() => Cabinet.players.Count == 2, 90f, ok, Power);
            r.Check(ok[0], "both seats play", "players " + Cabinet.players.Count);
            // Into the two-player loop for the screenshot (the match is decided at 15 s).
            yield return RunFor(3f, 2, Power);
            r.Check(arcade.GetComponent<Operational>().IsOperational, "the arcade runs on its hand-set power");
            Kit.Focus(arcade, 3f);
            yield return Kit.Frames(10);
        }

        private static IEnumerator Match(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && arcade != null, "lab and Duplicants found (setup)")) yield break;
            int matches = Competition.Matches, logs = LogCount(LogKind.Match);
            PairData p = Pair(a, b);
            bool[] ok = new bool[1];
            yield return RunUntil(() => Competition.Matches > matches, 60f, ok, Power);
            r.Check(ok[0], "a match was decided");
            if (!ok[0])
                foreach (MinionIdentity m in new[] { a, b })
                    o.Append("  ").Append(Name(m)).Append(": ").Append(m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id ?? "no chore")
                        .Append(", players ").Append(Cabinet.players.Count).Append(", operational ").Append(arcade.GetComponent<Operational>().IsOperational).Append('\n');
            r.Equal(matches + 1, Competition.Matches, "one match counted");
            r.Equal(logs + 1, LogCount(LogKind.Match), "one match log line");
            LogEntry line = SocialLedger.Instance.Log.LastOrDefault(e => e.Kind == LogKind.Match);
            if (line != null)
            {
                o.Append("  log: ").Append(line.Describe()).Append('\n');
                r.Check((line.NameA == Name(a) && line.NameB == Name(b)) || (line.NameA == Name(b) && line.NameB == Name(a)), "the line names both players");
                MinionIdentity winner = line.NameA == Name(a) ? a : b, loser = winner == a ? b : a;
                r.Check(Met(winner, LifeEvent.WonMatch), "the winner won a match today");
                r.Check(Met(loser, LifeEvent.LostMatch), "the loser lost a match today");
                r.Check(!Met(winner, LifeEvent.LostMatch) && !Met(loser, LifeEvent.WonMatch), "each only their own");
                MemoryData mem = p.Memories.FirstOrDefault(m => m.Kind == MomentKind.GoodMatch || m.Kind == MomentKind.SoreLoser);
                r.Check(mem != null, "the match left a memory", string.Join(",", p.Memories.Select(m => m.Kind.ToString()).ToArray()));
                if (mem != null) r.Equal(line.Count == 1 ? MomentKind.SoreLoser : MomentKind.GoodMatch, mem.Kind, "memory matches the log line");
            }
            r.Equal(SocialLedger.Cycle, p.MatchCycle, "the pair's match cycle is today");
            int today = Mathf.FloorToInt(SocialLedger.Now);
            r.Check(!p.Memories.Any(m => m.Kind == MomentKind.SharedBreak && Mathf.FloorToInt(m.Start) == today), "no shared-break memory of today right after");
            // The presence check runs every 4 s: the two stay on their break together and still get no shared break today.
            yield return RunFor(10f, 2, Power);
            r.Check(!p.Memories.Any(m => m.Kind == MomentKind.SharedBreak && Mathf.FloorToInt(m.Start) == today), "nor 10 s later (the match stands for it)");
            r.Check(a.GetComponent<Effects>().HasEffect("PlayedArcade") || b.GetComponent<Effects>().HasEffect("PlayedArcade"), "vanilla's own arcade effect still given");
            NoMorale(a, r);
            NoMorale(b, r);
            Release(a);
            Release(b);
        }

        private static void Rules(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null, "Duplicants found (setup)")) return;
            float athA = Db.Get().Attributes.Athletics.Lookup(a).GetTotalValue(), athB = Db.Get().Attributes.Athletics.Lookup(b).GetTotalValue();
            float chance = Mathf.Clamp(0.5f + 0.04f * (athA - athB), 0.2f, 0.8f);
            o.Append("  Athletics ").Append(K(athA)).Append(" / ").Append(K(athB)).Append(": A wins at ").Append(K(chance)).Append('\n');

            SetPair(a, b, Tie.Friend, 55f);
            Competition.MatchResult m = Competition.ResolveMatch(a, b, chance - 0.01f, 0.99f);
            r.Equal(K(chance), K(m.WinChanceFirst), "win chance from Athletics");
            r.Check(m.Winner == a, "a roll under the chance: A wins");
            r.Equal(Standing.Close, m.Standing, "friends stand close");
            r.Equal(K(0.1f), K(m.SoreChance), "friends: sore 10 %");
            r.Check(!m.Sore, "roll 0.99: a good match");
            float before = 55f;
            r.Equal(K(before + 8f), K(Sum(Pair(a, b)) + Baseline(a, b)), "good match: +8 memory (the tie strengthens)");
            r.Check(Met(a, LifeEvent.WonMatch) && Met(b, LifeEvent.LostMatch), "events: A won, B lost");

            m = Competition.ResolveMatch(a, b, chance + 0.01f, 0.99f);
            r.Check(m.Winner == b, "a roll over the chance: B wins");
            r.Equal(1, m.Streak, "a new winner: streak 1");

            SetPair(a, b, Tie.Friend, 55f);
            m = Competition.ResolveMatch(a, b, 0f, 0.05f);
            r.Check(m.Sore, "friends, roll 0.05: the loser takes it badly");
            MemoryData sore = Pair(a, b).Memories.FirstOrDefault(x => x.Kind == MomentKind.SoreLoser);
            r.Check(sore != null && sore.Actor == SocialLedger.IdOf(b), "sore memory, B (the loser) is its actor");
            r.Equal(K(55f - 8f), K(Sum(Pair(a, b)) + Baseline(a, b)), "sore match: -8 memory (a bad tie step)");

            SetPair(a, b, Tie.None, 0f);
            m = Competition.ResolveMatch(a, b, 0f, 0.2f);
            r.Equal(Standing.Neutral, m.Standing, "no tie, bond 0, steady: neutral");
            r.Equal(K(0.25f), K(m.SoreChance), "neutral: sore 25 %");
            r.Check(m.Sore, "neutral, roll 0.2: sore");

            SetPair(a, b, Tie.None, -20f);
            m = Competition.ResolveMatch(a, b, 0f, 0.45f);
            r.Equal(Standing.Low, m.Standing, "bond -20: low");
            r.Equal(K(0.5f), K(m.SoreChance), "low: sore 50 %");

            SetPair(a, b, Tie.None, 0f, -20f);
            r.Check(Pair(a, b).Falling(SocialLedger.Now), "bond 0 heading for -20 is falling");
            m = Competition.ResolveMatch(a, b, 0f, 0.99f);
            r.Equal(Standing.Low, m.Standing, "falling: low");

            SetPair(a, b, Tie.Rival, -55f);
            m = Competition.ResolveMatch(a, b, 0f, 0.65f);
            r.Equal(Standing.Rival, m.Standing, "rivals");
            r.Equal(K(0.7f), K(m.SoreChance), "rivals: sore 70 %");
            r.Check(m.Sore, "rivals, roll 0.65: sore");

            SetPair(a, b, Tie.Friend, 55f);
            float[] chances = new float[5];
            for (int i = 0; i < 5; i++) chances[i] = Competition.ResolveMatch(a, b, 0f, 0.99f).SoreChance;
            o.Append("  friends, A wins 5 in a row: sore ").Append(string.Join(" ", chances.Select(K).ToArray())).Append('\n');
            r.Equal("0.1 0.2 0.3 0.4 0.4", string.Join(" ", chances.Select(K).ToArray()), "a lopsided streak: +10 % a loss in a row, at most +30 %");
            r.Equal(5, Pair(a, b).MatchStreak, "streak saved on the pair");
            SetPair(a, b, Tie.None, 0f);
            Forget(a, LifeEvent.WonMatch, LifeEvent.LostMatch);
            Forget(b, LifeEvent.WonMatch, LifeEvent.LostMatch);
        }

        // ---- Water cooler ----

        private static IEnumerator Cooler(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && c != null && cooler != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            Unpower();
            Competition.ResetDay();
            Storage store = cooler.GetComponent<Storage>();
            store.AddLiquid(SimHashes.Water, 50f, 293f, byte.MaxValue, 0);
            cooler.GetComponent<WaterCooler>().UpdateDrinkChores();

            // Rivals argue (every roll 0).
            SetPair(a, c, Tie.Rival, -55f);
            SetPair(a, b, Tie.Friend, 55f);
            SetPair(b, c, Tie.None, 0f);
            Forget(a, LifeEvent.Argued, LifeEvent.GoodChat);
            Forget(c, LifeEvent.Argued, LifeEvent.GoodChat);
            Competition.RollOverride = 0f;
            int arguments = Competition.Arguments, logs = LogCount(LogKind.Argument);
            bool[] ok = new bool[1];
            for (int attempt = 0; attempt < 2 && Competition.Arguments == arguments; attempt++)
            {
                FreshAir();
                Fresh(a);
                Fresh(c);
                Teleport(a, 6);
                Teleport(c, 7);
                SetSchedule(a, true);
                SetSchedule(c, true);
                Competition.ResetDay();
                int[] seen = new int[3];
                List<string> heard = new List<string>();
                int handle = a.Subscribe(-594200555, d =>
                {
                    if (d is ConversationManager.StartedTalkingEvent ev && ev.talker != null) heard.Add(ev.talker.GetProperName() + ":" + ev.anim);
                });
                yield return RunUntil(() => Competition.Arguments > arguments, 60f, ok, () =>
                {
                    Unpower();
                    int talking = new[] { a, c }.Count(m => m.GetComponent<WorkerBase>().GetWorkable() is SocialGatheringPointWorkable);
                    seen[0] = Math.Max(seen[0], talking);
                    seen[1] = Math.Max(seen[1], Competition.quarrels.Count);
                    if (Competition.Quarrelling(a, c)) seen[2]++;
                });
                o.Append("  rivals at the cooler, attempt ").Append(attempt + 1).Append(ok[0] ? ": argued" : ": no argument yet")
                    .Append(" (most talking at once ").Append(seen[0]).Append(", most quarrels ").Append(seen[1]).Append(", frames quarrelling ").Append(seen[2])
                    .Append(", A ").Append(Doing(a)).Append(", C ").Append(Doing(c)).Append("); A heard: ").Append(string.Join(" ", heard.ToArray())).Append('\n');
                a.Unsubscribe(handle);
            }
            r.Check(Competition.Arguments == arguments + 1, "rivals talking at the cooler argued, once");
            r.Equal(logs + 1, LogCount(LogKind.Argument), "one argument log line");
            LogEntry line = SocialLedger.Instance.Log.LastOrDefault(e => e.Kind == LogKind.Argument);
            if (line != null) o.Append("  log: ").Append(line.Describe()).Append('\n');
            r.Check(Met(a, LifeEvent.Argued) && Met(c, LifeEvent.Argued), "both argued today");
            r.Check(Pair(a, c).Memories.Any(m => m.Kind == MomentKind.Argued && m.Value == -6f), "a -6 memory (a bad tie step)");
            r.Check(Competition.Quarrelling(a, c) || !(a.GetComponent<ChoreDriver>().GetCurrentChore() is WaterCoolerChore), "their lines count as disagreements while they are at the cooler");
            Kit.Focus(cooler, 3f);
            yield return Kit.Frames(10);
            NoMorale(a, r);
            NoMorale(c, r);
            Release(a);
            Release(c);
            yield return RunFor(2f);
        }

        /// <summary>Friends at the cooler chat; then the chances by standing and the once-a-cycle rules.</summary>
        private static IEnumerator Chat(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && c != null && cooler != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            Unpower();
            Storage store = cooler.GetComponent<Storage>();
            if (store.MassStored() < 10f) store.AddLiquid(SimHashes.Water, 50f, 293f, byte.MaxValue, 0);
            SetPair(a, b, Tie.Friend, 55f);
            bool[] ok = new bool[1];
            int arguments;

            // Friends chat (every roll 0.5, over the 1 % chance).
            Competition.ResetDay();
            Competition.RollOverride = 0.5f;
            Forget(a, LifeEvent.Argued, LifeEvent.GoodChat);
            Forget(b, LifeEvent.Argued, LifeEvent.GoodChat);
            arguments = Competition.Arguments;
            for (int attempt = 0; attempt < 2 && !(Met(a, LifeEvent.GoodChat) || Met(b, LifeEvent.GoodChat)); attempt++)
            {
                FreshAir();
                Fresh(a);
                Fresh(b);
                Teleport(a, 6);
                Teleport(b, 7);
                SetSchedule(a, true);
                SetSchedule(b, true);
                yield return RunUntil(() => Met(a, LifeEvent.GoodChat) || Met(b, LifeEvent.GoodChat), 60f, ok, Unpower);
                o.Append("  friends at the cooler, attempt ").Append(attempt + 1).Append(ok[0] ? ": chatted" : ": no chat yet").Append('\n');
            }
            r.Check(Met(a, LifeEvent.GoodChat) || Met(b, LifeEvent.GoodChat), "friends chatted at the cooler");
            r.Equal(arguments, Competition.Arguments, "friends did not argue");
            r.Check(!Met(a, LifeEvent.Argued) && !Met(b, LifeEvent.Argued), "no Argued event for the friends");
            Release(a);
            Release(b);
            Competition.RollOverride = null;

            // The chances, and once a pair and a Duplicant a cycle.
            Competition.ResetDay();
            SetPair(a, b, Tie.Friend, 55f);
            r.Check(!Competition.ConsiderArgument(a, b, 0.02f), "friends, roll 0.02: no (1 %)");
            Competition.ResetDay();
            r.Check(Competition.ConsiderArgument(a, b, 0.005f), "friends, roll 0.005: yes");
            r.Check(!Competition.ConsiderArgument(a, b, 0f), "the same pair is rolled once a cycle");
            Competition.ResetDay();
            SetPair(a, b, Tie.None, 0f);
            r.Check(!Competition.ConsiderArgument(a, b, 0.04f) , "neutral, roll 0.04: no (3 %)");
            Competition.ResetDay();
            SetPair(a, b, Tie.None, -20f);
            r.Check(Competition.ConsiderArgument(a, b, 0.1f), "low, roll 0.1: yes (15 %)");
            r.Check(Competition.ArgueNow(a, b), "the argument plays out");
            SetPair(a, c, Tie.Rival, -55f);
            r.Check(!Competition.ConsiderArgument(a, c, 0f), "A argued today: no second argument for A this cycle");
            Competition.ResetDay();
            r.Check(Competition.ConsiderArgument(a, c, 0.25f), "rivals, roll 0.25: yes (30 %)");
            Competition.ResetDay();
            SetPair(a, b, Tie.None, 0f);
            SetPair(a, c, Tie.None, 0f);
            foreach (MinionIdentity m in new[] { a, b, c }) Forget(m, LifeEvent.Argued);
        }

        // ---- Rates ----

        /// <summary>
        /// 40 Duplicants, 780 pairs with bonds like the design's simulation (most within +-30, a few friends and rivals,
        /// some pairs falling); each cycle every Duplicant visits a cooler with a chance of 0.7, two at a time (a cooler
        /// offers two drink chores at once, WaterCooler.choreCount), and 6 random pairs play an arcade match. Counts
        /// arguments and sore matches.
        /// </summary>
        private static void Rates(StringBuilder o, Report r)
        {
            System.Random rng = new System.Random(7);
            const int N = 40, Cycles = 100;
            PairData[,] pairs = new PairData[N, N];
            int friends = 0, rivals = 0, low = 0;
            for (int i = 0; i < N; i++)
                for (int j = i + 1; j < N; j++)
                {
                    double u = rng.NextDouble();
                    PairData p = new PairData { A = i + 1, B = j + 1, Compatibility = 0f };
                    if (u < 0.04) { p.Tie = Tie.Friend; p.Bond = 50f; friends++; }
                    else if (u < 0.05) { p.Tie = Tie.Rival; p.Bond = -50f; rivals++; }
                    else p.Bond = (float)(Gauss(rng) * 18.0);
                    p.Memories.Add(new MemoryData { KindValue = 0, Value = p.Bond + (rng.NextDouble() < 0.1 ? -10f : 0f), Start = 0f });
                    pairs[i, j] = pairs[j, i] = p;
                    if (Competition.StandingOf(p, 0f) == Standing.Low) low++;
                }
            int argumentsTotal = 0, soreTotal = 0, matches = 0, worstCycle = 0;
            int[] perDupe = new int[N];
            List<int> order = Enumerable.Range(0, N).ToList();
            for (int cycle = 0; cycle < Cycles; cycle++)
            {
                bool[] argued = new bool[N];
                HashSet<long> rolled = new HashSet<long>();
                int today = 0;
                order = order.OrderBy(_ => rng.Next()).ToList();
                List<int> visitors = order.Where(_ => rng.NextDouble() < 0.7).ToList();
                for (int g = 0; g < visitors.Count; g += 2)
                {
                    List<int> group = visitors.Skip(g).Take(2).ToList();
                    for (int x = 0; x < group.Count; x++)
                        for (int y = x + 1; y < group.Count; y++)
                        {
                            int i = group[x], j = group[y];
                            if (!rolled.Add(PairData.Key(i, j)) || argued[i] || argued[j]) continue;
                            if (rng.NextDouble() < Competition.ArgueChance(Competition.StandingOf(pairs[i, j], 0f)))
                            {
                                argued[i] = argued[j] = true;
                                perDupe[i]++;
                                perDupe[j]++;
                                today++;
                            }
                        }
                }
                argumentsTotal += today;
                worstCycle = Math.Max(worstCycle, today);
                for (int k = 0; k < 6; k++)
                {
                    int i = rng.Next(N), j = rng.Next(N - 1);
                    if (j >= i) j++;
                    matches++;
                    if (rng.NextDouble() < Competition.SoreChance(Competition.StandingOf(pairs[i, j], 0f), 1)) soreTotal++;
                }
            }
            float perCycle = argumentsTotal / (float)Cycles;
            float everyCycles = argumentsTotal > 0 ? Cycles * N / (2f * argumentsTotal) : float.PositiveInfinity;
            o.Append("  pairs: ").Append(friends).Append(" friends, ").Append(rivals).Append(" rivals, ").Append(low).Append(" low or falling\n");
            o.Append("  arguments: ").Append(argumentsTotal).Append(" in ").Append(Cycles).Append(" cycles = ").Append(K(perCycle)).Append(" a cycle (worst cycle ")
                .Append(worstCycle).Append("), a Duplicant argues every ").Append(K(everyCycles)).Append(" cycles, most for one Duplicant ").Append(perDupe.Max()).Append('\n');
            o.Append("  matches: ").Append(matches).Append(", taken badly ").Append(soreTotal).Append(" (").Append(K(100f * soreTotal / matches)).Append(" %)\n");
            r.Check(perCycle >= 0.2f && perCycle <= 2.5f, "arguments uncommon: 0.2-2.5 a cycle in a 40-Duplicant colony", K(perCycle));
            r.Check(worstCycle <= 6, "never a burst: at most 6 in a cycle", worstCycle.ToString());
            r.Check(everyCycles >= 15f, "a Duplicant argues once in 15 cycles or less often", K(everyCycles));
            r.Check(soreTotal < matches / 2, "most matches end well");
        }

        private static double Gauss(System.Random rng)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        // ---- Off ----

        private static IEnumerator Off(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && arcade != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            Storage store = cooler.GetComponent<Storage>();
            store.ConsumeAllIgnoringDisease();
            int matches = Competition.Matches, logs = SocialLedger.Instance.Log.Count, args = Competition.Arguments;
            Options.Instance.Social = false;
            try
            {
                FreshAir();
                Fresh(a);
                Fresh(b);
                Teleport(a, 2);
                Teleport(b, 6);
                SetSchedule(a, true);
                SetSchedule(b, true);
                bool[] ok = new bool[1];
                bool[] both = new bool[1];
                IEnumerator run = RunUntil(() =>
                {
                    if (Cabinet.players.Count == 2) both[0] = true;
                    return a.GetComponent<Effects>().HasEffect("PlayedArcade") && b.GetComponent<Effects>().HasEffect("PlayedArcade");
                }, 120f, ok, Power);
                while (run.MoveNext()) yield return run.Current;
                r.Check(ok[0], "both finished a session with Social off");
                r.Check(both[0], "they played side by side");
            }
            finally
            {
                Options.Instance.Social = true;
            }
            r.Equal(matches, Competition.Matches, "Social off: no match");
            r.Equal(args, Competition.Arguments, "Social off: no argument");
            r.Equal(logs, SocialLedger.Instance.Log.Count, "Social off: nothing logged");
            Release(a);
            Release(b);
        }

        private static void Cleanup(StringBuilder o)
        {
            Competition.RollOverride = null;
            Competition.ResetDay();
            Unpower();
            if (a != null && b != null) SetPair(a, b, Tie.None, 0f);
            if (a != null && c != null) SetPair(a, c, Tie.None, 0f);
            if (b != null && c != null) SetPair(b, c, Tie.None, 0f);
            string file = StateFile + ".schedules";
            Dictionary<string, string> back = File.Exists(file)
                ? File.ReadAllLines(file).Where(l => l.Contains('|')).Select(l => l.Split('|')).GroupBy(v => v[0]).ToDictionary(g => g.Key, g => g.First()[1])
                : new Dictionary<string, string>();
            foreach (MinionIdentity m in Kit.Dupes())
            {
                Schedulable s = m.GetComponent<Schedulable>();
                Schedule now = ScheduleManager.Instance.GetSchedule(s);
                if (now == null || !now.name.StartsWith("Competition")) continue;
                Schedule want = back.TryGetValue(DupeKey(m), out string n) ? ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == n) : null;
                want ??= ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => !x.name.StartsWith("Competition"));
                now.Unassign(s);
                want?.Assign(s);
            }
            foreach (Schedule s in ScheduleManager.Instance.GetSchedules().Where(x => x.name.StartsWith("Competition")).ToList())
                ScheduleManager.Instance.DeleteSchedule(s);
            if (File.Exists(file)) File.Delete(file);
            o.Append("  schedules back, ties none\n");
            RestoreLife("CompetitionTest", o);
        }
    }
}
