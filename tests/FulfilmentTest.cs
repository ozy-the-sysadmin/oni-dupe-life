// Fulfilment's rewards (milestone M4), run with the toolbox's harness from the repository root (the oniprobe MCP tools,
// or <toolbox>\harness\oniprobe.ps1):
//   test tests\FulfilmentTest.cs  arg "check;math;thriving;learning;joy;milestones;stings"
// then, to check the rewards stop with the option off and come back:
//   arg "save:Fulfil_On"; KeepOffTest "write:off"; restart; TestLab.Load Fulfil_On; arg "off"; KeepOffTest "write:on";
//   restart; TestLab.Load Fulfil_On; arg "back;cleanup"
// The steps work on the last non-Bionic Duplicant by name (the one StoredTest stores), paused, through the record's
// real entry points, and leave its record full of test days.
// Steps (';'-separated):
//   check      the Thriving effect, the skill-experience attribute and the 12 life traits are registered; every
//              Duplicant carries the attribute; the colony has its standing order, "I choose" by default
//   math       the meter: a very good day adds 3 (the cap), a bad day takes away, it never goes below 0 and a low meter
//              adds no effect; a typical good day (+2) fills it in 40 to 60 days
//   thriving   on at 50, kept down to 40, lost below 40; the effect follows
//   learning   skill experience: +10 % while Thriving, plain otherwise
//   joy        at 6 morale above expectation: a Thriving Duplicant is sometimes overjoyed (100 000 rolls, near the
//              game's chance curve moved to 4), a not Thriving one never
//   milestones a record with Mining days, a favourite meal and a pet peeve (woken by light): at 33 a pending choice of
//              Deep Digger, Good Appetite, Sound Sleeper (in that order); choosing the third grants the trait (a real
//              trait, the Sound Sleeper tag); the meter falling and rising again offers nothing; at 66 a new choice
//              without Sound Sleeper; "Choose for me" settles it with its first card; at 100 the first card is taken at
//              once; three life traits, nothing pending
//   stings     Dry Feet ignores wet feet, Steady Ears popped eardrums (game effects added and refused); Good Appetite
//              raises the food expectation by one grade
//   save:<n>   pause and save
//   off        (Fulfilment off at load) the life traits are kept in the Duplicant's trait ids but not applied, no
//              Thriving effect, no Life trait in the Db, the record keeps its milestones
//   back       (on again) the traits apply again and Thriving is back
//   cleanup    the life traits removed, the record reset, the order back to "I choose"
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Life;
using Klei.AI;
using TUNING;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class FulfilmentTest
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "fulfilment.txt");

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Fulfilment " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                try
                {
                    Kit.Pause();
                    MinionIdentity m = Pick();
                    LifeRecord rec = LifeRecord.Of(m);
                    switch (p[0])
                    {
                        case "check": Check(o, r); break;
                        case "math": Math(rec, o, r); break;
                        case "thriving": Thriving(rec, r); break;
                        case "learning": Learning(m, rec, r); break;
                        case "joy": Joy(m, rec, o, r); break;
                        case "milestones": Milestones(m, rec, o, r); break;
                        case "stings": Stings(o, r); break;
                        case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                        case "off": Off(m, rec, o, r); break;
                        case "back": Back(m, rec, r); break;
                        case "cleanup": Cleanup(m, rec, o); break;
                        default: r.Check(false, "known step " + p[0]); break;
                    }
                }
                catch (Exception ex)
                {
                    r.Check(false, "step " + step, ex.ToString());
                }
                yield return null;
            }
            r.Summary();
        }

        private static MinionIdentity Pick() =>
            Kit.Dupes().Where(d => !d.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(d => d.GetProperName()).LastOrDefault();

        private static void Check(StringBuilder o, Report r)
        {
            r.Check(Db.Get().effects.TryGet(LifeTraits.ThrivingEffect) != null, "Thriving effect registered");
            r.Check(Db.Get().Attributes.TryGet(LifeTraits.SkillExperienceId) != null, "skill-experience attribute registered");
            r.Equal(12, LifeTraits.All.Length, "12 life traits in the catalogue");
            r.Check(LifeTraits.All.All(d => Db.Get().traits.TryGet(d.Id) != null), "every life trait registered");
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                Trait t = Db.Get().traits.Get(d.Id);
                o.Append("  ").Append(t.Name).Append(": ").Append(t.description).Append('\n');
            }
            r.Check(Kit.Dupes().All(d => LifeTraits.SkillExperience.Lookup(d) != null), "every Duplicant carries the attribute");
            r.Check(LifeColony.Instance != null, "the colony has its standing order");
            r.Check(!LifeColony.ChooseForMe, "\"I choose\" by default");
        }

        private static void Day(LifeRecord rec, params LifeEvent[] events)
        {
            foreach (LifeEvent e in events) rec.Add(e);
            rec.CloseDay();
        }

        private static void Math(LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            Day(rec, LifeEvent.SleptWell, LifeEvent.AteGoodMeal, LifeEvent.HadFun, LifeEvent.LevelUp, LifeEvent.LearnedSkill);
            r.Near(3f, rec.Fulfilment, 0.001f, "a very good day adds 3 (the cap)");
            Day(rec, LifeEvent.WokenByLight, LifeEvent.AtePoorMeal);
            r.Near(0.5f, rec.Fulfilment, 0.001f, "a bad day (woken by light, a poor meal, no recreation) takes 2.5 away");
            Day(rec, LifeEvent.WokenByLight, LifeEvent.AtePoorMeal, LifeEvent.Stressed);
            r.Near(0f, rec.Fulfilment, 0.001f, "never below 0");
            Effects fx = rec.GetComponent<Effects>();
            r.Check(!fx.HasEffect(LifeTraits.ThrivingEffect), "a low meter adds no effect (no penalty)");
            rec.ResetForTest();
            int days = 0;
            while (rec.Fulfilment < LifeRecord.FulfilmentMax && days < 200)
            {
                // A typical good day: slept well, a good meal, some fun (1 each), wet feet (-0.5; from the third day the
                // pet peeve, -1): +2.
                Day(rec, LifeEvent.SleptWell, LifeEvent.AteGoodMeal, LifeEvent.HadFun, LifeEvent.WetFeet);
                days++;
            }
            o.Append("  a +").Append(K(rec.History.Last())).Append(" day fills the meter in ").Append(days).Append(" days\n");
            r.Check(days >= 40 && days <= 60, "a typical good day fills the meter in 40 to 60 days", days.ToString());
        }

        private static void Thriving(LifeRecord rec, Report r)
        {
            rec.ResetForTest();
            Effects fx = rec.GetComponent<Effects>();
            rec.SetFulfilmentForTest(49.9f);
            r.Check(!rec.Thriving && !fx.HasEffect(LifeTraits.ThrivingEffect), "not Thriving at 49.9");
            rec.SetFulfilmentForTest(50f);
            r.Check(rec.Thriving && fx.HasEffect(LifeTraits.ThrivingEffect), "Thriving at 50, with its effect");
            rec.SetFulfilmentForTest(40f);
            r.Check(rec.Thriving && fx.HasEffect(LifeTraits.ThrivingEffect), "still Thriving at 40");
            rec.SetFulfilmentForTest(39.9f);
            r.Check(!rec.Thriving && !fx.HasEffect(LifeTraits.ThrivingEffect), "lost below 40, effect gone");
            rec.SetFulfilmentForTest(45f);
            r.Check(!rec.Thriving, "not back at 45 (on again only at 50)");
        }

        private static float Gain(MinionResume resume, float amount)
        {
            float before = resume.TotalExperienceGained;
            resume.AddExperience(amount);
            return resume.TotalExperienceGained - before;
        }

        private static void Learning(MinionIdentity m, LifeRecord rec, Report r)
        {
            MinionResume resume = m.GetComponent<MinionResume>();
            float start = resume.TotalExperienceGained;
            rec.ResetForTest();
            rec.SetFulfilmentForTest(10f);
            r.Near(0f, LifeTraits.SkillExperience.Lookup(m).GetTotalValue(), 0.001f, "no bonus when not Thriving");
            r.Near(100f, Gain(resume, 100f), 0.01f, "plain experience when not Thriving");
            rec.SetFulfilmentForTest(60f);
            r.Near(10f, LifeTraits.SkillExperience.Lookup(m).GetTotalValue(), 0.001f, "Thriving: +10 % skill experience (the attribute)");
            r.Near(110f, Gain(resume, 100f), 0.01f, "Thriving: 10 % more experience");
            float before = resume.TotalExperienceGained;
            resume.AddExperienceWithAptitude(Db.Get().SkillGroups.Mining.Id, 10f, SKILLS.ALL_DAY_EXPERIENCE);
            float work = resume.TotalExperienceGained - before;
            float plain = 10f * resume.GetAptitudeExperienceMultiplier(Db.Get().SkillGroups.Mining.Id, SKILLS.ALL_DAY_EXPERIENCE) * SKILLS.ACTIVE_EXPERIENCE_PORTION;
            r.Near(plain * 1.1f, work, 0.001f, "work experience too");
            rec.SetFulfilmentForTest(30f);
            r.Near(100f, Gain(resume, 100f), 0.01f, "plain again once Thriving is lost");
            resume.totalExperienceGained = start;
        }

        private static int Rolls(JoyBehaviourMonitor.Instance joy, int n)
        {
            int yes = 0;
            for (int i = 0; i < n; i++) if (joy.ShouldBeOverjoyed()) yes++;
            return yes;
        }

        private static void Joy(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            JoyBehaviourMonitor.Instance joy = m.GetSMI<JoyBehaviourMonitor.Instance>();
            if (!r.Require(joy != null, "the Duplicant has the joy monitor")) return;
            AttributeInstance qol = Db.Get().Attributes.QualityOfLife.Lookup(m);
            AttributeInstance exp = Db.Get().Attributes.QualityOfLifeExpectation.Lookup(m);
            AttributeModifier lift = new AttributeModifier(qol.Id, 6f - (qol.GetTotalValue() - exp.GetTotalValue()), "test");
            qol.Add(lift);
            try
            {
                r.Near(6f, qol.GetTotalValue() - exp.GetTotalValue(), 0.001f, "6 morale above expectation");
                const int n = 100000;
                rec.SetFulfilmentForTest(10f);
                int plain = Rolls(joy, n);
                rec.SetFulfilmentForTest(60f);
                int thriving = Rolls(joy, n);
                float expected = n * LifeTraits.JoyChance(6f) / 100f;
                o.Append("  overjoyed in ").Append(n).Append(" rolls: not Thriving ").Append(plain).Append(", Thriving ").Append(thriving)
                    .Append(" (expected about ").Append(K(expected)).Append(")\n");
                r.Equal(0, plain, "not Thriving: never overjoyed below +8");
                r.Check(thriving > expected * 0.5f && thriving < expected * 1.5f, "Thriving: overjoyed from +4, on the game's curve", thriving.ToString());
                rec.SetFulfilmentForTest(30f);
                r.Equal(0, Rolls(joy, n), "Thriving lost: back to the vanilla threshold");
            }
            finally
            {
                qol.Remove(lift);
            }
        }

        private static void Milestones(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeColony.SetChooseForMe(false);
            Traits traits = m.GetComponent<Traits>();
            foreach (LifeTraits.Def d in LifeTraits.All) if (traits.HasTrait(d.Id)) traits.Remove(Db.Get().traits.Get(d.Id));
            // Mining on 5 days, a favourite meal (3 times), woken by light on 4 days (the pet peeve), farming on 1 day.
            for (int i = 0; i < 5; i++)
            {
                rec.NoteWorkGroup("Mining");
                if (i == 0) rec.NoteWorkGroup("Farming");
                if (i < 3) rec.NoteMeal("BasicPlantBar", 2, true);
                if (i < 4) rec.Add(LifeEvent.WokenByLight);
                rec.CloseDay();
            }
            rec.SetFulfilmentForTest(0f);
            r.Equal(0, rec.PendingCount, "nothing pending below 33");
            rec.SetFulfilmentForTest(33f);
            List<LifeCard> cards = rec.PendingCards;
            o.Append("  at 33: ").Append(string.Join(", ", cards.Select(c => c.TraitId + " (" + c.Kind + " " + c.Subject + " x" + c.Times + ")"))).Append('\n');
            r.Equal(1, rec.PendingCount, "a choice waits at 33");
            r.Equal(33, rec.PendingMilestone, "for milestone 33");
            r.Equal("DupeLife_DeepDigger,DupeLife_GoodAppetite,DupeLife_SoundSleeper", string.Join(",", cards.Select(c => c.TraitId)),
                "work first, then the like, then the pet peeve");
            r.Equal(0, rec.EarnedTraits.Count, "no trait before the choice");
            r.Check(rec.Choose(2), "choose the third card");
            r.Check(traits.HasTrait("DupeLife_SoundSleeper"), "Sound Sleeper is a real trait on the Duplicant");
            r.Check(m.HasTag(LifeTraits.SoundSleeperTag), "and light no longer wakes them (tag for the sleep check)");
            r.Equal(0, rec.PendingCount, "nothing pending after the choice");
            r.Equal(33, rec.EarnedTraits[0].Milestone, "earned at 33");
            rec.SetFulfilmentForTest(10f);
            rec.SetFulfilmentForTest(40f);
            r.Equal(0, rec.PendingCount, "falling and rising past 33 again offers nothing");
            rec.SetFulfilmentForTest(66f);
            cards = rec.PendingCards;
            o.Append("  at 66: ").Append(string.Join(", ", cards.Select(c => c.TraitId + " (" + c.Kind + ")"))).Append('\n');
            r.Equal(3, cards.Count, "three cards at 66");
            r.Check(cards.All(c => c.TraitId != "DupeLife_SoundSleeper"), "an earned trait is not offered again");
            string first = cards[0].TraitId;
            LifeColony.SetChooseForMe(true);
            r.Equal(0, rec.PendingCount, "\"Choose for me\" settles the waiting choice");
            r.Check(traits.HasTrait(first), "with its first card", first);
            if (first == "DupeLife_DeepDigger")
            {
                AttributeInstance dig = Db.Get().Attributes.Digging.Lookup(m);
                r.Check(Enumerable.Range(0, dig.Modifiers.Count).Select(i => dig.Modifiers[i]).Any(x => x.Description == Db.Get().traits.Get(first).Name && Mathf.Approximately(x.Value, LifeTraits.WorkBonus)),
                    "Deep Digger: +2 Excavation");
            }
            rec.SetFulfilmentForTest(100f);
            r.Equal(0, rec.PendingCount, "at 100 with \"Choose for me\": nothing waits");
            r.Equal(3, rec.EarnedTraits.Count, "three life traits");
            r.Equal(3, rec.MilestonesReached, "every milestone reached");
            o.Append("  earned: ").Append(string.Join(", ", rec.EarnedTraits.Select(t => t.Id + "@" + t.Milestone))).Append('\n');
            r.Check(rec.Thriving, "Thriving at 100");
            LifeColony.SetChooseForMe(false);
        }

        private static void Stings(StringBuilder o, Report r)
        {
            MinionIdentity other = Kit.Dupes().Where(d => !d.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(d => d.GetProperName()).First();
            Traits traits = other.GetComponent<Traits>();
            Effects fx = other.GetComponent<Effects>();
            foreach (string id in new[] { "WetFeet", "PoppedEarDrums" }) if (fx.HasEffect(id)) fx.Remove(id);
            r.Check(fx.Add("WetFeet", true) != null, "wet feet without the trait");
            fx.Remove("WetFeet");
            AttributeInstance food = Db.Get().Attributes.FoodExpectation.Lookup(other);
            float foodBefore = food.GetTotalValue();
            string[] ids = { "DupeLife_DryFeet", "DupeLife_SteadyEars", "DupeLife_GoodAppetite" };
            foreach (string id in ids) traits.Add(Db.Get().traits.Get(id));
            try
            {
                r.Check(fx.Add("WetFeet", true) == null, "Dry Feet: wet feet refused");
                r.Check(fx.Add("SoakingWet", true) == null, "Dry Feet: soaking wet refused");
                r.Check(fx.Add("PoppedEarDrums", true) == null, "Steady Ears: popped eardrums refused");
                r.Near(foodBefore + 1f, food.GetTotalValue(), 0.001f, "Good Appetite: meals one grade better");
            }
            finally
            {
                foreach (string id in ids) traits.Remove(Db.Get().traits.Get(id));
            }
        }

        private static void Off(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            Traits traits = m.GetComponent<Traits>();
            List<string> ids = traits.GetTraitIds().Where(t => t.StartsWith("DupeLife_")).ToList();
            o.Append("  kept ids: ").Append(string.Join(", ", ids)).Append('\n');
            r.Equal(3, ids.Count, "the three life traits are kept in the trait ids");
            r.Check(!traits.TraitList.Any(t => t.Id.StartsWith("DupeLife_")), "but not applied");
            r.Check(Db.Get().traits.TryGet("DupeLife_DeepDigger") == null, "no life trait in the Db");
            r.Check(Db.Get().effects.TryGet(LifeTraits.ThrivingEffect) == null, "no Thriving effect registered");
            r.Check(!m.GetComponent<Effects>().HasEffect(LifeTraits.ThrivingEffect), "no Thriving effect on the Duplicant");
            r.Check(!m.HasTag(LifeTraits.SoundSleeperTag), "no Sound Sleeper tag");
            r.Check(rec != null && rec.MilestonesReached == 3 && rec.EarnedTraits.Count == 3, "the record keeps its milestones and traits");
        }

        private static void Back(MinionIdentity m, LifeRecord rec, Report r)
        {
            Traits traits = m.GetComponent<Traits>();
            r.Equal(3, traits.TraitList.Count(t => t.Id.StartsWith("DupeLife_")), "the three life traits apply again");
            r.Check(m.HasTag(LifeTraits.SoundSleeperTag), "Sound Sleeper's tag is back");
            r.Check(rec.Thriving && m.GetComponent<Effects>().HasEffect(LifeTraits.ThrivingEffect), "Thriving is back");
        }

        private static void Cleanup(MinionIdentity m, LifeRecord rec, StringBuilder o)
        {
            Traits traits = m.GetComponent<Traits>();
            foreach (LifeTraits.Def d in LifeTraits.All)
            {
                Trait t = Db.Get().traits.TryGet(d.Id);
                if (t != null && traits.HasTrait(t)) traits.Remove(t);
            }
            traits.GetTraitIds().RemoveAll(t => t.StartsWith("DupeLife_"));
            rec.ResetForTest();
            LifeColony.SetChooseForMe(false);
            o.Append("  life traits removed, record reset\n");
        }
    }
}
