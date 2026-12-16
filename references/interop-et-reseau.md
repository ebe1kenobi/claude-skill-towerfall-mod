# Interop entre mods, réseau, processus externes

Exemples : `tf-mod-fortrise-archer\VSCode\API\` (une interface par sujet, `ApiImplementation.cs`), `tf-mod-fortrise-loader-ai` (API d'inscription d'agents), `tf-mod-fortrise-power` ↔ Archer, `tf-mod-fortrise-poto\VSCode\Core\APIAward.cs` (HTTP en arrière-plan), `tf-mod-fortrise-wincounters\VSCode\Core\APIStat.cs`, `tf-mod-fortrise-ia-training\VSCode\Net\RLBridge.cs` (TCP local avec Python).

## Exposer une API

```csharp
public override object GetApi() => new ApiImplementation();   // dans le module

public class ApiImplementation : IProfilesModApi, IProfilesRosterApi, IProfilesSoundApi { … }
```

## Consommer une API

```csharp
// Le consommateur garde SA PROPRE COPIE de l'interface (aucune référence de compilation entre mods).
public interface IProfilesSoundApi { bool PlayEmote(int playerIndex); }

// Au chargement : retenir l'interop, ne rien résoudre.
public static void Bind(IModInterop interop) { Interop = interop; }

// Au premier besoin réel : résoudre, ne mettre en cache QUE les succès.
private static IProfilesSoundApi? api;
public static IProfilesSoundApi? Api => api ??= Interop?.GetApi<IProfilesSoundApi>("Archer");
```

- **L'inscription d'un mod dans le répertoire des mods a lieu APRÈS son constructeur** (`ModuleManager.LoadAssembly`), et l'ordre de chargement change d'un lancement à l'autre. Résoudre un mod *optionnel* dans son propre constructeur rend `null` — et le mettre en cache le condamne pour toute la session, en silence. Pas de journal « mod X détecté » au chargement : il mentirait. Les mods IA résolvent LoaderAI au constructeur parce que c'est une dépendance **obligatoire**, donc chargée et inscrite avant eux ; tout le reste se résout paresseusement.
- **Le proxy (Pintail) est construit sur la forme des membres**, par nom de type. Si l'interface du consommateur déclare un membre absent de la version installée, on n'obtient **rien**, pas même les membres présents. D'où : interfaces minimales, et toute addition dans une **interface séparée** (`IProfilesPowerApi`, puis `IProfilesPower2Api`, `IProfilesPowerKeysApi`…) plutôt qu'ajoutée à une existante.
- Deux mods qui chargent la même dll sous des noms différents (exports RLEnv) font échouer Pintail (« Unhandled proxy/conversion method ») : noms de types/assembly uniques par export (RLEnv les renomme au Cecil).
- **Jamais de version minimale** entre mods du dépôt (`GetApi<T>(nom, version)`) : les versions sont figées à 1.1.0 ; une exigence ≥ 1.16.0 a fait disparaître une fonction alors que l'interface était là. Demander l'interface suffit.
- Dépendance optionnelle : `optionalDependencies` dans `meta.json` (ordre de chargement seulement ; `GetApi` ne la consulte pas). Pour qu'un mod marche sans l'autre, prévoir le chemin `null` partout (LoaderAI sans Archer : le nom de l'IA est dessiné sur le portrait). **Sous FortRise 5.5.0, jamais d'`optionalDependencies` sur un mod dont d'autres dépendent** : le jeu ne démarre plus (voir squelette-et-deploiement.md). Archer et LoaderAI n'en ont plus depuis le 2026-12-16.
- Lire un mod sans API (WiderSet) : réflexion sur les assemblies chargées (`AppDomain.CurrentDomain.GetAssemblies()`, type `Teuria.WiderSet.WiderSetModule`, propriété statique `IsWide`), résultat mis en cache une fois trouvé.
- `IModInterop` offre aussi `IsModExists(nom)`, `LoadedMods`, `GetModRegistry(nom)`, `GetModLogger(nom)`.

## HTTP (services en ligne)

Leçons de Poto (awards en ligne) et WinCounters (statistiques) :
- **Jamais d'appel réseau synchrone sur le fil du jeu** : 3–15 s figé passe pour un plantage. Lancer en `Task.Run` tôt (`Prefetch()` à `Session.StartGame`), récupérer sans attendre au moment de l'affichage (`TryTake`), avec un **repli local** (fichier JSON) si la réponse n'est pas arrivée.
- Timeout explicite (`HttpWebRequest` : 100 s par défaut) : `Timeout = ReadWriteTimeout = 15000`, et journaliser la cause (« pas de réponse en 15 s », code HTTP, SSL).
- **Filtrer tout texte reçu** par `TFGame.Font.Characters` avant de le dessiner (accents, retours à la ligne, virgules du serveur) ; attention aux classes de caractères de regex (`'-_` non échappé = une plage de `'` à `_`).
- Une donnée reçue qui sert de clé d'atlas (nom d'icône) doit avoir un repli : `Atlas path: awards/... not found` sinon.
- Une option activée en cours de session doit pouvoir retenter (drapeau séparé de « déjà chargé depuis le fichier »).
- URL et secrets dans `ModFile/settings.json` ou les réglages, pas dans le code publié.

## TCP local (pilotage par un programme externe)

`RLBridge` (RLEnv) : le mod est **serveur** sur `127.0.0.1:<port>`, le client Python se connecte ; une ligne JSON par image dans chaque sens, `NoDelay = true`. Le fil du jeu **bloque** dans `Exchange()` jusqu'à la réponse : c'est voulu pour l'apprentissage (lockstep), à ne pas reproduire pour autre chose. Sur déconnexion : remettre à zéro et sauter l'image, ne jamais lever.

Commandes de console de développement : `registry.Commands.RegisterCommands("rlarena", new() { Callback = … })`.

## Jeu en ligne

**Le lockstep par entrées ne marche pas pour TowerFall** (essai FortRise 4, deux instances sur le même PC, même graine) : la simulation diverge vite — `Calc.Random` non synchronisé pendant la manche, ordre des entités. Le rollback est donc exclu aussi. Seule voie : **synchronisation d'état, hôte autoritaire** (l'hôte simule, les clients envoient leurs entrées et affichent l'état reçu). Gros chantier, jamais entamé. Briques réutilisables : couche TCP hôte/client, lancement coordonné d'un match (`new Session(settings).StartGame()` + `TFGame.Players`/`Characters`, recette du mod tournament), injection d'entrées par `TFGame.PlayerInputs[i]` remplacé (voir ia-et-physique.md).

## Fichiers et sauvegardes

Données du mod : `context.Storage.StoragePath` (`FortRise\Saves\<name>\`). Renommer un mod change ce dossier : migrer au premier lancement (Archer `StorageMigration`). Fichiers éditables par l'utilisateur (fatalities d'Arcade, sons de profil) : JSON lisible, relu avec tolérance, erreurs journalisées sans faire tomber le mod.
