// Affinity at breaks (milestone P3), run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background -Instance <name> -Save B5_E1_SO.sav
//   oniprobe.ps1 test tests\AffinityTest.cs OniTests.AffinityTest.Run "setup;relax;meals;view" -Background -Instance <name>
//   oniprobe.ps1 send screenshot -Background -Instance <name>
//   oniprobe.ps1 test tests\AffinityTest.cs OniTests.AffinityTest.Run "cleanup" -Background -Instance <name>
// The lever is deterministic (a path-cost adjustment), so every check is a single, exact choice.
// Steps (';'-separated):
//   setup    carve a sealed 52x6 corridor (too big to be a room); Beach Chairs (no power or input) at A x5 (near the
//            start, x2), B x22 and C x26 (a pair, about 21 cells farther), E x42 and F x46 (a pair, about 41 cells
//            farther); Mess Tables at T1 x8, T2 x30, T3 x33, T5 x44, T6 x45. Three non-Bionic Duplicants: F1, F2, R
//   relax    each choice: the Duplicant stands at the start (or where said), gets an all-Recreation schedule, and the
//            Beach Chair whose Relax chore he takes is read; the corridor gets fresh oxygen before each choice (the
//            carbon dioxide the three breathe out pools on the floor and sends a Duplicant to MoveToSafety)
//            - no ties: F2 takes A; R from x28 takes C (the game's nearest-first choice)
//            - F1 friend of F2, F1 relaxing on B: F2 takes C, beside F1, 21 cells farther (cap 30)
//            - R rival of F1, F1 on B: R from x28 does not take C, beside F1
//            - B and C off, F1 on E: friend F2 takes A (F is 41 cells farther, beyond the friend cap of 30)
//            - same, F1 partner of F2: F2 takes F (within the partner cap of 50)
//            - best friends, F1 on B: F2 takes C
//            - heading there counts ("wait a little" without waiting): A off, F1 chooses from the start and walks
//              towards B; A back on while he is still on his way: friend F2 takes C, not A
//            - ends with F1 and F2 (friends) relaxing side by side on B and C for the screenshot
//   meals    EatChore.StatesInstance.GetPreferredMessStation for F2 at the start with seats reserved by hand:
//            none reserved: the game's first seat (T1); friend on T2: T3; friend on T5: T1 (T6 beyond the cap);
//            best friend on T5: T6 (37 cells farther, within the best-friend cap of 40); partner on T5: T6;
//            rival on T1 (for R): not T1; rival on T5, far from T1: R keeps T1
//   perf     40 Duplicants (new ones printed into the corridor until there are 40), about 85 ties among them, all
//            on an all-Recreation schedule for 60 game seconds at speed 3: time and calls of the Relax-chore cost and
//            the seat choice, then 200 000 direct cost calls (time per call, bytes allocated). Leaves the extra
//            Duplicants in the colony: run it last and do not save
//   dine     friends at a table: T1 off, a Field Ration each at the start, F1 and F2 hungry on the relax schedule; F1
//            eats first (at T2), then F2 sits at T3 beside him; camera on T2 and T3 for the screenshot; T1 back on
//   view     camera on chairs B and C, close zoom
//   diag     the corridor's cells (# solid, b building, . oxygen, c carbon dioxide), its buildings and each Duplicant's path cost to every chair
//   cleanup  ties back to none, schedules back, the test schedules deleted; Dupe Life's state as before the test
//            (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Social;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class AffinityTest
    {
        private const int LabW = 52, LabH = 6, StartX = 2;
        private static readonly int[][] Interiors = { new[] { 1, 1, 50, 4 } };
        private static readonly string[] ChairNames = { "A", "B", "C", "E", "F" };
        private static readonly int[] ChairX = { 5, 22, 26, 42, 46 };
        private static readonly string[] TableNames = { "T1", "T2", "T3", "T5", "T6" };
        private static readonly int[] TableX = { 8, 30, 33, 44, 45 };
        private static string StateFile => Path.Combine(Kit.StateDir, "affinity.txt");

        private static int labX, labY;
        private static MinionIdentity f1, f2, rival;
        private static readonly Dictionary<string, GameObject> objs = new Dictionary<string, GameObject>();

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Affinity " + arg, o);
            SaveLife("AffinityTest", o, arg);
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
                        case "relax": e = Relax(o, r); break;
                        case "meals": Meals(o, r); break;
                        case "view": e = View(); break;
                        case "diag": Diag(o); break;
                        case "keep": break;
                        case "cleanup": Cleanup(o); break;
                        case "perf": e = Perf(o, r); break;
                        case "dine": e = Dine(o, r); break;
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
            r.Summary();
        }

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        private static void Restore()
        {
            objs.Clear();
            if (!File.Exists(StateFile)) return;
            string[] v = File.ReadAllText(StateFile).Trim().Split('|');
            labX = int.Parse(v[0]);
            labY = int.Parse(v[1]);
            for (int i = 0; i < ChairNames.Length; i++) objs[ChairNames[i]] = Grid.Objects[L(ChairX[i], 1), (int)ObjectLayer.Building];
            for (int i = 0; i < TableNames.Length; i++) objs[TableNames[i]] = Grid.Objects[L(TableX[i], 1), (int)ObjectLayer.Building];
            f1 = DupeByKey(v[2]);
            f2 = DupeByKey(v[3]);
            rival = DupeByKey(v[4]);
        }

        private static void WriteState() => File.WriteAllText(StateFile, labX + "|" + labY + "|" + DupeKey(f1) + "|" + DupeKey(f2) + "|" + DupeKey(rival));

        private static string Name(MinionIdentity m) => m == null ? "" : m.GetProperName();

        // ---- Lab ----

        private static IEnumerator Setup(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();
            if (!r.Require(d.Count >= 3, "three non-Bionic Duplicants", d.Count.ToString())) yield break;
            f1 = d[0];
            f2 = d[1];
            rival = d[2];
            // A failed setup leaves no lab behind for the later steps (they would read an old one at a wrong origin).
            objs.Clear();
            if (File.Exists(StateFile)) File.Delete(StateFile);
            // A site that holds world-gen objects after carving (TestLab.ForeignObjects, tests/LabSites.cs) is left for
            // the next one, so every run gets an empty corridor.
            HashSet<int> skip = new HashSet<int>();
            bool empty = false;
            for (int attempt = 0; attempt < 6 && !empty; attempt++)
            {
                if (!r.Require(FindPlace(f1, skip, out labX, out labY), "lab place found")) yield break;
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append("  F1=").Append(Name(f1)).Append(" F2=").Append(Name(f2))
                    .Append(" R=").Append(Name(rival)).Append('\n');
                WriteState();
                int[] deleted = new int[1];
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted, ring: SimHashes.SuperInsulator);
                // Solids displaced out of the walls can settle inside; a second pass clears them.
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
            int solid = 0;
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                    if (!Grid.Element[L(x, y)].IsGas) solid++;
            if (!r.Require(solid == 0, "the corridor is all air", solid + " cells not gas")) yield break;
            int plants = ClearWildPlants(labX, labY, LabW, LabH);
            if (plants > 0) o.Append("  removed ").Append(plants).Append(" wild plants from the corridor\n");
            for (int i = 0; i < ChairNames.Length; i++) objs[ChairNames[i]] = Build("BeachChair", L(ChairX[i], 1), o, ChairNames[i]);
            for (int i = 0; i < TableNames.Length; i++) objs[TableNames[i]] = Build("DiningTable", L(TableX[i], 1), o, TableNames[i]);
            foreach (MinionIdentity m in new[] { f1, f2, rival })
            {
                SetSchedule(m, false);
                Teleport(m, StartX);
            }
            yield return RunFor(3f);
            Room room = Game.Instance.roomProber.GetCavityForCell(L(10, 2))?.room;
            r.Check(room == null || room.roomType == Db.Get().RoomTypes.Neutral, "the corridor is no built room (no same-room share)",
                room == null ? "none" : room.roomType.Id);
            r.Check(objs.Values.All(g => g != null), "every chair and table built");
            r.Check(ChairNames.All(n => objs[n].GetComponent<Operational>().IsOperational), "every chair operational");
        }

        /// <summary>
        /// Fresh oxygen in every open cell. Three Duplicants breathing in the sealed corridor leave carbon dioxide on its
        /// floor within minutes, and a Duplicant in an unsafe cell runs MoveToSafety instead of choosing a chair, so
        /// each choice starts in clean air at room temperature.
        /// </summary>
        private static void FreshAir()
        {
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                {
                    int c = L(x, y);
                    if (!Grid.Solid[c] && Grid.Element[c].IsGas)
                        SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                }
        }

        private static int Co2Cells()
        {
            int n = 0;
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                    if (Grid.Element[L(x, y)].id == SimHashes.CarbonDioxide) n++;
            return n;
        }

        private static bool FindPlace(MinionIdentity d, HashSet<int> skip, out int x0, out int y0)
        {
            int world = d.GetMyWorldId();
            Vector2I c = Grid.PosToXY(d.transform.position);
            WorldContainer wc = ClusterManager.Instance.GetWorld(world);
            List<Vector2I> list = new List<Vector2I>();
            for (int y = (int)wc.minimumBounds.y + 4; y <= (int)wc.maximumBounds.y - 4 - LabH; y += 2)
                for (int x = (int)wc.minimumBounds.x + 4; x <= (int)wc.maximumBounds.x - 4 - LabW; x += 2)
                    list.Add(new Vector2I(x, y));
            list.Sort((p, q) => (Math.Abs(p.x - c.x) + Math.Abs(p.y - c.y)).CompareTo(Math.Abs(q.x - c.x) + Math.Abs(q.y - c.y)));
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

        // ---- Schedules and ties ----

        private static Schedule FindOrAdd(string name, ScheduleGroup group)
        {
            Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
            if (s != null) return s;
            s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name);
            for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
            return s;
        }

        /// <summary>All-Recreation (relax) or all-Work (wait) schedule; the Duplicant's own schedule is noted the first time.</summary>
        private static void SetSchedule(MinionIdentity m, bool relax)
        {
            Schedulable s = m.GetComponent<Schedulable>();
            Schedule now = ScheduleManager.Instance.GetSchedule(s);
            Schedule want = relax ? FindOrAdd("AffinityRelax", Db.Get().ScheduleGroups.Recreation) : FindOrAdd("AffinityWait", Db.Get().ScheduleGroups.Worktime);
            if (now == want) return;
            if (now != null && !now.name.StartsWith("Affinity"))
                File.AppendAllText(StateFile + ".schedules", DupeKey(m) + "|" + now.name + "\n");
            now?.Unassign(s);
            want.Assign(s);
        }

        private static void SetTie(MinionIdentity x, MinionIdentity y, Tie tie)
        {
            SocialLedger l = SocialLedger.Instance;
            l.AddMoment(x, y, MomentKind.SharedBreak);
            PairData p = l.Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            p.Tie = tie;
            // Keep the bond where the tie holds, so the ledger's own update does not undo it during the test.
            float bond = tie == Tie.Partner ? 80f : tie == Tie.BestFriend ? 65f : tie == Tie.Friend ? 55f : tie == Tie.Rival ? -55f : 0f;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.SharedBreak, Value = bond - p.Compatibility * Tuning.CompatibilityWeight, Start = SocialLedger.Now });
        }

        private static void ClearTies()
        {
            foreach (MinionIdentity x in new[] { f1, f2, rival })
                foreach (MinionIdentity y in new[] { f1, f2, rival })
                    if (x != y && SocialLedger.IdOf(x) < SocialLedger.IdOf(y)) SetTie(x, y, Tie.None);
        }

        // ---- Relax ----

        private static void Teleport(MinionIdentity m, int x)
        {
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPosCBC(L(x, 1), Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().UpdateProbe(true);
        }

        private static GameObject RelaxTarget(MinionIdentity m)
        {
            Chore c = m.GetComponent<ChoreDriver>().GetCurrentChore();
            return c != null && c.choreType == Db.Get().ChoreTypes.Relax ? c.gameObject : null;
        }

        private static string ChairOf(GameObject go)
        {
            if (go == null) return "none";
            foreach (KeyValuePair<string, GameObject> kv in objs) if (kv.Value == go) return kv.Key;
            return go.name;
        }

        private static void Release(MinionIdentity m)
        {
            SetSchedule(m, false);
            m.GetComponent<ChoreDriver>().StopChore();
        }

        private static void Fresh(MinionIdentity m)
        {
            FillDupe(m);
            Effects fx = m.GetComponent<Effects>();
            BeachChair chair = objs["A"].GetComponent<BeachChair>();
            foreach (string id in new[] { chair.trackingEffect, chair.specificEffectLit, chair.specificEffectUnlit })
                if (!string.IsNullOrEmpty(id) && fx.HasEffect(id)) fx.Remove(id);
        }

        /// <summary>
        /// Puts the Duplicant at <paramref name="x"/>, lets him relax and returns the chair he chose. The choice counts
        /// only when it was made from where he was put: one made elsewhere (another chore such as MoveToSafety walked
        /// him off first) is noted and made again, once.
        /// </summary>
        private static IEnumerator Choose(MinionIdentity m, int x, string[] result, StringBuilder o)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Release(m);
                Fresh(m);
                FreshAir();
                Teleport(m, x);
                yield return RunFor(0.5f);
                Teleport(m, x);
                SetSchedule(m, true);
                bool[] ok = new bool[1];
                int[] from = { -1 };
                yield return RunUntil(() =>
                {
                    if (RelaxTarget(m) == null) return false;
                    from[0] = Grid.PosToXY(m.transform.position).x - labX;
                    return true;
                }, 30f, ok);
                result[0] = ChairOf(RelaxTarget(m));
                o.Append("  ").Append(Name(m)).Append(" from x").Append(x).Append(" -> ").Append(result[0]);
                if (!ok[0]) o.Append(" (no Relax chore in 30 s: ").Append(Doing(m)).Append(')');
                bool inPlace = ok[0] && Math.Abs(from[0] - x) <= 1;
                if (ok[0] && !inPlace) o.Append(" (chosen at x").Append(from[0]).Append(", not where he was put)");
                o.Append('\n');
                if (inPlace) yield break;
            }
        }

        private static void Enable(string chair, bool on) => objs[chair].GetComponent<BuildingEnabledButton>().IsEnabled = on;

        private static IEnumerator Relax(StringBuilder o, Report r)
        {
            if (!r.Require(f1 != null && f2 != null && rival != null && objs.Count > 0, "lab and Duplicants found (setup)")) yield break;
            string[] got = new string[1];
            foreach (MinionIdentity m in new[] { f1, f2, rival }) Release(m);
            ClearTies();
            foreach (string c in ChairNames) Enable(c, true);
            yield return RunFor(1f);

            o.Append("  -- no ties\n");
            yield return Choose(f2, StartX, got, o);
            r.Equal("A", got[0], "no ties: F2 takes the nearest chair");
            Release(f2);
            yield return Choose(rival, 28, got, o);
            r.Equal("C", got[0], "no ties: R from x28 takes the nearest chair");
            Release(rival);

            o.Append("  -- friends\n");
            SetTie(f1, f2, Tie.Friend);
            yield return Choose(f1, 21, got, o);
            r.Equal("B", got[0], "F1 settles on B");
            yield return Choose(f2, StartX, got, o);
            r.Equal("C", got[0], "friend: F2 walks 21 cells farther to sit beside F1");
            Release(f2);

            o.Append("  -- rival\n");
            SetTie(f1, rival, Tie.Rival);
            yield return Choose(rival, 28, got, o);
            r.Check(got[0] != "C" && got[0] != "none", "rival: R avoids the chair beside F1", got[0]);
            Release(rival);
            Release(f1);
            SetTie(f1, rival, Tie.None);

            o.Append("  -- cap\n");
            Enable("B", false);
            Enable("C", false);
            yield return RunFor(1f);
            yield return Choose(f1, 41, got, o);
            r.Equal("E", got[0], "F1 settles on E");
            yield return Choose(f2, StartX, got, o);
            r.Equal("A", got[0], "friend: F2 does not walk 41 cells farther (cap 30)");
            Release(f2);
            SetTie(f1, f2, Tie.Partner);
            yield return Choose(f2, StartX, got, o);
            r.Equal("F", got[0], "partner: F2 walks 41 cells farther (cap 50)");
            Release(f2);
            Release(f1);

            o.Append("  -- best friends\n");
            SetTie(f1, f2, Tie.BestFriend);
            Enable("B", true);
            Enable("C", true);
            yield return RunFor(1f);
            yield return Choose(f1, 21, got, o);
            r.Equal("B", got[0], "F1 settles on B");
            yield return Choose(f2, StartX, got, o);
            r.Equal("C", got[0], "best friend: F2 walks 21 cells farther to sit beside F1");
            Release(f2);
            Release(f1);

            o.Append("  -- heading there\n");
            SetTie(f1, f2, Tie.Friend);
            Enable("A", false);
            yield return RunFor(1f);
            yield return Choose(f1, StartX, got, o);
            r.Equal("B", got[0], "with A off, F1 heads from the start to B");
            int f1x = Grid.PosToXY(f1.transform.position).x - labX;
            Enable("A", true);
            yield return Choose(f2, StartX, got, o);
            int f1xNow = Grid.PosToXY(f1.transform.position).x - labX;
            o.Append("  F1 at x").Append(f1x).Append(" then x").Append(f1xNow).Append(" while F2 chose\n");
            r.Check(f1xNow < 20 && RelaxTarget(f1) == objs["B"], "F1 still on his way to B when F2 chooses", "x" + f1xNow + " " + Doing(f1));
            r.Equal("C", got[0], "friend heading to B: F2 takes C, not A");
            Release(f2);
            Release(f1);

            o.Append("  -- side by side\n");
            SetTie(f1, f2, Tie.Friend);
            Enable("B", true);
            Enable("C", true);
            yield return RunFor(1f);
            yield return Choose(f1, 21, got, o);
            yield return Choose(f2, StartX, got, o);
            r.Equal("C", got[0], "friend again: F2 beside F1");
            bool[] ok = new bool[1];
            yield return RunUntil(() => Working(f1) && Working(f2), 60f, ok);
            r.Check(ok[0], "both relaxing on their chairs", Doing(f1) + " / " + Doing(f2));
        }

        private static bool Working(MinionIdentity m) => m.GetComponent<WorkerBase>().GetWorkable() != null;

        private static string Doing(MinionIdentity m)
        {
            Workable w = m.GetComponent<WorkerBase>().GetWorkable();
            return Name(m) + ": " + (m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType?.Id ?? "none") + " on " + (w == null ? "nothing" : ChairOf(w.gameObject));
        }

        // ---- Meals ----

        private static void Meals(StringBuilder o, Report r)
        {
            if (!r.Require(f1 != null && f2 != null && rival != null && objs.Count > 0, "lab and Duplicants found (setup)")) return;
            foreach (MinionIdentity m in new[] { f1, f2, rival }) Release(m);
            Teleport(f2, StartX);
            Teleport(rival, StartX);
            ClearTies();
            Reservable Res(string t) => objs[t].GetComponent<Reservable>();
            void ClearSeats() { foreach (string t in TableNames) Res(t).ClearReservation(); }
            string Pick(MinionIdentity m)
            {
                Assignable a = EatChore.StatesInstance.GetPreferredMessStation(m.gameObject);
                string name = a == null ? "none" : ChairOf(a.gameObject);
                o.Append("  ").Append(Name(m)).Append(" -> ").Append(name).Append('\n');
                return name;
            }

            ClearSeats();
            r.Equal("T1", Pick(f2), "no reservations: the game's first seat");
            SetTie(f1, f2, Tie.Friend);
            Res("T2").Reserve(f1.gameObject);
            r.Equal("T3", Pick(f2), "friend on T2: F2 takes T3 beside him");
            ClearSeats();
            Res("T5").Reserve(f1.gameObject);
            r.Equal("T1", Pick(f2), "friend on T5: T6 is beyond the cap, F2 keeps T1");
            SetTie(f1, f2, Tie.BestFriend);
            r.Equal("T6", Pick(f2), "best friend on T5: F2 takes T6 (within 40 cells)");
            SetTie(f1, f2, Tie.Partner);
            r.Equal("T6", Pick(f2), "partner on T5: F2 takes T6");
            ClearSeats();
            SetTie(f1, f2, Tie.None);
            SetTie(f1, rival, Tie.Rival);
            Res("T1").Reserve(f1.gameObject);
            string got = Pick(rival);
            r.Check(got != "T1" && got != "none", "rival on T1: R takes another seat", got);
            ClearSeats();
            Res("T5").Reserve(f1.gameObject);
            r.Equal("T1", Pick(rival), "rival on T5, far away: R keeps T1");
            ClearSeats();
            SetTie(f1, rival, Tie.None);
        }

        private static string SeatOf(MinionIdentity m)
        {
            foreach (string t in TableNames)
                if (objs[t].GetComponent<Reservable>().ReservedBy == m.gameObject) return t;
            return "none";
        }

        private static IEnumerator Dine(StringBuilder o, Report r)
        {
            if (!r.Require(f1 != null && f2 != null && objs.Count > 0, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { f1, f2, rival }) Release(m);
            ClearTies();
            SetTie(f1, f2, Tie.Friend);
            foreach (string c in ChairNames) Enable(c, false);
            Enable("T1", false);
            foreach (string t in TableNames) objs[t].GetComponent<Reservable>().ClearReservation();
            Spawn("FieldRation", L(StartX, 1));
            Spawn("FieldRation", L(StartX + 1, 1));
            FreshAir();
            yield return RunFor(1f);
            bool[] ok = new bool[1];
            foreach (MinionIdentity m in new[] { f1, f2 })
            {
                Teleport(m, StartX);
                FillDupe(m);
                AmountInstance kcal = m.GetAmounts().Get(Db.Get().Amounts.Calories);
                kcal.SetValue(kcal.GetMax() * 0.3f);
                SetSchedule(m, true);
                yield return RunUntil(() => SeatOf(m) != "none", 60f, ok);
                o.Append("  ").Append(Name(m)).Append(" reserved ").Append(SeatOf(m)).Append(" (").Append(Doing(m)).Append(")\n");
            }
            r.Equal("T2", SeatOf(f1), "F1 takes T2 (T1 off)");
            r.Equal("T3", SeatOf(f2), "friend: F2 takes T3 beside F1");
            bool AtTable(MinionIdentity m, string t) => Working(m) && Math.Abs(Grid.PosToXY(m.transform.position).x - labX - TableX[Array.IndexOf(TableNames, t)]) <= 1;
            yield return RunUntil(() => AtTable(f1, "T2") && AtTable(f2, "T3"), 90f, ok);
            r.Check(ok[0], "both eating at their tables", Doing(f1) + " / " + Doing(f2));
            yield return RunFor(2f);
            Vector3 c0 = Grid.CellToPosCCC(L(31, 2), Grid.SceneLayer.Move);
            Kit.Deselect();
            CameraController.Instance.SnapTo(new Vector3(c0.x + 0.5f, c0.y, CameraController.Instance.transform.position.z), 4f);
            yield return Kit.RealSeconds(1f);
            Kit.Pause();
            Enable("T1", true);
            foreach (string c in ChairNames) Enable(c, true);
        }

        // ---- Performance ----

        private static long relaxTicks, relaxCalls, seatTicks, seatCalls;
        [ThreadStatic] private static long startTicks;

        private static void TimeStart() => startTicks = System.Diagnostics.Stopwatch.GetTimestamp();

        private static void RelaxEnd() { relaxTicks += System.Diagnostics.Stopwatch.GetTimestamp() - startTicks; relaxCalls++; }

        private static void SeatEnd() { seatTicks += System.Diagnostics.Stopwatch.GetTimestamp() - startTicks; seatCalls++; }

        private static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        private static IEnumerator Perf(StringBuilder o, Report r)
        {
            if (!r.Require(f1 != null && objs.Count > 0, "lab found (setup)")) yield break;
            int printed = 0;
            while (Kit.Dupes().Count < 40 && printed < 40)
            {
                MinionStartingStats stats = new MinionStartingStats(GameTags.Minions.Models.Standard, false);
                stats.Deliver(Grid.CellToPosCBC(L(StartX + 2 + printed, 1), Grid.SceneLayer.Move));
                printed++;
            }
            yield return RunFor(1f);
            List<MinionIdentity> all = Kit.Dupes().Where(m => m.GetMyWorldId() == f1.GetMyWorldId()).OrderBy(m => m.GetProperName()).ToList();
            o.Append("  printed ").Append(printed).Append(", ").Append(all.Count).Append(" Duplicants on this world\n");
            if (!r.Require(all.Count >= 40, "40 Duplicants on the lab's world", all.Count.ToString())) yield break;
            all = all.Take(40).ToList();
            int ties = 0;
            for (int i = 0; i < all.Count; i++)
            {
                MinionIdentity m = all[i];
                if (i % 2 == 0) { SetTie(m, all[i + 1], Tie.Partner); ties++; }
                SetTie(m, all[(i + 2) % all.Count], Tie.Friend); ties++;
                if (i % 4 == 0) { SetTie(m, all[(i + 5) % all.Count], Tie.BestFriend); ties++; }
                if (i % 3 == 0) { SetTie(m, all[(i + 7) % all.Count], Tie.Rival); ties++; }
            }
            o.Append("  ").Append(ties).Append(" ties set\n");
            int x = StartX;
            foreach (MinionIdentity m in all)
            {
                FillDupe(m);
                SetSchedule(m, true);
                Teleport(m, x);
                x = x >= LabW - 4 ? StartX : x + 1;
            }
            foreach (string c in ChairNames) Enable(c, true);

            HarmonyLib.Harmony harmony = new HarmonyLib.Harmony("DupeLife.AffinityPerf");
            HarmonyLib.HarmonyMethod start = new HarmonyLib.HarmonyMethod(typeof(AffinityTest), nameof(TimeStart));
            System.Reflection.MethodInfo relaxCost = HarmonyLib.AccessTools.Method(typeof(Affinity), "RelaxCost");
            System.Reflection.MethodInfo seat = HarmonyLib.AccessTools.Method(typeof(Affinity), "GetPreferredMessStation_Postfix");
            relaxTicks = relaxCalls = seatTicks = seatCalls = 0;
            float frames = 0f, realStart = Time.realtimeSinceStartup;
            try
            {
                harmony.Patch(relaxCost, prefix: start, postfix: new HarmonyLib.HarmonyMethod(typeof(AffinityTest), nameof(RelaxEnd)));
                harmony.Patch(seat, prefix: start, postfix: new HarmonyLib.HarmonyMethod(typeof(AffinityTest), nameof(SeatEnd)));
                int frame0 = Time.frameCount;
                float game0 = GameClock.Instance.GetTime();
                yield return RunFor(60f, 3, FreshAir);
                frames = Time.frameCount - frame0;
                float gameSec = GameClock.Instance.GetTime() - game0;
                float realSec = Time.realtimeSinceStartup - realStart;
                int relaxing = all.Count(m => RelaxTarget(m) != null);
                o.Append("  ").Append(K(gameSec)).Append(" game s in ").Append(K(realSec)).Append(" real s, ").Append(frames).Append(" frames; ")
                    .Append(relaxing).Append(" relaxing at the end\n");
                o.Append("  Relax-chore cost: ").Append(relaxCalls).Append(" calls, ").Append(Ms(relaxTicks).ToString("0.###")).Append(" ms total, ")
                    .Append((Ms(relaxTicks) * 1000.0 / Math.Max(1, relaxCalls)).ToString("0.###")).Append(" us a call, ")
                    .Append((Ms(relaxTicks) / Math.Max(1f, frames)).ToString("0.####")).Append(" ms a frame, ")
                    .Append((Ms(relaxTicks) / Math.Max(0.001f, gameSec)).ToString("0.###")).Append(" ms a game second\n");
                o.Append("  Seat choice: ").Append(seatCalls).Append(" calls, ").Append(Ms(seatTicks).ToString("0.###")).Append(" ms total\n");
                r.Check(relaxCalls > 0, "the Relax-chore cost ran", relaxCalls.ToString());
                r.Check(Ms(relaxTicks) / Math.Max(1f, frames) < 0.1, "the Relax-chore cost stays under 0.1 ms a frame",
                    (Ms(relaxTicks) / Math.Max(1f, frames)).ToString("0.####"));
            }
            finally
            {
                harmony.UnpatchAll("DupeLife.AffinityPerf");
            }

            // Direct calls: every Duplicant against every chair's Relax chore.
            HashSet<GameObject> chairs = new HashSet<GameObject>(ChairNames.Select(c => objs[c]));
            List<Chore> chores = new List<Chore>();
            foreach (ChoreProvider provider in chairs.Select(c => c.GetComponent<ChoreProvider>()).Append(GlobalChoreProvider.Instance))
            {
                if (provider == null) continue;
                foreach (List<Chore> list in provider.choreWorldMap.Values)
                    foreach (Chore ch in list)
                        if (ch != null && ch.choreType == Db.Get().ChoreTypes.Relax && chairs.Contains(ch.gameObject) && !chores.Contains(ch)) chores.Add(ch);
            }
            if (!r.Require(chores.Count > 0, "the chairs' Relax chores")) yield break;
            Chore.Precondition.Context[] contexts = new Chore.Precondition.Context[all.Count * chores.Count];
            int n = 0;
            foreach (MinionIdentity m in all)
                foreach (Chore ch in chores)
                    contexts[n++] = new Chore.Precondition.Context(ch, m.GetComponent<ChoreConsumer>().consumerState, false);
            const int Calls = 200000;
            for (int i = 0; i < 1000; i++) Affinity.RelaxCost(ref contexts[i % n], null);
            // Bytes allocated by this thread only (Mono has the counter; the .NET Framework reference assembly does not show it).
            System.Reflection.MethodInfo threadBytes = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes);
            long Allocated() => threadBytes != null ? (long)threadBytes.Invoke(null, null) : GC.GetTotalMemory(false);
            long mem0 = Allocated();
            int gc0 = GC.CollectionCount(0);
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < Calls; i++) Affinity.RelaxCost(ref contexts[i % n], null);
            sw.Stop();
            long mem1 = Allocated();
            int gcs = GC.CollectionCount(0) - gc0;
            // The counter call itself allocates a little (boxing the result): measured with no work between.
            long baseline = Allocated();
            baseline = Allocated() - baseline;
            long bytes = mem1 - mem0 - baseline;
            double us = sw.Elapsed.TotalMilliseconds * 1000.0 / Calls;
            o.Append("  direct: ").Append(Calls).Append(" calls over ").Append(n).Append(" Duplicant-chair pairs, ")
                .Append(us.ToString("0.###")).Append(" us a call, ").Append(bytes).Append(" bytes allocated (")
                .Append(threadBytes != null ? "this thread" : "whole heap").Append("), ").Append(gcs).Append(" collections\n");
            r.Check(us < 20.0, "a cost call takes under 20 us", us.ToString("0.###"));
            r.Check(bytes < 8192, "the cost calls allocate nothing (under 8 KB over 200 000 calls: Mono counts in thread-local blocks of about 4 KB, and the smallest object is 16 bytes)", bytes + " bytes");
            foreach (MinionIdentity m in all) Release(m);
        }

        private static void Diag(StringBuilder o)
        {
            StringBuilder row = new StringBuilder();
            for (int y = LabH - 1; y >= 0; y--)
            {
                row.Clear().Append("  y").Append(y).Append(' ');
                for (int x = 0; x < LabW; x++)
                {
                    int c = L(x, y);
                    row.Append(Grid.Solid[c] ? '#' : Grid.Objects[c, (int)ObjectLayer.Building] != null ? 'b' : Grid.Element[c].id == SimHashes.CarbonDioxide ? 'c' : Grid.Element[c].id == SimHashes.Oxygen ? '.' : Grid.Element[c].IsGas ? 'g' : '~');
                }
                o.Append(row).Append('\n');
            }
            o.Append("  carbon dioxide cells: ").Append(Co2Cells()).Append('\n');
            o.Append("  floor K:");
            for (int x = 1; x < LabW - 1; x += 4) o.Append(' ').Append(x).Append('=').Append(Grid.Temperature[L(x, 1)].ToString("F0"));
            o.Append("  rock outside K: ").Append(Grid.Temperature[L(-2, 2)].ToString("F0")).Append(" / ").Append(Grid.Temperature[L(LabW + 1, 2)].ToString("F0"));
            foreach (MinionIdentity m in new[] { f1, f2, rival })
            {
                int mc = Grid.PosToCell(m);
                o.Append("\n  ").Append(Name(m)).Append(" cell safe flags ").Append(SafeCellQuery.GetFlags(mc, m.GetComponent<MinionBrain>()));
            }
            o.Append('\n');
            HashSet<GameObject> seen = new HashSet<GameObject>();
            for (int y = 0; y < LabH; y++)
                for (int x = 0; x < LabW; x++)
                {
                    GameObject b = Grid.Objects[L(x, y), (int)ObjectLayer.Building];
                    if (b != null && seen.Add(b))
                        o.Append("  ").Append(ChairOf(b)).Append(" at ").Append(x).Append(',').Append(y).Append(" (").Append(b.name).Append(")\n");
                }
            foreach (MinionIdentity m in new[] { f1, f2, rival })
            {
                Vector2I xy = Grid.PosToXY(m.transform.position);
                o.Append("  ").Append(Name(m)).Append(" at ").Append(xy.x - labX).Append(',').Append(xy.y - labY).Append(' ').Append(Doing(m));
                foreach (string c in ChairNames)
                    o.Append(' ').Append(c).Append('=').Append(m.GetComponent<Navigator>().GetNavigationCost(objs[c].GetComponent<Workable>()));
                o.Append('\n');
            }
        }

        private static IEnumerator View()
        {
            Kit.Deselect();
            Vector3 c = Grid.CellToPosCCC(L(24, 2), Grid.SceneLayer.Move);
            CameraController.Instance.SnapTo(new Vector3(c.x + 0.5f, c.y, CameraController.Instance.transform.position.z), 5f);
            yield return Kit.RealSeconds(1f);
        }

        private static void Cleanup(StringBuilder o)
        {
            if (f1 != null && f2 != null && rival != null) ClearTies();
            string file = StateFile + ".schedules";
            if (File.Exists(file))
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] v = line.Split('|');
                    MinionIdentity m = DupeByKey(v[0]);
                    Schedule old = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == v[1]);
                    if (m == null || old == null) continue;
                    Schedulable s = m.GetComponent<Schedulable>();
                    ScheduleManager.Instance.GetSchedule(s)?.Unassign(s);
                    old.Assign(s);
                }
                File.Delete(file);
            }
            foreach (Schedule s in ScheduleManager.Instance.GetSchedules().Where(x => x.name.StartsWith("Affinity")).ToList())
                ScheduleManager.Instance.DeleteSchedule(s);
            o.Append("  schedules restored\n");
            RestoreLife("AffinityTest", o);
        }
    }
}
