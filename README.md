# Gravitas Relationships

An Oxygen Not Included mod (U60, base game and Spaced Out). Duplicants form friendships, partnerships and rivalries
from what already happens in the colony, and those ties change their morale and where they like to be. Not released.

staticID `GravitasRelationships`, assembly and namespace `GravitasRelationships`, log prefix `[GravitasRelationships]`.

## How it works

- Every pair of Duplicants has a **bond** from -100 to +100. It follows three things with a lag of about a cycle:
  a fixed **compatibility** (shared interests and a stable per-pair spread), today's **mood** from their chats (capped:
  chats alone never make a tie) and **memories** of moments that fade by 5 % a cycle.
- Moments come from the game: eating together, sharing a break, flying in the same rocket, a phone call (also between
  worlds), a balloon from a Balloon Artist, a thumbs-up at work, being woken by a snore or a sneeze, wailed at by a
  Banshee, zapped by a Shocker, celebrating a print day.
- Ties form with hysteresis: friend at +45 (until +30), rival at -45 (until -30), partner (platonic, one each) at +70
  (until +50).
- Effects: good company with a friend or partner on breaks and meals, friction with a rival, "Slept beside my partner"
  for partners asleep in the same room, missing a partner on another world, grief when a friend or partner dies, a
  print day every 100 cycles.
- **Shared Quarters**: a new bedroom type with exactly two Comfy Beds. Its own bonus is the Luxury Barracks'; partners
  who sleep there get the partner bonus on top.
- The Duplicant's Bio tab has a Relationships section; its "Social log" line opens the colony's ties, recent events and
  coming print days. Nothing pops up during play.

Every number is in `src/GravitasRelationships/Social/Tuning.cs` and `Social/Moments.cs`.

## Build

```powershell
dotnet build src/GravitasRelationships/GravitasRelationships.csproj -c Release   # 0 warnings, 0 errors
```

Game assemblies: `-p:GameManaged=<game>\OxygenNotIncluded_Data\Managed`, a `GameManaged` environment variable, or a
local reference copy in a sibling Gravitas Toolkit checkout (`..\onimods\_refs\managed-764025`). `-p:Deploy=true` copies
the mod into `mods\Dev\GravitasRelationships` of the game's user folder (`OniUserDir`).

## Test

With the Gravitas Toolkit harness (in its `tools` folder):

```powershell
.\probe.ps1 start -Background -ExtraMods <this repo>\src\GravitasRelationships\GravitasRelationships.csproj
.\probe.ps1 test <this repo>\tests\RelationshipsLab.cs ToolkitTests.RelationshipsLab.Run "check;natural:120" -Background
.\probe.ps1 stop -Background
```

Steps of the lab are listed in the header of `tests/RelationshipsLab.cs`.

## Save safety

All colony data sits in one component on the colony's SaveGame object, and the effects are the mod's own ids: the game
skips both when a save loads without the mod. Room types are worked out again on load, so Shared Quarters become a
Luxury Barracks.
