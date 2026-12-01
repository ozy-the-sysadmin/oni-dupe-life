// The Game Table (Places/GameTable.cs). Run with the toolbox's harness from the repository root
// (<toolbox>\harness\oniprobe.ps1):
//   oniprobe.ps1 test tests\GameTableTest.cs OniTests.GameTableTest.Run "setup;check;play" -Background -Instance <name>
//   (screenshots of the two players: the camera is left on the table, paused)
//   then "game;alone;rules;cleanup" (each call well within the harness's 120 s)
// Option off and saves (options are read at load, so each switch needs a restart):
//   session 1: "setup;save:GameTable_On;write:off"
//   session 2: TestLab.Load GameTable_On; "kept;write:on"
//   session 3: start without the mod on GameTable_On: the save loads (the table is gone; 0 errors)
// Steps (';'-separated):
//   setup    carve a sealed 14x6 lab (an empty site, tests/LabSites.cs) with a Game Table (origin x6, cells x5-8);
//            three non-Bionic Duplicants A, B, C, their Dupe Life records fresh, on a work schedule (waiting)
//   check    the building: 4x2, Lumber, its kanim (four symbols, table_fg with the FG flag), in the build menu
//            (Furniture, recreation) and the Home Luxuries research, a recreation building recommended for the
//            Recreation Room, its texts, its effects without modifiers, the FG layer controller in front of the work
//            layer and the table behind it
//   play     A and B friends on an all-Recreation schedule: runs until both sit at the table, then checks each seat:
//            the player on the seat's cell, the left/right seated anim, the sideways nudge, facing, on the work layer,
//            the salt shaker hidden, the sit-down held before the reach for food (or a conversation loop), no progress
//            before both sat; pauses with the camera on the table (screenshot)
//   game     plays on until the game is settled: one game counted, Played (both) and Won (winner only) events, a
//            BoardGame memory of +8 and no shared-break memory today, a log line, the Social need filled, recreation
//            noted (HadFun), the Played effect on both, conversation loops played, no morale
//   alone    A alone (B and C working): A sits, waits 30 s, leaves with no event, no game counted, and does not take
//            the table again right after
//   rules    Resolve with set rolls: win chance from Learning (50 % + 4 % a point, 20-80 %), the memory's value
//   save:<n> pause and save to <n>.sav
//   write:<on|off>  the mod's config.json with GameTable off ("on" deletes the file)
//   kept     with GameTable off: the saved table is there, unused (no seats, no chores, no effects registered), and
//            not in the build menu or the research tree
//   cleanup  schedules back, ties none, the test's effects removed; Dupe Life's state as before the test
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DupeLife.Core;
using DupeLife.Life;
using DupeLife.Places;
using DupeLife.Social;
using Klei.AI;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class GameTableTest
    {
        private const int LabW = 14, LabH = 6, TableX = 6;
        private static readonly int[][] Interiors = { new[] { 1, 1, 12, 4 } };
        private static string StateFile => Path.Combine(Kit.StateDir, "gametable.txt");

        private static int labX, labY;
        private static MinionIdentity a, b, c;
        private static GameObject table;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("GameTable " + arg, o);
            bool restartChain = arg.StartsWith("kept") || arg.StartsWith("write");
            if (!restartChain) SaveLife("GameTableTest", o, arg);
            Restore();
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
                        case "setup": e = Setup(o, r); break;
                        case "check": Check(o, r); break;
                        case "play": e = Play(o, r); break;
                        case "game": e = Game(o, r); break;
                        case "alone": e = Alone(o, r); break;
                        case "rules": Rules(o, r); break;
                        case "save": Kit.Pause(); o.Append("  saved ").Append(SaveLoader.Instance.Save(Kit.SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                        case "write": Write(p[1] == "on", o); break;
                        case "kept": e = Kept(o, r); break;
                        case "keep": break;
                        case "cleanup": Cleanup(o); break;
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
            GameTable.RollOverride = null;
            r.Summary();
        }

        private static string K(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);

        private static string Name(MinionIdentity m) => m == null ? "" : m.GetProperName();

        private static void Restore()
        {
            if (!File.Exists(StateFile)) return;
            string[] v = File.ReadAllText(StateFile).Trim().Split('|');
            labX = int.Parse(v[0]);
            labY = int.Parse(v[1]);
            a = DupeByKey(v[2]);
            b = DupeByKey(v[3]);
            c = DupeByKey(v[4]);
            table = Grid.Objects[L(TableX, 1), (int)ObjectLayer.Building];
            if (table == null || !table.TryGetComponent(out GameTable _)) table = Kit.Find(GameTableConfig.ID).FirstOrDefault();
        }

        private static GameTable Table => table != null ? table.GetComponent<GameTable>() : null;

        // ---- Lab ----

        private static IEnumerator Setup(StringBuilder o, Report r)
        {
            List<MinionIdentity> d = Kit.Dupes().Where(m => !m.HasTag(GameTags.Minions.Models.Bionic)).OrderBy(m => m.GetProperName()).ToList();
            if (!r.Require(d.Count >= 3, "three non-Bionic Duplicants", d.Count.ToString())) yield break;
            a = d[0];
            b = d[1];
            c = d[2];
            ResetLife(a, b, c);
            if (File.Exists(StateFile)) File.Delete(StateFile);
            HashSet<int> skip = new HashSet<int>();
            bool empty = false;
            for (int attempt = 0; attempt < 6 && !empty; attempt++)
            {
                if (!r.Require(FindPlace(a, skip, out labX, out labY), "lab place found")) yield break;
                o.Append("  lab ").Append(labX).Append(',').Append(labY).Append("  A=").Append(Name(a)).Append(" B=").Append(Name(b)).Append(" C=").Append(Name(c)).Append('\n');
                int[] deleted = new int[1];
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted, ring: SimHashes.SuperInsulator);
                yield return Carve(labX, labY, LabW, LabH, Interiors, deleted, ring: SimHashes.SuperInsulator);
                List<string> foreign = ForeignObjects(labX, labY, LabW, LabH);
                empty = foreign.Count == 0;
                if (!empty)
                {
                    o.Append("  site holds ").Append(string.Join(", ", foreign)).Append(": next site\n");
                    skip.Add(Grid.XYToCell(labX, labY));
                }
            }
            if (!r.Require(empty, "an empty site within 6 tries")) yield break;
            ClearWildPlants(labX, labY, LabW, LabH);
            File.WriteAllText(StateFile, labX + "|" + labY + "|" + DupeKey(a) + "|" + DupeKey(b) + "|" + DupeKey(c));
            table = Build(GameTableConfig.ID, L(TableX, 1), o, "x" + TableX);
            foreach (MinionIdentity m in new[] { a, b, c })
            {
                SetSchedule(m, false);
                Teleport(m, 2);
            }
            yield return RunFor(2f, 2);
            r.Check(table != null && Table != null, "Game Table built");
        }

        private static bool FindPlace(MinionIdentity d, HashSet<int> skip, out int x0, out int y0)
        {
            int world = d.GetMyWorldId();
            Vector2I at = Grid.PosToXY(d.transform.position);
            WorldContainer wc = ClusterManager.Instance.GetWorld(world);
            List<Vector2I> list = new List<Vector2I>();
            for (int y = (int)wc.minimumBounds.y + 4; y <= (int)wc.maximumBounds.y - 4 - LabH; y += 2)
                for (int x = (int)wc.minimumBounds.x + 4; x <= (int)wc.maximumBounds.x - 4 - LabW; x += 2)
                    list.Add(new Vector2I(x, y));
            list.Sort((p, q) => (Math.Abs(p.x - at.x) + Math.Abs(p.y - at.y)).CompareTo(Math.Abs(q.x - at.x) + Math.Abs(q.y - at.y)));
            foreach (Vector2I p in list)
            {
                if (!skip.Contains(Grid.XYToCell(p.x, p.y)) && Fits(p.x, p.y, world))
                {
                    x0 = p.x;
                    y0 = p.y;
                    return true;
                }
            }
            x0 = y0 = -1;
            return false;
        }

        private static bool Fits(int x0, int y0, int w)
        {
            if (x0 < 10 || y0 < 10) return false;
            for (int y = y0 - 2; y < y0 + LabH + 2; y++)
                for (int x = x0 - 2; x < x0 + LabW + 2; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    if (Grid.Temperature[cell] > 318f || Grid.Temperature[cell] < 263f || Grid.Element[cell].IsLiquid) return false;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static void FreshAir()
        {
            for (int y = 1; y < LabH - 1; y++)
                for (int x = 1; x < LabW - 1; x++)
                {
                    int cell = L(x, y);
                    if (!Grid.Solid[cell] && Grid.Element[cell].IsGas)
                        SimMessages.ReplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                }
        }

        private static void Teleport(MinionIdentity m, int x)
        {
            m.GetComponent<Navigator>().Stop();
            m.transform.SetPosition(Grid.CellToPosCBC(L(x, 1), Grid.SceneLayer.Move));
            m.GetComponent<Navigator>().UpdateProbe(true);
        }

        private static Schedule FindOrAdd(string name, ScheduleGroup group)
        {
            Schedule s = ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == name);
            if (s != null) return s;
            s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, name);
            for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
            return s;
        }

        private static void SetSchedule(MinionIdentity m, bool relax)
        {
            Schedulable s = m.GetComponent<Schedulable>();
            Schedule now = ScheduleManager.Instance.GetSchedule(s);
            Schedule want = relax ? FindOrAdd("GameTableRelax", Db.Get().ScheduleGroups.Recreation) : FindOrAdd("GameTableWait", Db.Get().ScheduleGroups.Worktime);
            if (now == want) return;
            if (now != null && !now.name.StartsWith("GameTable"))
                File.AppendAllText(StateFile + ".schedules", DupeKey(m) + "|" + now.name + "\n");
            now?.Unassign(s);
            want.Assign(s);
        }

        private static void Release(MinionIdentity m)
        {
            SetSchedule(m, false);
            m.GetComponent<ChoreDriver>().StopChore();
        }

        private static readonly string[] RecEffects = { GameTable.PlayedEffect, GameTable.RecentEffect, "RecentlyPlayedArcade", "PlayedArcade", "RecentlySocialized", "Socialized" };

        private static void Fresh(MinionIdentity m)
        {
            FillDupe(m);
            Effects fx = m.GetComponent<Effects>();
            foreach (string id in RecEffects)
                if (fx.HasEffect(id)) fx.Remove(id);
        }

        private static PairData Pair(MinionIdentity x, MinionIdentity y) => SocialLedger.Instance.Get(x, y);

        private static PairData SetPair(MinionIdentity x, MinionIdentity y, Tie tie, float bond)
        {
            PairData p = Pair(x, y);
            p.Tie = tie;
            p.Bond = bond;
            p.Mood = 0f;
            p.Memories.Clear();
            float baseline = float.IsNaN(p.Compatibility) ? 0f : p.Compatibility * Tuning.CompatibilityWeight;
            p.Memories.Add(new MemoryData { KindValue = (int)MomentKind.FlewTogether, Value = bond - baseline, Start = SocialLedger.Now });
            return p;
        }

        private static bool Met(MinionIdentity m, LifeEvent e)
        {
            LifeRecord rec = LifeRecord.Of(m);
            return rec != null && rec.TodayRaw.Contains((int)e);
        }

        private static void Forget(MinionIdentity m, params LifeEvent[] events)
        {
            LifeRecord rec = LifeRecord.Of(m);
            if (rec == null) return;
            List<int> today = (List<int>)rec.TodayRaw;
            foreach (LifeEvent e in events) today.Remove((int)e);
        }

        private static int LogCount(LogKind kind) => SocialLedger.Instance.Log.Count(e => e.Kind == kind);

        private static string Doing(MinionIdentity m)
        {
            Chore ch = m.GetComponent<ChoreDriver>().GetCurrentChore();
            return ch == null ? "idle" : ch.choreType.Id + " " + ch.GetType().Name;
        }

        private static readonly string[] MoraleAttributes = { "QualityOfLife", "QualityOfLifeExpectation" };

        /// <summary>No morale: no modifier of ours on morale, and the table's effects carry no modifier at all.</summary>
        private static void NoMorale(MinionIdentity m, Report r)
        {
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(m);
            bool ours = false;
            for (int i = 0; i < morale.Modifiers.Count; i++)
            {
                string desc = morale.Modifiers[i].GetDescription() ?? "";
                if (desc.IndexOf("board", StringComparison.OrdinalIgnoreCase) >= 0 || desc.IndexOf("Dupe", StringComparison.OrdinalIgnoreCase) >= 0) ours = true;
            }
            r.Check(!ours, Name(m) + ": no morale modifier from the table");
            foreach (string id in new[] { GameTable.PlayedEffect, GameTable.RecentEffect })
            {
                Effect e = Db.Get().effects.TryGet(id);
                r.Check(e != null && e.SelfModifiers.Count == 0, "effect " + id + " has no modifiers");
            }
        }

        // ---- The building ----

        private static void Check(StringBuilder o, Report r)
        {
            BuildingDef def = Assets.GetBuildingDef(GameTableConfig.ID);
            if (!r.Require(def != null, "building def registered")) return;
            r.Equal("4x2", def.WidthInCells + "x" + def.HeightInCells, "footprint");
            r.Equal("BuildingWood", string.Join(",", def.MaterialCategory), "material: Lumber");
            r.Equal("200", string.Join(",", def.Mass.Select(m => K(m)).ToArray()), "mass");
            r.Check(def.ShowInBuildMenu, "shown in the build menu (option on)");
            r.Check(!def.RequiresPowerInput, "no power");
            PlanScreen.PlanInfo furniture = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(pi => pi.category == new HashedString("Furniture"));
            r.Check(furniture.buildingAndSubcategoryData != null && furniture.buildingAndSubcategoryData.Any(kv => kv.Key == GameTableConfig.ID && kv.Value == "recreation"), "in Furniture / recreation");
            Tech tech = Db.Get().Techs.TryGetTechForTechItem(GameTableConfig.ID);
            r.Equal("Luxury", tech?.Id, "researched with Home Luxuries");
            r.Check(def.Name.Contains("Game Table"), "its name", def.Name);
            KAnimFile anim = Assets.GetAnim(GameTableConfig.Anim);
            if (r.Require(anim != null, "dupelife_gametable_kanim loaded"))
            {
                KAnim.Build build = anim.GetData().build;
                string syms = string.Join(",", build.symbols.Select(s => HashCache.Get().Get(s.hash) + ":" + s.flags).ToArray());
                o.Append("  symbols ").Append(syms).Append('\n');
                r.Check(build.symbols.Length == 4, "four symbols");
                r.Check(build.symbols.Any(s => s.hash == new KAnimHashedString("table_fg") && (s.flags & (int)KAnim.SymbolFlags.FG) != 0), "table_fg has the FG flag");
                Texture2D tex = build.GetTexture(0);
                o.Append("  texture ").Append(tex != null ? tex.width + "x" + tex.height + " mips " + tex.mipmapCount : "none").Append('\n');
            }
            GameObject prefab = Assets.GetPrefab(GameTableConfig.ID);
            r.Check(prefab.GetComponent<KPrefabID>().HasTag(RoomConstraints.ConstraintTags.RecBuilding), "a recreation building (Recreation Room)");
            r.Check(prefab.GetComponent<RoomTracker>()?.requiredRoomType == Db.Get().RoomTypes.RecRoom.Id, "recommended for the Recreation Room");
            foreach (string id in new[] { GameTable.PlayedEffect, GameTable.RecentEffect })
            {
                Effect e = Db.Get().effects.TryGet(id);
                r.Check(e != null && e.SelfModifiers.Count == 0, "effect " + id + " registered, no modifiers");
            }
            if (r.Require(table != null, "the lab's table (setup)"))
            {
                KBatchedAnimController main = table.GetComponent<KBatchedAnimController>();
                KBatchedAnimController fg = table.GetComponentsInChildren<KBatchedAnimController>().FirstOrDefault(k => k != main);
                r.Check(fg != null, "a foreground layer controller");
                float workZ = Grid.GetLayerZ(Grid.SceneLayer.BuildingFront);
                o.Append("  z: table ").Append(K(main.transform.position.z)).Append(" players ").Append(K(workZ)).Append(" front ").Append(fg != null ? K(fg.transform.position.z) : "-").Append('\n');
                r.Check(main.transform.position.z > workZ, "the table is behind the players");
                r.Check(fg != null && fg.transform.position.z < workZ, "the front layer is in front of the players");
                r.Equal(2, Table.Seats.Count, "two seats");
            }
        }

        // ---- Playing ----

        private static IEnumerator Play(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && Table != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            Table.ForgetGiveUps();
            SetPair(a, b, Tie.Friend, 55f);
            FreshAir();
            Fresh(a);
            Fresh(b);
            Teleport(a, 2);
            Teleport(b, 11);
            yield return RunFor(1f, 2);
            SetSchedule(a, true);
            SetSchedule(b, true);
            bool[] ok = new bool[1];
            float progressBeforeBoth = -1f;
            yield return RunUntil(() =>
            {
                GameTableSeat s0 = Table.Seats[0], s1 = Table.Seats[1];
                if ((s0.worker != null) != (s1.worker != null) && progressBeforeBoth < 0f)
                {
                    GameTableSeat one = s0.worker != null ? s0 : s1;
                    if (one.Seated) progressBeforeBoth = one.WorkTimeRemaining;
                }
                return Table.Together;
            }, 90f, ok);
            r.Check(ok[0], "both sit at the table", Doing(a) + " / " + Doing(b));
            if (!ok[0]) yield break;
            yield return RunFor(3f, 2);
            for (int i = 0; i < 2; i++)
            {
                GameTableSeat seat = Table.Seats[i];
                WorkerBase w = seat.worker;
                if (!r.Require(w != null, "seat " + i + " taken")) continue;
                MinionIdentity m = w.GetComponent<MinionIdentity>();
                KBatchedAnimController anim = w.GetComponent<KBatchedAnimController>();
                string side = i == 0 ? "left" : "right";
                r.Equal(Grid.PosToCell(seat), Grid.PosToCell(w), side + " player on the seat's cell");
                int origin = Grid.PosToCell(table);
                r.Equal(Grid.OffsetCell(origin, new CellOffset(i, 0)), Grid.PosToCell(seat), side + " seat on the table's " + (i == 0 ? "left" : "right") + " middle cell");
                r.Equal(K(i == 0 ? -0.03f : 0.03f), K(anim.Offset.x), side + " seated anim nudged sideways");
                r.Check(!anim.FlipX, side + " player not flipped (the seat anim faces the table)");
                string files = string.Join(",", anim.OverrideAnimFiles.Select(f => f.file != null ? f.file.name : "").ToArray());
                r.Check(files.Contains(i == 0 ? "anim_eat_table_l" : "anim_eat_table_r"), side + " seated anim used", files);
                r.Equal(K(Grid.GetLayerZ(Grid.SceneLayer.BuildingFront)), K(w.transform.position.z), side + " player on the work layer");
                r.Check(!anim.GetSymbolVisiblity(new KAnimHashedString("saltshaker")), side + ": salt shaker hidden");
                KAnim.Anim cur = anim.GetCurrentAnim();
                string curName = cur != null ? cur.name : "none";
                bool held = curName == "working_pre" && anim.GetMode() == KAnim.PlayMode.Paused && Mathf.RoundToInt(anim.GetElapsedTime() * 30f) == 13;
                r.Check(held || curName.StartsWith("convo_loop_"), side + ": held seated (pre frame 13, paused) or talking", curName + " " + anim.GetMode() + " t=" + K(anim.GetElapsedTime()));
                r.Check(curName != "working_loop", side + ": never the chewing loop");
                o.Append("  ").Append(side).Append(": ").Append(Name(m)).Append(" ").Append(curName).Append('\n');
            }
            if (progressBeforeBoth >= 0f)
                r.Equal(K(GameTable.GameSeconds), K(progressBeforeBoth), "no progress while one sat alone");
            Kit.Focus(table, 3f);
            yield return Kit.Frames(10);
            Kit.Pause();
        }

        private static IEnumerator Game(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null && Table != null, "lab and Duplicants found (setup)")) yield break;
            int games = GameTable.Games, logs = LogCount(LogKind.BoardGame);
            float socialA = LifeRecord.Of(a)?.Social ?? 0f, socialB = LifeRecord.Of(b)?.Social ?? 0f;
            PairData p = Pair(a, b);
            int talked = 0;
            bool[] ok = new bool[1];
            yield return RunUntil(() =>
            {
                talked = Math.Max(talked, Table.Seats[0].Talked + Table.Seats[1].Talked);
                return GameTable.Games > games;
            }, 60f, ok);
            r.Check(ok[0], "a game was settled", Doing(a) + " / " + Doing(b));
            r.Equal(games + 1, GameTable.Games, "one game counted");
            r.Equal(logs + 1, LogCount(LogKind.BoardGame), "one log line");
            r.Check(talked > 0, "conversation loops played while they played", talked.ToString());
            LogEntry line = SocialLedger.Instance.Log.LastOrDefault(e => e.Kind == LogKind.BoardGame);
            if (line != null)
            {
                o.Append("  log: ").Append(line.Describe()).Append('\n');
                MinionIdentity winner = line.NameA == Name(a) ? a : b, loser = winner == a ? b : a;
                r.Check(Met(a, LifeEvent.PlayedBoardGame) && Met(b, LifeEvent.PlayedBoardGame), "both played a board game today");
                r.Check(Met(winner, LifeEvent.WonBoardGame) && !Met(loser, LifeEvent.WonBoardGame), "only the winner won");
            }
            MemoryData mem = p.Memories.FirstOrDefault(m => m.Kind == MomentKind.BoardGame);
            r.Check(mem != null && mem.Value == 8f, "a +8 board-game memory (a small tie step)", string.Join(",", p.Memories.Select(m => m.Kind + ":" + m.Value).ToArray()));
            int today = Mathf.FloorToInt(SocialLedger.Now);
            r.Check(!p.Memories.Any(m => m.Kind == MomentKind.SharedBreak && Mathf.FloorToInt(m.Start) == today), "no shared-break memory of today");
            r.Check((LifeRecord.Of(a)?.Social ?? 0f) > socialA || socialA >= 99f, "A's Social need filled", K(socialA) + " -> " + K(LifeRecord.Of(a)?.Social ?? 0f));
            r.Check((LifeRecord.Of(b)?.Social ?? 0f) > socialB || socialB >= 99f, "B's Social need filled", K(socialB) + " -> " + K(LifeRecord.Of(b)?.Social ?? 0f));
            r.Check(Met(a, LifeEvent.HadFun) && Met(b, LifeEvent.HadFun), "counted as recreation (Had fun)");
            yield return RunFor(2f, 2);
            r.Check(a.GetComponent<Effects>().HasEffect(GameTable.PlayedEffect) && b.GetComponent<Effects>().HasEffect(GameTable.PlayedEffect), "the Played effect on both");
            r.Check(a.GetComponent<Effects>().HasEffect(GameTable.RecentEffect), "the recently-played effect keeps them off the table for a while");
            NoMorale(a, r);
            NoMorale(b, r);
            Release(a);
            Release(b);
        }

        private static IEnumerator Alone(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && Table != null, "lab and Duplicants found (setup)")) yield break;
            foreach (MinionIdentity m in new[] { a, b, c }) Release(m);
            Table.ForgetGiveUps();
            Fresh(a);
            Forget(a, LifeEvent.PlayedBoardGame, LifeEvent.WonBoardGame);
            Teleport(a, 2);
            int games = GameTable.Games;
            yield return RunFor(1f, 2);
            SetSchedule(a, true);
            bool[] ok = new bool[1];
            yield return RunUntil(() => Table.Seats.Any(s => s.worker != null && s.worker.gameObject == a.gameObject && s.Seated), 40f, ok);
            r.Check(ok[0], "A sits down alone", Doing(a));
            float sat = GameClock.Instance.GetTime();
            bool[] left = new bool[1];
            yield return RunUntil(() => !Table.Seats.Any(s => s.worker != null && s.worker.gameObject == a.gameObject), 50f, left);
            float waited = GameClock.Instance.GetTime() - sat;
            r.Check(left[0], "A gives up and leaves", Doing(a));
            r.Check(waited >= GameTable.WaitSeconds - 1f && waited <= GameTable.WaitSeconds + 6f, "after waiting about 30 s", K(waited));
            r.Equal(games, GameTable.Games, "no game counted");
            r.Check(!Met(a, LifeEvent.PlayedBoardGame), "no event for playing alone");
            r.Check(!a.GetComponent<Effects>().HasEffect(GameTable.PlayedEffect), "no effect (no penalty, no reward)");
            yield return RunFor(15f, 2);
            r.Check(!Table.Seats.Any(s => s.worker != null && s.worker.gameObject == a.gameObject), "A does not sit down again right away", Doing(a));
            Release(a);
        }

        private static void Rules(StringBuilder o, Report r)
        {
            if (!r.Require(a != null && b != null, "Duplicants found (setup)")) return;
            float la = Db.Get().Attributes.Learning.Lookup(a).GetTotalValue(), lb = Db.Get().Attributes.Learning.Lookup(b).GetTotalValue();
            float chance = Mathf.Clamp(0.5f + 0.04f * (la - lb), 0.2f, 0.8f);
            o.Append("  Learning ").Append(K(la)).Append(" / ").Append(K(lb)).Append(": A wins at ").Append(K(chance)).Append('\n');
            SetPair(a, b, Tie.None, 0f);
            Forget(a, LifeEvent.PlayedBoardGame, LifeEvent.WonBoardGame);
            Forget(b, LifeEvent.PlayedBoardGame, LifeEvent.WonBoardGame);
            GameTable.GameResult g = GameTable.Resolve(a, b, chance - 0.01f);
            r.Equal(K(chance), K(g.WinChanceFirst), "win chance from Learning");
            r.Check(g.Winner == a, "a roll under the chance: A wins");
            r.Check(Met(a, LifeEvent.WonBoardGame) && !Met(b, LifeEvent.WonBoardGame), "A won, B did not");
            float baseline = float.IsNaN(Pair(a, b).Compatibility) ? 0f : Pair(a, b).Compatibility * Tuning.CompatibilityWeight;
            r.Equal(K(8f), K(Pair(a, b).MemorySum(SocialLedger.Now) + baseline), "memory +8 on top of the bond");
            g = GameTable.Resolve(a, b, chance + 0.01f);
            r.Check(g.Winner == b, "a roll over the chance: B wins");
            r.Check(LifeEvents.TrackOf(LifeEvent.PlayedBoardGame) == LifeTrack.Company && LifeEvents.TrackOf(LifeEvent.WonBoardGame) == LifeTrack.Discovery, "Company, and Discovery for the winner");
            r.Check(LifeEvents.Value(LifeEvent.PlayedBoardGame) > 0f && LifeEvents.Value(LifeEvent.WonBoardGame) > 0f, "both good events (no loser event)");
            SetPair(a, b, Tie.None, 0f);
        }

        // ---- Option off ----

        private static void Write(bool on, StringBuilder o)
        {
            string path = Options.FilePath;
            if (on)
            {
                if (File.Exists(path)) File.Delete(path);
                o.Append("  deleted ").Append(path).Append('\n');
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "{ \"GameTable\": false }");
            o.Append("  wrote ").Append(path).Append('\n');
        }

        private static IEnumerator Kept(StringBuilder o, Report r)
        {
            r.Check(!Options.Instance.GameTable, "GameTable is off");
            BuildingDef def = Assets.GetBuildingDef(GameTableConfig.ID);
            r.Check(def != null && !def.ShowInBuildMenu, "registered, hidden from the build menu");
            PlanScreen.PlanInfo furniture = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(pi => pi.category == new HashedString("Furniture"));
            r.Check(!furniture.buildingAndSubcategoryData.Any(kv => kv.Key == GameTableConfig.ID), "not in the plan screen's list");
            r.Check(Db.Get().Techs.TryGetTechForTechItem(GameTableConfig.ID) == null, "not in the research tree");
            List<GameObject> tables = Kit.Find(GameTableConfig.ID);
            r.Check(tables.Count >= 1, "the saved table is there", tables.Count.ToString());
            GameTable t = tables.Count > 0 ? tables[0].GetComponent<GameTable>() : null;
            yield return RunFor(2f, 2);
            r.Check(t != null && t.Seats == null, "it stands unused: no seats, no chores");
            r.Check(Db.Get().effects.TryGet(GameTable.PlayedEffect) == null, "its effects are not registered");
        }

        private static void Cleanup(StringBuilder o)
        {
            GameTable.RollOverride = null;
            if (a != null && b != null) SetPair(a, b, Tie.None, 0f);
            foreach (MinionIdentity m in new[] { a, b, c })
            {
                if (m == null) continue;
                Effects fx = m.GetComponent<Effects>();
                foreach (string id in new[] { GameTable.PlayedEffect, GameTable.RecentEffect })
                    if (fx.HasEffect(id)) fx.Remove(id);
            }
            string file = StateFile + ".schedules";
            Dictionary<string, string> back = File.Exists(file)
                ? File.ReadAllLines(file).Where(l => l.Contains('|')).Select(l => l.Split('|')).GroupBy(v => v[0]).ToDictionary(g => g.Key, g => g.First()[1])
                : new Dictionary<string, string>();
            foreach (MinionIdentity m in Kit.Dupes())
            {
                Schedulable s = m.GetComponent<Schedulable>();
                Schedule now = ScheduleManager.Instance.GetSchedule(s);
                if (now == null || !now.name.StartsWith("GameTable")) continue;
                Schedule want = back.TryGetValue(DupeKey(m), out string n) ? ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == n) : null;
                want ??= ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => !x.name.StartsWith("GameTable"));
                now.Unassign(s);
                want?.Assign(s);
            }
            foreach (Schedule s in ScheduleManager.Instance.GetSchedules().Where(x => x.name.StartsWith("GameTable")).ToList())
                ScheduleManager.Instance.DeleteSchedule(s);
            if (File.Exists(file)) File.Delete(file);
            o.Append("  schedules back, ties none, effects removed\n");
            RestoreLife("GameTableTest", o);
        }
    }
}
