// Shared Comfy Bed (milestone P1), run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background -Save B5_E1_SO.sav
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.SharedBedTest.Run "setup;sleep;view;save:SharedBed_P1" -Background
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.TestLab.Load SharedBed_P1 -Background
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.SharedBedTest.Run "restored" -Background
// Steps (';'-separated):
//   setup          carve a sealed 10x7 lab near the colony (a site holding world-gen objects is skipped), one Comfy
//                  Bed and two crown mouldings: a Private Bedroom
//   sleep          two Duplicants (first two non-Bionic by name): A owns the bed, B its second side; an all-sleep
//                  schedule until both sleep; checks both sleep on that bed at once, on opposite halves, and both get
//                  the Private Bedroom effects
//   view           camera on the bed, close zoom (then `oniprobe.ps1 send screenshot`)
//   wake           their schedules back
//   save:<name>    pause and save to ToolkitTest\<name>.sav; the bed's cell and both names go to the state folder
//   restored       after loading that save: side B's owner and side A's owner are back
//   pillow         second pillow shown while side B is owned, gone when it is not; side B's icon is the bed's
//   skin:<id>      apply a Comfy Bed skin (BuildingFacade id, "default" for none) and report whether a second pillow shows
//   disable        disable the bed: side B stops being operational and B leaves it; enable it again
//   deconstruct    destroy the bed: side B is gone and B owns no bed
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Places;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class SharedBedTest
    {
        private const int LabW = 10, LabH = 7;
        private static readonly int[][] Interiors = { new[] { 1, 1, 8, 5 } };
        private static string StateFile => Path.Combine(Kit.StateDir, "sharedbed.txt");
        private static int labX, labY;
        private static GameObject bed;
        private static MinionIdentity a, b;
        private static Schedule testSchedule;
        private static readonly Dictionary<MinionIdentity, Schedule> oldSchedules = new Dictionary<MinionIdentity, Schedule>();

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("SharedBed " + arg, o);
            Restore();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                try
                {
                    switch (p[0])
                    {
                        case "setup": e = Setup(o, r); break;
                        case "sleep": e = Sleep(o, r); break;
                        case "view": e = View(); break;
                        case "wake": Wake(); break;
                        case "save": Save(p[1], o, r); break;
                        case "restored": Restored(o, r); break;
                        case "pillow": e = Pillow(o, r); break;
                        case "skin": e = Skin(p[1], o, r); break;
                        case "disable": e = Disable(o, r); break;
                        case "deconstruct": e = Deconstruct(o, r); break;
                        default: r.Check(false, "known step " + p[0]); break;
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

        private static List<MinionIdentity> Sleepers() => Kit.Dupes()
            .Where(m => !m.HasTag(GameTags.Minions.Models.Bionic))
            .OrderBy(m => m.GetProperName()).ToList();

        /// <summary>The lab origin, the bed and the two sleepers, from statics or the state file (statics do not survive between runs).</summary>
        private static void Restore()
        {
            if (!File.Exists(StateFile)) return;
            string[] v = File.ReadAllText(StateFile).Trim().Split('|');
            labX = int.Parse(v[0]);
            labY = int.Parse(v[1]);
            bed = Grid.Objects[L(4, 1), (int)ObjectLayer.Building];
            a = Kit.Dupes().FirstOrDefault(m => m.GetProperName() == v[2]);
            b = Kit.Dupes().FirstOrDefault(m => m.GetProperName() == v[3]);
        }

        private static void WriteState() => File.WriteAllText(StateFile,
            labX + "|" + labY + "|" + (a == null ? "" : a.GetProperName()) + "|" + (b == null ? "" : b.GetProperName()));

        // ---- Lab ----

        private static IEnumerator Setup(StringBuilder o, Report r)
        {
            MinionIdentity d = Sleepers().First();
            // A site that holds world-gen objects after carving (TestLab.ForeignObjects, tests/LabSites.cs) is left for
            // the next one, so the room is exactly what the test builds.
            HashSet<int> skip = new HashSet<int>();
            bool empty = false;
            for (int attempt = 0; attempt < 6 && !empty; attempt++)
            {
                if (!r.Require(FindPlace(d, skip, out labX, out labY), "lab place found")) yield break;
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append('\n');
                int[] deleted = new int[1];
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted);
                List<string> foreign = ForeignObjects(labX, labY, LabW, LabH);
                empty = foreign.Count == 0;
                if (!empty)
                {
                    o.Append("  site holds ").Append(string.Join(", ", foreign)).Append(": next site\n");
                    skip.Add(Grid.XYToCell(labX, labY));
                }
            }
            if (!r.Require(empty, "an empty site within 6 tries")) yield break;
            int plants = ClearWildPlants(labX, labY, LabW, LabH);
            if (plants > 0) o.Append("  removed ").Append(plants).Append(" wild plants from the lab\n");
            bed = Build("LuxuryBed", L(4, 1), o, "4,1");
            Build("CrownMoulding", L(2, 5), o, "2,5");
            Build("CrownMoulding", L(7, 5), o, "7,5");
            WriteState();
            yield return RunFor(2f);
            Room room = RoomAt();
            o.Append("  room ").Append(room == null ? "none" : room.roomType.Id + " cells=" + room.cavity.NumCells).Append('\n');
            r.Check(bed != null && bed.GetComponent<SharedBed>() != null, "the Comfy Bed has a second side");
            r.Check(room != null && room.roomType == Db.Get().RoomTypes.PrivateBedroom, "the room is a Private Bedroom",
                "got " + (room == null ? "none" : room.roomType.Id));
        }

        private static Room RoomAt() => Game.Instance.roomProber.GetCavityForCell(L(4, 3))?.room;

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

        // ---- Sleep ----

        private static IEnumerator Sleep(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null, "bed built (setup)")) yield break;
            List<MinionIdentity> d = Sleepers();
            if (!r.Require(d.Count >= 2, "two non-Bionic Duplicants")) yield break;
            a = d[0];
            b = d[1];
            WriteState();
            SharedBed shared = bed.GetComponent<SharedBed>();
            bed.GetComponent<Assignable>().Assign(a);
            shared.SideB.Assign(b);
            r.Check(bed.GetComponent<Assignable>().IsAssignedTo(a), "A owns the bed", a.GetProperName());
            r.Check(shared.SideB.IsAssignedTo(b), "B owns side B", b.GetProperName());
            r.Check(a.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == bed.GetComponent<Assignable>(), "A's bed slot holds the bed");
            r.Check(b.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == shared.SideB, "B's bed slot holds side B");

            testSchedule = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, "SharedBedTest");
            for (int i = 0; i < testSchedule.GetBlocks().Count; i++) testSchedule.SetBlockGroup(i, Db.Get().ScheduleGroups.Sleep);
            foreach (MinionIdentity m in new[] { a, b })
            {
                Schedulable s = m.GetComponent<Schedulable>();
                Schedule old = ScheduleManager.Instance.GetSchedule(s);
                oldSchedules[m] = old;
                old?.Unassign(s);
                testSchedule.Assign(s);
                m.transform.SetPosition(Grid.CellToPosCBC(L(7, 1), Grid.SceneLayer.Move));
                FillDupe(m);
                m.GetAmounts().Get(Db.Get().Amounts.Stamina).SetValue(20f);
            }
            bool[] ok = new bool[1];
            yield return RunUntil(() => SleepsOn(a, bed) && SleepsOn(b, shared.SideB.gameObject), 240f, ok, null, 3);
            r.Check(ok[0], "both in a SleepChore on that bed at the same time", Doing(a) + " / " + Doing(b));
            yield return RunFor(6f);
            r.Check(SleepsOn(a, bed) && SleepsOn(b, shared.SideB.gameObject), "both still asleep there 6 s later", Doing(a) + " / " + Doing(b));

            KBatchedAnimController ka = a.GetComponent<KBatchedAnimController>(), kb = b.GetComponent<KBatchedAnimController>();
            Vector3 origin = Grid.CellToPosCBC(L(4, 1), Grid.SceneLayer.Move);
            float ax = ka.PositionIncludingOffset.x - origin.x, bx = kb.PositionIncludingOffset.x - origin.x;
            bool aLeft = a.GetComponent<Facing>().GetFacing(), bLeft = b.GetComponent<Facing>().GetFacing();
            o.Append("  A anim x ").Append(K(ax)).Append(aLeft ? " facing left" : " facing right")
                .Append(", B anim x ").Append(K(bx)).Append(bLeft ? " facing left" : " facing right").Append(" (from the origin cell centre)\n");
            r.Near(shared.SideAOffset.x, ax, 0.02f, "A drawn at side A's spot");
            r.Near(shared.SideBOffset.x, bx, 0.02f, "B drawn at side B's spot");
            r.Check(aLeft != bLeft, "they face opposite ways (heads at opposite ends)");

            Room room = RoomAt();
            r.Check(room != null && room.roomType == Db.Get().RoomTypes.PrivateBedroom, "still a Private Bedroom with two owners",
                "got " + (room == null ? "none" : room.roomType.Id));
            foreach (MinionIdentity m in new[] { a, b })
            {
                Effects fx = m.GetComponent<Effects>();
                string who = m == a ? "A" : "B";
                r.Check(fx.HasEffect("RoomPrivateBedroom"), who + " has the Private Bedroom effect");
                r.Check(fx.HasEffect("BedroomStamina"), who + " has the Private Bedroom stamina effect");
                r.Check(fx.HasEffect("LuxuryBedStamina"), who + " has the Comfy Bed stamina effect");
            }
        }

        private static bool SleepsOn(MinionIdentity m, GameObject spot)
        {
            Chore chore = m.GetComponent<ChoreDriver>().GetCurrentChore();
            Workable w = m.GetComponent<WorkerBase>().GetWorkable();
            return chore is SleepChore && w != null && w.gameObject == spot && w is Sleepable;
        }

        private static string Doing(MinionIdentity m)
        {
            Chore chore = m.GetComponent<ChoreDriver>().GetCurrentChore();
            Workable w = m.GetComponent<WorkerBase>().GetWorkable();
            return m.GetProperName() + ": " + (chore?.choreType?.Id ?? "none") + " on " + (w == null ? "nothing" : w.name + "/" + w.GetType().Name);
        }

        private static IEnumerator View()
        {
            Kit.Deselect();
            Vector3 c = Grid.CellToPosCCC(L(4, 2), Grid.SceneLayer.Move);
            CameraController.Instance.SnapTo(new Vector3(c.x + 0.5f, c.y, CameraController.Instance.transform.position.z), 4f);
            yield return Kit.RealSeconds(1f);
        }

        private static void Wake()
        {
            foreach (KeyValuePair<MinionIdentity, Schedule> kv in oldSchedules)
            {
                Schedulable s = kv.Key.GetComponent<Schedulable>();
                testSchedule?.Unassign(s);
                kv.Value?.Assign(s);
            }
            oldSchedules.Clear();
            if (testSchedule != null) ScheduleManager.Instance.DeleteSchedule(testSchedule);
            testSchedule = null;
        }

        // ---- Save and load ----

        private static void Save(string name, StringBuilder o, Report r)
        {
            Kit.Pause();
            string path = Kit.SaveDir + name + ".sav";
            SaveLoader.Instance.Save(path, false, false);
            r.Check(File.Exists(path), "saved " + name + ".sav");
        }

        private static void Restored(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && a != null && b != null, "bed and both Duplicants found after the load")) return;
            SharedBed shared = bed.GetComponent<SharedBed>();
            if (!r.Require(shared != null && shared.SideB != null, "the loaded bed has its second side")) return;
            o.Append("  side B owner: ").Append(shared.SideB.assignee == null ? "none" : shared.SideB.assignee.GetProperName()).Append('\n');
            r.Check(shared.SideB.IsAssignedTo(b), "side B's owner restored", "want " + b.GetProperName());
            r.Check(b.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == shared.SideB, "B's bed slot holds side B again");
            r.Check(bed.GetComponent<Assignable>().IsAssignedTo(a), "side A's owner kept", "want " + a.GetProperName());
        }

        private static bool HasPillow() => bed.GetComponent<SharedBedPillow>().pillow != null;

        private static IEnumerator Pillow(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && b != null, "bed and B found")) yield break;
            Ownable sideB = bed.GetComponent<SharedBed>().SideB;
            r.Check(HasPillow(), "second pillow shown while side B is owned");
            sideB.Unassign();
            yield return Kit.Frames(3);
            r.Check(!HasPillow(), "no second pillow once side B is free");
            sideB.Assign(b);
            yield return Kit.Frames(3);
            r.Check(HasPillow(), "second pillow back when side B is owned again");
            Tuple<Sprite, Color> icon = Def.GetUISprite(sideB.gameObject);
            Tuple<Sprite, Color> bedIcon = Def.GetUISprite(bed);
            r.Check(icon.first != null && icon.first == bedIcon.first, "side B's icon is the bed's", icon.first == null ? "none" : icon.first.name);
        }

        private static IEnumerator Skin(string id, StringBuilder o, Report r)
        {
            if (!r.Require(bed != null, "bed found")) yield break;
            BuildingFacade facade = bed.GetComponent<BuildingFacade>();
            if (id == "default") facade.ApplyDefaultFacade();
            else facade.ApplyBuildingFacade(Db.GetBuildingFacades().Get(id));
            yield return Kit.Frames(5);
            o.Append("  skin ").Append(id).Append(": ").Append(bed.GetComponent<KBatchedAnimController>().AnimFiles[0].name)
                .Append(HasPillow() ? ", second pillow shown" : ", no second pillow").Append('\n');
            SharedBed shared = bed.GetComponent<SharedBed>();
            if (a != null && b != null && SleepsOn(a, bed) && SleepsOn(b, shared.SideB.gameObject))
            {
                float x0 = Grid.CellToPosCBC(L(4, 1), Grid.SceneLayer.Move).x;
                r.Near(shared.SideAOffset.x, a.GetComponent<KBatchedAnimController>().PositionIncludingOffset.x - x0, 0.02f, "A moved to the skin's spacing");
                r.Near(shared.SideBOffset.x, b.GetComponent<KBatchedAnimController>().PositionIncludingOffset.x - x0, 0.02f, "B moved to the skin's spacing");
            }
            SharedBedPillow p = bed.GetComponent<SharedBedPillow>();
            if (p.pillow != null)
                r.Check(p.pillow.AnimFiles[0] == bed.GetComponent<KBatchedAnimController>().AnimFiles[0], "the pillow uses the skin's kanim");
            yield return View();
        }

        private static IEnumerator Disable(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && b != null, "bed and B found")) yield break;
            GameObject sideB = bed.GetComponent<SharedBed>().SideB.gameObject;
            BuildingEnabledButton button = bed.GetComponent<BuildingEnabledButton>();
            button.IsEnabled = false;
            yield return RunFor(8f);
            r.Check(!sideB.GetComponent<Operational>().IsOperational, "side B not operational while the bed is disabled");
            r.Check(!SleepsOn(b, sideB), "B does not sleep on a disabled bed", Doing(b));
            button.IsEnabled = true;
            yield return RunFor(2f);
            r.Check(sideB.GetComponent<Operational>().IsOperational, "side B operational again");
        }

        private static IEnumerator Deconstruct(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && b != null, "bed and B found")) yield break;
            GameObject sideB = bed.GetComponent<SharedBed>().SideB.gameObject;
            bed.GetComponent<Deconstructable>().ForceDestroyAndGetMaterials();
            yield return RunFor(1f);
            r.Check(sideB == null, "side B removed with the bed");
            r.Check(b.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == null, "B owns no bed after the bed is gone");
        }
    }
}
