using System;
using FortRise;
using Microsoft.Extensions.Logging;

namespace __PROJECT__
{
  /// <summary>
  /// __DESC__
  /// </summary>
  public class __PROJECT__Module : Mod
  {
    public static __PROJECT__Module? Instance;

    /// <summary>Ce qui s'inscrit aupres de FortRise (modes, variantes, pickups, textures...).</summary>
    private static readonly Type[] Registerables = [
    ];

    /// <summary>Ce qui pose des patchs Harmony.</summary>
    private static readonly Type[] Hookables = [
    ];

    public static __PROJECT__Settings Settings =>
        Instance != null
            ? Instance.GetSettings<__PROJECT__Settings>()!
            : new __PROJECT__Settings();

    public __PROJECT__Module(IModContent content, IModuleContext context, ILogger logger)
        : base(content, context, logger)
    {
      Instance = this;

      // QUALIFIE : Mod expose deja une propriete Logger, qui gagnerait sur notre classe.
      __PROJECT__.Logger.Init(logger);

      // Chaque inscription et chaque accrochage est garde : une exception qui remonte
      // du constructeur empeche le JEU ENTIER de demarrer, tous mods confondus.
      foreach (var registerable in Registerables)
      {
        try
        {
          registerable.GetMethod(nameof(IRegisterable.Register))!
              .Invoke(null, [content, context.Registry]);
        }
        catch (Exception e)
        {
          __PROJECT__.Logger.Error(
              $"{registerable.Name} non inscrit : {e.InnerException?.Message ?? e.Message}");
        }
      }

      foreach (var hookable in Hookables)
      {
        try
        {
          hookable.GetMethod(nameof(IHookable.Load))!.Invoke(null, [context.Harmony]);
        }
        catch (Exception e)
        {
          __PROJECT__.Logger.Error(
              $"{hookable.Name} non accroche : {e.InnerException?.Message ?? e.Message}");
        }
      }
    }

    public override ModuleSettings CreateSettings()
    {
      return new __PROJECT__Settings();
    }

    /// <summary>
    /// Ecrit les reglages tout de suite : FortRise ne les enregistre qu'en sortant de SON
    /// menu d'options. SaveSettings est interne, d'ou la reflexion.
    /// </summary>
    public static void SaveSettingsNow()
    {
      if (Instance == null)
      {
        return;
      }

      try
      {
        var method = typeof(Mod).GetMethod("SaveSettings",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method?.Invoke(Instance, null);
      }
      catch (Exception e)
      {
        __PROJECT__.Logger.Info("reglages non enregistres : " + e.Message);
      }
    }
  }
}
