# Squelette, contenu, réglages, déploiement

## Arborescence d'un mod

```
tf-mod-fortrise-<type>-<nom>/
├── .gitignore            release, VSCode/bin, VSCode/obj, ModFile/settings.json, *.fr4-leftover
├── README.md
├── ModFile/              recopié tel quel dans le dossier déployé
│   ├── meta.json
│   └── Content/          Atlas/*.png, SFX/*.wav, shaders .fxb, XML de données…
├── script/               config.bat, release.bat, deploy.bat, release_deploy.bat, release_deploy_run_normal.bat
├── VSCode/
│   ├── TFModFortRise<Name>.csproj
│   ├── TFModFortRise<Name>Module.cs
│   ├── TFModFortRise<Name>Settings.cs
│   └── Core/             IHookable.cs, Logger.cs, puis le code du mod (My<Classe>.cs = patchs d'une classe du jeu)
└── release/              produit par release.bat : release/Ebe1.<Name>/ (meta.json, dll, pdb, Content/)
```

Un mod **sans code** (archer, tour) n'a ni `VSCode/` ni dll : seulement `meta.json` + `Content/`, avec une dépendance à `FortRise.Content`. Voir archers.md et tours-et-niveaux.md.

## meta.json

```json
{
  "name": "Juggernaut",
  "version": "1.1.0",
  "author": "ebe1.kenobi",
  "description": "…",
  "dll": "TFModFortRiseJuggernaut.dll",
  "dependencies": [ { "name": "FortRise", "version": "5.3.3" } ],
  "optionalDependencies": [ { "name": "Teuria.WiderSet", "version": "0.9.0" } ]
}
```

- `name` doit respecter `^[\w\s.]+$` : **pas de tiret**. Un nom refusé fait disparaître le mod sans une ligne dans le journal (seulement l'ErrorPanel).
- `name` est l'identifiant que les autres mods citent (`GetApi<T>("Archer")`, dépendances). Ne pas le renommer à la légère.
- Dépendance entre mods du dépôt : toujours `1.1.0` (un minimum ; 1.1.1 le satisfait).
- `optionalDependencies` : chargé avant nous s'il est là, absent sinon. Ne résout **pas** le problème de l'interop au constructeur (voir interop-et-reseau.md).
- **FortRise 5.5.0 plante au démarrage** (`ArgumentOutOfRangeException` dans `ModuleManager.LoadMods`, précédé de `'X' is already loaded, skipping.`) dès qu'un mod **dont d'autres dépendent** est retardé par une dépendance optionnelle (absente, ou cycle comme Archer ↔ Power). La deuxième passe du chargeur charge ses dépendants en cascade et les retire de la liste qu'elle parcourt par index. Règle : un mod dont d'autres dépendent (Archer, LoaderAI) **ne déclare aucune `optionalDependencies`** ; il lit les autres par `GetApi` paresseux, qui ne regarde pas le `meta.json`. Toujours présent dans `main` en décembre 2026.
- FortRise 5.5.0 a aussi retiré des API : une dll construite contre 5.3.4 se charge, puis lève `MissingMethodException` à l'exécution quand elle les atteint ; recompilée contre 5.5.0, elle ne compile plus. Remplacements (dans le dépôt depuis le 2026-12-16) :
  - `ModuleMetadata.Author` → constante (RandomArena `ArenaTowers.cs`).
  - `FortRise.ModRegisters.MenuState<T>()` → parcourir `CustomMenuStateRegistry.MenuStateEntries.Values`, garder l'entrée dont `Configuration.MenuStateType == typeof(T)`, rendre `entry.MenuState` (archer et record, `Core/ModRegisters.cs`).
  - `LevelTiles.ReloadTiles()` → `tiles.LoadTiles(tilemap)` avec le champ privé `tilemap` lu par réflexion (power et soccer, `Core/LevelTilesReload.cs`).
  - `RiseCore.ResourceTypeOggFile` / `ResourceTypeWavFile` → `FortRise.ResourceTypeOggFile` / `ResourceTypeWavFile` (archer `ProfileMusic.cs`).
- `meta.json` peut déclarer sa page GameBanana pour que FortRise signale les mises à jour : `"update": { "gamebanana": { "id": 713341 } }` (id = numéro dans l'URL de la page du mod).
- Pour monter une version (seulement à la demande d'Eric) : `meta.json` **et** `<ModVersion>` du csproj, puis redéployer.

## csproj

net10.0, `FortRise.Configuration` 1.5.6 (tous les mods), `ModLoaderPath` vers le dossier FortRise, et l'inclusion de `../ModFile/**` en contenu copié (sinon la publication automatique n'embarque que la dll). Un `TowerFall.exe` oublié dans `VSCode/` (héritage FortRise 4) masque `TowerFall.Patch.dll` : erreurs `CS0246` sur `Mod`, `IHarmony`, `IModContent`… alors que les types `TowerFall` résolvent. Le renommer en `TowerFall.exe.fr4-leftover`.

`<ModEnablePublish>false</ModEnablePublish>` (ou `-p:ModEnablePublish=false`) empêche `dotnet build` de publier dans `Mods\`.

Projet qui ne doit pas être publié du tout (gabarit embarqué, outil) : mettre la propriété dans le csproj.

## Le module

Forme du gabarit (copiée de Juggernaut) : `Instance` statique, tableaux `Registerables` et `Hookables`, boucles **gardées** qui journalisent `e.InnerException?.Message ?? e.Message` (l'appel par réflexion emballe tout dans une `TargetInvocationException`).

- `Logger.Init(logger)` doit être **qualifié** (`MonNamespace.Logger.Init`) : `Mod` a déjà une propriété `Logger`.
- Journal : `LogInformation("{message}", message)`, jamais le message comme gabarit (un texte à accolades lève).
- Points d'extension de `Mod` : `CreateSettings()`, `CreateSaveData()`, `GetApi()` (exposer une API), `ParseArgs(string[])`.
- `context.Harmony`, `context.Registry`, `context.Interop`, `context.Storage.StoragePath` (dossier de sauvegarde du mod).
- **Le module est construit avant la carte graphique** : aucune texture GPU, aucun `Effect` dans le constructeur. Retenir les octets, construire à la première image ou au premier usage.

## Lire son contenu

```csharp
// Chemin relatif au dossier du mod, pour les registres :
ISubtextureEntry icon = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/icon.png"));
// Facultatif :
if (content.Root.TryGetRelativePath("Content/Sounds/x.wav", out IResourceInfo wav)) { … }
// Flux brut (shader, XML, PNG) :
using Stream s = content.OpenStream("Content/Shaders/filter.fxb");
// Énumérer un dossier :
if (content.TryGetResource("Content/SFX", out IResourceInfo dir)) foreach (var child in dir.Childrens) { … }
```

`ISubtextureEntry.Subtexture` ne monte sur le GPU qu'au premier accès : le lire au moment de dessiner ou de créer l'objet, jamais à l'inscription. Une ressource manquante au démarrage donne `Resource path: 'mod:<Nom>/Content/...' not found` — souvent un doublon de déploiement qui répond à la place du vrai dossier (le doublon n'a pas `Content/`).

## Réglages (ModuleSettings)

Propriétés publiques `{ get; set; }` sérialisées dans `FortRise\Saves\<name>\<name>.settings.json`. Dans `Create(ISettingsCreate settings)` :

| Méthode | Usage |
|---|---|
| `CreateOnOff(name, bool, Action<bool>)` | interrupteur |
| `CreateNumber(name, int, Action<int>, min, max, step)` | entier borné (pas de flottant : compter en dixièmes) |
| `CreateOptions(name, string, string[], Action<(string, int)>)` | liste de choix |
| `CreateButton(name, Action)` | action |
| `CreateInput(name, string, Action<string>)` | saisie de texte (pas besoin du clavier virtuel d'Archer) |
| `CreateHeader(title)` | titre de section — **ne met pas en majuscules**, l'écrire en majuscules |
| `CreateCustomOptions(Func<OptionsButton>)` | ligne sur mesure (ex. `ValueButton` de RLEnv quand une valeur longue mord sur le libellé : `OptionsButton` centre sa valeur 30 px à droite du libellé) |
| `CreateGamepadInputOptions`, `CreateKeyboardInputOptions`, `Refresh()` | touches, rafraîchir |

FortRise n'enregistre les réglages **qu'en quittant son écran d'options** : appeler `SaveSettingsNow()` (réflexion sur `Mod.SaveSettings`, dans le gabarit) à chaque changement fait ailleurs (popup, variante). Le réglage `Settings` du module rend une instance neuve si `Instance` est null, pour ne jamais lever.

## Scripts .bat et déploiement

- `config.bat` définit les chemins ; tous les scripts commencent par `< NUL call config.bat`.
- `release.bat` recopie `VSCode\bin\Debug\net10.0\` (dll, pdb) et `ModFile\` dans `release\Ebe1.<Name>\` — **compiler d'abord**, il ne compile pas.
- `deploy.bat` efface `Mods\Ebe1.<Name>` **et** `Mods\TFModFortRise<Name>` (le doublon de la publication automatique), puis recopie `release\`.
- Depuis PowerShell, cmd refuse de résoudre `config.bat` (`NoDefaultCurrentDirectoryInExePath`) : vider la variable dans le cmd, se placer dans `script\`, préfixer `.\` :
  ```powershell
  cmd /c 'set "NoDefaultCurrentDirectoryInExePath=" && cd /d D:\__dev\code\tf-mod-fortrise-XXX\script && .\release_deploy.bat'
  ```
- Depuis le Bash tool, MSYS transforme `/c` en `C:\` : ne pas déployer de là. Un déploiement raté ne supprime pas le doublon et Eric voit le jeu planter au démarrage (`An item with the same key has already been added. Key: <name>`).
- Contrôle après déploiement : lister `Mods\`, lire les `meta.json`, grouper par `name` ; tout groupe de plus d'un dossier est un doublon. Exceptions connues déployées seulement sous le nom du projet : `TFModFortRiseCustomName`, `TFModFortRiseSFX`.
- Supprimer dans `Mods\` : `Remove-Item` peut être bloqué par les permissions, `rm -rf` depuis Bash passe.

## Publication

- Zip de release : à plat (meta.json, dll, pdb, Content) — `release.bat` efface un zip posé dans `release\`.
- GameBanana : `D:\__dev\code\GAMEBANANA_PROCEDURE.md` et les textes prêts dans `GAMEBANANA.md`. Le navigateur intégré ne marche pas sur GameBanana (CDN bloqué) : Claude in Chrome, et c'est Eric qui se connecte. 2 captures minimum par page ; les GIF sont convertis en JPG.
