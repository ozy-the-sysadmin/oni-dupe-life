// A Duplicant's days and the Social need (milestones M2, M3), run with the toolbox's harness from the repository root
// (the oniprobe MCP tools, or <toolbox>\harness\oniprobe.ps1):
//   test tests\LifeTest.cs  arg "check;scorer;likes;social;natural:60;newday"
// In the full suite (tests/README.md), within the harness's 120 s per call: "check;scorer;likes;social",
// "natural:begin;natural:more:50", "natural:more:50;natural:end", "newday;cleanup".
// The scorer steps work on the first Duplicant (by name), paused, through the record's real entry points (effects
// added, game events triggered on the Duplicant) and end each day with CloseDay, the NewDay roll's own call. They
// leave that Duplicant's record full of test days.
// Steps (';'-separated):
//   check      every part on by default; every Duplicant has a record, listed as live; the Social need adds no effect
//   scorer     today's list from real events (an effect added, a woken sleeper, a chat line), each kind once a day
//              (a second wake, a second chat line add nothing), the pair partner noted, the score summed; the day
//              closes into the history; a very good day is clamped to +3; the bad event met on three days becomes the
//              pet peeve and counts double; the history keeps 20 days
//   likes      a meal eaten three times becomes the favourite meal, and eating it again is an event; same for a pastime;
//              a food or pastime never met before is "tried something new" (Discovery); the Jukebot is "danced"
//   social     a day ending at 70 or more is a Well socialised day (Company); three day ends low make the Duplicant
//              lonely (not two) and the next day end a Lonely day; chats, greetings and a shared meal fill the need back
//              over 30 and the loneliness goes; no morale effect at any point
//   natural:<s> run <s> game seconds and print what each Duplicant's day holds (the real hooks at work)
//   natural:begin  note each Duplicant's day for a natural run over several calls (chats and the like come at random:
//              a minute of a small colony may hold none);  natural:more:<s>  run until a Duplicant's day gained an event
//              since begin, at most <s> game seconds;  natural:end  one did: what each day holds, as natural:<s>
//   newday     every record's day begun (a record that met nothing since the load has none yet), the clock jumped to
//              10 s before the cycle ends, run into the next cycle: every record closed its day (one more history
//              entry, today's list restarted)
//   cleanup    Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DupeLife.Life;
using DupeLife.Social;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class LifeTest
    {
        private const int StartedTalking = -594200555;
        private const int SleepDisturbedByLight = -1063113160;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Life " + arg, o);
            SaveLife("LifeTest", o, arg);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                try
                {
                    switch (p[0])
                    {
                        case "keep": break;
                        case "cleanup": RestoreLife("LifeTest", o); break;
                        case "check": Check(o, r); break;
                        case "scorer": Scorer(o, r); break;
                        case "likes": Likes(r); break;
                        case "social": Social(o, r); break;
                        case "natural":
                            if (p[1] == "begin") NaturalBegin(o);
                            else if (p[1] == "more") e = NaturalMore(F(p[2]), o, r);
                            else if (p[1] == "end") NaturalEnd(o, r);
                            else e = Natural(F(p[1]), o, r);
                            break;
                        case "newday": e = NewDay(o, r); break;
                        default: r.Check(false, "known step " + p[0]); break;
                    }
                }
                catch (Exception ex)
                {
                    r.Check(false, "step " + step, ex.ToString());
                }
                if (e == null) continue;
                while (true)
                {
                    object cur;
                    try
                    {
                        if (!e.MoveNext()) break;
                        cur = e.Current;
                    }
                    catch (Exception ex)
                    {
                        r.Check(false, "step " + step, ex.ToString());
                        break;
                    }
                    yield return cur;
                }
            }
            r.Summary();
        }

        private static List<MinionIdentity> Dupes() => Kit.Dupes().OrderBy(m => m.GetProperName()).ToList();

        private static string Day(LifeRecord rec)
        {
            return string.Join(", ", rec.TodayRaw.Select(k => ((LifeEvent)k) + " " + K(LifeEvents.Value((LifeEvent)k))).ToArray());
        }

        private static void Check(StringBuilder o, Report r)
        {
            DupeLife.Core.Options options = DupeLife.Core.Options.Instance;
            r.Check(options.Fulfilment && options.SocialNeed && options.PartnerBedroom, "Fulfilment, Social need and partner bedroom on by default");
            List<MinionIdentity> d = Dupes();
            r.Check(d.All(m => m.GetComponent<LifeRecord>() != null), "every Duplicant has a record");
            r.Check(d.All(m => LifeRecord.Live.Contains(m.GetComponent<LifeRecord>())), "every record is live");
            r.Check(Db.Get().effects.TryGet("DupeLife_WellSocialised") == null && Db.Get().effects.TryGet("DupeLife_Lonely") == null,
                "no Well socialised or Lonely effect (no morale)");
            r.Check(Enum.GetValues(typeof(LifeEvent)).Cast<LifeEvent>().All(e => LifeEvents.IsBad(e) || LifeEvents.IsLike(e) || LifeEvents.TrackOf(e) != LifeTrack.None),
                "every good event feeds a track (likes feed both)");
            r.Check(Enum.GetValues(typeof(LifeEvent)).Cast<LifeEvent>().All(e => !LifeEvents.IsBad(e) || LifeEvents.TrackOf(e) == LifeTrack.None),
                "bad events belong to no track (they take from both)");
            r.Equal(LifeEvents.Count, Enum.GetValues(typeof(LifeEvent)).Length, "a value for every event");
            o.Append("  events: ").Append(Enum.GetValues(typeof(LifeEvent)).Cast<LifeEvent>().Count(x => !LifeEvents.IsBad(x))).Append(" good, ")
                .Append(Enum.GetValues(typeof(LifeEvent)).Cast<LifeEvent>().Count(LifeEvents.IsBad)).Append(" bad\n");
        }

        private static void Scorer(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            if (!r.Require(d.Count >= 2, "two Duplicants")) return;
            MinionIdentity a = d[0], b = d[1];
            LifeRecord rec = a.GetComponent<LifeRecord>();
            Kit.Pause();
            rec.ResetForTest();
            rec.SetSocialForTest(50f, 0);
            Effects fx = a.GetComponent<Effects>();

            // Real entry points: an effect arriving, a wake, a chat line.
            fx.Remove("WetFeet");
            fx.Add("WetFeet", true);
            fx.Remove("PlayedArcade");
            fx.Add("PlayedArcade", true);
            a.Trigger(SleepDisturbedByLight);
            a.Trigger(SleepDisturbedByLight);
            ConversationManager.StartedTalkingEvent line = new ConversationManager.StartedTalkingEvent { talker = b.gameObject, anim = "happy" };
            a.Trigger(StartedTalking, line);
            a.Trigger(StartedTalking, line);
            fx.Remove("WetFeet");
            fx.Add("WetFeet", true);
            o.Append("  today: ").Append(Day(rec)).Append('\n');
            r.Check(rec.Met(LifeEvent.WetFeet), "wet feet (EffectAdded)");
            r.Check(rec.Met(LifeEvent.HadFun), "had fun (a recreation effect)");
            r.Check(rec.Met(LifeEvent.WokenByLight), "woken by the light");
            r.Check(rec.Met(LifeEvent.GoodChat), "a good chat");
            r.Check(rec.Met(LifeEvent.TriedNewPastime), "a first arcade game is something new");
            r.Equal(5, rec.TodayRaw.Count, "each kind once a day (5 kinds, 8 events)");
            r.Check(rec.TodayWith.Contains(SocialLedger.IdOf(b)), "the chat partner is noted");
            r.Near(1f, rec.TodayScore, 0.001f, "score -0.5 + 1 + 1 - 1 + 0.5");
            r.Near(65f, rec.Social, 0.001f, "a good chat fills the Social need by 15");
            r.Equal("happy", line.anim, "line unchanged");

            int before = rec.History.Count;
            rec.CloseDay();
            r.Equal(before + 1, rec.History.Count, "the day closes into the history");
            r.Near(1f, rec.History.Last(), 0.001f, "with its score");
            r.Equal(0, rec.TodayRaw.Count, "today starts empty");
            r.Near(30f, rec.Social, 0.001f, "the day end drains the Social need by 35");

            foreach (LifeEvent e in new[] { LifeEvent.SleptWell, LifeEvent.AteGoodMeal, LifeEvent.HadFun, LifeEvent.PleasantDecor, LifeEvent.Greeted })
            {
                rec.Add(e);
            }
            r.Near(3f, rec.TodayScore, 0.001f, "a 4.5 day is clamped to +3");
            rec.CloseDay();
            r.Near(3f, rec.History.Last(), 0.001f, "the history keeps the clamped score");

            // Wet feet on two more days: three days in all make it the pet peeve.
            for (int i = 0; i < 2; i++)
            {
                r.Check(rec.PetPeeve != LifeEvent.WetFeet, "not the pet peeve before its third day");
                rec.Add(LifeEvent.WetFeet);
                rec.Add(LifeEvent.HadFun);
                r.Near(0.5f, rec.TodayScore, 0.001f, "wet feet counts once before it is the pet peeve");
                rec.CloseDay();
            }
            r.Equal(3, rec.DaysMet(LifeEvent.WetFeet), "wet feet met on three days");
            r.Check(rec.PetPeeve == LifeEvent.WetFeet, "wet feet is the pet peeve", rec.PetPeeve?.ToString() ?? "none");
            rec.Add(LifeEvent.WetFeet);
            rec.Add(LifeEvent.HadFun);
            r.Near(0f, rec.TodayScore, 0.001f, "the pet peeve counts double (1 - 2 x 0.5)");
            rec.SetSocialForTest(LifeRecord.SocialStart, 0);
            rec.CloseDay();
            r.Near(0f, rec.History.Last(), 0.001f, "and so in the history");

            for (int i = 0; i < 25; i++)
            {
                rec.Add(LifeEvent.HadFun);
                rec.CloseDay();
            }
            r.Equal(LifeRecord.HistoryDays, rec.History.Count, "the history keeps 20 days");
            o.Append("  history: ").Append(string.Join(" ", rec.History.Select(K).ToArray())).Append(", Fulfilment ").Append(K(rec.Fulfilment)).Append('\n');
        }

        private static void Likes(Report r)
        {
            LifeRecord rec = Dupes()[0].GetComponent<LifeRecord>();
            Kit.Pause();
            rec.ResetForTest();
            for (int i = 0; i < 2; i++) rec.NoteMeal("TestFoodA", 2, true);
            rec.NoteMeal("TestFoodB", 2, true);
            r.Check(rec.FavouriteMeal == null, "no favourite meal after two of a kind");
            rec.NoteMeal("TestFoodA", 2, true);
            r.Check(!rec.Met(LifeEvent.AteFavouriteMeal), "the meal that makes it a favourite is not yet a favourite meal");
            r.Check(rec.FavouriteMeal != null && rec.FavouriteMeal.Id == "TestFoodA" && rec.FavouriteMeal.Count == 3, "favourite meal: the most eaten, 3 times");
            rec.NoteMeal("TestFoodB", 2, true);
            r.Check(!rec.Met(LifeEvent.AteFavouriteMeal), "another meal is not the favourite");
            rec.NoteMeal("TestFoodA", 4, false);
            r.Check(rec.Met(LifeEvent.AteFavouriteMeal), "eating the favourite is an event");
            r.Check(rec.Met(LifeEvent.AteGoodMeal) && rec.Met(LifeEvent.AteStanding), "quality 4 is a good meal; no table is eating standing up");
            r.Equal("TestFoodA", rec.LastMeal, "Lately: last meal");
            for (int i = 0; i < 3; i++) rec.NotePastime("Espresso");
            r.Check(!rec.Met(LifeEvent.EnjoyedFavouritePastime), "no favourite pastime before the third use counts");
            rec.NotePastime("Espresso");
            r.Check(rec.FavouritePastime != null && rec.FavouritePastime.Id == "Espresso", "favourite pastime");
            r.Check(rec.Met(LifeEvent.EnjoyedFavouritePastime), "using it again is an event");
            r.Check(rec.Met(LifeEvent.TriedNewFood) && rec.Met(LifeEvent.TriedNewPastime), "a first food and a first pastime are something new");
            r.Check(!rec.Met(LifeEvent.Danced), "an espresso is no dance");
            rec.NotePastime("Danced");
            r.Check(rec.Met(LifeEvent.Danced), "the Jukebot is a dance (Expression)");
            rec.ResetForTest();
        }

        private static void Social(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            MinionIdentity a = d[0], b = d[1];
            LifeRecord rec = a.GetComponent<LifeRecord>();
            Effects fx = a.GetComponent<Effects>();
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(a);
            float moraleBefore = morale.GetTotalValue();
            Kit.Pause();
            rec.ResetForTest();
            rec.SetSocialForTest(80f, 0);
            rec.Add(LifeEvent.HadFun);
            rec.CloseDay();
            r.Equal(1, rec.DaysMet(LifeEvent.WellSocialised), "a day ending at 80 is a Well socialised day");
            r.Check(LifeEvents.TrackOf(LifeEvent.WellSocialised) == LifeTrack.Company, "which feeds Company");
            rec.SetSocialForTest(35f, 0);
            for (int i = 0; i < 2; i++)
            {
                rec.Add(LifeEvent.HadFun);
                rec.CloseDay();
            }
            r.Check(!rec.IsLonely, "two day ends low: not lonely", "need " + K(rec.Social) + ", low days " + rec.LowDays);
            rec.Add(LifeEvent.HadFun);
            rec.CloseDay();
            r.Check(rec.IsLonely, "three day ends low: lonely", "need " + K(rec.Social) + ", low days " + rec.LowDays);
            r.Equal(0, rec.DaysMet(LifeEvent.Lonely), "no Lonely day yet");
            rec.Add(LifeEvent.HadFun);
            rec.CloseDay();
            r.Equal(1, rec.DaysMet(LifeEvent.Lonely), "the next day end is a Lonely day (bad, from both tracks)");
            r.Check(!fx.HasEffect("DupeLife_Lonely") && !fx.HasEffect("DupeLife_WellSocialised"), "no effect on the Duplicant");
            r.Near(moraleBefore, morale.GetTotalValue(), 0.001f, "morale untouched");
            rec.Add(LifeEvent.GoodChat, b.gameObject);
            rec.Add(LifeEvent.Greeted, b.gameObject);
            r.Check(rec.IsLonely, "a chat and a greeting (25) are not enough", K(rec.Social));
            rec.Add(LifeEvent.AteTogether, b.gameObject);
            r.Check(!rec.IsLonely, "a shared meal brings the need over 30: no longer lonely", K(rec.Social));
            rec.Add(LifeEvent.GoodChat, b.gameObject);
            r.Near(45f, rec.Social, 0.001f, "a second chat the same day fills nothing");
            o.Append("  need ").Append(K(rec.Social)).Append('\n');
            rec.ResetForTest();
            rec.SetSocialForTest(LifeRecord.SocialStart, 0);
        }

        private static IEnumerator Natural(float seconds, StringBuilder o, Report r)
        {
            yield return RunFor(seconds, 3);
            int withEvents = 0;
            foreach (MinionIdentity m in Dupes())
            {
                LifeRecord rec = m.GetComponent<LifeRecord>();
                if (rec.TodayRaw.Count > 0) withEvents++;
                o.Append("  ").Append(m.GetProperName()).Append(" day ").Append(rec.Day).Append(" score ").Append(K(rec.TodayScore))
                    .Append(" need ").Append(K(rec.Social)).Append(": ").Append(Day(rec)).Append('\n');
            }
            r.Check(withEvents > 0, "the real hooks recorded events");
        }

        private static string NaturalFile => System.IO.Path.Combine(Kit.StateDir, "life-natural.txt");

        /// <summary>Each Duplicant's instance id, day and number of today's events, as noted by natural:begin.</summary>
        private static Dictionary<int, int[]> NaturalNoted() => System.IO.File.Exists(NaturalFile)
            ? System.IO.File.ReadAllLines(NaturalFile).Select(l => l.Split('|').Select(int.Parse).ToArray()).ToDictionary(v => v[0], v => new[] { v[1], v[2] })
            : null;

        /// <summary>A Duplicant's day gained an event since natural:begin (or a new day began with one).</summary>
        private static bool NaturalEvents(Dictionary<int, int[]> noted) => Dupes().Any(m =>
        {
            LifeRecord rec = m.GetComponent<LifeRecord>();
            return noted.TryGetValue(SocialLedger.IdOf(m), out int[] v) ? rec.Day != v[0] ? rec.TodayRaw.Count > 0 : rec.TodayRaw.Count > v[1] : rec.TodayRaw.Count > 0;
        });

        private static void NaturalBegin(StringBuilder o)
        {
            System.IO.File.WriteAllLines(NaturalFile, Dupes().Select(m => SocialLedger.IdOf(m) + "|" + m.GetComponent<LifeRecord>().Day + "|" + m.GetComponent<LifeRecord>().TodayRaw.Count).ToArray());
            o.Append("  natural run begins at ").Append(K(GameClock.Instance.GetTime())).Append('\n');
        }

        private static IEnumerator NaturalMore(float seconds, StringBuilder o, Report r)
        {
            Dictionary<int, int[]> noted = NaturalNoted();
            if (!r.Require(noted != null, "natural:begin ran first")) yield break;
            float t0 = GameClock.Instance.GetTime();
            bool[] ok = new bool[1];
            yield return RunUntil(() => NaturalEvents(noted), seconds, ok, null, 3);
            o.Append("  ran ").Append(K(GameClock.Instance.GetTime() - t0)).Append(" game s").Append(ok[0] ? ": an event recorded" : "").Append('\n');
        }

        private static void NaturalEnd(StringBuilder o, Report r)
        {
            Dictionary<int, int[]> noted = NaturalNoted();
            if (!r.Require(noted != null, "natural:begin ran first")) return;
            System.IO.File.Delete(NaturalFile);
            foreach (MinionIdentity m in Dupes())
            {
                LifeRecord rec = m.GetComponent<LifeRecord>();
                o.Append("  ").Append(m.GetProperName()).Append(" day ").Append(rec.Day).Append(" score ").Append(K(rec.TodayScore))
                    .Append(" need ").Append(K(rec.Social)).Append(": ").Append(Day(rec)).Append('\n');
            }
            r.Check(NaturalEvents(noted), "the real hooks recorded events");
        }

        private static IEnumerator NewDay(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Dupes();
            int cycle = GameClock.Instance.GetCycle();
            // A record that has met nothing since the save loaded has no day to close yet (day -1, begun by its first
            // event): every record begins today first, so each has a day for the new cycle to close.
            foreach (MinionIdentity m in d) m.GetComponent<LifeRecord>().RollIfNewDay();
            Dictionary<MinionIdentity, int> history = d.ToDictionary(m => m, m => m.GetComponent<LifeRecord>().History.Count);
            Dictionary<MinionIdentity, string> days = d.ToDictionary(m => m, m => Day(m.GetComponent<LifeRecord>()));
            // The clock jumps to 10 s before the cycle ends (a background game runs too slowly to wait out a cycle).
            GameClock.Instance.timeSinceStartOfCycle = Mathf.Max(GameClock.Instance.timeSinceStartOfCycle, 590f);
            bool[] ok = new bool[1];
            yield return RunUntil(() => GameClock.Instance.GetCycle() > cycle, 60f, ok, null, 3);
            yield return RunFor(2f);
            if (!r.Require(ok[0], "a new cycle came")) yield break;
            foreach (MinionIdentity m in d)
            {
                LifeRecord rec = m.GetComponent<LifeRecord>();
                o.Append("  ").Append(m.GetProperName()).Append(" closed: ").Append(days[m]).Append(" -> ").Append(rec.History.Count > 0 ? K(rec.History.Last()) : "-")
                    .Append("; new day: ").Append(Day(rec)).Append('\n');
                r.Equal(cycle + 1, rec.Day, m.GetProperName() + " records the new cycle");
                r.Check(rec.History.Count == Math.Min(LifeRecord.HistoryDays, history[m] + 1) || history[m] == LifeRecord.HistoryDays,
                    m.GetProperName() + " closed the day into the history");
            }
        }
    }
}
