# IA (LoaderAI) et physique de l'archer

Exemples : `tf-mod-fortrise-loader-ai` (le chargeur : cases du rollcall, `Input : KeyboardInput`, `AgentAdapter`), `tf-mod-fortrise-ai-kepler` (graphe de figures simulées, A* en images, tir, réflexes ; dépôt git, gros README), `-ai-nova` (simulation courte + réflexes), `-ai-jimmy` (figures mesurées à la main), `tf-mod-fortrise-ia-training` (apprentissage par renforcement en Python, export de modèles en mods).

## Écrire une IA

1. Dépendance **obligatoire** à `LoaderAI` dans `meta.json` (`optionalDependencies` : `Teuria.WiderSet`).
2. Copie locale de l'interface `ILoaderAIModApi` (namespace `TFModFortRiseLoaderAI`) avec `RegisterAgent(IList<IAgentLogic>)` et `CanAddAgent()`.
3. Résoudre au constructeur (dépendance obligatoire, déjà inscrite) : `context.Interop.GetApi<ILoaderAIModApi>("LoaderAI")`.
4. Inscrire les agents **plus tard**, quand `CanAddAgent()` devient vrai (Kepler : préfixe d'un `Update` du jeu, une seule fois) : 8 instances (le maximum avec WiderSet).
5. `IAgentLogic` : `Type` (nom affiché, ex. `"KEPLER"`), `Initialize(index, KeyboardInput)`, `SetLevel(Level)`, `List<int> Update()` qui rend les 11 valeurs indexées par les constantes `X`, `Y`, `JUMP_CHECK`, `JUMP_PRESSED`, `DODGE_CHECK`, `DODGE_PRESSED`, `SHOOT_CHECK`, `SHOOT_PRESSED`, `ALT_SHOOT_CHECK`, `ALT_SHOOT_PRESSED`, `ARROW_PRESSED`.

**Piège des appuis** : `AgentAdapter` recopie `*_PRESSED` tel quel à chaque image. Un appui tenu deux images = deux appuis. Esquive : second appui = **annulation** (garde l'élan, c'est l'hyper) → une IA qui « tenait » l'appui trois images n'attrapait plus rien. Appui sur **une** image, maintien par `*_CHECK`.

Reconnaître un archer IA : sa manette est une classe hors du namespace `TowerFall` (`TFModFortRiseLoaderAI.Input`). Utile pour ignorer les IA dans les emotes, les ordres simultanés, etc. L'ordre d'inscription NOVA/JIMMY/KEPLER change d'un lancement à l'autre (lire `RegisterAgent type=` dans le journal avant de compter les crans au rollcall).

## Simuler : la vraie physique (relevée dans le décompilé, validée à 0,001 px)

- **Pas variable** : tout avance de `Engine.TimeMult` (≈1, 0,33–1,008 en réalité). Prévoir plusieurs images avec la **médiane** des TimeMult récents, pas la moyenne. Un compteur de 20 finit à la 20e ou 21e image : à absorber par la replanification.
- **Boîte** `WrapHitbox(8, 14, -4, -6)` (sol cherché à y+8) ; accroupi (8, 6, -4, 2). Positions **entières** : `Actor.counter` accumule, `Math.Round`, déplacement pas à pas.
- `OnGround` est calculé **en tête** d'Update : juste après un saut il vaut encore vrai (Speed.Y = -3,2). « Posé » = OnGround **et** Speed.Y ≥ ~0 (seuil > -0,02 : `sin(π)` laisse -1e-7).
- Ordre de `NormalUpdate` : accroupi → horizontal (freinage si le stick contredit la vitesse, puis accélération) → gravité → esquive → saut (grâce, puis murs à 2 px) → Facing → MoveH/MoveV → accrochage aux rebords.
- Esquive : 20 images, maintien +5, second appui = annulation (`canHyper`), recharge 25 images **à partir de la sortie**, prises qui figent 10 images ; glissade = esquive accroupi au sol, ×1,4. Rattraper une flèche = être en esquive quand elle touche (boîte 12×16), pas de bouton.
- Plateformes traversables (`JumpThru`, 5 px, pas Solid), plateformes mobiles (Solid, 0,4/image, mises à jour avant les archers), boue, glace, braises (rebond, pas mortelles), tremplins (-4,3), ailes : voir `towerfall-physique-archer` dans la mémoire et la physique de Kepler.
- `LedgeGrabUpdate` est dans `archive\Towerfall_decompile\TowerFall\Player.cs`, **pas** dans la copie GOG.
- Écrasement : au contact, le plus haut d'au moins 10 px (hauts comparés à l'image d'avant) gagne si `haut.Speed.Y >= 0 || bas.Speed.Y < 0`.
- Flèche : 25 images droit (en tournant vers une cible proche), puis gravité 0,2, chute max 5,5. Bombe : explose 50 images après le tir, 35 px, l'esquive ne protège pas.
- **Taille du monde** : `level.Tiles.Grid` (CellsX × CellWidth), pas `Screen.Width` (faux sous Upscale) ni `WrapMath` (faux en Wider/Zoom). Lire les bords de miasma dans `leftHitbox/rightHitbox`, pas 320.
- `PlayerCollider` ne veut pas dire mortel. Les solides peuvent avoir un collider `Grid` (LightWalls) : les verser case par case.

## Accélérer la simulation (RL)

FortRise 5 bride à 60 i/s (`Engine.IsFixedTimeStep` vrai). Couper le pas fixe pendant l'entraînement **et** imposer `TimeMult = 1`, `DeltaTime = 1/60` en préfixe de `Level.Update` (setters privés d'`Engine`). Journaliser le TimeMult moyen pour vérifier. Les journaux bavards ralentissent aussi le jeu (mode léger de Kepler : bilans seulement).

**Entraînement fenêtre réduite (FortRise 5.5.0)** :
- Le module interne `FortRise.ImGui` démarre une image ImGui dans un postfix d'`Engine.Draw` ; fenêtre réduite, la taille est négative → boîte native « Assertion failed … Invalid DisplaySize value » qui fige le jeu. Sauter `FortRise.ImGuiLib.ImGuiModule.Engine_Draw_Postfix` (type trouvé dans l'AppDomain) tant que `SDL_GetWindowFlags` (par réflexion dans `SDL3.SDL` de FNA.dll : un `DllImport("SDL3")` de mod est détourné vers `_RelinkerCache` et échoue) dit `SDL_WINDOW_MINIMIZED` (0x40).
- **Ne pas couper le dessin** (`SuppressDraw`) fenêtre réduite : FNA3D ne libère les textures qu'à la présentation d'une image ; chaque rechargement de niveau garde les siennes (+100 Mo GPU / 30 s), puis « Failed to create texture » ou accès mémoire dans `LightingLayer.RenderLightCanvas`. Mesurer avec `Get-Counter "\GPU Process Memory(pid_N*)\Dedicated Usage"`. Sauter `RenderLightCanvas` casse la fin de niveau (« Disposing target that is still bound »).
- Lancer un entraînement long par `Invoke-CimMethod Win32_Process Create` : un processus lancé depuis l'app Claude meurt quand elle se met à jour.
- **Lancer le jeu d'entraînement en D3D11** (`FNA3D_FORCE_DRIVER=D3D11`, dans cmd : `set "FNA3D_FORCE_DRIVER=D3D11"&& FortRise.exe` - sans guillemets, l'espace avant `&&` entre dans la valeur et FNA3D ne trouve plus de pilote) : par défaut SDL_GPU/Vulkan présente synchronisé à l'écran dès que la fenêtre est réellement visible, même `SynchronizeWithVerticalRetrace = false` appliqué (vu sur portable Optimus GeForce + Intel) → ~40 pas/s, jeu à 6 % de CPU, temps « other » du profil 2,4 ms par image. Cachée ou réduite, pleine vitesse : d'où des entraînements tantôt rapides, tantôt lents. En D3D11 : 0,15 ms, vitesse pleine fenêtre au premier plan. Le pilote se choisit avant le chargement des mods : le mod ne peut que journaliser un avertissement.
- Pendant un entraînement, ne garder actifs que l'environnement, les IA adverses et leurs dépendances (liste noire générée à partir des `meta.json`, celle du joueur sauvegardée puis remise) : un mod mis à jour par ailleurs, ou qui fige une manche (fatalities) ou l'enregistre, perturbe l'entraînement.
- **Ne jamais changer le sens d'une observation déjà apprise.** Donner à un réseau entraîné la position de l'ennemi par le bord le plus proche (`WrapMath.Shortest`) au lieu de l'écart brut l'a fait foncer vers des bords bouchés (0 % → 55 % des cas), et 3 M de pas n'ont pas suffi à corriger. Ajouter plutôt une entrée neuve, à poids nuls. Avant un long entraînement, rejouer des situations enregistrées dans le réseau avec les nouvelles entrées : l'effet se voit en une minute.
- LoaderAI : changer le type d'IA d'un emplacement en pleine partie (`SetPlayerType`) donne un agent qui n'a jamais reçu `SetLevel` → `NullReferenceException` dans `Agent.Play`. Corrigé dans LoaderAI (`EnsureLevel` avant `Play`).

## Remplacer une manette

`TFGame.PlayerInputs[i] = monInput` (classe dérivée de `PlayerInput`/`KeyboardInput` qui surcharge `GetState()`) : Arcade le fait pendant une fatality, Orders rejoue une manette enregistrée (transpileur sur l'unique `GetState` de `Player.Update`, car original et fantôme partagent le même index). Rendre la manette d'origine à toutes les sorties.

## Vérifier une IA

Partie IA contre IA ou contre le clavier (rollcall : `take` de Probe + flèches pour choisir le type, voir verification-en-jeu.md), bilans dans le journal, plusieurs tours. Pour Kepler, le README tient les chiffres de référence (poses, ratio réel/prévu, temps de décision).
