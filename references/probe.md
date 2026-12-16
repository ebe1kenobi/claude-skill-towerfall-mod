# Le mod Probe : lire et commander TowerFall depuis l'extérieur

Probe (`Ebe1.Probe`, dépôt `D:\__dev\code\tf-mod-fortrise-probe`) n'ajoute rien au jeu. Il le rend **lisible** (`state.txt`, six fois par seconde) et **pilotable** (`input.txt`, lu à chaque image), par deux fichiers dans `FortRise\Saves\Probe\`. Pas de socket, pas de port : n'importe quel outil sait lire et écrire un fichier, l'échange survit à un plantage du jeu, et rien ne reste ouvert derrière.

Il est né de trois séances de mise au point perdues en allers-retours (« où sont les archers ? », « quel écran est affiché ? »). Il sert à vérifier un mod en jeu sans personne devant l'écran. **Il est en liste noire en temps normal** : il écrit un fichier six fois par seconde et laisse le disque commander le jeu, ce qu'on veut pendant une mise au point mais pas pendant une soirée de jeu.

Usage au quotidien (chemin jusqu'à une partie, touches, capture) : [verification-en-jeu.md](verification-en-jeu.md). Cette fiche-ci explique comment le remettre en place, comment il marche et comment l'étendre.

## Le remettre en place

**Le dépôt existe** (cas normal) :

```powershell
cd D:\__dev\code\tf-mod-fortrise-probe\VSCode; dotnet build -p:ModEnablePublish=false
```
```powershell
cmd /c 'set "NoDefaultCurrentDirectoryInExePath=" && cd /d D:\__dev\code\tf-mod-fortrise-probe\script && .\release_deploy.bat'
```

**Le dépôt a disparu** (nouvelle machine, disque perdu) : le skill garde un instantané complet des sources dans `assets/probe/`, celui qui tourne depuis le 2026-12-10 (avec `AutoAdvance`). Le script le recopie avec les chemins de la machine, compile et déploie :

```powershell
powershell -ExecutionPolicy Bypass -File "$HOME\.claude\skills\towerfall-mod\scripts\Restore-Probe.ps1" -Deploy
```

Options : `-Root` (dossier des dépôts, `D:\__dev\code` par défaut), `-FortRise` (dossier qui contient `FortRise.exe`). Le script refuse d'écraser un dépôt existant. Il vérifie que `Mods\Ebe1.Probe` est là et qu'il n'y a pas de doublon `Mods\TFModFortRiseProbe`. Puis `git init` si l'on veut le versionner.

**L'activer pour une séance** :

1. Copier `FortRise\Mods\blacklist.txt` (c'est la configuration de jeu d'Eric), puis retirer `"Ebe1.Probe"` du tableau JSON.
2. Relancer FortRise (Steam doit tourner, voir [verification-en-jeu.md](verification-en-jeu.md)).
3. Contrôler : le journal `FortRise\Logs\<date>.txt` ne dit aucun « non accroché », et `Saves\Probe\state.txt` apparaît avec un `time=` qui avance.
4. En fin de séance : retirer `input.txt` s'il traîne, et restaurer la liste noire.

## Le protocole

### `state.txt`, réécrit en entier toutes les 10 images

Une donnée par ligne (`clé=valeur`) : un simple filtre suffit pour lire, sans analyseur JSON.

| Clé | Sens |
|---|---|
| `time` | Heure d'écriture. **La comparer à l'heure réelle** : jeu fermé ou figé, le fichier reste tel quel sans le dire |
| `scene` | Type de la scène (`MainMenu`, `Level`, `LevelLoaderXML`…) ; l'écran des résultats est une entité **dans** `Level`, pas une scène |
| `active` | La fenêtre a-t-elle le focus (Probe marche sans, mais cela distingue « touche ratée » de « clavier non lu ») |
| `queue`, `holding` | Gestes encore en file ; touche tenue à l'instant |
| `vk.calls` | Images où la fusion des touches a tourné : s'il n'avance plus alors que `time=` avance, les touches virtuelles sont mortes |
| `auto` | Avance automatique : `on (20)` ou `off` |
| `inputs` | Ce qui tient chaque emplacement : `0:KeyboardInput,1:KeyboardInput*,2:vide…` (`*` = tenu par Probe) |
| `players` | Emplacements où un archer est entré (`0,1`) ou `aucun` |
| `menu.state`, `menu.canact` | Sous `MainMenu` : `MainMenu.MenuState` (`PressStart`, `Main`, `Rollcall`, `VersusOptions`, `Variants`, `Options`… ; les écrans des mods ont leur propre valeur), et si le menu accepte une action |
| `versus.mode` | Nom du mode choisi, lu dans `GameModeRegistry` (les mods ont un numéro qui change à chaque installation) |
| `versus.modes` | Sur `VersusOptions` seulement : tous les modes, dans l'ordre de `Right` |
| `ui.selected`, `ui.items`, `ui.kinds` | Libellé sélectionné, tous les libellés (`>` devant le sélectionné, séparés par ` \| `), familles de boutons présentes |
| `level.mode`, `level.round`, `level.size`, `camera`, `level.ending` | Sous `Level` : la manche |
| `player.<n>` | `x,y state=<Player.State> dead=<bool>` par archer vivant ou mort |

### `input.txt`, lu et **effacé** à chaque image

Un ordre par ligne ; `#` commente. Le fichier est effacé **avant** d'exécuter : un ordre qui ferait tomber le jeu ne se rejouera pas en boucle au redémarrage.

| Ordre | Effet |
|---|---|
| `Touche [images]` | Tient la touche (nom de `Microsoft.Xna.Framework.Input.Keys` : `Down`, `C`, `Enter`, `NumPad0`, `F17`…) pendant N images (4 par défaut), puis 2 images relâchées |
| `wait N` | N images sans rien presser (la file avance) |
| `clear` | Vide la file tout de suite |
| `join n` / `take n` / `release n` | Branche un clavier virtuel sur l'emplacement n : `join` seulement s'il est vide, `take` de force (la manette réelle cesse de répondre), `release` rend ce qui était là |
| `auto off` / `auto on` / `auto N` | Avance automatique, N = images d'attente sur l'écran des résultats |

### Piloter depuis PowerShell

`scripts/ProbeDrive.ps1` donne `Get-ProbeState`, `Send-Probe`, `Wait-Probe` et `Clear-Probe`. Le charger **dans chaque commande** : l'outil ne garde pas l'état d'un appel à l'autre.

```powershell
. "$HOME\.claude\skills\towerfall-mod\scripts\ProbeDrive.ps1"
Send-Probe 'Enter'
Wait-Probe { $_.scene -eq 'MainMenu' -and $_.'menu.state' -eq 'Main' } -Timeout 60
Send-Probe 'C'
Wait-Probe { $_.'menu.state' -ne 'Main' }
```

`Wait-Probe` attend un état frais, une file vide et un `input.txt` consommé. Après le délai, il lève une erreur qui dit où l'on en est ; il ne rend jamais la main en silence. **Une validation à la fois**, en relisant l'état entre deux : enchaîner les `C` à l'aveugle a déjà fini dans le mauvais écran.

## Comment il marche (et pourquoi ainsi)

Le module charge quatre `IHookable`, chacun **dans son propre try/catch** : un accrochage raté coûte une ligne de journal, jamais le démarrage du jeu.

| Fichier | Accroche | Rôle |
|---|---|---|
| `Core/Probe.cs` | postfix `TFGame.Update` | Lit `input.txt` à chaque image, appelle `AutoAdvance.Tick`, écrit `state.txt` toutes les 10 images |
| `Core/VirtualKeys.cs` | transpileur sur `Engine.Update` (appel inséré après `MInput.Update()`) | Fusionne la touche du moment dans `CurrentState` |
| `Core/VirtualPads.cs` | (appelé par les ordres) | Claviers virtuels par emplacement, rebranchement du rollcall |
| `Core/AutoAdvance.cs` | `VersusRoundResults.Update`, `ReplayViewer.Watch`/`Update`, `VersusStart.SessionIntroSequence` | Passe le carton du titre, l'écran d'aide, le ralenti, l'écran des résultats |
| `Core/TreasureTrace.cs` | postfix des constructeurs de `TreasureSpawner` | Journalise le tirage réel des coffres (poids et pourcentages) |

Les choix qui ont coûté un essai chacun, à garder si l'on réécrit :

- **Une seule prise pour tout le clavier.** `MInput.KeyboardData.CurrentState` est un champ public, et tout le jeu (menus, rollcall, claviers des joueurs) lit `MInput.Keyboard.Check/Pressed` à travers lui. En postfix, on y ajoute la touche virtuelle aux touches réelles : chaque écran répond comme si quelqu'un tapait, sans pilote par écran, et le clavier physique continue de marcher. `Pressed` fonctionne tout seul, car le jeu recopie l'état fusionné dans `PreviousState`.
- **Après `MInput.Update`, focus ou pas.** `MInput.Update` n'appelle `Keyboard.Update()` que si la fenêtre a le focus, sinon `UpdateNull` pose un état vide ; piloter depuis un terminal veut dire que la fenêtre n'a pas le focus. Jusqu'à FortRise 5.3.4, des postfixes sur `KeyboardData.Update` et `UpdateNull` suffisaient. **Sous FortRise 5.5.0 (net10), ils cessent d'être appelés au bout de quelques secondes** (l'appelant recompilé inline l'appelé) : file figée, aucune erreur. D'où le transpileur sur `Engine.Update`, appelé virtuellement et jamais inliné.
- **Mods qui figent la sonde** (vu sous 5.5.0) : `DShad.TF.EX`, `TF.Replay` et `TF.State` sautent `TFGame.Update` après le menu principal ; les mettre en liste noire le temps du pilotage. `WinCounters` affiche « ERROR - STATS NOT LOADED » sur les captures.
- **Attendre `menu.canact=True`** avant chaque touche de menu : une touche envoyée pendant une transition est perdue. `state.txt` peut être verrouillé en pleine écriture : relire.
- **Deux images relâchées entre deux gestes** (`GAP`). Sans elles, `Down` puis `Down` donnent un seul appui tenu deux fois plus longtemps.
- **Une file de gestes, pas un état** : un fichier déposé de l'extérieur ne peut pas revenir poser l'état suivant à chaque image.
- **Le rollcall exige deux archers, chacun sur son entrée.** D'où les claviers virtuels : une `KeyboardInput(config, slot)` posée dans `TFGame.PlayerInputs[slot]`, emplacement 1 au pavé numérique, les suivants sur `F13`–`F23` (touches que rien n'utilise). Le jeu ne fait aucune différence avec un joueur.
- **`RollcallElement` retient son entrée** dans un champ privé `input`, lu à sa construction. Remplacer `TFGame.PlayerInputs[slot]` après coup laisse le portrait sourd : Probe le rebranche (`DynamicData.For(entity).Set("input", …)`). On ne peut pas prendre l'emplacement avant cet écran : LoaderAI y repose l'entrée qu'il avait mise de côté.
- **Les libellés par réflexion, pas par liste de types.** Le dépôt ajoute une trentaine d'écrans. `BladeButton` garde son texte dans un champ **privé** `name`, en minuscule. Probe prend la première chaîne courte de chaque `MenuItem` (ou de toute entité qui a un `Selected`), et mémorise le champ trouvé par type.
- **Le mode par son nom** : le bouton de mode ne garde aucune chaîne, et la valeur d'énumération d'un mode de mod change d'une installation à l'autre. Probe demande à `GameModeRegistry.VersusGameModes`.
- **Écran des résultats** : quand `finished` et `focused` sont vrais (champs privés lus par `AccessTools.FieldRefAccess`) et `MatchResults == null`, attendre `Pause` images, poser `focused = false` (sinon le jeu valide aussi), puis `session.GotoNextRound()`.
- **Ralenti** : `ReplayViewer.Finish` (privé), seulement si aucun `VersusRoundResults` n'est dans le niveau. Le ralenti de fin de match précède l'écran des scores et doit rester.
- **Carton du titre** : `SessionIntroSequence` est une coroutine. Le postfix enveloppe l'`IEnumerator` rendu pour savoir quand elle tourne, et presse alors la touche de saut du premier clavier (`KeyboardInput.MenuConfirm` lit `Config.Jump`). Même chose tant qu'un `IntroControls` non fini ou un `TriggerArrowScreen` est affiché. Les ordres déposés passent toujours avant.

## L'étendre

- **Une donnée de plus** : une ligne `text.AppendLine("cle=" + valeur)` dans `Probe.WriteState`, ou dans `Menu`/`Arena` selon la scène. Garder une donnée par ligne, sans `|` ni retour à la ligne dans la valeur.
- **Un ordre de plus** : une branche dans `Probe.ReadInput` **avant** le repli sur `VirtualKeys.Enqueue`, sur le modèle de `AutoAdvance.Command`, qui rend `true` si l'ordre est le sien.
- Chaque postfix garde son `try/catch` : une exception dans `TFGame.Update` tuerait la boucle du jeu.
- Après modification, recopier les sources dans `assets/probe/` du skill, en remettant les marqueurs `__REPOPATH__`, `__DRIVE__`, `__FORTRISE__` et `__GAMEDRIVE__` dans `script/config.bat` et le `.csproj`.
