# Installer de zéro : le jeu, FortRise, les outils, le code source

Ce qu'il faut pour écrire, compiler et vérifier un mod FortRise 5 comme ceux du dépôt. Les versions indiquées sont celles de la machine d'Eric en décembre 2026.

## 1. Le jeu

- **TowerFall** sur Steam, avec le DLC **Dark World** : la plupart des mods en dépendent, et sans lui les plantages sont fréquents. Dossier : `C:\Program Files (x86)\Steam\steamapps\common\TowerFall\`.
- Lancer le jeu une fois sans mods, pour qu'il crée ses sauvegardes.
- **Steam doit tourner** à chaque lancement de FortRise. Sans lui, FortRise se ferme et Steam relance un TowerFall sans mods.

## 2. FortRise (le chargeur de mods)

1. Télécharger `FortRise.v5.3.4-win-x64.zip` : releases GitHub de `Terria-K/FortRise`, ou GameBanana (outil 13617). Eric garde les archives dans le dossier du jeu.
2. **Extraire dans le dossier de TowerFall** : on obtient `TowerFall\FortRise\FortRise.exe`. FortRise cherche `TowerFall.exe` au-dessus de lui.
3. **Lancer `FortRise.exe` une première fois.** Il patche une copie du jeu (MonoMod) et produit `FortRise\TowerFall.Patch.dll`. **C'est contre cette dll que les mods se compilent** (`FortRise.Configuration` la référence) : sans ce premier lancement, rien ne compile. FortRise ne modifie pas `TowerFall.exe`, seulement les sauvegardes.
4. Optionnel : ajouter `FortRise.exe` à Steam comme « jeu non-Steam ».
5. Repères dans `FortRise\` :
   - `Mods\` : un dossier (ou un zip) par mod, avec un `meta.json` à la racine ;
   - `Mods\blacklist.txt` : tableau JSON des mods désactivés ;
   - `Logs\<date>.txt` : le journal (la première ligne donne la version : `Version: 5.3.4`) ;
   - `Saves\<NomDuMod>\` : réglages et données de chaque mod ;
   - `launch.txt` : arguments de lancement (`--nointro`, `--no-auto-pause`…, une ligne par argument, `;` commente).
6. Plus de 4 manettes : lancer par `TowerFall\FortRise8.bat` (pose `FNA_GAMEPAD_NUM_GAMEPADS=8` avant le démarrage) avec WiderSet et `Ebe1.Gamepads`.

Les `meta.json` du dépôt déclarent `FortRise` en `5.3.3` minimum ; le jeu tourne en 5.3.4. Ne pas remonter ce minimum sans raison.

## 3. Le SDK .NET

- **.NET SDK 10** (les mods visent `net10.0`) : `winget install Microsoft.DotNet.SDK.10`, puis contrôler avec `dotnet --list-sdks` (Eric : 10.0.400 ; le 9.0 coexiste sans gêne).
- Le paquet NuGet `FortRise.Configuration` (1.5.6) se télécharge seul au premier `dotnet build`. Il cherche le jeu dans `ModLoaderPath` (le `.csproj`), puis dans les emplacements Steam habituels. Il référence `TowerFall.Patch.dll`, `FNA.dll`, `0Harmony.dll`, `MonoMod.Utils`, `Mono.Cecil` et les abstractions de journal de FortRise. Il **publie** aussi le mod dans `Mods\` à chaque compilation (voir [squelette-et-deploiement.md](squelette-et-deploiement.md) : `-p:ModEnablePublish=false`).

## 4. L'éditeur

- **Visual Studio Code** ; aucune solution `.sln` n'est nécessaire : ouvrir le dossier `VSCode\` du mod.
- Extensions installées chez Eric :
  ```powershell
  code --install-extension ms-dotnettools.csharp
  ```
  ```powershell
  code --install-extension ms-dotnettools.csdevkit
  ```
  ```powershell
  code --install-extension csharpier.csharpier-vscode
  ```
  (`ms-dotnettools.vscode-dotnet-runtime` vient avec ; `ms-ceintl.vscode-language-pack-fr` pour l'interface en français.)
- CSharpier, le formateur : `dotnet tool install -g csharpier` (Eric : 1.2.1).
- **Git** (2.41 chez Eric) : chaque mod est un dépôt à part.

## 5. Obtenir le code source du jeu

TowerFall est un exécutable .NET non obfusqué : un décompilateur rend un C# très lisible. C'est la référence pour tout patch Harmony (noms exacts, champs privés, ordre des appels). **Ne jamais republier ce code** : il sert à lire, pas à distribuer.

**Quelle dll ouvrir ?**
- `TowerFall\TowerFall.exe` : le jeu d'origine. `Monocle` (moteur) est dedans, dans le même assembly.
- `TowerFall\FortRise\TowerFall.Patch.dll` : le jeu **tel que les mods le voient**, avec les ajouts de FortRise (champs rendus publics, membres `orig_*` des méthodes patchées, hooks). En cas de doute sur ce qui compile, c'est elle qui fait foi.
- `FortRise\FNA.dll` : le framework (XNA libre). `Mods\<mod>\*.dll` : un mod sans source (WiderSet).

**dnSpy** (fourche maintenue : dnSpyEx, version `net-win64`). Chez Eric : `D:\__dev\install\dnSpy-net-win64\dnSpy.exe`.
1. Ouvrir la dll (glisser-déposer).
2. Lire : clic droit, puis « Analyze » pour savoir qui appelle une méthode, qui lit ou écrit un champ. C'est la question que pose chaque patch.
3. Exporter tout le code en projet : sélectionner l'assembly, menu File, puis « Export to Project ». On obtient un dossier comme `D:\__dev\code\archive\towerfall_decompile_gog\TowerFall\` (438 fichiers, `Monocle\` compris), qu'on fouille ensuite avec grep. Ce projet ne se recompile pas tel quel, et ce n'est pas son but.
- `dnSpy.Console.exe` plante quand il n'a pas de vraie console : il est inutilisable depuis les outils de Claude.

**Alternatives**
- **ILSpy** en ligne de commande, scriptable : `dotnet tool install -g ilspycmd`, puis `ilspycmd -p -o <dossier> <dll>`. Non installé chez Eric, non essayé.
- **dotPeek** (JetBrains) : l'installeur est dans `D:\__dev\install\`.
- **Mono.Cecil dans PowerShell 5.1** pour lister types, méthodes et IL d'une dll sans rien installer : `Add-Type -Path "$HOME\.nuget\packages\mono.cecil\0.11.4\lib\net40\Mono.Cecil.dll"`. C'est ce qui a servi pour WiderSet 0.9.0 (voir [harmony-et-cycle-de-vie.md](harmony-et-cycle-de-vie.md)).

**Déjà décompilé chez Eric** : `D:\__dev\code\archive\towerfall_decompile_gog\` (version GOG) et `archive\Towerfall_decompile\`. Le second contient `LedgeGrabUpdate`, absent du premier : chercher dans les deux.

## 6. Le code source de FortRise

```powershell
git clone --recursive https://github.com/Terria-K/FortRise
```
Puis `git checkout` sur l'étiquette de la version installée. Eric en a une copie dans `D:\__dev\code\FortRise-5.3.4\`. À lire surtout `TowerFall.FortRise.mm\Core\` : la classe `Mod`, `IModRegistry` et ses registres, `IModInterop`, `ISettingsCreate`. Aussi `MIGRATION.md` (passage de FortRise 4 à 5) et le wiki GitHub « Creating Mods ». **Compiler FortRise n'est pas nécessaire** pour écrire des mods.

## 7. Outils selon le type de mod

| Besoin | Outil | Chez Eric |
|---|---|---|
| Shader plein écran | `fxc.exe` du **Windows SDK**, profil `fx_2_0` | `C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\fxc.exe` |
| Générateurs d'images (archers, tours) | Python 3.12 + **Pillow** (`pip install pillow`) | Python 3.12.4, Pillow 11.1.0 |
| Niveaux | fichiers `.oel` (format Ogmo) écrits à la main ou par les générateurs Python | voir [tours-et-niveaux.md](tours-et-niveaux.md) |
| GIF pour GameBanana | ScreenToGif | `D:\__dev\install\ScreenToGif.2.41.Portable.x64` |
| Comparer deux dossiers | WinMerge | installeur dans `D:\__dev\install\` |

## 8. Premier mod, pour vérifier que tout tient

1. Générer un squelette : `New-TowerFallMod.ps1` (voir SKILL.md, « Créer un mod »).
2. `cd <dépôt>\VSCode; dotnet build` : 0 erreur. En cas de `CS0246` sur `Mod`, `IHarmony`… alors que les types `TowerFall` résolvent, chercher un `TowerFall.exe` oublié dans `VSCode\` (héritage FortRise 4). En cas de `TowerFall.Patch.dll` introuvable, FortRise n'a jamais été lancé, ou `ModLoaderPath` est faux.
3. Déployer par `release_deploy.bat` depuis PowerShell, lancer FortRise, et lire le journal : le mod doit y apparaître sans « non accroché ».
4. Pour vérifier en jeu sans être devant l'écran, remettre Probe en place : [probe.md](probe.md).
