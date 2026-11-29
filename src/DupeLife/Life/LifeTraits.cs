using System;
using System.Collections.Generic;
using DupeLife.Core;
using HarmonyLib;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace DupeLife.Life
{
    /// <summary>What a life-trait card is drawn from.</summary>
    public enum LifeCardKind
    {
        /// <summary>The work done on most days (a skill group).</summary>
        Work = 0,
        /// <summary>A like: the favourite meal or pastime.</summary>
        Like = 1,
        /// <summary>The bad event met on most days: the trait takes its sting away.</summary>
        Sting = 2,
        /// <summary>A card added to make up three when the record offers fewer.</summary>
        Other = 3,
    }

    /// <summary>
    /// Fulfilment's rewards as real game modifiers: the "Thriving" effect (+10 % skill experience through the
    /// <see cref="SkillExperience"/> attribute; the overjoyed threshold at +4 instead of +8) and the life traits, real
    /// <see cref="Trait"/>s granted at 33, 66 and 100. All are registered only while Fulfilment is on: a save loaded
    /// with it off, or without the mod, skips the unknown effect, and <c>Traits.OnSpawn</c> skips trait ids the Db does
    /// not have (keeping them in the list, so they come back when Fulfilment is on again).
    /// Strength follows vanilla traits: a work trait is +2 to one attribute (vanilla good traits give +3, and a
    /// Duplicant earns up to three life traits); a like is one meal grade (vanilla Simple Tastes) or +1 morale; a sting
    /// trait ignores one common bad effect, like vanilla Frost Proof, or stops one cause of waking.
    /// </summary>
    internal static class LifeTraits
    {
        public const string ThrivingEffect = "DupeLife_Thriving";
        public const string SkillExperienceId = "DupeLife_SkillExperience";
        /// <summary>Thriving's bonus to skill experience, in percent.</summary>
        public const float ThrivingSkillExperience = 10f;
        /// <summary>Morale above expectation from which a Thriving Duplicant can be overjoyed (vanilla: 8).</summary>
        public const float ThrivingJoyExcess = 4f;
        public const int WorkBonus = 2;

        public static readonly Tag SoundSleeperTag = TagManager.Create("DupeLife_SoundSleeper");
        public static readonly Tag WarmSleeperTag = TagManager.Create("DupeLife_WarmSleeper");

        public static Klei.AI.Attribute SkillExperience { get; private set; }

        /// <summary>One life trait: the card kind, what it answers (skill group id, "meal", "pastime" or a bad event).</summary>
        public sealed class Def
        {
            public string Id;
            public LifeCardKind Kind;
            public string SkillGroup;
            public string Like;
            public LifeEvent Sting;
            public Func<string> Name;
            public Func<string> Effect;
        }

        public const string LikeMeal = "meal";
        public const string LikePastime = "pastime";

        public static readonly Def[] All =
        {
            Work("DupeLife_DeepDigger", "Mining", () => Text.TraitDeepDigger),
            Work("DupeLife_SureBuilder", "Building", () => Text.TraitSureBuilder),
            Work("DupeLife_PlantFriend", "Farming", () => Text.TraitPlantFriend),
            Work("DupeLife_KitchenRegular", "Cooking", () => Text.TraitKitchenRegular),
            Work("DupeLife_LabRegular", "Research", () => Text.TraitLabRegular),
            Work("DupeLife_CritterFriend", "Ranching", () => Text.TraitCritterFriend),
            new Def { Id = "DupeLife_GoodAppetite", Kind = LifeCardKind.Like, Like = LikeMeal, Name = () => Text.TraitGoodAppetite, Effect = () => Text.TraitGoodAppetiteEffect },
            new Def { Id = "DupeLife_Content", Kind = LifeCardKind.Like, Like = LikePastime, Name = () => Text.TraitContent, Effect = () => Text.TraitContentEffect },
            new Def { Id = "DupeLife_SoundSleeper", Kind = LifeCardKind.Sting, Sting = LifeEvent.WokenByLight, Name = () => Text.TraitSoundSleeper, Effect = () => Text.TraitSoundSleeperEffect },
            new Def { Id = "DupeLife_WarmSleeper", Kind = LifeCardKind.Sting, Sting = LifeEvent.WokenByCold, Name = () => Text.TraitWarmSleeper, Effect = () => Text.TraitWarmSleeperEffect },
            new Def { Id = "DupeLife_DryFeet", Kind = LifeCardKind.Sting, Sting = LifeEvent.WetFeet, Name = () => Text.TraitDryFeet, Effect = () => Text.TraitDryFeetEffect },
            new Def { Id = "DupeLife_SteadyEars", Kind = LifeCardKind.Sting, Sting = LifeEvent.PoppedEardrums, Name = () => Text.TraitSteadyEars, Effect = () => Text.TraitSteadyEarsEffect },
        };

        private static Def Work(string id, string group, Func<string> name) =>
            new Def { Id = id, Kind = LifeCardKind.Work, SkillGroup = group, Name = name, Effect = () => WorkEffect(group) };

        private static string WorkEffect(string group)
        {
            Klei.AI.Attribute a = WorkAttribute(group);
            return string.Format(Text.TraitWorkEffect, WorkBonus, a != null ? a.Name : group);
        }

        /// <summary>The attribute a skill group trains (Mining: Excavation), from the game's skill groups.</summary>
        public static Klei.AI.Attribute WorkAttribute(string group)
        {
            Database.SkillGroup g = Db.Get().SkillGroups.TryGet(group);
            return g != null && g.relevantAttributes != null && g.relevantAttributes.Count > 0 ? g.relevantAttributes[0] : null;
        }

        public static Def Find(string id)
        {
            foreach (Def d in All)
            {
                if (d.Id == id)
                {
                    return d;
                }
            }
            return null;
        }

        // ---- Registration (Db.Initialize, Fulfilment on) ----

        public static void Register()
        {
            Db db = Db.Get();
            SkillExperience = new Klei.AI.Attribute(SkillExperienceId, Text.AttributeSkillExperience, "", Text.AttributeSkillExperienceDesc, 0f,
                Klei.AI.Attribute.Display.Never, false);
            SkillExperience.SetFormatter(new StandardAttributeFormatter(GameUtil.UnitClass.Percent, GameUtil.TimeSlice.None));
            db.Attributes.Add(SkillExperience);

            Effect thriving = new Effect(ThrivingEffect, Text.EffectThrivingName, Text.EffectThrivingTooltip, 0f, true, false, false);
            thriving.Add(new AttributeModifier(SkillExperienceId, ThrivingSkillExperience, Text.EffectThrivingName));
            db.effects.Add(thriving);

            foreach (Def d in All)
            {
                Trait t = db.CreateTrait(d.Id, d.Name(), string.Format(Text.TraitDesc, d.Effect()), null, true, null, true, false);
                switch (d.Id)
                {
                    case "DupeLife_GoodAppetite":
                        t.Add(new AttributeModifier(db.Attributes.FoodExpectation.Id, 1f, t.Name));
                        break;
                    case "DupeLife_Content":
                        t.Add(new AttributeModifier(db.Attributes.QualityOfLife.Id, 1f, t.Name));
                        break;
                    case "DupeLife_SoundSleeper":
                        t.OnAddTrait = go => go.AddTag(SoundSleeperTag);
                        break;
                    case "DupeLife_WarmSleeper":
                        t.OnAddTrait = go => go.AddTag(WarmSleeperTag);
                        break;
                    case "DupeLife_DryFeet":
                        t.AddIgnoredEffects(new[] { "WetFeet", "SoakingWet" });
                        break;
                    case "DupeLife_SteadyEars":
                        t.AddIgnoredEffects(new[] { "PoppedEarDrums" });
                        break;
                    default:
                        Klei.AI.Attribute a = WorkAttribute(d.SkillGroup);
                        if (a != null)
                        {
                            t.Add(new AttributeModifier(a.Id, WorkBonus, t.Name));
                        }
                        break;
                }
            }
        }

        // ---- Patches (Fulfilment on) ----

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(MinionResume), nameof(MinionResume.AddExperience)), "MinionResume.AddExperience",
                typeof(LifeTraits), prefix: nameof(AddExperience_Prefix));
            Patching.Apply(harmony, AccessTools.Method(typeof(JoyBehaviourMonitor.Instance), nameof(JoyBehaviourMonitor.Instance.ShouldBeOverjoyed)),
                "JoyBehaviourMonitor.ShouldBeOverjoyed", typeof(LifeTraits), prefix: nameof(ShouldBeOverjoyed_Prefix));
            Patching.Apply(harmony, AccessTools.Method(typeof(SleepChore.StatesInstance), nameof(SleepChore.StatesInstance.CheckLightLevel)),
                "SleepChore.CheckLightLevel", typeof(LifeTraits), prefix: nameof(CheckLightLevel_Prefix));
            Patching.Apply(harmony, AccessTools.Method(typeof(SleepChore.StatesInstance), nameof(SleepChore.StatesInstance.CheckTemperature)),
                "SleepChore.CheckTemperature", typeof(LifeTraits), prefix: nameof(CheckTemperature_Prefix));
        }

        /// <summary>All skill experience (work and passive) is scaled by the Duplicant's skill-experience bonus.</summary>
        private static void AddExperience_Prefix(MinionResume __instance, ref float amount)
        {
            try
            {
                AttributeInstance bonus = SkillExperience?.Lookup(__instance);
                if (bonus != null && amount > 0f)
                {
                    float percent = bonus.GetTotalValue();
                    if (percent != 0f)
                    {
                        amount *= 1f + percent / 100f;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifeTraits.Experience", e);
            }
        }

        /// <summary>A Thriving Duplicant can be overjoyed from <see cref="ThrivingJoyExcess"/> above expectation, on the game's chance curve.</summary>
        private static bool ShouldBeOverjoyed_Prefix(JoyBehaviourMonitor.Instance __instance, ref bool __result)
        {
            try
            {
                LifeRecord r = LifeRecord.Of(__instance.gameObject);
                if (r == null || !r.Thriving || __instance.qolAttribute == null || __instance.expectationAttribute == null)
                {
                    return true;
                }
                float excess = __instance.qolAttribute.GetTotalValue() - __instance.expectationAttribute.GetTotalValue();
                __result = excess >= ThrivingJoyExcess && UnityEngine.Random.Range(0f, 100f) <= JoyChance(excess);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifeTraits.Joy", e);
                return true;
            }
        }

        /// <summary>The game's chance of an overjoyed reaction, with the threshold moved down to <see cref="ThrivingJoyExcess"/>.</summary>
        public static float JoyChance(float excess) => MathUtil.ReRange(Mathf.Min(excess, TRAITS.JOY_REACTIONS.MAX_MORALE_EXCESS), ThrivingJoyExcess,
            TRAITS.JOY_REACTIONS.MAX_MORALE_EXCESS, TRAITS.JOY_REACTIONS.MIN_REACTION_CHANCE, TRAITS.JOY_REACTIONS.MAX_REACTION_CHANCE);

        /// <summary>Sound Sleeper: light does not wake them (as for the game's Loud Sleepers); fear of the dark still does.</summary>
        private static bool CheckLightLevel_Prefix(SleepChore.StatesInstance __instance)
        {
            try
            {
                GameObject sleeper = __instance.sm.sleeper.Get(__instance);
                return sleeper == null || !sleeper.HasTag(SoundSleeperTag) || __instance.sm.needsNightLight.Get(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifeTraits.Light", e);
                return true;
            }
        }

        /// <summary>Warm Sleeper: cold does not wake them.</summary>
        private static bool CheckTemperature_Prefix(SleepChore.StatesInstance __instance)
        {
            try
            {
                GameObject sleeper = __instance.sm.sleeper.Get(__instance);
                return sleeper == null || !sleeper.HasTag(WarmSleeperTag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifeTraits.Cold", e);
                return true;
            }
        }
    }
}
