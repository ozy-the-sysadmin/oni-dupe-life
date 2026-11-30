// Every Duplicant closes a day at every NewDay, whether anything happened or not: just after a load, just printed, back
// from storage. Run with the toolbox's harness from the repository root (the oniprobe MCP tools, or
// <toolbox>\harness\oniprobe.ps1), first after the save loaded:
//   test tests\DayCloseTest.cs  arg "loaded;printed;restored;newday;cleanup"
// Steps (';'-separated):
//   loaded     every record records today, though nothing was recorded since the load
//   printed    a Duplicant printed mid-cycle (at the Printing Pod, as the pod would) records today
//   restored   a Duplicant whose record has no day yet goes into storage and comes back (MinionStorage, as a rocket):
//              the stored record still has none, the one back in the colony records today
//   newday     the followed tracks put at 20, the clock jumped to 1 s before the cycle ends, run into the next cycle:
//              every record closed exactly one day. The closed day's events are read from the days each event was
//              met; its score, each followed track's move (a track nothing fed decays) and the Social need's drain
//              are worked out from them and compared; a day with no event scores 0
//   cleanup    Dupe Life's state as it was before the test (TestLab.SaveLife, tests/LabSites.cs); the printed
//              Duplicant stays in the session's colony
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using DupeLife.Life;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class DayCloseTest
    {
        private static readonly FieldInfo DayField = typeof(LifeRecord).GetField("day", BindingFlags.Instance | BindingFlags.NonPublic);

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("DayClose " + arg, o);
            SaveLife("DayCloseTest", o, arg);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                IEnumerator e = null;
                try
                {
                    switch (step)
                    {
                        case "keep": break;
                        case "cleanup": RestoreLife("DayCloseTest", o); break;
                        case "loaded": Loaded(o, r); break;
                        case "printed": e = Printed(o, r); break;
                        case "restored": e = Restored(o, r); break;
                        case "newday": e = NewDay(o, r); break;
                        default: r.Check(false, "known step " + step); break;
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

        private static int Cycle => GameClock.Instance.GetCycle();

        private static void Loaded(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Kit.Dupes().ToList();
            r.Require(d.Count > 0, "Duplicants in the colony");
            foreach (MinionIdentity m in d)
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (!r.Require(rec != null && LifeRecord.Live.Contains(rec), m.GetProperName() + " has a live record")) continue;
                o.Append("  ").Append(m.GetProperName()).Append(": day ").Append(rec.Day).Append(", ").Append(rec.TodayRaw.Count).Append(" events today\n");
                r.Equal(Cycle, rec.Day, m.GetProperName() + " records today");
            }
        }

        private static IEnumerator Printed(StringBuilder o, Report r)
        {
            GameObject pad = GameUtil.GetActiveTelepad();
            Vector3 at = pad != null ? pad.transform.GetPosition() : Kit.Dupes().First().transform.GetPosition();
            GameObject go = new MinionStartingStats(GameTags.Minions.Models.Standard, false).Deliver(at);
            for (int i = 0; i < 5; i++) yield return null;
            LifeRecord rec = LifeRecord.Of(go);
            if (!r.Require(rec != null && LifeRecord.Live.Contains(rec), "the printed Duplicant has a live record")) yield break;
            o.Append("  printed ").Append(go.GetProperName()).Append(" at ").Append(GameClock.Instance.GetTimeSinceStartOfCycle().ToString("0")).Append(" s of the cycle\n");
            r.Equal(Cycle, rec.Day, "the printed Duplicant records today");
            r.Equal(0, rec.TodayRaw.Count, "and has met nothing yet");
        }

        private static IEnumerator Restored(StringBuilder o, Report r)
        {
            MinionIdentity m = Kit.Dupes().Where(x => !x.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(x => x.GetProperName()).FirstOrDefault();
            if (!r.Require(m != null, "a non-Bionic Duplicant")) yield break;
            string name = m.GetProperName();
            DayField.SetValue(LifeRecord.Of(m), -1);
            GameObject holder = new GameObject("DupeLife_TestDayStorage");
            try
            {
                MinionStorage storage = holder.AddComponent<MinionStorage>();
                storage.SerializeMinion(m.gameObject);
                MinionStorage.Info info = storage.GetStoredMinionInfo().Last();
                yield return null;
                LifeRecord kept = LifeRecord.Of(info.serializedMinion.Get().gameObject);
                r.Equal(-1, kept != null ? kept.Day : -2, "the stored record has no day");
                GameObject pad = GameUtil.GetActiveTelepad();
                GameObject back = storage.DeserializeMinion(info.id, pad != null ? pad.transform.GetPosition() : Vector3.zero);
                for (int i = 0; i < 5; i++) yield return null;
                LifeRecord rec = LifeRecord.Of(back);
                if (!r.Require(rec != null && LifeRecord.Live.Contains(rec), name + " is back with a live record")) yield break;
                r.Equal(Cycle, rec.Day, name + " back from storage records today");
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }
        }

        private sealed class Before
        {
            public float Social;
            public List<int> Today;
            public int[] DaysMet;
            public LifeEvent? Peeve;
            public int History;
            public LifeTrack A, B;
            public float ValueA, ValueB;
        }

        private static IEnumerator NewDay(StringBuilder o, Report r)
        {
            int cycle = Cycle;
            List<LifeRecord> recs = LifeRecord.Live.Where(x => x != null).ToList();
            int events = Enum.GetValues(typeof(LifeEvent)).Length;
            Dictionary<LifeRecord, Before> before = new Dictionary<LifeRecord, Before>();
            void Note()
            {
                foreach (LifeRecord rec in recs)
                {
                    if (rec == null || rec.Day != cycle) continue;
                    before[rec] = new Before
                    {
                        Social = rec.Social,
                        Today = rec.TodayRaw.ToList(),
                        DaysMet = Enumerable.Range(0, events).Select(k => rec.DaysMet((LifeEvent)k)).ToArray(),
                        Peeve = rec.PetPeeve,
                        History = rec.History.Count,
                        A = rec.TrackA,
                        B = rec.TrackB,
                        ValueA = rec.TrackValue(rec.TrackA),
                        ValueB = rec.TrackValue(rec.TrackB),
                    };
                }
            }
            // The followed tracks start at 20, so a decay shows (at 0 it is clamped away) and no perk level is crossed.
            foreach (LifeRecord rec in recs)
            {
                rec.tracks[(int)rec.TrackA].Value = 20f;
                rec.tracks[(int)rec.TrackB].Value = 20f;
            }
            Note();
            foreach (LifeRecord rec in recs) r.Equal(cycle, rec.Day, Name(rec) + " records today before the new cycle");
            GameClock.Instance.timeSinceStartOfCycle = Mathf.Max(GameClock.Instance.timeSinceStartOfCycle, 599f);
            bool[] ok = new bool[1];
            yield return RunUntil(() => recs.All(x => x == null || x.Day > cycle), 30f, ok, Note, 1);
            if (!r.Require(ok[0], "a new cycle came and every record moved on")) yield break;
            int quiet = 0;
            foreach (LifeRecord rec in recs)
            {
                string n = Name(rec);
                if (!r.Require(before.TryGetValue(rec, out Before b), n + " noted before the close")) continue;
                r.Equal(cycle + 1, rec.Day, n + " records the new cycle");
                r.Equal(Math.Min(LifeRecord.HistoryDays, b.History + 1), rec.History.Count, n + " closed exactly one day");
                List<int> closed = Enumerable.Range(0, events).Where(k => rec.DaysMet((LifeEvent)k) - b.DaysMet[k] == 1).ToList();
                r.Check(Enumerable.Range(0, events).All(k => rec.DaysMet((LifeEvent)k) - b.DaysMet[k] <= 1), n + " counted each event once");
                r.Check(b.Today.All(closed.Contains), n + " closed the events of its day", string.Join(",", b.Today.Select(k => (LifeEvent)k)));
                int peeve = b.Peeve.HasValue ? (int)b.Peeve.Value : -1;
                float score = Mathf.Clamp(closed.Sum(k => (k == peeve ? 2f : 1f) * LifeEvents.Value((LifeEvent)k)), -LifeRecord.DailyCap, LifeRecord.DailyCap);
                if (closed.Count == 0) quiet++;
                o.Append("  ").Append(n).Append(" closed [").Append(string.Join(", ", closed.Select(k => ((LifeEvent)k).ToString()).ToArray()))
                    .Append("] score ").Append(rec.History.Count > 0 ? rec.History.Last().ToString("0.##") : "-")
                    .Append("; ").Append(b.A).Append(' ').Append(b.ValueA.ToString("0.##")).Append("->").Append(rec.TrackValue(b.A).ToString("0.##"))
                    .Append(", ").Append(b.B).Append(' ').Append(b.ValueB.ToString("0.##")).Append("->").Append(rec.TrackValue(b.B).ToString("0.##"))
                    .Append("; social ").Append(b.Social.ToString("0.#")).Append("->").Append(rec.Social.ToString("0.#")).Append('\n');
                r.Near(score, rec.History.Last(), 0.001f, n + " scored the day from its events" + (closed.Count == 0 ? " (none: 0)" : ""));
                if (rec.TrackA == b.A && rec.TrackB == b.B)
                {
                    r.Near(TrackAfter(b.ValueA, b.A, closed, peeve), rec.TrackValue(b.A), 0.001f, n + " moved " + b.A + " by the rules");
                    r.Near(TrackAfter(b.ValueB, b.B, closed, peeve), rec.TrackValue(b.B), 0.001f, n + " moved " + b.B + " by the rules");
                }
                // The drain comes after the closing day's fills; events of the new day fill after it.
                float lateFill = closed.Where(k => !b.Today.Contains(k)).Sum(k => LifeEvents.SocialFill((LifeEvent)k));
                float newFill = rec.TodayRaw.Sum(k => LifeEvents.SocialFill((LifeEvent)k));
                float drained = Mathf.Max(0f, b.Social - LifeRecord.SocialDrainPerDay);
                if (lateFill == 0f && newFill == 0f)
                {
                    r.Near(drained, rec.Social, 0.001f, n + " Social need drained");
                }
                else
                {
                    r.Check(rec.Social <= Mathf.Min(LifeRecord.SocialMax, b.Social + 2f * lateFill) - LifeRecord.SocialDrainPerDay + 2f * newFill + 0.001f,
                        n + " Social need drained (with fills around the close)");
                }
            }
            o.Append("  ").Append(quiet).Append(" of ").Append(recs.Count).Append(" closed a day with no event\n");
        }

        /// <summary>A followed track after the day: its own good points, half the likes, half the bad (pet peeve doubled), less 1 when nothing fed it.</summary>
        private static float TrackAfter(float value, LifeTrack t, List<int> closed, int peeve)
        {
            float good = 0f, like = 0f, bad = 0f;
            foreach (int k in closed)
            {
                LifeEvent e = (LifeEvent)k;
                float v = LifeEvents.Value(e);
                if (v < 0f) bad += k == peeve ? 2f * v : v;
                else if (LifeEvents.IsLike(e)) like += v;
                else if (LifeEvents.TrackOf(e) == t) good += v;
            }
            float fed = good + like * LifeRecord.LikeShare;
            float gain = Mathf.Clamp(fed + bad * LifeRecord.BadShare - (fed > 0f ? 0f : LifeRecord.DecayPerIdleDay), -LifeRecord.DailyCap, LifeRecord.DailyCap);
            return Mathf.Clamp(value + gain, 0f, LifeRecord.TrackMax);
        }

        private static string Name(LifeRecord rec) => rec != null ? rec.GetProperName() : "(gone)";
    }
}
