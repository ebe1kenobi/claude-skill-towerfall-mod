# Harmony, cycle de vie des entités, pièges du moteur

## Poser un patch

```csharp
public class MyVersusModeButton : IHookable
{
  public static void Load(IHarmony harmony)
  {
    harmony.Patch(
        AccessTools.DeclaredMethod(typeof(VersusModeButton), nameof(VersusModeButton.Update)),
        prefix: new HarmonyMethod(typeof(MyVersusModeButton), nameof(Update_patch)));
    // Méthode protégée/privée : nom en chaîne. Surcharge : préciser les types.
    harmony.Patch(AccessTools.DeclaredMethod(typeof(VariantToggle), "OnSelect"),
        postfix: new HarmonyMethod(OnSelect_patch));
  }

  public static bool Update_patch(VersusModeButton __instance) { … return true; } // false = saute l'original
}
```

- Une classe `My<ClasseDuJeu>` par classe patchée, listée dans `Hookables`. Chaque corps de patch dans un try/catch qui journalise : une exception dans un patch de `Render`/`Update` tue la partie.
- Champs privés : `AccessTools.FieldRefAccess<T, F>("nom")` (rapide), `Traverse` ou `DynamicData` (lent : **jamais dans un chemin de rendu**, ça a fait ramer Upscale). Setter privé d'une auto-propriété : `FieldRefAccess<LightingLayer, float>("<Alpha>k__BackingField")`.
- Paramètres liés **par nom** (`__instance`, `__result`, `ref float panX`, `___champPrive`). Vérifier les vrais noms dans le décompilé ou au Cecil : un mauvais nom lève au chargement.
- Finaliseur (`finalizer:`) pour rétablir un état même si l'original lève (LightWalls rallume `Collidable` ainsi ; un postfixe sauterait).
- Transpileur quand il faut changer un seul appel au milieu d'une méthode (Orders remplace l'unique `callvirt PlayerInput::GetState` de `Player.Update`).
- `Priority.Last` / `Priority.First` quand un autre mod a un préfixe sur la même méthode (WiderSet en a beaucoup).

## Les patchs qui ne font rien, sans erreur

- **Inlining** : une méthode d'une ou deux lignes est recopiée par le JIT dans ses appelants ; le patch ne touche que l'original autonome. Cas réels : `SFX.CalculatePan`, `Player.HUDRender` (appelée 5 fois dans `GameplayLayer.BatchedRender`), `ParticleSystem.Emit` (recopiée dans `Player.Jump`), `GraphicsComponent.DrawOutline(int)`. **Remède : patcher l'appelant, ou l'appelé plus gros** : `ArrowHUD.Render`, `Monocle.ParticleType.Create(ref Particle, Vector2, float)` (passage obligé de toute particule ; postfixe `particle.Active = false` pour l'éteindre), `DrawOutline(Color, int)`, `SFX.Play` en préfixe pour corriger `panX`.
- **`AccessTools.DeclaredMethod` ne remonte pas la hiérarchie** : `Player.Render` n'existe pas (héritée de `LevelEntity`) → null → « Null method » au démarrage. Pour dessiner sur un archer : `Player.DoWrapRender` (appelée une fois par copie quand l'écran boucle).
- Diagnostic : quand trois mesures disent « l'effet vient d'ailleurs », soupçonner le point d'observation. Un préfixe jamais appelé et un préfixe qui ne voit rien donnent le même journal. Compter les appels avant de conclure.
- **Deux DLL au même MVID** : MonoMod (sous Harmony) range les modules par MVID. Deux mods tirés du même gabarit réécrit par Cecil (noms d'assembly et d'espace de noms changés, MVID gardé) : la liste des patchs montre les deux postfixes, mais seul celui du mod chargé en dernier s'exécute, deux fois. Rien dans le journal. Remède : `assembly.MainModule.Mvid = new Guid(md5(nom du mod))` à la réécriture (cas des IA exportées par RLEnv, 2026-12-19).

## Ordre entre mods

L'ordre de chargement des mods **change d'un lancement à l'autre**. Deux postfixes de mods différents sur la même méthode passent dans un ordre imprévisible : ne jamais en dépendre. Exemple : le public d'Ambiance (postfixe de `Screen.PadRender`) disparaissait un lancement sur deux parce qu'Upscale agrandit tout ce qui est dessiné entre son préfixe et son postfixe. Remède dans rendu-hd-shaders.md (annuler l'échelle d'Upscale lue par réflexion).

## Cycle de vie des entités (Monocle)

- **Ajout différé** : `Scene.Add` / `Layer.Add` empile dans `toAdd` ; `entity.Scene` n'est posé qu'au `UpdateEntityList()` du **début de l'image suivante**. Une entité créée pendant l'update d'une autre a `Scene == null` tout le reste de l'image. `Scene == null` ne veut donc pas dire « partie » : tenir un drapeau `Seen` et ne conclure à la disparition que sur `Seen && Scene == null`. (Ce piège a cassé tout le clonage du mod Power.)
- **Fin de manche** : `Layer.End()` appelle seulement `SceneEnd()` sur chaque entité. **Ni `Removed()`, ni `Scene = null`.** Un registre statique `Dictionary<int, X>` par `PlayerIndex` garde les entités de la manche d'avant, qui ont l'air vivantes. Règle : vérifier que l'entité appartient au `Player` courant **et** à la `Scene` courante (recréés à chaque manche) ; relayer `SceneEnd()` vers le nettoyage en plus.
- **Une seule entité gardée retient tout son `Level`** (`Entity.Level`/`Scene`, session, `LightingLayer` et sa cible de rendu) : un `HashSet<Arrow>` ou une liste d'entités dans un objet qui survit aux niveaux (agent IA, module, statique) fuit ~0,5 Mo de RAM + 0,2 Mo de GPU par niveau. Purger sur `MarkedForRemoval || Scene == null` ne suffit pas (la fin de niveau ne pose ni l'un ni l'autre) : vider quand le `Level` change. Pour trouver le coupable : `WeakReference` sur chaque `Level`, `GC.Collect()`, puis parcours en largeur par réflexion depuis les champs statiques de tous les assemblages. Trois à cinq vieux niveaux vivants sont normaux (`Monocle.Cache`, `Mud.splashCache`).
- Libérer les ressources GPU (Canvas de `Tilemap`, `RenderTarget2D`) dans `Removed()` **et** `SceneEnd()`.
- État par archer : `ConditionalWeakTable<Player, Etat>` plutôt qu'un tableau statique par index (Pillage). La manche courante se relit à chaque appel : `level.Session.RoundLogic as MaRoundLogic`.
- Vider l'état statique à `Session.StartGame`, au début et à la fin de chaque manche (Weapons : `Loadout`).

## Les doubles sont de vrais `Player`

Les clones du mod Power sont des `Player` du **même `PlayerIndex`** que leur modèle. Donc :
- tout ce qui est appelé depuis `Player.Update` tourne **une fois par corps** (durées qui fondent 4× trop vite) — ce qui doit tourner une fois par image va dans le préfixe de `Level.Update`, ou se dédoublonne par `Scene.FrameCounter` ;
- tout registre par index est écrasé par les doubles ;
- `Level.LivingPlayers` les compte : une manche ne finit pas tant qu'un double vit.

Penser aussi aux fantômes d'Orders, aux poulets de Chicken (Actor, pas Player), aux archers IA (manette hors namespace `TowerFall`).

## Couches d'un Level

Un `Level` ne déclare que **-3, 0, 2, 3, 4, 10**. `Scene.Add` fait `Layers[entity.LayerIndex].Add` sans garde : couche 1 → `KeyNotFoundException: The given key '1'`, qui emporte la suite de la mise en place (salle sans joueurs). -3 = fond (`bgGameLayer`), 0 = monde (`GameplayLayer`), 2 = lumières, **3 = HUD** (coordonnées d'écran), 4 = pause. `MainMenu.UILayer` = -1, couche à caméra (voir menus-et-interface.md).

`GameplayLayer.BatchedRender` dessine le compteur de flèches **5 fois** (±320, ±240) pour le bouclage de l'écran : sur un niveau plus grand qu'un écran, ces copies apparaissent dans les murs. Filtrer les copies `wrapped` (mais `Player.HUDRender` est inlinée : remplacer `BatchedRender` comme le mod Zoom, ou patcher `ArrowHUD.Render`).

## Temps

- Pas de temps variable : `Engine.TimeMult` (≈1) multiplie vitesses et compteurs ; `Engine.TimeRate` est le vrai ralenti. Pour une durée en secondes réelles, diviser par `TimeRate` et exclure intro/pause/fin (Arcade `RoundClock`).
- Sous FortRise 5, `Engine.IsFixedTimeStep` est vrai à l'exécution (bridé à 60 i/s). Pour accélérer (entraînement RL) : le couper **et** imposer `TimeMult = 1` en préfixe de `Level.Update`, sinon la physique saccade.
- Caler sur de l'audio : accumuler du temps réel, pas des images (TimeMult plafonne à ~1 et absorbe le retard).

## Pièges de l'API Monocle/TowerFall

- `Calc.Random.Range(min, add)` : **amplitude**, pas maximum. Intervalle : `Range(a, b - a)` ; symétrique : `Range(-x, 2 * x)`.
- `Player.Aiming = true` forcé tire une flèche à chaque image où le tir n'est pas tenu : avaler `ShootArrow` pendant l'effet et remettre `Aiming = false` à toutes les sorties.
- `Player.AimDirection` est arrondi à 8 directions (sauf FreeAiming) ; angle brut : `TFGame.PlayerInputs[i].GetState().AimAxis`.
- `new Player(..., flash: true)` en pleine manche = invulnérable à vie (le clignotement n'a pas de durée). Voir modes-de-jeu.md.
- `PlayerCollider` ne veut pas dire mortel (cadavres, lanternes, mannequins le portent).
- Un `Solid` posé par un mod doit **hériter de `Solid`** : le jeu fait `castclass Solid` sur toute entité étiquetée Solid. `Solid.OnlyPlayerIndex` sert au Prism : ne pas le détourner.
- `Collide.Check(a, b)` ne teste que `b.Collidable` : couper `Collidable` sur les autres ne fige pas un acteur contre le décor.
- `PlayerInventory(Player)` partage l'`ArrowList` : copier (`new ArrowList(p.Arrows)`) pour un fantôme.
- `MenuInput.Back` n'est pas consommé : deux lecteurs dans la même image le voient tous deux (menus-et-interface.md).

## Lire le code du jeu

- Décompilé : `D:\__dev\code\archive\towerfall_decompile_gog\TowerFall\*.cs` (attention : `Level.CoreRender` y a été modifié — vérifier l'IL en cas de doute).
- DLL sans source (WiderSet 0.9.0) : Mono.Cecil du cache NuGet (`~/.nuget/packages/mono.cecil/0.11.4/lib/net40`) chargé dans PowerShell 5.1 pour lister types, méthodes et IL. `dnSpy.Console.exe` plante sans vraie console.
- FortRise : `D:\__dev\code\FortRise-5.3.4\TowerFall.FortRise.mm\` (`Core\Registry\*`, `Patches\patch_*.cs` pour ce que FortRise ajoute aux classes du jeu).
