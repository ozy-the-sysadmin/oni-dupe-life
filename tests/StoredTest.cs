// A Duplicant held in storage (StoredMinionIdentity: a base-game rocket, a drop pod, a tourist module) keeps its days
// and its ties. Run with the toolbox's harness from the repository root (the oniprobe MCP tools, or
// <toolbox>\harness\oniprobe.ps1):
//   test tests\StoredTest.cs  arg "store;stored;restore;restored;store;stored;save:Stored_Out"
//   test tests\StoredTest.cs  method OniTests.TestLab.Load  arg Stored_Out
//   test tests\StoredTest.cs  arg "respawned"
// The game moves a Duplicant into storage by copying its parts onto a new StoredMinion object and destroying it
// (MinionStorage.CopyMinion), and back the same way. The test stores the last non-Bionic Duplicant (by name) in a
// MinionStorage on a temporary object, as a rocket would.
// Steps (';'-separated):
//   store        give the Duplicant's record a few distinctive days and a friend, note every saved field of the
//                record and its pairs in the ledger, then store it
//   stored       (a frame later) the Duplicant is gone, the StoredMinion carries a record with the same fields (not
//                live), keeps the Duplicant's instance id, and the ledger keeps its pairs
//   restore      bring it back at the Printing Pod
//   restored     (a frame later) the new Duplicant's record has the same fields and is live; the pairs are still there
//   save:<name>  pause and save (the temporary storage is not saved, so on load the game finds the StoredMinion in no
//                storage and prints it back at the Printing Pod: the save/load round trip of a stored record)
//   respawned    after loading that save: the Duplicant is back, live, with the noted fields, pairs and life traits.
//                Run it last in a session: the game's own respawn path throws once in WearableAccessorizer.Update (the
//                outfit-change effect looks for the locker screen while the colony loads), and the error dialog that
//                follows quits the game at the next load
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DupeLife.Life;
using DupeLife.Social;
using KSerialization;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class StoredTest
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "stored.txt");

        private static GameObject holder;
        private static MinionStorage storage;
        private static GameObject stored;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("Stored " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                try
                {
                    switch (p[0])
                    {
                        case "store": Store(o, r); break;
                        case "stored": Stored(o, r); break;
                        case "restore": Restore(o, r); break;
                        case "restored": Restored(o, r); break;
                        case "save": Save(p[1], o); break;
                        case "respawned": Respawned(o, r); break;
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

        /// <summary>Every field the record saves, as text (lists element by element), so a forgotten field shows.</summary>
        public static string Fields(LifeRecord rec)
        {
            StringBuilder b = new StringBuilder();
            foreach (FieldInfo f in typeof(LifeRecord).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => f.GetCustomAttributes(typeof(Serialize), true).Length > 0).OrderBy(f => f.Name))
            {
                b.Append(f.Name).Append('=').Append(Show(f.GetValue(rec))).Append(' ');
            }
            return b.ToString();
        }

        private static string Show(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is IEnumerable list)
            {
                List<string> items = new List<string>();
                foreach (object x in list) items.Add(Show(x));
                return "[" + string.Join(",", items) + "]";
            }
            if (v is float fl) return K(fl);
            Type t = v.GetType();
            if (t.IsClass)
            {
                return "{" + string.Join(",", t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .OrderBy(f => f.Name).Select(f => f.Name + ":" + Show(f.GetValue(v)))) + "}";
            }
            return v.ToString();
        }

        private static string Pairs(int id)
        {
            SocialLedger l = SocialLedger.Instance;
            if (l == null) return "no ledger";
            return "pairs " + string.Join(",", l.PairsOf(id).Select(p => p.A + "-" + p.B + ":" + p.Tie).OrderBy(x => x));
        }

        private static MinionIdentity Pick() =>
            Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).LastOrDefault();

        private static void Store(StringBuilder o, Report r)
        {
            MinionIdentity m = Pick();
            if (!r.Require(m != null, "a non-Bionic Duplicant")) return;
            LifeRecord rec = LifeRecord.Of(m);
            if (!r.Require(rec != null, "it has a record")) return;
            // A few distinctive days: a closed day with a shower and a good meal, and today's events.
            rec.Add(LifeEvent.Showered);
            rec.NoteMeal("DupeLife_TestMeal", 3, true);
            rec.CloseDay();
            rec.Add(LifeEvent.WetFeet);
            rec.NoteMeal("DupeLife_TestMeal", 0, false);
            // A tie to another Duplicant, so the ledger has a pair to keep.
            MinionIdentity other = Kit.Dupes().FirstOrDefault(d => d != m);
            SocialLedger ledger = SocialLedger.Instance;
            if (other != null && ledger != null && ledger.AddMoment(m, other, MomentKind.SharedBreak))
            {
                PairData pair = ledger.Find(SocialLedger.IdOf(m), SocialLedger.IdOf(other));
                if (pair != null && pair.Tie == Tie.None)
                {
                    pair.Bond = 55f;
                    pair.Tie = Tie.Friend;
                }
            }
            string name = m.GetProperName();
            int id = SocialLedger.IdOf(m);
            string fields = Fields(rec);
            string pairs = Pairs(id);
            File.WriteAllText(StateFile, name + "\n" + id + "\n" + fields + "\n" + pairs + "\n" + LifeTraitIds(m));
            o.Append("  ").Append(name).Append(" id ").Append(id).Append("\n  fields ").Append(fields).Append("\n  pairs ").Append(pairs).Append('\n');

            if (holder == null)
            {
                holder = new GameObject("DupeLife_TestStorage");
                storage = holder.AddComponent<MinionStorage>();
            }
            storage.SerializeMinion(m.gameObject);
            MinionStorage.Info info = storage.GetStoredMinionInfo().Last();
            stored = info.serializedMinion.Get().gameObject;
        }

        private static void Stored(StringBuilder o, Report r)
        {
            if (!r.Require(stored != null && File.Exists(StateFile), "a stored Duplicant (store step)")) return;
            string[] s = File.ReadAllLines(StateFile);
            string name = s[0], fields = s[2], pairs = s[3];
            int id = int.Parse(s[1]);
            r.Check(!Kit.Dupes().Any(d => d != null && d.GetProperName() == name && d.gameObject.activeInHierarchy && d.GetComponent<KPrefabID>().InstanceID == id),
                "the Duplicant left the colony");
            LifeRecord kept = LifeRecord.Of(stored);
            if (!r.Require(kept != null, "the StoredMinion carries a record")) return;
            r.Equal(fields, Fields(kept), "the stored record has every field");
            r.Equal(id, stored.GetComponent<KPrefabID>().InstanceID, "the StoredMinion keeps the instance id");
            r.Check(!LifeRecord.Live.Contains(kept), "the stored record is not live");
            r.Equal(pairs, Pairs(id), "the ledger keeps its pairs");
        }

        private static void Restore(StringBuilder o, Report r)
        {
            if (!r.Require(storage != null && stored != null && File.Exists(StateFile), "a stored Duplicant (store step)")) return;
            Guid guid = storage.GetStoredMinionInfo().Last().id;
            GameObject pad = GameUtil.GetActiveTelepad();
            GameObject back = storage.DeserializeMinion(guid, pad != null ? pad.transform.GetPosition() : Vector3.zero);
            r.Check(back != null, "the Duplicant came back");
            stored = null;
        }

        private static void Restored(StringBuilder o, Report r)
        {
            if (!r.Require(File.Exists(StateFile), "noted Duplicant (store step)")) return;
            string[] s = File.ReadAllLines(StateFile);
            MinionIdentity m = Kit.Dupes().FirstOrDefault(d => d.GetProperName() == s[0]);
            if (!r.Require(m != null, "the Duplicant is back in the colony", s[0])) return;
            Check(m, s, o, r);
        }

        private static void Check(MinionIdentity m, string[] s, StringBuilder o, Report r)
        {
            r.Equal(s[0], m.GetProperName(), "same Duplicant");
            r.Equal(s[1], SocialLedger.IdOf(m).ToString(), "same instance id");
            LifeRecord rec = LifeRecord.Of(m);
            if (!r.Require(rec != null, "it has a record")) return;
            r.Equal(s[2], Fields(rec), "its record has every field back");
            r.Check(LifeRecord.Live.Contains(rec), "the record is live again");
            r.Equal(s[3], Pairs(SocialLedger.IdOf(m)), "its pairs are still there");
            r.Check(rec.Add(LifeEvent.Harvested), "and it records events again");
            r.Equal(s[4], LifeTraitIds(m), "its life traits are back and applied");
        }

        /// <summary>The life traits applied to the Duplicant, as "traits a,b,c".</summary>
        private static string LifeTraitIds(MinionIdentity m) =>
            "traits " + string.Join(",", m.GetComponent<Klei.AI.Traits>().TraitList.Where(t => t.Id.StartsWith("DupeLife_")).Select(t => t.Id).OrderBy(x => x));

        private static void Save(string name, StringBuilder o)
        {
            Kit.Pause();
            o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + name + ".sav", false, false)).Append('\n');
        }

        private static void Respawned(StringBuilder o, Report r)
        {
            if (!r.Require(File.Exists(StateFile), "noted Duplicant (store step)")) return;
            string[] s = File.ReadAllLines(StateFile);
            MinionIdentity m = Kit.Dupes().FirstOrDefault(d => d.GetProperName() == s[0]);
            if (!r.Require(m != null, "the Duplicant was printed back after the load", s[0])) return;
            Check(m, s, o, r);
            File.Delete(StateFile);
        }
    }
}
