using System.Collections.Generic;
using DupeLife.Core;
using DupeLife.Social;
using Klei.AI;
using KSerialization;

namespace DupeLife.Life
{
    /// <summary>
    /// Fulfilment's rewards (milestone M4). Thriving: on at <see cref="ThrivingOn"/>, lost below <see cref="ThrivingOff"/>
    /// (the "Thriving" effect, <see cref="LifeTraits"/>). Life traits: the first time the meter reaches 33, 66 and 100
    /// three cards are drawn from the record (the work done on most days, a like, the bad event met on most days) and
    /// one becomes a real trait, kept for good. With the colony's "I choose" order the cards wait as a pending choice
    /// (<see cref="PendingCards"/>, <see cref="Choose"/>), for the Life tab to show; "Choose for me" takes the first card.
    /// No pop-up, no notification. The meter itself only rises with good days and falls with bad ones; a low meter has
    /// no penalty.
    /// </summary>
    public sealed partial class LifeRecord
    {
        public const float ThrivingOn = 50f;
        public const float ThrivingOff = 40f;
        public static readonly int[] Milestones = { 33, 66, 100 };
        public const int CardsPerChoice = 3;

        [Serialize] private bool thriving;
        /// <summary>Milestones reached so far (0 to 3); reaching one again after the meter fell offers nothing.</summary>
        [Serialize] private int milestonesReached;
        /// <summary>Cards waiting for a choice, <see cref="CardsPerChoice"/> or fewer per milestone, oldest first.</summary>
        [Serialize] private List<LifeCard> pending = new List<LifeCard>();
        [Serialize] private List<LifeTraitRecord> lifeTraits = new List<LifeTraitRecord>();
        /// <summary>Days each skill group was worked (once a day).</summary>
        [Serialize] private List<Tally> workDays = new List<Tally>();
        [Serialize] private List<string> todayWork = new List<string>();

        public bool Thriving => thriving;

        public int MilestonesReached => milestonesReached;

        /// <summary>Life traits earned, in order.</summary>
        public IReadOnlyList<LifeTraitRecord> EarnedTraits => lifeTraits;

        /// <summary>Milestones waiting for a choice.</summary>
        public int PendingCount
        {
            get
            {
                int n = 0, last = -1;
                foreach (LifeCard c in pending)
                {
                    if (c.Milestone != last)
                    {
                        n++;
                        last = c.Milestone;
                    }
                }
                return n;
            }
        }

        /// <summary>The oldest milestone waiting for a choice (33, 66 or 100), or 0.</summary>
        public int PendingMilestone => pending.Count > 0 ? pending[0].Milestone : 0;

        /// <summary>The cards of the oldest waiting milestone, first card first (empty when nothing waits).</summary>
        public List<LifeCard> PendingCards
        {
            get
            {
                List<LifeCard> cards = new List<LifeCard>(CardsPerChoice);
                foreach (LifeCard c in pending)
                {
                    if (c.Milestone == PendingMilestone)
                    {
                        cards.Add(c);
                    }
                }
                return cards;
            }
        }

        public IReadOnlyList<Tally> WorkDays => workDays;

        private void SpawnFulfilment()
        {
            pending ??= new List<LifeCard>();
            lifeTraits ??= new List<LifeTraitRecord>();
            workDays ??= new List<Tally>();
            todayWork ??= new List<string>();
            pending.RemoveAll(c => c == null || string.IsNullOrEmpty(c.TraitId));
            workDays.RemoveAll(t => t == null || string.IsNullOrEmpty(t.Id));
            if (Options.Instance.Fulfilment)
            {
                UpdateThrivingEffect();
            }
        }

        /// <summary>A work of this skill group was finished today.</summary>
        public void NoteWorkGroup(string skillGroup)
        {
            if (!string.IsNullOrEmpty(skillGroup) && !todayWork.Contains(skillGroup))
            {
                todayWork.Add(skillGroup);
            }
        }

        private void CloseWorkDay()
        {
            foreach (string g in todayWork)
            {
                Count(workDays, g);
            }
        }

        /// <summary>After the meter moved: Thriving on or off, and any milestone reached for the first time.</summary>
        private void UpdateRewards()
        {
            if (!thriving && fulfilment >= ThrivingOn)
            {
                thriving = true;
            }
            else if (thriving && fulfilment < ThrivingOff)
            {
                thriving = false;
            }
            UpdateThrivingEffect();
            while (milestonesReached < Milestones.Length && fulfilment >= Milestones[milestonesReached])
            {
                int at = Milestones[milestonesReached];
                milestonesReached++;
                Offer(at);
            }
        }

        private void UpdateThrivingEffect()
        {
            if (TryGetComponent(out Effects effects) && Db.Get().effects.TryGet(LifeTraits.ThrivingEffect) != null)
            {
                Set(effects, LifeTraits.ThrivingEffect, thriving);
            }
        }

        private void Offer(int milestone)
        {
            List<LifeCard> cards = DrawCards(milestone);
            if (cards.Count == 0)
            {
                return;
            }
            if (LifeColony.ChooseForMe)
            {
                Grant(cards[0]);
            }
            else
            {
                pending.AddRange(cards);
            }
        }

        /// <summary>Takes card <paramref name="index"/> of the oldest waiting choice. False when nothing waits or the index is out of range.</summary>
        public bool Choose(int index)
        {
            List<LifeCard> cards = PendingCards;
            if (index < 0 || index >= cards.Count)
            {
                return false;
            }
            int milestone = cards[0].Milestone;
            pending.RemoveAll(c => c.Milestone == milestone);
            return Grant(cards[index]);
        }

        /// <summary>"Choose for me": every waiting choice takes its first card.</summary>
        public void ChooseAllFirst()
        {
            while (pending.Count > 0)
            {
                Choose(0);
            }
        }

        private bool Grant(LifeCard card)
        {
            Trait trait = Db.Get().traits.TryGet(card.TraitId);
            if (trait == null || !TryGetComponent(out Traits traits))
            {
                return false;
            }
            if (!traits.HasTrait(trait))
            {
                traits.Add(trait);
            }
            lifeTraits.Add(new LifeTraitRecord { Id = card.TraitId, Milestone = card.Milestone, Cycle = SocialLedger.Cycle });
            return true;
        }

        private bool Owned(string traitId)
        {
            foreach (LifeTraitRecord t in lifeTraits)
            {
                if (t.Id == traitId)
                {
                    return true;
                }
            }
            foreach (LifeCard c in pending)
            {
                if (c.TraitId == traitId)
                {
                    return true;
                }
            }
            return TryGetComponent(out Traits traits) && traits.HasTrait(traitId);
        }

        // ---- Drawing the cards ----

        /// <summary>
        /// Three cards for a milestone: the work done on most days, a like (favourite meal, else favourite pastime), the
        /// bad event met on most days that a trait answers. Each only once met on <see cref="MinTimesForLike"/> days or
        /// more; a missing kind is made up from the next work, like or bad event, then from the catalogue's order.
        /// </summary>
        public List<LifeCard> DrawCards(int milestone)
        {
            List<LifeCard> first = new List<LifeCard>(CardsPerChoice);
            List<LifeCard> spare = new List<LifeCard>();

            List<Tally> works = new List<Tally>(workDays);
            works.Sort((a, b) => b.Count.CompareTo(a.Count));
            bool workTaken = false;
            foreach (Tally w in works)
            {
                LifeTraits.Def def = TraitForWork(w.Id);
                if (def == null || Owned(def.Id))
                {
                    continue;
                }
                LifeCard card = new LifeCard { TraitId = def.Id, KindValue = (int)LifeCardKind.Work, Subject = w.Id, Times = w.Count, Milestone = milestone };
                if (!workTaken && w.Count >= MinTimesForLike)
                {
                    first.Add(card);
                    workTaken = true;
                }
                else
                {
                    spare.Add(card);
                }
            }

            bool likeTaken = false;
            AddLike(LifeTraits.LikeMeal, FavouriteMeal, milestone, first, spare, ref likeTaken);
            AddLike(LifeTraits.LikePastime, FavouritePastime, milestone, first, spare, ref likeTaken);

            List<LifeTraits.Def> stings = new List<LifeTraits.Def>();
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                if (d.Kind == LifeCardKind.Sting && !Owned(d.Id) && DaysMet(d.Sting) > 0)
                {
                    stings.Add(d);
                }
            }
            stings.Sort((a, b) => DaysMet(b.Sting).CompareTo(DaysMet(a.Sting)));
            for (int i = 0; i < stings.Count; i++)
            {
                LifeTraits.Def d = stings[i];
                LifeCard card = new LifeCard { TraitId = d.Id, KindValue = (int)LifeCardKind.Sting, Subject = ((int)d.Sting).ToString(), Times = DaysMet(d.Sting), Milestone = milestone };
                (i == 0 && card.Times >= MinTimesForLike ? first : spare).Add(card);
            }

            foreach (LifeCard c in spare)
            {
                if (first.Count >= CardsPerChoice)
                {
                    break;
                }
                first.Add(c);
            }
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                if (first.Count >= CardsPerChoice)
                {
                    break;
                }
                if (!Owned(d.Id) && !first.Exists(c => c.TraitId == d.Id) && Suits(d))
                {
                    first.Add(new LifeCard { TraitId = d.Id, KindValue = (int)LifeCardKind.Other, Subject = "", Times = 0, Milestone = milestone });
                }
            }
            return first;
        }

        private void AddLike(string like, Tally favourite, int milestone, List<LifeCard> first, List<LifeCard> spare, ref bool taken)
        {
            if (favourite == null)
            {
                return;
            }
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                if (d.Kind == LifeCardKind.Like && d.Like == like && !Owned(d.Id) && Suits(d))
                {
                    LifeCard card = new LifeCard { TraitId = d.Id, KindValue = (int)LifeCardKind.Like, Subject = favourite.Id, Times = favourite.Count, Milestone = milestone };
                    (taken ? spare : first).Add(card);
                    taken = true;
                    return;
                }
            }
        }

        private static LifeTraits.Def TraitForWork(string skillGroup)
        {
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                if (d.Kind == LifeCardKind.Work && d.SkillGroup == skillGroup)
                {
                    return d;
                }
            }
            return null;
        }

        /// <summary>A trait that would do nothing for this Duplicant is never offered (a Bionic does not eat).</summary>
        private bool Suits(LifeTraits.Def d) => d.Like != LifeTraits.LikeMeal || Db.Get().Attributes.FoodExpectation.Lookup(this) != null;

        /// <summary>Tests: puts the meter at <paramref name="value"/> and applies the rewards, as a closed day would.</summary>
        public void SetFulfilmentForTest(float value)
        {
            fulfilment = UnityEngine.Mathf.Clamp(value, 0f, FulfilmentMax);
            UpdateRewards();
        }

        private void CopyFulfilmentFrom(LifeRecord other)
        {
            thriving = other.thriving;
            milestonesReached = other.milestonesReached;
            pending = new List<LifeCard>();
            foreach (LifeCard c in other.pending ?? pending)
            {
                pending.Add(c.Copy());
            }
            lifeTraits = new List<LifeTraitRecord>();
            foreach (LifeTraitRecord t in other.lifeTraits ?? lifeTraits)
            {
                lifeTraits.Add(new LifeTraitRecord { Id = t.Id, Milestone = t.Milestone, Cycle = t.Cycle });
            }
            workDays = Tally.CopyAll(other.workDays);
            todayWork = Copy(other.todayWork);
        }

        private void ResetFulfilmentForTest()
        {
            thriving = false;
            milestonesReached = 0;
            pending.Clear();
            lifeTraits.Clear();
            workDays.Clear();
            todayWork.Clear();
            UpdateThrivingEffect();
        }
    }

    /// <summary>One card of a life-trait choice and why it was drawn ("Mined on 96 days", "Ate Barbeque 14 times").</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifeCard
    {
        [Serialize] public string TraitId;
        [Serialize] public int KindValue;
        /// <summary>Work: the skill group id; like: the food prefab id or recreation effect id; sting: the bad event's number.</summary>
        [Serialize] public string Subject;
        /// <summary>Days (work, sting) or times (like) behind the card.</summary>
        [Serialize] public int Times;
        [Serialize] public int Milestone;

        public LifeCardKind Kind => (LifeCardKind)KindValue;

        public LifeCard Copy() => new LifeCard { TraitId = TraitId, KindValue = KindValue, Subject = Subject, Times = Times, Milestone = Milestone };
    }

    /// <summary>A life trait earned: which, at which milestone, on which cycle.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifeTraitRecord
    {
        [Serialize] public string Id;
        [Serialize] public int Milestone;
        [Serialize] public int Cycle;
    }
}
