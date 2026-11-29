using System.Collections.Generic;
using DupeLife.Social;
using Klei.AI;

namespace DupeLife.Ui
{
    /// <summary>
    /// The Life tab (placeholder until the mock-up is approved): a Needs section with the game's own need amounts and
    /// morale against its expectation, then a Social section with this Duplicant's pairs from the social ledger,
    /// strongest bond first.
    /// </summary>
    internal sealed class LifePanel : DupeTab
    {
        private const int PairRowsMax = 12;

        internal CollapsibleDetailContentPanel needs;
        internal CollapsibleDetailContentPanel social;
        private Amount[] amounts;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            needs = CreateCollapsableSection(Text.SectionNeeds);
            social = CreateCollapsableSection(Text.SectionSocial);
            Database.Amounts db = Db.Get().Amounts;
            amounts = new[] { db.Calories, db.Stamina, db.Bladder, db.Stress, db.Decor };
        }

        protected override void Fill(MinionIdentity minion)
        {
            FillNeeds(minion);
            FillSocial(minion);
        }

        private void FillNeeds(MinionIdentity minion)
        {
            Amounts own = minion.GetAmounts();
            foreach (Amount amount in amounts)
            {
                // Bionic Duplicants have no Calories or Bladder: their rows stay hidden.
                AmountInstance instance = own.Get(amount);
                if (instance != null)
                {
                    needs.SetLabel(amount.Id, string.Format(Text.RowValue, amount.Name, amount.GetValueString(instance)), amount.GetTooltip(instance));
                }
            }
            Attributes attributes = minion.GetAttributes();
            AttributeInstance have = attributes.Get(Db.Get().Attributes.QualityOfLife);
            AttributeInstance want = attributes.Get(Db.Get().Attributes.QualityOfLifeExpectation);
            if (have != null && want != null)
            {
                needs.SetLabel("morale", string.Format(Text.RowValue, have.Name, have.GetFormattedValue()), have.GetAttributeValueTooltip());
                needs.SetLabel("expectation", string.Format(Text.RowValue, want.Name, want.GetFormattedValue()), want.GetAttributeValueTooltip());
            }
            needs.Commit();
        }

        private void FillSocial(MinionIdentity minion)
        {
            // Social off: ties kept from a save are not shown.
            social.gameObject.SetActive(SocialLedger.Running);
            if (!SocialLedger.Running)
            {
                return;
            }
            SocialLedger ledger = SocialLedger.Instance;
            int id = SocialLedger.IdOf(minion);
            int row = 0;
            if (ledger != null && id != 0)
            {
                Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                foreach (PairData p in ledger.PairsOf(id))
                {
                    if (row >= PairRowsMax)
                    {
                        break;
                    }
                    if (!live.TryGetValue(p.Other(id), out MinionIdentity other))
                    {
                        continue;
                    }
                    string name = p.Tie == Tie.None ? other.GetProperName() : string.Format(Text.RowTie, BioSection.TieName(p.Tie), other.GetProperName());
                    social.SetLabel("pair" + row++, string.Format(Text.RowValue, name, BioSection.Signed(p.Bond, p.Tie)),
                        string.Format(Text.TooltipBond, BioSection.Signed(p.Bond, p.Tie), BioSection.Signed(p.Mood, Tie.None)));
                }
            }
            if (row == 0)
            {
                social.SetLabel("pair0", Text.RowNoTies, Text.RowNoTiesTooltip);
            }
            social.Commit();
        }
    }
}
