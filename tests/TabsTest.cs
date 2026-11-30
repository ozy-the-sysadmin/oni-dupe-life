// Details panel Life tab (milestones P2, M1), run with the toolbox's harness from the repository root
// (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 start -Background
//   oniprobe.ps1 test tests\TabsTest.cs OniTests.TabsTest.Run "check" -Background
//   oniprobe.ps1 test tests\TabsTest.cs OniTests.TabsTest.Run "scale:1.35;show" -Background   (then send screenshot)
// Steps (';'-separated):
//   check          select a Duplicant: four tabs shown (Status, Bio, Properties, Life), Life with its text label and
//                  icon, no label cut, for a building too; Life holds its five sections in order; eight need rows with
//                  the game's values, changing as the game runs; one relationship card per known Duplicant, following
//                  a change of bond; a second Duplicant shows its own cards; a building hides the tab and falls back to
//                  a vanilla tab; a Duplicant again shows it; a Bionic shows no Calories
//   show           select the first Duplicant, open Life, pause (for a screenshot)
//   scale:<f>      sets the game's UI scale (every KCanvasScaler; not saved)
//   cleanup        Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs)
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
            SaveLife("TabsTest", o, arg);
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
                        case "cleanup": RestoreLife("TabsTest", o); break;
                        case "check": e = Check(o, r); break;
                        case "show": e = Show(r); break;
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
            r.Check(TabShown(DupeTabs.LifeId), "Life tab shown for a Duplicant", shown);
            r.Equal(4, Header.tabs.Count(kv => kv.Value.gameObject.activeSelf), "tabs shown for a Duplicant (Errands is for buildings)");
            HierarchyReferences refs = Header.tabs[DupeTabs.LifeId].GetComponent<HierarchyReferences>();
            LocText label = refs.GetReference<LocText>("label");
            UnityEngine.UI.Image icon = refs.GetReference<UnityEngine.UI.Image>("icon");
            r.Check(label.gameObject.activeSelf && label.text == DupeLife.Text.TabLife, "Life tab has its text label", label.text);
            r.Check(icon.sprite != null, "Life tab has an icon", icon.sprite == null ? "none" : icon.sprite.name);
            CheckLabels(o, r);

            yield return Open(DupeTabs.LifeId);
            LifePanel life = DetailsScreen.Instance.GetActiveTab() as LifePanel;
            if (!r.Require(life != null, "Life tab active after a click", DetailsScreen.Instance.GetActiveTab()?.GetType().Name)) yield break;
            r.Check(Header.tabs[DupeTabs.LifeId].CurrentState == 1, "Life tab drawn as selected");
            CollapsibleDetailContentPanel[] order = { life.moraleSection, life.needsSection, life.likesSection, life.relSection, life.latelySection };
            bool ordered = true;
            for (int i = 1; i < order.Length; i++)
                ordered &= order[i].transform.parent == order[0].transform.parent && order[i - 1].transform.GetSiblingIndex() < order[i].transform.GetSiblingIndex();
            r.Check(ordered, "five sections in order: Morale & Fulfilment, Needs, Likes, Relationships, Lately");

            // ---- Needs ----
            yield return Kit.RealSeconds(1.2f);
            List<string> before = NeedRows(life);
            o.Append("  needs: ").Append(string.Join(" | ", before.ToArray())).Append('\n');
            r.Equal(8, before.Count, "Needs rows (Calories, Stamina, Bladder, Stress, Social, Decor, Hygiene, Fun)");
            Klei.AI.AmountInstance stamina = Db.Get().Amounts.Stamina.Lookup(a);
            r.Equal(GameUtil.GetFormattedPercent(stamina.value / stamina.GetMax() * 100f), life.stamina.Value.text, "Stamina value is the game's");
            yield return RunFor(30f);
            yield return Kit.RealSeconds(1.2f);
            List<string> after = NeedRows(life);
            o.Append("  needs after 30 game s: ").Append(string.Join(" | ", after.ToArray())).Append('\n');
            r.AtLeast(1, before.Count(x => !after.Contains(x)), "Needs rows changed after 30 game seconds");

            // ---- Relationships ----
            SocialLedger ledger = SocialLedger.Instance;
            if (!r.Require(ledger != null, "social ledger present")) yield break;
            if (ledger.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b)) == null)
            {
                ledger.OnChatLine(a, b, true, 1f);
            }
            PairData pair = ledger.Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b));
            life.filter = LifePanel.Filter.All;
            life.showAll = true;
            yield return Kit.RealSeconds(1.2f);
            List<string> cards = Cards(life);
            o.Append("  cards of ").Append(a.GetProperName()).Append(": ").Append(string.Join(" | ", cards.ToArray())).Append('\n');
            int known = ledger.PairsOf(SocialLedger.IdOf(a)).Count(p => SocialLedger.LiveById().ContainsKey(p.Other(SocialLedger.IdOf(a))));
            r.Equal(known, cards.Count, "one card per known Duplicant (All, shown all)");
            r.Check(cards.Any(x => x.StartsWith(b.GetProperName() + "=")), "a card for " + b.GetProperName());

            float oldBond = pair.Bond;
            pair.Bond = Mathf.Clamp(oldBond + 37f, -100f, 100f);
            string target = b.GetProperName() + "=" + Mathf.RoundToInt(pair.Bond);
            bool[] ok = new bool[1];
            yield return Kit.Until(() => Cards(life).Contains(target), 3f, ok);
            r.Check(ok[0], "card follows a change of bond within 3 s", "want " + target);
            pair.Bond = oldBond;

            // ---- Another Duplicant ----
            Kit.Select(b.gameObject);
            yield return Kit.Frames(5);
            r.Check(DetailsScreen.Instance.GetActiveTab() == life, "Life stays open when another Duplicant is selected");
            yield return Kit.RealSeconds(1.2f);
            List<string> cardsB = Cards(life);
            r.Check(cardsB.Any(x => x.StartsWith(a.GetProperName() + "=")) && !cardsB.Any(x => x.StartsWith(b.GetProperName() + "=")),
                "cards show " + b.GetProperName() + "'s own pairs");
            life.filter = LifePanel.Filter.Ties;
            life.showAll = false;

            // ---- A building ----
            GameObject building = Components.BuildingCompletes.Items.FirstOrDefault(x => x != null && x.GetComponent<KSelectable>() != null)?.gameObject;
            if (!r.Require(building != null, "a building to select")) yield break;
            Kit.Select(building);
            yield return Kit.Frames(5);
            o.Append("  selected ").Append(building.name).Append('\n');
            CheckLabels(o, r);
            r.Check(!TabShown(DupeTabs.LifeId), "Life hidden for a building");
            r.Check(!(DetailsScreen.Instance.GetActiveTab() is DupeTab), "a vanilla tab is active for a building",
                DetailsScreen.Instance.GetActiveTab()?.GetType().Name);
            r.Check(!life.gameObject.activeSelf, "Life panel inactive for a building");

            // ---- Back to a Duplicant ----
            Kit.Select(a.gameObject);
            yield return Kit.Frames(5);
            r.Check(TabShown(DupeTabs.LifeId), "Life shown again for a Duplicant");
            yield return Open(DupeTabs.LifeId);
            yield return Kit.RealSeconds(1.2f);
            r.Check(DetailsScreen.Instance.GetActiveTab() == life && NeedRows(life).Count >= 5, "Life works again after a building");

            MinionIdentity bionic = Kit.Dupes().FirstOrDefault(m => m.HasTag(GameTags.Minions.Models.Bionic));
            if (bionic != null)
            {
                Kit.Select(bionic.gameObject);
                yield return Kit.RealSeconds(1.2f);
                List<string> rows = NeedRows(life);
                o.Append("  needs of Bionic ").Append(bionic.GetProperName()).Append(": ").Append(string.Join(" | ", rows.ToArray())).Append('\n');
                r.Check(rows.Count >= 1 && !life.calories.Root.activeSelf, "Needs of a Bionic: rows shown, no Calories");
            }
            Kit.Deselect();
            yield return Kit.Frames(3);
            Kit.Pause();
        }

        /// <summary>Visible need rows, as "name=value".</summary>
        private static List<string> NeedRows(LifePanel life) => new[] { life.calories, life.stamina, life.bladder, life.stress, life.social, life.decor, life.hygiene, life.fun }
            .Where(n => n.Root.activeSelf).Select(n => n.Root.name + "=" + n.Value.text).ToList();

        /// <summary>Visible relationship cards, as "name=friendship".</summary>
        private static List<string> Cards(LifePanel life) => life.cards.Where(c => c.Root.activeSelf).Select(c => c.Name.text + "=" + c.Value.text).ToList();

        private static IEnumerator Show(Report r)
        {
            MinionIdentity a = Ordinary().FirstOrDefault();
            if (!r.Require(a != null, "a Duplicant")) yield break;
            Kit.Select(a.gameObject);
            yield return Kit.Frames(5);
            yield return Open(DupeTabs.LifeId);
            yield return Kit.RealSeconds(1.5f);
            Kit.Pause();
            r.Check(DetailsScreen.Instance.GetActiveTab() is LifePanel, "Life open");
        }

        private static IEnumerator Scale(string value)
        {
            float scale = float.Parse(value, CultureInfo.InvariantCulture);
            foreach (KCanvasScaler s in UnityEngine.Object.FindObjectsOfType<KCanvasScaler>()) s.SetUserScale(scale);
            yield return Kit.Frames(6);
        }
    }
}
