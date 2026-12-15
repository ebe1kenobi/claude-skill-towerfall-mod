using Microsoft.Extensions.Logging;

namespace __PROJECT__
{
  /// <summary>
  /// Relais vers l'ILogger que FortRise donne au mod : les lignes vont dans
  /// FortRise/Logs/, datees, avec le nom du mod, dans l'ordre reel de tous les mods.
  /// Non initialise, il PERD ses messages au lieu de lever.
  /// </summary>
  public static class Logger
  {
    private static ILogger? backend;

    public static void Init(ILogger modLogger)
    {
      backend = modLogger;
    }

    /// <summary>
    /// Le message part en PARAMETRE, jamais en gabarit : un texte a accolades (JSON,
    /// position formatee) leverait sinon au moment de l'ecriture.
    /// </summary>
    public static void Info(string message)
    {
      backend?.LogInformation("{message}", message);
    }

    public static void Error(string message)
    {
      backend?.LogError("{message}", message);
    }
  }
}
