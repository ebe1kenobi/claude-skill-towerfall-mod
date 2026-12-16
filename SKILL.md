---
name: towerfall-mod
description: Créer, modifier, déboguer et vérifier un mod TowerFall sous FortRise 5 (C#, Harmony, Monocle/FNA) à la manière du dépôt D:\__dev\code (tf-mod-fortrise-*). Couvre la création d'un mod de zéro (gabarit + script), la compilation et le déploiement, et tous les types de mods du dépôt : modes de jeu versus (RoundLogic), variantes, pickups et flèches, sons et musiques, menus et écrans (MainMenu, réglages, popups), archers (avec ou sans dll), tours et niveaux, rendu (couches, shaders, Upscale HD, WiderSet), interop entre mods, réseau (HTTP, TCP), IA (LoaderAI), pilotage du jeu par le mod Probe, installation de zéro (FortRise, .NET, VS Code, dnSpy). Contient la liste des pièges déjà payés. Utiliser ce skill dès qu'il est question de TowerFall, FortRise, d'un mod Ebe1.*, d'un dossier tf-mod-fortrise-*, de patch Harmony sur TowerFall/Monocle, d'archer, de tour, de variante, de pickup ou de mode de jeu, même si le mot « skill » ou « FortRise » n'est pas prononcé, et même pour une petite correction dans un mod existant.
---

# Mods TowerFall sous FortRise 5

Le dépôt d'Eric compte une soixantaine de mods FortRise 5 dans `D:\__dev\code\tf-mod-fortrise-*`. Ils partagent une forme (module gardé, `IHookable`/`IRegisterable`, journal relais, scripts `.bat`) et une longue liste de pièges déjà rencontrés. Ce skill sert à reproduire la forme et à éviter les pièges : la plupart ne lèvent aucune erreur, compilent, et ne se voient qu'en jeu.

**Machine neuve, ou outil manquant** (FortRise, SDK .NET, VS Code, décompilateur pour lire le code du jeu) : [references/installation.md](references/installation.md).

**Le meilleur exemple est presque toujours un mod existant du dépôt.** Avant d'écrire, trouver le mod qui fait déjà quelque chose de proche (tableau plus bas) et le lire : il contient en commentaire la raison de chaque détail.

## Où sont les choses

| Quoi | Où |
|---|---|
| Mods (sources) | `D:\__dev\code\tf-mod-fortrise-<type>-<nom>\` |
| Jeu + FortRise | `C:\Program Files (x86)\Steam\steamapps\common\TowerFall\FortRise\` (`FortRise.exe`, `Mods\`, `Logs\`, `Saves\`) |
| Sources FortRise 5.3.4 | `D:\__dev\code\FortRise-5.3.4\TowerFall.FortRise.mm\Core\` (registres, `Mod`, interop) |
| TowerFall décompilé | `D:\__dev\code\archive\towerfall_decompile_gog\` (la copie `archive\Towerfall_decompile\` a `LedgeGrabUpdate`, absent de la GOG) |
| Journal du jeu | `FortRise\Logs\<date>.txt` — toutes les lignes de tous les mods, dans l'ordre réel |
| Liste noire des mods | `FortRise\Mods\blacklist.txt` (config de jeu d'Eric : la restaurer après un test) |
| WiderSet réellement chargé | `Mods\teuriawiderset-090` (dll sans source ; `D:\__dev\code\WiderSetMod` est une vieille fourche FR4) |

## Créer un mod

1. Choisir : nom PascalCase (`Juggernaut`), suffixe de dépôt (`gamemode-juggernaut`, `variant-storm`, `pickup-gravity`…), nom FortRise du `meta.json` (**sans tiret** : FortRise écarte le mod sans une ligne de journal).
2. Générer le squelette :
   ```powershell
   powershell -ExecutionPolicy Bypass -File "$HOME\.claude\skills\towerfall-mod\scripts\New-TowerFallMod.ps1" -Name Juggernaut -Slug gamemode-juggernaut -MetaName Juggernaut -Description "Versus mode: ..."
   ```
   Il produit `ModFile\meta.json`, `script\*.bat`, `VSCode\TFModFortRise<Name>.csproj`, le module gardé, les réglages, `Core\IHookable.cs` (+ `IRegisterable`), `Core\Logger.cs`, `README.md`, `.gitignore`.
3. Ajouter les classes dans `Registerables` / `Hookables` du module, en suivant la fiche du domaine.
4. Compiler, déployer, vérifier (section suivante).

Détail du squelette, du `meta.json`, des réglages et du contenu (`Content/`) : [references/squelette-et-deploiement.md](references/squelette-et-deploiement.md).

## Compiler, déployer, relancer

```powershell
cd D:\__dev\code\tf-mod-fortrise-XXX\VSCode; dotnet build
cmd /c 'set "NoDefaultCurrentDirectoryInExePath=" && cd /d D:\__dev\code\tf-mod-fortrise-XXX\script && .\release_deploy.bat'
```

- Déployer **depuis l'outil PowerShell**, jamais depuis le Bash tool (le `/c` y est mangé et un déploiement raté laisse un doublon qui empêche le jeu de démarrer).
- `dotnet build` **publie aussi** le mod dans `Mods\TFModFortRise<Name>` ; `deploy.bat` efface ce doublon. Après avoir compilé des mods sans les déployer, effacer à la main les `Mods\TFModFortRise*` qui doublent un mod déployé (deux dossiers au même `name` = le jeu ne démarre plus). Pour juste vérifier qu'un mod compile : `dotnet build -p:ModEnablePublish=false`.
- Le jeu garde la dll chargée : relancer après chaque déploiement (`Get-Process FortRise | Stop-Process -Force`, puis `Start-Process` sur `FortRise.exe` ; Steam doit tourner). Eric a autorisé ces relances.

## Les règles qui ont coûté le plus cher

1. **Garder chaque accrochage et chaque inscription** dans un try/catch (le gabarit le fait) : une exception dans le constructeur du module empêche le jeu entier de démarrer.
2. **Harmony échoue en silence sur les petites méthodes** (inlinées par le JIT) : patcher l'appelant ou l'appelé plus gros. `AccessTools.DeclaredMethod` rend null pour une méthode héritée (`Player.Render`). Les paramètres de patch se lient **par nom**.
3. **Pas de logique dans un `Render`** : elle disparaît avec l'affichage (inlining, couche non dessinée).
4. **Le cycle de vie Monocle ment** : `Scene` est null pendant l'image où l'entité est ajoutée ; en fin de manche ni `Removed()` ni `Scene = null`. Les registres statiques par `PlayerIndex` restent sales d'une manche à l'autre et sont écrasés par les doubles du mod Power.
5. **Un `Level` n'a que les couches -3, 0, 2, 3, 4, 10** : une entité sur la couche 1 lève `KeyNotFoundException`. HUD = couche 3.
6. **Réapparition en pleine manche** : `new Player(..., frozen: false, flash: false, indicator: true)` puis `player.Flash(n)`. `flash: true` rend l'archer invincible pour toujours. Avec `indicator: true`, appeler `player.Indicator?.OnIntroStart(true)` après l'`Add` : le jeu ne lance le compte à rebours de l'étiquette qu'à l'intro de manche, sinon le nom reste au-dessus de la tête jusqu'à la fin.
13. **Une mort à `killerIndex == -1` est une mort du décor** : en Headhunters elle coûte un point à la victime. Tout ce qui tue au nom d'un archer doit passer son index. Les ennemis du jeu tuent tous pour -1 (contact `OnPlayerTouch`, flèches de squelette, `EnemyAttack` du cultiste, `TechnoMissile.Explode`) : pour les rendre à un archer, voir `Credit.cs` du mod Power (table entité → archer, fenêtre ouverte autour de leurs méthodes virtuelles, -1 remplacé dans `Player.Die(DeathCause, int, bool, bool)` et `Explosion.Init`).
7. **`TFGame.Font` n'a ni accents ni flèches** : tout texte dynamique passe par un filtre sur `TFGame.Font.Characters`, sinon `MeasureString` lève en plein rendu.
8. **`Calc.Random.Range(min, amplitude)`** : le second argument est une amplitude, pas un max.
9. **`PickupConfiguration.Chance` vaut 1 par défaut** : à poser à `0.001f` quand le taux est compté en millièmes, sinon le pickup tombe à chaque manche et chasse les autres.
10. **Interop** : ne résoudre l'API d'un mod optionnel qu'au premier besoin, ne mettre en cache que les succès, jamais de version minimale entre mods du dépôt.
11. **`Screen.Width` ment** sous Upscale (640/960) et vaut 420 sous WiderSet même en Standard : lire la taille logique sur `level.Tiles.Grid` ou `WrapMath`.
12. **Ne jamais monter une version** de soi-même (1.2.0 pour les 32 mods publiés le 2026-12-16, 1.1.0 pour les autres) ; Eric décide.

Liste complète, avec les remèdes : les fiches ci-dessous, et en particulier [references/harmony-et-cycle-de-vie.md](references/harmony-et-cycle-de-vie.md).

## Choisir la fiche

Lire **uniquement** la fiche du domaine en cours (et celle de Harmony dès qu'on patche).

| Je veux… | Fiche | Mods du dépôt à lire |
|---|---|---|
| Squelette, meta.json, réglages, contenu, publication | [squelette-et-deploiement.md](references/squelette-et-deploiement.md) | gamemode-juggernaut (le plus propre) |
| Patcher le jeu, comprendre le cycle de vie des entités | [harmony-et-cycle-de-vie.md](references/harmony-et-cycle-de-vie.md) | variant-orders (transpileur), variant-lightwalls |
| Un mode de jeu versus | [modes-de-jeu.md](references/modes-de-jeu.md) | gamemode-juggernaut, -pillage, -ctf, -race, -soccer |
| Une variante (case de l'écran des variantes) | [variantes.md](references/variantes.md) | variant-storm, -night, -chicken, -randomarena |
| Un pickup, une flèche | [pickups-et-fleches.md](references/pickups-et-fleches.md) | pickup-gravity, arrows (MissileArrow), weapons |
| Sons, musiques | [sons-et-musique.md](references/sons-et-musique.md) | ambiance (AmbientSound), poto (PotoSounds), archer (ProfileSfx) |
| Menus, écrans, popups, réglages, textes | [menus-et-interface.md](references/menus-et-interface.md) | archer (UI/, MenuNav), juggernaut (popup Y: RULES), record |
| Un archer (contenu seul ou par code) | [archers.md](references/archers.md) | archers-originals (generate.py), Ebe1.Forge.GOKU, archer (Forge*) |
| Une tour, des niveaux, des murs | [tours-et-niveaux.md](references/tours-et-niveaux.md) | tower-oceandrive, tower-limoges, variant-randomarena, zoom |
| Dessiner : couches, éclairage, shaders, HD, WiderSet | [rendu-hd-shaders.md](references/rendu-hd-shaders.md) | filters, accessibility, upscale, ambiance, night, storm |
| Parler à un autre mod, au réseau, à Python | [interop-et-reseau.md](references/interop-et-reseau.md) | archer (API/), poto (APIAward), wincounters, rl-env (RLBridge) |
| Une IA, la physique de l'archer | [ia-et-physique.md](references/ia-et-physique.md) | loader-ai, ai-kepler, ai-nova, ai-jimmy |
| Vérifier en jeu (piloter, capturer, lire le journal) | [verification-en-jeu.md](references/verification-en-jeu.md) | probe |
| Remettre Probe en place, l'étendre, le piloter par script | [probe.md](references/probe.md) | probe (instantané dans `assets/probe/`) |
| Installer le jeu, FortRise, les outils ; lire le code source du jeu | [installation.md](references/installation.md) | — |

## Conventions du dépôt

- Commentaires et journal **en français** (sans accents dans le code, par habitude du dépôt), textes affichés en jeu **en anglais et en MAJUSCULES** (la police n'a pas de minuscules utiles).
- Namespace et projet `TFModFortRise<Name>`, dossier déployé `Ebe1.<Name>`, auteur `ebe1.kenobi`.
- Les variantes des mods d'Eric vont sous l'en-tête `"EBE1 MODS"`.
- Un mode de jeu ou une variante réglable offre ses réglages **là où on joue** : popup « Y: RULES » sous le bouton de mode, « SETTINGS » (Alt2) sur la case de variante — en plus des options FortRise. Réutiliser les classes existantes plutôt que d'en inventer.
- Chaque mod a un `README.md` (ce qu'il fait, réglages, compatibilité). La publication GameBanana suit `D:\__dev\code\GAMEBANANA_PROCEDURE.md`.
- Pas de marque déposée dans un nom de mod publié (Light Walls et non Tron, Ocean Drive et non GTA).

## Avant de dire « fini »

« Ça compile » ne prouve presque rien dans ce dépôt : la majorité des défauts ci-dessus compilent. Dans l'ordre :

1. `dotnet build` sans erreur ; déploiement par PowerShell ; pas de doublon `Mods\TFModFortRise<Name>`.
2. Relancer le jeu, lire `FortRise\Logs\` : le mod est chargé, aucun « non accroché », aucune exception.
3. Quand c'est faisable, vérifier en jeu par le mod Probe et une capture (voir [verification-en-jeu.md](references/verification-en-jeu.md) ; Probe absent : [probe.md](references/probe.md)). Préférer le journal aux captures répétées quand Eric joue ou travaille.
4. Dire précisément ce qui a été vu en jeu et ce qui ne l'a pas été (Wider, équipes, 8 joueurs, Upscale…). Eric s'y fie.
