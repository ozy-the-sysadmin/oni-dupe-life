// Shared Comfy Bed (milestone P1), run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background -Save B5_E1_SO.sav
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.SharedBedTest.Run "setup;sleep;view;save:SharedBed_P1" -Background
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.TestLab.Load SharedBed_P1 -Background
//   oniprobe.ps1 test tests\SharedBedTest.cs OniTests.SharedBedTest.Run "restored" -Background
// In the full suite (tests/README.md): "setup;sleep", then "ending", then "gate;bionic;pillow;disable;deconstruct;wake;cleanup".
// Steps (';'-separated):
//   setup          carve a sealed 10x7 lab near the colony (a site holding world-gen objects is skipped), one Comfy
//                  Bed and two crown mouldings: a Private Bedroom
//   sleep          two Duplicants (first two non-Bionic by name) made partners, their Dupe Life records fresh (no
//                  Thriving or perks left by an earlier test): A owns the bed, B its second side; an
//                  all-sleep schedule until both sleep; checks both sleep on that bed at once, on opposite halves, both
//                  get the Private Bedroom effects (vanilla, nothing more) and "slept beside my partner" is in their day
//   gate           side B only for A's partner: a third Duplicant C is refused (with the reason in the assign screen's
//                  tooltip), never auto-assigned, side A not auto-assigned to C while B is owned; the "Second sleeper"
//                  button shows only while A has a partner (or side B is owned); with no owner on side A nobody may
//                  take side B; ends with A on the bed and B on side B, both awake
//   assignview     selects side B through the "Second sleeper" button: the assign screen lists B as eligible and every
//                  other Duplicant greyed out ("Ineligible"); left open for a screenshot
//   ending         (after sleep, in its own run: sleep can take minutes) partnership ends while B is awake: side B freed within seconds; while B sleeps on side B: kept until
//                  B is up, then freed; side A's owner freed: B moves over to side A; side A given to a non-partner:
//                  side B freed; ends as after gate
//   bionic         a Bionic Duplicant (one in the save, else one printed into the lab) made A's partner and given side B:
//                  defragments on side B at side B's spot, facing left; then back to no tie and no bed
//   view           camera on the bed, close zoom (then `oniprobe.ps1 send screenshot`)
//   wake           their schedules back
//   save:<name>    pause and save to ToolkitTest\<name>.sav; the bed's cell and both Duplicants go to the state folder
//   restored       after loading that save: side B's owner and side A's owner are back
//   pillow         second pillow shown while side B is owned, gone when it is not; side B's icon is the bed's
//   skin:<id>      apply a Comfy Bed skin (BuildingFacade id, "default" for none) and report whether a second pillow shows
//   disable        disable the bed: side B stops being operational and B leaves it; enable it again
//   deconstruct    destroy the bed: side B is gone and B owns no bed
//   cleanup        Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Life;
using DupeLife.Places;
using DupeLife.Social;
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
            SaveLife("SharedBedTest", o, arg);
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
                        case "keep": break;
                        case "cleanup": RestoreLife("SharedBedTest", o); break;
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
                        case "gate": e = Gate(o, r); break;
                        case "assignview": e = AssignView(o, r); break;
                        case "ending": e = Ending(o, r); break;
                        case "bionic": e = Bionic(o, r); break;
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
            a = DupeByKey(v[2]);
            b = DupeByKey(v[3]);
        }

        private static void WriteState() => File.WriteAllText(StateFile,
            labX + "|" + labY + "|" + DupeKey(a) + "|" + DupeKey(b));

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
            // An earlier test may have left either Thriving or holding perks: the "no Dupe Life effect" checks need fresh records.
            ResetLife(a, b);
            SharedBed shared = bed.GetComponent<SharedBed>();
            SetTie(a, b, Tie.Partner);
            Reassign(bed.GetComponent<Ownable>(), a);
            Reassign(shared.SideB, b);
            r.Check(bed.GetComponent<Assignable>().IsAssignedTo(a), "A owns the bed", a.GetProperName());
            r.Check(shared.SideB.IsAssignedTo(b), "B owns side B", b.GetProperName());
            r.Check(a.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == bed.GetComponent<Assignable>(), "A's bed slot holds the bed");
            r.Check(b.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) == shared.SideB, "B's bed slot holds side B");

            Wake();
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
                r.Check(!fx.effects.Any(x => x.effect.Id.StartsWith("DupeLife")),
                    who + " has no Dupe Life effect (nothing added to morale)");
                LifeRecord rec = LifeRecord.Of(m);
                if (LifeRecord.Running && rec != null)
                    r.Check(rec.Met(LifeEvent.SleptBesidePartner), who + "'s day has \"slept beside my partner\" (Company)");
            }
        }

        // ---- Partners only ----

        private static void SetTie(MinionIdentity x, MinionIdentity y, Tie tie)
        {
            SocialLedger l = SocialLedger.Instance;
            l.AddMoment(x, y, MomentKind.SharedBreak);
            PairData p = l.Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            // Any partner either of them has elsewhere ends first (one partner each).
            if (tie == Tie.Partner)
                foreach (PairData other in l.Pairs)
                    if (other != p && other.Tie == Tie.Partner && (other.Involves(p.A) || other.Involves(p.B))) Hold(other, Tie.Friend);
            Hold(p, tie);
        }

        /// <summary>Sets the tie and a bond where it holds, so the ledger's own update keeps it during the test.</summary>
        private static void Hold(PairData p, Tie tie)
        {
            p.Tie = tie;
            float bond = tie == Tie.Partner ? 80f : tie == Tie.Friend ? 40f : tie == Tie.Rival ? -55f : 0f;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.SharedBreak, Value = bond - p.Compatibility * Tuning.CompatibilityWeight, Start = SocialLedger.Now });
        }

        private static MinionAssignablesProxy Proxy(MinionIdentity m) => m.assignableProxy.Get();

        private static MinionIdentity Third() => Sleepers().FirstOrDefault(m => m != a && m != b);

        private static bool MenuHasSecondSleeper()
        {
            List<KeyValuePair<KIconButtonMenu.ButtonInfo, float>> buttons = Game.Instance.userMenu.buttons;
            buttons.Clear();
            bed.Trigger((int)GameHashes.RefreshUserMenu);
            bool found = buttons.Any(x => x.Key.text == DupeLife.Text.SharedBedSecondSleeper);
            buttons.Clear();
            return found;
        }

        private static IEnumerator Gate(StringBuilder o, Report r)
        {
            MinionIdentity c = Third();
            if (!r.Require(bed != null && a != null && b != null && c != null, "bed, A, B and a third Duplicant C")) yield break;
            SharedBed shared = bed.GetComponent<SharedBed>();
            Ownable sideA = bed.GetComponent<Ownable>(), sideB = shared.SideB;
            o.Append("  C = ").Append(c.GetProperName()).Append('\n');
            Wake();
            SetTie(a, b, Tie.Partner);
            SetTie(a, c, Tie.None);
            SetTie(b, c, Tie.None);
            sideA.Assign(a);
            sideB.Assign(b);
            yield return RunFor(2f);
            r.Check(sideB.IsAssignedTo(b), "partner B keeps side B");
            r.Check(shared.MaySleepOnSideB(Proxy(b)), "B may sleep on side B");
            r.Check(!sideB.CanAssignTo(Proxy(c)), "C may not take side B");
            string tip = shared.SideBTooltip(Proxy(c).GetComponent<Ownables>());
            o.Append("  C's tooltip: ").Append(tip).Append('\n');
            r.Check(tip.Contains(c.GetProperName()) && tip.Contains(a.GetProperName()), "C's row says why (names C and A)", tip);
            r.Check(!sideB.CanAutoAssignTo(Proxy(b)), "side B is never auto-assigned, even to the partner");
            r.Check(!sideA.CanAutoAssignTo(Proxy(c)), "side A not auto-assigned to C while B owns side B");
            r.Check(MenuHasSecondSleeper(), "Second sleeper button shown (A has a partner)");
            sideB.Assign(c);
            r.Check(sideB.IsAssignedTo(b), "assigning C does nothing");

            SetTie(a, b, Tie.Friend);
            yield return RunFor(2f);
            r.Check(!sideB.IsAssigned(), "B, now only a friend and awake, loses side B within 2 s");
            r.Check(!MenuHasSecondSleeper(), "no Second sleeper button while A has no partner");
            r.Check(!sideB.CanAssignTo(Proxy(b)), "B may not take side B as a friend");
            SetTie(a, b, Tie.Partner);
            sideA.Unassign();
            r.Check(!sideB.CanAssignTo(Proxy(b)), "nobody may take side B while side A has no owner");
            r.Check(!MenuHasSecondSleeper(), "no Second sleeper button while side A has no owner");
            string tipNone = shared.SideBTooltip(Proxy(b).GetComponent<Ownables>());
            r.Check(!string.IsNullOrEmpty(tipNone), "the row says to assign the first sleeper first", tipNone);
            sideA.Assign(a);
            sideB.Assign(b);
            yield return RunFor(2f);
            r.Check(sideA.IsAssignedTo(a) && sideB.IsAssignedTo(b), "A on side A and B on side B again");
            r.Check(MenuHasSecondSleeper(), "Second sleeper button back");
        }

        private static IEnumerator AssignView(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && a != null && b != null, "bed, A and B")) yield break;
            Ownable sideB = bed.GetComponent<SharedBed>().SideB;
            Kit.Select(bed);
            yield return Kit.Frames(5);
            List<KeyValuePair<KIconButtonMenu.ButtonInfo, float>> buttons = Game.Instance.userMenu.buttons;
            buttons.Clear();
            bed.Trigger((int)GameHashes.RefreshUserMenu);
            KIconButtonMenu.ButtonInfo button = buttons.Select(x => x.Key).FirstOrDefault(x => x.text == DupeLife.Text.SharedBedSecondSleeper);
            buttons.Clear();
            if (!r.Require(button != null, "Second sleeper button")) yield break;
            button.onClick();
            yield return Kit.Frames(10);
            r.Check(Kit.Selected == sideB.gameObject, "side B selected");
            AssignableSideScreen screen = Kit.SideScreen<AssignableSideScreen>();
            if (!r.Require(screen != null && screen.targetAssignable == sideB, "the assign screen shows side B")) yield break;
            int eligible = 0, greyed = 0;
            foreach (KeyValuePair<IAssignableIdentity, AssignableSideScreenRow> kv in screen.identityRowMap)
            {
                AssignableSideScreenRow.AssignableState state = kv.Value.currentState;
                o.Append("  row ").Append(kv.Key.GetProperName()).Append(": ").Append(state).Append('\n');
                if (state == AssignableSideScreenRow.AssignableState.Disabled) greyed++; else eligible++;
                if (kv.Key == (IAssignableIdentity)Proxy(b))
                    r.Check(state == AssignableSideScreenRow.AssignableState.Selected, "B's row is the assigned one");
                else
                    r.Check(state == AssignableSideScreenRow.AssignableState.Disabled, kv.Key.GetProperName() + "'s row greyed out");
            }
            r.Equal(1, eligible, "one eligible row");
            Transform first = screen.rowGroup.transform.childCount > 0 ? screen.rowGroup.transform.GetChild(0) : null;
            r.Check(first != null && first.GetComponent<AssignableSideScreenRow>().targetIdentity == (IAssignableIdentity)Proxy(b), "B's row listed first");
            Vector3 c = Grid.CellToPosCCC(L(4, 2), Grid.SceneLayer.Move);
            CameraController.Instance.SnapTo(new Vector3(c.x + 0.5f, c.y, CameraController.Instance.transform.position.z), 5f);
            yield return Kit.RealSeconds(1f);
        }

        private static bool OnSideB(MinionIdentity m, SharedBed shared)
        {
            Workable w = m.GetComponent<WorkerBase>().GetWorkable();
            return w != null && w.gameObject == shared.SideB.gameObject;
        }

        /// <summary>Gives a bed to someone else the way the assign screen does: unassign, then assign.</summary>
        private static void Reassign(Ownable side, MinionIdentity m)
        {
            side.Unassign();
            side.Assign(m);
        }

        private static IEnumerator Ending(StringBuilder o, Report r)
        {
            MinionIdentity c = Third();
            if (!r.Require(bed != null && a != null && b != null && c != null, "bed, A, B and C")) yield break;
            SharedBed shared = bed.GetComponent<SharedBed>();
            Ownable sideA = bed.GetComponent<Ownable>(), sideB = shared.SideB;
            o.Append("  -- ends while B sleeps\n");
            testSchedule ??= ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == "SharedBedTest");
            bool[] ok = new bool[1];
            yield return RunUntil(() => OnSideB(b, shared), 30f, ok, null, 3);
            if (!r.Require(ok[0] && testSchedule != null, "B asleep on side B (run the sleep step first)", Doing(b))) yield break;
            SetTie(a, b, Tie.Friend);
            yield return RunFor(5f);
            r.Check(sideB.IsAssignedTo(b) && OnSideB(b, shared), "B keeps side B while asleep on it", Doing(b));
            for (int i = 0; i < testSchedule.GetBlocks().Count; i++) testSchedule.SetBlockGroup(i, Db.Get().ScheduleGroups.Worktime);
            foreach (MinionIdentity m in new[] { a, b }) m.GetAmounts().Get(Db.Get().Amounts.Stamina).SetValue(100f);
            yield return RunUntil(() => !OnSideB(b, shared), 60f, ok);
            r.Check(ok[0], "B gets up when the schedule says work", Doing(b));
            yield return RunFor(2f);
            r.Check(!sideB.IsAssigned(), "side B freed once B is up");
            r.Check(sideA.IsAssignedTo(a), "A keeps side A");
            // The rest runs awake, on the all-work test schedule.

            o.Append("  -- side A freed\n");
            SetTie(a, b, Tie.Partner);
            sideB.Assign(b);
            yield return RunFor(1f);
            sideA.Unassign();
            yield return RunFor(2f);
            r.Check(sideA.IsAssignedTo(b) && !sideB.IsAssigned(), "B moves over to side A", sideA.assignee?.GetProperName() ?? "none");

            o.Append("  -- side A to a non-partner\n");
            Reassign(sideA, a);
            sideB.Assign(b);
            yield return RunFor(1f);
            r.Check(sideB.IsAssignedTo(b), "B on side B again", "A=" + (sideA.assignee?.GetProperName() ?? "none") + " B=" + (sideB.assignee?.GetProperName() ?? "none")
                + " may=" + shared.MaySleepOnSideB(Proxy(b)) + " can=" + sideB.CanAssignTo(Proxy(b)));
            Reassign(sideA, c);
            yield return RunFor(2f);
            r.Check(sideA.IsAssignedTo(c) && !sideB.IsAssigned(), "side A given to C: B loses side B");
            r.Check(b.GetSoleOwner().GetAssignable(Db.Get().AssignableSlots.Bed) != sideB, "B's bed slot no longer holds side B");

            Reassign(sideA, a);
            sideB.Assign(b);
            yield return RunFor(1f);
            r.Check(sideA.IsAssignedTo(a) && sideB.IsAssignedTo(b), "A and B back");
            Wake();
        }

        private static IEnumerator Bionic(StringBuilder o, Report r)
        {
            if (!r.Require(bed != null && a != null, "bed and A")) yield break;
            if (!DlcManager.IsContentSubscribed(DlcManager.DLC3_ID))
            {
                o.Append("  Bionic Booster Pack not active: nothing to check\n");
                yield break;
            }
            MinionIdentity bionic = Kit.Dupes().Where(m => m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).FirstOrDefault();
            if (bionic == null)
            {
                // None in the save: print one into the lab, as the Printing Pod would.
                GameObject printed = new MinionStartingStats(GameTags.Minions.Models.Bionic, false).Deliver(Grid.CellToPosCBC(L(7, 1), Grid.SceneLayer.Move));
                yield return RunFor(8f);
                bionic = printed != null ? printed.GetComponent<MinionIdentity>() : null;
                o.Append("  printed a Bionic Duplicant\n");
            }
            if (!r.Require(bionic != null, "a Bionic Duplicant")) yield break;
            o.Append("  Bionic: ").Append(bionic.GetProperName()).Append('\n');
            SharedBed shared = bed.GetComponent<SharedBed>();
            Ownable sideA = bed.GetComponent<Ownable>(), sideB = shared.SideB;
            Wake();
            SetTie(a, bionic, Tie.Partner);
            sideA.Assign(a);
            sideB.Assign(bionic);
            r.Check(sideB.IsAssignedTo(bionic), "the Bionic partner owns side B");
            DefragmentationZone zone = sideB.GetComponent<DefragmentationZone>();
            r.Check(zone != null, "side B has a defragmentation spot");
            testSchedule = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, "SharedBedTest");
            for (int i = 0; i < testSchedule.GetBlocks().Count; i++) testSchedule.SetBlockGroup(i, Db.Get().ScheduleGroups.Sleep);
            Schedulable s = bionic.GetComponent<Schedulable>();
            Schedule old = ScheduleManager.Instance.GetSchedule(s);
            oldSchedules[bionic] = old;
            old?.Unassign(s);
            testSchedule.Assign(s);
            bionic.transform.SetPosition(Grid.CellToPosCBC(L(7, 1), Grid.SceneLayer.Move));
            bool[] ok = new bool[1];
            yield return RunUntil(() => { Workable w = bionic.GetComponent<WorkerBase>().GetWorkable(); return w != null && w == zone; }, 180f, ok, null, 3);
            Workable now = bionic.GetComponent<WorkerBase>().GetWorkable();
            r.Check(ok[0], "the Bionic defragments on side B",
                (bionic.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType?.Id ?? "none") + " on " + (now == null ? "nothing" : now.name + "/" + now.GetType().Name));
            if (ok[0])
            {
                yield return RunFor(3f);
                float x0 = Grid.CellToPosCBC(L(4, 1), Grid.SceneLayer.Move).x;
                float bx = bionic.GetComponent<KBatchedAnimController>().PositionIncludingOffset.x - x0;
                o.Append("  Bionic anim x ").Append(K(bx)).Append('\n');
                r.Near(shared.SideBOffset.x, bx, 0.02f, "drawn at side B's spot");
                r.Check(bionic.GetComponent<Facing>().GetFacing(), "facing left");
                yield return View();
            }
            Wake();
            sideB.Unassign();
            SetTie(a, bionic, Tie.None);
            if (b != null)
            {
                SetTie(a, b, Tie.Partner);
                sideB.Assign(b);
            }
            yield return RunFor(1f);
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
            // A later run has lost the noted schedules: Duplicants left on the test schedule go back to the first one.
            testSchedule ??= ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == "SharedBedTest");
            Schedule fallback = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name != "SharedBedTest");
            foreach (MinionIdentity m in Kit.Dupes())
                if (!oldSchedules.ContainsKey(m) && testSchedule != null && ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>()) == testSchedule)
                    oldSchedules[m] = fallback;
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
