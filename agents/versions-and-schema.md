# Versions, and changes in the data we receive

Lasting rules. The *schema* is the description of the data: names, types, units. Ours comes from the game's
[SDK](https://github.com/cig-oss/starcitizen-sdk); our copy is in `bridge/proto`, and nearly every property is made from it.
Someone else changes it, when they like. Players should get new data soon, and never lose a dashboard they made.

## The principles

1. **Our promise is our own names, not the source's.** Users rely on the `SCTelemetry.*` names, their type and unit, and
   the plugin's actions. The source may rename; we translate, and the published name stays.
2. **Adding is safe, changing is not.** A new name breaks nobody. One that is removed, renamed, retyped, or keeps its name
   with another unit or meaning breaks someone silently: their dashboard shows nothing, or a wrong value, and no error.
3. **Our version says what our users must do, not what the source did.** Its version number is never copied into ours.
4. **Tolerant when reading, strict when publishing.** Data that is unknown, missing or absurd must not stop the bridge or the
   plugin. What we publish has a known meaning, a type and a unit.
5. **Tolerant also means silent**, so a machine watches for changes. Nobody would notice otherwise.
6. **A machine reports, a person decides.** New data needs a meaning, a place on the page and a test in the game.
7. **Described is not sent.** A field in the schema may never arrive, or arrive differently. A recorded flight is the proof.

## Which version number

| What changes for our users | Number | Example |
|---|---|---|
| Nothing to learn: a fix, or a new schema with no visible effect | last | 0.5.0 to 0.5.1 |
| Something was added: a property, an effect, a view | middle | 0.5.1 to 0.6.0 |
| Something they use is gone or means something else | middle while we are at 0.x, first after 1.0 | 0.6.0 to 0.7.0, 1.4.0 to 2.0.0 |

When several apply, the biggest wins. Before breaking a name, publish the new one beside it for at least one middle version,
and say so in the changelog. This is [Semantic Versioning](https://semver.org/). Before 1.0 it allows any change at any time;
principle 1 holds all the same.

## Keeping the promise of 1.x

From 1.0 to 2.0, three things of the player's must survive an update. What it asks of us:

| What | The rule | On the day of 1.0 |
|---|---|---|
| Property names | None removed, renamed, retyped or given another unit or meaning. To replace one: the new name beside the old, a warning in the changelog, the old one gone in 2.0 at the earliest | Keep the list of names of 1.0, with a test that fails when one is missing |
| Recorded flights | A file of 1.0 or later plays in every 1.x. Fields may be added to a line; `t`, `frame` and the names inside stay | Keep a small file made from the demo, never a player's flight, with a test that plays it |
| Imported profiles | A profile of 1.0 works with the plugin of every 1.x. So a formula or a script may lean only on published names, and those stay | Nothing more: the test of the names covers it |

A value that the game stops sending keeps its name and reads 0 or empty. That is not a break of ours, but it goes in the changelog.
A new profile is an offer: the changelog says what it brings, never that the old one stopped.

## How a schema change is noticed

`.github/workflows/sdk-watch.yml` runs `tools/check_sdk.py` once a day. It compares the newest SDK release with our copy and
opens one issue per release that differs: removed, changed, added, or only the comments. It never updates our copy.
By hand: `python tools/check_sdk.py`. A red run means the check itself failed, for instance because the SDK moved its files.

## Take in a new schema

1. Read the issue, the SDK's release notes, and the comments of what changed: a new unit or meaning shows only there.
   Check that `bridge/RSI-LICENSE.txt` is still their licence.
2. Copy the `.proto` files over `bridge/proto`, unedited. Regenerate `bridge/gen` with `grpc_tools.protoc`.
3. Put the SDK's version in the texts of `tools/gen_fields.py` that name it, and in `release-and-licences.md`. Run the script.
4. Read the diff of `plugin/Fields.g.cs`. **A line that disappears is a broken property**: keep its name, filled from the new data.
5. Give each new value its meaning in `VALUES` (`tools/gen_fields.py`) and, for a new group, a place in `plugin/PropertyPage.cs`.
6. Record a flight and look for the new data before a profile uses it.
7. Choose the version with the table above. Run every command in `AGENTS.md`. Update the changelog and `status.md`.

## Reading the source's data safely

- **Sent once, then only a number.** Some details come only when they change, and the schema asks to keep the last ones. The
  bridge does (`TrackedContract`), so every frame we publish is complete and a late SimHub still gets everything.
- **"No value" has many faces**: absent, 0, an empty text, or the largest number that exists. Look at a recording, then treat
  each face as no value. Never show it as a measure.
- **The demo hides both.** It sends complete, sensible frames. Test with frames shaped like the game's.

## Gaps in what the game sends

Last read on 2027-01-01: SDK sc-5.0.5, same schema and licence as sc-5.0.4. Its fixes are in their own client. One is a wait between attempts that never grew;
ours grows to 10 s.

Reported by other developers in the SDK's issues, not checked by us except where it says so:

| Value | What happens | For us |
|---|---|---|
| All of `vehicle.*` in ground vehicles (Ursa, Greycat MXC) | Never sent, though the player is seated ([21](https://github.com/cig-oss/starcitizen-sdk/issues/21)). Hover bikes do send it | The HUD, the lights and the shakers have nothing of the vehicle to show there |
| `hydrogen_fuel` | 0 with the engines off, though the tank is full ([25](https://github.com/cig-oss/starcitizen-sdk/issues/25)) | The HUD's H2 gauge can read empty on a parked ship. Never build a low fuel alarm on it without testing the engines |
| Quantum `destination` | Not set for some stations ([33](https://github.com/cig-oss/starcitizen-sdk/issues/33)). Another player sees it only for points on the way, such as MIC-L3 | The HUD shows `--` |
| `annunciators.cool` | Always off on an F8C, even with both coolers running. The light in the game's cockpit is wrong too ([47](https://github.com/cig-oss/starcitizen-sdk/issues/47)) | The HUD says COOL OFF, as the cockpit does |
| `flight.settings.*.enabled` | Goes off when the pilot switches the setting off, though the schema says it means "installed". `ifcs_proximity_assist` was never active, and `ifcs_stability` always was ([49](https://github.com/cig-oss/starcitizen-sdk/issues/49)) | The HUD reads `active`, so the assists are right, except PROX and STAB, which can show the wrong state |
| `power.weapons` | Stays on when the whole ship is switched off ([16](https://github.com/cig-oss/starcitizen-sdk/issues/16)) | Do not use it alone to say that the ship is on |
| `flight.state.transformation`, and `vtol` on some ships | Never sent ([20](https://github.com/cig-oss/starcitizen-sdk/issues/20)) | No effect for either yet |
| `radar_altitude` with no ground below | The largest number there is ([24](https://github.com/cig-oss/starcitizen-sdk/issues/24)) | Seen in our recording too, and handled |

## Why, with sources

- The format of the game's data lets an old reader ignore new fields, and warns against changing or reusing a field's number:
  [Protocol Buffers, Updating A Message Type](https://protobuf.dev/programming-guides/proto3/#updating).
- The same page says unknown fields are lost when a frame becomes JSON. Our bridge does that. Tried with an invented field: no
  error, and no trace of it. That is principle 5.
- [Buf](https://buf.build/docs/breaking/) is the usual tool to find breaking schema changes. Not used: one more program to
  install and pin, for a check that says what breaks and not what is new.
