<p align="center">
  <img src="src/DbdCallouts.App/Assets/DBDMap.png" width="112" alt="DBDMap logo">
</p>

<h1 align="center">DBDMap</h1>

<p align="center">
  Callout maps for <b>Dead by Daylight</b>, shown automatically over the game when your match starts.<br>
  Windows · English / Français · never touches the game.
</p>

<p align="center">
  <a href="../../releases/latest"><b>⬇ Download the latest version</b></a>
</p>

---

## What it does

- **Automatic map detection** — DBDMap reads the map name shown during the match intro (or in the Esc menu)
  and displays the matching callout map in a corner of your screen. It hides by itself at the end of the match.
- **Survivor only** — when you play Killer, the map stays hidden (detected automatically, or forced with Alt+K).
- **6 callout styles** — Hens333, KaiserAleex, EagerFace, SamoelColt, StanleyWav, DbD League. Pick yours in Settings;
  plain backgrounds are removed so only the map shows.
- **Manual search** (Alt+S) for any map, floors/variants (Alt+V), adjustable size, position and opacity.
- **Light** — nothing runs while the game is closed or in the background.

## Install

1. Download `DBDMap-vX.Y.Z-win-x64.zip` from the [latest release](../../releases/latest).
2. Unzip it anywhere (for example `Documents\DBDMap`). Keep `DBDMap.exe` and the `maps` folder together.
3. Run `DBDMap.exe` and pick your language and the language of your game.
4. In Dead by Daylight, set **Display mode → Borderless windowed** (the map can't be drawn over exclusive fullscreen).

> **Windows SmartScreen** may say "Windows protected your PC" because the exe isn't signed:
> click **More info → Run anyway**. The full source code is in this repository and the exe is built from it
> (no obfuscation, no packer).

Requirements: Windows 10 (version 2004) or Windows 11, 64-bit. Nothing else to install.
Works with the Steam, Epic Games and Microsoft Store / Xbox versions of the game.

## Shortcuts

| Action | Default |
|---|---|
| Show / hide the map | `Alt+M` |
| Search a map | `Alt+S` |
| Next floor / version | `Alt+V` |
| Move / resize the map (mouse wheel = opacity) | `Alt+E` |
| Detect again | `Alt+D` |
| Killer mode (no map) / automatic | `Alt+K` |

All shortcuts can be changed in **Settings → Shortcuts**. DBDMap lives in the notification area near the clock:
left click = search, double click = settings, right click = menu.

## Anti-cheat

DBDMap **never interacts with the game process**: no memory reading or writing, no DLL injection, no DirectX hook,
no drawing inside the game window, no keys or clicks sent, no game files or network packets read, no low-level
keyboard hook. It only uses:

- its own separate, always-on-top, click-through window;
- `RegisterHotKey` for global shortcuts;
- a capture of small areas of the **screen** (like OBS) and the OCR built into Windows;
- the **name** of the game process in the process list, and which window is in the foreground.

Use it at your own risk; it is designed to stay well within what screen-capture and overlay tools do.

## Français

DBDMap affiche toute seule la carte de callouts de la map en cours, au début de chaque partie (en Survivant),
et la cache à la fin. Téléchargez le zip de la [dernière version](../../releases/latest), dézippez-le, lancez
`DBDMap.exe` puis choisissez « Français ». Mettez le jeu en **Fenêtré sans bordure**. Si Windows SmartScreen bloque
l'exe : **Informations complémentaires → Exécuter quand même**. L'interface est entièrement en français.

## Build from source

Requires the .NET 8 SDK (or newer).

```powershell
dotnet test                                  # unit tests
dotnet run --project src/DbdCallouts.App     # run (needs the image packs in maps/packs, see below)
powershell -File tools\publish.ps1           # builds dist\DBDMap\DBDMap.exe (self-contained, single file)
```

The callout images are **not** stored in this repository (they belong to their authors). They are included in
the release zip; for a local build, copy the `maps/packs` folder from a release into `maps/packs`.
More technical notes (in French): [docs/DEVELOPMENT.fr.md](docs/DEVELOPMENT.fr.md).

## Credits

- Callout images by **DbD League**, **SamoelColt**, **Hens333** (Trickster's map: Mistic), **EagerFace**,
  **KaiserAleex** and **StanleyWav** — all rights belong to their authors. If you are one of them and want your
  images removed, please open an issue.
- French map names and the original pack collection come from
  [DBD Map Overlay](https://github.com/LucaFontanot/dbd-map-overlay) by LucaFontanot (Apache-2.0),
  see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

DBDMap is a fan-made tool. It is not affiliated with, endorsed or sponsored by Behaviour Interactive.
Dead by Daylight is a trademark of Behaviour Interactive Inc.

## License

The DBDMap source code is released under the [MIT License](LICENSE). The callout images are not covered by it.
