using System.Collections.Generic;
using DupeLife.Core;
using DupeLife.Life;
using Klei.AI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DupeLife.Ui
{
    /// <summary>The Needs and Likes sections of the Life tab.</summary>
    internal sealed partial class LifePanel
    {
        private const float NeedLabelWidth = 58f;
        private const float LikeLabelWidth = 62f;

        internal NeedRow calories, stamina, bladder, stress, social, decor, hygiene, fun;
        internal LikeRow likeMeal, likePastime, likeInterests, likePeeve;
        private readonly List<string> interestNames = new List<string>();
        private readonly List<string> interestTracks = new List<string>();

        private void BuildNeeds(Transform body)
        {
            Database.Amounts amounts = Db.Get().Amounts;
            calories = new NeedRow(body, "Calories", amounts.Calories.Name);
            stamina = new NeedRow(body, "Stamina", amounts.Stamina.Name);
            bladder = new NeedRow(body, "Bladder", amounts.Bladder.Name);
            stress = new NeedRow(body, "Stress", amounts.Stress.Name);
            social = new NeedRow(body, "Social", Text.NeedSocial + " <size=70%><mark=#f6e7b4ff><color=#5a4610><b> " + Text.NeedNew + " </b></color></mark></size>");
            decor = new NeedRow(body, "Decor", amounts.Decor.Name);
            hygiene = new NeedRow(body, "Hygiene", Text.NeedHygiene);
            fun = new NeedRow(body, "Fun", Text.NeedFun);
            Amount(calories, amounts.Calories);
            Amount(stamina, amounts.Stamina);
            Amount(bladder, amounts.Bladder);
            Amount(stress, amounts.Stress);
            Amount(decor, amounts.Decor);
            UiBits.Tip(social.Root, SocialTooltip);
            UiBits.Tip(hygiene.Root, HygieneTooltip);
            UiBits.Tip(fun.Root, FunTooltip);
        }

        private void Amount(NeedRow row, Amount amount) => UiBits.Tip(row.Root, () =>
        {
            AmountInstance instance = Shown != null ? amount.Lookup(Shown) : null;
            return instance != null ? amount.GetTooltip(instance) : "";
        });

        private void FillNeeds(MinionIdentity minion)
        {
            Database.Amounts amounts = Db.Get().Amounts;
            // Bionic Duplicants have no Calories, Bladder or Stamina: those rows hide.
            AmountInstance cal = amounts.Calories.Lookup(minion);
            calories.Fill(cal != null, cal != null ? cal.value / Mathf.Max(1f, cal.GetMax()) : 0f, false, cal != null ? GameUtil.GetFormattedCalories(cal.value) : "");
            Percent(stamina, amounts.Stamina.Lookup(minion), false);
            Percent(bladder, amounts.Bladder.Lookup(minion), true);
            Percent(stress, amounts.Stress.Lookup(minion), true);

            bool needOn = Options.Instance.SocialNeed && record != null;
            if (needOn)
            {
                float s = record.Social;
                social.Fill(true, s / 100f, false, s >= 70f ? Text.NeedHigh : s >= 40f ? (string)Text.NeedOk : Text.NeedLow);
            }
            else
            {
                social.Fill(false, 0f, false, "");
            }

            AmountInstance d = amounts.Decor.Lookup(minion);
            if (d != null)
            {
                float v = d.value;
                decor.Fill(true, (v + 30f) / 90f, false, UiBits.Signed(v), v >= 0f ? UiBits.Good : v >= -15f ? UiBits.Mid : UiBits.Bad);
            }
            else
            {
                decor.Fill(false, 0f, false, "");
            }

            Effects effects = minion.GetComponent<Effects>();
            EffectInstance showered = effects != null ? effects.Get(Shower.SHOWER_EFFECT) : null;
            hygiene.Fill(true, showered != null ? Remaining(showered) : 0f, false, showered != null ? (string)Text.NeedShowered : Text.NeedNone);
            EffectInstance funEffect = RecreationEffect(effects);
            fun.Fill(true, funEffect != null ? Remaining(funEffect) : 0f, false, funEffect != null ? funEffect.effect.Name : (string)Text.NeedNone);
            needsSection.SetActive(true);
        }

        private static void Percent(NeedRow row, AmountInstance instance, bool highIsBad)
        {
            if (instance == null)
            {
                row.Fill(false, 0f, false, "");
                return;
            }
            float f = instance.value / Mathf.Max(1f, instance.GetMax());
            row.Fill(true, f, highIsBad, GameUtil.GetFormattedPercent(f * 100f));
        }

        private static float Remaining(EffectInstance e) => e.effect.duration > 0f ? e.timeRemaining / e.effect.duration : 1f;

        /// <summary>The recreation effect still running from the last pastime the record saw, or null.</summary>
        private EffectInstance RecreationEffect(Effects effects)
        {
            if (effects == null || record == null || string.IsNullOrEmpty(record.LastFun))
            {
                return null;
            }
            return effects.Get(record.LastFun);
        }

        private string SocialTooltip()
        {
            if (record == null)
            {
                return "";
            }
            string text = Text.NeedSocialTooltip;
            return record.IsLonely ? text + "\n\n" + string.Format(Text.NeedLonelyTooltip, record.LowDays) : text;
        }

        private string HygieneTooltip()
        {
            EffectInstance e = Shown != null ? Shown.GetComponent<Effects>()?.Get(Shower.SHOWER_EFFECT) : null;
            return e != null ? string.Format(Text.NeedShoweredTooltip, (e.timeRemaining / Constants.SECONDS_PER_CYCLE).ToString("0.0"))
                : (string)Text.NeedNotShoweredTooltip;
        }

        private string FunTooltip()
        {
            EffectInstance e = Shown != null ? RecreationEffect(Shown.GetComponent<Effects>()) : null;
            return e != null ? string.Format(Text.NeedFunTooltip, e.effect.Name) : (string)Text.NeedNoFunTooltip;
        }

        // ---- Likes ----

        private void BuildLikes(Transform body)
        {
            likeMeal = new LikeRow(body, "Meal", Text.LikeMeal);
            likePastime = new LikeRow(body, "Pastime", Text.LikePastime);
            likeInterests = new LikeRow(body, "Interests", Text.LikeInterests);
            likePeeve = new LikeRow(body, "PetPeeve", Text.LikePetPeeve);
            UiBits.Tip(likeMeal.Root, () =>
            {
                Tally t = record?.FavouriteMeal;
                return t != null ? string.Format(Text.LikeMealTooltip, t.Count) : (string)Text.LikeNotYetTooltip;
            });
            UiBits.Tip(likePastime.Root, () =>
            {
                Tally t = record?.FavouritePastime;
                return t != null ? string.Format(Text.LikePastimeTooltip, t.Count) : (string)Text.LikeNotYetTooltip;
            });
            UiBits.Tip(likeInterests.Root, () => interestTracks.Count > 0 ? string.Format(Text.LikeInterestsTooltip, string.Join(", ", interestTracks)) : "");
            UiBits.Tip(likePeeve.Root, () =>
            {
                LifeEvent? peeve = record?.PetPeeve;
                return peeve.HasValue ? string.Format(Text.LikePetPeeveTooltip, record.DaysMet(peeve.Value)) : (string)Text.LikeNotYetTooltip;
            });
        }

        private void FillLikes(MinionIdentity minion)
        {
            bool on = LifeRecord.Running && record != null;
            likesSection.SetActive(on);
            if (!on)
            {
                return;
            }
            Tally meal = record.FavouriteMeal;
            likeMeal.Fill(meal != null ? LifeLook.PrefabName(meal.Id) : Text.LikeNotYet, meal != null ? UiBits.Strong : UiBits.Dim);
            Tally pastime = record.FavouritePastime;
            likePastime.Fill(pastime != null ? LifeLook.EffectName(pastime.Id) : Text.LikeNotYet, pastime != null ? UiBits.Strong : UiBits.Dim);
            interestNames.Clear();
            interestTracks.Clear();
            if (minion.TryGetComponent(out MinionResume resume))
            {
                foreach (Database.SkillGroup group in Db.Get().SkillGroups.resources)
                {
                    if (resume.AptitudeBySkillGroup.TryGetValue(group.IdHash, out float aptitude) && aptitude > 0f)
                    {
                        interestNames.Add(group.Name);
                        LifeTrack t = LifeTracks.OfSkillGroup(group.Id);
                        if (LifeTracks.Valid(t) && !interestTracks.Contains(LifeTracks.Name(t)))
                        {
                            interestTracks.Add(LifeTracks.Name(t));
                        }
                    }
                }
            }
            likeInterests.Fill(interestNames.Count > 0 ? string.Join(", ", interestNames) : Text.LikeNone, interestNames.Count > 0 ? UiBits.Strong : UiBits.Dim);
            likeInterests.Root.SetActive(Options.Instance.Fulfilment);
            LifeEvent? peeve = record.PetPeeve;
            likePeeve.Fill(peeve.HasValue ? LifeEvents.Describe(peeve.Value) : Text.LikeNotYet, peeve.HasValue ? UiBits.BadText : UiBits.Dim);
        }

        /// <summary>A need: its name, a bar and a short value.</summary>
        internal sealed class NeedRow
        {
            public readonly GameObject Root;
            public readonly LocText Value;
            private readonly UiBar bar;

            public NeedRow(Transform parent, string name, string label)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, name, 6f);
                UiBits.Pad(row, 0, 0, 1, 1);
                Root = row.gameObject;
                LocText l = UiBits.Label(row.transform, "Name", 0.95f, UiBits.PanelText);
                UiBits.SetText(l, label);
                UiBits.Size(l, NeedLabelWidth);
                bar = new UiBar(row.transform, "Bar", 7f, UiBits.BarBack);
                Value = UiBits.Label(row.transform, "Value", 0.9f, UiBits.Hex(0x555555), align: TextAlignmentOptions.Right);
                UiBits.Size(Value, NeedLabelWidth);
            }

            public void Fill(bool on, float fill, bool highIsBad, string value, Color? colour = null)
            {
                UiBits.SetActive(Root.transform, on);
                if (!on)
                {
                    return;
                }
                fill = Mathf.Clamp01(fill);
                float goodness = highIsBad ? 1f - fill : fill;
                bar.Set(0f, fill, colour ?? (goodness >= 0.35f ? UiBits.Good : goodness >= 0.15f ? UiBits.Mid : UiBits.Bad));
                UiBits.SetText(Value, value);
            }
        }

        /// <summary>A like: a dim label and its value.</summary>
        internal sealed class LikeRow
        {
            public readonly GameObject Root;
            public readonly LocText Value;

            public LikeRow(Transform parent, string name, string label)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, name, 6f, TextAnchor.UpperLeft);
                UiBits.Pad(row, 0, 0, 2, 2);
                Root = row.gameObject;
                LocText l = UiBits.Label(row.transform, "Name", 0.9f, UiBits.Dim);
                UiBits.SetText(l, label);
                UiBits.Size(l, LikeLabelWidth);
                Value = UiBits.Label(row.transform, "Value", 0.95f, UiBits.Strong, wrap: true);
                UiBits.Size(Value, flexWidth: 1f);
            }

            public void Fill(string value, Color colour)
            {
                UiBits.SetText(Value, value);
                Value.color = colour;
            }
        }
    }
}
