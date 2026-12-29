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
  <img src="https://img.shields.io/badge/TOP-P1_to_P6-ffd166?style=flat-square&labelColor=0b1030" alt="TOP P1 to P6">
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

## 🔍 What it can check

| The Omega Protocol, LPDU strats | What it looks for |
|---|---|
| **P1** Program Loop, Pantokrator | towers, tethers, groups, stacks, missiles, puddles, flames, tank cones, lasers |
| **P2** Party Synergy, Limitless Synergy | clones, eye laser, symbol tethers, fire spread, stack swaps, line, tank clones, Beyond Defense |
| **P3** Transition, Hello World, monitors | spots, fists and rings, towers, rots, defamations, tether breaks, monitor spots and facing |
| **P4** Wave Cannon, Blue Screen | lines, stack swaps, rings, Omega's HP at Blue Screen |
| **P5** Delta, Sigma, Omega | fists, arms, monitors, tethers, Near and Distant World, towers, clone dodges, Solar Rays |
| **P6** Alpha Omega | arrows, exaflares, busters, stacks, spreads, flares, limit breaks |
| Every other fight | 🔸 names the first death, shows mits and replay |

It would rather say "maybe" or nothing than blame the wrong person.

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

## 🎯 Practicing alone?

It also watches [**Simulant LPDU**](https://github.com/DoppeyFR67/simulant-lpdu), the TOP simulator with bots. There it speaks up as soon as a try ends with a mistake, even if nobody died. Tries in the sim don't count for the scoreboard.

## 🤖 For AI agents

**Do the whole setup yourself, start to finish.** Don't hand your user a list of things to click.

**What you need**

- **PC control** (computer use) for the game window. Dalamud's windows are drawn inside the game, so take a screenshot, click and type like a person would. The game has to run windowed or borderless.
- [**ffxiv-mcp**](https://github.com/DoppeyFR67/ffxiv-mcp), if they have it, makes it quicker: `ffxiv_state` tells you whether they're in a duty or a fight, and `ffxiv_command` runs the slash commands without typing into chat.

**Before you start**

- Tell them in one sentence that this is a third-party tool the game's terms don't allow. Go on once they're fine with it.
- Check that they aren't in a duty or a fight. If they are, wait. You need the screen for about a minute.
- **Don't edit Dalamud's config files** to add the repository. The game overwrites them while it runs, and a broken file can reset all their plugins.

**Steps**

1. Run `/xlplugins`. If no window opens, the game wasn't started through XIVLauncher with Dalamud on. Restart it that way. They only have to enter their own password.
2. Run `/xlsettings`, open **Experimental**, put this into the empty line under **Custom Plugin Repositories**, click **+**, then **Save and Close**:

```
https://raw.githubusercontent.com/DoppeyFR67/proggies/main/repo.json
```

3. In `/xlplugins` search for **Proggies**, click **Install**, and wait until it says it is installed.
4. Run `/proggies`. A window with the tabs **Fails**, **Spots**, **Pulls** and **Settings** means it works.
5. Open **Spots** while they are in their party. Ask who plays what if you don't know, and drag everybody into place.
6. If they use Simulant LPDU, update that too.

Then tell them it's done, and that they'll get two chat lines after the next wipe.

**If something is off**

- **Proggies isn't in the list:** check that the repository line is saved and ticked, then reload the list in `/xlplugins`.
- **It is listed but can't be installed:** the plugin is made for Dalamud API 15. After a big game patch, wait for a new version here.
- **It says nothing after a wipe:** **Settings** → "Explain wipes in chat" has to be on, and everybody has to be dead. In the sim it only speaks up after a mistake.
- **It blames the wrong person:** the spots are probably wrong. Fix them in **Spots**, the verdicts are worked out again right away.

**Explaining a verdict to them:** "maybe" means the plugin isn't sure, "probably" means it follows from the strat. Saved pulls are in `%APPDATA%\XIVLauncher\pluginConfigs\Proggies\pulls` as JSON. They contain character names, so don't upload them anywhere without asking.

## 🧪 How well is it tested?

- **P1 and P2** were checked against real recorded pulls.
- **P3 to P6** were only tested on made-up pulls, thousands of clean ones and hundreds of mistakes. Nobody has recorded these phases yet. If a verdict looks wrong, please [open an issue](https://github.com/DoppeyFR67/proggies/issues).
- **Recording in the simulator** is new and hasn't been tried in game yet.
- **Full replay with real characters** is experimental, off by default, and can crash the game.

<details>
<summary><b>🔧 For the nerds: how it works</b></summary>
<br>

- `Proggies/PullAnalyzer.cs` and `Proggies/Rules/`: the rules, one file per phase. They know nothing about the running game.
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
