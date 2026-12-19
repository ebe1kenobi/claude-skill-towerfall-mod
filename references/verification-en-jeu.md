# Vérifier en jeu : lancer, piloter, capturer, lire le journal

## Avant de lancer

- **Steam doit tourner** : sans lui, FortRise se ferme après « Initializing Steam » et Steam relance un `TowerFall.exe` **sans mods**. Tuer ce TowerFall et relancer une fois Steam démarré.
- Le processus s'appelle **`FortRise`** (`Get-Process TowerFall*` dit à tort que le jeu est fermé).
- Eric a autorisé : `Get-Process FortRise | Stop-Process -Force` puis `Start-Process "C:\Program Files (x86)\Steam\steamapps\common\TowerFall\FortRise\FortRise.exe"`. Compter 20 à 55 s (une vingtaine de mods se relient). Plus de 4 manettes : `FortRise8.bat` (pose `FNA_GAMEPAD_NUM_GAMEPADS=8`) et ne jamais retirer `Ebe1.Gamepads`.
- **Liste noire** `FortRise\Mods\blacklist.txt` : c'est la config de jeu d'Eric. Copier, modifier (retirer `"Ebe1.Probe"` pour piloter ; ajouter `Ebe1.Accelerate`, qui choisit et valide une tour tout seul, pour naviguer dans la carte), puis **restaurer la copie** en fin de test. `Ebe1.Weapons` est en liste noire chez lui.
- Si Eric joue ou travaille (fenêtre réduite plusieurs fois) : préférer le journal aux captures.

## Le journal

`FortRise\Logs\<date>.txt` : chaque ligne datée, niveau, nom du mod. Chercher après chaque lancement : le mod chargé, « non accroché » / « non inscrit » (gabarit), `Exception`, `Resource path ... not found`, `An item with the same key` (doublon de déploiement). Un mod au `meta.json` refusé (tiret dans le nom) n'y laisse **aucune** ligne.

**Les vraies exceptions** d'un plantage sont dans `TowerFall\error_log.txt` (les plus récentes EN TÊTE), pas dans le journal FortRise, qui ne montre que la fermeture (« has been unloaded ») — l'écran d'erreur de FortRise passe par ImGui. Un plantage natif (accès mémoire, pilote) n'est que dans le journal Application de Windows (`.NET Runtime`, id 1026, avec la pile). Un jeu « qui répond » mais à 0 % de processeur : chercher une fenêtre `#32770` (boîte modale) du processus par `EnumWindows` et lire son texte.

## Piloter avec le mod Probe (`tf-mod-fortrise-probe`, `Ebe1.Probe`)

Probe absent ou à reconstruire, format complet de `state.txt`, fonctions PowerShell `Send-Probe` / `Wait-Probe` : [probe.md](probe.md).

- `FortRise\Saves\Probe\state.txt` dit ce qui est affiché (`scene=`, `ui.selected`, `players=`, `inputs=`, `active=`, `queue=`, `auto=`, `time=`).
- `FortRise\Saves\Probe\input.txt` reçoit des ordres, un par ligne : `Touche images`, `wait N`, `clear`, `join n` / `take n` / `release n` (emplacements de manette), `auto off|on|N`. Le fichier est **consommé**.
- **Toujours comparer `time=` à l'heure réelle** : jeu fermé ou en pause, l'état reste figé sans le dire. `input.txt` encore là = personne ne l'a lu. Un ordre laissé en plan se jouera au **prochain** démarrage : le retirer en partant.
- Le clavier du jeu est coupé quand la fenêtre n'a pas le focus (Probe contourne ; `active=` le dit). `queue=` qui ne baisse pas alors que `time=` avance = symptôme exact.
- Touches menu (clavier par défaut) : directions = flèches, **valider = `C`** (saut), **retour = `X`** (tir), start = `Enter`, alt = `LeftShift` (esquive). Un profil Archer peut changer ce mappage.
- **En jeu, jamais `Enter`** (= pause ; l'archer ne bouge plus alors que `holding=Right`). Passer l'intro de manche : `C`.
- **Une validation à la fois**, en relisant `state.txt` entre deux (enchaîner les `C` à l'aveugle a fini dans TournamentScene). Les déplacements peuvent se grouper.
- Manettes virtuelles de Probe : emplacement 1 au **pavé numérique** (`NumPad8/2/4/6`, `NumPad0` valider, `NumPad1` retour, `Add` start), suivants `F13`–`F23`. Lire `inputs=` avant de `take` : on débranche sinon quelqu'un. Trois manettes branchées → le clavier passe en 3 : `take 2` + `F17`.
- Probe passe seul le carton du titre, le ralenti INSTANT REPLAY et l'écran des résultats (`auto`).
- `TreasureTrace` de Probe journalise le tirage des coffres (vérifier un pickup).

**Chemin jusqu'à une partie** (vérifié) : `Enter` (PressStart, et SavingInfoScene) → menu principal / `C` sur Versus → écran WiderSet (Standard/Wider ; `Right` pour Wider) / `C` → **rollcall : deux archers minimum**, chacun valide sur sa manette (`C` clavier + `take n` puis touche de la manette virtuelle ; LoaderAI y donne une IA, `Down` sur la case fait défiler les types, HUMAN puis les IA dans leur ordre d'inscription, qui change d'un lancement à l'autre) / `Enter` → réglages du match, curseur sur BEGIN ; `Up` ×3 = sélecteur de mode, `Right` pour les modes (LMS, HH, TDM, Warlord, puis ceux des mods) ; `Up` puis `C` = variantes / `Enter` → carte des tours (catégories : `Left` ×3 puis `C`) → manche / `C` passe l'intro.

## Capturer la fenêtre

- La fenêtre du jeu est de classe **`SDL_app`** ; `MainWindowHandle` du processus est la **console** de journal. Énumérer les fenêtres (EnumWindows) et prendre celle de classe SDL (ou la plus grande).
- Capturer sans voler le focus : `PrintWindow(hwnd, hdc, 2)` (PW_RENDERFULLCONTENT) dans un Bitmap de la taille de `GetWindowRect`. `CopyFromScreen` photographie ce qui est devant (souvent l'app Claude). Fenêtre réduite : `ShowWindow(h, 4)` (SW_SHOWNOACTIVATE), capturer, puis `ShowWindow(h, 7)` pour la réduire de nouveau. `SetForegroundWindow` peut mettre la manche en pause.
- Les IA tuent vite un archer inerte (~5 s) : capturer dès le début de manche.
- Script à réécrire au besoin (Add-Type user32 : EnumWindows, GetClassName, GetWindowRect, PrintWindow, ShowWindow), une trentaine de lignes, dans le scratchpad de la session.

## Envoyer des touches sans Probe

`keybd_event` avec **scancodes matériels** (`KEYEVENTF_SCANCODE = 0x08`) : SDL3 ignore les codes virtuels seuls. Flèches : ajouter `KEYEVENTF_EXTENDEDKEY = 0x01`. Maintenir ~140 ms (`SendKeys` relâche trop vite). Scancodes : Entrée 0x1C, Haut 0x48, Bas 0x50, Gauche 0x4B, Droite 0x4D, C 0x2E, X 0x2D, Maj gauche 0x2A. Cela demande le focus : Probe est préférable.

## Mesurer plutôt que juger à l'œil

Instrumenter (compteurs d'appels, valeurs au moment du dessin) et lire les nombres : c'est ce qui a résolu chaque enquête difficile du dépôt (archers invisibles d'Upscale, poussière inlinée, HUD fantômes). Un réglage de diagnostic muet par défaut (`Diagnostic`, traces sous condition) vaut mieux que des lignes retirées puis remises.

## Compte rendu

Dire ce qui a été vu en jeu, ce qui ne l'a été que dans le journal, et ce qui n'a pas été vu (Wider, équipes, 8 joueurs, Upscale, IA, humain qui vise). Remettre la liste noire, retirer `input.txt`, et laisser le jeu dans l'état où Eric l'a trouvé.
