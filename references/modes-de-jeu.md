# Modes de jeu versus

Exemples : `tf-mod-fortrise-gamemode-juggernaut` (le plus propre, à copier), `-pillage` (morts remplacées), `-ctf` (équipes, drapeaux), `-soccer` (équipes, balle, morts coupées), `-race`, `-playtag`, `-respawn`, `-survival`, `-levelscroll` (niveau qui défile ; `-scroll`, archivé le 2026-12-16, est remplacé par LevelScroll et Race), `-training`.

## Inscription

```csharp
public class JuggernautMode : IVersusGameMode, IRegisterable
{
  private static ISubtextureEntry icon = null!;
  public static IVersusGameModeEntry Entry { get; private set; } = null!;

  public string Name => "Juggernaut";
  public Color NameColor => Calc.HexToColor("FF9A3C");
  public ISubtextureEntry Icon => icon;
  public bool IsTeamMode => false;

  public static void Register(IModContent content, IModRegistry registry)
  {
    icon = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/gamemode.png"));
    Entry = registry.GameModes.RegisterVersusGameMode(new JuggernautMode());
  }

  public void OnStartGame(Session session) { }            // une fois par match
  public RoundLogic OnCreateRoundLogic(Session session) => new JuggernautRoundLogic(session);
}
```

Membres facultatifs de `IVersusGameMode` : `OverrideCoinSprite`, `OverrideCoinOffset`, `OverrideEarnedCoinSFX`, `OverrideLoseCoinSFX`, `GetMinimumPlayers` (2), `GetMinimumTeamPlayers` (3), `IsRespectFixedFirst`.

Reconnaître son mode : `MainMenu.VersusMatchSettings.Mode == JuggernautMode.Entry.Modes` (FortRise attribue une valeur de l'énum `Modes`) ; en partie : `session.MatchSettings.Mode`. Ne pas comparer de noms. Lancer un mode par code : le nom complet est `"<meta name>/<Name>"` (ex. `"Ebe1.Respawn/Ebe1.Respawn"` dans RLEnv) et il faut aussi poser `MatchSettings.Mode`.

Les modes des mods viennent après LastManStanding, HeadHunters, TeamDeathmatch, Warlord dans le sélecteur, dans l'ordre d'inscription — **qui change d'un lancement à l'autre**.

## La RoundLogic

```csharp
public class JuggernautRoundLogic : RoundLogic
{
  public JuggernautRoundLogic(Session session) : base(session, false) { }   // false = pas de miasma

  public override void OnLevelLoadFinish()
  {
    base.OnLevelLoadFinish();
    // remettre TOUT l'état de manche à zéro ici (l'objet peut survivre d'une manche à l'autre)
    Level level = Session.CurrentLevel;
    level.Add(new VersusStart(Session));          // intro "FIGHT!" — c'est elle qui arrête le clignotement de départ
    SpawnAll(level);                               // ou SpawnPlayersFFA()/SpawnPlayersTeams() du jeu
    SpawnTreasureChestsVersus();
    level.Add(new MonHud(this));                   // couche 3
  }

  public override void OnUpdate()
  {
    base.OnUpdate();
    if (gagnant >= 0 && !fini) { fini = true; AddScore(gagnant, 1); Session.EndRound(); }
  }

  public override void OnPlayerDeath(Player player, PlayerCorpse corpse, int playerIndex,
      DeathCause cause, Vector2 position, int killerIndex)
  {
    base.OnPlayerDeath(player, corpse, playerIndex, cause, position, killerIndex);
    // noter, ne pas terminer ici : décider dans OnUpdate
  }
}
```

- **Décider la fin dans `OnUpdate`**, pas dans `OnPlayerDeath` (Juggernaut, CTF) ; un drapeau `done` empêche de rappeler `EndRound`.
- `AddScore(index, n)` ; équipes : `AddScore((int)Allegiance.Blue, 1)`. Allégeance d'un joueur : `Session.MatchSettings.GetPlayerAllegiance(i)`.
- Joueurs à faire apparaître : `Session.ShouldSpawn(i)` sur `TFGame.Players.Length` (8 avec WiderSet installé, même en Standard). Inventaire et chapeau : `Session.GetPlayerInventory(i)`, `Session.GetSpawnHatState(i)`.
- Points d'apparition : `level.GetXMLPositions("PlayerSpawn")`, `"TeamSpawn"`, `"TeamSpawnA"`, `"TeamSpawnB"` — **toutes facultatives** selon la salle : entourer d'un try et avoir un repli. `SpawnPlayersTeams()` du jeu indexe les marques d'équipe sans vérifier qu'il y en a assez et sort du tableau : CTF l'a remplacé (`CtfSpawns`).
- Retarder la fin : `level.CanEnd = false` tenu à chaque image (Chicken attend ses poulets, Arcade sa fatality) ; `Level.Ending` dit que la fin est en cours.
- `RoundLogic.Kills` est un `int[4]` du jeu : à surveiller en 8 joueurs.
- `wasFinalKill` (privé, via Traverse) et `FinalKill` → `LightingLayer.SetSpotlight` : le projecteur de fin de match.

## Réapparition en pleine manche

```csharp
var p = new Player(i, at, Allegiance.Neutral, Allegiance.Neutral,
    Session.GetPlayerInventory(i), Session.GetSpawnHatState(i),
    false /* frozen */, false /* flash */, true /* indicator */);
level.Add(p);
p.Flash(60);   // protection BORNEE
```

`flash: true` appelle `Flash()` **sans durée** : l'archer clignote jusqu'à un `StopFlashing()` que personne n'appelle en pleine manche, et `CanHurt` exige `!Flashing` → invincible pour de bon (« Kepler reste invincible »). Au début de manche c'est `VersusStart` qui l'arrête au FIGHT, d'où `true, true, true` dans `SpawnAll`.

Ne pas vérifier `level.GetPlayer(i) == null` juste après `level.Add` pour « rattraper » les absents : l'ajout est différé, tout le monde paraît absent et se retrouve en double (bug de CTF).

## Morts remplacées

Soccer et Pillage coupent `Player.Die` (et ses appelants) par préfixe et font autre chose (étourdir, dépouiller). Étourdir sans figer en l'air : préfixe sur `Player.NormalUpdate` qui vide les champs privés `input` et `moveAxis` (la gravité continue ; l'état Frozen suspendrait l'archer).

## Réglages de manche : la popup « Y: RULES »

Geste commun à tous les modes du dépôt (CTF, survie, Pillage, Juggernaut, handicap) : quand le mode est choisi, Y (`ArrowsPressed` sur n'importe quelle manette) ouvre une popup de réglages sous le bouton de mode. Copier `MyVersusModeButton.cs` + `UIVersus<Mode>Popup.cs` de Juggernaut :

- préfixe `VersusModeButton.Update` (ouvre, `return false` pour avaler la touche), postfixe `VersusModeButton.Render` (« Y: RULES » à +22 px sous le bouton) ;
- préfixe `VersusMapButton.OnConfirm` qui bloque le lancement tant que la popup est ouverte ;
- la popup met `menu.CanAct = false` à l'ajout, le remet dans `Removed()` (donc à l'image suivante, ce qui évite le piège du retour), appelle `SaveSettingsNow()` et `MenuInput.Clear()`.

## Écran des scores (VersusRoundResults)

Boutons déjà pris : Valider/Start (CONTINUE), Alt (REPLAY), Alt2/SaveReplay (stats d'un autre mod), Retour (MATCH REPLAY du mod Record, guide 3). Restent les **directions** et le guide 4 (Random Arena y met SAVE ARENA sur HAUT). `MenuButtonGuide` n'a pas de mode « direction » : construire en `ButtonModes.None` puis écrire par FieldRef les champs privés `icon` (`PlayerInput.UpIcon`) et `title` ; copier `Position.X` du `confirmGuide` (WiderSet décale les guides). Deux guides au même emplacement = bouillie illisible.

## À vérifier pour un nouveau mode

Partie contre une IA (LoaderAI : Kepler/Nova/Jimmy) jusqu'à la fin d'une manche et du match ; réapparitions qui bougent ; Wider/8 joueurs ; équipes si `IsTeamMode`. Dire ce qui n'a pas été vu.
