using System.Collections.Generic;
using DupeLife.Social;

namespace DupeLife.Ui
{
    /// <summary>The Social tab (prototype): this Duplicant's pairs from the social ledger, strongest bond first.</summary>
    internal sealed class SocialPanel : DupeTab
    {
        private const int RowsMax = 12;

        internal CollapsibleDetailContentPanel relationships;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            relationships = CreateCollapsableSection(Text.SectionTitle);
        }

        protected override void Fill(MinionIdentity minion)
        {
            SocialLedger ledger = SocialLedger.Instance;
            int id = SocialLedger.IdOf(minion);
            int row = 0;
            if (ledger != null && id != 0)
            {
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                foreach (PairData p in ledger.PairsOf(id))
                {
                    if (row >= RowsMax)
                    {
                        break;
                    }
                    if (!live.TryGetValue(p.Other(id), out MinionIdentity other))
                    {
                        continue;
                    }
                    string name = p.Tie == Tie.None ? other.GetProperName() : string.Format(Text.RowTie, BioSection.TieName(p.Tie), other.GetProperName());
                    relationships.SetLabel("pair" + row++, string.Format(Text.RowValue, name, BioSection.Signed(p.Bond, p.Tie)),
                        string.Format(Text.TooltipBond, BioSection.Signed(p.Bond, p.Tie), BioSection.Signed(p.Mood, Tie.None)));
                }
            }
            if (row == 0)
            {
                relationships.SetLabel("pair0", Text.RowNoTies, Text.RowNoTiesTooltip);
            }
            relationships.Commit();
        }
    }
}
