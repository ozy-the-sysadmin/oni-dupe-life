using DupeLife.Core;
using DupeLife.Social;
using Klei.AI;
using KSerialization;
using UnityEngine;

namespace DupeLife.Life
{
    /// <summary>
    /// The Social need, 0 to 100: chats, greetings, meals and breaks with others fill it (each kind once a day,
    /// <see cref="LifeEvents.SocialFill"/>); each cycle drains it. High gives "Well socialised" (+1 morale, on at 70, off
    /// below 40); low for <see cref="LonelyAfterDays"/> cycles in a row gives "Lonely" (-1, until it is back above 30). Both
    /// are effects with no time limit, saved by the game; with the option off they are not registered, so a save drops
    /// them on load and the morale is vanilla.
    /// </summary>
    public sealed partial class LifeRecord
    {
        public const float SocialMax = 100f;
        public const float SocialStart = 50f;
        public const float SocialDrainPerDay = 35f;
        public const float WellSocialisedOn = 70f;
        public const float WellSocialisedOff = 40f;
        public const float LonelyBelow = 30f;
        public const int LonelyAfterDays = 3;

        [Serialize] private float social = SocialStart;
        /// <summary>Day ends in a row with the need below <see cref="LonelyBelow"/>.</summary>
        [Serialize] private int lowDays;

        public float Social => social;

        public int LowDays => lowDays;

        private void SpawnSocial()
        {
            if (Options.Instance.SocialNeed)
            {
                UpdateSocialEffects();
            }
        }

        private void Fill(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }
            social = Mathf.Min(SocialMax, social + amount);
            if (social >= LonelyBelow)
            {
                lowDays = 0;
            }
            UpdateSocialEffects();
        }

        private void Drain()
        {
            social = Mathf.Max(0f, social - SocialDrainPerDay);
            lowDays = social < LonelyBelow ? lowDays + 1 : 0;
            UpdateSocialEffects();
        }

        public void UpdateSocialEffects()
        {
            if (!Options.Instance.SocialNeed || !TryGetComponent(out Effects effects))
            {
                return;
            }
            bool well = social >= WellSocialisedOn || (social >= WellSocialisedOff && effects.HasEffect(SocialEffects.WellSocialised));
            bool lonely = social < LonelyBelow && lowDays >= LonelyAfterDays;
            Set(effects, SocialEffects.WellSocialised, well);
            Set(effects, SocialEffects.Lonely, lonely);
        }

        private static void Set(Effects effects, string id, bool on)
        {
            bool has = effects.HasEffect(id);
            if (on && !has)
            {
                effects.Add(id, true);
            }
            else if (!on && has)
            {
                effects.Remove(id);
            }
        }

        /// <summary>Tests: puts the need at <paramref name="value"/> after <paramref name="low"/> low day ends.</summary>
        public void SetSocialForTest(float value, int low)
        {
            social = value;
            lowDays = low;
            UpdateSocialEffects();
        }
    }
}
