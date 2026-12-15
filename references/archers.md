# Archers

Trois façons, de la plus simple à la plus lourde :

1. **Mod de contenu sans dll** (recommandé pour un archer fixe) : `meta.json` + XML + PNG, chargé par `FortRise.Content`. Exemples : `D:\__dev\code\Ebe1.Forge.GOKU\` (export de la forge), `tf-mod-fortrise-archers-originals\` (`generate.py` + `designs.py` → `release\Ebe1.Original.<ID>\`, lire son README).
2. **La forge du mod Archer** (`tf-mod-fortrise-archer`, doc complète dans `FORGE.md`) : assemble un archer à partir de 16 images choisies, l'essaie à chaud, l'exporte en mod de contenu.
3. **Par code** : `registry.Archers.RegisterArcher` (`tf-mod-fortrise-archer\VSCode\Core\ForgeRegister.cs`).

## Ce qu'est un archer (une vingtaine de planches)

| Pièce | Format | Fichier de données |
|---|---|---|
| Corps + versions rouge/bleue | 10 images côte à côte (24×24 chez la forge ; 20×20 pour les archers du jeu) | `spriteData.xml` (`sprite_string`, avec `RedTexture`, `BlueTexture`) |
| Têtes : sans chapeau / avec / couronne (+ équipes) | 5 images de 10×10 | `spriteData.xml` |
| Arc (+ équipes) | 6 images de 12×10 (prendre la planche de la voleuse : le découpage 12×10 est le sien) | `spriteData.xml` |
| Cadavre normal / bleu / rouge / flash | 6 images | **`corpseSpriteData.xml` uniquement** |
| Gemme du rollcall | `sprite_string` | **`menuSpriteData.xml`** (`ArcherPortrait.InitGem` la cherche là) |
| Gemme en jeu, viseur, statue, ailes | 40×20, 30×10, 20×20, 120×20 | `archerData.xml` / `spriteData.xml` |
| Portraits joined / notJoined (60×120), win / lose (50×50) | PNG | `archerData.xml` |

`archerData.xml` relie tout : `<Archer id="GOKU">` avec `Name0`/`Name1`, `ColorA`/`ColorB`, `LightbarColor`, `Aimer`, `Corpse` (`@IdDuSprite`), `Gender`, `StartNoHat`, `VictoryMusic`, `SFX` (index de voix du jeu), `<Sprites>` (Body, HeadNormal, HeadNoHat, HeadCrown, Bow), `<Portraits>`, `<Statue>`, `<Gems>`, `<Breathing>`. Les références `@Id` désignent un sprite du même mod ; les images se donnent par chemin `Content/Atlas/...png`. Recopier la forme exacte de `Ebe1.Forge.GOKU\Content\Atlas\GameData\archerData.xml`.

`meta.json` d'un archer sans code : pas de `dll`, dépendances `FortRise` 5.3.3 **et** `FortRise.Content` 5.3.0.

## Pièges (tous vécus)

- **L'id d'un archer ne doit croiser aucun id de sprite du jeu, casse ignorée.** `SKELETON` se chargeait sans erreur et n'apparaissait jamais (le jeu a `Skeleton`, `SkeletonBow`, `SkeletonHead`). Renommé `BONEKNIGHT`.
- **`HeadYOrigins` est obligatoire** et doit avoir **une valeur par image du corps** : `Player` le lit sans vérifier, indexé sans borne par l'image courante → plantage en plein match si le tableau est trop court.
- Cadavre déclaré dans `spriteData.xml` → introuvable → plantage **à la première mort**. Gemme déclarée en `sprite_int` → introuvable.
- `SlideHead` : faux quand le corps porte déjà sa tête dans la glissade (bases 0 et 6 du jeu), vrai quand la tête est fournie à part.
- Le costume ALT (`<AltArcher>`) n'est pas exporté par la forge : les deux ou aucun, sinon le chargement tombe.
- **Archer ajouté à chaud** (forge) : `Particles.Load()` dimensionne six tableaux (`Dash`, `HyperJump`, `LaserArrowGlow`, `LaserArrowTrail`, `PlayerDust`, `PlayerFeathers`) sur le nombre d'archers du moment → plantage **à la première esquive**. Les allonger après inscription (et les compteurs de statistiques, qui tombent en fin de match). FortRise ne peut pas retirer un archer : réutiliser l'entrée au lieu d'en inscrire un second.
- Ordre d'inscription par code : `RegisterTexture` (accepte un `Func<Subtexture>` pour une texture fabriquée en mémoire) → `RegisterSprite<string>` (corps, têtes, arc) → `RegisterCorpseSprite` → `RegisterMenuSprite` → `RegisterArcher`.
- La couronne du jeu est faite pour une grosse chevelure : chaque dessin a la sienne ; sur cheveux clairs, contour sombre.
- Le chapeau qui s'envole est une image à part ; un personnage qui porte sa tête dans le corps ne peut pas le perdre (`StartNoHat` True + tête vide).

## Versions HD (mod Upscale)

Un mod de contenu peut livrer des versions fines : `Content/Upscale/x{f}/` (même arborescence que `Content/Atlas/`) + `Content/Upscale/hd.xml`. Upscale remplace les sous-textures et réécrit `FrameWidth`/`FrameHeight` ; il ne charge que la série la plus fine ≤ son rendu. À la première image, l'atlas ne contient **aucune** texture des mods de contenu (file `PreloadedContent` vidée ~15 s plus tard) : réessayer, ne pas conclure à l'absence. Code qui **lit** des pixels de l'atlas du jeu pendant qu'Upscale tourne : demander le facteur (`IUpscaleTextureApi.GetTextureFactor`) et ramener en x1.

## Profils (mod Archer)

Le mod `Archer` (meta `Archer`, dossier `Saves/Archer`) gère les profils : nom, archer + costume, touches, sons par événement, image, couleurs, arme (Weapons), pouvoir (Power), fatalities (Arcade). Les autres mods l'interrogent par des interfaces séparées (`IProfilesModApi`, `IProfilesRosterApi`, `IProfilesSoundApi`, `IProfilesWeaponApi`…, voir `VSCode\API\`). Ajouter un champ à un profil : `ProfileData` est additif, chaque profil a un `Id` stable indépendant du nom.

## Vérifier

Sélection au rollcall (les archers des mods viennent après ceux du jeu ; `Left` depuis la voleuse au clavier), une partie complète : course, esquive (particules), mort (cadavre), victoire (portrait win, musique), équipes si possible, et Upscale si des versions HD sont livrées. Liste noire d'Eric à restaurer après.
