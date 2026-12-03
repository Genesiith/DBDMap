# DBDMap : notes de développement

Overlay Windows pour Dead by Daylight : affiche la carte de callouts de la map en cours par-dessus le jeu.
Interface en anglais ou en français (choix au premier lancement, puis Réglages > Application).

## Version à distribuer

```
powershell -File tools\publish.ps1     # crée dist\DBDMap\DBDMap.exe (autonome, un seul fichier) + maps\ + README.txt
powershell -File tools\make-icon.ps1   # régénère le logo (Assets\DBDMap.ico / .png / -light.png) depuis tools\logo
```

Réglages et logs : `%AppData%\DBDMap` (repris automatiquement de l'ancien dossier `DbdCallouts`).
Outils de test de l'exe : `DBDMap.exe --selftest <capture>` (OCR complet, résultat dans le log),
`--render-ui <dossier> [--lang fr]` (captures des fenêtres), `--demo-reveal <id>` (animation), `--welcome`.

## Publier une version (GitHub Actions)

1. Monter `<Version>` dans `src/DbdCallouts.App/DbdCallouts.App.csproj`, commiter, puis pousser un tag `vX.Y.Z`.
2. `.github/workflows/release.yml` compile l'exe sur les serveurs de GitHub, le signe avec SignPath (si configuré),
   reprend les images de callouts de la dernière release publiée, et crée une release **brouillon** avec le zip.
   Le texte du brouillon vient de `.github/release-notes.md` : il reste à remplir « Changes in », puis à publier.
3. « Run workflow » depuis l'onglet Actions : même build, le zip est seulement gardé comme artefact téléchargeable.

Signature SignPath : elle est ignorée tant que ces valeurs ne sont pas définies dans le dépôt
(Settings > Secrets and variables > Actions) :

| Type | Nom | Exemple |
|---|---|---|
| Secret | `SIGNPATH_API_TOKEN` | |
| Variable | `SIGNPATH_ORGANIZATION_ID` | |
| Variable | `SIGNPATH_PROJECT_SLUG` | `DBDMap` |
| Variable | `SIGNPATH_SIGNING_POLICY_SLUG` | `release-signing` |

## Règle anti-cheat (Easy Anti-Cheat)

L'appli **n'interagit jamais avec le processus du jeu** : pas de lecture/écriture mémoire, pas d'injection,
pas de hook DirectX, pas d'envoi de touches, pas de lecture des fichiers du jeu, pas de hook clavier bas niveau.
Elle n'utilise que :
- une fenêtre séparée, toujours au premier plan, que les clics traversent ;
- `RegisterHotKey` pour les raccourcis globaux ;
- (étape b) une capture d'une zone **de l'écran** + l'OCR intégré à Windows, et la présence du processus
  dans la liste des processus (son nom uniquement).

Le jeu doit être en **Fenêtré sans bordure** (impossible de dessiner par-dessus le plein écran exclusif).

## Structure

```
maps/
  maps.json          base des royaumes et maps (noms EN/FR, alias, fileAliases)
  packs/<Auteur>/... images de callouts, rangées librement (Royaume/Map.ext)
src/DbdCallouts.Core  matching flou, recherche, packs, réglages (sans dépendance Windows)
src/DbdCallouts.App   appli WPF : overlay, recherche, réglages, icône de notification
tools/DbdCallouts.Cli outil de test en ligne de commande
tests/                tests xUnit
samples/captures      captures d'écran du jeu pour valider la détection
```

## Raccourcis par défaut

| Action | Raccourci |
|---|---|
| Activer / désactiver la map | Alt+M |
| Recherche manuelle | Alt+S |
| Variante suivante (étage, version) | Alt+V |
| Mode édition (déplacer, redimensionner, molette = opacité) | Alt+E |
| Forcer une nouvelle détection | Alt+D |
| Changer de rôle (Survivant / Tueur) | Alt+K |

Modifiables dans Réglages (clic gauche sur l'icône près de l'horloge = recherche, double-clic = réglages).

## Ajouter une map (nouveau chapitre)

1. Dans `maps/maps.json`, ajouter le royaume s'il est nouveau, puis la map (`id`, `realm`, `en`, `fr`).
2. Déposer l'image dans `maps/packs/<Pack>/<Royaume>/<Nom de la map>.png` (ou .jpg/.webp).
3. Réglages > Application > **Rescanner**, puis **Rapport des packs** pour vérifier qu'elle est reconnue.
4. Pour la release : les images ne sont pas dans git, la CI reprend les packs du zip de la dernière release publiée.
   Mettre les nouvelles images dans un `packs-update.zip` (même arborescence que `maps/packs`, par exemple
   `Hens333/Royaume/Map.webp`), l'ajouter comme fichier à la dernière release publiée, puis pousser le tag de la
   nouvelle version : la CI les ajoute au zip. Une fois la nouvelle version publiée, retirer `packs-update.zip`
   de l'ancienne release (les versions suivantes reprennent les images depuis le nouveau zip).

Variantes : `Nom (Upper Floor).png`, `Nom (Lower Floor).png`, `Nom 1.png` / `Nom 2.png`, `Nom EU.png` / `Nom NA.png`.

## Commandes de développement

```
dotnet test                                                   # tests
dotnet run --project tools/DbdCallouts.Cli -- scan            # rapport des packs
dotnet run --project tools/DbdCallouts.Cli -- match "COAL TOWER" "THE MACMILLAN ESTATE"
dotnet run --project tools/DbdCallouts.Cli -- search coa
dotnet run --project tools/DbdCallouts.Cli -- detect samples/captures   # détection sur des captures, sans jouer
dotnet run --project tools/DbdCallouts.Cli -- bg <dossier>              # teste le retrait de fond sur tous les packs
dotnet run --project src/DbdCallouts.App                      # lancer l'appli
```

Réglages et logs : `%AppData%\DBDMap\` (settings.json, logs\app.log).

## Crédits

- Images de callouts : DbD League, SamoelColt, Hens333, EagerFace, KaiserAleex, StanleyWav
  (voir `maps/packs/CREDITS-upstream.md`). Elles appartiennent à leurs auteurs ; elles sont fournies dans la release avec leurs crédits
  (pas dans le dépôt git).
- Traductions FR des noms de maps et organisation des packs : projet
  [DBD Map Overlay](https://github.com/LucaFontanot/dbd-map-overlay) de LucaFontanot (Apache 2.0).

## Détection automatique

- Le processus du jeu est cherché par son **nom** dans la liste des processus (Steam, Epic, Xbox/Microsoft Store).
- Seulement si le jeu tourne **et qu'il est la fenêtre au premier plan** (Windows dit quelle fenêtre est devant
  et son PID, sans toucher au jeu) : capture de petites zones de l'écran, OCR Windows.
  Rythme : 0,5 s en chargement/intro, 1,5 s dans les menus (bouton « BACK [ESC] » visible), 1 s en partie.
- La 2e lecture (texte blanc isolé) n'est faite à chaque fois que si la 1re est prometteuse, sinon une fois sur deux.
  Mesure : `dotnet run -c Release --project tools/DbdCallouts.Cli -- bench <captures...>`.
- Zones (`settings.json`, clé `detection.zones`, coordonnées relatives) :
  - `intro` : nom de la map en bas à gauche au début de la partie ;
  - `escMenu` : « ROYAUME - MAP » dans le menu Tab (onglet Joueurs) ;
  - `bottomRight` : PLAY / READY / CANCEL (lobby), CONTINUE (fin de partie) : l'overlay se cache.
- Une map est retenue après 2 lectures concordantes (ou 1 lecture quasi parfaite) ; la fin de partie doit être vue 2 fois.
- Une zone sans pixel de texte blanc n'est pas lue (économie de CPU) ; une zone inchangée n'est pas relue.
- Mode debug (Réglages ou menu de l'icône) : `%AppData%\DBDMap\logs\debug\<date>\` contient les zones lues (PNG),
  le texte reconnu, la map choisie et son score.
- Rôle : il n'est plus deviné à l'écran. « TAB MATCH DETAILS » (zone `roleCue`) s'affiche aussi chez le Survivant
  depuis l'écran Match Details, et cachait la map à tort (1.1.4). La map s'affiche à chaque partie ; Alt+K active
  le mode Tueur (la map ne s'affiche plus toute seule). La zone reste lisible avec l'outil `detect` en ligne de commande.
