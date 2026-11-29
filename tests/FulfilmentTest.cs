// Fulfilment as tracks, run with the toolbox's harness from the repository root (the oniprobe MCP tools, or
// <toolbox>\harness\oniprobe.ps1):
//   test tests\FulfilmentTest.cs  arg "check;assign;spread;repick;feed;decay;perks;thriving;learning;joy;stings;migrate;nomorale"
// then, to check the rewards stop with the option off and come back:
//   arg "prepare;save:Fulfil_On"; KeepOffTest "write:off"; restart; TestLab.Load Fulfil_On; arg "off;nomorale";
//   KeepOffTest "write:on"; restart; TestLab.Load Fulfil_On; arg "back;nomorale;cleanup"
// The steps work on the last non-Bionic Duplicant by name (the one StoredTest stores), paused, through the record's
// real entry points, and leave its record full of test days.
// Steps (';'-separated):
//   check      Thriving, the skill-experience attribute and 30 perks (5 per track) registered, none saved by the game;
//              every Duplicant carries the attribute and follows two different tracks; "I choose" by default
//   assign     track A is the best work track, B the best lifestyle track, never the same; a fresh record picks the
//              same two; days of other events change nothing before the review; at the review a work track less than 4
//              ahead of A is not taken, one 4 ahead replaces A (B stays) and the dropped track's perks stop
//   spread     five colonies of 30 (one per personality, rolled by the game's generator): each track followed by 3 to
//              15 in every colony and by 20 to 40 % over all five
//   repick     a record picked by the first rule is picked again once by the new one, its values kept
//   feed       a good event feeds only its own followed track; an unfollowed track's event moves no value; a bad event
//              takes half off both; a like feeds both by half; the pet peeve counts double; a day moves at most +3
//   decay      ten days that feed neither track: both fall by 10
//   perks      at Comfort 33 a choice of three Comfort cards, the most met first (Sound Sleeper); choosing grants the
//              trait and its tag; kept at 28, lost below 28 (trait and tag gone), not back at 30, back at 33 with no
//              new choice; at 66 a choice without Sound Sleeper; "Choose for me" settles it; at 100 the first card at
//              once; falling to 50 keeps only the 33 perk
//   thriving   the average of the two tracks: on at 50, kept down to 40, lost below 40; the effect follows
//   learning   skill experience: +10 % while Thriving, plain otherwise
//   joy        at 6 morale above expectation: a Thriving Duplicant is sometimes overjoyed, a not Thriving one never
//   stings     Dry Feet, Steady Ears, Thick Skinned, Frost Hardy and Clean Look refuse their effects; attribute perks add
//              their attribute; Good Listener fills the Social need faster; a Comforter takes stress off
//   migrate    an M4 record (meter 57, Deep Digger at 33, Content at 66, Sound Sleeper at 100, their trait ids kept):
//              both followed tracks start at 57, Thriving on, a kept perk of a followed track is remembered, Content is
//              gone, no old trait id is left
//   nomorale   no effect or trait of Dupe Life touches morale, and no morale modifier of any Duplicant comes from it
//   prepare    a record holding perks on two tracks and Thriving, for the off/back steps
//   save:<n>   pause and save
//   off        (Fulfilment off at load) no perk or Thriving in the Db or on the Duplicant, no tag, no Dupe Life trait id;
//              the record keeps its tracks and chosen perks
//   back       (on again) the perks and Thriving are back
//   cleanup    the record reset, the order back to "I choose"
using System;
using System.Collections;
using System.Collections.Generic;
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
                        case "assign": Assign(m, rec, o, r); break;
                        case "spread": Spread(o, r); break;
                        case "repick": Repick(rec, o, r); break;
                        case "feed": Feed(rec, o, r); break;
                        case "decay": Decay(rec, r); break;
                        case "perks": Perks(m, rec, o, r); break;
                        case "thriving": Thriving(rec, r); break;
                        case "learning": Learning(m, rec, r); break;
                        case "joy": Joy(m, rec, o, r); break;
                        case "stings": Stings(o, r); break;
                        case "migrate": Migrate(m, rec, o, r); break;
                        case "nomorale": NoMorale(o, r); break;
                        case "prepare": Prepare(rec, o, r); break;
                        case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                        case "off": Off(m, rec, r); break;
                        case "back": Back(m, rec, r); break;
                        case "cleanup": Cleanup(rec, o); break;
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

        private static readonly LifeTrack[] AllTracks =
            { LifeTrack.Craft, LifeTrack.Comfort, LifeTrack.Company, LifeTrack.Discovery, LifeTrack.Care, LifeTrack.Expression };

        /// <summary>Attributes through which morale moves: the mod touches none of them.</summary>
        private static readonly string[] MoraleAttributes = { "QualityOfLife", "QualityOfLifeExpectation", "FoodExpectation", "DecorExpectation" };

        private static void Check(StringBuilder o, Report r)
        {
            r.Check(Db.Get().effects.TryGet(LifePerks.ThrivingEffect) != null, "Thriving effect registered");
            r.Check(Db.Get().Attributes.TryGet(LifePerks.SkillExperienceId) != null, "skill-experience attribute registered");
            r.Equal(30, LifePerks.All.Length, "30 perks in the catalogue");
            foreach (LifeTrack t in AllTracks)
            {
                r.Equal(5, LifePerks.All.Count(p => p.Track == t), "5 perks for " + t);
            }
            r.Check(LifePerks.All.All(p => Db.Get().traits.TryGet(p.Id) != null), "every perk registered");
            r.Check(LifePerks.All.All(p => !Db.Get().traits.Get(p.Id).ShouldSave), "no perk is saved by the game");
            r.Equal(LifePerks.All.Length, LifePerks.All.Select(p => p.Id).Distinct().Count(), "perk ids are unique");
            foreach (LifePerks.Perk p in LifePerks.All)
            {
                o.Append("  ").Append(p.Track).Append(" ").Append(p.Name()).Append(": ").Append(p.Effect()).Append('\n');
            }
            List<MinionIdentity> dupes = Kit.Dupes();
            r.Check(dupes.All(d => LifePerks.SkillExperience.Lookup(d) != null), "every Duplicant carries the attribute");
            foreach (MinionIdentity d in dupes)
            {
                LifeRecord rec = LifeRecord.Of(d);
                o.Append("  ").Append(d.GetProperName()).Append(": ").Append(rec.TrackA).Append(" + ").Append(rec.TrackB).Append('\n');
            }
            r.Check(dupes.All(d => LifeRecord.Of(d).TrackA != LifeTrack.None && LifeRecord.Of(d).TrackB != LifeTrack.None
                && LifeRecord.Of(d).TrackA != LifeRecord.Of(d).TrackB), "every Duplicant follows two different tracks");
            r.Check(LifeColony.Instance != null, "the colony has its standing order");
            r.Check(!LifeColony.ChooseForMe, "\"I choose\" by default");
        }

        /// <summary>One closed day of these events. A break together keeps "no recreation" away and the Social need is reset, so only these events count.</summary>
        private static void Day(LifeRecord rec, params LifeEvent[] events)
        {
            rec.SetSocialForTest(LifeRecord.SocialStart, 0);
            rec.Add(LifeEvent.BreakTogether);
            foreach (LifeEvent e in events) rec.Add(e);
            rec.SetSocialForTest(LifeRecord.SocialStart, 0);
            rec.CloseDay();
        }

        private static string Scores(LifeRecord rec) => string.Join(", ", AllTracks.Select(t => t + " " + K(rec.Score(t))).ToArray());

        private static void Assign(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeTrack a = rec.TrackA, b = rec.TrackB;
            TrackProfile p = rec.Profile();
            o.Append("  work: ").Append(string.Join(", ", TrackPicker.WorkTracks.Select(t => t + " " + K(TrackPicker.WorkScore(p, t))).ToArray()))
                .Append("; lifestyle: ").Append(string.Join(", ", TrackPicker.LifestyleTracks.Select(t => t + " " + K(TrackPicker.LifestyleScore(p, t))).ToArray()))
                .Append(" -> ").Append(a).Append(" + ").Append(b).Append('\n');
            o.Append("  traits: ").Append(string.Join(", ", p.Traits.ToArray())).Append('\n');
            r.Check(TrackPicker.WorkTracks.Contains(a) && a == TrackPicker.BestWork(p, LifeTrack.None), "track A is the best work track");
            r.Check(TrackPicker.LifestyleTracks.Contains(b) && b == TrackPicker.BestLifestyle(p, a), "track B is the best lifestyle track");
            r.Check(a != b, "never the same track twice");
            rec.ResetForTest();
            r.Check(rec.TrackA == a && rec.TrackB == b, "a fresh record picks the same two (no randomness)");

            // Days fed only by an outside track change nothing before the review.
            LifeTrack outside = TrackPicker.WorkTracks.Where(t => t != a && t != b).OrderBy(t => TrackPicker.LifestyleTracks.Contains(t) ? 1 : 0).First();
            LifeEvent outsideEvent = Enumerable.Range(0, LifeEvents.Count).Select(k => (LifeEvent)k).First(e => LifeEvents.TrackOf(e) == outside);
            for (int i = 0; i < 10; i++) Day(rec, outsideEvent);
            r.Check(rec.TrackA == a && rec.TrackB == b, "ten days of " + outsideEvent + " (" + outside + ") change nothing before the review");
            r.Check(rec.NextReview > GameClock.Instance.GetCycle(), "the review is still to come");

            // The review: a work track less than 4 ahead of track A is not taken; 4 ahead replaces it.
            rec.SetTrackForTest(a, 40f);
            rec.SetActivityForTest(outside, 0f);
            p = rec.Profile();
            float need = TrackPicker.WorkScore(p, a) + LifeRecord.ReplaceMargin - TrackPicker.WorkScore(p, outside);
            rec.SetActivityForTest(outside, Mathf.Max(0f, need - 0.5f) / LifeRecord.ActivityWeight);
            rec.ReviewForTest();
            r.Check(rec.Follows(a) && !rec.Follows(outside), "a work track 3.5 ahead is not taken", "need " + K(need));
            rec.SetActivityForTest(outside, (need + 0.5f) / LifeRecord.ActivityWeight);
            rec.ReviewForTest();
            o.Append("  after review: ").Append(rec.TrackA).Append(" + ").Append(rec.TrackB).Append('\n');
            r.Check(rec.TrackA == outside && rec.TrackB == b, "one 4.5 ahead replaces track A; the lifestyle track stays");
            r.Check(!rec.HoldsPerk(a, 0), "the dropped track holds no perk");
            r.Near(40f, rec.TrackValue(a), 0.001f, "the dropped track keeps its value");
            rec.ResetForTest();
        }

        /// <summary>
        /// Colonies of 30 Duplicants, one per personality (as the game prints them, each with its own joy and stress
        /// reaction), interests and traits rolled by the game's own generator; five rolls: in each every track is followed by
        /// 3 to 15 of 30 (sampling noise), and over all five each by 20 % to 40 % of the Duplicants.
        /// </summary>
        private static void Spread(StringBuilder o, Report r)
        {
            const int n = 30, rounds = 5;
            List<Personality> people = Db.Get().Personalities.GetAll(true, false).OrderBy(x => x.Id).Take(n).ToList();
            if (!r.Require(people.Count == n, "30 personalities", people.Count.ToString())) return;
            Dictionary<LifeTrack, int> pooled = AllTracks.ToDictionary(t => t, t => 0);
            for (int round = 0; round < rounds; round++)
            {
                Dictionary<LifeTrack, int> count = AllTracks.ToDictionary(t => t, t => 0);
                int same = 0;
                for (int i = 0; i < n; i++)
                {
                    MinionStartingStats stats = new MinionStartingStats(people[i]);
                    TrackProfile p = new TrackProfile { Id = 1000 + round * n + i };
                    foreach (KeyValuePair<Database.SkillGroup, float> apt in stats.skillAptitudes) if (apt.Value > 0f) p.AddInterest(apt.Key.Id);
                    foreach (Trait t in stats.Traits) p.AddTrait(t.Id);
                    if (stats.joyTrait != null) p.AddTrait(stats.joyTrait.Id);
                    if (stats.stressTrait != null) p.AddTrait(stats.stressTrait.Id);
                    TrackPicker.Pick(p, out LifeTrack work, out LifeTrack life);
                    if (work == life) same++;
                    count[work]++;
                    count[life]++;
                    if (round == 0 && i < 6)
                    {
                        o.Append("  ").Append(stats.Name).Append(" [").Append(string.Join(",", stats.skillAptitudes.Keys.Select(g => g.Id).ToArray())).Append("] [")
                            .Append(string.Join(",", p.Traits.ToArray())).Append("] -> ").Append(work).Append(" + ").Append(life).Append('\n');
                    }
                }
                o.Append("  colony ").Append(round + 1).Append(": ").Append(string.Join(", ", AllTracks.Select(t => t + " " + count[t]).ToArray())).Append('\n');
                r.Equal(0, same, "colony " + (round + 1) + ": never the same track twice");
                r.Check(AllTracks.All(t => count[t] >= 3 && count[t] <= n / 2), "colony " + (round + 1) + ": every track followed by 3 to 15 of 30",
                    string.Join(", ", AllTracks.Select(t => t + " " + count[t]).ToArray()));
                foreach (LifeTrack t in AllTracks) pooled[t] += count[t];
            }
            o.Append("  all ").Append(rounds * n).Append(": ").Append(string.Join(", ", AllTracks.Select(t => t + " " + pooled[t]).ToArray())).Append('\n');
            r.Check(AllTracks.All(t => pooled[t] >= rounds * n / 5 && pooled[t] <= rounds * n * 2 / 5), "all five: every track followed by 20 % to 40 % of Duplicants",
                string.Join(", ", AllTracks.Select(t => t + " " + pooled[t]).ToArray()));
        }

        /// <summary>A record picked by the first rule (Company + Comfort) is picked again once by the new one; values stay.</summary>
        private static void Repick(LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeTrack a = rec.TrackA, b = rec.TrackB;
            rec.SetTrackForTest(LifeTrack.Company, 45f);
            rec.SetTrackForTest(LifeTrack.Comfort, 20f);
            rec.RepickForTest(LifeTrack.Company, LifeTrack.Comfort);
            o.Append("  Company + Comfort -> ").Append(rec.TrackA).Append(" + ").Append(rec.TrackB).Append('\n');
            r.Check(rec.TrackA == a && rec.TrackB == b, "picked again by the new rule");
            r.Near(45f, rec.TrackValue(LifeTrack.Company), 0.001f, "values stay");
            LifeTrack before = rec.TrackA;
            rec.SetActivityForTest(LifeTrack.Craft, 3f);
            r.Check(rec.TrackA == before, "only once: nothing moves until the review");
            rec.ResetForTest();
        }

        private static void Feed(LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            rec.FollowForTest(LifeTrack.Craft, LifeTrack.Comfort);
            rec.SetTrackForTest(LifeTrack.Craft, 20f);
            rec.SetTrackForTest(LifeTrack.Comfort, 20f);
            rec.SetTrackForTest(LifeTrack.Care, 20f);

            Day(rec, LifeEvent.LevelUp, LifeEvent.SleptWell, LifeEvent.Harvested);
            r.Near(20.5f, rec.TrackValue(LifeTrack.Craft), 0.001f, "a level-up feeds Craft by 0.5");
            r.Near(21f, rec.TrackValue(LifeTrack.Comfort), 0.001f, "slept well feeds Comfort by 1");
            r.Near(20f, rec.TrackValue(LifeTrack.Care), 0.001f, "a harvest moves Care, not followed, not at all");
            r.Check(rec.TrackActivity(LifeTrack.Care) > 0f, "but counts as Care activity");

            Day(rec, LifeEvent.LevelUp, LifeEvent.SleptWell, LifeEvent.AtePoorMeal);
            r.Near(20.5f, rec.TrackValue(LifeTrack.Craft), 0.001f, "a poor meal (-1) takes 0.5 off Craft (+0.5 - 0.5)");
            r.Near(21.5f, rec.TrackValue(LifeTrack.Comfort), 0.001f, "and 0.5 off Comfort (+1 - 0.5)");

            Day(rec, LifeEvent.AteFavouriteMeal);
            r.Near(21f, rec.TrackValue(LifeTrack.Craft), 0.001f, "a like feeds Craft by half its value");
            r.Near(22f, rec.TrackValue(LifeTrack.Comfort), 0.001f, "and Comfort by half (no decay: it fed both)");

            // Wet feet on three days makes it the pet peeve; then it takes double.
            for (int i = 0; i < 3; i++) Day(rec, LifeEvent.WetFeet, LifeEvent.LevelUp, LifeEvent.SleptWell, LifeEvent.Showered);
            r.Check(rec.PetPeeve == LifeEvent.WetFeet, "wet feet is the pet peeve", rec.PetPeeve?.ToString() ?? "none");
            float craft = rec.TrackValue(LifeTrack.Craft);
            Day(rec, LifeEvent.WetFeet, LifeEvent.LevelUp);
            r.Near(craft, rec.TrackValue(LifeTrack.Craft), 0.001f, "the pet peeve counts double (-0.5 x 2, half on each track: +0.5 - 0.5)");

            float comfort = rec.TrackValue(LifeTrack.Comfort);
            Day(rec, LifeEvent.SleptWell, LifeEvent.SleptInPrivateBedroom, LifeEvent.AteGoodMeal, LifeEvent.AteInGreatHall, LifeEvent.HadFun);
            r.Near(comfort + 3f, rec.TrackValue(LifeTrack.Comfort), 0.001f, "a 5-point Comfort day adds 3 (the cap)");
            o.Append("  Craft ").Append(K(rec.TrackValue(LifeTrack.Craft))).Append(", Comfort ").Append(K(rec.TrackValue(LifeTrack.Comfort))).Append('\n');

            rec.Add(LifeEvent.LevelUp);
            rec.Add(LifeEvent.WokenByLight);
            r.Near(0f, rec.TodayGain(LifeTrack.Craft), 0.001f, "today so far: Craft +0.5 - 0.5");
            r.Near(-1.5f, rec.TodayGain(LifeTrack.Comfort), 0.001f, "Comfort: -0.5 and -1 for nothing fed");
            r.Near(0f, rec.TodayGain(LifeTrack.Care), 0.001f, "a track not followed: 0");
            rec.ResetForTest();
        }

        private static void Decay(LifeRecord rec, Report r)
        {
            rec.ResetForTest();
            rec.FollowForTest(LifeTrack.Craft, LifeTrack.Comfort);
            rec.SetTrackForTest(LifeTrack.Craft, 50f);
            rec.SetTrackForTest(LifeTrack.Comfort, 50f);
            for (int i = 0; i < 10; i++) Day(rec, LifeEvent.GoodChat);
            r.Near(40f, rec.TrackValue(LifeTrack.Craft), 0.001f, "Craft unfed for 10 days: 50 to 40");
            r.Near(40f, rec.TrackValue(LifeTrack.Comfort), 0.001f, "Comfort unfed for 10 days: 50 to 40");
            rec.SetTrackForTest(LifeTrack.Craft, 0.5f);
            Day(rec);
            r.Near(0f, rec.TrackValue(LifeTrack.Craft), 0.001f, "never below 0");
            rec.ResetForTest();
        }

        private static void Perks(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeColony.SetChooseForMe(false);
            rec.FollowForTest(LifeTrack.Comfort, LifeTrack.Craft);
            // Woken by light on 4 days, by cold on 2, wet feet on 1.
            for (int i = 0; i < 4; i++)
            {
                rec.Add(LifeEvent.WokenByLight);
                if (i < 2) rec.Add(LifeEvent.WokenByCold);
                if (i < 1) rec.Add(LifeEvent.WetFeet);
                Day(rec);
            }
            rec.SetTrackForTest(LifeTrack.Craft, 0f);
            rec.SetTrackForTest(LifeTrack.Comfort, 0f);
            r.Equal(0, rec.PendingCount, "nothing pending below 33");
            rec.SetTrackForTest(LifeTrack.Comfort, 33f);
            List<LifeCard> cards = rec.PendingCards;
            o.Append("  Comfort 33 cards: ").Append(string.Join(", ", cards.Select(c => c.TraitId + " (" + c.Kind + " " + c.Subject + " x" + c.Times + ")"))).Append('\n');
            r.Equal(1, rec.PendingCount, "a choice waits at 33");
            r.Equal(LifeTrack.Comfort, rec.PendingTrack, "for Comfort");
            r.Equal(3, cards.Count, "three cards");
            r.Check(cards.All(c => LifePerks.Find(c.TraitId).Track == LifeTrack.Comfort), "all Comfort perks");
            r.Equal("DupeLife_SoundSleeper,DupeLife_WarmSleeper,DupeLife_DryFeet", string.Join(",", cards.Select(c => c.TraitId)), "the most met first");
            Traits traits = m.GetComponent<Traits>();
            r.Check(!traits.HasTrait("DupeLife_SoundSleeper"), "no perk before the choice");
            r.Check(rec.Choose(0), "choose the first card");
            r.Check(traits.HasTrait("DupeLife_SoundSleeper") && m.HasTag(LifePerks.SoundSleeperTag), "Sound Sleeper granted, with its tag");
            r.Check(rec.HoldsPerk(LifeTrack.Comfort, 0), "held");
            r.Equal(0, rec.PendingCount, "nothing pending after the choice");
            r.Check(!traits.GetTraitIds().Contains("DupeLife_SoundSleeper"), "not in the game's saved trait ids (the record holds it)");

            rec.SetTrackForTest(LifeTrack.Comfort, 28f);
            r.Check(traits.HasTrait("DupeLife_SoundSleeper"), "kept at 28 (5 below 33)");
            rec.SetTrackForTest(LifeTrack.Comfort, 27.9f);
            r.Check(!traits.HasTrait("DupeLife_SoundSleeper") && !m.HasTag(LifePerks.SoundSleeperTag), "lost below 28: trait and tag gone");
            r.Equal("DupeLife_SoundSleeper", rec.ChosenPerk(LifeTrack.Comfort, 0), "the card chosen is remembered");
            rec.SetTrackForTest(LifeTrack.Comfort, 30f);
            r.Check(!traits.HasTrait("DupeLife_SoundSleeper"), "not back at 30");
            rec.SetTrackForTest(LifeTrack.Comfort, 33f);
            r.Check(traits.HasTrait("DupeLife_SoundSleeper") && m.HasTag(LifePerks.SoundSleeperTag), "back at 33");
            r.Equal(0, rec.PendingCount, "with no new choice");

            rec.SetTrackForTest(LifeTrack.Comfort, 66f);
            cards = rec.PendingCards;
            o.Append("  Comfort 66 cards: ").Append(string.Join(", ", cards.Select(c => c.TraitId))).Append('\n');
            r.Check(cards.Count == 3 && cards.All(c => c.TraitId != "DupeLife_SoundSleeper"), "at 66 a new choice without Sound Sleeper");
            string first66 = cards.Count > 0 ? cards[0].TraitId : null;
            LifeColony.SetChooseForMe(true);
            r.Equal(0, rec.PendingCount, "\"Choose for me\" settles the waiting choice");
            r.Equal(first66, rec.ChosenPerk(LifeTrack.Comfort, 1), "with its first card");
            rec.SetTrackForTest(LifeTrack.Comfort, 100f);
            r.Equal(0, rec.PendingCount, "at 100 with \"Choose for me\": nothing waits");
            r.Check(rec.HoldsPerk(LifeTrack.Comfort, 0) && rec.HoldsPerk(LifeTrack.Comfort, 1) && rec.HoldsPerk(LifeTrack.Comfort, 2), "three Comfort perks held");
            r.Equal(3, LifePerks.All.Count(p => p.Track == LifeTrack.Comfort && traits.HasTrait(p.Id)), "three Comfort perk traits");
            o.Append("  held: ").Append(string.Join(", ", traits.TraitList.Where(t => t.Id.StartsWith("DupeLife_")).Select(t => t.Id))).Append('\n');
            rec.SetTrackForTest(LifeTrack.Comfort, 50f);
            r.Check(rec.HoldsPerk(LifeTrack.Comfort, 0) && !rec.HoldsPerk(LifeTrack.Comfort, 1) && !rec.HoldsPerk(LifeTrack.Comfort, 2), "at 50 only the 33 perk is held");
            r.Equal(1, LifePerks.All.Count(p => p.Track == LifeTrack.Comfort && traits.HasTrait(p.Id)), "one Comfort perk trait");
            rec.SetTrackForTest(LifeTrack.Comfort, 66f);
            r.Check(rec.HoldsPerk(LifeTrack.Comfort, 1) && rec.ChosenPerk(LifeTrack.Comfort, 1) == first66, "back at 66, the same perk");
            LifeColony.SetChooseForMe(false);
            rec.ResetForTest();
            r.Check(!traits.TraitList.Any(t => t.Id.StartsWith("DupeLife_")), "reset: no perk left");
        }

        private static void Thriving(LifeRecord rec, Report r)
        {
            rec.ResetForTest();
            rec.FollowForTest(LifeTrack.Craft, LifeTrack.Comfort);
            Effects fx = rec.GetComponent<Effects>();
            rec.SetTrackForTest(LifeTrack.Craft, 59.8f);
            rec.SetTrackForTest(LifeTrack.Comfort, 40f);
            r.Check(!rec.Thriving && !fx.HasEffect(LifePerks.ThrivingEffect), "not Thriving at (59.8 + 40) / 2");
            rec.SetTrackForTest(LifeTrack.Craft, 60f);
            r.Near(50f, rec.Fulfilment, 0.001f, "Fulfilment is the average");
            r.Check(rec.Thriving && fx.HasEffect(LifePerks.ThrivingEffect), "Thriving at (60 + 40) / 2 = 50, with its effect");
            rec.SetTrackForTest(LifeTrack.Craft, 40f);
            r.Check(rec.Thriving, "still Thriving at 40");
            rec.SetTrackForTest(LifeTrack.Comfort, 39.8f);
            r.Check(!rec.Thriving && !fx.HasEffect(LifePerks.ThrivingEffect), "lost below 40, effect gone");
            rec.SetTrackForTest(LifeTrack.Craft, 50f);
            r.Check(!rec.Thriving, "not back at 44.9 (on again only at 50)");
            rec.ResetForTest();
        }

        private static void SetBoth(LifeRecord rec, float v)
        {
            rec.SetTrackForTest(rec.TrackA, v);
            rec.SetTrackForTest(rec.TrackB, v);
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
            SetBoth(rec, 10f);
            r.Near(0f, LifePerks.SkillExperience.Lookup(m).GetTotalValue(), 0.001f, "no bonus when not Thriving");
            r.Near(100f, Gain(resume, 100f), 0.01f, "plain experience when not Thriving");
            SetBoth(rec, 60f);
            r.Near(10f, LifePerks.SkillExperience.Lookup(m).GetTotalValue(), 0.001f, "Thriving: +10 % skill experience (the attribute)");
            r.Near(110f, Gain(resume, 100f), 0.01f, "Thriving: 10 % more experience");
            float before = resume.TotalExperienceGained;
            resume.AddExperienceWithAptitude(Db.Get().SkillGroups.Mining.Id, 10f, SKILLS.ALL_DAY_EXPERIENCE);
            float work = resume.TotalExperienceGained - before;
            float plain = 10f * resume.GetAptitudeExperienceMultiplier(Db.Get().SkillGroups.Mining.Id, SKILLS.ALL_DAY_EXPERIENCE) * SKILLS.ACTIVE_EXPERIENCE_PORTION;
            r.Near(plain * 1.1f, work, 0.001f, "work experience too");
            SetBoth(rec, 30f);
            r.Near(100f, Gain(resume, 100f), 0.01f, "plain again once Thriving is lost");
            resume.totalExperienceGained = start;
            rec.ResetForTest();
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
                rec.ResetForTest();
                SetBoth(rec, 10f);
                int plain = Rolls(joy, n);
                SetBoth(rec, 60f);
                int thriving = Rolls(joy, n);
                float expected = n * LifePerks.JoyChance(6f) / 100f;
                o.Append("  overjoyed in ").Append(n).Append(" rolls: not Thriving ").Append(plain).Append(", Thriving ").Append(thriving)
                    .Append(" (expected about ").Append(K(expected)).Append(")\n");
                r.Equal(0, plain, "not Thriving: never overjoyed below +8");
                r.Check(thriving > expected * 0.5f && thriving < expected * 1.5f, "Thriving: overjoyed from +4, on the game's curve", thriving.ToString());
                SetBoth(rec, 30f);
                r.Equal(0, Rolls(joy, n), "Thriving lost: back to the vanilla threshold");
            }
            finally
            {
                qol.Remove(lift);
                rec.ResetForTest();
            }
        }

        private static void Stings(StringBuilder o, Report r)
        {
            MinionIdentity other = Kit.Dupes().Where(d => !d.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(d => d.GetProperName()).First();
            Traits traits = other.GetComponent<Traits>();
            Effects fx = other.GetComponent<Effects>();
            string[] effects = { "WetFeet", "SoakingWet", "PoppedEarDrums", "SmelledStinky", "ColdAir", "SoiledSuit" };
            foreach (string id in effects) if (fx.HasEffect(id)) fx.Remove(id);
            r.Check(fx.Add("WetFeet", true) != null, "wet feet without the perk");
            fx.Remove("WetFeet");
            AttributeInstance dig = Db.Get().Attributes.Digging.Lookup(other);
            float digBefore = dig.GetTotalValue();
            AttributeInstance air = Db.Get().Attributes.AirConsumptionRate.Lookup(other);
            float airBefore = air.GetTotalValue();
            string[] ids = { "DupeLife_DryFeet", "DupeLife_SteadyEars", "DupeLife_ThickSkinned", "DupeLife_FrostHardy", "DupeLife_CleanLook", "DupeLife_DeepDigger", "DupeLife_SteadyLungs" };
            foreach (string id in ids) traits.Add(Db.Get().traits.Get(id));
            try
            {
                foreach (string id in effects)
                {
                    r.Check(fx.Add(id, true) == null, id + " refused");
                }
                r.Near(digBefore + 2f, dig.GetTotalValue(), 0.001f, "Deep Digger: +2 Excavation");
                r.Near(airBefore - 0.01f, air.GetTotalValue(), 0.0001f, "Steady Lungs: 10 % less oxygen (0.01 of 0.1 kg/s)");
            }
            finally
            {
                foreach (string id in ids) traits.Remove(Db.Get().traits.Get(id));
                foreach (string id in effects) if (fx.HasEffect(id)) fx.Remove(id);
            }

            // Tag perks: Good Listener fills the Social need faster; a Comforter takes stress off.
            LifeRecord rec = LifeRecord.Of(other);
            MinionIdentity friend = Kit.Dupes().First(d => d != other);
            rec.SetSocialForTest(10f, 0);
            rec.Add(LifeEvent.GoodChat, friend.gameObject);
            float plainFill = rec.Social - 10f;
            rec.CloseDay();
            other.AddTag(LifePerks.GoodListenerTag);
            rec.SetSocialForTest(10f, 0);
            rec.Add(LifeEvent.GoodChat, friend.gameObject);
            r.Near(plainFill * 1.25f, rec.Social - 10f, 0.001f, "Good Listener: Social fills 25 % faster");
            other.RemoveTag(LifePerks.GoodListenerTag);
            rec.CloseDay();
            rec.SetSocialForTest(LifeRecord.SocialStart, 0);

            AmountInstance stress = Db.Get().Amounts.Stress.Lookup(other);
            float stressBefore = stress.value;
            stress.SetValue(50f);
            LifeHooks.Comfort(other.gameObject, friend.gameObject);
            r.Near(50f, stress.value, 0.001f, "concern without the perk takes no stress");
            friend.AddTag(LifePerks.ComforterTag);
            LifeHooks.Comfort(other.gameObject, friend.gameObject);
            friend.RemoveTag(LifePerks.ComforterTag);
            r.Near(45f, stress.value, 0.001f, "a Comforter's concern takes 5 % stress off");
            r.Check(LifeRecord.Of(friend).Met(LifeEvent.ComfortedSomeone), "comforting someone is a Company event");
            r.Check(LifeEvents.TrackOf(LifeEvent.ComfortedSomeone) == LifeTrack.Company, "which feeds Company");
            stress.SetValue(stressBefore);
        }

        private static void Migrate(MinionIdentity m, LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeColony.SetChooseForMe(false);
            Traits traits = m.GetComponent<Traits>();
            string[] old = { "DupeLife_DeepDigger", "DupeLife_Content", "DupeLife_SoundSleeper" };
            foreach (string id in old) traits.GetTraitIds().Add(id);
            rec.MoveFromMeterForTest(57f, old, new[] { 33, 66, 100 });
            LifeTrack a = rec.TrackA, b = rec.TrackB;
            o.Append("  followed: ").Append(a).Append(" ").Append(K(rec.TrackValue(a))).Append(", ").Append(b).Append(" ").Append(K(rec.TrackValue(b)))
                .Append("; perks remembered: ").Append(string.Join(", ", AllTracks.SelectMany(t => Enumerable.Range(0, 3).Select(i => rec.ChosenPerk(t, i))).Where(x => x != null).ToArray()))
                .Append("; pending ").Append(rec.PendingCount).Append('\n');
            r.Check(a != LifeTrack.None && b != LifeTrack.None && a != b, "two tracks assigned");
            r.Near(57f, rec.TrackValue(a), 0.001f, "the first starts at the old meter");
            r.Near(57f, rec.TrackValue(b), 0.001f, "the second too");
            r.Check(rec.Thriving, "Thriving (57)");
            r.Check(rec.Follows(LifeTrack.Craft) ? rec.ChosenPerk(LifeTrack.Craft, 0) == "DupeLife_DeepDigger" && rec.HoldsPerk(LifeTrack.Craft, 0)
                : rec.ChosenPerk(LifeTrack.Craft, 0) == null, "Deep Digger kept at Craft 33 when Craft is followed, else dropped");
            r.Check(rec.Follows(LifeTrack.Comfort) ? rec.ChosenPerk(LifeTrack.Comfort, 2) == "DupeLife_SoundSleeper" && !rec.HoldsPerk(LifeTrack.Comfort, 2)
                : rec.ChosenPerk(LifeTrack.Comfort, 2) == null, "Sound Sleeper remembered at Comfort 100 (not held at 57) when Comfort is followed");
            r.Check(!traits.GetTraitIds().Any(id => id.StartsWith("DupeLife_")), "no old trait id is left");
            r.Check(!traits.HasTrait("DupeLife_Content") && Db.Get().traits.TryGet("DupeLife_Content") == null, "Content (morale) is gone");
            int expectedPending = (rec.ChosenPerk(a, 0) == null ? 1 : 0) + (rec.ChosenPerk(b, 0) == null ? 1 : 0);
            r.Equal(expectedPending, rec.PendingCount, "a choice waits at 33 on each track without a remembered perk");
            rec.ResetForTest();
        }

        private static readonly string[] OldEffectNames =
        {
            "Good company", "With my partner", "Friction", "Slept beside my partner", "Missing my partner", "Grieving", "Bereaved", "Print day",
            "Well socialised", "Lonely", "Content", "Good Appetite",
        };

        private static void NoMorale(StringBuilder o, Report r)
        {
            bool fulfilment = DupeLife.Core.Options.Instance.Fulfilment;
            HashSet<string> ours = new HashSet<string>(OldEffectNames) { DupeLife.Text.EffectThrivingName };
            foreach (LifePerks.Perk p in LifePerks.All) ours.Add(p.Name());
            foreach (Effect e in Db.Get().effects.resources.Where(e => e.Id.StartsWith("DupeLife_")))
            {
                r.Check(e.SelfModifiers.All(x => !MoraleAttributes.Contains(x.AttributeId)), "effect " + e.Id + " leaves morale alone");
            }
            r.Equal(fulfilment ? 1 : 0, Db.Get().effects.resources.Count(e => e.Id.StartsWith("DupeLife_")), "Thriving is the only Dupe Life effect");
            foreach (Trait t in Db.Get().traits.resources.Where(t => t.Id.StartsWith("DupeLife_")))
            {
                r.Check(t.SelfModifiers.All(x => !MoraleAttributes.Contains(x.AttributeId)), "perk " + t.Id + " leaves morale alone");
            }
            int modifiers = 0;
            foreach (MinionIdentity d in Kit.Dupes())
            {
                AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(d);
                for (int i = 0; i < morale.Modifiers.Count; i++)
                {
                    modifiers++;
                    string desc = morale.Modifiers[i].GetDescription();
                    r.Check(!ours.Contains(desc), d.GetProperName() + ": morale modifier '" + desc + "' is not Dupe Life's");
                }
                Effects fx = d.GetComponent<Effects>();
                r.Check(!fx.HasEffect("DupeLife_WellSocialised") && !fx.HasEffect("DupeLife_Lonely") && !fx.HasEffect("DupeLife_Company")
                    && !fx.HasEffect("DupeLife_SleptBeside") && !fx.HasEffect("DupeLife_PrintDay"), d.GetProperName() + ": no Dupe Life morale effect");
            }
            o.Append("  ").Append(modifiers).Append(" morale modifiers checked\n");
        }

        private static void Prepare(LifeRecord rec, StringBuilder o, Report r)
        {
            rec.ResetForTest();
            LifeColony.SetChooseForMe(true);
            rec.FollowForTest(LifeTrack.Comfort, LifeTrack.Craft);
            rec.SetTrackForTest(LifeTrack.Comfort, 70f);
            rec.SetTrackForTest(LifeTrack.Craft, 40f);
            LifeColony.SetChooseForMe(false);
            Traits traits = rec.GetComponent<Traits>();
            List<string> held = traits.TraitList.Where(t => t.Id.StartsWith("DupeLife_")).Select(t => t.Id).ToList();
            o.Append("  held: ").Append(string.Join(", ", held.ToArray())).Append('\n');
            r.Equal(3, held.Count, "three perks held (Comfort 33 and 66, Craft 33)");
            r.Check(rec.Thriving, "Thriving (55)");
        }

        private static void Off(MinionIdentity m, LifeRecord rec, Report r)
        {
            Traits traits = m.GetComponent<Traits>();
            r.Check(!traits.TraitList.Any(t => t.Id.StartsWith("DupeLife_")), "no perk applied");
            r.Check(!traits.GetTraitIds().Any(t => t.StartsWith("DupeLife_")), "no Dupe Life trait id on the Duplicant");
            r.Check(Db.Get().traits.TryGet("DupeLife_DeepDigger") == null, "no perk in the Db");
            r.Check(Db.Get().effects.TryGet(LifePerks.ThrivingEffect) == null, "no Thriving effect registered");
            r.Check(!m.GetComponent<Effects>().HasEffect(LifePerks.ThrivingEffect), "no Thriving effect on the Duplicant");
            r.Check(!m.HasTag(LifePerks.SoundSleeperTag), "no perk tag");
            int chosen = AllTracks.Sum(t => Enumerable.Range(0, 3).Count(i => rec.ChosenPerk(t, i) != null));
            r.Check(rec != null && chosen == 3 && rec.TrackValue(LifeTrack.Comfort) > 66f, "the record keeps its tracks and chosen perks", "chosen " + chosen);
        }

        private static void Back(MinionIdentity m, LifeRecord rec, Report r)
        {
            Traits traits = m.GetComponent<Traits>();
            r.Equal(3, traits.TraitList.Count(t => t.Id.StartsWith("DupeLife_")), "the three perks apply again");
            r.Check(rec.Thriving && m.GetComponent<Effects>().HasEffect(LifePerks.ThrivingEffect), "Thriving is back");
        }

        private static void Cleanup(LifeRecord rec, StringBuilder o)
        {
            rec.ResetForTest();
            LifeColony.SetChooseForMe(false);
            o.Append("  record reset\n");
        }
    }
}
