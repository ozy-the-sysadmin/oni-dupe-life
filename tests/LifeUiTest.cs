// The Life tab, the Colony life screen and the perk window (milestones M8, M9, M10), run with the toolbox's harness from
// the repository root (the oniprobe MCP tools, or <toolbox>\harness\oniprobe.ps1):
//   test tests\LifeUiTest.cs  arg "pose;tab;window;colony"
// and for screenshots (start with size 1280x800):
//   arg "pose;showlife"        then screenshot;   arg "scale:1.35;showlife"   then screenshot
//   arg "showcolony"           then screenshot;   arg "showwindow"            then screenshot
// The steps work on the first four non-Bionic Duplicants by name (A, B, C, D), paused, and leave A's record full of test
// days and its ties set: do not save afterwards.
// Steps (';'-separated):
//   pose        A: partner B, best friend C, rival D; twelve closed days feeding both tracks (a history to chart); then
//               its first track at 68 and its second at 46, "I choose": choices wait at 33 and 66 on the first track
//               and 33 on the second; the 33 card of the first track chosen
//   tab         the Life tab of A shows its five sections in order with the record's values: morale "have / want",
//               the two tracks (name, value, trend arrow, level marks held), the gold row for the oldest waiting
//               choice, a chip per chosen perk, today's gain per track as the record computes it, the chart, eight
//               need rows, the likes, cards for B (PARTNER, first), C (BEST FRIEND) and D (RIVAL) with "N known" in
//               the title, and Lately; every tooltip builds; the Relationships filters change the list
//   window      the gold row's Choose opens the perk window for the oldest choice (its cards are the record's waiting
//               cards, the first selected); choosing the second card grants that perk (remembered, held, the trait on
//               A) and closes the window; "Later" closes it with the choice still waiting
//   colony      the menu has "Colony life" after Research; it opens the screen; the figures match the ledger and the
//               records (partnerships, friendships, rivalries, thriving, perks to choose); the calendar starts today and
//               shows every print day of the next 14 cycles; rivals A-D are under Tensions; the Chronicle page lists
//               the log by cycle; the Relationships page lists every tie; the perks figure opens the perk window;
//               "Choose for me" settles every waiting choice and "I choose" comes back; the close button closes it
//   showlife    select A, open the Life tab, pause (scrolled to the top)
//   showlower   scroll the Life tab to the bottom
//   scroll:<f>  scroll the Life tab to f (1 top, 0 bottom)
//   showcolony  open the Colony life screen, pause
//   showwindow  open the perk window for A (pose first), pause
//   close       close windows and screens, deselect
//   scale:<f>   sets the game's UI scale (every KCanvasScaler; not saved)
//   cleanup     Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DupeLife.Life;
using Klei.AI;
using DupeLife.Social;
using DupeLife.Ui;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class LifeUiTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("LifeUi " + arg, o);
            SaveLife("LifeUiTest", o, arg);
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
                        case "cleanup": RestoreLife("LifeUiTest", o); break;
                        case "pose": e = Pose(o, r); break;
                        case "tab": e = Tab(o, r); break;
                        case "window": e = Window(o, r); break;
                        case "colony": e = Colony(o, r); break;
                        case "showlife": e = ShowLife(r, 1f); break;
                        case "showlower": e = ShowLife(r, 0f); break;
                        case "scroll": e = ShowLife(r, F(p[1])); break;
                        case "showcolony": e = ShowColony(r); break;
                        case "showwindow": e = ShowWindow(r); break;
                        case "close": e = Close(); break;
                        case "scale": e = Scale(p[1]); break;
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

        private static List<MinionIdentity> Ordinary() => Kit.Dupes()
            .Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();

        private static DetailTabHeader Header => DetailsScreen.Instance.tabHeader;

        private static void SetTie(MinionIdentity x, MinionIdentity y, Tie tie)
        {
            SocialLedger l = SocialLedger.Instance;
            l.AddMoment(x, y, MomentKind.SharedMeal);
            PairData p = l.Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            p.Tie = tie;
            float bond = tie == Tie.Partner ? 80f : tie == Tie.BestFriend ? 64f : tie == Tie.Friend ? 52f : tie == Tie.Rival ? -52f : 0f;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            p.Memories.Add(new MemoryData { KindValue = (int)(tie == Tie.Rival ? MomentKind.WokenBySneeze : MomentKind.SharedMeal),
                Actor = tie == Tie.Rival ? SocialLedger.IdOf(y) : 0, Value = bond - p.Compatibility * Tuning.CompatibilityWeight, Start = SocialLedger.Now });
        }

        // ---- pose ----

        private static IEnumerator Pose(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Ordinary();
            while (d.Count < 4 && d.Count > 0)
            {
                // A small save: print one more, as the Printing Pod would (not saved: do not save after this test).
                new MinionStartingStats(GameTags.Minions.Models.Standard, false).Deliver(d[0].transform.GetPosition());
                yield return Kit.Frames(10);
                o.Append("  printed a Duplicant").Append('\n');
                d = Ordinary();
            }
            if (!r.Require(d.Count >= 4, "four non-Bionic Duplicants", "got " + d.Count)) yield break;
            if (!r.Require(SocialLedger.Instance != null && LifeColony.Instance != null, "ledger and perk order present")) yield break;
            Kit.Pause();
            MinionIdentity a = d[0];
            SetTie(a, d[1], Tie.Partner);
            SetTie(a, d[2], Tie.BestFriend);
            SetTie(a, d[3], Tie.Rival);
            LifeColony.SetChooseForMe(false);
            LifeRecord rec = LifeRecord.Of(a);
            rec.ResetForTest();
            rec.SetSocialForTest(85f, 0);
            LifeTrack ta = rec.TrackA, tb = rec.TrackB;
            o.Append("  A = ").Append(a.GetProperName()).Append(", tracks ").Append(ta).Append(" and ").Append(tb).Append('\n');
            LifeEvent[] feedA = Enumerable.Range(0, LifeEvents.Count).Select(i => (LifeEvent)i)
                .Where(e => LifeEvents.TrackOf(e) == ta && LifeEvents.Value(e) > 0f && !LifeEvents.IsLike(e)).ToArray();
            LifeEvent[] feedB = Enumerable.Range(0, LifeEvents.Count).Select(i => (LifeEvent)i)
                .Where(e => LifeEvents.TrackOf(e) == tb && LifeEvents.Value(e) > 0f && !LifeEvents.IsLike(e)).ToArray();
            for (int day = 0; day < 12; day++)
            {
                rec.Add(feedA[day % feedA.Length]);
                if (day % 3 != 2) rec.Add(feedB[day % feedB.Length]);
                if (day % 4 != 3) rec.Add(LifeEvent.WokenByLight);
                rec.Add(LifeEvent.HadFun);
                rec.CloseDay();
            }
            rec.NoteMeal("FieldRation", 2, true);
            rec.NoteBed("Bed");
            rec.NoteToilet("Outhouse");
            SocialLedger l = SocialLedger.Instance;
            l.AddLog(LogKind.BecameFriends, a.GetProperName(), d[2].GetProperName());
            l.AddLog(LogKind.BecamePartners, a.GetProperName(), d[1].GetProperName());
            l.AddLog(LogKind.BecameBestFriends, a.GetProperName(), d[2].GetProperName());
            l.AddLog(LogKind.BecameRivals, a.GetProperName(), d[3].GetProperName());
            rec.SetTrackForTest(ta, 68f);
            rec.SetTrackForTest(tb, 46f);
            rec.Add(feedA[0]);
            rec.Add(LifeEvent.WokenByLight);
            r.Equal(3, rec.PendingCount, "three choices wait (first track 33 and 66, second 33)");
            r.Check(rec.PendingTrack == ta && rec.PendingMilestone == 33, "the oldest choice is " + ta + " 33", rec.PendingTrack + " " + rec.PendingMilestone);
            r.Check(rec.Choose(0), "the 33 card of the first track chosen");
            r.Check(rec.HoldsPerk(ta, 0), "its perk held");
            yield return Kit.Frames(2);
        }

        // ---- tab ----

        private static IEnumerator OpenLife(MinionIdentity m)
        {
            Kit.Select(m.gameObject);
            yield return Kit.Frames(5);
            Header.TryChangeTab(DupeTabs.LifeId);
            yield return Kit.RealSeconds(1.3f);
        }

        private static IEnumerator Tab(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Ordinary();
            MinionIdentity a = d[0];
            LifeRecord rec = LifeRecord.Of(a);
            yield return OpenLife(a);
            LifePanel life = DetailsScreen.Instance.GetActiveTab() as LifePanel;
            if (!r.Require(life != null, "Life tab active")) yield break;
            CollapsibleDetailContentPanel[] order = { life.moraleSection, life.needsSection, life.likesSection, life.relSection, life.latelySection };
            r.Check(order.All(s => s.gameObject.activeSelf), "all five sections shown");
            r.Check(Enumerable.Range(1, 4).All(i => order[i - 1].transform.GetSiblingIndex() < order[i].transform.GetSiblingIndex()), "in the mock-up's order");
            r.Equal((string)DupeLife.Text.SectionMoraleFulfilment, life.moraleSection.HeaderLabel.text, "first section title");

            // Morale
            Klei.AI.Attributes at = a.GetAttributes();
            float have = at.Get(Db.Get().Attributes.QualityOfLife).GetTotalValue(), want = at.Get(Db.Get().Attributes.QualityOfLifeExpectation).GetTotalValue();
            r.Equal(Mathf.RoundToInt(have) + " / " + Mathf.RoundToInt(want), life.moraleValue.text, "morale is the game's, have / want");
            r.Check(life.moodLabel.text.Length > 6, "a mood word", life.moodLabel.text);

            // Tracks
            LifeTrack ta = rec.TrackA, tb = rec.TrackB;
            r.Check(life.fulfilmentBlock.activeSelf, "Fulfilment shown");
            r.Equal(Mathf.RoundToInt((rec.TrackValue(ta) + rec.TrackValue(tb)) / 2f).ToString(), life.fulfilmentValue.text, "Fulfilment = average of the two tracks");
            r.Equal(rec.Thriving, life.thrivingTag.activeSelf, "Thriving tag as the record");
            LifePanel.TrackView va = life.trackViews[0], vb = life.trackViews[1];
            r.Equal(LifeTracks.Name(ta), va.Name.text, "first track name");
            r.Equal("68", va.Value.text, "first track value");
            r.Equal(LifeTracks.Name(tb), vb.Name.text, "second track name");
            r.Equal("46", vb.Value.text, "second track value");
            r.Check(va.Arrow.text == "▲", "first track rising (12 fed days, then 68)", va.Arrow.text);
            r.Check(va.Gold.Shown && va.Gold.Label.text == LifeTracks.Name(ta) + " 66: choose a perk", "gold row for the oldest waiting choice", va.Gold.Label.text);
            r.Check(!vb.Gold.Shown && !life.orphanGoldRow.Shown, "one gold row only");
            r.Equal(1, va.ChipLabels.Count(c => c.transform.parent.gameObject.activeSelf), "one perk chip on the first track");
            string perk = LifePerks.Find(rec.ChosenPerk(ta, 0)).Name();
            r.Equal(perk, va.ChipLabels[0].text, "the chip names the chosen perk");
            r.Equal(UiBitsSigned(rec.TodayGain(ta)), life.todayA.text, "today's gain, first track");
            r.Equal(UiBitsSigned(rec.TodayGain(tb)), life.todayB.text, "today's gain, second track");
            r.Check(life.historyRow.activeSelf, "the chart shown");

            // Needs and likes
            List<string> needs = new[] { life.calories, life.stamina, life.bladder, life.stress, life.social, life.decor, life.hygiene, life.fun }
                .Where(n => n.Root.activeSelf).Select(n => n.Root.name + "=" + n.Value.text).ToList();
            o.Append("  needs: ").Append(string.Join(" | ", needs.ToArray())).Append('\n');
            r.Equal(8, needs.Count, "eight need rows");
            r.Equal(rec.Social >= 70f ? "high" : rec.Social >= 40f ? "ok" : "low", life.social.Value.text, "Social as the record");
            r.Equal(LifeEvents.Describe(LifeEvent.WokenByLight), life.likePeeve.Value.text, "pet peeve (woken by the light on 9 days)");
            o.Append("  likes: ").Append(life.likeMeal.Value.text).Append(" | ").Append(life.likePastime.Value.text).Append(" | ")
                .Append(life.likeInterests.Value.text).Append('\n');

            // Relationships
            List<LifePanel.RelCard> cards = life.cards.Where(c => c.Root.activeSelf).ToList();
            o.Append("  cards: ").Append(string.Join(" | ", cards.Select(c => c.Name.text + " " + c.Tag.text + " " + c.Value.text).ToArray())).Append('\n');
            r.Check(cards.Count >= 3 && cards[0].Other == d[1] && cards[0].Tag.text == "PARTNER", "partner first, tagged PARTNER");
            r.Check(cards.Count >= 3 && cards[1].Other == d[2] && cards[1].Tag.text == "BEST FRIEND", "best friend second");
            r.Check(cards.Count >= 3 && cards[2].Other == d[3] && cards[2].Tag.text == "RIVAL" && cards[2].Value.text.StartsWith("-"), "rival third, negative");
            int known = SocialLedger.Instance.PairsOf(SocialLedger.IdOf(a)).Count(p => SocialLedger.LiveById().ContainsKey(p.Other(SocialLedger.IdOf(a))));
            r.Check(life.relSection.HeaderLabel.text.Contains(known + " known"), "title says " + known + " known", life.relSection.HeaderLabel.text);
            r.Check(cards[2].Memories.text.Contains("▼"), "the rival's memory marked down", cards[2].Memories.text);
            life.filter = LifePanel.Filter.Worst;
            yield return Kit.RealSeconds(1.2f);
            r.Check(life.cards[0].Root.activeSelf && life.cards[0].Other == d[3], "Worst lists the rival first");
            life.filter = LifePanel.Filter.Ties;
            yield return Kit.RealSeconds(1.2f);

            // Lately
            r.Check(life.latelySection.gameObject.activeSelf, "Lately shown");
            o.Append("  lately: ").Append(string.Join(" | ", life.factText.Where(t => t.transform.parent.gameObject.activeSelf).Select(t => t.text).ToArray()))
                .Append(" || ").Append(string.Join(" | ", life.storyText.Where(t => t.transform.parent.gameObject.activeSelf).Select(t => t.text).ToArray())).Append('\n');

            // Tooltips
            int tips = 0, empty = 0;
            foreach (ToolTip tip in life.GetComponentsInChildren<ToolTip>(false))
            {
                if (tip.OnToolTip == null) continue;
                string text = tip.OnToolTip();
                tips++;
                if (string.IsNullOrEmpty(text)) { empty++; o.Append("  empty tooltip on ").Append(tip.gameObject.name).Append('\n'); }
            }
            o.Append("  today tooltip: ").Append(life.TodayTooltip().Replace("\n", " / ")).Append('\n');
            r.AtLeast(15, tips, "tooltips on the tab");
            r.Equal(0, empty, "every shown tooltip has text");
        }

        private static string UiBitsSigned(float v)
        {
            string text = v.ToString("0.#");
            return v > 0f && text != "0" ? "+" + text : text;
        }

        // ---- window ----

        private static IEnumerator Window(StringBuilder o, Report r)
        {
            MinionIdentity a = Ordinary()[0];
            LifeRecord rec = LifeRecord.Of(a);
            yield return OpenLife(a);
            LifePanel life = DetailsScreen.Instance.GetActiveTab() as LifePanel;
            if (!r.Require(life != null && life.trackViews[0].Gold.Shown, "gold row shown")) yield break;
            LifeTrack track = rec.PendingTrack;
            int level = rec.PendingMilestone;
            List<LifeCard> waiting = rec.PendingCards;
            life.trackViews[0].Gold.Button.onClick.Invoke();
            yield return Kit.Frames(5);
            PerkWindow w = PerkWindow.Current;
            if (!r.Require(w != null && w.gameObject.activeInHierarchy, "Choose opens the perk window")) yield break;
            r.Check(w.Minion == a, "for A");
            r.Equal(string.Join(",", waiting.Select(c => c.TraitId).ToArray()), string.Join(",", w.Cards.Select(c => c.TraitId).ToArray()), "the record's waiting cards");
            r.Equal(0, w.Selected, "first card selected");
            List<string> texts = Kit.Texts(w.gameObject);
            o.Append("  window: ").Append(string.Join(" | ", texts.ToArray())).Append('\n');
            r.Check(texts.Any(t => t.Contains(a.GetProperName().ToUpperInvariant()) && t.Contains(level.ToString())), "title names A and the level");

            // Later: closes, nothing chosen
            w.Deactivate();
            yield return Kit.Frames(3);
            r.Check(PerkWindow.Current == null, "Later closes the window");
            r.Check(rec.PendingTrack == track && rec.PendingMilestone == level, "the choice still waits");

            life.trackViews[0].Gold.Button.onClick.Invoke();
            yield return Kit.Frames(5);
            w = PerkWindow.Current;
            if (!r.Require(w != null && w.Cards.Count >= 2, "window again, two cards or more")) yield break;
            string pick = w.Cards[1].TraitId;
            w.Select(1);
            w.Confirm();
            yield return Kit.Frames(3);
            int levelIndex = Array.IndexOf(LifeRecord.Milestones, level);
            r.Check(PerkWindow.Current == null, "Choose closes the window");
            r.Equal(pick, rec.ChosenPerk(track, levelIndex), "the second card is remembered at that level");
            r.Check(rec.HoldsPerk(track, levelIndex), "and held (the track is at the level)");
            r.Check(a.GetComponent<Klei.AI.Traits>().HasTrait(pick), "the perk's trait is on A");
            yield return Kit.RealSeconds(1.2f);
            r.Equal(2, life.trackViews[0].ChipLabels.Count(c => c.transform.parent.gameObject.activeSelf), "two perk chips now");
            r.Check(life.trackViews[1].Gold.Shown, "the next choice (second track 33) moves its gold row", life.trackViews[1].Gold.Label.text);
        }

        // ---- colony ----

        private static IEnumerator Colony(StringBuilder o, Report r)
        {
            ManagementMenu menu = ManagementMenu.Instance;
            int research = menu.toggles.FindIndex(t => t == menu.researchInfo.toggle);
            int ours = menu.toggles.FindIndex(t => t.name == "Toggle:" + DupeLife.Text.ColonyLife);
            o.Append("  menu: ").Append(string.Join(", ", menu.toggles.Select(t => t.name).ToArray())).Append('\n');
            r.Check(ours > research && research >= 0, "Colony life after Research in the menu", "at " + ours + ", Research at " + research);
            Kit.Deselect();
            r.Check(ColonyLifeMenu.Open(), "Colony life opens");
            yield return Kit.RealSeconds(1.2f);
            ColonyLifeScreen s = ColonyLifeScreen.Instance;
            if (!r.Require(s != null && s.gameObject.activeInHierarchy, "screen shown")) yield break;
            r.Check(menu.IsScreenOpen(s), "as the menu's open screen");
            o.Append("  parent: ").Append(s.transform.parent.name).Append(", window ").Append(((RectTransform)s.transform.GetChild(0)).rect.size).Append('\n');

            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            List<PairData> ties = SocialLedger.Instance.Pairs.Where(p => p.Tie != Tie.None && live.ContainsKey(p.A) && live.ContainsKey(p.B)).ToList();
            r.Equal(ties.Count(p => p.Tie == Tie.Partner).ToString(), s.kpiPartners.Number.text, "partnerships");
            r.Equal(ties.Count(p => p.Tie == Tie.Friend || p.Tie == Tie.BestFriend).ToString(), s.kpiFriends.Number.text, "friendships");
            r.Equal(ties.Count(p => p.Tie == Tie.Rival).ToString(), s.kpiRivals.Number.text, "rivalries");
            List<LifeRecord> recs = Kit.Dupes().Select(m => LifeRecord.Of(m)).Where(x => x != null).ToList();
            r.Equal(recs.Count(x => x.Thriving).ToString(), s.kpiThriving.Number.text, "thriving");
            int pending = recs.Sum(x => x.PendingCount);
            r.Equal(pending.ToString(), s.kpiPerks.Number.text, "perks to choose");
            o.Append("  ").Append(s.tracksLine.text).Append('\n');
            r.Check(s.tracksLine.text.Contains(LifeTracks.Name(LifeTrack.Craft)) && s.tracksLine.text.Contains(LifeTracks.Name(LifeTrack.Expression)), "tracks followed, all six named");

            int cycle = SocialLedger.Cycle;
            r.Equal((cycle + 1).ToString(), s.days[0].Number.text, "the calendar starts today");
            int printDays = Kit.Dupes().Count(m => SocialLedger.CyclesToPrintDay(m, cycle) < ColonyLifeScreen.CalendarDays);
            int printShown = s.days.Sum(day => day.Events.Count(e => e.transform.parent.gameObject.activeSelf && e.text.EndsWith("print day")));
            r.Equal(printDays, printShown, "every print day of the next 14 cycles");
            r.Check(s.tensions.Root.activeSelf && s.tensions.Items.Any(i => i.Root.activeSelf && i.Names.text.Contains(Ordinary()[3].GetProperName())), "the rivals are under Tensions");

            s.ShowPage(ColonyLifeScreen.Page.Chronicle);
            yield return Kit.Frames(3);
            int logged = SocialLedger.Instance.Log.Count;
            List<string> chron = Kit.Texts(s.gameObject);
            o.Append("  chronicle: ").Append(string.Join(" | ", chron.Take(12).ToArray())).Append('\n');
            r.Check(logged == 0 || chron.Any(t => t.StartsWith("CYCLE ")), "the chronicle lists the log by cycle", logged + " entries");
            s.ShowPage(ColonyLifeScreen.Page.Relationships);
            yield return Kit.Frames(3);
            int tieLines = s.GetComponentsInChildren<LocText>(false).Count(l => l.gameObject.name == "Names");
            r.Equal(ties.Count, tieLines, "one line per tie");
            s.ShowPage(ColonyLifeScreen.Page.Overview);
            yield return Kit.Frames(3);

            if (pending > 0)
            {
                s.kpiPerks.Root.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return Kit.Frames(5);
                r.Check(PerkWindow.Current != null, "the perks figure opens the perk window");
                PerkWindow.Current?.Deactivate();
                yield return Kit.Frames(3);
                s.orderChooseForMe.transform.parent.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return Kit.Frames(3);
                r.Check(LifeColony.ChooseForMe, "Choose for me set");
                r.Equal(0, recs.Sum(x => x.PendingCount), "every waiting choice settled");
                r.Equal("0", s.kpiPerks.Number.text, "perks to choose: 0");
                s.orderIChoose.transform.parent.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return Kit.Frames(3);
                r.Check(!LifeColony.ChooseForMe, "I choose back");
            }
            menu.CloseAll();
            yield return Kit.Frames(3);
            r.Check(!s.gameObject.activeSelf, "closed through the menu");
        }

        // ---- views ----

        private static IEnumerator ShowLife(Report r, float at)
        {
            MinionIdentity a = Ordinary()[0];
            if (at >= 1f)
            {
                yield return OpenLife(a);
            }
            foreach (UnityEngine.UI.ScrollRect sr in DetailsScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())
            {
                sr.verticalNormalizedPosition = at;
            }
            yield return Kit.RealSeconds(0.5f);
            Kit.Pause();
            r.Check(DetailsScreen.Instance.GetActiveTab() is LifePanel, "Life open");
        }

        private static IEnumerator ShowColony(Report r)
        {
            Kit.Deselect();
            yield return Kit.Frames(3);
            r.Check(ColonyLifeMenu.Open(), "Colony life opens");
            yield return Kit.RealSeconds(1.2f);
            Kit.Pause();
        }

        private static IEnumerator ShowWindow(Report r)
        {
            MinionIdentity a = Ordinary()[0];
            yield return OpenLife(a);
            r.Check(PerkWindow.Open(a) != null, "perk window open");
            yield return Kit.RealSeconds(0.8f);
        }

        private static IEnumerator Close()
        {
            PerkWindow.Current?.Deactivate();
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
    }
}
