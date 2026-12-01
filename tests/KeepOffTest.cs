// Data of a part that is off stays in the colony, inert, and comes back when the part is on again. Run with the
// toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1); options are read at load, so each
// switch needs a restart:
//   session 1 (all on):  SharedBedTest "setup;sleep"; DupeLifeLab "keep;stage" ("keep": SharedBed's partners stay, see
//                        TestLab.SaveLife); KeepOffTest "seed:KeepOff_On;write:off"
//   session 2 (off):     KeepOffTest "never" (on the default save); TestLab.Load KeepOff_On; KeepOffTest "off;save:KeepOff_Off;write:on"
//   session 3 (on):      TestLab.Load KeepOff_Off; KeepOffTest "back;write:on"
// Steps (';'-separated):
//   seed:<name>   a Duplicant with no closed day closes one (a cycle-1 colony has none); note every pair (names,
//                 tie, bond, mood, memories), every Comfy Bed whose side B is owned (cell, owner), the planner's orders and plans (print days set to Everyone and a dinner planned first), then
//                 pause and save to <name>.sav
//   write:<on|off> write the mod's config.json in the running profile with every saved part (Social, SharedBed,
//                 Fulfilment, SocialNeed, PartnerBedroom, Parties, GameTable) on or off ("on" deletes it)
//   never         every part off: a colony that never used them has no ledger, no SharedBed component, no Duplicant
//                 record, no planner, no cake
//   off           every part off: the ledger, the beds and the Duplicants' days are back as noted; 60 game seconds change nothing
//                 (no decay, no presence check); no side B is spawned
//   back          both on again: the ledger and side B's owners are as noted (checked paused, right after the load;
//                 today's list may only have gained events, as when a Duplicant was asleep in the save), and side B
//                 is spawned and owned again
//   save:<name>   pause and save to <name>.sav
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Core;
using DupeLife.Events;
using DupeLife.Life;
using DupeLife.Places;
using DupeLife.Social;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class KeepOffTest
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "keepoff.txt");

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Keep off " + arg, o);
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
                        case "seed": Seed(o, r); Save(p[1], o); break;
                        case "save": Save(p[1], o); break;
                        case "write": Write(p[1] == "on", o); break;
                        case "never": Never(r); e = UiOff(o, r); break;
                        case "off": e = Concat(Off(o, r), UiOff(o, r)); break;
                        case "back":
                            Compare(o, r, "after turning on again", true);
                            r.Check(UnityEngine.Object.FindObjectsOfType<SharedBed>().Any(b => b.IsShared), "side B is back, owned");
                            break;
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

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>One line per pair and per shared bed, by names and cells (instance ids change between launches).</summary>
        private static List<string> Snapshot()
        {
            List<string> lines = new List<string>();
            SocialLedger l = SocialLedger.Instance;
            if (l != null)
            {
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                Func<int, string> name = id => live.TryGetValue(id, out MinionIdentity m) ? m.GetProperName() : "#" + id;
                foreach (PairData p in l.Pairs)
                {
                    lines.Add("pair " + name(p.A) + "-" + name(p.B) + " tie=" + p.Tie + " bond=" + F(p.Bond) + " mood=" + F(p.Mood)
                        + " mem=" + string.Join(",", p.Memories.Select(m => m.Kind + ":" + F(m.Value) + "@" + F(m.Start)).ToArray()));
                }
                lines.Add("log " + l.Log.Count);
            }
            foreach (MinionIdentity m in Kit.Dupes())
            {
                LifeRecord rec = m.GetComponent<LifeRecord>();
                if (rec != null)
                {
                    lines.Add("life " + m.GetProperName() + " day=" + rec.Day + " today=" + string.Join(",", rec.TodayRaw.Select(k => k.ToString()).ToArray())
                        + " hist=" + string.Join(",", rec.History.Select(F).ToArray()) + " f=" + F(rec.Fulfilment) + " social=" + F(rec.Social)
                        + " low=" + rec.LowDays + " meal=" + (rec.FavouriteMeal?.Id ?? "-") + " peeve=" + rec.PetPeeve
                        + " tracks=" + rec.TrackA + ":" + F(rec.TrackValue(rec.TrackA)) + "," + rec.TrackB + ":" + F(rec.TrackValue(rec.TrackB))
                        + " thriving=" + rec.Thriving + " pending=" + rec.PendingCount);
                }
            }
            LifePlanner planner = SaveGame.Instance.GetComponent<LifePlanner>();
            if (planner != null)
            {
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                lines.Add("orders print=" + planner.PrintDays + " anniversaries=" + planner.Anniversaries + " memorials=" + planner.Memorials + " regular=" + planner.RegularEvery);
                foreach (PlannedEvent p in planner.Plans)
                {
                    lines.Add("plan " + p.Kind + " cycle=" + p.Cycle + " who=" + LifePlanner.NameOf(live, p.Who) + " other=" + LifePlanner.NameOf(live, p.Other)
                        + " standing=" + p.Standing);
                }
            }
            foreach (SharedBed bed in UnityEngine.Object.FindObjectsOfType<SharedBed>())
            {
                MinionAssignablesProxy owner = bed.SavedSideBOwner;
                if (owner != null)
                {
                    lines.Add("bed " + Grid.PosToCell(bed) + " sideB=" + owner.GetProperName());
                }
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        private static void Seed(StringBuilder o, Report r)
        {
            // Planned events to keep: an order away from its default and a dinner for the first two Duplicants.
            LifePlanner planner = LifePlanner.Instance;
            List<MinionIdentity> two = Kit.Dupes().OrderBy(m => m.GetProperName(), StringComparer.Ordinal).Take(2).ToList();
            if (r.Require(planner != null && two.Count == 2, "the planner and two Duplicants"))
            {
                planner.SetPrintDays(GuestOrder.Everyone);
                if (!planner.Plans.Any(p => p.Kind == EventKind.Dinner))
                {
                    PlannedEvent dinner = planner.Add(EventKind.Dinner, SocialLedger.Cycle + 9);
                    dinner.Who = SocialLedger.IdOf(two[0]);
                    dinner.Other = SocialLedger.IdOf(two[1]);
                }
            }
            // A cycle-1 colony, with SharedBed's partners on fresh records, has closed no day yet: each Duplicant without
            // one closes a day (CloseDay, the NewDay roll's own call) so there are days to keep.
            foreach (MinionIdentity m in Kit.Dupes())
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (rec != null && rec.History.Count == 0)
                {
                    rec.Add(LifeEvent.Showered);
                    rec.CloseDay();
                }
            }
            List<string> lines = Snapshot();
            foreach (string line in lines) o.Append("  ").Append(line).Append('\n');
            r.Check(lines.Any(x => x.StartsWith("pair ") && !x.Contains("tie=None")), "some ties to keep");
            r.Check(lines.Any(x => x.StartsWith("bed ")), "a Comfy Bed with side B owned");
            r.Check(lines.Any(x => x.StartsWith("life ") && !x.Contains(" hist= ")), "a Duplicant's days to keep");
            r.Check(lines.Any(x => x.StartsWith("plan Dinner")) && lines.Any(x => x.Contains("print=Everyone")), "planned events and orders to keep");
            File.WriteAllLines(StateFile, lines.ToArray());
        }

        private static void Save(string name, StringBuilder o)
        {
            Kit.Pause();
            o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + name + ".sav", false, false)).Append('\n');
        }

        private static void Write(bool on, StringBuilder o)
        {
            string path = Options.FilePath;
            if (on)
            {
                if (File.Exists(path)) File.Delete(path);
                o.Append("  deleted ").Append(path).Append('\n');
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "{ \"Social\": false, \"SharedBed\": false, \"Fulfilment\": false, \"SocialNeed\": false, \"PartnerBedroom\": false, \"Parties\": false, \"GameTable\": false }");
            o.Append("  wrote ").Append(path).Append('\n');
        }

        private static void Never(Report r)
        {
            r.Check(!Assets.GetBuildingDef(DupeLife.Places.GameTableConfig.ID).ShowInBuildMenu, "the Game Table is not offered");
            r.Check(!Options.Instance.Social && !Options.Instance.SharedBed, "Social and SharedBed off");
            r.Check(SaveGame.Instance.GetComponent<SocialLedger>() == null, "a colony that never used Social has no ledger");
            r.Check(SaveGame.Instance.GetComponent<LifeColony>() == null, "nor a perk standing order");
            r.Check(SaveGame.Instance.GetComponent<LifePlanner>() == null, "nor a planner of events");
            r.Equal(0, DupeLifeCake.Live.Count, "no party cake");
            r.Equal(0, UnityEngine.Object.FindObjectsOfType<SharedBed>().Length, "no SharedBed component where none was saved");
            GameObject prefab = Assets.GetPrefab(LuxuryBedConfig.ID);
            r.Check(prefab.GetComponent<SharedBed>() == null, "the Comfy Bed prefab is vanilla");
            r.Check(Kit.Dupes().All(m => m.GetComponent<LifeRecord>() == null), "a colony that never used Fulfilment has no records");
            r.Check(Assets.GetPrefab(MinionConfig.ID).GetComponent<LifeRecord>() == null, "the Duplicant prefab has no record");
            r.Check(!Db.Get().effects.resources.Any(e => e.Id.StartsWith("DupeLife_")), "no Dupe Life effect is registered");
            r.Check(!Db.Get().traits.resources.Any(t => t.Id.StartsWith("DupeLife_")), "no perk is registered");
            r.Check(Db.Get().Attributes.TryGet(LifePerks.SkillExperienceId) == null, "nor the skill-experience attribute");
        }

        private static IEnumerator Concat(IEnumerator first, IEnumerator second)
        {
            while (first.MoveNext()) yield return first.Current;
            while (second.MoveNext()) yield return second.Current;
        }

        /// <summary>
        /// With the saved parts off, the UI offers nothing of them: no Colony life entry in the top-right menu, and the
        /// Life tab shows the game's morale and needs only (no Fulfilment, likes, relationships or lately).
        /// </summary>
        private static IEnumerator UiOff(StringBuilder o, Report r)
        {
            r.Check(!ManagementMenu.Instance.ScreenInfoMatch.Values.Any(d => d.screen is DupeLife.Ui.ColonyLifeScreen), "no Colony life entry in the menu");
            r.Check(DupeLife.Ui.ColonyLifeScreen.Instance == null, "no Colony life screen");
            MinionIdentity m = Kit.Dupes().FirstOrDefault();
            if (!r.Require(m != null, "a Duplicant")) yield break;
            Kit.Select(m.gameObject);
            yield return Kit.Frames(5);
            if (!r.Require(DetailsScreen.Instance.tabHeader.TryChangeTab(DupeLife.Ui.DupeTabs.LifeId), "Life tab opens")) yield break;
            yield return Kit.RealSeconds(1.5f);
            DupeLife.Ui.LifePanel life = DetailsScreen.Instance.GetActiveTab() as DupeLife.Ui.LifePanel;
            if (!r.Require(life != null, "Life tab active")) yield break;
            o.Append("  Life sections shown: ").Append(string.Join(", ", new[] { life.moraleSection, life.needsSection, life.likesSection, life.relSection, life.latelySection }
                .Where(x => x.gameObject.activeSelf).Select(x => x.HeaderLabel.text).ToArray())).Append('\n');
            r.Check(life.moraleSection.gameObject.activeSelf && !life.fulfilmentBlock.activeSelf, "morale shown, no Fulfilment");
            r.Check(life.needsSection.gameObject.activeSelf && !life.social.Root.activeSelf, "needs shown, no Social need");
            r.Check(!life.likesSection.gameObject.activeSelf && !life.relSection.gameObject.activeSelf && !life.latelySection.gameObject.activeSelf,
                "no Likes, Relationships or Lately");
            r.Check(DupeLife.Ui.PerkWindow.Open(m) == null, "no perk window");
            Kit.Deselect();
            yield return Kit.Frames(3);
        }

        /// <summary>
        /// The snapshot against the one noted. With <paramref name="newToday"/> (the parts running again), today's list
        /// of a Duplicant may have gained events since the load (one asleep in the save notes their sleep as soon as the
        /// record runs): the noted events must all still be there, the rest of the line equal.
        /// </summary>
        private static void Compare(StringBuilder o, Report r, string when, bool newToday = false)
        {
            List<string> want = File.ReadAllLines(StateFile).ToList();
            List<string> got = Snapshot();
            foreach (string line in got) o.Append("  ").Append(line).Append('\n');
            if (newToday)
            {
                List<string> gained = new List<string>();
                for (int i = 0; i < got.Count; i++)
                {
                    string rest = WithoutToday(got[i], out HashSet<string> after);
                    string old = want.FirstOrDefault(w => w.StartsWith("life ", StringComparison.Ordinal) && WithoutToday(w, out _) == rest);
                    if (old == null) continue;
                    WithoutToday(old, out HashSet<string> before);
                    if (!before.IsSubsetOf(after)) continue;
                    if (after.Count > before.Count) gained.Add(got[i].Split(' ')[1] + " +" + string.Join(",", after.Except(before).ToArray()));
                    got[i] = old;
                }
                if (gained.Count > 0) o.Append("  today gained since the load (allowed): ").Append(string.Join("; ", gained.ToArray())).Append('\n');
            }
            r.Check(want.Count > 0 && want.SequenceEqual(got), "ledger and side B owners as saved, " + when,
                "missing: " + string.Join(" | ", want.Except(got).ToArray()) + " extra: " + string.Join(" | ", got.Except(want).ToArray()));
        }

        /// <summary>A "life" line without its today= field, and that field's events.</summary>
        private static string WithoutToday(string line, out HashSet<string> today)
        {
            today = new HashSet<string>();
            int a = line.IndexOf(" today=", StringComparison.Ordinal);
            int b = a < 0 ? -1 : line.IndexOf(" hist=", a, StringComparison.Ordinal);
            if (b < 0) return line;
            foreach (string k in line.Substring(a + 7, b - a - 7).Split(',')) if (k.Length > 0) today.Add(k);
            return line.Substring(0, a) + line.Substring(b);
        }

        private static IEnumerator Off(StringBuilder o, Report r)
        {
            r.Check(!Options.Instance.Social && !Options.Instance.SharedBed, "Social and SharedBed off");
            SocialLedger l = SocialLedger.Instance;
            r.Check(l != null && !SocialLedger.Running, "the saved ledger is loaded and idle");
            Compare(o, r, "after loading with the parts off");
            int ticks = l != null ? l.PresenceTicks : -1;
            yield return RunFor(60f);
            Compare(o, r, "after 60 game seconds off");
            r.Equal(ticks, l != null ? l.PresenceTicks : -1, "no presence check while off");
            r.Check(UnityEngine.Object.FindObjectsOfType<SharedBed>().All(b => b.SideB == null), "no side B spawned while off");
            r.Equal(0, UnityEngine.Object.FindObjectsOfType<SharedBedSide>().Length, "no side B entity");
            r.Check(!LifeRecord.Running && LifeRecord.Live.Count == 0, "the kept records are idle");
            r.Check(!LifePlanner.Running && LifePlanner.Instance != null, "the kept planner is loaded and idle");
            r.Check(Kit.Dupes().All(m => !m.GetComponent<Klei.AI.Traits>().TraitList.Any(t => t.Id.StartsWith("DupeLife_"))
                && !m.GetComponent<Klei.AI.Effects>().HasEffect(LifePerks.ThrivingEffect)), "no perk or Thriving while off");
        }
    }
}
