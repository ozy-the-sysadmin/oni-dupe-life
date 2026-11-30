// Shared lab helpers for Dupe Life's tests (oniprobe.json "testKit"): a carved lab must hold nothing but what the test
// builds. The labs' free-space checks (Grid.Objects before carving) miss world-gen objects at some sites (Gravitas
// facility walls, doors, a warp receiver, lab lights, wild plants), which then sit inside the lab after carving and
// change what the test measures; a test checks the carved lab with these and moves on to the next site.
// Also Dupe Life's colony state saved before a test changes it and put back after (SaveLife, RestoreLife), so the
// tests do not depend on the order they run in.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using DupeLife.Events;
using DupeLife.Life;
using DupeLife.Social;
using UnityEngine;

namespace OniTests
{
    public static partial class TestLab
    {
        /// <summary>Names of the objects in the rectangle (walls included) that the test did not put there; wild plants and backwalls excepted.</summary>
        public static List<string> ForeignObjects(int x0, int y0, int w, int h)
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int cell = Grid.XYToCell(x0 + x, y0 + y);
                    if (!Grid.IsValidCell(cell)) continue;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                    {
                        if (l == (int)ObjectLayer.Pickupables) continue;
                        GameObject b = Grid.Objects[cell, l];
                        if (b != null && !b.HasTag(GameTags.Plant) && !b.name.StartsWith("ExteriorWall") && b.GetComponent<MinionIdentity>() == null)
                            found.Add(b);
                    }
                }
            return found.Select(b => b.name).Distinct().ToList();
        }

        /// <summary>Destroys the wild plants inside the rectangle's interior (one cell in from each side); returns how many.</summary>
        public static int ClearWildPlants(int x0, int y0, int w, int h)
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int cell = Grid.XYToCell(x0 + x, y0 + y);
                    GameObject b = Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)ObjectLayer.Building] : null;
                    if (b != null && b.HasTag(GameTags.Plant)) found.Add(b);
                }
            foreach (GameObject b in found) Util.KDestroyGameObject(b);
            return found.Count;
        }
        // ---- Duplicants in state files ----

        /// <summary>A Duplicant's key for a state file: its instance id, kept in saves (names repeat when the Printing Pod prints more).</summary>
        public static string DupeKey(MinionIdentity m) => m == null ? "" : SocialLedger.IdOf(m).ToString();

        /// <summary>The Duplicant a state file names by <see cref="DupeKey"/>; null when none has it.</summary>
        public static MinionIdentity DupeByKey(string key) => string.IsNullOrEmpty(key) ? null : Kit.Dupes().FirstOrDefault(m => DupeKey(m) == key);

        // ---- Dupe Life's state, saved and put back ----

        // Kept in the AppDomain: each test call is a new assembly, so its statics do not survive to the next call.
        private const string LifeKey = "DupeLifeTest.Life.";

        /// <summary>
        /// Notes the colony's Dupe Life state (the ledger's pairs and log, the planner's plans and orders, the perk order,
        /// every Duplicant's record) before test <paramref name="test"/> changes it. A snapshot another test left (it
        /// stopped before its cleanup) is put back first, unless the test's steps <paramref name="arg"/> hold "keep"
        /// (a chain that builds on what an earlier test set up: that state stays and is not put back later); one this
        /// test left is kept, being the state before it began.
        /// </summary>
        public static void SaveLife(string test, StringBuilder o, string arg = null)
        {
            bool keep = arg != null && arg.Split(';').Any(step => step.Trim() == "keep");
            foreach (string other in PendingLife().Where(n => n != test).ToList())
            {
                if (keep)
                {
                    AppDomain.CurrentDomain.SetData(LifeKey + other, null);
                    AppDomain.CurrentDomain.SetData(LifeKey + "names", PendingLife().Where(n => n != other).ToList());
                    o?.Append("  Dupe Life state left by ").Append(other).Append(" kept\n");
                }
                else
                {
                    RestoreLife(other, o);
                }
            }
            if (AppDomain.CurrentDomain.GetData(LifeKey + test) is Dictionary<string, object> kept && ReferenceEquals(kept["game"], Game.Instance))
            {
                return;
            }
            Dictionary<string, object> snap = new Dictionary<string, object> { ["game"] = Game.Instance };
            if (SocialLedger.Instance != null) snap["ledger"] = Note(SocialLedger.Instance);
            if (LifePlanner.Instance != null) snap["planner"] = Note(LifePlanner.Instance);
            if (LifeColony.Instance != null) snap["colony"] = Note(LifeColony.Instance);
            foreach (MinionIdentity m in Kit.Dupes())
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (rec != null) snap["rec:" + SocialLedger.IdOf(m)] = Note(rec);
            }
            AppDomain.CurrentDomain.SetData(LifeKey + test, snap);
            List<string> names = PendingLife();
            names.Add(test);
            AppDomain.CurrentDomain.SetData(LifeKey + "names", names.Distinct().ToList());
        }

        /// <summary>Puts back what <see cref="SaveLife"/> noted for <paramref name="test"/> and forgets it; false when nothing was noted.</summary>
        public static bool RestoreLife(string test, StringBuilder o)
        {
            if (!(AppDomain.CurrentDomain.GetData(LifeKey + test) is Dictionary<string, object> snap))
            {
                return false;
            }
            AppDomain.CurrentDomain.SetData(LifeKey + test, null);
            AppDomain.CurrentDomain.SetData(LifeKey + "names", PendingLife().Where(n => n != test).ToList());
            if (!ReferenceEquals(snap["game"], Game.Instance))
            {
                // Noted in a colony that has since been left (a save loaded in the same game): nothing to put back.
                return false;
            }
            if (SocialLedger.Instance != null && snap.TryGetValue("ledger", out object ledger))
            {
                SocialLedger l = SocialLedger.Instance;
                Apply(l, ledger);
                l.byKey.Clear();
                foreach (PairData p in l.pairs) l.byKey[PairData.Key(p.A, p.B)] = p;
                PairData.TieVersion++;
            }
            if (LifePlanner.Instance != null && snap.TryGetValue("planner", out object planner))
            {
                LifePlanner pl = LifePlanner.Instance;
                foreach (PlannedEvent p in pl.Plans.ToList()) pl.Remove(p.Id);
                foreach (DupeLifeCake stray in DupeLifeCake.Live.ToList()) stray.Remove();
                // The day counters move on with the clock: only plans, orders and bonus timers go back.
                int nextId = pl.nextId, lastDay = pl.lastDay, anniversaryDay = pl.anniversaryDay;
                Apply(pl, planner);
                pl.nextId = Math.Max(nextId, pl.nextId);
                pl.lastDay = lastDay;
                pl.anniversaryDay = anniversaryDay;
            }
            if (LifeColony.Instance != null && snap.TryGetValue("colony", out object colony)) Apply(LifeColony.Instance, colony);
            int records = 0;
            foreach (MinionIdentity m in Kit.Dupes())
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (rec == null || !snap.TryGetValue("rec:" + SocialLedger.IdOf(m), out object noted)) continue;
                // The day moves on with the clock: a day noted before a NewDay put back would be closed again.
                int day = rec.day;
                Apply(rec, noted);
                rec.day = day;
                rec.UpdateThrivingEffect();
                rec.SyncPerks();
                records++;
            }
            o?.Append("  Dupe Life state from before ").Append(test).Append(" put back (").Append(records).Append(" records)\n");
            return true;
        }

        /// <summary>Fresh Dupe Life records for these Duplicants: no tracks, Thriving, perks, days or likes; the Social need at its start.</summary>
        public static void ResetLife(params MinionIdentity[] dupes)
        {
            foreach (MinionIdentity m in dupes)
            {
                LifeRecord rec = LifeRecord.Of(m);
                if (rec == null) continue;
                rec.ResetForTest();
                rec.SetSocialForTest(LifeRecord.SocialStart, 0);
            }
        }

        private static List<string> PendingLife() =>
            AppDomain.CurrentDomain.GetData(LifeKey + "names") is List<string> names ? new List<string>(names) : new List<string>();

        /// <summary>A deep copy of the component's saved fields.</summary>
        private static Dictionary<FieldInfo, object> Note(object component)
        {
            Dictionary<FieldInfo, object> fields = new Dictionary<FieldInfo, object>();
            foreach (FieldInfo f in SavedFields(component.GetType())) fields[f] = DeepCopy(f.GetValue(component));
            return fields;
        }

        private static void Apply(object component, object noted)
        {
            foreach (KeyValuePair<FieldInfo, object> f in (Dictionary<FieldInfo, object>)noted) f.Key.SetValue(component, DeepCopy(f.Value));
        }

        private static IEnumerable<FieldInfo> SavedFields(Type t) =>
            t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.IsDefined(typeof(KSerialization.Serialize), true));

        /// <summary>Copies lists and plain data objects (every field), keeping values and strings as they are.</summary>
        private static object DeepCopy(object v)
        {
            if (v == null) return null;
            Type t = v.GetType();
            if (t.IsValueType || v is string) return v;
            if (v is IList list)
            {
                IList copy = (IList)Activator.CreateInstance(t);
                foreach (object x in list) copy.Add(DeepCopy(x));
                return copy;
            }
            object o = Activator.CreateInstance(t, true);
            for (Type b = t; b != null && b != typeof(object); b = b.BaseType)
                foreach (FieldInfo f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    f.SetValue(o, DeepCopy(f.GetValue(v)));
            return o;
        }
    }
}
