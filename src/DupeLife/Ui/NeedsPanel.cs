using Klei.AI;

namespace DupeLife.Ui
{
    /// <summary>The Needs tab (prototype): the game's own need amounts, then morale against its expectation.</summary>
    internal sealed class NeedsPanel : DupeTab
    {
        internal CollapsibleDetailContentPanel needs;
        internal CollapsibleDetailContentPanel morale;
        private Amount[] amounts;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            needs = CreateCollapsableSection(Text.SectionNeeds);
            morale = CreateCollapsableSection(Text.SectionMorale);
            Database.Amounts db = Db.Get().Amounts;
            amounts = new[] { db.Calories, db.Stamina, db.Bladder, db.Stress, db.Decor };
        }

        protected override void Fill(MinionIdentity minion)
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
            needs.Commit();

            Attributes attributes = minion.GetAttributes();
            AttributeInstance have = attributes.Get(Db.Get().Attributes.QualityOfLife);
            AttributeInstance want = attributes.Get(Db.Get().Attributes.QualityOfLifeExpectation);
            if (have != null && want != null)
            {
                morale.SetLabel("morale", string.Format(Text.RowValue, have.Name, have.GetFormattedValue()), have.GetAttributeValueTooltip());
                morale.SetLabel("expectation", string.Format(Text.RowValue, want.Name, want.GetFormattedValue()), want.GetAttributeValueTooltip());
            }
            morale.Commit();
        }
    }
}
