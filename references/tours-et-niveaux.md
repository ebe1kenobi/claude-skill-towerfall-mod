# Tours, niveaux, murs

Exemples : `tf-mod-fortrise-tower-oceandrive` (tour sans code générée en Python : `generate.py`, `levels.py`, `tiles.py`, `check.py` ; README), `tf-mod-fortrise-tower-limoges` (même chaîne, chaque finesse dessinée en entier), `tf-mod-fortrise-variant-randomarena` (tours et thème inscrits par code, arènes générées, `ArenaGenerator.cs` testable hors jeu), `tf-mod-fortrise-zoom` (niveau 2× plus grand qu'un écran), `tf-mod-fortrise-power` (`Core/WallRaise.cs`, murs aux vraies tuiles).

## Tour sans code (FortRise.Content)

```
Ebe1.OceanDrive/
  meta.json                                   dépendances FortRise 5.3.3 + FortRise.Content 5.3.0, pas de dll
  Content/Levels/Versus/<Nom de tour>/tower.xml
  Content/Levels/Versus/<Nom de tour>/00.oel … 05.oel
  Content/Atlas/GameData/tilesetData.xml     <Tileset id="OceanDrive" image="Content/Atlas/atlas/tilesets/oceanDrive.png"> + règles d'autotile
  Content/Atlas/GameData/bgData.xml          <BG id="OceanDrive"> Backdrop / ScrollLayer (speedX, opacity)
  Content/Atlas/atlas/tilesets/*.png, bgAtlas/<tour>/*.png, menuAtlas/towerIcons/*.png
```

`tower.xml` : `<theme>` **en ligne** (Name, Icon, TowerType, MapPosition, Music, DarknessColor/Opacity, Tileset `@OceanDrive`, BGTileset, Lanterns, DrillParticleColor, CrackedBlockColor, Background) + `<treasure arrows=".5">liste</treasure>`. `@Id` = `<meta name>/<Id>`. Recopier `tf-mod-fortrise-tower-oceandrive\release\Ebe1.OceanDrive\Content\Levels\Versus\Ocean Drive\tower.xml`.

Niveau `.oel` : `<level width="320" height="240" Darkness WrapMode="Both">`, `<BG exportMode="Bitstring">` (32×24 cases de 10 px), `<Solids>`, `<BGTiles exportMode="CSV">`, `<SolidTiles>`, `<Entities>`.

Ce qui a été établi en jeu :
- Les planches peuvent dépasser la taille vanilla (tuiles 40–47 en surcharge, BGTiles > 80).
- Les indices de `<BGTiles>`/`<SolidTiles>` se lisent dans les planches **du thème** : l'attribut `tileset=` du `.oel` est ignoré.
- Entités : `x` est le **centre** (miroir = 320 − x) ; `PlayerSpawn` y = dessus du sol − 10. `TeamSpawn`, `TeamSpawnA/B` sont facultatifs mais attendus par les modes d'équipe.
- Apparitions sur un côté ouvert (bouclage) : ≥ 100 px du bord des deux côtés (à 70 px une IA tuait P1 en 0,3 s).
- La tour apparaît dans la catégorie `<META NAME>` de la carte (bouton ≡, `Left` ×3 puis `C`).
- `check.py` (OceanDrive) : sauts de 4 cases max, pour que tout soit atteignable.
- Graines aléatoires stables : `crc32`, jamais `hash(str)` de Python (change à chaque lancement).
- Alpha **prémultiplié** pour les versions fines livrées à Upscale (sinon le translucide sort plein) ; une couleur d'alpha 0 efface.

## Tour ou thème par code

```csharp
IThemeEntry theme = registry.Themes.RegisterTheme("MesArenes", new ThemeConfiguration { … });
Standard = registry.Towers.RegisterVersusTower(STANDARD_ID, new VersusTowerConfiguration { … });
Wide = registry.Towers.RegisterVersusTower(WIDE_ID, "<Teuria.WiderSet>/RandomArena", new VersusTowerConfiguration { … });
```

`VersusTowerConfiguration.IsHidden` pour cacher une tour selon le mode (WiderSet ne cache rien hors Wider). Voir `ArenaTowers.cs`.

## WiderSet et les tours

- Le jeu charge **WiderSet 0.9.0** (`Mods\teuriawiderset-090`, `Teuria.WiderSet`, sans source). Mode large : `Teuria.WiderSet.WiderSetModule.IsWide`, statique, lu **par réflexion** (pas de dépendance dure).
- En Wider, WiderSet cache toute tour dont le `TowerSet` ne contient pas `<Teuria.WiderSet>` ; une tour inscrite sous `"<Teuria.WiderSet>/X"` est donc une tour large. Niveaux larges : **420×240, 42 colonnes**.
- Ne jamais coder 320 en dur : lire la largeur sur le niveau (`level.Tiles.Grid.CellsX * CellWidth`). `Screen.Width` ment (420 sous WiderSet même en Standard ; ×F sous Upscale).
- Équipes en Wider et 8 joueurs : rarement vérifiés — le dire.

## Niveau plus grand qu'un écran (Zoom, Scroll, Race)

À patcher (liste du mod Zoom) : `Calc.GetBitData` / `Calc.ReadCSVIntGrid` (dimensions ; le paramètre s'appelle `csv` dans l'un et `data` dans l'autre), canevas des `Tilemap` (`LevelTiles/LevelBGTiles.Added`), `Procedural` à faux, `OnFileChanged`, pan des `SFX.Play` (plantage hors [-1,1]), `EnforceScreenWrap`, `BuildHitList`, `LevelEntity.Render/DrawLight`, compteur de flèches copié 5 fois (`GameplayLayer.BatchedRender`), 12 fonctions `WrapMath`, miasma (bandes de 240 et bord à 320 en dur), lave (vit dans l'espace d'écran ; WiderSet la réécrit déjà, +100 en large). `VersusStart` vit dans le monde en (160,120) → le passer en couche 3. Les IA supposent un écran (Kepler lit désormais la grille).

## Remplacer le niveau d'une manche

Postfixe `VersusLevelSystem.GetNextRoundLevel` (Random Arena) : fabriquer le XML (même largeur que le niveau d'origine, décor = thème de la tour). Sur une tour procédurale (Cataclysm) le chargeur ajoute ses objets par-dessus : garder une copie détachée pour la sauvegarde. Générateur pur C# hors Monocle = testable par un banc hors jeu (600 arènes, 0 secours).

## Murs aux vraies tuiles

Écrire `grid[x, y] = true` rend une case solide sans rien dessiner. Pour l'aspect du décor, faire comme le `FakeWall` du jeu :

```csharp
// dans Added(), pas dans le constructeur (Canvas + besoin du niveau)
tilemap = new Tilemap(largeurPx, hauteurPx); Add(tilemap);
level.Tiles.LoadTilesSquare(tilemap, celluleX, celluleY, largeurCases, hauteurCases);
tilemap.Color = Color.White * alpha;
Depth = -151;   // devant les tuiles (-150)
// libérer tilemap.Canvas.Unload() dans Removed() ET SceneEnd()
```

`Grid` clone le `bool[,]` reçu : chaque mur s'autotile contre le décor d'origine, jamais contre un autre mur posé. Collider en grille fine (LightWalls : cases de 4 px sur tout le niveau) : hériter de `Solid`, taille lue sur `level.Tiles.Grid`.

## Vérifier

Chaque niveau vu en jeu (pas seulement le 00), en Standard ; Wider s'il existe une version large ; apparitions et coffres ; une IA qui s'y déplace (révèle sols invisibles et sauts impossibles). Pour une tour HD : avec Upscale en `Hd` et `Scale ≥ 3` (Eric joue d'ordinaire `Hd=false`, `Scale=2`, et sa carte n'a qu'1 Go de VRAM : pas de x6).
