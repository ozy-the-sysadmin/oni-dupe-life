using System;
using System.Collections.Generic;
using GravitasRelationships.Core;
using GravitasRelationships.Social;
using UnityEngine;

namespace GravitasRelationships.Ui
{
    /// <summary>
    /// First version of the colony's social window, on the game's own info dialog: the ties, the latest events and the
    /// coming print days. Nothing here interrupts play: it opens only from the Bio tab. The real window gets a mock-up
    /// first.
    /// </summary>
    internal static class SocialLogDialog
    {
        private const int MaxTies = 12;
        private const int MaxEvents = 12;
        private const int MaxPrintDays = 5;

        public static void Open()
        {
            try
            {
                SocialLedger ledger = SocialLedger.Instance;
                if (ledger == null || GameScreenManager.Instance == null)
                {
                    return;
                }
                InfoDialogScreen dialog = (InfoDialogScreen)GameScreenManager.Instance.StartScreen(ScreenPrefabs.Instance.InfoDialogScreen.gameObject,
                    GameScreenManager.Instance.ssOverlayCanvas.gameObject);
                dialog.SetHeader(Text.LogTitle);
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();

                dialog.AddSubHeader(Text.LogTies);
                List<PairData> ties = new List<PairData>();
                foreach (PairData p in ledger.Pairs)
                {
                    if (p.Tie != Tie.None && live.ContainsKey(p.A) && live.ContainsKey(p.B))
                    {
                        ties.Add(p);
                    }
                }
                ties.Sort((x, y) => x.Tie != y.Tie ? Order(x.Tie).CompareTo(Order(y.Tie)) : Mathf.Abs(y.Bond).CompareTo(Mathf.Abs(x.Bond)));
                for (int i = 0; i < ties.Count && i < MaxTies; i++)
                {
                    PairData p = ties[i];
                    dialog.AddLineItem(string.Format(Text.LogTieLine, live[p.A].GetProperName(), live[p.B].GetProperName(),
                        BioSection.TieName(p.Tie), BioSection.Signed(p.Bond, p.Tie)), null);
                }
                if (ties.Count == 0)
                {
                    dialog.AddPlainText(Text.LogNothing);
                }

                dialog.AddSubHeader(Text.LogEvents);
                IReadOnlyList<LogEntry> log = ledger.Log;
                for (int i = log.Count - 1, shown = 0; i >= 0 && shown < MaxEvents; i--, shown++)
                {
                    dialog.AddLineItem(string.Format(Text.LogEntry, log[i].Cycle + 1, log[i].Describe()), null);
                }
                if (log.Count == 0)
                {
                    dialog.AddPlainText(Text.LogNothing);
                }

                dialog.AddSubHeader(Text.LogPrintDays);
                int cycle = SocialLedger.Cycle;
                List<KeyValuePair<int, MinionIdentity>> coming = new List<KeyValuePair<int, MinionIdentity>>();
                foreach (MinionIdentity m in live.Values)
                {
                    coming.Add(new KeyValuePair<int, MinionIdentity>(cycle + SocialLedger.CyclesToPrintDay(m, cycle), m));
                }
                coming.Sort((x, y) => x.Key.CompareTo(y.Key));
                for (int i = 0; i < coming.Count && i < MaxPrintDays; i++)
                {
                    dialog.AddLineItem(string.Format(Text.LogPrintDayLine, coming[i].Value.GetProperName(), coming[i].Key + 1), null);
                }
                dialog.AddDefaultOK(true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SocialLogDialog.Open", e);
            }
        }

        private static int Order(Tie tie) => tie == Tie.Partner ? 0 : tie == Tie.Friend ? 1 : 2;
    }
}
