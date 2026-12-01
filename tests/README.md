# Running the tests

In-game tests for the ONI Modding Toolbox's harness (`<toolbox>\harness\oniprobe.ps1`, `<toolbox>` being
`%LOCALAPPDATA%\oni-modding-toolbox\v<OniToolboxVersion>`, the version in `Directory.Build.props`), run from the
repository's root. Each test file lists its steps in its header comment.

## Start

```powershell
<toolbox>\harness\oniprobe.ps1 list                         # harness games already running, free memory
<toolbox>\harness\oniprobe.ps1 start -Background -Instance dupelife -NoMinimize -VSyncOff -MaxFps 0
```

The default save (`oniprobe.json`) is a cycle-1 colony of three Duplicants; set `ONIPROBE_TEST_SAVES` for the session
when the test saves sit in a differently named folder. `-NoMinimize -VSyncOff -MaxFps 0` matter: a minimised game
renders at about 4 frames a second and the game clock then crawls, so the steps that run game time (baking, the natural
runs) no longer fit the harness's 120 s per call. With them the game runs about one game second a real second at speed 3.
(The MCP `start` tool sends the window behind instead of minimising it when given a `size`, e.g. `2560x1440`.)

## The full suite, in this order

One `test` call per line (`oniprobe.ps1 test tests\<File>.cs OniTests.<File>.Run "<steps>" -Background -Instance dupelife`,
or the MCP `test` tool with `arg`). Every call stays well within 120 s (the longest, about 60 s, are the baking calls; the
natural runs are split, and Life's stops as soon as the colony's own chats or the like are recorded).

| # | File | Steps |
|---|---|---|
| 0 | `DayCloseTest.cs` | `loaded;printed;restored;newday;cleanup` (first, right after the load) |
| 1 | `TabsTest.cs` | `check;cleanup` |
| 2 | `LifeTest.cs` | `check;scorer;likes;social` |
| 3 | `LifeTest.cs` | `natural:begin;natural:more:50` |
| 4 | `LifeTest.cs` | `natural:more:50;natural:end` |
| 5 | `LifeTest.cs` | `newday;cleanup` |
| 6 | `FulfilmentTest.cs` | `check;assign;spread;repick;feed;decay;perks;thriving;learning;joy;stings;migrate;nomorale;cleanup` |
| 7 | `StoredTest.cs` | `store;stored;restore;restored;cleanup` |
| 8 | `LifeUiTest.cs` | `pose;tab;window;colony;close;cleanup` |
| 9 | `AffinityTest.cs` | `setup;relax;meals;dine;cleanup` |
| 10 | `DupeLifeLab.cs` | `check;natural:begin;natural:more:40` |
| 11 | `DupeLifeLab.cs` | `natural:more:40` |
| 12 | `DupeLifeLab.cs` | `natural:more:40;natural:end:120` |
| 13 | `DupeLifeLab.cs` | `find;carve;room;stage;sleep;moments;ties;partnerroom;wake;cleanup` |
| 14 | `SharedBedTest.cs` | `setup;sleep` |
| 15 | `SharedBedTest.cs` | `ending` |
| 16 | `SharedBedTest.cs` | `gate;bionic;pillow;disable;deconstruct;wake;cleanup` |
| 17 | `CompetitionTest.cs` | `setup;play` |
| 18 | `CompetitionTest.cs` | `match;rules` |
| 19 | `CompetitionTest.cs` | `cooler` |
| 20 | `CompetitionTest.cs` | `chat;rates;off;cleanup` |
| 21 | `PartyTest.cs` | `setup;plan;bake` |
| 22 | `PartyTest.cs` | `tiers;party;end` |
| 23 | `PartyTest.cs` | `berry` |
| 24 | `PartyTest.cs` | `berrytiers;berryparty` |
| 25 | `PartyTest.cs` | `orders;nodlc` |
| 26 | `PartyTest.cs` | `memorial;cleanup` |
| 27 | `GameTableTest.cs` | `setup;check;play` |
| 28 | `GameTableTest.cs` | `keep;game;rules` |
| 29 | `GameTableTest.cs` | `keep;alone;cleanup` |

Then `oniprobe.ps1 stop -Background -Instance dupelife`. The suite can run again in the same session: the labs are
carved at new sites, and nothing in it is saved.

## Order independence

Each test's first call notes Dupe Life's state of the colony (the ledger's pairs and log, the planner's plans and
orders, the perk order, every Duplicant's record: tracks, Thriving, perks, days, likes) and its `cleanup` step puts it
back (`TestLab.SaveLife` / `RestoreLife`, `tests/LabSites.cs`). A test that stopped before its cleanup has its state
put back when the next test begins, unless that test's steps start with `keep` (a chain that builds on what the
earlier test set up, such as KeepOff's first session). Steps that check a Duplicant carries no Dupe Life effect start from fresh records
(`TestLab.ResetLife`), and the party steps that plan events first remove what an earlier step or run left. What the
tests build (labs, beds, cakes eaten, a Duplicant printed by the party test's memorial) stays in the session's colony.

## Chains that need a restart

Options are read at load, and some checks need a save loaded again; these run on their own, outside the suite:

- `KeepOffTest.cs`: the three sessions in its header (every saved part off, then on again).
- `FulfilmentTest.cs`: `prepare;save:Fulfil_On`, then the off and back sessions in its header.
- `SharedBedTest.cs`: `setup;sleep;view;save:SharedBed_P1`, `TestLab.Load SharedBed_P1`, `restored`.
- `DupeLifeLab.cs`: `oldsave` after loading `DupeLife_OldSQ`.
- `GameTableTest.cs`: `setup;write:off;save:GameTable_On`, restart, `TestLab.Load GameTable_On`, `kept;write:on`; then
  start without the mod on `GameTable_On` (the table is gone, no error).

Screenshots (`show*`, `pose*`, `scale:<f>` steps) are in each file's header; `AffinityTest.cs`'s `perf` leaves 40
Duplicants in the colony: run it last, alone.
