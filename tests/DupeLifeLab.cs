// In-game lab for Dupe Life, run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background
//   oniprobe.ps1 test tests\DupeLifeLab.cs OniTests.DupeLifeLab.Run "check;natural:120" -Background
// The long natural run in calls that each stay well within the harness's 120 s (the game runs about one game second a
// real second in the background): "check;natural:begin;natural:more:40", "natural:more:40", "natural:more:40;natural:end:120".
// Steps (';'-separated):
//   check          ledger on the colony, no morale effect registered, no Shared Quarters room type, default options (a year of 50 cycles)
//   natural:<s>    run the game <s> game seconds untouched and report what the real hooks recorded
//   natural:begin  note the ledger for a natural run split over several calls (state folder);  natural:more:<s>  run
//                  <s> more game seconds of it;  natural:end:<s>  at least <s> game seconds ran since begin: the same
//                  report and check as natural:<s>
//   find; carve    a 14x7 sealed room near the colony (origin kept in the state folder; carve moves on from a site
//                  holding world-gen objects)
//   room           two Comfy Beds and two crown mouldings in it; checks the room is a Luxury Barracks
//   decor          only the mouldings (a room built by an older version of this step)
//   stage          the first three non-Bionic Duplicants (by name): A+B partners, B+C friends, A+C rivals, C's print day today
//   sleep          A and B on an all-sleep schedule in the room's beds until both sleep; both slept near their partner (a Company event)
//   moments        the pair moments added in M1, through their hooks: a noise from awake C wakes B (a sneeze); a noise
//                  from sleeping A (after "sleep") wakes B (a snore, a highlight); a Stinky puff from C reaches B beside
//                  him and not A in the other bed; an unhappy chat line moves the mood by (1 - 0.75 x compatibility)
//                  times a happy one. The ladder-bed hook needs a Spaced Out ladder-bed stack and is not run here
//   ties           best friends: B-C friends at bond 62 become best friends; A-C at 62 stay friends (C has one);
//                  the best friend detour lies between friend and partner; below 45 B-C are friends again
//   partnerroom    the two-bed partner bedroom (M3) in the lab room ("room" step): A and B, partners, own the two Comfy
//                  Beds: a Private Bedroom; B's bed given to C (not A's partner): a Luxury Barracks; back to B: Private
//                  again; the partnership ends: Luxury Barracks; it forms again: Private Bedroom
//   wake           their schedules back
//   life:<i>       select Duplicant i (by name), open the Life tab, scroll to the Relationships section
//   status:<i>     select Duplicant i, open the Status tab (effects), scroll down
//   tips           the tooltips of the shown relationship cards (hover cards need a real mouse)
//   log            open the Colony life screen
//   rooms          room overlay over the lab
//   close          close dialogs, deselect, overlay off
//   run:<s>        run <s> game seconds
//   oldsave        after loading a save made with Shared Quarters (TestLab.Load DupeLife_OldSQ, made by the old build with
//                  "find;carve;room;stage;sleep;save:DupeLife_OldSQ"): the lab room is a Luxury Barracks, the ties are kept,
//                  and the effects saved under the old GravitasRel_ ids are gone (unknown effect ids are skipped on load)
//   cleanup        Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs)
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
    public static class DupeLifeLab
    {
        private const int LabW = 14, LabH = 7;
        private static readonly int[][] Interiors = { new[] { 1, 1, 12, 5 } };
        private static int labX, labY, labWorld = -1;
        private static string LabFile => Path.Combine(Kit.StateDir, "dupelife-lab.txt");
        private static readonly Dictionary<string, GameObject> objs = new Dictionary<string, GameObject>();
        private static Schedule testSchedule;
        private static readonly Dictionary<MinionIdentity, Schedule> oldSchedules = new Dictionary<MinionIdentity, Schedule>();

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Dupe Life lab " + arg, o);
            SaveLife("DupeLifeLab", o, arg);
            LoadLab();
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
                        case "cleanup": RestoreLife("DupeLifeLab", o); break;
                        case "check": Check(o, r); break;
                        case "natural":
                            if (p[1] == "begin") NaturalBegin(o);
                            else if (p[1] == "more") e = NaturalMore(F(p[2]), o, r);
                            else if (p[1] == "end") NaturalEnd(F(p[2]), o, r);
                            else e = Natural(F(p[1]), o, r);
                            break;
                        case "find": e = FindLab(o, r); break;
                        case "carve": e = CarveLab(o, r); break;
                        case "room": e = Room(o, r); break;
                        case "decor":
                            Build("CrownMoulding", L(3, 5), o, "3,5");
                            Build("CrownMoulding", L(9, 5), o, "9,5");
                            e = RoomCheck(o, r);
                            break;
                        case "stage": Stage(o, r); e = RunFor(2f); break;
                        case "sleep": e = Sleep(o, r); break;
                        case "wake": Wake(o); break;
                        case "moments": e = NewMoments(o, r); break;
                        case "ties": e = Ties(o, r); break;
                        case "partnerroom": e = PartnerRoom(o, r); break;
                        case "life": e = LifeTab(int.Parse(p[1]), o, r); break;
                        case "status": e = StatusTab(int.Parse(p[1]), o); break;
                        case "tips":
                            foreach (DupeLife.Ui.LifePanel.RelCard card in DetailsScreen.Instance.GetComponentsInChildren<DupeLife.Ui.LifePanel>().SelectMany(x => x.cards))
                                if (card.Root.activeInHierarchy)
                                    o.Append("  [").Append(card.Name.text).Append("]").AppendLine().Append(card.Root.GetComponent<ToolTip>().OnToolTip()).AppendLine().AppendLine();
                            break;
                        case "log": r.Check(DupeLife.Ui.ColonyLifeMenu.Open(), "Colony life opens"); e = Kit.Frames(10); break;
                        case "rooms": e = RoomsOverlay(); break;
                        case "close": e = Close(); break;
                        case "run": e = RunFor(F(p[1])); break;
                        case "watch": e = Watch(F(p[1]), o); break;
                        case "save":
                            Kit.Pause();
                            o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + p[1] + ".sav", false, false)).AppendLine();
                            break;
                        case "report": Report(o); break;
                        case "oldsave": e = OldSave(o, r); break;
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
            }
            r.Summary();
        }

        // Bionic Duplicants have no stamina and do not sleep: the steps work on the others (a Bionic may be in the colony
        // from an earlier test).
        private static List<MinionIdentity> Dupes() => Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();

        private static void Check(StringBuilder o, Report r)
        {
            r.Check(SocialLedger.Instance != null, "ledger on the colony");
            DupeLife.Core.Options options = DupeLife.Core.Options.Instance;
            r.Check(options.Social && options.LifeTab && options.SharedBed && options.Affinity && options.Fulfilment && options.SocialNeed
                && options.PartnerBedroom, "every part on by default");
            r.Equal(50, options.YearCycles, "a year is 50 cycles by default");
            foreach (string id in new[] { "DupeLife_Company", "DupeLife_PartnerCompany", "DupeLife_Friction", "DupeLife_SleptBeside",
                "DupeLife_Missing", "DupeLife_Grieving", "DupeLife_Bereaved", "DupeLife_PrintDay", "DupeLife_WellSocialised", "DupeLife_Lonely" })
            {
                r.Check(Db.Get().effects.TryGet(id) == null, "no morale effect " + id);
            }
            r.Check(Db.Get().RoomTypes.TryGet(OldSharedQuartersId) == null, "no Shared Quarters room type");
            r.Check((Db.Get().RoomTypes.Bedroom.upgrade_paths ?? new RoomType[0]).All(t => t.Id != OldSharedQuartersId), "Luxury Barracks upgrades as in vanilla");
            o.Append("  dupes ").Append(string.Join(", ", Dupes().Select(m => m.GetProperName()))).Append('\n');
            Report(o);
        }

        private static void Report(StringBuilder o)
        {
            SocialLedger l = SocialLedger.Instance;
            if (l == null) return;
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            Func<int, string> name = id => live.TryGetValue(id, out MinionIdentity m) ? m.GetProperName() : "#" + id;
            o.Append("  pairs ").Append(l.Pairs.Count).Append(", log ").Append(l.Log.Count).Append(", presence ticks ").Append(l.PresenceTicks).AppendLine();
            float now = SocialLedger.Now;
            foreach (PairData p in l.Pairs)
            {
                o.Append("   ").Append(name(p.A)).Append('-').Append(name(p.B)).Append(" tie=").Append(p.Tie).Append(" bond=").Append(K(p.Bond))
                    .Append(" mood=").Append(K(p.Mood)).Append(" compat=").Append(K(p.Compatibility)).Append(" mem=")
                    .Append(string.Join(",", p.Memories.Select(m => m.Kind + ":" + K(m.Current(now))))).Append('\n');
            }
            foreach (LogEntry e in l.Log.Skip(Math.Max(0, l.Log.Count - 12)))
            {
                o.Append("   log c").Append(e.Cycle).Append(' ').Append(e.Describe()).Append('\n');
            }
        }

        private static IEnumerator Natural(float seconds, StringBuilder o, Report r)
        {
            SocialLedger l = SocialLedger.Instance;
            int pairsBefore = l.Pairs.Count;
            float moodBefore = l.Pairs.Sum(p => Mathf.Abs(p.Mood));
            yield return RunFor(seconds, 3);
            float moodAfter = l.Pairs.Sum(p => Mathf.Abs(p.Mood));
            o.Append("  pairs ").Append(pairsBefore).Append(" -> ").Append(l.Pairs.Count).Append(", |mood| sum ").Append(K(moodBefore)).Append(" -> ").Append(K(moodAfter)).Append('\n');
            r.Check(l.Pairs.Count > 0, "the colony's own chats, meals or breaks created pairs");
            Report(o);
        }

        private static string NaturalFile => Path.Combine(Kit.StateDir, "dupelife-natural.txt");

        private static void NaturalBegin(StringBuilder o)
        {
            SocialLedger l = SocialLedger.Instance;
            float mood = l.Pairs.Sum(p => Mathf.Abs(p.Mood));
            File.WriteAllText(NaturalFile, K(GameClock.Instance.GetTime()) + "|" + l.Pairs.Count + "|" + K(mood));
            o.Append("  natural run begins at ").Append(K(GameClock.Instance.GetTime())).Append('\n');
        }

        private static IEnumerator NaturalMore(float seconds, StringBuilder o, Report r)
        {
            float t0 = GameClock.Instance.GetTime();
            yield return RunFor(seconds, 3);
            r.AtLeast(seconds, GameClock.Instance.GetTime() - t0, "game seconds run");
            if (File.Exists(NaturalFile))
                o.Append("  natural run: ").Append(K(GameClock.Instance.GetTime() - F(File.ReadAllText(NaturalFile).Split('|')[0]))).Append(" game s so far").Append('\n');
        }

        private static void NaturalEnd(float seconds, StringBuilder o, Report r)
        {
            if (!r.Require(File.Exists(NaturalFile), "natural:begin ran first")) return;
            string[] v = File.ReadAllText(NaturalFile).Split('|');
            File.Delete(NaturalFile);
            SocialLedger l = SocialLedger.Instance;
            r.AtLeast(seconds, GameClock.Instance.GetTime() - F(v[0]), "game seconds run untouched since natural:begin");
            o.Append("  pairs ").Append(v[1]).Append(" -> ").Append(l.Pairs.Count).Append(", |mood| sum ").Append(v[2]).Append(" -> ").Append(K(l.Pairs.Sum(p => Mathf.Abs(p.Mood)))).Append('\n');
            r.Check(l.Pairs.Count > 0, "the colony's own chats, meals or breaks created pairs");
            Report(o);
        }

        /// <summary>Every 30 game seconds: each Duplicant's schedule block, chore, cavity and whether it sleeps.</summary>
        private static IEnumerator Watch(float seconds, StringBuilder o)
        {
            for (float t = 0f; t < seconds; t += 30f)
            {
                yield return RunFor(30f, 3);
                o.Append("  t=").Append(K(GameClock.Instance.GetTime())).Append(':');
                foreach (MinionIdentity m in Dupes())
                {
                    Schedule sch = ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>());
                    Chore chore = m.GetComponent<ChoreDriver>().GetCurrentChore();
                    CavityInfo cav = Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(m));
                    o.Append(' ').Append(m.GetProperName()).Append('[').Append(sch?.GetCurrentScheduleBlock()?.GroupId)
                        .Append(' ').Append(chore?.choreType?.Id).Append(" cav=").Append(cav == null ? "none" : cav.handle.index + "/" + cav.NumCells)
                        .Append(m.HasTag(GameTags.Asleep) ? " zz" : "").Append(']');
                }
                o.AppendLine();
            }
            Report(o);
        }

        // ---- Lab ----

        private static void LoadLab()
        {
            if (labWorld >= 0 || !File.Exists(LabFile)) return;
            int[] v = Array.ConvertAll(File.ReadAllText(LabFile).Trim().Split(','), int.Parse);
            labX = v[0]; labY = v[1]; labWorld = v[2];
        }

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        private static IEnumerator FindLab(StringBuilder o, Report r)
        {
            if (Place(new HashSet<int>(), o))
            {
                r.Check(true, "lab place found");
                yield break;
            }
            r.Check(false, "lab place found (nothing carved)");
        }

        /// <summary>The nearest free site not in <paramref name="skip"/>; noted in the state folder.</summary>
        private static bool Place(HashSet<int> skip, StringBuilder o)
        {
            labWorld = -1;
            MinionIdentity d = Dupes().First();
            int home = d.GetMyWorldId();
            Vector2I c = Grid.PosToXY(d.transform.position);
            WorldContainer wc = ClusterManager.Instance.GetWorld(home);
            int minX = (int)wc.minimumBounds.x + 4, minY = (int)wc.minimumBounds.y + 4, maxX = (int)wc.maximumBounds.x - 4 - LabW, maxY = (int)wc.maximumBounds.y - 4 - LabH;
            List<Vector2I> list = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 2)
                for (int x = minX; x <= maxX; x += 2)
                    list.Add(new Vector2I(x, y));
            list.Sort((a, b) => (Math.Abs(a.x - c.x) + Math.Abs(a.y - c.y)).CompareTo(Math.Abs(b.x - c.x) + Math.Abs(b.y - c.y)));
            foreach (Vector2I p in list)
            {
                if (skip.Contains(Grid.XYToCell(p.x, p.y)) || !Fits(p.x, p.y, home)) continue;
                labX = p.x; labY = p.y; labWorld = home;
                File.WriteAllText(LabFile, labX + "," + labY + "," + labWorld);
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append(" world ").Append(home).Append('\n');
                return true;
            }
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
                    if (Grid.Temperature[cell] > 318f || Grid.Temperature[cell] < 263f) return false;
                    if (Grid.Element[cell].IsLiquid) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static IEnumerator CarveLab(StringBuilder o, Report r)
        {
            if (!r.Check(labWorld >= 0, "lab found")) yield break;
            // A site that holds world-gen objects after carving (TestLab.ForeignObjects, tests/LabSites.cs) is left for
            // the next one, so the room is exactly what the test builds.
            HashSet<int> skip = new HashSet<int>();
            for (int attempt = 0; ; attempt++)
            {
                int[] deleted = new int[1];
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted);
                List<string> foreign = ForeignObjects(labX, labY, LabW, LabH);
                if (foreign.Count == 0) break;
                o.Append("  site holds ").Append(string.Join(", ", foreign)).Append(": next site\n");
                skip.Add(Grid.XYToCell(labX, labY));
                if (!r.Check(attempt < 5 && Place(skip, o), "an empty site within 6 tries")) yield break;
            }
            int plants = ClearWildPlants(labX, labY, LabW, LabH);
            if (plants > 0) o.Append("  removed ").Append(plants).Append(" wild plants from the lab\n");
            r.Check(Grid.Solid[L(0, 0)] && !Grid.Solid[L(3, 3)], "lab carved");
            CameraController.Instance.SnapTo(new Vector3(labX + LabW / 2f, labY + LabH / 2f, CameraController.Instance.transform.position.z), 9f);
        }

        private static IEnumerator Room(StringBuilder o, Report r)
        {
            if (!r.Check(labWorld >= 0, "lab found")) yield break;
            objs["BED1"] = Build("LuxuryBed", L(2, 1), o, "2,1");
            objs["BED2"] = Build("LuxuryBed", L(6, 1), o, "6,1");
            // Decor items that count while empty (an empty flower pot does not).
            objs["DECOR1"] = Build("CrownMoulding", L(3, 5), o, "3,5");
            objs["DECOR2"] = Build("CrownMoulding", L(9, 5), o, "9,5");
            yield return RoomCheck(o, r);
        }

        private static IEnumerator RoomCheck(StringBuilder o, Report r)
        {
            yield return RunFor(2f);
            Room room = Game.Instance.roomProber.GetCavityForCell(L(4, 2))?.room;
            o.Append("  room ").Append(room == null ? "none" : room.roomType.Id + " cells=" + room.cavity.NumCells).Append('\n');
            r.Check(room != null && room.roomType == Db.Get().RoomTypes.Bedroom, "two Comfy Beds make a Luxury Barracks", room?.roomType.Id);
        }

        /// <summary>Id of the Shared Quarters room type, now removed: room types are worked out again on load, so it must not come back.</summary>
        private const string OldSharedQuartersId = "GravitasRel_SharedQuarters";

        private static IEnumerator OldSave(StringBuilder o, Report r)
        {
            if (!r.Require(labWorld >= 0, "lab origin kept from the old run")) yield break;
            yield return RoomCheck(o, r);
            List<MinionIdentity> d = Dupes();
            SocialLedger l = SocialLedger.Instance;
            PairData ab = l?.Find(SocialLedger.IdOf(d[0]), SocialLedger.IdOf(d[1]));
            r.Check(ab != null && ab.Tie == Tie.Partner, "the saved partners are still partners", ab?.Tie.ToString() ?? "no pair");
            foreach (MinionIdentity m in d)
            {
                string old = string.Join(", ", m.GetComponent<Effects>().effects.Select(x => x.effect.Id).Where(id => id.StartsWith("GravitasRel_")).ToArray());
                r.Check(old.Length == 0, m.GetProperName() + " has no effect under an old id", old);
            }
            Report(o);
        }

        // ---- Staging ----

        private static void Stage(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            if (!r.Check(d.Count >= 3, "three Duplicants")) return;
            SocialLedger l = SocialLedger.Instance;
            MinionIdentity a = d[0], b = d[1], c = d[2];
            // Real moments through the ledger's own entry point, then the bond set where the moments would take cycles.
            l.AddMoment(a, b, MomentKind.Balloon, b);
            l.AddMoment(a, b, MomentKind.FlewTogether);
            l.AddMoment(a, b, MomentKind.SharedMeal);
            l.AddMoment(b, c, MomentKind.SharedBreak);
            l.AddMoment(b, c, MomentKind.PhoneChat);
            l.AddMoment(a, c, MomentKind.WokenBySneeze, c);
            l.AddMoment(a, c, MomentKind.WailedAt, a);
            SetBond(a, b, 78f, 24f);
            SetBond(b, c, 52f, 18f);
            SetBond(a, c, -55f, -20f);
            c.arrivalTime = SocialLedger.Cycle - DupeLife.Core.Options.Instance.YearCycles;
            r.Check(SocialLedger.IsPrintDay(c, SocialLedger.Cycle) && SocialLedger.CyclesToPrintDay(c, SocialLedger.Cycle) == 0,
                "C's print day is today, a year after arriving");
            o.Append("  A=").Append(a.GetProperName()).Append(" B=").Append(b.GetProperName()).Append(" C=").Append(c.GetProperName()).Append('\n');
        }

        /// <summary>Puts a pair at a bond by setting its mood and one long memory so the bond stays there.</summary>
        private static void SetBond(MinionIdentity x, MinionIdentity y, float bond, float mood)
        {
            PairData p = SocialLedger.Instance.Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            p.Mood = mood;
            p.Bond = bond;
            // Keep the target at the bond: the rest as memories already there plus the baseline.
            float rest = bond - mood - p.Compatibility * Tuning.CompatibilityWeight - p.MemorySum(SocialLedger.Now);
            MemoryData big = p.Memories.OrderByDescending(m => Mathf.Abs(m.Value)).First();
            big.Value += rest;
        }

        private static IEnumerator Sleep(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            MinionIdentity a = d[0], b = d[1];
            if (!r.Check(objs.ContainsKey("BED1"), "beds built (room step)")) yield break;
            objs["BED1"].GetComponent<Assignable>().Assign(a);
            objs["BED2"].GetComponent<Assignable>().Assign(b);
            // The default groups (their segments make the 24 blocks), then every block to Sleep.
            testSchedule = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, "DupeLifeLab");
            for (int i = 0; i < testSchedule.GetBlocks().Count; i++) testSchedule.SetBlockGroup(i, Db.Get().ScheduleGroups.Sleep);
            foreach (MinionIdentity m in new[] { a, b })
            {
                Schedulable s = m.GetComponent<Schedulable>();
                Schedule old = ScheduleManager.Instance.GetSchedule(s);
                oldSchedules[m] = old;
                old?.Unassign(s);
                testSchedule.Assign(s);
                m.GetAmounts().Get(Db.Get().Amounts.Stamina).SetValue(20f);
            }
            // A Duplicant asleep or busy elsewhere when moved keeps its chore (and its Asleep tag) there: its chore is
            // stopped before the move, and only sleep inside the lab counts; one that ends up outside is moved again.
            CavityInfo lab = Game.Instance.roomProber.GetCavityForCell(L(4, 2));
            Func<MinionIdentity, bool> inside = m => lab != null && Game.Instance.roomProber.GetCavityForCell(Grid.PosToCell(m)) == lab;
            bool[] ok = new bool[1];
            for (int attempt = 0; attempt < 3 && !ok[0]; attempt++)
            {
                foreach (MinionIdentity m in new[] { a, b })
                {
                    if (attempt > 0 && inside(m) && m.HasTag(GameTags.Asleep)) continue;
                    m.GetComponent<ChoreDriver>().StopChore();
                    m.transform.SetPosition(Grid.CellToPosCBC(L(4, 1), Grid.SceneLayer.Move));
                }
                yield return RunUntil(() => a.HasTag(GameTags.Asleep) && b.HasTag(GameTags.Asleep) && inside(a) && inside(b), 120f, ok, null, 3);
                if (!ok[0]) o.Append("  attempt ").Append(attempt + 1).Append(": A asleep ").Append(a.HasTag(GameTags.Asleep)).Append(" inside ").Append(inside(a))
                    .Append(", B asleep ").Append(b.HasTag(GameTags.Asleep)).Append(" inside ").Append(inside(b)).Append('\n');
            }
            r.Check(ok[0], "both asleep in the room", "A inside " + inside(a) + ", B inside " + inside(b));
            yield return RunFor(9f);
            bool ea = DupeLife.Life.LifeRecord.Of(a).Met(DupeLife.Life.LifeEvent.SleptBesidePartner), eb = DupeLife.Life.LifeRecord.Of(b).Met(DupeLife.Life.LifeEvent.SleptBesidePartner);
            r.Check(ea && eb, "both slept near their partner (an event of their day)", "A " + ea + " B " + eb);
        }

        private const int SleepDisturbedByNoise = 1621815900;

        private static bool Remembers(MinionIdentity x, MinionIdentity y, MomentKind kind, MinionIdentity actor)
        {
            PairData p = SocialLedger.Instance.Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            return p != null && p.Memories.Any(m => m.Kind == kind && m.Actor == SocialLedger.IdOf(actor));
        }

        private static bool Sleeping(MinionIdentity m) => m.GetSMI<StaminaMonitor.Instance>()?.IsSleeping() == true;

        private static IEnumerator NewMoments(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            if (!r.Require(d.Count >= 3, "three Duplicants")) yield break;
            MinionIdentity a = d[0], b = d[1], c = d[2];
            SocialLedger l = SocialLedger.Instance;

            r.Check(!Sleeping(c), "C awake for the sneeze");
            b.Trigger(SleepDisturbedByNoise, c.gameObject);
            r.Check(Remembers(b, c, MomentKind.WokenBySneeze, c), "a noise from awake C is a sneeze memory");
            r.Check(!Remembers(b, c, MomentKind.WokenBySnore, c), "and not a snore");
            r.Equal(-6f, Moments.Value(MomentKind.WokenBySneeze), "a sneeze counts (value)");

            if (Sleeping(a))
            {
                b.Trigger(SleepDisturbedByNoise, a.gameObject);
                r.Check(Remembers(a, b, MomentKind.WokenBySnore, a), "a noise from sleeping A is a snore memory");
                r.Check(!Remembers(a, b, MomentKind.WokenBySneeze, a), "and not a sneeze");
            }
            else
            {
                r.Info("A is not asleep: snore not checked (run the sleep step first)");
            }
            foreach (MomentKind kind in new[] { MomentKind.WokenBySnore, MomentKind.WailedAt, MomentKind.Zapped })
            {
                r.Check(Moments.IsHighlight(kind) && Moments.Notable(kind) && Mathf.Abs(Moments.Value(kind)) <= 5f, kind + " is a highlight worth at most 5");
            }
            int logBefore = l.Log.Count;

            Vector3 cWas = c.transform.GetPosition();
            c.transform.SetPosition(b.transform.GetPosition());
            yield return null;
            Hooks.StinkyEmit_Postfix(c.gameObject);
            float distance = Vector2.Distance(a.transform.GetPosition(), c.transform.GetPosition());
            c.transform.SetPosition(cWas);
            r.Check(Remembers(b, c, MomentKind.SmelledStinky, c), "B beside Stinky C remembers the smell");
            r.Check(!Remembers(a, c, MomentKind.SmelledStinky, c), "A in the other bed does not", "distance " + K(distance));
            r.Equal(logBefore, l.Log.Count, "regular moments write no log line");

            PairData ab = l.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b));
            PairData ac = l.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(c));
            foreach (PairData p in new[] { ab, ac })
            {
                float keep = p.Mood;
                p.Mood = 0f;
                l.OnChatLine(a, p == ab ? b : c, true, 1f);
                float happy = p.Mood;
                p.Mood = 0f;
                l.OnChatLine(a, p == ab ? b : c, false, 1f);
                float unhappy = -p.Mood;
                p.Mood = keep;
                o.Append("  compatibility ").Append(K(p.Compatibility)).Append(": happy line ").Append(K(happy)).Append(", unhappy ").Append(K(unhappy)).Append('\n');
                r.Near(Tuning.MoodCap * Tuning.MoodStep, happy, 0.001f, "a happy line moves the mood by the plain step");
                r.Near(happy * (1f - Tuning.DisagreementCompatibility * p.Compatibility), unhappy, 0.001f, "an unhappy line is weighed by compatibility");
            }
        }

        private static IEnumerator Ties(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            if (!r.Require(d.Count >= 3, "three Duplicants")) yield break;
            MinionIdentity a = d[0], b = d[1], c = d[2];
            SocialLedger l = SocialLedger.Instance;
            PairData bc = l.Find(SocialLedger.IdOf(b), SocialLedger.IdOf(c));
            PairData ac = l.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(c));
            if (!r.Require(bc != null && ac != null, "B-C and A-C pairs (stage step)")) yield break;
            Tie acWas = ac.Tie;
            int log = l.Log.Count;

            bc.Tie = Tie.Friend;
            SetBond(b, c, 62f, 20f);
            l.Sim1000ms(1f);
            r.Equal(Tie.BestFriend, bc.Tie, "friends at bond 62 become best friends");
            r.Check(l.Log.Skip(log).Any(e => e.Kind == LogKind.BecameBestFriends), "logged: became best friends");

            ac.Tie = Tie.Friend;
            SetBond(a, c, 62f, 20f);
            l.Sim1000ms(1f);
            r.Equal(Tie.Friend, ac.Tie, "C has a best friend already: A stays a friend");
            SetBond(a, c, -55f, -20f);
            ac.Tie = acWas;

            int pull = 0, push = 0;
            Affinity.Weigh(Tie.BestFriend, 1f, ref pull, ref push);
            r.Equal(Tuning.BestFriendDetourCells, pull, "best friend detour (cells)");
            r.Check(Tuning.FriendDetourCells < pull && pull < Tuning.PartnerDetourCells, "between friend and partner");

            SetBond(b, c, 40f, 10f);
            l.Sim1000ms(1f);
            r.Equal(Tie.Friend, bc.Tie, "below 45 best friends are friends again");
            r.Check(l.Log.Skip(log).Any(e => e.Kind == LogKind.BestFriendsEnded), "logged: no longer best friends");
            foreach (LogEntry e in l.Log.Skip(log)) o.Append("  log ").Append(e.Describe()).Append('\n');

            SetBond(b, c, 52f, 18f);
            l.Sim1000ms(1f);
            yield return null;
        }

        private static RoomType LabRoom()
        {
            Room room = Game.Instance.roomProber.GetCavityForCell(L(4, 2))?.room;
            return room?.roomType;
        }

        private static IEnumerator PartnerRoom(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            if (!r.Require(labWorld >= 0 && d.Count >= 3, "lab and three Duplicants")) yield break;
            MinionIdentity a = d[0], b = d[1], c = d[2];
            GameObject bed1 = Grid.Objects[L(2, 1), (int)ObjectLayer.Building], bed2 = Grid.Objects[L(6, 1), (int)ObjectLayer.Building];
            if (!r.Require(bed1 != null && bed2 != null && bed1.PrefabID().Name == LuxuryBedConfig.ID && bed2.PrefabID().Name == LuxuryBedConfig.ID, "the lab's two Comfy Beds (room step)")) yield break;
            SocialLedger l = SocialLedger.Instance;
            PairData ab = l.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b));
            PairData ac = l.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(c));
            if (!r.Require(ab != null && ac != null, "A-B and A-C pairs (stage step)")) yield break;
            for (int i = 0; i < 3 && ab.Tie != Tie.Partner; i++) l.Sim1000ms(1f);
            r.Equal(Tie.Partner, ab.Tie, "A and B are partners");
            r.Check(ac.Tie != Tie.Partner, "A and C are not");
            Assignable as1 = bed1.GetComponent<Assignable>(), as2 = bed2.GetComponent<Assignable>();
            as1.Assign(a);
            as2.Assign(b);
            yield return RunFor(2f);
            o.Append("  A+B: ").Append(LabRoom()?.Id).Append('\n');
            r.Check(LabRoom() == Db.Get().RoomTypes.PrivateBedroom, "two Comfy Beds owned by partners: a Private Bedroom", LabRoom()?.Id);

            as2.Unassign();
            as2.Assign(c);
            yield return RunFor(2f);
            o.Append("  A+C: ").Append(LabRoom()?.Id).Append('\n');
            r.Check(LabRoom() == Db.Get().RoomTypes.Bedroom, "owned by two who are not partners: a Luxury Barracks", LabRoom()?.Id);

            as2.Unassign();
            as2.Assign(b);
            yield return RunFor(2f);
            r.Check(LabRoom() == Db.Get().RoomTypes.PrivateBedroom, "back to the partners: a Private Bedroom", LabRoom()?.Id);

            SetBond(a, b, 20f, 5f);
            l.Sim1000ms(1f);
            r.Check(ab.Tie != Tie.Partner, "the partnership ends", ab.Tie.ToString());
            yield return RunFor(2f);
            o.Append("  ended: ").Append(LabRoom()?.Id).Append('\n');
            r.Check(LabRoom() == Db.Get().RoomTypes.Bedroom, "when it ends, the room is a Luxury Barracks again", LabRoom()?.Id);

            SetBond(a, b, 78f, 24f);
            for (int i = 0; i < 3 && ab.Tie != Tie.Partner; i++) l.Sim1000ms(1f);
            r.Equal(Tie.Partner, ab.Tie, "partners again");
            yield return RunFor(2f);
            r.Check(LabRoom() == Db.Get().RoomTypes.PrivateBedroom, "and the room is a Private Bedroom again", LabRoom()?.Id);
        }

        private static void Wake(StringBuilder o)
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

        // ---- Views ----

        private static IEnumerator LifeTab(int index, StringBuilder o, Report r)
        {
            MinionIdentity m = Dupes()[index];
            Kit.Focus(m.gameObject);
            Kit.Select(m.gameObject);
            yield return Kit.Frames(5);
            DetailsScreen.Instance.tabHeader.TryChangeTab(DupeLife.Ui.DupeTabs.LifeId);
            yield return Kit.RealSeconds(1.5f);
            DupeLife.Ui.LifePanel panel = DetailsScreen.Instance.GetActiveTab() as DupeLife.Ui.LifePanel;
            int cards = panel == null ? 0 : panel.cards.Count(c => c.Root.activeInHierarchy);
            o.Append("  relationship cards: ").Append(cards).Append('\n');
            r.Check(panel != null && panel.relSection.gameObject.activeSelf, "Relationships section in the Life tab");
            foreach (UnityEngine.UI.ScrollRect sr in DetailsScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())
            {
                sr.verticalNormalizedPosition = 0f;
            }
            yield return Kit.Frames(5);
        }

        private static IEnumerator StatusTab(int index, StringBuilder o)
        {
            MinionIdentity m = Dupes()[index];
            Kit.Select(m.gameObject);
            yield return Kit.Frames(5);
            DetailsScreen.Instance.tabHeader.TryChangeTab("SIMPLEINFO");
            yield return Kit.RealSeconds(1.5f);
            o.Append("  effects: ").Append(string.Join(", ", m.GetComponent<Effects>().GetTimeLimitedEffects().Select(x => x.effect.Name))).Append('\n');
            foreach (UnityEngine.UI.ScrollRect sr in DetailsScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())
            {
                sr.verticalNormalizedPosition = 0f;
            }
            yield return Kit.Frames(5);
        }

        private static IEnumerator RoomsOverlay()
        {
            CameraController.Instance.SnapTo(new Vector3(labX + LabW / 2f, labY + LabH / 2f, CameraController.Instance.transform.position.z), 9f);
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.Rooms.ID);
            yield return Kit.RealSeconds(1f);
            yield return Kit.HoverAt(Grid.CellToPosCCC(L(8, 3), Grid.SceneLayer.Move));
        }

        private static IEnumerator Close()
        {
            foreach (InfoDialogScreen s in UnityEngine.Object.FindObjectsOfType<InfoDialogScreen>()) s.Deactivate();
            ManagementMenu.Instance.CloseAll();
            if (OverlayScreen.Instance.mode != OverlayModes.None.ID) OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
            Kit.Deselect();
            yield return Kit.Frames(5);
        }
    }
}
