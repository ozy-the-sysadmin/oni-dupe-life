using Klei.AI;

namespace GravitasRelationships.Social
{
    /// <summary>The mod's morale effects, registered in the game's effect table at start-up. Unknown effect ids are skipped
    /// when a save loads without the mod.</summary>
    internal static class SocialEffects
    {
        public const string Company = "GravitasRel_Company";
        public const string PartnerCompany = "GravitasRel_PartnerCompany";
        public const string Friction = "GravitasRel_Friction";
        public const string SleptTogether = "GravitasRel_SleptTogether";
        public const string Missing = "GravitasRel_Missing";
        public const string Grieving = "GravitasRel_Grieving";
        public const string Bereaved = "GravitasRel_Bereaved";
        public const string PrintDay = "GravitasRel_PrintDay";

        public static void Register()
        {
            float presence = Tuning.PresenceEffectSeconds;
            Make(Company, Text.EffectCompanyName, Text.EffectCompanyTooltip, presence, Tuning.CompanyMorale, false, Company, 0);
            Make(PartnerCompany, Text.EffectPartnerCompanyName, Text.EffectPartnerCompanyTooltip, presence, Tuning.PartnerCompanyMorale, false, Company, 1);
            Make(Friction, Text.EffectFrictionName, Text.EffectFrictionTooltip, presence, Tuning.FrictionMorale, true);
            Make(SleptTogether, Text.EffectSleptTogetherName, Text.EffectSleptTogetherTooltip, Tuning.SleptTogetherCycles * Tuning.Cycle,
                Tuning.SleptTogetherMorale, false);
            Make(Missing, Text.EffectMissingName, Text.EffectMissingTooltip, presence, Tuning.MissingMorale, true);
            Make(Grieving, Text.EffectGriefName, Text.EffectGriefTooltip, Tuning.GriefCycles * Tuning.Cycle, Tuning.GriefMorale, true, Grieving, 0);
            Make(Bereaved, Text.EffectBereavedName, Text.EffectBereavedTooltip, Tuning.GriefCycles * Tuning.Cycle, Tuning.BereavedMorale, true, Grieving, 1);
            Make(PrintDay, Text.EffectPrintDayName, Text.EffectPrintDayTooltip, Tuning.Cycle, Tuning.PrintDayMorale, false);
        }

        /// <param name="stompGroup">Effects of one group do not stack: the higher priority replaces the lower and is not replaced by it.</param>
        private static void Make(string id, string name, string tooltip, float seconds, float morale, bool bad, string stompGroup = null, int priority = 0)
        {
            Effect effect = new Effect(id, name, tooltip, seconds, true, false, bad, stompGroup: stompGroup);
            effect.stompPriority = priority;
            effect.Add(new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, morale, name));
            Db.Get().effects.Add(effect);
        }

        /// <summary>Adds the effect, or restarts its timer when already on.</summary>
        public static void Add(MinionIdentity minion, string id)
        {
            if (minion != null && minion.TryGetComponent(out Effects effects))
            {
                effects.Add(id, true);
            }
        }
    }
}
