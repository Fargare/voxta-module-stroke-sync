# Stroke Sync for Voxta

[日本語](README_ja.md)

[![Install in Voxta](.github/install-in-voxta.svg)](https://portal.voxta.ai/modules/install?repo=Fargare/voxta-module-stroke-sync)
[![Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/U6S32CEPZR)

<img src="Voxta.Modules.StrokeSync/Assets/logo.svg" width="128" alt="Stroke Sync logo">

A [Voxta](https://voxta.ai/) module that moves a stroker (The Handy and others) in step with your chat, through
[Intiface Central](https://intiface.com/central/). It comes with two scenarios that work with any character:

- **Stroker Play with Intiface**: she rides you in the cowgirl position
- **Stroker Play with Intiface (HJ & BJ)**: she kneels in front of you and uses her hand or her mouth

**Adults only.** Do not use this if you are under 18.

## What it does

- The AI picks one of 16 motions (slow, fast, edging...) to match the character's replies, and the device follows
- Buttons in the chat change the motion too, and the character reacts when you press one
- A climax meter, moved by buttons or by what you say. At 100 you come and the device stops. In the cowgirl scenario she
  comes with you; in HJ & BJ the meter is yours alone
- If the device cannot move, the meter window says why

Buttons and the meter come in English, Japanese, German, Spanish, French, Korean, Russian and Simplified Chinese.

## What you need

- Voxta Server 1.13.1 or later, the Full version (Lite cannot install modules from GitHub)
- Intiface Central (free)
- A stroker that Intiface supports, such as The Handy. Devices that only vibrate or rotate do not work

## Setup

1. **Install the module.** Press **Install in Voxta** above, or add `Fargare/voxta-module-stroke-sync` in
   **Add Modules → Module Registries** and install Stroke Sync from there. The scenarios are added to your library.
   Voxta warns that this is third-party code, because it has not reviewed the module
2. **Start Intiface Central**, press **Start Server** and connect your stroker
3. **Turn it on for the character.** Edit the character, open the **Augmentations** tab and add **Stroke Sync**.
   Each character needs this once
4. **Start a new chat** with that character and one of the two scenarios

The chat opens in the **Stage** view by itself, because the meter window shows only there. You can switch to another view
from the chat header. If you close the meter window with its **×**, it comes back when you start a new chat.

To try the chat without moving anything, set **Device** to **Test mode** in the settings of Stroke Sync first.

The device moves slowly to the top when the chat starts. That is the starting position.

## How to play

### Stroker Play with Intiface

The character is straddling you, but you are not inside her yet. That happens when she wants it (the AI reads it from her
reply) or when you press **🍆 Insert**. Then the motion starts. The device going up and down matches her hips rising and
sinking.

| Button | When | What it does |
|---|---|---|
| 🍆 Insert | before insertion | Starts the motion, slowly |
| ⏹ 🐢 🎵 ⚡ 🔥 🌊 ⏳ | after insertion | Stop, slow, steady, fast, intense, waves, edging |
| 💋 Kiss | always | She reacts; the motion stays the same |
| ➕ ➖ Meter | always (➕ not while resting) | Raises or lowers the climax meter |
| 💦 Cum | except while resting | Sets the meter to 100 |
| 🌙 Pull out | while resting after a climax | Back to the start, with the device at the top |

**The meter** also follows what you say, when you say it plainly: "feels good", "I'm close", "wait", "I'm coming". She
reacts as it passes 30, 60 and 80. At 100 you come together and the device rests for a while. After that you can go on,
and she remembers that it is not the first time.

### Stroker Play with Intiface (HJ & BJ)

You sit on a chair and she kneels in front of you, not touching you yet. She starts when she wants to, or when you press
**🖐 Hand** or **👄 Mouth**. The device going up and down matches her strokes: up is the tip, down is the base.

The motion buttons, ➕ ➖ and 💦 work as above. These are different:

| Button | When | What it does |
|---|---|---|
| 🖐 Hand, 👄 Mouth | before she starts | Starts the motion, slowly |
| 🖐 Hand or 👄 Mouth | while she is at it | Switches to the other one at the same pace. She may also switch by herself |
| 🥰 Stroke her hair | always | She reacts; the motion stays the same |
| 🌙 Let go | while resting after a climax | Back to the start, with the device at the top |

Her voice sounds muffled while her mouth is moving on you. When she holds still, and after you come, it is normal.

## Settings

Changes apply to the next chat you open.

| Setting | Default | |
|---|---|---|
| Device | Intiface Central | Test mode moves nothing |
| Language | Automatic | For the buttons and the meter. Automatic follows Windows. The conversation follows the character's language |
| Intiface address | `ws://127.0.0.1:12345` | Under the advanced settings |
| Top speed | 400 | The fastest the device may move, in % of its length per second |
| Pace | 100% | Makes every motion slower or faster |
| Natural variation | 60% | 0 repeats each stroke exactly |
| Stop after silence | 180 s | Stops the device when nothing happens in the chat. 0 turns this off |
| Meter buttons | 10 | What ➕ and ➖ add and take |
| Meter by what you say | 100% | Strength of what you say. At 0, only "I'm coming" counts |
| Rest after a climax | 60 s | How long the device stays still. ➖ ends it early |

Start with a low **Top speed** if you are new to your device.

## If the device does not move

The meter window shows the reason. If you do not see the window, switch to the **Stage** view in the chat header,
or start a new chat if you closed the window with its **×**.

| It says | Do this |
|---|---|
| Stroke Sync is not running | Add Stroke Sync in the character's Augmentations tab, then start a new chat |
| Cannot connect to Intiface | Open Intiface Central and press Start Server |
| No stroker is connected to Intiface | Turn the device on and connect it in Intiface Central |
| Test mode | Set Device to Intiface Central in the settings of Stroke Sync |
| Another chat is using the device | Close this chat and open it again |

After an update of the module, start a new chat.

## When it stops

The device stops and lets go when you close the chat, and stops when you press ⏹, when the meter reaches 100, or when
the chat has been silent for a while. If the connection is lost, the last short move ends by itself and the motion does
not start again until you choose one.

Keep your device's own power button within reach. This is hobby software with no warranty.

## Privacy

The module talks only to Voxta and to the Intiface address in its settings, which is your own PC by default. It sends
nothing anywhere else.

## Development

Needs the .NET SDK in `global.json`, plus Python and Node.js for the scenario.

```
dotnet build Voxta.Modules.StrokeSync
dotnet test tests/Voxta.Modules.StrokeSync.Tests
node --test scenario/scripts/meter.test.mjs scenario/scripts/voice.test.mjs
```

To try a build, add the `Voxta.Modules.StrokeSync` folder under **Module Sources → Local development modules**.

| Where | What |
|---|---|
| `Voxta.Modules.StrokeSync/Assets/actions.json` | The motions |
| `scenario/lang/` | The texts, one file per language |
| `scenario/lang-hand-mouth/` | The texts that differ in HJ & BJ |
| `scenario/scripts/meter.js` | The climax meter |
| `scenario/scripts/voice.js` | The muffled voice in HJ & BJ |
| `scenario/thumbnail*.svg` | The sources of the `.png` beside them, the pictures of the scenarios |
| `scenario/build_scenario.py` | Builds both scenarios |
| `scenario/hand_mouth.py` | What differs in HJ & BJ |
| `scenario/pack.py` | Packs them for the module, with the help of a spare Voxta |

After a change to a scenario or the motions, raise `version` in `module.json`, then run `build_scenario.py`, `pack.py`
and the build, in that order. Voxta only updates a scenario when the version changes.

**Translations:** English, German, Spanish, French, Korean, Russian and Chinese were written by an AI and not checked by native
speakers. Corrections are welcome.

## License

[MIT](LICENSE). Voxta is a trademark of Voxta LLC. This is an unofficial module, not made or endorsed by Voxta, Intiface
or The Handy.
