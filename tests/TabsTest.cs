// Details panel tabs (milestone P2), run with the toolbox's harness from the repository root (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background
//   oniprobe.ps1 test tests\TabsTest.cs OniTests.TabsTest.Run "check" -Background
//   oniprobe.ps1 test tests\TabsTest.cs OniTests.TabsTest.Run "scale:1.35;show:needs" -Background   (then send screenshot)
// Steps (';'-separated):
//   check          select a Duplicant: five tabs shown (Status, Bio, Properties, Needs, Social), ours as icons,
//                  no label cut, for a building too; Needs shows the need rows and morale rows, and they change as the
//                  game runs; Social lists the ledger's pairs as the ledger has them and follows a change of bond; a
//                  second Duplicant shows its own rows; a building hides both tabs and falls back to Status; a
//                  Duplicant again shows them
//   show:<tab>     select the first Duplicant, open "needs" or "social", pause (for a screenshot)
//   scale:<f>      sets the game's UI scale (every KCanvasScaler; not saved)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DupeLife.Social;
using DupeLife.Ui;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class TabsTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Tabs " + arg, o);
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
                        case "check": e = Check(o, r); break;
                        case "show": e = Show(p[1], r); break;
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

        private static DetailTabHeader Header => DetailsScreen.Instance.tabHeader;

        private static bool TabShown(string id) => Header.tabs.TryGetValue(id, out MultiToggle t) && t.gameObject.activeSelf;

        private static IEnumerator Open(string id)
        {
            Header.tabs[id].onClick();
            yield return Kit.Frames(3);
        }

        private static List<MinionIdentity> Ordinary() => Kit.Dupes()
            .Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();

        /// <summary>Visible rows of a section, as "id=text".</summary>
        private static List<string> Rows(CollapsibleDetailContentPanel section) => section.labels
            .Where(kv => kv.Value.obj.gameObject.activeSelf)
            .Select(kv => kv.Key + "=" + kv.Value.obj.label.text).ToList();

        private static void Dump(StringBuilder o, string title, CollapsibleDetailContentPanel section)
        {
            o.Append("  ").Append(title).Append(section.gameObject.activeSelf ? "" : " (hidden)").Append(":\n");
            foreach (string row in Rows(section)) o.Append("    ").Append(row).Append('\n');
        }

        /// <summary>Width of every shown tab; a shown label is never cut.</summary>
        private static void CheckLabels(StringBuilder o, Report r)
        {
            foreach (KeyValuePair<string, MultiToggle> kv in Header.tabs.Where(kv => kv.Value.gameObject.activeSelf))
            {
                LocText label = kv.Value.GetComponent<HierarchyReferences>().GetReference<LocText>("label");
                float width = ((RectTransform)kv.Value.transform).rect.width;
                o.Append("  ").Append(kv.Key).Append(" width ").Append(K(width))
                    .Append(label.gameObject.activeSelf ? " label size " + K(label.fontSize) : " icon only").Append('\n');
                if (label.gameObject.activeSelf) r.Check(!label.isTextTruncated, kv.Key + " label not cut", label.text);
            }
        }

        private static IEnumerator Check(StringBuilder o, Report r)
        {
            List<MinionIdentity> dupes = Ordinary();
            if (!r.Require(dupes.Count >= 2, "two non-Bionic Duplicants", "got " + dupes.Count)) yield break;
            MinionIdentity a = dupes[0], b = dupes[1];

            Kit.Select(a.gameObject);
            yield return Kit.Frames(5);
            r.Check(DetailsScreen.Instance.gameObject.activeInHierarchy, "details panel open for " + a.GetProperName());
            string shown = string.Join(", ", Header.tabs.Where(kv => kv.Value.gameObject.activeSelf).Select(kv => kv.Key).ToArray());
            o.Append("  tabs shown: ").Append(shown).Append('\n');
            r.Check(TabShown(DupeTabs.NeedsId) && TabShown(DupeTabs.SocialId), "Needs and Social tabs shown for a Duplicant", shown);
            r.Equal(5, Header.tabs.Count(kv => kv.Value.gameObject.activeSelf), "tabs shown for a Duplicant (Errands is for buildings)");
            foreach (string id in new[] { DupeTabs.NeedsId, DupeTabs.SocialId })
            {
                UnityEngine.UI.Image icon = Header.tabs[id].GetComponent<HierarchyReferences>().GetReference<UnityEngine.UI.Image>("icon");
                o.Append("  ").Append(id).Append(" icon: ").Append(icon.sprite == null ? "none" : icon.sprite.name).Append('\n');
                r.Check(icon.sprite != null, id + " has an icon");
            }
            CheckLabels(o, r);

            // ---- Needs ----
            yield return Open(DupeTabs.NeedsId);
            NeedsPanel needs = DetailsScreen.Instance.GetActiveTab() as NeedsPanel;
            if (!r.Require(needs != null, "Needs tab active after a click", DetailsScreen.Instance.GetActiveTab()?.GetType().Name)) yield break;
            yield return Kit.RealSeconds(1.2f);
            Dump(o, "needs", needs.needs);
            Dump(o, "morale", needs.morale);
            List<string> before = Rows(needs.needs);
            Database.Amounts amounts = Db.Get().Amounts;
            foreach (Klei.AI.Amount amount in new[] { amounts.Calories, amounts.Stamina, amounts.Bladder, amounts.Stress, amounts.Decor })
            {
                string row = before.FirstOrDefault(x => x.StartsWith(amount.Id + "=", StringComparison.Ordinal));
                r.Check(row != null && row.Contains(amount.Name), "Needs row for " + amount.Name, row ?? "missing");
            }
            List<string> morale = Rows(needs.morale);
            r.Equal(2, morale.Count, "morale rows");
            r.Check(morale.Any(x => x.Contains(Db.Get().Attributes.QualityOfLife.Name)), "morale row named " + Db.Get().Attributes.QualityOfLife.Name);
            r.Check(Header.tabs[DupeTabs.NeedsId].CurrentState == 1, "Needs tab drawn as selected");

            yield return RunFor(30f);
            yield return Kit.RealSeconds(1.2f);
            List<string> after = Rows(needs.needs);
            Dump(o, "needs after 30 game s", needs.needs);
            int changed = before.Count(x => !after.Contains(x));
            r.AtLeast(1, changed, "Needs rows changed after 30 game seconds");

            // ---- Social ----
            yield return Open(DupeTabs.SocialId);
            SocialPanel social = DetailsScreen.Instance.GetActiveTab() as SocialPanel;
            if (!r.Require(social != null, "Social tab active after a click", DetailsScreen.Instance.GetActiveTab()?.GetType().Name)) yield break;
            r.Check(!needs.gameObject.activeSelf, "Needs panel hidden while Social is open");
            SocialLedger ledger = SocialLedger.Instance;
            if (!r.Require(ledger != null, "social ledger present")) yield break;
            if (ledger.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b)) == null)
            {
                ledger.OnChatLine(a, b, true, 1f);
            }
            PairData pair = ledger.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b));
            yield return Kit.RealSeconds(1.2f);
            Dump(o, "relationships of " + a.GetProperName(), social.relationships);
            List<string> rows = Rows(social.relationships);
            int expected = Math.Min(12, ledger.PairsOf(SocialLedger.IdOf(a)).Count);
            r.Equal(expected, rows.Count, "Social rows = the ledger's pairs (max 12)");
            r.Check(rows.Any(x => x.Contains(b.GetProperName())), "Social lists " + b.GetProperName());

            float oldBond = pair.Bond;
            pair.Bond = Mathf.Clamp(oldBond + 37f, -100f, 100f);
            string target = BioSection.Signed(pair.Bond, pair.Tie);
            bool[] ok = new bool[1];
            yield return Kit.Until(() => Rows(social.relationships).Any(x => x.Contains(b.GetProperName()) && x.Contains(target)), 3f, ok);
            r.Check(ok[0], "Social row follows a change of bond within 3 s", "want " + target);
            pair.Bond = oldBond;

            // ---- Another Duplicant ----
            Kit.Select(b.gameObject);
            yield return Kit.Frames(5);
            r.Check(DetailsScreen.Instance.GetActiveTab() == social, "Social stays open when another Duplicant is selected");
            yield return Kit.RealSeconds(1.2f);
            List<string> rowsB = Rows(social.relationships);
            Dump(o, "relationships of " + b.GetProperName(), social.relationships);
            r.Check(rowsB.Any(x => x.Contains(a.GetProperName())) && !rowsB.Any(x => x.Contains("=" + b.GetProperName())),
                "Social shows " + b.GetProperName() + "'s own pairs");

            // ---- A building ----
            GameObject building = Components.BuildingCompletes.Items.FirstOrDefault(x => x != null && x.GetComponent<KSelectable>() != null)?.gameObject;
            if (!r.Require(building != null, "a building to select")) yield break;
            Kit.Select(building);
            yield return Kit.Frames(5);
            o.Append("  selected ").Append(building.name).Append('\n');
            CheckLabels(o, r);
            r.Check(!TabShown(DupeTabs.NeedsId) && !TabShown(DupeTabs.SocialId), "Needs and Social hidden for a building");
            r.Check(!(DetailsScreen.Instance.GetActiveTab() is DupeTab), "a vanilla tab is active for a building",
                DetailsScreen.Instance.GetActiveTab()?.GetType().Name);
            r.Check(!social.gameObject.activeSelf && !needs.gameObject.activeSelf, "both panels inactive for a building");

            // ---- Back to a Duplicant ----
            Kit.Select(a.gameObject);
            yield return Kit.Frames(5);
            r.Check(TabShown(DupeTabs.NeedsId) && TabShown(DupeTabs.SocialId), "tabs shown again for a Duplicant");
            yield return Open(DupeTabs.NeedsId);
            yield return Kit.RealSeconds(1.2f);
            r.Check(DetailsScreen.Instance.GetActiveTab() == needs && Rows(needs.needs).Count >= 5, "Needs works again after a building");

            MinionIdentity bionic = Kit.Dupes().FirstOrDefault(m => m.HasTag(GameTags.Minions.Models.Bionic));
            if (bionic != null)
            {
                Kit.Select(bionic.gameObject);
                yield return Kit.RealSeconds(1.2f);
                Dump(o, "needs of Bionic " + bionic.GetProperName(), needs.needs);
                r.Check(Rows(needs.needs).Count >= 1, "Needs shows rows for a Bionic Duplicant");
            }
            Kit.Deselect();
            yield return Kit.Frames(3);
            Kit.Pause();
        }

        private static IEnumerator Show(string which, Report r)
        {
            MinionIdentity a = Ordinary().FirstOrDefault();
            if (!r.Require(a != null, "a Duplicant")) yield break;
            Kit.Select(a.gameObject);
            yield return Kit.Frames(5);
            yield return Open(which == "social" ? DupeTabs.SocialId : DupeTabs.NeedsId);
            yield return Kit.RealSeconds(1.5f);
            Kit.Pause();
            r.Check(DetailsScreen.Instance.GetActiveTab() is DupeTab, which + " open");
        }

        private static IEnumerator Scale(string value)
        {
            float scale = float.Parse(value, CultureInfo.InvariantCulture);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(scale);
            yield return Kit.Frames(6);
        }
    }
}
