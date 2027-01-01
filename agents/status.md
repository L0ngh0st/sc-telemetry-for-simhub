# Status

What is proven, and how. Update the row when you test something. As of 2027-01-01, version 0.9.0.

## Tested features

What players read on the Build your own tab. It comes from `plugin/Tested.cs`: change both, `tools/check_agents.py` compares them.
Real data means that a recorded flight holds the values and they read right. A person's word is not a recording.
The four recorded flights: a Pisces in flight, a Hull B firing, and a Zeus Mk II twice, its landing gear and a quantum jump that begins with the drive ready.

| Feature | Demo | Real data from the bridge | Confirmed by a person |
|---|---|---|---|
| HUD: normal flight, with speed, G-force and boost | Yes | Yes | In the game |
| HUD: the drawing and colour of your ship | Yes | On 3 ships | Not yet |
| HUD: landing | Yes | The landing gear only | In the game |
| HUD: quantum jump | Yes | All but the charge | In the game |
| HUD: combat, with hits and missile warnings | Yes | Not yet | With the demo |
| HUD: on foot | Yes | Not yet | In the game |
| HUD: spacewalk (EVA) | Yes | Not yet | In the game |
| HUD: low air warning | Yes | Not yet | Not yet |
| HUD: blackout and redout warnings | Yes | Not yet | Not yet |
| HUD: the contract you track | Yes | Not yet | Not yet |
| HUD on a tablet or a phone | Not yet | Not yet | Not yet |
| Ambient lights: all six effects | Yes | The quantum light only | With the demo and a recorded flight |
| Light strip: the G-force gauge | Yes | Yes | With the demo, in SimHub's preview |
| Light matrix: all six warnings | Yes | Not yet | With the demo, in SimHub's preview |
| Bass shakers: G-load and Boost push | Yes | Yes | In the game, on real shakers, with the earlier settings |
| Bass shakers: Landing gear, Quantum launch, Quantum arrival | Yes | Yes | In the game, on real shakers, with the earlier settings |
| Bass shakers: Quantum charging | Yes | Not yet | On speakers. Not felt in the game |
| Bass shakers: the ten other effects | Yes | Speed rumble only | With the demo, on speakers |
| Bass shakers: Gunfire, Stick shaker, Manoeuvre resistance | Yes | Not sent by the game yet | With the demo, on speakers |
| Bass shakers: the test of your lowest pitch | Not yet | Not yet | Not yet |
| Motor shakers: all three effects | Yes | All but the charge | Not yet |
| Replay of a recorded flight | Yes | Yes | In SimHub |
| Live status: what is wrong, and what to do | Yes | Not yet | Not yet |

## The evidence

| Item | State | Evidence |
|---|---|---|
| Plugin loads, demo drives properties | Works | SimHub 9.13.13 |
| Ambient lights: hit, missile, quantum | Works with the demo | Seen on a real strip by the author |
| Ambient lights: explosion | Works on real lights | Author's confirmation with the demo, 2026-12-20 |
| Ambient lights: G-force | Seen on real Hue lamps with the demo, and in SimHub's preview | Not checked with live game data. Its limits (5 to 8 G, -2 to -4 G) are guesses, and whether the game's G-force goes below zero is not known: both need a recorded flight |
| G-force gauge for light strips | The built file's own script run outside SimHub: 11 strip lengths from 1 to 60, from -12 to 12 G, no data, stopped data, and the 1159 frames of a real flight (amber in 359 of them, never red) In SimHub: the file imports, and its preview follows the demo, teal, amber and red | 2026-12-28; 2026-12-29, SimHub 9.13.15. Not checked: any real strip, and G below zero from the game. The limits are guesses |
| Warnings for an 8x8 light matrix | The built file's own scripts run outside SimHub: every picture against the approved drawings, all four sides and none, missing data, stopped data, explosion, no hard blink, and never more than three flashes a second at any speed setting. SimHub's own classes know every field of the file, and its code draws the last effect on top In SimHub: the file imports, and its preview shows all six warnings with the demo. The author sees the strip and the matrix there | 2026-12-29, SimHub 9.13.15. Not checked: any real matrix. Only made-up values: no missile, hit or low air was recorded yet. Whether a parked ship reads as shield down is not known, so that effect starts off. On a recorded jump it would have stayed lit, as navigation mode switches the shields off: it now stays dark there |
| Low air alarm, lights and HUD | Works in SimHub with the demo's frames: amber, then red, then off back in the seat. The light is confirmed on the author's real lamps | SimHub 9.13.14, 2026-12-24. HUD seen in the web view only. Its limits are guesses, and whether the game sends the oxygen and `breathable_atmosphere` out of the ship needs a recorded spacewalk |
| `Stance`, `StanceChange` and `Heartbeat` | Work in SimHub with the demo's frames, and checked by tests | SimHub 9.13.14, 2026-12-24. The author sees the change on foot and on a spacewalk in the live game (2026-12-28). How fast it comes needs a recording |
| HUD, spaceman out of the ship | Seen in SimHub's web view with the demo's frames: on foot, spacewalk, low oxygen, the sweep, back in the ship, an even heartbeat. No formula error in the log | 2026-12-24. Low health, another theme and an older plugin were drawn outside SimHub only. The author saw it on foot and on a spacewalk in the live game (2026-12-28). Not checked: SimHub's own window, a phone, low oxygen in the game. The amber heartbeat is seen in SimHub's web view too. On a screen that draws only about 12 frames a second, the heartbeat line loses some peaks; at 60 it is even. The limits for low oxygen, low health and a high heart rate are guesses |
| `Explosion` value | Works in SimHub: one death frame plays the whole HUD explosion once | Web view, 2026-12-20 |
| Dashboard, HUD | Shipped with five tabs, replaced by one screen (row below). Tabs, clicks, quantum jump, missile, hit, red shift and explosion seen in SimHub's own window, with the real demo and sample flights | Not checked: importing the package through SimHub's button, a phone, the jump flash in motion |
| HUD hit and missile warnings | Work in SimHub with the installed plugin and the demo | 2026-12-20 |
| Manufacturer themes | All seen in the web view. In SimHub the theme follows the ship's class name (tried with Drake and RSI) | The selector is seen in SimHub in the Dashboard row of Start here (0.2.1); its saving is not checked. Class name prefixes are not checked against the live game |
| Ship drawings, 88 models | All drawn and looked at on a sheet. Thirteen seen on the HUD in the web view, with 25 class names checked against the choosing rule | Not checked: the real class names of every ship. Meteor, Clipper, Ironclad, Wolf and Paladin are drawn from angled pictures, so they are looser. Ground vehicles and ships not in the list show their maker's ship |
| Built-in demo with the HUD | Works in SimHub. It keeps running on other SimHub pages: left for the ShakeIt page, it had moved on to the next stage on return. The self-stop after 10 minutes or on live data is checked by tests only | SimHub 9.13.14, 2026-12-23 |
| ShakeIt profile | All 14 effects play with the demo; Speed rumble, Hull hit, Shield hit and Shield drop also with the real bridge code against a stand-in game. They stop with the data | SimHub 9.13.14, 2026-12-22: Live effects graphs, and each effect's exported output. Sound output was off: not felt on real shakers |
| Star Citizen as SimHub's game | Added on the first start without a restart. Running within 0.2 s of the first frame; speed back to 0 within 0.5 s of the last | SimHub 9.13.14, 2026-12-22, through SimHub's web API |
| Bridge | Passes against a fake game server: frames, derived values, passphrase refused, recording | `bridge/test_bridge.py`, 41 tests |
| Bridge as `.exe` | Starts, connects, sends; one copy at a time; a second start opens the running one's window | Against a stand-in game, 2026-12-21 |
| Bridge window and tray | Status lines, passphrase box, log, close choice, tray | Stand-in game; owner tried the window and tray, 2026-12-21 |
| Passphrase in Credential Manager | Saved, read, replaced, removed | Real Credential Manager, 2026-12-21 |
| SimHub starts and stops the bridge | Starts in the tray with SimHub; the Live status card shows it; its button opens the window; SimHub's Exit stops it cleanly | Inside SimHub 9.13.13; Exit checked by the owner, 2026-12-21 |
| Record | Saves frames in time order, without the player's name or server | One real flight, 2026-12-26: 60 s, 1159 frames, no gap over 0.06 s, none of the left-out fields |
| **Live data from the game** | Partly: the author sees the HUD work in flight, for a landing, a quantum jump, on foot and on a spacewalk | 2026-12-26 and 2026-12-28, the author's word, for the HUD. 2026-12-28 and 2026-12-29, a tester with bass shakers ([#53](../../../issues/53)): G-load and Boost push work, the launch, the arrival and the gear are felt, the charge is not. Not yet: low oxygen, hits, missiles; motors and lights with live data |
| Negative G | Unknown | 2026-12-26: 1159 recorded frames show 0.12 to 6.0, never below zero. If the game sends only the strength, the lower half of the G curve and the redout light never react. Needs a recorded hard push with G-safe off |
| One HUD with changing columns, in two sizes | Rules and keys checked by tests; every view of both sizes drawn outside SimHub. The author runs it in SimHub with the demo and says it works | 2026-12-26. The limits (150 m, 150 m/s, 15 s of combat) are guesses. The author saw a landing and a quantum jump in the live game (2026-12-28). Not yet: the actions on a real stick button, a phone, a live fight |
| Blackout and redout on the HUD, slower demo (119 s, one explosion) | Checked by tests, and drawn outside SimHub | 2026-12-26. Installed; the author has not reported on it yet. The G limits are guesses |
| The page and tutorial in German, Spanish, French, Italian | Every text of the tutorial is translated, checked by drawing its sections; every text of the page too | 2026-12-26. The French page seen in SimHub by the author. The language list changing the page, Auto, and the tutorial tab are not checked in SimHub. **No native reader has checked German, Spanish or Italian** |
| Install and Update buttons for the profiles | Clicked in SimHub 9.13.15 with a test build: update of the ambient lights, bass shakers and motor shakers with the earlier copy kept, first install of the speaker preview, HUD imported and updated from 0.8.0, cancel, restart, another game chosen | 2026-12-31, shaker outputs muted. Not checked: another SimHub version, a first install of the lights or the motors, the page in the other languages |
| The test of the lowest pitch, and the effects that follow it | In SimHub 9.13.15 with a test build, by reading the pitch SimHub worked out: eight steps from 60 to 25 Hz at the right moments; at 40 Hz the lowest effect that ships on gives 40 and the others 55 to 65, at 45 Hz 45 and 60 to 70; the choice stays after a restart; the page names another profile, the sound off and the demo as reasons not to start; the 0.9.0 profile is seen as old | 2026-12-31, no sound output set up. Not checked: any sound, any shaker, whether the effects stay easy to tell apart, the page in the other languages |
| 0.9.0 as a player gets it: the release files over 0.8.0 | In SimHub 9.13.15: the plugin starts, the bridge starts with it, Start here names the old profiles, SimHub overwrites them on Yes, and the card goes. The whole demo watched on the HUD, at 1280 x 720 and at a phone's size in a browser, on FULL and on LARGE | 2026-12-31, with the demo. Not checked: a real phone, the lights and the shakers by eye and hand, the game |
| The bridge window in German, Spanish, French, Italian | Every state and the closing question drawn in the four languages: no cut text | 2026-12-26: SimHub started the installed bridge in French. Not checked: native readers |
| What's new on Start here | Drawn outside SimHub; the links of the published releases open | 2026-12-26. Hiding it, its saving, and a first start without it are not checked in SimHub |
| All the properties, on Build your own | Every property in its group, checked by drawing all groups open outside SimHub; its own list compared with the code by check_paths.py | 2026-12-26, in SimHub 9.13.15 with the demo: folds, Expand all, Collapse all, and Now moves |
| Importing the three profiles again over older ones | SimHub asks to overwrite, then shows the light and shaker profiles under our logo. The shaker effects the user had switched on go off again | 2026-12-27, SimHub 9.13.15. A shaker or light output was not tested |
| Our logo for the game in SimHub | The two files are in place after a start | 2026-12-26, seen on Home and in the list of games, SimHub 9.13.15 |
| The What's new card and the language list | In SimHub 9.13.15: hide, show again, English and French, and all are saved | 2026-12-26. German, Spanish and Italian drawn outside SimHub only |
| HUD changes after 0.4.0: spaceman by default, water and food, shield zones, smaller notice | Drawn outside SimHub with the real formulas: no formula error in 9 states. The imported HUD ran the whole demo in SimHub | 2026-12-27, SimHub 9.13.15, demo only |
| Receiver and frame reader | Works in SimHub with the demo: 20 packets a second, none unreadable. Broken packets are refused and counted | SimHub and a test outside it, 2026-12-20 |
| Tutorial tab, its small window, and its links | Outside SimHub, 2027-01-01: all 15 sections drawn, in English, German and French; each link to a page of ours, each stage and each button clicked; the window changes language with its owner. The seven pages rewritten last that day (demo, game, record, own effect, own dashboard, troubleshooting, properties) were drawn in all five languages, then seen in SimHub in English: each page, a fold with a table, a picture and the long formula, two checks followed with the demo, and the links to All the properties and Recorded flight. In SimHub, with the demo: the links to Dash Studio, Arduino, ShakeIt Bass Shakers, ShakeIt Motors, Ambient lights and Start here, from the small window; it stays in front, hides and comes back with SimHub; a stage played and stopped from the text; the folds by mouse and by keyboard | 2027-01-01, SimHub 9.13.15. Not with a screen reader, and only in English. The pictures were taken there the same day |
| Start here page | Seen in SimHub with the HUD row and the theme list | Saving a chosen theme is not checked |
| Contract, objective and progress on the HUD | The bridge now repeats the details the game sends once | 2026-12-28: tests with frames shaped like the game's. Not checked: a tracked contract in the live game |
| Height above ground with no ground below | Shows `--`. A real flight sent 3.4e38 in all its 451 frames, the HUD took it for a height | 2026-12-28: the formula run with that value and with normal heights. Not checked in SimHub or in the live game |
| The 0.6.0 effects: quantum, landing gear, hits and G-load on shakers; G-load, quantum charging and cooldown on motor shakers (called pedal motors until 0.7.0) | The profiles' own formulas run over the demo's frames: charge, half a second of silence, launch, arrival; kick, rumble, kick; shield knock, hull knock and rumble; cooldown fading in 4 s | 2026-12-28, tests and a trace outside SimHub. Not checked: the import in SimHub, sending each effect to its motor, any real motor or shaker, a real jump or a real landing gear. Recorded flights hold neither. The strengths are guesses |
| Speaker preview of the shakers | Imported in SimHub and heard on ordinary speakers with the demo: the author says it sounds right | 2026-12-28. Not checked: small laptop speakers, live game data |
| 0.6.0 in SimHub | Loads with no error in the log; the What's new card reads right in English; the shaker profile imports over the older one, 18 effects in four groups | 2026-12-28, SimHub 9.13.15. Not checked: the card in the other languages, the motor shaker profile |
| A quicker landing gear, and the quantum cooldown lasting to its end (0.7.0) | Unit tests: 2.5 s of rumble at most; the length of the cooldown before, 6 s for the first, a trace until the drive is ready. In SimHub with the demo, the author finds the cooldown good | 2026-12-28, SimHub 9.13.15; the device was not noted. Not checked: a real landing or a real jump, and how long a real cooldown lasts |
| Shakers retuned from a tester's report, and the quantum cooldown in the game (0.9.0) | A tester's two recorded flights (Zeus Mk II) through the plugin's own effect code: cooldown for the whole 9.8 s, one arrival, the last gear kick 0.36 s earlier the second time. The version before gave no cooldown at all on the same flight. The tester felt the settings of 0.6.0 on real shakers. In SimHub, both flights replayed with the new speaker preview and light profiles: the author says the sounds and the lights work | 2026-12-29, outside SimHub, unit tests, and SimHub 9.13.15. Not checked: the new settings on any shaker or motor, another ship, and the quantum charge, which the tester did not feel: the recording begins with the drive ready |
| The HUD's early stops, and its colour from the plugin (0.7.0) | Old and new formulas run side by side over the whole demo, in the 8 themes: same values on every item shown. In SimHub: no error in the log, and the author says the HUD looks the same | 2026-12-28, SimHub 9.13.15. Not checked: a tablet or phone, live game data, or how much lighter SimHub itself gets |
| Replay of a recorded flight, on the Demo tab | A real flight of 60 s played through the plugin's own sender: 1159 frames of 1159 arrive, the same to the byte, never more than 20 ms off their time. Cut, broken and huge files are refused or played up to the cut. In SimHub, two real flights: the window that chooses the file, the time, Stop, Play again and the end work, and the HUD shows the flight's own values. The author heard the shaker effects of a quantum jump at the launch and at the arrival, and saw the lights work | 2026-12-28, tests; 2026-12-29, SimHub 9.13.15, the quantum light only |
| The Recorded flight page: cursor and one line per effect | Two real flights: a jump at 3.7 s and its arrival at 66.0 s are where the author heard them. In SimHub: the two pages, the cursor, the bars and the end. A test finds each effect in all four profiles | 2026-12-29, SimHub 9.13.15 |
| Play a recorded flight from a chosen moment | Click or drag on a bar. Tests: it starts 0.5 s before, forward and back, after a silence, at its own pace, and the end can be chosen | 2026-12-29, tests of the sender; the click and the drag, in SimHub 9.13.15 |
| Why an effect is silent, its value and limit, and a part that repeats | Tests: a value never sent differs from one at zero, the limit shown is where the bar starts (speed, G-load), a curve of an hour keeps its spikes, a part repeats, also at the very end, and a shield that navigation mode switches off is not called a limit never reached. The page built again keeps the part that repeats, checked outside SimHub | 2026-12-29, tests; in SimHub 9.13.15 on a real flight: both reasons, the curve, Loop this effect, Gunfire never sent, a loop with a chosen start and end. Not checked: the strength of an effect that is on |
| On or off beside each effect of a recorded flight | Reads the profile SimHub has loaded. The names are tested against the four profiles. In SimHub, with the speaker preview and the lights loaded: Shield drop off, both quantum shaker effects and the quantum light on, as in the saved settings | 2026-12-29, SimHub 9.13.15. Not checked: the motor shakers profile, a mute, or another SimHub version |
| The lighter Recorded flight page: player strip, only the effects that play, the panel under the list | Asked for by the author, who found the first page heavy and wordy, and chose the layout on a drawing. In SimHub, on a real flight: the player, the titles, the folded effects, the panel, a drag along the time, Stop then Play from the cursor, Loop start and Loop end, Loop this effect. The end of the flight no longer moves the list: its message comes under the effects. The author judged the look right | 2026-12-29, SimHub 9.13.15; the loop buttons by keyboard, not by mouse |
| Light strip and light matrix in the demo and on the Recorded flight page | Tests: every effect of both files has its line, the hull and shield hits are told apart, and the demo names the matrix only where it reacts. The pages drawn outside SimHub, with two real flights The stage cards seen in SimHub | 2026-12-29, SimHub 9.13.15. The lines and the switches of an Arduino's profiles seen on the Recorded flight page. Not checked: a real strip or matrix. One on another device cannot be read, and the page says so |
| The sample flight on the Recorded flight page | Tests: the whole demo at its own pace, from any moment, and all the effects of the five profiles play in it. In SimHub: it plays to its end, its label says SAMPLE, NOT LIVE, a click on a bar moves it, and a looped effect plays while another SimHub page is open. A loop repeats, and each output has its tab: the longest list and its result fit a full-screen window | 2026-12-29, SimHub 9.13.15 |
| 0.8.0 from its own zip | In SimHub: the plugin and the new bridge program start, no error in the log, the demo plays its quantum jump, the news, Demo, Live status and Build your own show, the shaker profiles load | 2026-12-29, SimHub 9.13.15. Not checked: the game |
| Start here says which profiles to import again | Tests: the shipped effect of 0.7.0 is old, none of this version is, and a changed one never is. In SimHub 9.13.15: it named the HUD and the bass shakers, both old, and not the lights, which were current. After the import of the bass shakers, it named only the HUD | 2026-12-29 |
| The best shaker effects ship on | Tests: exactly the chosen ones are on, in the three profiles, all at low gain, and the ids are those of 0.7.0. In SimHub: it offers to overwrite the older copy under the new name, for both bass shaker profiles, and the motor shakers import beside the player's own profile. The author heard the new speaker preview play. Not checked: on real shakers or motors | 2026-12-29, tests; SimHub 9.13.15 |
| Shield drop silent in navigation mode | Tests of the page's rule, and the new formula run in SimHub's own NCalc: 0 in navigation mode, as before elsewhere | 2026-12-29. Not felt in a real jump |
| Live status names the problem and what to do | Every message checked by tests. The bridge's own code reconnects to a stand-in game that restarts. In SimHub, with the bridge built as an `.exe`: game not running, demo, recorded flight, bridge stopped, bridge started again from the page, and values that clear when a flight stops | 2026-12-28, tests; 2026-12-29, SimHub 9.13.15. Not checked: against the real game: what it answers in its menus, while it loads, or with Game Telemetry off |
| Live status when SimHub is set to another game | A test of the message: it comes with live data only, after the demo's and the recording's own | 2026-12-29. Not seen in SimHub or in the game |
| Quantum charge while the game says IDLE, and a landing gear that rumbles until its last kick (0.9.0) | Unit tests. In SimHub, with stand-in frames that repeat what a tester read in the game: the charge follows the spool from 0 to 1, then 0; no silence between the two kicks; the second time, the last kick comes 1.3 s earlier going down and 0.4 s going up | 2026-12-30, tests; SimHub 9.13.15. Not checked: the real game, any shaker, motor or light, and the 1.4 s going down on another ship than the tester's Zeus Mk II |
| The tutorial's landing gear formula, for a player who sets the last kick by hand | In SimHub, with the plugin of 0.8.0 and stand-in frames: down, the last kick starts 3.3 to 3.4 s after the first for 3300; up, 4.3 to 4.4 s for 4300, twice each, the first movement included | 2026-12-30, SimHub 9.13.15. Not checked: the real game or a shaker |
| HUD: one warning sign, the number of a weak shield side, a wider shield ring, the smallest texts (0.9.0) | Drawn outside SimHub with the real formulas: no formula error in 12 states, on both pages. In SimHub's web view, with stand-in frames and the demo: no error in its log. The themes and the warning colours run through a red-green colour blindness simulation | 2026-12-31. Not checked: a real phone, a colour-blind player, SimHub's own window, the live game |
| The daily look at the game's SDK | Finds sc-5.0.5 equal to our copy, and reports invented changes | 2026-12-28, run by hand. Not checked: the daily run and its issue on GitHub |

## Known issues

- **Gunfire, Stick shaker and Manoeuvre resistance play in the demo only.** `force_feedback` never came in four recorded flights,
  3498 frames, one of them with guns firing. It is in the schema; the page and the tutorial say so ([#53](../../../issues/53)).
- **The hull-low limit (0.40) is a guess**, set by `SC_HULL_LOW` in the bridge.
- **`downed` lasts one frame**, in the demo as from the bridge: the Downed shaker is a short jolt. Hull hit, Shield hit and
  Dead ride the plugin's timed `Hit` and `Explosion` instead; Dead also plays when the hull reaches zero. Not felt yet.

## What 1.0 promises

1.0 says "this works in the game", not "this has every feature". It ships when each row of the first group is confirmed in the real game, by a person who saw or felt it.
A recorded flight helps to set limits and to tune; the demo proves nothing here.

| Group | What is in it | In 1.0 |
|---|---|---|
| **Proven** | The HUD: flight, landing, quantum jump, combat, on foot, spacewalk, low air, blackout. Ambient lights: all six effects. Bass shakers: the ten effects that ship on. Live status | Every row must say "In the game" |
| **Shipped, marked "not proven yet"** | Light strip, light matrix, motor shakers, the shaker effects that ship off, the HUD on a tablet or a phone, the contract line | Does not hold 1.0 back: it needs a device or a moment that nobody has reported yet |
| **Waits for the game** | Gunfire, Stick shaker, Manoeuvre resistance | The game does not send their data. The page says so |
| **After 1.0** | Motion platforms ([#10](../../../issues/10)), field candidates in `docs/design/MOTION_SOURCES.md` | 1.1 |

**What will not break in 1.x** (decided by the author, 2026-12-31; the players' words are in the [README](../README.md#what-will-not-break-after-10)): the property names,
the flights recorded with 1.0 or later, and the profiles already imported. How we keep it: [versions](versions-and-schema.md#keeping-the-promise-of-1x).

The setup guide on Start here ([#7](../../../issues/7)) comes after 1.0: 0.9.0 proves what exists, and a new guide would be one more thing to prove.

Version 0.9.0 is the one that gets proven. After it, one small version, 0.10.0, with two additions (decided by the author, 2026-12-31): the profiles installed from our
page ([#91](../../../issues/91)), and the lowest pitch a player can feel ([#90](../../../issues/90)), which only testers with real shakers can prove. Then fixes only until 1.0.

## Next

1. Fly the [test flight](../docs/TEST_FLIGHT.md): it goes through the rows of the first group that still say Not yet.
2. Set the guessed limits from it: low hull ([#3](../../../issues/3)), blackout and redout.
3. Fill the table above, then close [#2](../../../issues/2).
