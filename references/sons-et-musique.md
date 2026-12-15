# Sons et musiques

Exemples : `tf-mod-fortrise-poto/VSCode/Core/PotoSounds.cs` (son de mod par le registre), `tf-mod-fortrise-ambiance/VSCode/Core/AmbientSound.cs` (WAV du mod lus à la volée, boucles, volume), `tf-mod-fortrise-archer` (`ProfileSfx.cs` WAV pris sur disque par profil, `MyProfileSfx.cs` remplacement des sons du jeu, `ForgeRegister.Voice` voix complète d'un archer, `ProfileMusic.cs` musique de victoire), `tf-mod-fortrise-arcade` (`TitleSounds.cs`), `tf-mod-fortrise-variant-storm` (sons du jeu réutilisés), `tf-mod-fortrise-variant-chicken` (sons synthétisés en Python/numpy).

## Jouer un son du jeu

`Sounds.ui_click.Play(160f, 1f)` — premier argument = **position X sur l'écran (0–320, 160 = centre)**, pas un pan de -1 à 1 ; second = volume. Catalogue dans `TowerFall.Sounds` (`ui_*`, `sfx_*`, `en_*`, `env_*`, `Sounds.Characters[i]` pour les voix d'archers). Boucles : `SFXLooped` (`Play`, `Stop`) — Storm fait monter `Sounds.en_finalbossRumble` avant l'éclair.

## Inscrire un son livré avec le mod (registre)

```csharp
if (content.Root.TryGetRelativePath("Content/Sounds/finisher.wav", out IResourceInfo wav))
  finisher = registry.SFXs.RegisterSFX("poto/finisher", wav);   // ISFXEntry
…
finisher?.SFX?.Play(panX, 1f);
```

`IModSFXs` : `RegisterSFX`, `RegisterSFXInstanced` (plusieurs instances simultanées), `RegisterSFXLooped`, `RegisterSFXVaried` (tirage parmi plusieurs fichiers), chacune aussi en version **fabrique** (`Func<SFX>`) qui peut rendre un son du jeu sans le recharger ; `obeysMasterPitch` (faux pour une voix qui ne doit pas suivre le ralenti). Un fichier absent doit **dégrader** l'effet (jouer sans son) et dire dans le journal où poser le fichier — jamais faire disparaître l'option.

Voix complète d'un archer : `CharacterSoundConfiguration` (Ready varié, WallSlide en boucle, Aim, Die, DieBomb, Jump, Land, FireArrow…, voir `ForgeRegister.Voice`) inscrite par `registry.CharacterSounds.RegisterCharacterSounds(id, configuration)`, avec repli action par action sur `Sounds.Characters[n]`.

## WAV lus à la volée (hors registre)

Pour des sons choisis par l'utilisateur, nombreux ou chargés tard : `SoundEffect.FromStream` (FNA), mis en cache.

```csharp
if (content.TryGetResource($"Content/SFX/{name}.wav", out IResourceInfo res))
{
  using Stream s = res.Stream; using var ms = new MemoryStream(); s.CopyTo(ms); ms.Position = 0;
  sound = SoundEffect.FromStream(ms);
}
sound.Play(Math.Clamp(Audio.MasterVolume * volume, 0f, 1f), 0f /* pitch */, 0f /* pan -1..1 */);
```

- Respecter `Audio.MasterVolume` (et ne rien jouer s'il vaut 0) ; ici le pan est bien entre -1 et 1 (API FNA), contrairement à `SFX.Play`.
- **Sons trop graves inaudibles** sur des haut-parleurs ordinaires ; **foule/ambiance à travers un volume d'ambiance = inaudible** : Ambiance a dû jouer « fort » (volume général seul) et compresser ses WAV.
- Sons cherchés sur disque d'abord (`Saves/<mod>/…` ou dossier de profil), puis dans `Content/SFX` du mod (Arcade `TitleSounds` : `INFESTATION` → `infestation.wav`, `WELL DONE` → `well_done.wav`). Un absent est recherché à chaque fois : mettre l'échec en cache aussi si c'est fréquent.
- Un WAV illisible ne doit pas priver l'événement des autres sons (try par fichier).
- Format sûr : WAV PCM 16 bits. Les sons générés (Chicken, synthèse numpy) restent à faire juger à l'oreille par Eric.

## Remplacer un son du jeu

Préfixe sur `Monocle.SFX.Play` (Archer `MyProfileSfx`) : reconnaître le son (référence de l'objet `SFX`), jouer le remplaçant et `return false`. Pour savoir *qui* a déclenché le son, poser le contexte dans un préfixe de l'action (`Player.Die(DeathCause, int, bool, bool)`) et le vider dans le postfixe.

**Ne pas patcher `SFX.CalculatePan`** (une ligne, inlinée) : corriger `ref float panX` dans le préfixe de `SFX.Play` en réencodant la valeur voulue. Le pan doit rester dans [-1, 1] après calcul : sur un niveau plus large qu'un écran (Zoom, Scroll), les `SFX.Play` avec une position monde plantent hors de cet intervalle.

## Musique

- Pistes du jeu : `Music.Play("…")`, `Music.PlayImmediate("Victory" + nom)`, `Music.PlayNext("TheArchives", true)`, `Music.Stop()`.
- Piste du mod : `registry.Musics.RegisterMusic(id, IResourceInfo)` (nom final `"<meta name>/<id>"`).
- Piste prise sur disque à l'exécution (Archer `ProfileMusic.Register`) : `Music.TrackMap[nom] = new TrackInfo(nom, new FileResourceInfo(null, fichier, chemin) { ResourceType = typeof(RiseCore.ResourceTypeOggFile) /* ou WavFile */ })`, puis `Music.PlayImmediate(nom, false)`.
- Musique de victoire d'un archer sans code : `<VictoryMusic>` dans `archerData.xml`.

## Synchroniser sur un son

Un son se joue sur l'horloge système ; `Engine.TimeMult` plafonne à ~1 et absorbe le retard quand le jeu rame. Pour caler une animation sur l'audio, accumuler du **temps réel** (Stopwatch), pas des images.
