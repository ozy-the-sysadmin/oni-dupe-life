# Dupe Life

An Oxygen Not Included mod (U60, base game and Spaced Out). Duplicants form friendships, partnerships and rivalries
from what already happens in the colony, and those ties change where they like to be and feed their Fulfilment. Dupe Life adds nothing to the game's
morale. Private Workshop beta.

staticID `DupeLife`, assembly and namespace `DupeLife`, log prefix `[DupeLife]`.

## How it works

- Every pair of Duplicants has a **bond** from -100 to +100. It follows three things with a lag of about a cycle:
  a fixed **compatibility** (shared interests and a stable per-pair spread), today's **mood** from their chats (capped:
  chats alone never make a tie) and **memories** of moments that fade by 5 % a cycle.
- Moments come from the game: eating together, sharing a break, flying in the same rocket, a phone call (also between
  worlds), a balloon from a Balloon Artist, a thumbs-up at work, being woken by a sneeze or by someone climbing past a
  ladder bed, catching a Stinky Duplicant's smell, celebrating a print day. Chat lines set the mood; a disagreement
  weighs more between incompatible Duplicants. Rare events (a Banshee's wail, a Shocker's zap, a snore through a wall)
  are highlights: a log line and a small memory only.
- Ties form with hysteresis: friend at +45 (until +30), rival at -45 (until -30), best friend (one each) at +60 (until
  +45), partner (platonic, one each) at +70 (until +50).
- Effects: good company with a friend or partner on breaks and meals, friction with a rival, "Slept beside my partner"
  for partners asleep in the same room, missing a partner on another world, grief when a friend or partner dies, a
  print day once a year (50 cycles by default).
- **Competition on existing buildings** (part of Social, no morale): two Duplicants playing the Arcade Cabinet
  together play a match (winner weighted a little by Athletics); it strengthens the tie, or, taken badly (more often
  between low, falling or rival pairs and after a losing streak), weakens it. Pairs talking at a Water Cooler sometimes
  argue instead of chat, rarely between friends (`Social/Competition.cs`). Both show in Lately and the chronicle.
- **Game Table** (`Places/GameTable.cs`, its own option): a 4 x 2 recreation building (200 kg Lumber, Home Luxuries
  research, no power; counts for the Recreation Room) drawn from the owner's picture (our own kanim: table and chairs
  behind the players, the cloth's front and the pedestal in front). Two Duplicants on their break sit down with the
  Communal Dining Table's seated anims and play a board game for 30 s; a lone player waits 30 s and leaves (no
  penalty). No morale: both get "Played a board game" (Company, fills the Social need, counts as recreation), the winner
  (light weighting by Learning) "Won a board game" (Discovery), the pair a small good memory, and the chronicle a line.
- **Affinity at breaks** (prototype): Duplicants walk up to 30 cells farther (best friends 40, partners 50) to relax or
  eat beside a friend, and up to 30 farther to keep away from a rival (`Social/Affinity.cs`).
- A **Life** tab in a Duplicant's details panel: Morale & Fulfilment (the game's morale, the two tracks with their
  level, trend, perks and a waiting perk choice, today's gain, the last 20 cycles), Needs, Likes, Relationships
  (partner, best friend, friends, rivals, with filters) and Lately.
- A **Colony life** screen in the top-right menu: figures (ties, lonely, cohesion, thriving, perks to choose), the
  tracks followed, the next 14 cycles (planned events, print days, partnership anniversaries), who to keep an eye on, the standing
  orders, and the chronicle; a Relationships page lists every tie.
- **Planned events** (`Events/`): click a cycle of the colony screen's calendar to plan a party, a celebration (a
  Duplicant and their friends) or a dinner for two. A party needs a Recreation Room and a party cake: the cycle before,
  Klei's unused party cake (its own art and state machine, three tiers; five kinds: Mush, Berry, Dusk Cap, Frost, Bog
  Jelly) is baked in the room; on the day, guests on downtime chat and dance at party spots (Klei's unused party code).
  Parties, celebrations and the regular party need the Frosty Planet Pack: Klei's cake (its build and animations) is in
  its files; the mod ships only a texture for each kind, drawn on that cake (the Mush cake is Klei's, its "TEMP" stand label painted out). Without it they are not offered (dinners, memorials, anniversaries and print days are), and party plans
  in a save wait, inert, until it is back; a cake already placed is lost then, like without the mod.
  Standing orders: print days (off,
  friends, everyone), partnership anniversary dinners, memorials at the grave after a death (off, friends,
  everyone), a regular party every 5 or 10 cycles. Events feed the Company track; guests get the game's own
  "Partied Hard" (less stress, no morale), at most once every 5 cycles. Everything shows in the calendar and the
  chronicle; nothing pops up.
- A **perk window** (three cards from the track that reached 33, 66 or 100) opens only from the Life tab's gold row or
  the colony screen's count. Nothing pops up during play.
- **A Duplicant's days** (`Life/`): each Duplicant records the day's good and bad events from the game (74 kinds:
  sleep, meals, rooms, recreation, chats, work, wet feet, popped eardrums...), each counting once a day. At each new
  cycle the day is scored (small events 0.5, normal 1, clamped to -3..+3) into a 20-cycle history and a Fulfilment
  meter (0-100; its rewards come later). Their favourite meal and pastime are learned from what they eat and use most;
  the bad event met on most days is their pet peeve and counts double.
- **Social need**: chats, greetings, meals and breaks with others fill it, each cycle drains it. It feeds the Company
  track (no morale); "Lonely" shows after three cycles low.
- **Partner bedroom**: a room with exactly two Comfy Beds owned by two partners counts as a Private Bedroom.

Every number is in `src/DupeLife/Social/Tuning.cs`, `Social/Moments.cs`, `Life/LifeEvent.cs` and `Life/LifeRecord*.cs`.

## Options

One switch per part, read when the game starts from `mods\config\DupeLife\config.json` in the game's user folder
(no options screen yet; a missing file or field keeps the default):

```json
{ "Social": true, "LifeTab": true, "ColonyLife": true, "SharedBed": true, "Affinity": true, "Fulfilment": true, "SocialNeed": true,
  "PartnerBedroom": true, "Parties": true, "GameTable": true, "YearCycles": 50 }
```

A part that is off adds nothing to a colony that never used it; what a colony already has from it (its ties, side
B's sleeper, a Duplicant's days) stays in the save untouched and comes back when the part is on again; the Social
need's effects are dropped while it is off. `Affinity`, `PartnerBedroom` and `Parties` need `Social`; with `Parties` off, plans,
orders and a cake already placed stay as they are (without the mod a cake and its Mush Bars are lost).
`GameTable` off: the table is not in the build menu or the research tree; tables already built stay, unused, and are
played again when it is back on; without the mod they disappear from the save. `YearCycles` (10 to 500) sets how often print days come round.

## Build

```powershell
dotnet build src/DupeLife/DupeLife.csproj -c Release   # 0 warnings, 0 errors
```

Game assemblies: `-p:GameManaged=<game>\OxygenNotIncluded_Data\Managed`, a `GameManaged` environment variable, or a
local reference copy in a sibling Gravitas Toolkit checkout (`..\onimods\_refs\managed-764025`), else the game's install as the
ONI Modding Toolbox finds it. `-p:Deploy=true` copies the mod into `mods\Dev\DupeLife` of the game's user folder (`OniUserDir`).

## Test

With the ONI Modding Toolbox's harness (`<toolbox>\harness\oniprobe.ps1`, `<toolbox>` being
`%LOCALAPPDATA%\oni-modding-toolbox\v<OniToolboxVersion>`, the version in `Directory.Build.props`), from this
repository's root. `oniprobe.json` names the mod and its test saves (the Gravitas Toolkit's `ToolkitTest` folder; set
`ONIPROBE_TEST_SAVES` for the session when they sit in an older-named folder).

```powershell
<toolbox>\harness\oniprobe.ps1 list                                    # harness games already running, free memory
<toolbox>\harness\oniprobe.ps1 start -Background -Instance dupelife -NoMinimize -VSyncOff -MaxFps 0
<toolbox>\harness\oniprobe.ps1 test tests\TabsTest.cs OniTests.TabsTest.Run "check" -Background -Instance dupelife
<toolbox>\harness\oniprobe.ps1 stop -Background -Instance dupelife
```

The full suite, call by call and in order, and the chains that need a restart: [tests/README.md](tests/README.md). Each
test lists its steps in its header comment. Full harness reference: `<toolbox>\harness\README.md`.

## Save safety

All colony data sits in one component on the colony's SaveGame object, and the effects are the mod's own ids: the game
skips both when a save loads without the mod. Room types are not saved:
the game works them out again on load.
