# Pickups (objets de coffre) et flèches

Exemples : `tf-mod-fortrise-pickup-gravity` (le plus complet : rareté, crochet de tour, mode TEST, popup de variante), `-blackhole`, `-arrowbomb`, `-lava` (pas `-lava2`, copie à ignorer), `-rotate`, `tf-mod-fortrise-pickup-arrows` (MissileArrow : flèche + objet de coffre), `tf-mod-fortrise-weapons` (armes qui remplacent l'arc), `tf-mod-fortrise-power` (PowerPickup).

## Un pickup

```csharp
public class GravityPickup : Pickup, IRegisterable
{
  public static IPickupEntry GravityMeta = null!;

  public static void Register(IModContent content, IModRegistry registry)
  {
    GravityMeta = registry.Pickups.RegisterPickup("GravityPickup", new()
    {
      Chance = Rarity.Unit,                       // 0.001f — OBLIGATOIRE, voir plus bas
      CreatePickup = args => new GravityPickup(args.Position, args.TargetPosition)
      // args.PlayerIndex disponible
    });
  }

  public GravityPickup(Vector2 position, Vector2 target) : base(position, target)
  {
    Collider = new Hitbox(16f, 16f, -8f, -8f);
    Tag(GameTags.PlayerCollectible);
    // sprite lu ICI (premier coffre ouvert), jamais à l'inscription : pas de GPU avant
    var tex = TextureRegistry.GravityPickup?.Subtexture;
    graphic = new Image(tex ?? TFGame.Atlas["pickups/arrowPickup"]);   // repli plutôt qu'invisible
    graphic.CenterOrigin(); Add(graphic);
  }

  public override void OnPlayerCollide(Player player) { Effet(); RemoveSelf(); }
  public override void Render() { DrawGlow(); graphic.DrawOutline(); base.Render(); }
  public override void TweenUpdate(float t) { base.TweenUpdate(t); graphic.Scale = Vector2.One * t; }
}
```

`PickupConfiguration.Name`, `PickupType`, `Color`, `ColorB` sont obsolètes (la couleur et le nom passent par l'`ArrowConfiguration` pour une flèche).

## Le faire tomber des coffres

**`RegisterPickup` ne fait qu'exister** : il alloue une valeur `Pickups` et agrandit les tableaux du `TreasureSpawner`, mais la case reste à zéro. Ce qui le fait tomber, c'est un crochet de tour :

```csharp
public class TreasureRates : IRegisterable, ITowerHook
{
  public static void Register(IModContent c, IModRegistry r) => r.TowerHooks.RegisterTowerHook("GravityRates", new TreasureRates());

  // IsGlobal n'est lu NULLE PART en 5.3 : énumérer toutes les tours, depuis GameData
  // (TowerRegistry ne contient que les tours des mods).
  public HashSet<string> TargetTowers => GameData.VersusTowers.Select(t => t.LevelID).ToHashSet();

  // false = le patch tourne AUSSI sous IGNORE TOWER ITEM SET (le nom dit l'inverse).
  // Indispensable dès qu'une variante conditionne le pickup : cette variante met 1 partout.
  public bool AffectedByIgnoreTowerItemSetVariant => false;

  public void VersusTowerTreasurePatch(IVersusTowerTreasurePatchContext ctx)
  {
    Pickups p = GravityPickup.GravityMeta.Pickups;
    ctx.RemoveTreasureRates(p);                 // seul moyen d'IMPOSER un taux
    int units = TauxVoulu();                    // journaliser POURQUOI c'est 0 quand c'est 0
    if (units > 0) ctx.IncreaseTreasureRates(p, units);
  }
}
```

- Le crochet tourne dans le constructeur du `TreasureSpawner`, appelé par `Session.StartGame` : **une fois par match**, variantes déjà posées (`IVariantEntry.IsActive()` y est fiable).
- Poids tiré = `masque × Chance`. Le masque est un entier ; les mods du dépôt le comptent en **millièmes** (`Rarity.Unit = 0.001f`, le taux de l'orbe du chaos ; crans nommés d'après les objets du jeu : BOMB 0.1, SHIELD 0.5, ARROWS 1.0 — copier `Rarity.cs`).
- **`Chance` vaut 1 par défaut** : l'oublier multiplie la rareté par mille, en silence — le pickup tombe à chaque manche et **chasse les autres** pickups du tirage (symptôme signalé : « mes autres pickups ne sortent plus »). Contrôle : le mod Probe journalise `[Trésors] tirage : nom[xChance]=poids (part%)` ; un `x1` sur un pickup de mod est un oubli.
- Un taux pondéré n'a pas de plafond : « une fois par manche » ne s'exprime pas ainsi (compteur dans `CreatePickup` si on y tient).
- Mode TEST des mods pickup-* : postfixe du constructeur du `TreasureSpawner` / `GetChestSpawnsForLevel` qui force le pickup dans un coffre. Il court-circuite exclusions, jeu d'objets de la tour et `Chance` : bon pour essayer, pas pour jouer.

## Une flèche

```csharp
IArrowEntry arrow = registry.Arrows.RegisterArrows("MissileArrow", new ArrowConfiguration
{
  ArrowPickupName = "MISSILE ARROWS",
  CreateArrow = () => new MissileArrow(),
  CreateArrowPickupSprite = _ => PickupSprite(),   // sinon icône du carquois ordinaire
  ArrowPickupColor = Calc.HexToColor("FF8C2B"),     // texte au ramassage (sinon blanc sur blanc)
  ArrowPickupColorB = Calc.HexToColor("FFD08A"),
  HUD = TextureRegistry.MissileArrowHUD,            // OBLIGATOIRE, voir plus bas
});
Pickup = registry.Pickups.RegisterArrowPickup("MissileArrowPickup", arrow, new PickupConfiguration
{
  Chance = Rarity.Unit,
  CreatePickup = args => new ArrowTypePickup(args.Position, args.TargetPosition, arrow.ArrowTypes)
});
```

- **`HUD` est obligatoire malgré le compilateur** : `ArrowHUD` le lit dans son constructeur, appelé par celui de `Player`. Nul → la manche plante au lancement, pour tout le monde, seulement quand le mod est actif.
- La flèche hérite d'une flèche du jeu (`MissileArrow : BombArrow`), surcharge `ArrowType`, `Init`, `Update`, `ShootUpdate`, `CheckForTargetCollisions`, `OnCollideH/V`, `Render`.
- Le sprite de l'objet se fabrique au moment où l'objet apparaît (GPU).
- Les IA voient les flèches des mods (valeur `ArrowTypes` ≥ 11) comme des normales.

## Remplacer l'arc (Weapons)

Préfixe sur `Player.ShootArrow` (tir au relâchement, visée du jeu conservée) ; ordre : arme ramassée > arme choisie > arc ; carquois du HUD caché par `ArrowHUD.Render` pour qui ne tient pas l'arc. État par index vidé à StartGame/StartRound/EndRound, dédoublonné par `Scene.FrameCounter` (doubles du mod Power). Esquive = rattrapage : garder le geste du jeu. Ids d'armes stockés dans les profils Archer : ne jamais les renommer.

## Effets des pickups

- Effet global (gravité) : état statique remis à zéro à chaque manche (piège de fin de manche).
- Visée forcée : voir `Player.Aiming` dans harmony-et-cycle-de-vie.md.
- Murs avec l'aspect du décor : tours-et-niveaux.md (`LoadTilesSquare`).
- Lave/inondation sur un niveau large ou zoomé : lire la grille (`level.Tiles.Grid`), pas `WrapMath.AddWidth`.
