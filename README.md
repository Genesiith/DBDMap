<p align="center">
  <img src="src/DbdCallouts.App/Assets/DBDMap.png" width="112" alt="DBDMap logo">
</p>

<h1 align="center">DBDMap</h1>

<p align="center">
  Callout and clock maps for Dead by Daylight, shown automatically at the start of each match.<br>
  Made for competitive play and experienced squads.
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/Genesiith/DBDMap?style=for-the-badge&label=Download&color=b3141f" alt="Download the latest version"></a><br>
  <sub>Windows 10 / 11, 64-bit. Free.</sub>
</p>

<p align="center">
  <img src="docs/images/styles.png" width="820" alt="Coal Tower in the six included callout styles"><br>
  <sub>Coal Tower in the six included styles. Pick yours in Settings.</sub>
</p>

## Features

- Automatic map detection: DBDMap reads the map name shown during the match intro (or in the Esc menu)
  and displays the matching callout map in a corner of your screen. It hides at the end of the match.
- Playing Killer? Alt+K turns on Killer mode and the map stops showing up by itself (Alt+K again to switch back).
- 6 callout styles to choose from: Hens333, KaiserAleex, EagerFace, SamoelColt, StanleyWav and DbD League.
  Plain backgrounds are removed so only the map is shown.
- Manual search for any map (Alt+S), floors and variants (Alt+V), adjustable size, position and opacity.
- English and French interface.
- New chapter not supported yet? DBDMap tells you which map it doesn't know instead of staying silent,
  and lets you know when a new version is available.
- Lightweight: nothing runs while the game is closed or in the background.

## Supported game languages

Automatic detection works when Dead by Daylight is in **English** or **French**. With any other game language
(Russian, German, Spanish, etc.) the map names on screen can't be recognized: choose "Other" on the first launch
(or turn off detection in Settings) and show maps with the search instead (Alt+S).

## Install

1. Download `DBDMap-vX.Y.Z-win-x64.zip` from the [latest release](../../releases/latest).
2. Unzip it anywhere, for example in `Documents\DBDMap`. Keep `DBDMap.exe` and the `maps` folder together.
3. Run `DBDMap.exe`, then choose your language and the language of your game.
4. In Dead by Daylight, set Display mode to **Borderless windowed**. The map can't be drawn over exclusive fullscreen.

Windows SmartScreen may show "Windows protected your PC" the first time, because the exe isn't code-signed yet.
Click **More info**, then **Run anyway**. The exe is built from the source code in this repository, without
obfuscation.

Requirements: Windows 10 (version 2004 or later) or Windows 11, 64-bit. Nothing else to install.
Works with the Steam, Epic Games and Microsoft Store / Xbox versions of the game.

To uninstall, right click the DBDMap icon next to the clock, then **Uninstall DBDMap** (also in Settings >
Application). It is also listed in Windows' installed apps. DBDMap removes its shortcut, Start with Windows and its
files, and asks whether to keep your settings.

## Shortcuts

| Action | Default |
|---|---|
| Map on / off | `Alt+M` |
| Search a map | `Alt+S` |
| Next floor / version | `Alt+V` |
| Move / resize the map (mouse wheel for opacity) | `Alt+E` |
| Detect again | `Alt+D` |
| Killer mode (no map) on / off | `Alt+K` |

Shortcuts can be changed in Settings > Shortcuts. DBDMap runs in the notification area next to the clock:
left click opens the search, double click opens the settings, right click opens the menu.

## Anti-cheat

DBDMap does not interact with the game process. It doesn't read or write the game's memory, inject anything,
hook DirectX, draw inside the game window, send keys or clicks, or read the game's files or network traffic.
It only uses its own always-on-top window, Windows global hotkeys, a capture of small areas of the screen
(like OBS does) with the OCR built into Windows, and the name of the game process.

## Privacy

DBDMap does not collect or send any personal data: no account, no telemetry. At startup it asks GitHub for the
latest version number (a single request to api.github.com, which you can turn off in Settings > Application).
Screen captures stay in memory and are only saved to disk when you turn on Debug mode.

## Code signing

Release builds are made by GitHub Actions from this repository. Code signing is being set up with SignPath
(free code signing provided by SignPath.io, certificate by SignPath Foundation); see the
[code signing policy](docs/CODE_SIGNING.md).

## Français

DBDMap affiche la carte de callouts de ta partie de Dead by Daylight, pour la compétition et les squads
expérimentés. La map s'affiche toute seule au début de la partie (en Survivant) et disparaît à la fin.
Télécharge le zip de la [dernière version](../../releases/latest), dézippe-le et lance `DBDMap.exe`, puis choisis
« Français ». Mets le jeu en Fenêtré sans bordure. La détection automatique marche si le jeu est en anglais ou en
français ; pour une autre langue, utilise la recherche (Alt+S). Si Windows SmartScreen bloque l'exe, clique sur
« Informations complémentaires » puis « Exécuter quand même ».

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

DBDMap is a fan-made tool, not affiliated with or endorsed by Behaviour Interactive.
Dead by Daylight is a trademark of Behaviour Interactive Inc.

## License

The source code is under the [MIT License](LICENSE). The callout images are not covered by it.
