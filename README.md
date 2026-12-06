<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="src/DbdCallouts.App/Assets/DBDMap-light.png">
    <img src="src/DbdCallouts.App/Assets/DBDMap.png" width="104" alt="DBDMap logo">
  </picture>
</p>

<h1 align="center">DBDMap</h1>

<p align="center">
  <b>Callout and clock maps for Dead by Daylight, on screen the moment your match starts.</b><br>
  Made for competitive play and experienced squads.
</p>

<p align="center">
  <a href="https://github.com/Genesiith/DBDMap/releases/latest"><img src="https://img.shields.io/github/v/release/Genesiith/DBDMap?style=flat-square&label=release&color=b3141f" alt="Latest release"></a>
  <a href="https://github.com/Genesiith/DBDMap/releases"><img src="https://img.shields.io/github/downloads/Genesiith/DBDMap/total?style=flat-square&label=downloads&color=2d2d33" alt="Total downloads"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2d2d33?style=flat-square" alt="Windows 10 and 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2d2d33?style=flat-square" alt="MIT License"></a>
</p>

<p align="center">
  <a href="https://github.com/Genesiith/DBDMap/releases/latest"><img src="https://img.shields.io/github/v/release/Genesiith/DBDMap?style=for-the-badge&label=Download&color=b3141f" height="40" alt="Download the latest version"></a><br>
  <sub>Free. Windows 10 / 11, 64-bit. No installer, no account.</sub>
</p>

<br>

<p align="center">
  <img src="docs/images/reveal.gif" width="860" alt="The Ironworks of Misery callout map appears during the match intro, then slides into the corner"><br>
  <sub>The intro says Ironworks of Misery, so DBDMap puts its callout map in the corner. You don't press anything.</sub>
</p>

## How it works

1. **Queue up as usual.** DBDMap waits in the notification area and does nothing while the game is closed or in the background.
2. **It reads the map name.** When the match intro (or the Tab menu) shows the map name, DBDMap reads it with the OCR built into Windows.
3. **The callout map appears.** The matching map slides into a corner of your screen, in the style you picked.
4. **It goes away on its own.** The map hides at the end of the match. Don't want it this match? `Alt+M` turns it off.

## Six callout styles

<p align="center">
  <img src="docs/images/styles.png" width="820" alt="Coal Tower in the six included callout styles"><br>
  <sub>Coal Tower in each included pack. Plain backgrounds are removed so only the map is drawn over the game.</sub>
</p>

Pick the one your squad uses in Settings: **Hens333**, **KaiserAleex**, **StanleyWav**, **EagerFace**, **SamoelColt** or **DbD League**.
If a map is missing from your pack, DBDMap falls back to the most complete pack instead of showing nothing.

## Features

| Feature | What it does |
|---|---|
| **Automatic detection** | Shows the right map at the start of each match, hides it at the end. |
| **Search** | `Alt+S` brings up the search in the DBDMap window: type a map or realm name, press Enter. |
| **Floors and variants** | `Alt+V` cycles through floors and versions (Hawkins, RPD, Badham...). |
| **Your layout** | Size, position and opacity are yours: `Alt+E`, then drag, resize, and use the mouse wheel for opacity. |
| **On or off in one key** | `Alt+M`, or Map on screen in the DBDMap window: the map stops showing up by itself until you turn it back on. |
| **Honest about new maps** | A new chapter it doesn't know yet? It tells you which map instead of staying silent, and lets you know when an update is out. |
| **Lightweight** | Nothing runs while the game is closed or in the background. |
| **Two languages** | English and French interface. |
| **Your colours** | Black, white, gradient or glass background (Windows 11), six accent colours, and a Christmas theme with falling snow in December. |
| **Your stats** | The maps you played most, counted on your PC only. They stay when you update DBDMap. |

<p align="center">
  <img src="docs/images/app.png" width="820" alt="DBDMap settings and map search"><br>
  <sub>Settings and the map search.</sub>
</p>

## Install

1. Download `DBDMap-vX.Y.Z-win-x64.zip` from the [latest release](https://github.com/Genesiith/DBDMap/releases/latest).
2. Unzip it anywhere, for example in `Documents\DBDMap`. Keep `DBDMap.exe` and the `maps` folder together.
3. Run `DBDMap.exe`. The welcome page asks for your language and the language of your game.
4. In Dead by Daylight, set Display mode to **Borderless windowed**.

Requirements: Windows 10 (version 2004 or later) or Windows 11, 64-bit. Nothing else to install.
Works with the Steam, Epic Games and Microsoft Store / Xbox versions of the game.

To uninstall, open Settings > Application > **Uninstall DBDMap**, or uninstall it from Windows' installed apps.
It happens inside the DBDMap window: DBDMap removes its shortcut, Start with Windows and its files, and asks whether
to keep your settings and stats.

DBDMap updates itself: new versions download in the background and install by themselves, never during a match
(Settings > Application > Update automatically). Only what changed is downloaded. Your settings and stats are in
`%AppData%\DBDMap` and are kept. Versions before 1.3.0 have to be replaced by hand once: replace `DBDMap.exe` and the
`maps` folder with the new ones.

## Shortcuts

| Action | Default |
|---|---|
| Map on screen (show / hide) | `Alt+M` |
| Search a map | `Alt+S` |
| Next floor / version | `Alt+V` |
| Move / resize the map (mouse wheel for opacity) | `Alt+E` |
| Detect again | `Alt+D` |

Every shortcut can be changed in Settings > Shortcuts. DBDMap opens in its own window, with the map status, the
Map on screen switch and the search. Closing that window keeps DBDMap running near the clock: click its icon to open the
window again, right click for the menu.

## Fair play and anti-cheat

DBDMap never touches the game process.

| DBDMap does not | DBDMap only |
|---|---|
| read or write the game's memory | captures small areas of the screen, like OBS does |
| inject anything or hook DirectX | reads them with the OCR built into Windows |
| draw inside the game window | draws in its own always-on-top window |
| send keys or clicks to the game | listens to its own global hotkeys |
| read the game's files or network traffic | checks the game's process name, to know when it is running |

It shows the same callout maps players already keep on a second screen or a sheet of paper, just in a corner of
the first one.

## FAQ

<details>
<summary><b>Windows says "Windows protected your PC". Is it safe?</b></summary>
<br>

The exe isn't code-signed yet, so SmartScreen warns about it the first time. Click **More info**, then
**Run anyway**. Release builds are made by GitHub Actions from the source code in this repository, without
obfuscation. Code signing is on the way (see [Code signing](#code-signing)).
</details>

<details>
<summary><b>The map doesn't show up over the game.</b></summary>
<br>

Set Dead by Daylight's Display mode to **Borderless windowed**. Nothing can be drawn over exclusive fullscreen.
If the game runs on another monitor, pick it in Settings > In game. `Alt+D` asks DBDMap to look again.
</details>

<details>
<summary><b>My game isn't in English or French.</b></summary>
<br>

Automatic detection reads the map names the game shows, and it knows them in **English** and **French**. With any
other game language (Russian, German, Spanish...) choose "Other" on the first launch, or turn off detection in
Settings, and open maps with the search (`Alt+S`).
</details>

<details>
<summary><b>I play Killer too.</b></summary>
<br>

Press `Alt+M` before your Killer games (or turn off Map on screen in the DBDMap window): the map stops showing up
by itself, and `Alt+S` still works if you want one. Press `Alt+M` again when you go back to Survivor. DBDMap always
starts with the map on.
</details>

<details>
<summary><b>Does DBDMap collect anything?</b></summary>
<br>

No account, no telemetry, no personal data. At startup it asks GitHub for the latest version number (a single
request to api.github.com, which you can turn off in Settings > Application). Screen captures stay in memory and
are only saved to disk when you turn on Debug mode.
</details>

## Feedback

Using DBDMap? [Tell me what you think](https://forms.gle/2hYk7VDLAe6ffroH6): what works, what doesn't, what you'd like
next. It takes a minute and needs no account. You can also open it from the DBDMap icon menu: **Send feedback**.
Found a bug? An [issue](https://github.com/Genesiith/DBDMap/issues) works too.

## Code signing

Release builds are made by GitHub Actions from this repository. Code signing is being set up with SignPath
(free code signing provided by SignPath.io, certificate by SignPath Foundation); see the
[code signing policy](docs/CODE_SIGNING.md).

## Français

DBDMap affiche la carte de callouts de ta partie de Dead by Daylight, pour la compétition et les squads
expérimentés. La map s'affiche toute seule au début de la partie et disparaît à la fin.
Télécharge le zip de la [dernière version](https://github.com/Genesiith/DBDMap/releases/latest), dézippe-le et lance
`DBDMap.exe`, puis choisis « Français ». Mets le jeu en Fenêtré sans bordure. La détection automatique marche si le
jeu est en anglais ou en français ; pour une autre langue, utilise la recherche (Alt+S). Si Windows SmartScreen
bloque l'exe, clique sur « Informations complémentaires » puis « Exécuter quand même ». Ton avis m'aide beaucoup :
[donne-le ici](https://forms.gle/2hYk7VDLAe6ffroH6) (une minute, sans compte), ou depuis la fenêtre de DBDMap, « Mon avis ».
DBDMap se met à jour tout seul, jamais en partie ; tes réglages, ton thème et tes statistiques sont gardés. Avant la 1.3.0,
il faut remplacer une fois `DBDMap.exe` et le dossier `maps` à la main.

## Build from source

Requires the .NET 8 SDK or newer.

```powershell
dotnet test                                  # unit tests
dotnet run --project src/DbdCallouts.App     # run (needs the image packs in maps/packs)
powershell -File tools\publish.ps1           # builds dist\DBDMap\DBDMap.exe and the release zip
```

The callout images are not stored in this repository. They are included in the release zip; for a local build,
copy the `maps/packs` folder from a release into `maps/packs`.
Technical notes (in French): [docs/DEVELOPMENT.fr.md](docs/DEVELOPMENT.fr.md).

## Credits

- Callout images by DbD League, SamoelColt, Hens333 (Trickster's map by Mistic), EagerFace, KaiserAleex and
  StanleyWav. All rights belong to their authors. If you made one of these maps and want it removed, open an issue.
- French map names and the original pack collection come from
  [DBD Map Overlay](https://github.com/LucaFontanot/dbd-map-overlay) by LucaFontanot (Apache-2.0).
  See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

The source code is under the [MIT License](LICENSE). The callout images are not covered by it.

<br>

<p align="center">
  <sub>DBDMap is a fan-made tool, not affiliated with or endorsed by Behaviour Interactive.<br>
  Dead by Daylight is a trademark of Behaviour Interactive Inc.</sub>
</p>
