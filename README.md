<p align="center">
  <img src="assets/banner.svg" alt="Proggies. Who wiped us this time?" width="100%">
</p>

<p align="center">
  <a href="#-get-it-running"><img src="https://img.shields.io/badge/GET_IT_RUNNING-ff6fa8?style=for-the-badge" alt="Get it running"></a>
  <a href="https://github.com/DoppeyFR67/proggies/releases/latest"><img src="https://img.shields.io/github/v/release/DoppeyFR67/proggies?style=for-the-badge&color=8be36b&labelColor=0b1030&label=version" alt="Latest version"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-ffd166?style=for-the-badge&labelColor=0b1030" alt="MIT license"></a>
  <a href="https://github.com/DoppeyFR67/proggies/stargazers"><img src="https://img.shields.io/github/stars/DoppeyFR67/proggies?style=for-the-badge&color=64f4e4&labelColor=0b1030" alt="Stars"></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/FFXIV-plugin-7a4bff?style=flat-square&labelColor=0b1030" alt="FFXIV plugin">
  <img src="https://img.shields.io/badge/Dalamud-API_15-ff6fa8?style=flat-square&labelColor=0b1030" alt="Dalamud API 15">
  <img src="https://img.shields.io/badge/TOP-P1_+_P2_tethers-ffd166?style=flat-square&labelColor=0b1030" alt="TOP P1 and P2 tethers">
  <img src="https://img.shields.io/badge/strats-LPDU-64f4e4?style=flat-square&labelColor=0b1030" alt="LPDU strats">
  <img src="https://img.shields.io/badge/uploads-nothing-8be36b?style=flat-square&labelColor=0b1030" alt="Uploads nothing">
</p>

<h3 align="center">Eight people dead. One of them knows why. Now you do too. 🔎💀</h3>

<p align="center">
  After a wipe, Proggies puts two short lines in your chat:<br>
  <b>what went wrong, and what to do about it.</b> Only you can see them.
</p>

<p align="center">
  <img src="assets/demo.svg" alt="Example: your symbol tether is 29 yalms long. Proggies says so in chat and tells you to stand 6 yalms further in. On the next pull it is 23 yalms and fine." width="760">
</p>

## 🔥 What it does

<table>
  <tr>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-verdict.svg" width="150" alt="Who did it"><br><b>Finds the culprit</b><br>Who missed the tower, who took whose tether, whose missile hit the group.</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-fix.svg" width="150" alt="Fix this"><br><b>Tells you the fix</b><br>Real numbers: "stand 6y further in". Or simply "Not on you".</td>
    <td align="center" valign="top" width="33%"><img src="assets/sticker-board.svg" width="150" alt="3x tonight"><br><b>Keeps score</b><br>Who does what, and how often. "3x tonight" hits different.</td>
  </tr>
  <tr>
    <td align="center" valign="top"><img src="assets/sticker-replay.svg" width="150" alt="Replay"><br><b>Plays it again</b><br>Watch the pull from above, still in the instance, with the exact areas of the attacks.</td>
    <td align="center" valign="top"><img src="assets/sticker-mits.svg" width="150" alt="Mits left"><br><b>Counts your mits</b><br>What was up at each death, and which raidwide mits were still ready.</td>
    <td align="center" valign="top"><img src="assets/sticker-private.svg" width="150" alt="Only you"><br><b>Keeps it quiet</b><br>Nobody else sees a thing. Nothing gets uploaded.</td>
  </tr>
</table>

## 💬 It says things like

> 🔴 **P2 SYMBOLS | YOUR tether with Mia was 29y, needs 20 to 26y**<br>
> 🟡 **FIX: stand 6y further in towards the line between middle and eye**

> 🔴 **LOOP 4/4 | Max didn't take YOUR tether (3x tonight)**<br>
> 🟢 **Not on you**

## 🎯 What it can check

| Mechanic in The Omega Protocol, LPDU strats | |
|---|---|
| P1 Program Loop: towers, tethers | ✅ |
| P1 Pantokrator: groups, stacks, missiles, puddles, flames, tank cones, lasers | ✅ |
| P2 Party Synergy: distance of the symbol tethers, fire spread | ✅ |
| Anything else, and every other fight | 🔸 names the first death, shows mits and replay |

**The P2 tethers in short.** You are tied to the player with your symbol. It counts twice: when the fire spread lands and again when the stacks land.

- **MID:** 20 to 26 yalms apart.
- **FAR:** more than 35 yalms apart, so both of you at the wall, right across from each other.
- **Wrong distance:** about ten times the damage. That's a death.

## 🚀 Get it running

**You need:** FFXIV with [XIVLauncher](https://goatcorp.github.io/) and Dalamud.

1. In game, type `/xlsettings` and open **Experimental**.
2. Under **Custom Plugin Repositories**, paste this into the empty line, click **+**, then **Save and Close**:

```
https://raw.githubusercontent.com/DoppeyFR67/proggies/main/repo.json
```

3. Type `/xlplugins`, search for **Proggies** and click **Install**.
4. Type `/proggies`, open **Spots** and check who plays what. Drag players if it guessed wrong.

That's it. Go wipe. 💀 New versions show up in `/xlplugins`.

> [!WARNING]
> Third-party tools are against the FFXIV terms of service. Use it at your own risk, and don't use it to be mean to people in chat.

## 🤖 Practicing alone?

It also watches [**Simulant LPDU**](https://github.com/DoppeyFR67/simulant-lpdu), the TOP simulator with bots. There it speaks up as soon as a try ends with a mistake, even if nobody died. Tries in the sim don't count for the scoreboard.

## 🧑‍💻 For AI agents

You are setting this up for your user, on their PC. Steps marked 🧑 happen inside the game, so tell them what to click and wait.

**Rules**

- Tell them first, in one sentence, that this is a third-party tool the game's terms don't allow. Go on only if they're fine with that.
- **Don't edit Dalamud's config files** to add the repository. The game overwrites them while it runs, and a broken file can reset all their plugins.
- Don't interrupt them in a duty. Installing takes a minute between pulls or in town.

**Steps**

1. They need the game started through XIVLauncher with Dalamud on. 🧑 `/xlplugins` opening a window proves it.
2. 🧑 They follow steps 1 to 4 of [Get it running](#-get-it-running). Give them the repository link as one line to copy.
3. 🧑 Check: `/proggies` opens a window with the tabs **Fails**, **Spots**, **Pulls** and **Settings**.
4. If they use Simulant LPDU, bring it to version 0.6.2.2 or newer. Its own chat messages explain the P2 tethers from there on.

**If something is off**

- **Proggies isn't in the list:** check that the repository line is saved and ticked, then reload the list in `/xlplugins`.
- **It is listed but can't be installed:** the plugin is made for Dalamud API 15. After a big game patch, wait for a new version here.
- **It says nothing after a wipe:** **Settings** → "Explain wipes in chat" has to be on, and everybody has to be dead. In the sim it only speaks up after a mistake.
- **It blames the wrong person in P1:** the spots are wrong. Fix them in **Spots**, the verdicts are worked out again right away.

**Explaining a verdict to them:** "maybe" means the plugin isn't sure, "probably" means it follows from the strat. Saved pulls are in `%APPDATA%\XIVLauncher\pluginConfigs\Proggies\pulls` as JSON. They contain character names, so don't upload them anywhere without asking.

## 🧪 How well is it tested?

- **P1** has been in use in real prog.
- **P2 tethers** are new. They were checked against 8 recorded pulls: every pair it calls wrong really took the extra damage or was already dead.
- **Recording in the simulator** is new and hasn't been tried in game yet.
- **Full replay with real characters** is experimental, off by default, and can crash the game.

<details>
<summary><b>🔧 For the nerds: how it works</b></summary>
<br>

- `Proggies/PullAnalyzer.cs`: the rules. Knows nothing about the running game.
- `Proggies/PullRecorder.cs`: records boss attacks, positions, HP, deaths and raises. Read only.
- `Proggies/Replay.cs`, `ReplayView.cs`, `Stage.cs`: the replays.
- `Proggies/Remote.cs`: the IPC call `Proggies.Call(what, json)` for other plugins.

```
git clone https://github.com/DoppeyFR67/proggies
cd proggies
dotnet build Proggies -c Release
dotnet run --project tests
```

You need the .NET 10 SDK and an installed Dalamud. Add `-- FOLDER` to the last line to run the rules over your own saved pulls. For a dev build, add `Proggies/bin/Release/Proggies.dll` under `/xlsettings` → Experimental → Dev Plugin Locations.

Pulls are saved on your PC only, the last 200 of them.

</details>

---

<p align="center">
  <b>Did it just prove it wasn't you? Drop a ⭐</b><br>
  <sub><a href="LICENSE">MIT</a> licensed, attack shapes from <a href="THIRD-PARTY.md">BossMod</a>. FINAL FANTASY XIV is a trademark of Square Enix. Not affiliated with Square Enix or LPDU. All art here is original.</sub>
</p>
