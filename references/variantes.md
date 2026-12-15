# Variantes

Exemples : `tf-mod-fortrise-variant-storm` (modèle le plus récent : variante + popup de réglages), `-night`, `-chicken`, `-lightwalls`, `-orders`, `-randomarena`, `-corpse`, `-moveordie`, `-arrowtrails`, `variants-speed`.

## Inscription

```csharp
public class Variants : IRegisterable
{
  public const string TITLE = "STORM";
  public static IVariantEntry Storm = null!;

  public static void Register(IModContent content, IModRegistry registry)
  {
    Storm = registry.Variants.RegisterVariant(TITLE, new()
    {
      Header = "EBE1 MODS",              // section commune aux mods d'Eric
      Title = TITLE,
      Flags = CustomVariantFlags.None,    // PerPlayer, CanRandom, Hidden, Unlisted, CoopBlessing…
      Icon = TextureRegistry.Icon,        // ISubtextureEntry inscrit AVANT (ordre des Registerables)
      // Description = "…",               // EXPLAIN du jeu ; occupe alors Alt2
      // Exclusions = new[] { Pickups.X }, Links = …, StartWith = flècheModee
    });
  }
}
```

`IVariantEntry.IsActive()` (lit `MainMenu.CurrentMatchSettings`), `IsActive(matchVariants)`, `IsActive(playerIndex)` pour une variante par joueur.

Le test d'activation du dépôt accepte aussi un réglage « toujours actif » :

```csharp
public static bool Activated(MatchSettings ms)
{
  try { return (ms?.Variants != null && Variants.Storm.IsActive(ms.Variants)) || Settings.activated; }
  catch { return false; }
}
```

Lire l'activation au début de manche (constructeur du `Level`, `RoundLogic.OnLevelLoadFinish`) plutôt qu'à chaque image, et la garder par manche.

## Limiter une variante à certains modes

Chicken et Zoom ne s'appliquent qu'à LMS/HH/TDM : tester `session.MatchSettings.Mode` au début de manche et ne rien faire sinon (un mode des mods peut avoir ses propres règles de mort ou d'apparition).

## Réglages sur la case : « SETTINGS » (Alt2)

Copier `MyVariantToggle.cs` + `VariantPopup.cs` de Storm :

- postfixe `VariantToggle.Update` : si la case est la nôtre, sélectionnée, et `MenuInput.Alt2` → `Selected = false`, ouvrir `VariantPopup` (`__instance.MainMenu.Add(popup)`, `popup.TweenIn()`) ;
- postfixe de `VariantToggle.OnSelect` (protégée : nom en chaîne) → `MainMenu.ButtonGuideD.SetDetails(MenuButtonGuide.ButtonModes.Alt2, "SETTINGS")` ;
- `VariantPopup` hérite de `MenuItem` (le MainMenu ne sait faire glisser/sélectionner/retirer que ça), fabriques `Bool`, `Int`, `Options`, appelle `SaveSettingsNow()` en fermant.

Pièges, tous rencontrés :
- **Reconnaître sa case sans tenir compte de la casse ni des espaces** : le jeu affiche les titres en MAJUSCULES et le titre ne revient pas toujours tel qu'on l'a posé. Comparer au titre et au nom d'inscription. Une égalité exacte échoue en silence (la popup ne s'ouvre jamais).
- **Alt2 n'est libre que si la variante n'a pas de `Description`** (sinon c'est EXPLAIN).
- **`MainMenu.UILayer` défile** : une popup posée à une position absolue devient invisible dès qu'on a descendu dans la liste. Repositionner à chaque image : `Position = MainMenu.UILayer.Camera.Position + ancrage + décalageAnimé` (animer un décalage, jamais la position). Voir `VariantPopup.Anchor()`.

## Pilotage de l'écran des variantes (tests)

Curseur sur DISABLE ALL en haut ; `Down` ×17 atteint la première case de EBE1 MODS (le compte change avec les mods installés). Les variantes cochées ne survivent pas à un redémarrage. Variantes utiles pour tester : SUDDEN DEATH (miasma), ALWAYS LAVA, START WITH RANDOM ARROWS, IGNORE TOWER ITEM SET.

## Variantes qui touchent au niveau

- Remplacer le niveau d'une manche : postfixe `VersusLevelSystem.GetNextRoundLevel` (Random Arena : arène de même largeur 320/420 que le niveau d'origine).
- Sombre / éclairage : `LightingLayer` (Storm, Night) — voir rendu-hd-shaders.md.
- Murs posés en cours de partie : hériter de `Solid` (LightWalls) ; aspect de vraies tuiles : tours-et-niveaux.md.
- Une variante qui change le monde casse souvent les IA (Kepler a dû apprendre les solides en grille pour LightWalls) : le signaler.
