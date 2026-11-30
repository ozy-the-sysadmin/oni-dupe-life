// Planned events (milestone M11), run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   test tests\PartyTest.cs  arg "setup;plan;bake", "tiers;party;end", "berry", "berrytiers;berryparty",
//   "orders;nodlc", "memorial;cleanup"
// (six calls, each well within the harness's 120 s per test call; every step prints its real time). A step that plans
// its own events first removes any plan, cake, regular party or party bonus an earlier step or run left (one that failed
// or timed out), so a failure does not carry over.
// and for screenshots (also at scale 1.35 and in a 1280x800 session):
//   arg "setup;posecalendar;showcolony"  then screenshot;  arg "showplan"  then screenshot;
//   arg "setup;plan;bake", then "tiers;partynow"  then screenshot (a party in progress)
// On a small save, setup prints Duplicants up to four, and "memorial" prints one more to die: do not save afterwards.
// Steps (';'-separated):
//   setup       a sealed Recreation Room (20x7 with walls: a Beach Chair and a Crown Moulding) at the first empty site;
//               the first four non-Bionic Duplicants by name (A, B, C, D) inside on an all-Work schedule with every
//               chore group allowed; A and B friends, C and D partners, their Dupe Life records fresh; no plans; 40
//               Mush Bars on the floor
//   plan        the calendar's first day opens "Plan an event" for today; Party in this room is planned through the
//               window ("Plan it"); opened again it shows that party ("Save", "Call off"); a dinner for C and D two
//               cycles on is planned and called off again through the window
//   bake        the cake appears in the room, the four fetch the Mush Bars and bake two tiers in work time
//   tiers       (after bake) the third tier: the cake holds 30 kg of Mush Bars and the floor 10
//   party       on an all-Recreation schedule: the cake is lit, party spots come out, guests chat and dance (Partying),
//               all four come; each came once: "Went to a party" in their day, which feeds Company (A follows Company
//               for the test), the game's RecentlyPartied (no morale in it); no Dupe Life or Socialized morale modifier on
//               anyone; a second party within 5 cycles gives no second bonus
//   end         the day closes: the cake is eaten (its Mush Bars gone, none dropped), the plan is gone, the chronicle says
//               "· 4 came"; a celebration for A asks A and B (friends), not C
//   berry       the kinds of cake: Mush, Berry, Dusk Cap and Frost exist (Bog Jelly with Spaced Out); with 15 Bristle
//               Berries on the floor and 10 Mush Bars, "any available" means a Berry cake; a party planned with the
//               Berry cake through the window places one (its own art, named) and two tiers are baked
//   berrytiers  (after berry) the third tier: 15 berries in it, no Mush Bars
//   berryparty  (after berry) C, whose favourite meal is Bristle Berry, also gets the liked-food event when coming to
//               that party; the party ends, its berries eaten
//   orders      (a colony younger than a year has its clock moved past it first) print days Off hides them from the
//               calendar, Friends shows them; a regular party every 5 cycles is planned 5 cycles on, its baking shown the cycle before; C and D's partnership is 50 cycles old today:
//               the anniversary order plans their dinner; eating in the same room counts for both; the day closes with
//               a chronicle line; anniversaries Off plans none
//   nodlc       without the Frosty Planet Pack (forced: LifePlanner.CakeArtForTest): a party planned today waits, inert
//               (no cake placed, not put off when the day closes); no regular party is planned; no "Cycles to party"
//               figure and no regular-party order; the calendar hides the party; the plan window offers only Dinner and
//               does not open the hidden party; the print-day, anniversary and memorial orders stay. With the art back,
//               the party's cake is placed.
//   memorial    a Grave in the room; a Duplicant E printed into it, A's friend, dies: a memorial for E waits for the
//               grave with A as guest; E is buried; on downtime A mourns at the grave: "Remembered a friend", the
//               chronicle says "Memorial for E"
//   berrynow    a Berry cake party today: the cake placed, camera on it, paused
//   pose:<kind>[:<zoom>]  three cakes of a kind (Mush, Berry, Mushroom, Frost, Jelly) in the room: just placed,
//               mid-bake (third tier), lit; each drawn with the kind's kanim (Klei's for Mush) and that kanim's
//               512 x 512 texture; camera on them at that orthographic size (default 6; smaller is closer), paused
//   showplan:<kind>  the plan window for the party in 4 cycles with that cake chosen
//   posecalendar  a party in 4 cycles (baker C, Berry cake), a dinner for C and D in 7, a regular party every 10, a memorial today
//   showcolony  the Colony life screen, paused;  showplan  the plan window for the party in 4 cycles
//   partynow    the party running (schedules on Recreation), camera on the room, paused
//   scale:<f>   the game's UI scale;  close  windows closed
//   cleanup     plans and orders back, schedules back, ties back to none; Dupe Life's state as before the test
//               (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Events;
using DupeLife.Life;
using DupeLife.Social;
using DupeLife.Ui;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class PartyTest
    {
        private const int LabW = 20, LabH = 7;
        private static readonly int[][] Interiors = { new[] { 1, 1, 18, 5 } };
        private static int labX, labY;
        private static MinionIdentity a, b, c, d;
        private static string StateFile => Path.Combine(Kit.StateDir, "party.txt");

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Party " + arg, o);
            SaveLife("PartyTest", o, arg);
            Restore();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                float stepStart = Time.realtimeSinceStartup;
                string[] p = step.Split(':');
                IEnumerator e = null;
                try
                {
                    switch (p[0])
                    {
                        case "setup": e = Setup(o, r); break;
                        case "plan": e = Plan(o, r); break;
                        case "bake": e = Bake(o, r); break;
                        case "tiers": e = Tiers(o, r); break;
                        case "party": e = Party(o, r, true); break;
                        case "partynow": e = Party(o, r, false); break;
                        case "end": e = End(o, r); break;
                        case "orders": e = Orders(o, r); break;
                        case "berry": e = Berry(o, r); break;
                        case "berrytiers": e = BerryTiers(o, r); break;
                        case "berryparty": e = BerryParty(o, r); break;
                        case "berrynow": e = BerryNow(o, r); break;
                        case "memorial": e = Memorial(o, r); break;
                        case "nodlc": e = NoDlc(o, r); break;
                        case "posecalendar": PoseCalendar(o, r); break;
                        case "showcolony": e = ShowColony(r); break;
                        case "showplan": e = ShowPlan(r, p.Length > 1 ? p[1] : null); break;
                        case "pose": e = Pose(o, r, p[1], p.Length > 2 ? float.Parse(p[2], CultureInfo.InvariantCulture) : 6f); break;
                        case "scale": e = Scale(p[1]); break;
                        case "close": e = Close(); break;
                        case "keep": break;
                        case "cleanup": Cleanup(o); break;
                        default: r.Check(false, "known step " + p[0]); break;
                    }
                }
                catch (Exception ex)
                {
                    r.Check(false, "step " + step, ex.ToString());
                }
                if (e != null)
                {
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
                o.Append("  (").Append(K(Time.realtimeSinceStartup - stepStart)).Append(" s real)\n");
            }
            r.Summary();
        }

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        private static string Name(MinionIdentity m) => m == null ? "" : m.GetProperName();

        private static void Restore()
        {
            if (!File.Exists(StateFile)) return;
            string[] v = File.ReadAllText(StateFile).Trim().Split('|');
            if (v.Length < 6) return;
            labX = int.Parse(v[0]);
            labY = int.Parse(v[1]);
            a = DupeByKey(v[2]);
            b = DupeByKey(v[3]);
            c = DupeByKey(v[4]);
            d = DupeByKey(v[5]);
        }

        private static void WriteState() => File.WriteAllText(StateFile, labX + "|" + labY + "|" + DupeKey(a) + "|" + DupeKey(b) + "|" + DupeKey(c) + "|" + DupeKey(d));

        private static IEnumerable<MinionIdentity> Four() => new[] { a, b, c, d }.Where(m => m != null);

        private static Room LabRoom() => Game.Instance.roomProber.GetCavityForCell(L(9, 2))?.room;

        private static LifePlanner Planner => LifePlanner.Instance;

        // ---- Lab ----

        private static IEnumerator Setup(StringBuilder o, Report r)
        {
            List<MinionIdentity> all = Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();
            // A small save: print more, as the Printing Pod would (not saved: do not save after this test).
            for (int i = all.Count; i < 4 && all.Count > 0; i++)
            {
                new MinionStartingStats(GameTags.Minions.Models.Standard, false).Deliver(all[0].transform.GetPosition());
            }
            if (all.Count < 4)
            {
                yield return Kit.Frames(10);
                all = Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();
            }
            if (!r.Require(all.Count >= 4, "four non-Bionic Duplicants", all.Count.ToString())) yield break;
            if (!r.Require(LifePlanner.Running && Planner != null, "the planner runs")) yield break;
            a = all[0];
            b = all[1];
            c = all[2];
            d = all[3];
            if (File.Exists(StateFile)) File.Delete(StateFile);
            HashSet<int> skip = new HashSet<int>();
            bool empty = false;
            for (int attempt = 0; attempt < 6 && !empty; attempt++)
            {
                if (!r.Require(FindPlace(a, skip, out labX, out labY), "lab place found")) yield break;
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append("  A=").Append(Name(a)).Append(" B=").Append(Name(b))
                    .Append(" C=").Append(Name(c)).Append(" D=").Append(Name(d)).Append('\n');
                WriteState();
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
            Build("BeachChair", L(3, 1), o, "chair");
            Build("CrownMoulding", L(10, 5), o, "moulding");
            GameObject bars = Spawn("MushBar", L(14, 1));
            bars.GetComponent<PrimaryElement>().Units = 40f;
            foreach (MinionIdentity m in Four())
            {
                SetSchedule(m, false);
                AllowAll(m);
                Teleport(m, 6 + Array.IndexOf(new[] { a, b, c, d }, m));
                FillDupe(m);
            }
            ClearTies();
            SetTie(a, b, Tie.Friend);
            SetTie(c, d, Tie.Partner);
            ResetLife(a, b, c, d);
            NoPlans();
            yield return RunFor(3f);
            Room room = LabRoom();
            r.Check(room != null && room.roomType == Db.Get().RoomTypes.RecRoom, "the lab is a Recreation Room", room == null ? "none" : room.roomType.Id);
            r.Equal(40f, MushBarsInLab(), "40 Mush Bars on the floor");
        }

        private static bool FindPlace(MinionIdentity m, HashSet<int> skip, out int x0, out int y0)
        {
            int world = m.GetMyWorldId();
            Vector2I at = Grid.PosToXY(m.transform.position);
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

        private static bool Fits(int x0, int y0, int world)
        {
            if (x0 < 10 || y0 < 10) return false;
            for (int y = y0 - 2; y < y0 + LabH + 2; y++)
                for (int x = x0 - 2; x < x0 + LabW + 2; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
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

        private static float MushBarsInLab()
        {
            float units = 0f;
            foreach (Pickupable pk in Components.Pickupables.Items)
            {
                if (pk == null || pk.storage != null || pk.PrefabID() != MushBarConfig.ID.ToTag()) continue;
                Grid.CellToXY(Grid.PosToCell(pk), out int x, out int y);
                if (x >= labX && x < labX + LabW && y >= labY && y < labY + LabH) units += pk.GetComponent<PrimaryElement>().Units;
            }
            return units;
        }

        private static void Teleport(MinionIdentity m, int x)
        {
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPosCBC(L(x, 1), Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().UpdateProbe(true);
        }

        private static void AllowAll(MinionIdentity m)
        {
            ChoreConsumer consumer = m.GetComponent<ChoreConsumer>();
            foreach (ChoreGroup g in Db.Get().ChoreGroups.resources)
            {
                if (!consumer.IsPermittedByUser(g))
                {
                    File.AppendAllText(StateFile + ".groups", DupeKey(m) + "|" + g.Id + "\n");
                    consumer.SetPermittedByUser(g, true);
                }
            }
        }

        private static Schedule FindOrAdd(string name, ScheduleGroup group)
        {
            Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
            if (s != null) return s;
            s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name);
            for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
            return s;
        }

        private static void SetSchedule(MinionIdentity m, bool fun)
        {
            Schedulable s = m.GetComponent<Schedulable>();
            Schedule now = ScheduleManager.Instance.GetSchedule(s);
            Schedule want = fun ? FindOrAdd("PartyFun", Db.Get().ScheduleGroups.Recreation) : FindOrAdd("PartyWork", Db.Get().ScheduleGroups.Worktime);
            if (now == want) return;
            if (now != null && !now.name.StartsWith("Party"))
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
            float bond = tie == Tie.Partner ? 80f : tie == Tie.BestFriend ? 65f : tie == Tie.Friend ? 55f : tie == Tie.Rival ? -55f : 0f;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.SharedBreak, Value = bond - p.Compatibility * Tuning.CompatibilityWeight, Start = SocialLedger.Now });
            PairData.TieVersion++;
        }

        private static void ClearTies()
        {
            MinionIdentity[] four = Four().ToArray();
            foreach (MinionIdentity x in four)
                foreach (MinionIdentity y in four)
                    if (x != y && SocialLedger.IdOf(x) < SocialLedger.IdOf(y)) SetTie(x, y, Tie.None);
        }

        // ---- Plan ----

        private static IEnumerator OpenColony()
        {
            Kit.Deselect();
            if (ColonyLifeScreen.Instance == null || !ColonyLifeScreen.Instance.gameObject.activeInHierarchy) ColonyLifeMenu.Open();
            yield return Kit.RealSeconds(1f);
            ColonyLifeScreen.Instance?.ShowPage(ColonyLifeScreen.Page.Overview);
            yield return Kit.Frames(3);
        }

        private static void Click(Component c) => c.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();

        private static IEnumerator Plan(StringBuilder o, Report r)
        {
            NoPlans();
            Planner.SetRegularEvery(0);
            yield return OpenColony();
            ColonyLifeScreen s = ColonyLifeScreen.Instance;
            if (!r.Require(s != null && s.gameObject.activeInHierarchy, "Colony life open")) yield break;
            int today = SocialLedger.Cycle;
            r.Check(s.days[1].Root.transform.Find("Add").gameObject.activeSelf, "an empty day shows +");
            Click(s.days[0].Root.transform);
            yield return Kit.Frames(5);
            PlanWindow w = PlanWindow.Current;
            if (!r.Require(w != null, "the first day opens Plan an event")) yield break;
            r.Equal(today, w.cycle, "for today");
            Room room = LabRoom();
            List<Room> rooms = LifePlanner.RecRooms();
            w.roomIndex = Math.Max(0, rooms.IndexOf(room));
            w.kind = EventKind.Party;
            w.Fill();
            List<string> texts = Kit.Texts(w.gameObject);
            o.Append("  window: ").Append(string.Join(" | ", texts.ToArray())).Append('\n');
            r.Check(texts.Any(t => t.StartsWith("Any available: Mush cake: 30 × ")), "the cake row: any available, now a Mush cake of 30 Mush Bars");
            r.Check(texts.Any(t => t.StartsWith("Everyone on break")), "who: everyone on break");
            r.Check(w.CanPlan, "can plan");
            w.Confirm();
            yield return Kit.Frames(3);
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            if (!r.Require(party != null, "a party planned")) yield break;
            r.Equal(today, party.Cycle, "today");
            r.Check(LifePlanner.RecRoomAt(party.Cell) == room, "in the lab");
            r.Equal(0, party.Baker, "any cook");
            s.Refresh();
            yield return Kit.Frames(2);
            r.Check(s.days[0].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text.StartsWith("Party")), "the calendar shows it today");
            r.Equal("Today", s.kpiParty.Number.text, "cycles to party: today");

            Click(s.days[0].Root.transform);
            yield return Kit.Frames(5);
            w = PlanWindow.Current;
            texts = Kit.Texts(w.gameObject);
            r.Check(texts.Contains("Save") && texts.Contains("Call off"), "opened again: Save and Call off");
            w.Deactivate();
            yield return Kit.Frames(3);

            Click(s.days[2].Root.transform);
            yield return Kit.Frames(5);
            w = PlanWindow.Current;
            w.kind = EventKind.Dinner;
            w.Fill();
            List<MinionIdentity> sorted = Kit.Dupes().OrderBy(m => m.GetProperName(), StringComparer.Ordinal).ToList();
            w.whoIndex = sorted.IndexOf(c);
            w.otherIndex = sorted.IndexOf(c);
            w.Fill();
            r.Check(!w.CanPlan, "a dinner needs two different Duplicants");
            w.otherIndex = sorted.IndexOf(d);
            w.Fill();
            w.Confirm();
            yield return Kit.Frames(3);
            PlannedEvent dinner = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Dinner && !x.Standing);
            r.Check(dinner != null && dinner.Cycle == today + 2 && dinner.Who == SocialLedger.IdOf(c) && dinner.Other == SocialLedger.IdOf(d), "a dinner for C and D in two cycles");
            s.Refresh();
            yield return Kit.Frames(2);
            r.Check(s.days[2].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text.Contains("dinner")), "the calendar shows the dinner");
            Click(s.days[2].Root.transform);
            yield return Kit.Frames(5);
            w = PlanWindow.Current;
            Click(w.transform.GetComponentsInChildren<LocText>(true).First(l => l.text == "Call off").transform.parent);
            yield return Kit.Frames(3);
            r.Check(Planner.Plans.All(x => x.Kind != EventKind.Dinner), "called off");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
        }

        // ---- Bake ----

        private static IEnumerator Bake(StringBuilder o, Report r)
        {
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            if (!r.Require(party != null, "a party planned")) yield break;
            foreach (MinionIdentity m in Four()) SetSchedule(m, false);
            yield return RunFor(3f);
            DupeLifeCake cake = Planner.CakeOf(party.Id);
            if (!r.Require(cake != null, "the cake is placed")) yield break;
            r.Check(LifePlanner.RecRoomAt(Grid.PosToCell(cake)) == LabRoom(), "in the lab");
            o.Append("  cake at ").Append(XY(Grid.PosToCell(cake), labX, labY)).Append('\n');
            bool[] ok = new bool[1];
            yield return BakeTo(cake, 2, o, ok);
            r.Check(ok[0] && cake != null, "the Mush Bars fetched and two tiers baked", cake == null ? "cake gone" : cake.TiersDone + " tiers");
        }

        /// <summary>Runs the game until the cake has <paramref name="tiers"/> tiers (3: ready), printing each tier's time.</summary>
        private static IEnumerator BakeTo(DupeLifeCake cake, int tiers, StringBuilder o, bool[] ok)
        {
            int lastTier = -1;
            yield return RunUntil(() => cake == null || (tiers >= 3 ? cake.Ready : cake.TiersDone >= tiers), 600f, ok, () =>
            {
                if (cake != null && cake.TiersDone != lastTier)
                {
                    lastTier = cake.TiersDone;
                    o.Append("  tier ").Append(lastTier).Append(" at ").Append(K(GameClock.Instance.GetTime())).Append('\n');
                }
                FreshAir();
            }, 3);
            ok[0] &= cake != null;
        }

        private static IEnumerator Tiers(StringBuilder o, Report r)
        {
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            DupeLifeCake cake = party != null ? Planner.CakeOf(party.Id) : null;
            if (!r.Require(cake != null, "a cake being baked (run the bake step first)")) yield break;
            bool[] ok = new bool[1];
            yield return BakeTo(cake, 3, o, ok);
            if (!r.Require(ok[0], "three tiers baked", cake == null ? "cake gone" : cake.TiersDone + " tiers")) yield break;
            Storage storage = cake.GetComponent<Storage>();
            r.Near(30f, storage.GetMassAvailable(MushBarConfig.ID.ToTag()), 0.01f, "the cake holds 30 kg of Mush Bars");
            r.Near(10f, MushBarsInLab(), 0.01f, "10 left on the floor");
        }

        // ---- Party ----

        private static IEnumerator Party(StringBuilder o, Report r, bool full)
        {
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            if (!r.Require(party != null, "a party planned")) yield break;
            DupeLifeCake cake = Planner.CakeOf(party.Id);
            if (!r.Require(cake != null && cake.Ready, "the cake is ready")) yield break;
            LifeRecord ra = LifeRecord.Of(a);
            if (ra != null) ra.FollowForTest(LifeTrack.Company, LifeTrack.Comfort);
            Dictionary<MinionIdentity, List<string>> moraleBefore = Four().ToDictionary(m => m, MoraleSources);
            foreach (MinionIdentity m in Four())
            {
                SetSchedule(m, true);
                FillDupe(m);
                m.GetComponent<Effects>().Remove(LifePlanner.RecentlyPartied);
                m.GetComponent<ChoreDriver>().StopChore();
            }
            int maxSpots = 0;
            bool partying = false, lit = false;
            bool[] ok = new bool[1];
            int want = full ? 4 : 2;
            yield return RunUntil(() => party.Came.Count >= want || Planner.Find(party.Id) == null, 400f, ok, () =>
            {
                maxSpots = Math.Max(maxSpots, Planner.SpotCount(party.Id));
                partying |= Four().Any(m => m.HasTag(GameTags.Partying));
                PartyCake.StatesInstance smi = cake != null ? cake.Smi : null;
                lit |= smi != null && smi.IsInsideState(smi.sm.party);
                FreshAir();
                foreach (MinionIdentity m in Four()) FillDupe(m);
            }, 2);
            o.Append("  came ").Append(party.Came.Count).Append(", spots up to ").Append(maxSpots).Append('\n');
            r.Check(party.Running, "the party runs");
            r.Check(lit, "the cake is lit");
            r.Check(maxSpots >= 2, "party spots come out", maxSpots.ToString());
            r.Check(partying, "guests party (chat and dance)");
            r.Check(ok[0], want + " guests came", party.Came.Count.ToString());
            if (!full)
            {
                // Leave the party going for the screenshot.
                Kit.Focus(cake.gameObject, 7f);
                yield return Kit.RealSeconds(0.5f);
                Kit.Pause();
                yield break;
            }
            foreach (MinionIdentity m in Four())
            {
                LifeRecord rec = LifeRecord.Of(m);
                r.Check(rec != null && rec.Met(LifeEvent.Partied), Name(m) + ": went to a party, in their day");
                r.Check(m.GetComponent<Effects>().HasEffect(LifePlanner.RecentlyPartied), Name(m) + ": RecentlyPartied");
            }
            r.Equal(LifeTrack.Company, LifeEvents.TrackOf(LifeEvent.Partied), "a party feeds Company");
            if (ra != null) r.Check(ra.TodayGain(LifeTrack.Company) > 0f, "A's Company gains today", K(ra.TodayGain(LifeTrack.Company)));
            Effect recently = Db.Get().effects.Get(LifePlanner.RecentlyPartied);
            r.Check(recently.SelfModifiers.All(x => x.AttributeId != Db.Get().Attributes.QualityOfLife.Id), "RecentlyPartied holds no morale");
            foreach (MinionIdentity m in Four())
            {
                List<string> now = MoraleSources(m);
                List<string> added = now.Except(moraleBefore[m]).ToList();
                o.Append("  ").Append(Name(m)).Append(" morale sources added: ").Append(string.Join(", ", added.ToArray())).Append('\n');
                // Socialized may be left from a water cooler before the party (another test, or the colony): only what the party added counts.
                r.Check(!now.Any(x => x.StartsWith("DupeLife")) && !added.Any(x => x.Contains("Socialized") || x.Contains(recently.Name)), Name(m) + ": no party morale",
                    string.Join(", ", now.ToArray()));
            }
            // A second party within five cycles: no second bonus.
            r.Check(!Planner.BonusDue(SocialLedger.IdOf(a), SocialLedger.Cycle + 4), "no second party bonus within 5 cycles");
            r.Check(Planner.BonusDue(SocialLedger.IdOf(a), SocialLedger.Cycle + 5), "again after 5");
        }

        /// <summary>Where a Duplicant's morale comes from: the modifiers of the QualityOfLife attribute, by effect name.</summary>
        private static List<string> MoraleSources(MinionIdentity m)
        {
            AttributeInstance qol = Db.Get().Attributes.QualityOfLife.Lookup(m);
            List<string> list = new List<string>();
            if (qol == null) return list;
            for (int i = 0; i < qol.Modifiers.Count; i++) list.Add(qol.Modifiers[i].GetDescription());
            foreach (EffectInstance e in m.GetComponent<Effects>().GetTimeLimitedEffects())
                if (e.effect.SelfModifiers.Any(x => x.AttributeId == Db.Get().Attributes.QualityOfLife.Id)) list.Add(e.effect.Id);
            return list.Distinct().ToList();
        }

        private static IEnumerator End(StringBuilder o, Report r)
        {
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            if (!r.Require(party != null, "a party planned")) yield break;
            int id = party.Id, came = party.Came.Count;
            Planner.CloseDayForTest();
            yield return Kit.Frames(3);
            r.Check(Planner.Find(id) == null, "the plan is done");
            r.Check(Planner.CakeOf(id) == null, "the cake is eaten");
            r.Near(10f, MushBarsInLab(), 0.01f, "its Mush Bars gone, none dropped");
            LogEntry last = SocialLedger.Instance.Log.LastOrDefault(e => e.Kind == LogKind.Party);
            o.Append("  chronicle: ").Append(last?.Describe()).Append('\n');
            r.Check(last != null && last.Count == came && last.Describe().EndsWith(came + " came"), "the chronicle says who came");
            foreach (MinionIdentity m in Four()) SetSchedule(m, false);

            // A celebration asks the celebrant and their friends only.
            PlannedEvent cel = Planner.Add(EventKind.Celebration, SocialLedger.Cycle);
            cel.Who = SocialLedger.IdOf(a);
            cel.Cell = LifePlanner.CellIn(LabRoom());
            cel.Running = true;
            r.Check(Planner.IsInvited(cel.Id, a.gameObject) && Planner.IsInvited(cel.Id, b.gameObject), "a celebration for A asks A and friend B");
            r.Check(!Planner.IsInvited(cel.Id, c.gameObject), "and not C");
            r.Equal(string.Format(DupeLife.Text.EventTitleCelebration, Name(a)), LifePlanner.Title(cel), "named after A");
            Planner.Remove(cel.Id);
        }

        // ---- Kinds of cake ----

        private static IEnumerator Berry(StringBuilder o, Report r)
        {
            List<CakeVariant> kinds = CakeVariants.Available();
            o.Append("  kinds: ").Append(string.Join(", ", kinds.Select(k => k.Name() + " (" + k.Units + " " + k.IngredientName + ")").ToArray())).Append('\n');
            r.Check(new[] { "Mush", "Berry", "Mushroom", "Frost" }.All(id => kinds.Any(k => k.Id == id)), "Mush, Berry, Dusk Cap and Frost cakes exist");
            r.Equal(DlcManager.IsExpansion1Active(), kinds.Any(k => k.Id == "Jelly"), "Bog Jelly cake with Spaced Out only");
            GameObject berries = Spawn("PrickleFruit", L(15, 1));
            berries.GetComponent<PrimaryElement>().Units = 15f;
            int world = a.GetMyWorldId();
            CakeVariant berry = CakeVariants.Find("Berry");
            // The world's stock is counted now and then: wait until it sees the berries.
            bool[] seen = new bool[1];
            yield return RunUntil(() => berry.Stored(world) >= berry.Units, 30f, seen);
            // Earlier steps of the session (a second setup) may have left 30 Mush Bars or more on the world: Mush comes first then.
            CakeVariant mush = CakeVariants.Find(CakeVariants.MushId);
            if (mush.Stored(world) < mush.Units)
                r.Equal("Berry", CakeVariants.Pick("", world).Id, "any available: a Berry cake (berries in full, Mush Bars short)");
            else
                r.Equal(CakeVariants.MushId, CakeVariants.Pick("", world).Id, "any available: Mush Bars in full, so a Mush cake (tried first)");

            LifeRecord rc = LifeRecord.Of(c);
            for (int i = 0; i < LifeRecord.MinTimesForLike + 2; i++) rc.NoteMeal("PrickleFruit", 0, true);
            r.Equal("PrickleFruit", rc.FavouriteMeal?.Id, "C's favourite meal: Bristle Berry");

            NoPlans();
            yield return OpenColony();
            ColonyLifeScreen s = ColonyLifeScreen.Instance;
            Click(s.days[0].Root.transform);
            yield return Kit.Frames(5);
            PlanWindow w = PlanWindow.Current;
            if (!r.Require(w != null, "plan window")) yield break;
            w.kind = EventKind.Party;
            w.roomIndex = Math.Max(0, LifePlanner.RecRooms().IndexOf(LabRoom()));
            w.cakeIndex = kinds.FindIndex(k => k.Id == "Berry") + 1;
            w.Fill();
            List<string> texts = Kit.Texts(w.gameObject);
            r.Check(texts.Any(t => t.StartsWith("Berry cake: 15 × ")), "the cake row: Berry cake, 15 berries", string.Join(" | ", texts.ToArray()));
            w.Confirm();
            yield return Kit.Frames(3);
            ManagementMenu.Instance.CloseAll();
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party);
            if (!r.Require(party != null && party.Cake == "Berry", "a Berry cake party planned")) yield break;

            foreach (MinionIdentity m in Four()) SetSchedule(m, false);
            yield return RunFor(3f);
            DupeLifeCake cake = Planner.CakeOf(party.Id);
            if (!r.Require(cake != null, "the cake is placed")) yield break;
            r.Equal("Berry", cake.Variant, "a Berry cake");
            r.Equal(DupeLife.Text.CakeBerry.ToString(), cake.GetProperName(), "named Berry cake");
            r.Equal("dupelife_cake_berry_kanim", cake.GetComponent<KBatchedAnimController>().AnimFiles[0].name, "drawn with the Berry cake's own art");
            bool[] ok = new bool[1];
            yield return BakeTo(cake, 2, o, ok);
            r.Check(ok[0], "the berries fetched and two tiers baked", cake == null ? "cake gone" : cake.TiersDone + " tiers");
        }

        private static IEnumerator BerryTiers(StringBuilder o, Report r)
        {
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && x.Cake == "Berry");
            DupeLifeCake cake = party != null ? Planner.CakeOf(party.Id) : null;
            if (!r.Require(cake != null, "a Berry cake being baked (run the berry step first)")) yield break;
            bool[] ok = new bool[1];
            yield return BakeTo(cake, 3, o, ok);
            if (!r.Require(ok[0], "baked")) yield break;
            r.Near(15f, cake.GetComponent<Storage>().GetAmountAvailable(new Tag("PrickleFruit")), 0.01f, "15 Bristle Berries in it");
            r.Near(0f, cake.GetComponent<Storage>().GetAmountAvailable(MushBarConfig.ID.ToTag()), 0.01f, "no Mush Bars");
        }

        private static IEnumerator BerryParty(StringBuilder o, Report r)
        {
            LifePlanner pl = Planner;
            PlannedEvent party = pl.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && x.Cake == "Berry");
            DupeLifeCake cake = party != null ? pl.CakeOf(party.Id) : null;
            if (!r.Require(cake != null && cake.Ready, "a baked Berry cake (run the berry step first)")) yield break;
            LifeRecord rc = LifeRecord.Of(c);
            bool[] ok = new bool[1];
            // Bonus timers from the first party would hide the liked-food event: a later day for this party.
            foreach (MinionIdentity m in Four())
            {
                SetSchedule(m, true);
                FillDupe(m);
                m.GetComponent<ChoreDriver>().StopChore();
            }
            ClearBonus(pl);
            yield return RunUntil(() => party.Came.Contains(SocialLedger.IdOf(c)) || pl.Find(party.Id) == null, 400f, ok, () =>
            {
                FreshAir();
                foreach (MinionIdentity m in Four()) FillDupe(m);
            }, 2);
            r.Check(ok[0], "C came to the berry party");
            r.Check(rc.Met(LifeEvent.AteFavouriteMeal), "C: a cake of their favourite food counts as a liked food");
            int id = party.Id;
            pl.CloseDayForTest();
            yield return Kit.Frames(3);
            r.Check(pl.CakeOf(id) == null, "the cake is eaten");
            pl.Remove(id);
            foreach (MinionIdentity m in Four()) SetSchedule(m, false);
        }

        /// <summary>
        /// No plan, cake, regular party or party bonus left by an earlier step or run (one that failed or timed out before
        /// its end): steps that plan their own events start from none.
        /// </summary>
        private static void NoPlans()
        {
            LifePlanner pl = Planner;
            foreach (PlannedEvent old in pl.Plans.ToList()) pl.Remove(old.Id);
            foreach (DupeLifeCake stray in DupeLifeCake.Live.ToList()) stray.Remove();
            pl.SetRegularEvery(0);
            ClearBonus(pl);
        }

        private static IEnumerator BerryNow(StringBuilder o, Report r)
        {
            NoPlans();
            PlannedEvent party = Planner.Add(EventKind.Party, SocialLedger.Cycle);
            party.Cell = LifePlanner.CellIn(LabRoom());
            party.Cake = "Berry";
            yield return RunFor(2f);
            DupeLifeCake cake = Planner.CakeOf(party.Id);
            if (!r.Require(cake != null, "the Berry cake is placed")) yield break;
            Kit.Focus(cake.gameObject, 5f);
            yield return Kit.RealSeconds(0.5f);
            Kit.Pause();
        }

        /// <summary>Forgets who had a party bonus lately (test only).</summary>
        private static void ClearBonus(LifePlanner pl)
        {
            pl.bonusIds.Clear();
            pl.bonusCycles.Clear();
        }

        // ---- Orders ----

        private static IEnumerator Orders(StringBuilder o, Report r)
        {
            NoPlans();
            LifePlanner pl = Planner;
            int year = DupeLife.Core.Options.Instance.YearCycles;
            if (SocialLedger.Cycle <= year)
            {
                // A young test colony: move the clock past the first year (no day events fire), so a partnership can be a year old.
                GameClock.Instance.cycle = year + 1;
                o.Append("  clock moved to cycle ").Append(year + 2).Append('\n');
                yield return RunFor(2f);
            }
            int today = SocialLedger.Cycle;
            yield return OpenColony();
            ColonyLifeScreen s = ColonyLifeScreen.Instance;
            int printDays = Kit.Dupes().Count(m => SocialLedger.CyclesToPrintDay(m, today) < ColonyLifeScreen.CalendarDays);
            Click(s.orderPrintDays.Labels[0].transform.parent);
            yield return Kit.Frames(3);
            r.Equal(GuestOrder.Off, pl.PrintDays, "print days off");
            r.Equal(0, PrintShown(s), "no print day in the calendar");
            Click(s.orderPrintDays.Labels[1].transform.parent);
            yield return Kit.Frames(3);
            r.Equal(GuestOrder.Friends, pl.PrintDays, "print days: friends");
            r.Equal(printDays, PrintShown(s), "every print day in the calendar");
            r.Equal(GuestOrder.Friends, LifePlanner.PrintDayOrder, "the presence check reads Friends");

            Click(s.orderRegular.Labels[1].transform.parent);
            yield return Kit.Frames(3);
            PlannedEvent regular = pl.Plans.FirstOrDefault(x => x.Standing && x.Kind == EventKind.Party);
            r.Check(regular != null && regular.Cycle == today + 5, "a regular party planned 5 cycles on", regular?.Cycle.ToString() ?? "none");
            r.Check(s.days[5].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text.StartsWith("Party")), "the calendar shows it");
            r.Check(s.days[4].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text == DupeLife.Text.CalendarBakeAnyone), "and its baking the cycle before");
            r.Equal("5", s.kpiParty.Number.text, "cycles to party: 5");
            Click(s.orderRegular.Labels[0].transform.parent);
            yield return Kit.Frames(3);
            r.Check(pl.Plans.All(x => !(x.Standing && x.Kind == EventKind.Party)), "regular party off: none planned");

            SocialLedger l = SocialLedger.Instance;
            l.AddLog(LogKind.BecamePartners, Name(c), Name(d));
            l.Log[l.Log.Count - 1].Cycle = today - year;
            pl.SetAnniversaries(false);
            pl.PlanStandingForTest();
            r.Check(pl.DinnerToday(SocialLedger.IdOf(c), SocialLedger.IdOf(d)) == null, "anniversaries off: no dinner");
            pl.SetAnniversaries(true);
            pl.PlanStandingForTest();
            PlannedEvent dinner = pl.DinnerToday(SocialLedger.IdOf(c), SocialLedger.IdOf(d));
            r.Check(dinner != null && dinner.Standing, "50 cycles today: an anniversary dinner for C and D");
            s.Refresh();
            yield return Kit.Frames(2);
            r.Check(s.days[0].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text.Contains(Name(c)) && e.text.Contains("cycles")), "the calendar shows the anniversary today");
            yield return RunFor(2f);
            r.Equal(SocialLedger.IdOf(d), pl.DinnerWith(SocialLedger.IdOf(c)), "affinity seats them together today");
            pl.OnAteTogether(c, d);
            r.Check(LifeRecord.Of(c).Met(LifeEvent.DinnerTogether) && LifeRecord.Of(d).Met(LifeEvent.DinnerTogether), "eating in the same room counts for both");
            pl.CloseDayForTest();
            LogEntry last = l.Log.LastOrDefault(e => e.Kind == LogKind.Dinner);
            o.Append("  chronicle: ").Append(last?.Describe()).Append('\n');
            r.Check(last != null && last.Describe().Contains(Name(c)) && last.Describe().Contains(Name(d)), "the chronicle notes the dinner");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(3);
        }

        private static int PrintShown(ColonyLifeScreen s)
        {
            s.Refresh();
            return s.days.Sum(day => day.Events.Count(e => e.transform.parent.gameObject.activeSelf && e.text.EndsWith("print day")));
        }

        // ---- Without the Frosty Planet Pack ----

        private static IEnumerator NoDlc(StringBuilder o, Report r)
        {
            LifePlanner pl = Planner;
            NoPlans();
            pl.SetRegularEvery(0);
            int today = SocialLedger.Cycle;
            LifePlanner.CakeArtForTest = false;
            try
            {
                r.Check(!LifePlanner.Cakes, "no cake events without the DLC");
                PlannedEvent party = pl.Add(EventKind.Party, today);
                party.Cell = LifePlanner.CellIn(LabRoom());
                yield return RunFor(3f);
                r.Check(pl.CakeOf(party.Id) == null && !party.Running, "the party waits: no cake placed");
                r.Equal(-1, pl.CyclesToParty(), "no cycles to party");
                pl.CloseDayForTest();
                r.Check(pl.Find(party.Id) != null && party.Cycle == today && party.Waited == 0, "the day closes: the party is kept as it was, not put off");
                pl.SetRegularEvery(5);
                r.Check(pl.Plans.All(x => !(x.Standing && x.Kind == EventKind.Party)), "no regular party planned");

                yield return OpenColony();
                ColonyLifeScreen s = ColonyLifeScreen.Instance;
                if (!r.Require(s != null && s.gameObject.activeInHierarchy, "Colony life open")) yield break;
                s.Refresh();
                yield return Kit.Frames(2);
                r.Check(!s.kpiParty.Root.activeSelf, "no Cycles to party figure");
                r.Check(!s.orderRegular.Root.activeSelf, "no regular-party order");
                r.Check(s.orderPrintDays.Root.activeSelf && s.orderAnniversaries.Root.activeSelf && s.orderMemorials.Root.activeSelf,
                    "print days, anniversaries and memorials still offered");
                r.Check(!s.days[0].Events.Any(e => e.transform.parent.gameObject.activeSelf && e.text.StartsWith("Party")), "the calendar hides the party");
                Click(s.days[0].Root.transform);
                yield return Kit.Frames(5);
                PlanWindow w = PlanWindow.Current;
                if (!r.Require(w != null, "the day opens Plan an event")) yield break;
                LocText[] labels = w.GetComponentsInChildren<LocText>(true);
                bool Shown(string t) => labels.Any(l => l.text == t && l.gameObject.activeInHierarchy);
                r.Equal(EventKind.Dinner, w.kind, "the window starts on Dinner");
                r.Check(Shown(DupeLife.Text.PlanDinner), "Dinner offered");
                r.Check(!Shown(DupeLife.Text.PlanParty) && !Shown(DupeLife.Text.PlanCelebration), "no Party or Celebration");
                r.Check(!Shown(DupeLife.Text.PlanCallOff), "the hidden party is not opened");
                w.Deactivate();
                ManagementMenu.Instance.CloseAll();
                yield return Kit.Frames(3);
            }
            finally
            {
                LifePlanner.CakeArtForTest = null;
                pl.SetRegularEvery(0);
            }
            PlannedEvent back = pl.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            yield return RunFor(3f);
            r.Check(back != null && pl.CakeOf(back.Id) != null, "with the art back, the party's cake is placed");
            foreach (PlannedEvent old in pl.Plans.ToList()) pl.Remove(old.Id);
        }

        // ---- Memorial ----

        private static IEnumerator Memorial(StringBuilder o, Report r)
        {
            NoPlans();
            LifePlanner pl = Planner;
            pl.SetMemorials(GuestOrder.Friends);
            // The one who dies is printed for it, so the colony keeps its Duplicants for the tests that follow.
            GameObject printed = new MinionStartingStats(GameTags.Minions.Models.Standard, false).Deliver(Grid.CellToPosCBC(L(8, 1), Grid.SceneLayer.Move));
            yield return Kit.Frames(10);
            MinionIdentity e = printed != null ? printed.GetComponent<MinionIdentity>() : null;
            if (!r.Require(e != null, "a Duplicant printed to die (E)")) yield break;
            o.Append("  E=").Append(Name(e)).Append('\n');
            SetTie(a, e, Tie.Friend);
            GameObject grave = Build("Grave", L(11, 1), o, "grave");
            if (!r.Require(grave != null, "a grave")) yield break;
            string dead = Name(e);
            int friend = SocialLedger.IdOf(a);
            DeathMonitor.Instance death = e.GetSMI<DeathMonitor.Instance>();
            death.Kill(Db.Get().Deaths.Generic);
            // The death plays out as a chore: it waits for the chore the Duplicant is in.
            e.GetComponent<ChoreDriver>().StopChore();
            bool[] died = new bool[1];
            yield return RunUntil(() => death.IsDead(), 120f, died);
            if (!r.Require(died[0], dead + " died")) yield break;
            yield return RunFor(1f);
            PlannedEvent memorial = pl.Plans.FirstOrDefault(x => x.Kind == EventKind.Memorial && x.Name == dead);
            if (!r.Require(memorial != null, "a memorial for " + dead)) yield break;
            r.Check(memorial.Guests.Count == 1 && memorial.Guests[0] == friend, "with A, their friend, as guest");
            r.Check(!memorial.Running, "waiting for the grave");
            GameObject corpse = Components.Pickupables.Items.Where(pk => pk != null && pk.HasTag(GameTags.Corpse)).Select(pk => pk.gameObject)
                .FirstOrDefault(go => go.GetProperName() == dead || go.name == dead);
            if (!r.Require(corpse != null, "the body")) yield break;
            grave.GetComponent<Storage>().Store(corpse);
            yield return RunFor(2f);
            r.Equal(dead, grave.GetComponent<Grave>().graveName, "buried");
            SetSchedule(a, true);
            a.GetComponent<ChoreDriver>().StopChore();
            bool[] ok = new bool[1];
            yield return RunUntil(() => pl.Find(memorial.Id) == null, 300f, ok, () =>
            {
                FreshAir();
                FillDupe(a);
            }, 2);
            r.Check(ok[0], "A came and the memorial ended");
            r.Check(LifeRecord.Of(a).Met(LifeEvent.Memorial), "A remembered a friend");
            LogEntry last = SocialLedger.Instance.Log.LastOrDefault(e => e.Kind == LogKind.Memorial);
            o.Append("  chronicle: ").Append(last?.Describe()).Append('\n');
            r.Check(last != null && last.NameA == dead && last.Count == 1, "the chronicle says Memorial for " + dead);
            SetSchedule(a, false);
        }

        // ---- Views ----

        private static void PoseCalendar(StringBuilder o, Report r)
        {
            LifePlanner pl = Planner;
            int today = SocialLedger.Cycle;
            NoPlans();
            pl.SetPrintDays(GuestOrder.Friends);
            pl.SetAnniversaries(true);
            pl.SetMemorials(GuestOrder.Friends);
            PlannedEvent party = pl.Add(EventKind.Party, today + 4);
            party.Cell = LifePlanner.CellIn(LabRoom());
            party.Baker = SocialLedger.IdOf(c);
            party.Cake = "Berry";
            PlannedEvent dinner = pl.Add(EventKind.Dinner, today + 7);
            dinner.Who = SocialLedger.IdOf(c);
            dinner.Other = SocialLedger.IdOf(d);
            PlannedEvent memorial = pl.Add(EventKind.Memorial, today);
            memorial.Standing = true;
            memorial.Name = "Higby";
            pl.SetRegularEvery(10);
            r.Check(pl.Plans.Count >= 4, "four events planned");
        }

        private static IEnumerator ShowColony(Report r)
        {
            yield return OpenColony();
            r.Check(ColonyLifeScreen.Instance != null && ColonyLifeScreen.Instance.gameObject.activeInHierarchy, "Colony life open");
            Kit.Pause();
        }

        private static IEnumerator ShowPlan(Report r, string kind)
        {
            yield return OpenColony();
            PlannedEvent party = Planner.Plans.FirstOrDefault(x => x.Kind == EventKind.Party && !x.Standing);
            PlanWindow w = party != null ? PlanWindow.Open(party.Cycle) : null;
            r.Check(w != null, "plan window open");
            if (w != null && kind != null)
            {
                w.cakeIndex = CakeVariants.Available().FindIndex(k => k.Id == kind) + 1;
                w.Fill();
                r.Check(w.cakeArt.enabled && w.cakeArt.sprite != null && w.cakeArt.sprite.texture == CakeVariants.Find(kind).AnimFile.GetData().build.GetTexture(0),
                    kind + ": the cake row shows that kind's icon");
            }
            yield return Kit.RealSeconds(0.8f);
        }

        private static IEnumerator Pose(StringBuilder o, Report r, string kindId, float zoom)
        {
            CakeVariant kind = CakeVariants.Find(kindId);
            if (!r.Require(kind != null && kind.Exists, kindId + ": a kind of cake in this game")) yield break;
            NoPlans();
            foreach (DupeLifeCake stray in DupeLifeCake.Live.ToList()) stray.Remove();
            PlannedEvent party = Planner.Add(EventKind.Party, SocialLedger.Cycle + 3);
            party.Cell = L(12, 1);
            party.Cake = kindId;
            GameObject prefab = Assets.GetPrefab(PartyCakeConfig.ID);
            List<DupeLifeCake> cakes = new List<DupeLifeCake>();
            foreach (int x in new[] { 9, 12, 15 })
            {
                GameObject go = GameUtil.KInstantiate(prefab, Grid.CellToPosCBC(L(x, 1), Grid.SceneLayer.Building), Grid.SceneLayer.Building);
                DupeLifeCake cake = go.GetComponent<DupeLifeCake>();
                cake.PlanId = party.Id;
                cake.Variant = kindId;
                go.SetActive(true);
                cakes.Add(cake);
            }
            yield return Kit.Frames(3);
            cakes[1].Smi.GoTo(cakes[1].Smi.sm.creating.tier3.work);
            cakes[2].Smi.GoTo(cakes[2].Smi.sm.party);
            yield return Kit.Frames(3);
            string want = kind.Art != null ? "dupelife_" + kind.Art + "_kanim" : PartyCakeConfig.Anim;
            foreach (DupeLifeCake cake in cakes)
            {
                KBatchedAnimController anim = cake.GetComponent<KBatchedAnimController>();
                r.Equal(want, anim.AnimFiles[0].name, kindId + ": drawn with " + want);
            }
            Texture2D tex = kind.AnimFile.GetData().build.GetTexture(0);
            o.Append("  ").Append(kindId).Append(" texture ").Append(tex.name).Append(' ').Append(tex.width).Append('x').Append(tex.height).Append('\n');
            r.Check(kind.Art == null || (tex.width == 512 && tex.height == 512 && tex.name == "dupelife_" + kind.Art), kindId + ": its own 512 x 512 texture");
            // The Duplicants out of the picture, by the chair.
            foreach (MinionIdentity m in Four()) m.transform.SetPosition(Grid.CellToPosCBC(L(3, 1), Grid.SceneLayer.Move));
            Kit.Focus(cakes[1].gameObject, zoom);
            yield return Kit.RealSeconds(0.5f);
            Kit.Pause();
            yield return Kit.RealSeconds(0.3f);
        }

        private static IEnumerator Close()
        {
            PlanWindow.Current?.Deactivate();
            ManagementMenu.Instance.CloseAll();
            Kit.Deselect();
            yield return Kit.Frames(5);
        }

        private static IEnumerator Scale(string value)
        {
            float scale = float.Parse(value, CultureInfo.InvariantCulture);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(scale);
            yield return Kit.Frames(6);
        }

        private static void Cleanup(StringBuilder o)
        {
            LifePlanner pl = Planner;
            if (pl != null)
            {
                foreach (PlannedEvent old in pl.Plans.ToList()) pl.Remove(old.Id);
                pl.SetPrintDays(GuestOrder.Friends);
                pl.SetAnniversaries(true);
                pl.SetMemorials(GuestOrder.Friends);
                pl.SetRegularEvery(0);
            }
            if (a != null && b != null) ClearTies();
            string schedules = StateFile + ".schedules";
            if (File.Exists(schedules))
            {
                foreach (string line in File.ReadAllLines(schedules))
                {
                    string[] v = line.Split('|');
                    MinionIdentity m = DupeByKey(v[0]);
                    Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == v[1]);
                    if (m == null || s == null) continue;
                    Schedulable sch = m.GetComponent<Schedulable>();
                    ScheduleManager.Instance.GetSchedule(sch)?.Unassign(sch);
                    s.Assign(sch);
                }
                File.Delete(schedules);
            }
            foreach (string name in new[] { "PartyFun", "PartyWork" })
            {
                Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
                if (s != null && s.GetAssigned().Count == 0) ScheduleManager.Instance.DeleteSchedule(s);
            }
            string groups = StateFile + ".groups";
            if (File.Exists(groups))
            {
                foreach (string line in File.ReadAllLines(groups))
                {
                    string[] v = line.Split('|');
                    MinionIdentity m = DupeByKey(v[0]);
                    ChoreGroup g = Db.Get().ChoreGroups.TryGet(v[1]);
                    if (m != null && g != null) m.GetComponent<ChoreConsumer>().SetPermittedByUser(g, false);
                }
                File.Delete(groups);
            }
            o.Append("  cleaned up\n");
            RestoreLife("PartyTest", o);
        }
    }
}
