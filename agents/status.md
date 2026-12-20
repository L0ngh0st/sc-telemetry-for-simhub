# Status

What is proven, and how. Update the row when you test something. As of 2026-12-20.

| Item | State | Evidence |
|---|---|---|
| Plugin loads, demo drives properties | Works | SimHub 9.13.13 |
| Ambient lights: hit, missile, quantum | Works with the demo | Seen on a real strip by the author |
| Ambient lights: explosion | Works on real lights | Author's confirmation with the demo, 2026-12-20 |
| `Explosion` value | Works in SimHub: one death frame plays the whole HUD explosion once | Web view, 2026-12-20 |
| Dashboard, HUD | Shipped. All five tabs, tab clicks, quantum jump, missile, hit, red shift and explosion seen in SimHub's own window, with the real demo and sample flights | Not checked: importing the package through SimHub's button, a phone, the jump flash in motion |
| HUD hit and missile warnings | Work in SimHub with the installed plugin and the demo | 2026-12-20 |
| Manufacturer themes | All seen in the web view. In SimHub the theme follows the ship's class name (tried with Drake and RSI) | The selector on the Start here page and its saving are not seen. Class name prefixes are not checked against the live game |
| Ship drawings, 88 models | All drawn and looked at on a sheet. Thirteen seen on the HUD in the web view, with 25 class names checked against the choosing rule | Not checked: the real class names of every ship. Meteor, Clipper, Ironclad, Wolf and Paladin are drawn from angled pictures, so they are looser. Ground vehicles and ships not in the list show their maker's ship |
| Built-in demo with the HUD | Works in SimHub. The demo stops when its page is left | 2026-12-20 |
| ShakeIt profile | Imports. Effects not felt yet | In SimHub's profile list |
| Bridge | Passes against a fake game server | `bridge/test_bridge.py` |
| **Live data from the game** | **Not tested** | None |
| Receiver and frame reader | Works in SimHub with the demo: 20 packets a second, none unreadable. Broken packets are refused and counted | SimHub and a test outside it, 2026-12-20 |
| Tutorial tab and logo | All 13 sections open. Introduction and Ambient lights seen in SimHub | The Copy links and the menu icon are not checked |
| Start here page | Seen in SimHub with the HUD row and the theme list | Saving a chosen theme is not checked |

## Known issues

- **A warning can stay on after the feed stops.** The plugin keeps the last frame. Only quantum values are cleared
  when the feed is lost (`IsQuantum` in `SCTelemetry.cs`), so a hit or missile warning can stick.
- **"Shield drop" in ShakeIt reads full strength with no data**, because a missing shield reads 0. It ships off.
- **The hull-low limit (0.40) is a guess**, set by `SC_HULL_LOW` in the bridge.
- **`dead` and `downed` last one frame** from the bridge, but 2.5 s in the demo. Effects will feel different in game.

## Next

1. Record one real flight through the bridge.
2. Set thresholds and gains from that recording.
3. Motion platforms: field candidates are in `docs/design/MOTION_SOURCES.md`.
