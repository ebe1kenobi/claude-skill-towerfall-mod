# Menus, écrans, popups, textes

Exemples : `tf-mod-fortrise-archer` (écrans complets : `UI/`, `Core/MenuNav.cs`, `UI/Dialogs.cs`, `UI/VirtualKeyboard.cs`, `Patches/MyMainMenu.cs` lame ARCHER, `Patches/MyRollcallElement.cs`), `tf-mod-fortrise-gamemode-juggernaut` (popup Y: RULES), `tf-mod-fortrise-variant-storm` (popup de variante), `tf-mod-fortrise-record` / `-variant-randomarena` (écran des scores), `tf-mod-fortrise-tournament` (`Core/Tournament/TournamentText.cs`, textes dynamiques), `tf-mod-fortrise-poto` (`MyVersusAwards.FontSafe`), `tf-mod-fortrise-loader-ai` (rollcall).

## Trois niveaux d'interface, du plus simple au plus lourd

1. **Réglages FortRise** (`ModuleSettings.Create`, voir squelette-et-deploiement.md) : rien à dessiner, accessibles par Mods > le mod.
2. **Popup sur un élément existant** : Y: RULES sur le bouton de mode (modes-de-jeu.md), SETTINGS/Alt2 sur une case de variante (variantes.md). C'est ce qu'Eric préfère pour ce qu'on règle juste avant de jouer.
3. **Écran à part** : un état de `MainMenu` (ci-dessous).

## Un écran = un état de MainMenu

```csharp
// Dans le constructeur du module :
context.Registry.MenuStates.RegisterMenuState("ProfilesList",
    new MenuStateConfiguration { MenuStateType = typeof(UIProfilesMenu) });

public class UIProfilesMenu : CustomMenuState
{
  public UIProfilesMenu(MainMenu main) : base(main) { }
  public override void Create()  { Main.BackState = …; Main.TweenBGCameraToY(2); /* Main.Add(items) */ }
  public override void Destroy() { /* oublier ses références */ }
}

// Y aller :
menu.State = ModRegisters.MenuState<UIProfilesMenu>();
```

- L'identifiant final passe par une file interne : relire `ModRegisters.MenuState<T>()` à chaque besoin, ne pas le mémoriser au chargement.
- `MainMenu` instancie l'état lui-même : passer un argument par un champ statique (`UIProfilesMenu.Editing`).
- Les éléments sont des `MenuItem` (`BladeButton`, lignes sur mesure comme `UIMenuRow`) chaînés par `UpItem/DownItem/LeftItem/RightItem` ; `ToStartSelected` choisit la ligne surlignée en arrivant.
- **Ajouter une lame au menu principal** : postfixe `MainMenu.CreateMain`, retrouver les `BladeButton` existants (calque -1, y compris la file `toAdd`), décaler et rechaîner — voir `MyMainMenu.InsertProfilesBlade`. Si la disposition est inattendue, ne rien ajouter plutôt que superposer. Les lames se suivent sans interstice et QUIT touche le bas : il n'y a pas de place pour une deuxième lame de mod.

## Le bouton retour : pièges

`MainMenu.Update` fait `base.Update()` (toutes les entités) **avant** de lire `MenuInput.Back`, dans la même image, et `MenuInput.Back` n'est pas consommé.

- Une entité qui traite le retour et rend la main à MainMenu au passage fait **remonter d'un cran ET quitter l'écran**. Règle : soit l'écran garde `BackState == State` et gère tous les niveaux lui-même, soit — mieux — on n'intercepte pas : naviguer entre deux listes est une ligne de menu, et le retour ramène d'où l'on vient.
- **Modales FortRise** (`UIModal`) : `OnBack` est appelé de façon synchrone pendant `base.Update()` ; remettre `MainMenu.CanAct = true` sur-le-champ rend un Back encore enfoncé. Réactiver `CanAct` **à l'image suivante** (petite entité qui le fait dans son premier Update, `Dialogs.Reactivate` d'Archer), ou restaurer dans `Removed()` (déjà différé). `MenuInput.Clear()` ne remet pas `Back` à zéro.
- `BackState` écrit en dur dans `Create()` est faux dès qu'un écran s'atteint de deux endroits : pile de navigation `MenuNav` (`Push` pour descendre, `Switch` pour une bascule, `Arrive(main, repli)` au début de chaque `Create()`).
- `RemoveOldMenuItems` (12 images après une transition) supprime les `MenuItem` dont `CreatedState != state` ; `CreatedState` est fixé dans `Added()`. Des lignes ajoutées juste avant un changement d'état entrent après lui et ne sont jamais nettoyées (elles restent affichées dans l'écran suivant). Une ligne sélectionnée par code hors transition a `MenuItem.MainMenu == null` dans son `OnSelect` : poser caméra et guide de boutons à la main.

## Positionner : la caméra de l'UI

`MainMenu.UILayer` (couche -1) est une couche **à caméra** que les écrans qui défilent déplacent (`TweenUICameraToY`, `MaxUICameraY`). Une entité posée en absolu reste là où la liste était : invisible dès qu'on a défilé, sans aucune erreur. Pour qu'une popup reste à l'écran : `Position = MainMenu.UILayer.Camera.Position + ancrage (+ décalage animé)` à chaque image.

En partie, le HUD est sur la couche 3 (coordonnées d'écran 320×240 ; WiderSet décale de 50 px, voir rendu-hd-shaders.md).

## Popup en jeu ou au menu (motif du dépôt)

Une `Entity` (ou `MenuItem` pour les variantes) qui, dans `Added()`, désélectionne son bouton propriétaire, fait `menu.CanAct = false` et joue `Sounds.ui_pause` ; dans `Update()`, `MenuInput.Update()` puis Haut/Bas pour la ligne, Gauche/Droite pour la valeur (`Sounds.ui_move1`, `ui_click`), Valider/Retour pour fermer par `RemoveSelf()` ; dans `Removed()`, `SaveSettingsNow()`, `MenuInput.Clear()`, `CanAct = true`, re-sélection du propriétaire. Fond `Draw.Rect(0,0,320,240, Color.Black * 0.8f)`, titre en `Draw.OutlineTextCentered(TFGame.Font, …, 2f)`, valeur sélectionnée en jaune `FFEC5E`, aide en gris. Les lignes sont des objets `{Title, Hint, Read, Nudge}` relus à chaque image (voir `UIVersusJuggernautPopup`).

## Textes

- `TFGame.Font` (police « Archer ») n'a qu'un petit jeu de caractères : **pas d'accents, pas de flèches `→ ▲ ▼`, pas de `œ`**. Un caractère absent fait lever `SpriteFont.MeasureString` (`Text contains characters that cannot be resolved`) donc `Draw.Text*` en plein rendu. Tout texte dynamique (noms de joueurs, réponses d'un serveur, noms de fichiers) passe par un filtre sur `TFGame.Font.Characters` (`TournamentText.Safe` du mod tournament, `MyVersusAwards.FontSafe` de Poto) ; dans les littéraux, écrire `->`, `^`, `v`.
- Écrire les libellés en MAJUSCULES (le jeu le fait pour les variantes, `CreateHeader` ne le fait pas).
- `Draw.TextCentered`, `Draw.OutlineTextCentered`, `Draw.Text` ; mesurer avant de placer quand la valeur est longue.
- Clavier virtuel pour saisir un nom : `UI/VirtualKeyboard.cs` d'Archer (ou `ISettingsCreate.CreateInput` dans les options).

## Guides de boutons

`MainMenu.ButtonGuideA..D.SetDetails(MenuButtonGuide.ButtonModes.Alt2, "SETTINGS")` dans un postfixe d'`OnSelect` (le jeu vient de poser les siens). Écran des scores : boutons pris et contournement dans modes-de-jeu.md.

## Rollcall (sélection des archers)

Patchs dans `MyRollcallElement` (Archer, LoaderAI). Le nombre de cases affichées dépend du mode WiderSet : lire `Teuria.WiderSet.WiderSetModule.IsWide` par réflexion, **pas** `TFGame.Players.Length` (8 dès que WiderSet est installé). Placement d'un texte sur le portrait différent en Wider (LoaderAI : dy -52 en 4 joueurs ; dx +14 / dy -26 en Wider).
