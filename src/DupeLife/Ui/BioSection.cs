using System;
using System.Collections.Generic;
using System.Text;
using DupeLife.Core;
using DupeLife.Social;
using HarmonyLib;
using UnityEngine;

namespace DupeLife.Ui
{
    /// <summary>
    /// A social section in the Duplicant's Bio tab: ties first (partner, friends, rivals), then the closest
    /// non-ties, the next print day, and a line that opens the social log. Each row's tooltip lists the bond, today's
    /// mood, the compatibility and the memories behind it. Refreshed with the tab (once a second).
    /// </summary>
    internal static class BioSection
    {
        /// <summary>Non-tie pairs shown under the ties when their bond is at least this far from 0.</summary>
        private const float NearShown = 15f;
        private const int NearMax = 2;

        private static readonly Dictionary<MinionPersonalityPanel, CollapsibleDetailContentPanel> sections =
            new Dictionary<MinionPersonalityPanel, CollapsibleDetailContentPanel>();

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(MinionPersonalityPanel), "OnPrefabInit"), "MinionPersonalityPanel.OnPrefabInit",
                typeof(BioSection), postfix: nameof(OnPrefabInit_Postfix));
            Patching.Apply(harmony, AccessTools.Method(typeof(MinionPersonalityPanel), "Refresh"), "MinionPersonalityPanel.Refresh",
                typeof(BioSection), postfix: nameof(Refresh_Postfix));
        }

        private static void OnPrefabInit_Postfix(MinionPersonalityPanel __instance)
        {
            try
            {
                // Panels of a colony that was left are destroyed (Unity null): forget them.
                List<MinionPersonalityPanel> gone = null;
                foreach (MinionPersonalityPanel panel in sections.Keys)
                {
                    if (panel == null)
                    {
                        (gone ??= new List<MinionPersonalityPanel>()).Add(panel);
                    }
                }
                gone?.ForEach(p => sections.Remove(p));
                sections[__instance] = __instance.CreateCollapsableSection(Text.SectionSocial);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BioSection.Create", e);
            }
        }

        private static void Refresh_Postfix(MinionPersonalityPanel __instance)
        {
            try
            {
                GameObject target = __instance.selectedTarget;
                if (!__instance.gameObject.activeSelf || target == null || !target.TryGetComponent(out MinionIdentity minion)
                    || !sections.TryGetValue(__instance, out CollapsibleDetailContentPanel panel) || panel == null)
                {
                    return;
                }
                Fill(panel, minion);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BioSection.Refresh", e);
            }
        }

        private static void Fill(CollapsibleDetailContentPanel panel, MinionIdentity minion)
        {
            SocialLedger ledger = SocialLedger.Instance;
            int id = SocialLedger.IdOf(minion);
            int row = 0;
            if (ledger != null && id != 0)
            {
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                List<PairData> mine = ledger.PairsOf(id);
                foreach (Tie tie in new[] { Tie.Partner, Tie.BestFriend, Tie.Friend, Tie.Rival })
                {
                    foreach (PairData p in mine)
                    {
                        if (p.Tie == tie && live.TryGetValue(p.Other(id), out MinionIdentity other))
                        {
                            string text = string.Format(Text.RowTie, TieName(tie), other.GetProperName()) + "  " + Signed(p.Bond, tie);
                            panel.SetLabel("rel" + row++, text, Tooltip(p, minion, other, live));
                        }
                    }
                }
                int near = 0;
                foreach (PairData p in mine)
                {
                    if (near >= NearMax || Mathf.Abs(p.Bond) < NearShown)
                    {
                        break;
                    }
                    if (p.Tie != Tie.None || !live.TryGetValue(p.Other(id), out MinionIdentity other))
                    {
                        continue;
                    }
                    string text = string.Format(p.Bond > 0f ? Text.RowNear : Text.RowAtOdds, other.GetProperName()) + "  " + Signed(p.Bond, Tie.None);
                    panel.SetLabel("rel" + row++, text, Tooltip(p, minion, other, live));
                    near++;
                }
            }
            if (row == 0)
            {
                panel.SetLabel("rel0", Text.RowNoTies, Text.RowNoTiesTooltip);
            }
            int days = SocialLedger.CyclesToPrintDay(minion, SocialLedger.Cycle);
            panel.SetLabel("printday", days == 0 ? (string)Text.RowPrintDayToday : string.Format(Text.RowPrintDay, days), Text.EffectPrintDayTooltip);
            panel.SetLabel("log", "<u>" + Text.OpenLog + "</u>", Text.OpenLogTooltip);
            MakeClickable(panel, "log", SocialLogDialog.Open);
            panel.Commit();
        }

        /// <summary>
        /// Turns a label row into a link. (The panel's own button rows have overloads taking spans, which this project's
        /// reference set cannot resolve.)
        /// </summary>
        private static void MakeClickable(CollapsibleDetailContentPanel panel, string id, System.Action click)
        {
            if (!panel.labels.TryGetValue(id, out CollapsibleDetailContentPanel.Label<DetailLabel> label) || label.obj == null
                || label.obj.GetComponent<UnityEngine.UI.Button>() != null)
            {
                return;
            }
            label.obj.label.raycastTarget = true;
            UnityEngine.UI.Button button = label.obj.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = label.obj.label;
            button.onClick.AddListener(() => click());
        }

        public static string TieName(Tie tie)
        {
            switch (tie)
            {
                case Tie.Partner: return Text.TiePartner;
                case Tie.BestFriend: return Text.TieBestFriend;
                case Tie.Friend: return Text.TieFriend;
                case Tie.Rival: return Text.TieRival;
                default: return "";
            }
        }

        /// <summary>The bond as "+52", coloured like the game's good and bad values.</summary>
        public static string Signed(float bond, Tie tie)
        {
            int v = Mathf.RoundToInt(bond);
            string text = (v > 0 ? "+" : "") + v;
            if (tie == Tie.Rival || v < 0)
            {
                return STRINGS.UI.FormatAsNegativeModifier(text);
            }
            return v > 0 ? STRINGS.UI.FormatAsPositiveModifier(text) : text;
        }

        private static string Tooltip(PairData p, MinionIdentity self, MinionIdentity other, Dictionary<int, MinionIdentity> live)
        {
            float now = SocialLedger.Now;
            StringBuilder sb = new StringBuilder();
            sb.Append(string.Format(Text.TooltipBond, Signed(p.Bond, p.Tie), Signed(p.Mood, Tie.None)));
            sb.Append('\n').Append(string.Format(Text.TooltipCompat, (p.Compatibility >= 0f ? "+" : "") + p.Compatibility.ToString("0.00")));
            sb.Append("\n\n").Append(Text.TooltipMemories);
            List<MemoryData> memories = new List<MemoryData>(p.Memories);
            memories.Sort((x, y) => Mathf.Abs(y.Current(now)).CompareTo(Mathf.Abs(x.Current(now))));
            if (memories.Count == 0)
            {
                sb.Append('\n').Append(Text.TooltipNoMemories);
            }
            foreach (MemoryData m in memories)
            {
                string actor = m.Actor != 0 && live.TryGetValue(m.Actor, out MinionIdentity a) ? a.GetProperName() : self.GetProperName();
                string second = actor == self.GetProperName() ? other.GetProperName() : self.GetProperName();
                sb.Append('\n').Append(string.Format(Text.TooltipMemory, Moments.Describe(m.Kind, actor, second), Signed(m.Current(now), Tie.None)));
            }
            return sb.ToString();
        }
    }
}
