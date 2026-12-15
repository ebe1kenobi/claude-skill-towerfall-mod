using System;
using FortRise;
using Microsoft.Extensions.Logging;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Une sonde : le jeu se donne a lire, et se laisse commander, par deux fichiers.
  ///
  /// <b>Ce mod n'ajoute rien au jeu, il ajoute quelque chose a sa mise au point.</b>
  /// Chercher un defaut ici demandait jusqu'ici un aller-retour d'une minute avec
  /// quelqu'un devant l'ecran, pour chaque question : ou sont les archers, quel ecran
  /// est affiche, sur quelle option est-on. Trois seances y sont passees.
  ///
  /// <c>state.txt</c> dit ce que le jeu montre, six fois par seconde.
  /// <c>input.txt</c> dit ce qu'on veut lui faire faire, et disparait des qu'il est lu.
  /// Les deux vivent dans <c>Saves/Probe/</c>.
  ///
  /// <b>A DESACTIVER pour jouer.</b> Ce n'est pas dangereux - il n'ouvre rien, n'ecoute
  /// rien - mais il ecrit un fichier six fois par seconde et laisse n'importe quoi
  /// commander le jeu depuis le disque. Ce sont deux choses qu'on veut pendant une mise
  /// au point et pas pendant une soiree.
  /// </summary>
  public class TFModFortRiseProbeModule : Mod
  {
    public static TFModFortRiseProbeModule Instance;

    internal Type[] Hookables = [
        typeof(VirtualKeys),
        typeof(Probe),
        typeof(TreasureTrace),
        typeof(AutoAdvance),
    ];

    /// <summary>Le dossier d'echange : Saves/Probe/.</summary>
    public static string SavePath => System.IO.Path.Combine(
        ModIO.GetRootPath(), "Saves", Instance.Meta.Name);

    public TFModFortRiseProbeModule(IModContent content, IModuleContext context, ILogger logger)
        : base(content, context, logger)
    {
      Instance = this;
      TFModFortRiseProbe.Logger.Init(logger);

      foreach (var hookable in Hookables)
      {
        // Un accrochage qui echoue ne doit pas empecher le JEU de demarrer. Le prix
        // d'une correction absente est une ligne de journal ; celui d'un jeu qui ne se
        // lance plus est la soiree - et c'est precisement ce que ce mod evite.
        try
        {
          hookable.GetMethod(nameof(IHookable.Load))!.Invoke(null, [context.Harmony]);
        }
        catch (Exception e)
        {
          TFModFortRiseProbe.Logger.Error(
              $"{hookable.Name} non accroche : {e.InnerException?.Message ?? e.Message}");
        }
      }
    }
  }
}
