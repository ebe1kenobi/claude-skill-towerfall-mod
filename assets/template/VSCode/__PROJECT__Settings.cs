using FortRise;

namespace __PROJECT__
{
  /// <summary>
  /// Reglages du mod, enregistres dans FortRise/Saves/__META__/.
  /// L'API ne pose que des entiers, des booleens et des listes de chaines.
  /// </summary>
  public class __PROJECT__Settings : ModuleSettings
  {
    public bool activated { get; set; } = true;

    public override void Create(ISettingsCreate settings)
    {
      settings.CreateOnOff("Activated", activated,
          (x) => { activated = x; __PROJECT__Module.SaveSettingsNow(); });
    }
  }
}
