# Rendu : couches, éclairage, shaders, Upscale, WiderSet

Exemples : `tf-mod-fortrise-filters` (shader plein écran, `shader/filters.fx` + `build.bat`, `Core/ScreenFilter.cs`), `tf-mod-fortrise-accessibility` (shader silhouette sur les archers), `tf-mod-fortrise-variant-night` / `-storm` (noir, éclairs, fond peint dans l'éclairage), `tf-mod-fortrise-ambiance` (météo, brume, public dans les bandes latérales), `tf-mod-fortrise-variant-arrowtrails`, `tf-mod-fortrise-upscale` (rendu HD ×2..×6, gros README).

Le jeu tourne sur **FNA** (SDL3, Vulkan, MojoShader). Monde logique 320×240 (420×240 en WiderSet Wider).

## Où dessiner

| Quoi | Où |
|---|---|
| Objet du monde (suit la caméra, éclairé) | entité sur la couche 0, `Depth` : tuiles -150, archers -100 (plus petit = devant) |
| Derrière les murs du fond | couche -3 (`bgGameLayer`) |
| HUD (coordonnées d'écran) | couche 3 |
| Sur un archer, toutes ses copies de bouclage | postfixe `Player.DoWrapRender` |
| Repères au-dessus des archers | postfixe `GameplayLayer.BatchedRender` |
| Bandes latérales (hors du niveau, pixels de fenêtre) | postfixe `Screen.PadRender` |
| Filtre sur tout l'écran | `Screen.Effect` (ci-dessous) |

Composant dessiné au-dessus d'un archer : le rendre **visible** (`base(true, true)`) et laisser Monocle le dessiner plutôt qu'appeler son `Render` depuis un patch (inlining). Jamais de logique de jeu dans un `Render`.

## L'éclairage éteint ce qu'on dessine

`Level.CoreRender` peint l'avant-plan (`bgGameLayer`, `gameLayer`, `Foreground`) dans `foregroundRenderTarget`, puis le recopie avec `TFGame.LightingEffect`. Conséquences :
- dans une tour sombre, brume, pluie, cascades, petites bêtes dessinées dans le niveau deviennent invisibles. Pour qu'un effet reste lisible : le dessiner sur la **couche HUD à la position monde** (`Vector2.Transform(pos, Camera.Matrix)`, taille × zoom) — classes `World` et `Overlay` d'Ambiance ;
- à l'inverse, `Background.Render()` est appelé **après**, hors éclairage : pour assombrir aussi le fond (Night), le peindre en premier dans l'avant-plan par un préfixe de `Layer.Render` sur le `bgGameLayer` et sauter le dessin habituel.
- Noir et éclairs (Storm) : `LightingLayer.TargetAlpha = 1` au constructeur du `Level` ; préfixe/postfixe de `LightingLayer.Update` qui rend au jeu sa valeur gardée puis écrit `Alpha * (1 - lumière)` (setter privé : `FieldRefAccess<LightingLayer, float>("<Alpha>k__BackingField")`). Sans la valeur gardée, le jeu repart de 0 et met 50 images à retrouver le noir.

## Shader plein écran

1. Source `.fx` avec un **pixel shader seul** (`PixelShader = compile ps_3_0 …;`, pas de `VertexShader` : SpriteBatch applique d'abord sa passe et sa `MatrixTransform`).
2. Compiler en bytecode (livrer le `.fxb`, pas la source) :
   ```
   "C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\fxc.exe" /T fx_2_0 /Fo ModFile\Content\Shaders\filter.fxb shader\filter.fx
   ```
   L'avertissement « Effects deprecated for D3DCompiler_47 » est normal.
3. Constructeur du module : `content.OpenStream(...)` → garder les **octets** (pas de carte graphique à ce moment).
4. À la première image (ou au premier `Screen.Render`) : `new Effect(Engine.Instance.GraphicsDevice, bytecode)`, paramètres liés par nom (`effect.Parameters["SourceSize"]`).
5. Préfixe `Screen.Render` qui pose `screen.Effect` (et `SamplerState`) — deux champs publics que le jeu ne remplit jamais — et laisse l'original dessiner (il fait aussi le tremblement d'écran).

Mesurer plutôt que juger à l'œil : à échelle entière sans filtre, chaque bloc N×N d'une capture est uni ; le pourcentage de blocs unis dit si le shader tourne.

Shader sur les archers (Accessibility) : préfixe de `GraphicsComponent.DrawOutline(Color, int)` (pas la surcharge `(int)`, inlinée) ; une teinte qui multiplie ne donne que du noir, d'où un shader silhouette.

## Compatibilité Upscale (rendu HD)

Upscale garde le monde en 320×240 et rend dans une cible ×F. Pour un autre mod :
- **`Screen.Width`/`Height` ne sont pas fiables** : Upscale les patche, et selon le moment elles rendent la taille logique ou celle de la cible agrandie (Kepler y a lu 640/960 et simulait un monde trop grand). Taille logique : `level.Tiles.Grid` ou `WrapMath.WIDTH/HEIGHT` (320×240, faux en Wider/Zoom).
- **Dessin hors scène** (postfixe de `Screen.PadRender`, de `Engine.Draw`) : Upscale agrandit tout ce qui passe entre son préfixe et son postfixe, et l'ordre des mods change à chaque lancement. Lire par réflexion `TFModFortRiseUpscale.HdRender` (`Live`, `Scaling`, `Factor`, statiques publiques) et ouvrir son lot avec `Matrix.CreateScale(1 / Factor)` quand `Live && Scaling`.
- Cible de rendu fabriquée par le mod (canevas de tuiles, `RenderTarget2D`) : la créer à W×F et la déclarer par l'API `IUpscaleHdApi.MarkHdTexture` (nom de mod `"Upscale"`) ; texture fine livrée : `GetHdFactor`. Lire des pixels de l'atlas du jeu : `IUpscaleTextureApi.GetTextureFactor` (interface séparée) puis ramener en ×1.
- Ce qu'Upscale a appris à ses dépens (à ne pas retenter si on y touche) : le jeu **recycle ses sprites** (accroche à la fabrique `SpriteData.GetSpriteString/Int`) ; `FramesX` ne décrit pas la grille ; la recopie finale de l'avant-plan dans `CoreRender` s'agrandit deux fois (un neuvième de la salle grossi) ; `Screen.PadRender` sort ×3 sans garde ; tracés en tranches (`Draw.SineTextureV/H`) qui décalent leur origine en texels ; tremblement d'écran qui lit `Scale` ; replay que WiderSet réécrit. Détails : README d'Upscale et notes `upscale-*` de la mémoire.
- **Jamais `DynamicData` dans un chemin de rendu** (réflexion par graphique et par image : le jeu rame).

## Compatibilité WiderSet

- Mode : `Teuria.WiderSet.WiderSetModule.IsWide` par réflexion sur les assemblies chargées. Ne pas le déduire de la largeur de grille (Zoom fait 640 sans Wider), du zoom caméra, ni de `TFGame.Players.Length` (8 dès que WiderSet est installé). `IWiderSetModApi.UIXOffset` rend 50 dans les deux cas : inutilisable.
- WiderSet transpile `Layer.Render` : la couche HUD (3) reçoit **+50 px** en Standard **et** en Wider ; le niveau reçoit +50 seulement hors Wider. Un dessin monde → HUD par `Camera.Matrix` tombe juste en Standard et **50 px à droite en Wider** : `Camera.Matrix * Matrix.CreateTranslation(-50, 0, 0)` quand `IsWide`.
- Une bande « pleine largeur » sur le HUD va de `(320 - w) / 2` à `+ w` (−50..370 en Wider), pas de 0 à w. Un élément centré sur 160 reste centré.
- En Wider la tour recouvre les bandes latérales : couper les dessins de `PadRender` quand la grille dépasse 320 (et Eric ne veut pas le public d'Ambiance en 8 joueurs).
- WiderSet réécrit beaucoup de méthodes (transpileurs 4→8 joueurs, 320→420, matrices) : chercher son patch avant d'accuser son propre code (`MapSceneHooks`, `ScreenHooks`, `ReplayFrameHooks`, `BackgroundHooks`…, lisibles au Cecil).

## Particules

`ParticleSystem.Emit` est inlinée dans `Player.Jump` : pour filtrer ou modifier des particules, postfixe de `Monocle.ParticleType.Create(ref Particle, Vector2, float)` (`particle.Active = false` les éteint). Tableaux de `Particles` par archer : voir archers.md.

## Vérifier un rendu

Capture de la fenêtre (verification-en-jeu.md), en Standard **et** en Wider, avec et sans Upscale si le mod dessine hors scène ou en HUD. Dans une tour sombre (Night/Storm) pour tout effet dessiné dans le niveau.
