using System.Collections.Generic;
using DupeLife.Core;
using DupeLife.Life;
using DupeLife.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DupeLife.Ui
{
    /// <summary>The Overview page of the colony screen.</summary>
    internal sealed partial class ColonyLifeScreen
    {
        private const int WatchMax = 4;
        private const int LatelyLines = 10;
        private const int LatelyCycles = 6;
        private const float GriefCycles = 3f;
        private const float ApartCycles = 3f;

        internal Kpi kpiPartners, kpiFriends, kpiRivals, kpiLonely, kpiCohesion, kpiThriving, kpiPerks;
        internal LocText tracksLine;
        private GameObject tracksRow;
        internal readonly DayCell[] days = new DayCell[CalendarDays];
        internal WatchGroup tensions, lonely, grieving, apart;
        internal LocText calmLabel;
        private GameObject ordersPane;
        internal GameObject perksOrder;
        internal LocText orderIChoose, orderChooseForMe;
        private Image orderIChooseBox, orderChooseForMeBox;
        private GameObject latelyPane;
        private Pool<ChronLine> latelyLines;
        internal LocText latelyEmpty;

        private readonly List<MinionIdentity> dupes = new List<MinionIdentity>();
        private readonly List<string> waiting = new List<string>();
        private readonly int[] trackCounts = new int[LifeTracks.Count];
        private readonly List<string> trackItems = new List<string>();

        private GameObject BuildOverview(Transform parent)
        {
            VerticalLayoutGroup page = UiBits.Column(parent, "Overview", 0f);

            HorizontalLayoutGroup kpis = UiBits.Row(page.transform, "Figures", 8f);
            UiBits.Pad(kpis, 12, 12, 8, 4);
            kpiPartners = new Kpi(kpis.transform, "Partnerships", Text.KpiPartnerships, UiBits.Partner);
            kpiFriends = new Kpi(kpis.transform, "Friendships", Text.KpiFriendships, UiBits.Friend);
            kpiRivals = new Kpi(kpis.transform, "Rivalries", Text.KpiRivalries, UiBits.Rival);
            kpiLonely = new Kpi(kpis.transform, "Lonely", Text.KpiLonely, UiBits.Warn);
            kpiCohesion = new Kpi(kpis.transform, "Cohesion", Text.KpiCohesion, UiBits.Friend);
            UiBits.Tip(kpiCohesion.Root, () => Text.KpiCohesionTooltip);
            kpiThriving = new Kpi(kpis.transform, "Thriving", Text.KpiThriving, UiBits.Lilac);
            UiBits.Tip(kpiThriving.Root, ThrivingTooltip);
            kpiPerks = new Kpi(kpis.transform, "Perks", Text.KpiPerks, UiBits.DarkGold);
            Outline gold = kpiPerks.Root.AddComponent<Outline>();
            gold.effectColor = UiBits.DarkGold;
            UiBits.Tip(kpiPerks.Root, () => waiting.Count > 0 ? string.Format(Text.KpiPerksTooltip, string.Join(", ", waiting)) : (string)Text.KpiPerksNoneTooltip);
            UiBits.Click(kpiPerks.Root.GetComponent<Image>(), OpenNextChoice);

            HorizontalLayoutGroup tracks = UiBits.Row(page.transform, "Tracks", 0f);
            UiBits.Pad(tracks, 12, 12, 0, 8);
            tracksRow = tracks.gameObject;
            tracksLine = UiBits.Label(tracks.transform, "Line", 0.85f, UiBits.Hex(0xc3c7d2));
            UiBits.Tip(tracksLine.gameObject, () => string.Format(Text.TracksFollowedTooltip, dupes.Count));
            Rule(page.transform);

            VerticalLayoutGroup cal = UiBits.Column(page.transform, "Calendar", 4f);
            UiBits.Pad(cal, 12, 12, 8, 8);
            SectionHead(cal.transform, "Head", string.Format(Text.CalendarTitle, CalendarDays));
            HorizontalLayoutGroup row = UiBits.Row(cal.transform, "Days", 3f, TextAnchor.UpperLeft);
            row.childForceExpandHeight = true;
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new DayCell(row.transform, i);
            }
            Rule(page.transform);

            HorizontalLayoutGroup body = UiBits.Row(page.transform, "Body", 0f, TextAnchor.UpperLeft);
            body.childForceExpandHeight = true;

            VerticalLayoutGroup watch = Pane(body.transform, "Watch");
            SectionHead(watch.transform, "Head", Text.WatchTitle);
            tensions = new WatchGroup(watch.transform, "Tensions", Text.WatchTensions, UiBits.Rival, Text.WatchTensionsAct, OpenSchedule);
            lonely = new WatchGroup(watch.transform, "Lonely", Text.WatchLonely, UiBits.Warn, Text.WatchLonelyAct, null);
            grieving = new WatchGroup(watch.transform, "Grieving", Text.WatchGrieving, UiBits.Hex(0xa9aec0), null, null);
            apart = new WatchGroup(watch.transform, "Apart", Text.WatchApart, UiBits.Partner, null, null);
            calmLabel = UiBits.Label(watch.transform, "Calm", 0.95f, UiBits.DarkDim);
            UiBits.SetText(calmLabel, Text.WatchCalm);

            VerticalLayoutGroup orders = Pane(body.transform, "Orders");
            ordersPane = orders.gameObject;
            SectionHead(orders.transform, "Head", Text.OrdersTitle);
            VerticalLayoutGroup perks = UiBits.Column(orders.transform, "Perks", 2f);
            UiBits.Pad(perks, 0, 0, 4, 4);
            perksOrder = perks.gameObject;
            HorizontalLayoutGroup perkRow = UiBits.Row(perks.transform, "Row", 8f);
            LocText perkName = UiBits.Label(perkRow.transform, "Name", 0.95f, UiBits.DarkText);
            UiBits.SetText(perkName, Text.OrderPerks);
            UiBits.Size(perkName, flexWidth: 1f);
            HorizontalLayoutGroup seg = UiBits.Row(perkRow.transform, "Seg", 1f);
            orderIChoose = UiBits.TextButton(seg.transform, "IChoose", UiBits.DarkSeg, UiBits.Hex(0xc8ccd6), 0.85f, () => SetChooseForMe(false), out orderIChooseBox);
            UiBits.SetText(orderIChoose, Text.OrderIChoose);
            orderChooseForMe = UiBits.TextButton(seg.transform, "ChooseForMe", UiBits.DarkSeg, UiBits.Hex(0xc8ccd6), 0.85f, () => SetChooseForMe(true), out orderChooseForMeBox);
            UiBits.SetText(orderChooseForMe, Text.OrderChooseForMe);
            LocText note = UiBits.Label(perks.transform, "Note", 0.85f, UiBits.DarkDim, wrap: true);
            UiBits.SetText(note, Text.OrderPerksNote);

            VerticalLayoutGroup lately = Pane(body.transform, "Lately");
            latelyPane = lately.gameObject;
            HorizontalLayoutGroup lhead = UiBits.Row(lately.transform, "Head", 8f);
            LocText lt = SectionHead(lhead.transform, "Title", Text.LatelyTitle);
            UiBits.Size(lt, flexWidth: 1f);
            LocText link = UiBits.Label(lhead.transform, "Link", 0.85f, UiBits.DarkLink);
            UiBits.SetText(link, Text.ColonyChronicle);
            UiBits.Click(link, () => ShowPage(Page.Chronicle));
            VerticalLayoutGroup list = UiBits.Column(lately.transform, "Lines", 1f);
            latelyLines = new Pool<ChronLine>(list.transform, (p, i) => new ChronLine(p, i), l => l.Root);
            latelyEmpty = UiBits.Label(lately.transform, "Empty", 0.95f, UiBits.DarkDim);
            UiBits.SetText(latelyEmpty, Text.NothingYet);
            return page.gameObject;
        }

        private static void Rule(Transform parent)
        {
            Image rule = UiBits.Box(parent, "Rule", UiBits.DarkLine);
            UiBits.Size(rule, height: 1f, flexWidth: 1f);
        }

        private static VerticalLayoutGroup Pane(Transform parent, string name)
        {
            VerticalLayoutGroup pane = UiBits.Column(parent, name, 3f);
            UiBits.Pad(pane, 12, 12, 8, 10);
            LayoutElement e = UiBits.Size(pane, flexWidth: 1f);
            e.preferredWidth = 0f;
            e.minWidth = 0f;
            return pane;
        }

        private static void OpenSchedule()
        {
            if (ManagementMenu.Instance != null)
            {
                ManagementMenu.Instance.OpenSchedule();
            }
        }

        private static void SetChooseForMe(bool on)
        {
            LifeColony.SetChooseForMe(on);
            Instance?.Refresh();
        }

        /// <summary>Opens the perk window for the first Duplicant with a choice waiting.</summary>
        internal static void OpenNextChoice()
        {
            if (!Options.Instance.Fulfilment)
            {
                return;
            }
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                LifeRecord r = LifeRecord.Of(m);
                if (r != null && r.PendingCount > 0)
                {
                    PerkWindow.Open(m);
                    return;
                }
            }
        }

        private string ThrivingTooltip()
        {
            int thriving = 0, counted = 0;
            foreach (LifeRecord r in LifeRecord.Live)
            {
                if (r != null)
                {
                    counted++;
                    thriving += r.Thriving ? 1 : 0;
                }
            }
            return string.Format(Text.KpiThrivingTooltip, thriving, counted);
        }

        private void FillOverview()
        {
            dupes.Clear();
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null)
                {
                    dupes.Add(m);
                }
            }
            bool social = SocialLedger.Running && SocialLedger.Instance != null;
            bool fulfilment = Options.Instance.Fulfilment;
            bool need = Options.Instance.SocialNeed;
            int partners = 0, friends = 0, rivals = 0;
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            if (social)
            {
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (p.Tie == Tie.None || !live.ContainsKey(p.A) || !live.ContainsKey(p.B))
                    {
                        continue;
                    }
                    partners += p.Tie == Tie.Partner ? 1 : 0;
                    friends += p.Tie == Tie.Friend || p.Tie == Tie.BestFriend ? 1 : 0;
                    rivals += p.Tie == Tie.Rival ? 1 : 0;
                }
            }
            kpiPartners.Fill(social, partners.ToString());
            kpiFriends.Fill(social, friends.ToString());
            kpiRivals.Fill(social, rivals.ToString());
            int lonelyCount = 0, thriving = 0, perks = 0;
            waiting.Clear();
            System.Array.Clear(trackCounts, 0, trackCounts.Length);
            foreach (MinionIdentity m in dupes)
            {
                LifeRecord r = LifeRecord.Of(m);
                if (r == null)
                {
                    continue;
                }
                lonelyCount += need && r.IsLonely ? 1 : 0;
                if (!fulfilment)
                {
                    continue;
                }
                thriving += r.Thriving ? 1 : 0;
                if (r.PendingCount > 0)
                {
                    perks += r.PendingCount;
                    waiting.Add(m.GetProperName());
                }
                if (LifeTracks.Valid(r.TrackA))
                {
                    trackCounts[(int)r.TrackA]++;
                }
                if (LifeTracks.Valid(r.TrackB))
                {
                    trackCounts[(int)r.TrackB]++;
                }
            }
            kpiLonely.Fill(need, lonelyCount.ToString());
            int ties = friends + rivals;
            float share = ties > 0 ? friends / (float)ties : 1f;
            kpiCohesion.Fill(social, share >= 0.75f ? Text.CohesionGood : share >= 0.5f ? (string)Text.CohesionFair : Text.CohesionPoor,
                share >= 0.75f ? UiBits.Friend : share >= 0.5f ? UiBits.Warn : UiBits.Rival);
            kpiThriving.Fill(fulfilment, thriving.ToString());
            kpiPerks.Fill(fulfilment, perks.ToString());

            trackItems.Clear();
            for (int t = 0; t < LifeTracks.Count; t++)
            {
                trackItems.Add(string.Format(Text.TracksFollowedItem, LifeTracks.Name((LifeTrack)t), trackCounts[t]));
            }
            UiBits.SetActive(tracksRow.transform, fulfilment);
            UiBits.SetText(tracksLine, string.Format(Text.TracksFollowed, string.Join(" · ", trackItems)));

            FillCalendar(live, social);
            FillWatch(live, social, need);
            UiBits.SetActive(ordersPane.transform, fulfilment && LifeColony.Instance != null);
            bool forMe = LifeColony.ChooseForMe;
            orderIChooseBox.color = forMe ? UiBits.DarkSeg : UiBits.DarkSegOn;
            orderIChoose.color = forMe ? UiBits.Hex(0xc8ccd6) : Color.white;
            orderChooseForMeBox.color = forMe ? UiBits.DarkSegOn : UiBits.DarkSeg;
            orderChooseForMe.color = forMe ? Color.white : UiBits.Hex(0xc8ccd6);
            UiBits.SetActive(latelyPane.transform, social);
            if (social)
            {
                UiBits.SetActive(latelyEmpty, FillLog(latelyLines, LatelyLines, SocialLedger.Cycle - LatelyCycles) == 0);
            }
        }

        private void FillCalendar(Dictionary<int, MinionIdentity> live, bool social)
        {
            int today = SocialLedger.Cycle;
            foreach (DayCell d in days)
            {
                d.Clear();
            }
            for (int i = 0; i < days.Length; i++)
            {
                days[i].SetDay(today + i + 1, i == 0);
            }
            int year = Options.Instance.YearCycles;
            foreach (MinionIdentity m in dupes)
            {
                int d = SocialLedger.CyclesToPrintDay(m, today);
                if (d < CalendarDays)
                {
                    days[d].Add(string.Format(Text.CalendarPrintDay, m.GetProperName()), UiBits.DarkGold, string.Format(Text.CalendarPrintDayTooltip, year));
                }
            }
            if (social)
            {
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (p.Tie != Tie.Partner || !live.TryGetValue(p.A, out MinionIdentity a) || !live.TryGetValue(p.B, out MinionIdentity b))
                    {
                        continue;
                    }
                    int since = LifeLook.TieSince(p, a.GetProperName(), b.GetProperName());
                    if (since <= 0)
                    {
                        continue;
                    }
                    // since is the cycle as shown (from 1); day cell i shows cycle today + i + 1.
                    for (int i = 0; i < CalendarDays; i++)
                    {
                        int shown = today + i + 1, age = shown - since;
                        if (age > 0 && age % year == 0)
                        {
                            days[i].Add(string.Format(Text.CalendarAnniversary, a.GetProperName(), b.GetProperName(), age), UiBits.Partner,
                                string.Format(Text.CalendarAnniversaryTooltip, since));
                        }
                    }
                }
            }
            foreach (DayCell d in days)
            {
                d.Done();
            }
        }

        private void FillWatch(Dictionary<int, MinionIdentity> live, bool social, bool need)
        {
            int shown = 0;
            tensions.Begin();
            apart.Begin();
            grieving.Begin();
            lonely.Begin();
            if (social)
            {
                float now = SocialLedger.Now;
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (!live.TryGetValue(p.A, out MinionIdentity a) || !live.TryGetValue(p.B, out MinionIdentity b))
                    {
                        continue;
                    }
                    if (p.Tie == Tie.Rival)
                    {
                        tensions.Add(a, b, string.Format(Text.WatchPair, a.GetProperName(), b.GetProperName()), Text.WatchRivals);
                    }
                    else if (p.Tie == Tie.None && p.Bond <= -30f && p.Mood < 0f)
                    {
                        tensions.Add(a, b, string.Format(Text.WatchPair, a.GetProperName(), b.GetProperName()),
                            string.Format(Text.WatchFalling, Mathf.RoundToInt(p.Bond)));
                    }
                    else if (p.Tie == Tie.Partner && a.GetMyWorldId() != b.GetMyWorldId() && now - p.LastSameWorld > ApartCycles)
                    {
                        apart.Add(a, b, string.Format(Text.WatchPair, a.GetProperName(), b.GetProperName()),
                            string.Format(Text.WatchApartWhy, Mathf.FloorToInt(now - p.LastSameWorld)));
                    }
                }
                IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
                for (int i = log.Count - 1; i >= 0; i--)
                {
                    LogEntry e = log[i];
                    if (e.Cycle < SocialLedger.Cycle - GriefCycles)
                    {
                        break;
                    }
                    if (e.Kind == LogKind.Grief)
                    {
                        MinionIdentity who = Find(e.NameA);
                        if (who != null)
                        {
                            grieving.Add(who, null, who.GetProperName(), string.Format(Text.WatchLost, e.NameB));
                        }
                    }
                }
            }
            if (need)
            {
                foreach (MinionIdentity m in dupes)
                {
                    LifeRecord r = LifeRecord.Of(m);
                    if (r != null && r.IsLonely)
                    {
                        lonely.Add(m, null, m.GetProperName(), string.Format(Text.WatchLow, r.LowDays));
                    }
                }
            }
            shown += tensions.End() + lonely.End() + grieving.End() + apart.End();
            UiBits.SetActive(calmLabel, shown == 0);
        }

        private MinionIdentity Find(string name)
        {
            foreach (MinionIdentity m in dupes)
            {
                if (m.GetProperName() == name)
                {
                    return m;
                }
            }
            return null;
        }

        /// <summary>A figure: a number (or word) over its name.</summary>
        internal sealed class Kpi
        {
            public readonly GameObject Root;
            public readonly LocText Number;

            public Kpi(Transform parent, string name, string label, Color colour)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, name, 0f);
                UiBits.Pad(col, 10, 10, 4, 5);
                col.gameObject.AddComponent<CanvasRenderer>();
                col.gameObject.AddComponent<Image>().color = UiBits.DarkRow;
                UiBits.Size(col, 84f).preferredWidth = -1f;
                Root = col.gameObject;
                Number = UiBits.Label(col.transform, "Number", 1.35f, colour, bold: true);
                LocText l = UiBits.Label(col.transform, "Label", 0.8f, UiBits.Hex(0xc3c7d2));
                UiBits.SetText(l, label);
            }

            public void Fill(bool on, string value, Color? colour = null)
            {
                UiBits.SetActive(Root.transform, on);
                UiBits.SetText(Number, value);
                if (colour.HasValue)
                {
                    Number.color = colour.Value;
                }
            }
        }

        /// <summary>One cycle of the calendar: its number and its events.</summary>
        internal sealed class DayCell
        {
            public readonly GameObject Root;
            public readonly LocText Number;
            private readonly LocText today;
            private readonly Outline outline;
            private readonly Transform events;
            public readonly List<LocText> Events = new List<LocText>();
            private int used;

            public DayCell(Transform parent, int index)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, "Day" + index, 2f);
                UiBits.Pad(col, 5, 5, 3, 5);
                col.gameObject.AddComponent<CanvasRenderer>();
                col.gameObject.AddComponent<Image>().color = UiBits.DarkRow;
                outline = col.gameObject.AddComponent<Outline>();
                outline.effectColor = UiBits.DarkGold;
                LayoutElement e = UiBits.Size(col, flexWidth: 1f);
                e.minWidth = 0f;
                e.preferredWidth = 0f;
                e.minHeight = 74f;
                Root = col.gameObject;
                HorizontalLayoutGroup head = UiBits.Row(col.transform, "Head", 2f);
                Number = UiBits.Label(head.transform, "Number", 0.8f, UiBits.DarkDim, bold: true);
                UiBits.Size(Number, flexWidth: 1f);
                today = UiBits.Label(head.transform, "Today", 0.75f, UiBits.DarkDim, bold: true, align: TextAlignmentOptions.Right);
                UiBits.SetText(today, Text.CalendarToday);
                events = UiBits.Column(col.transform, "Events", 2f).transform;
            }

            public void SetDay(int shownCycle, bool isToday)
            {
                UiBits.SetText(Number, shownCycle.ToString());
                UiBits.SetActive(today, isToday);
                outline.enabled = isToday;
            }

            public void Clear() => used = 0;

            public void Add(string text, Color back, string tooltip)
            {
                if (used >= Events.Count)
                {
                    HorizontalLayoutGroup box = UiBits.Row(events, "Event" + Events.Count, 0f);
                    UiBits.Pad(box, 4, 4, 1, 1);
                    box.gameObject.AddComponent<CanvasRenderer>();
                    box.gameObject.AddComponent<Image>();
                    LocText label = UiBits.Label(box.transform, "Label", 0.75f, UiBits.Hex(0x1e2128), bold: true, wrap: true);
                    UiBits.Size(label, flexWidth: 1f);
                    UiBits.Tip(box.gameObject, () => "");
                    Events.Add(label);
                }
                LocText l = Events[used++];
                UiBits.SetActive(l.transform.parent, true);
                l.transform.parent.GetComponent<Image>().color = back;
                UiBits.SetText(l, text);
                string tip = tooltip;
                l.transform.parent.GetComponent<ToolTip>().OnToolTip = () => tip;
            }

            public void Done() => UiBits.HideFrom(events, used);
        }

        /// <summary>A "keep an eye on" group: its title and count, up to <see cref="WatchMax"/> items, and a hint.</summary>
        internal sealed class WatchGroup
        {
            public readonly GameObject Root;
            private readonly LocText count;
            private readonly Pool<WatchItem> items;
            private int used;
            private int total;

            public int Shown => total;

            public IReadOnlyList<WatchItem> Items => items.Items;

            public WatchGroup(Transform parent, string name, string title, Color colour, string hintText, System.Action hintClick)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, name, 1f);
                UiBits.Pad(col, 0, 0, 2, 6);
                Root = col.gameObject;
                HorizontalLayoutGroup head = UiBits.Row(col.transform, "Head", 4f);
                LocText t = UiBits.Label(head.transform, "Title", 0.8f, colour, bold: true);
                UiBits.SetText(t, title);
                UiBits.Size(t, flexWidth: 1f);
                count = UiBits.Label(head.transform, "Count", 0.8f, UiBits.DarkDim, align: TextAlignmentOptions.Right);
                VerticalLayoutGroup list = UiBits.Column(col.transform, "Items", 0f);
                items = new Pool<WatchItem>(list.transform, (p, i) => new WatchItem(p, i), w => w.Root);
                if (hintText != null)
                {
                    LocText h = UiBits.Label(col.transform, "Hint", 0.85f, UiBits.DarkLink);
                    UiBits.SetText(h, hintText);
                    if (hintClick != null)
                    {
                        UiBits.Click(h, hintClick);
                    }
                }
            }

            public void Begin()
            {
                used = 0;
                total = 0;
            }

            public void Add(MinionIdentity a, MinionIdentity b, string names, string why)
            {
                total++;
                if (used < WatchMax)
                {
                    items.Get(used++).Fill(a, b, names, why);
                }
            }

            public int End()
            {
                items.HideFrom(used);
                UiBits.SetActive(Root.transform, total > 0);
                UiBits.SetText(count, total.ToString());
                return total;
            }
        }

        internal sealed class WatchItem
        {
            public readonly GameObject Root;
            private readonly CrewPortrait first;
            private readonly CrewPortrait second;
            public readonly LocText Names;
            public readonly LocText Why;
            private MinionIdentity a;
            private MinionIdentity b;

            public WatchItem(Transform parent, int index)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Item" + index, 6f);
                UiBits.Pad(row, 0, 0, 2, 2);
                Root = row.gameObject;
                first = Portrait(row.transform, null, 26f, 28f);
                second = Portrait(row.transform, null, 26f, 28f);
                Names = UiBits.Label(row.transform, "Names", 0.95f, UiBits.DarkText);
                Why = UiBits.Label(row.transform, "Why", 0.85f, UiBits.DarkDim, align: TextAlignmentOptions.Right);
                UiBits.Size(Why, flexWidth: 1f);
                Image rule = UiBits.Box(row.transform, "Rule", UiBits.Hex(0x30333f));
                rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                rule.rectTransform.anchorMin = Vector2.zero;
                rule.rectTransform.anchorMax = new Vector2(1f, 0f);
                rule.rectTransform.offsetMin = Vector2.zero;
                rule.rectTransform.offsetMax = new Vector2(0f, 1f);
            }

            public void Fill(MinionIdentity a, MinionIdentity b, string names, string why)
            {
                if (this.a != a && first != null)
                {
                    first.SetIdentityObject(a, false);
                    first.ForceRefresh();
                }
                if (b != null && this.b != b && second != null)
                {
                    second.SetIdentityObject(b, false);
                    second.ForceRefresh();
                }
                this.a = a;
                this.b = b;
                if (second != null)
                {
                    UiBits.SetActive(second.transform.parent, b != null);
                }
                UiBits.SetText(Names, names);
                UiBits.SetText(Why, why);
            }
        }
    }
}
