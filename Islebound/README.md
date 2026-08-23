# ISLEBOUND — core systems

An implementation of the three technical objectives in the ISLEBOUND design document:

1. **Pawn control** — a 3rd-person character controller with modular states
   (`Walking`, `Sprinting`, `Climbing`, `Gliding`, `Swimming`, `Sailing`).
2. **Interactive object interface** — a universal `IInteractable` implemented by resource
   nodes, NPCs, loot chests, build sockets, and waystones.
3. **Save/load** — versioned JSON serialisation of building block transforms, world time,
   islander reputation, and inventory state.

Plus the systems those three depend on: vitals, the day/night clock, weather and wind,
biome hazards, factions and reputation tiers, structural stability, relics, and NPC schedules.

## Layout

```
Islebound/
  src/Islebound.Core/     engine-agnostic simulation — no UnityEngine dependency
  src/Islebound.Unity/    thin MonoBehaviour adapters (builds inside Unity only)
  tests/Islebound.Tests/  83 tests, head-less
  samples/Islebound.Demo/ scripted session that prints a play-through and its save file
  build.sh                builds all three and runs the tests
```

The split is the important part. Every rule lives in `Islebound.Core`, which references nothing
but `System`, so the whole simulation compiles and its tests run without an editor, a licence, or
a GPU. `Islebound.Unity` only moves data across the engine boundary.

## Building and testing

```bash
./build.sh          # builds core, tests, and demo; runs the suite
build/…             # outputs land here
mono build/Islebound.Demo.exe   # scripted play-through + save-file dump
```

Requires the Mono C# compiler (`apt-get install mono-mcs`), or set `MCS` to another C# compiler.
All three assemblies build with warnings-as-errors.

## Using it in Unity

Copy `src/Islebound.Core` and `src/Islebound.Unity` under `Assets/`. On the player prefab add a
`CharacterController`, a `UnityEnvironmentProbe`, and an `IsleboundPawn`; wire the camera rig and
an `Animator` if you have one. Input axes expected: `Horizontal`, `Vertical`, and buttons
`Sprint`, `Jump`, `Climb`, `Glide`, `Dive`, `Dismount`, `Interact`.

For an interactable, derive from `InteractableBehaviour` and return a core object from
`CreateInteractable()` — `ResourceNodeBehaviour` is a worked example. Registration, focus, prompts,
and range checks come for free.

The core targets C# 7.3 and avoids `System.Linq` and per-frame allocation in the hot paths, so it
is IL2CPP- and console-friendly.

## How a frame runs

`GameSession.Tick` drives everything in one deliberate order:

```
world → locomotion → survival → interaction
```

The world sets the wind the pawn sails and glides on. The pawn's chosen state determines the
frame's stamina bill and activity level. Survival applies that bill once. Interaction focus is
resolved last, against final positions.

Stamina is **requested**, not spent: states add to `CharacterMotor.StaminaSpendThisFrame` and
`Vitals` applies it once. Biome and buff multipliers therefore land in exactly one place, and two
states can never double-charge the player in a single frame.

## Notes on the design document

A few places where the implementation makes a decision the GDD leaves open. Each is a deliberate
choice, not an omission.

**No `Falling` state.** The GDD lists six pawn states and the implementation has exactly those
six. `Walking` owns airborne ground-locomotion (gravity, air control, jump arcs), which is what
lets the player leap off a cliff and deploy the glider out of the same state — a one-frame
intermediate state would swallow that input.

**Heat and thirst fold into the three shipped vitals.** The prose describes volcanic zones
increasing "heat/thirst decay", but the authoritative data spec carries only health, hunger, and
stamina. Rather than invent a fourth vital the file does not have, `BiomeProfile` expresses the
same pressure through the three that exist: a hot biome burns food faster, taxes stamina
recovery, and chips health while unprotected. Adding a real thirst meter later means extending
that table and `Vitals`, not restructuring anything.

**The 16/8 day/night split is not a constant clock rate.** 16 minutes of day and 8 of night across
a 24-hour in-game arc means daylight (06:00–20:00, 14 hours) and night (10 hours) run at
different hours-per-second. `DayNightCycle` runs two rates and switches at dawn and dusk, so both
the 24-minute total and the 16/8 feel hold exactly.

**Reputation unlocks are re-derived, never trusted.** Loading a save rebuilds every faction unlock
from the reputation score rather than replaying the file's list, so old saves stay valid when
designers retune the ladder between builds.

**Stability is a graph solve, not a per-piece check.** A single new wall can destabilise something
three joints away, which only surfaces in a flood from the ground anchors. Pillars add capacity
back to what they pass along, which is what makes "drop a support under the span" the natural fix
the GDD's weight-bearing rule implies.

## What is stubbed

The core is complete and tested; these are the seams where engine or content work attaches.

- `IEnvironmentProbe` is implemented for Unity via raycasts and for tests via a scriptable fake.
  A UE5 implementation is the same handful of queries.
- Content lives in `SampleContent` as example data. Shipping content belongs in ScriptableObjects
  or data tables — the registries take either.
- Combat, crafting recipes, farming growth, and fast-travel routing are named by the GDD but are
  outside the three technical objectives, so they are not implemented. The hooks they need
  (`DamageSource.Combat`, blueprint unlocks, `WeatherProfile.CropGrowthMultiplier`,
  `WaystoneMonolith.ArrivalPoint`) are in place.

## Test coverage

83 tests, all passing. The suite covers the parts where being wrong is expensive and hard to see
in play: that a full clock cycle is exactly 24 minutes and a large frame delta lands on the same
time as many small ones; that weather is reproducible from a seed; that exhaustion latches with
hysteresis so sprint cannot stutter at an empty bar; that a climb costs more on an overhang than
on a wall; that a boat sails faster downwind than upwind and turns lazily at speed; that focus
picks what the player is looking at rather than what is nearest; that an unsupported span is
refused and a pillar rescues it; that removing a foundation cascades; and that a saved session
reloads to the same state — including a weather forecast that continues identically, which is
what proves the RNG state survived.

Three real bugs surfaced while writing those tests and are fixed: the JSON writer truncated every
number to `float`, quietly corrupting the 32-bit RNG state on save; a buff whose timer stepped
past zero read as "permanent" and never expired; and passive well-fed regeneration out-healed the
cavern hazard, making dark caves harmless to anyone who had eaten.
