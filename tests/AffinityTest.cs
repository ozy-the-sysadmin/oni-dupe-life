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
//            - ends with F1 and F2 (friends) relaxing side by side on B and C for the screenshot
//   meals    EatChore.StatesInstance.GetPreferredMessStation for F2 at the start with seats reserved by hand:
//            none reserved: the game's first seat (T1); friend on T2: T3; friend on T5: T1 (T6 beyond the cap);
//            partner on T5: T6; rival on T1 (for R): not T1
//   view     camera on chairs B and C, close zoom
//   diag     the corridor's cells (# solid, b building, . oxygen, c carbon dioxide), its buildings and each Duplicant's path cost to every chair
//   cleanup  ties back to none, schedules back, the test schedules deleted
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
            List<MinionIdentity> d = Kit.Dupes();
            f1 = d.FirstOrDefault(m => m.GetProperName() == v[2]);
            f2 = d.FirstOrDefault(m => m.GetProperName() == v[3]);
            rival = d.FirstOrDefault(m => m.GetProperName() == v[4]);
        }

        private static void WriteState() => File.WriteAllText(StateFile, labX + "|" + labY + "|" + Name(f1) + "|" + Name(f2) + "|" + Name(rival));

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
            // Fits sees nothing at some world-gen sites that hold Gravitas buildings or wild plants (found inside the
            // corridor after carving); such a site is left for the next one, so every run gets an empty corridor.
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
                List<string> foreign = Foreign();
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
            int plants = ClearForeign();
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

        /// <summary>World-gen buildings (Gravitas facilities, tiles) in the lab or its walls, apart from wild plants.</summary>
        private static List<string> Foreign()
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 0; y < LabH; y++)
                for (int x = 0; x < LabW; x++)
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                    {
                        if (l == (int)ObjectLayer.Pickupables) continue;
                        GameObject b = Grid.Objects[L(x, y), l];
                        if (b != null && !b.HasTag(GameTags.Plant) && !b.name.StartsWith("ExteriorWall") && b.GetComponent<MinionIdentity>() == null) found.Add(b);
                    }
            return found.Select(b => b.name).Distinct().ToList();
        }

        /// <summary>Wild plants left inside the carved corridor (Fits does not see them either) are destroyed.</summary>
        private static int ClearForeign()
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                {
                    GameObject b = Grid.Objects[L(x, y), (int)ObjectLayer.Building];
                    if (b != null && b.HasTag(GameTags.Plant)) found.Add(b);
                }
            foreach (GameObject b in found) Util.KDestroyGameObject(b);
            return found.Count;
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
                File.AppendAllText(StateFile + ".schedules", Name(m) + "|" + now.name + "\n");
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
            float bond = tie == Tie.Partner ? 80f : tie == Tie.Friend ? 55f : tie == Tie.Rival ? -55f : 0f;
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
            SetTie(f1, f2, Tie.Partner);
            r.Equal("T6", Pick(f2), "partner on T5: F2 takes T6");
            ClearSeats();
            SetTie(f1, f2, Tie.None);
            SetTie(f1, rival, Tie.Rival);
            Res("T1").Reserve(f1.gameObject);
            string got = Pick(rival);
            r.Check(got != "T1" && got != "none", "rival on T1: R takes another seat", got);
            ClearSeats();
            SetTie(f1, rival, Tie.None);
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
                    MinionIdentity m = Kit.Dupes().FirstOrDefault(x => x.GetProperName() == v[0]);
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
        }
    }
}
