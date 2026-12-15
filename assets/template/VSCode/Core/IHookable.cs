using FortRise;

namespace __PROJECT__;

/// <summary>Une classe qui pose ses patchs Harmony dans Load.</summary>
public interface IHookable
{
  abstract static void Load(IHarmony harmony);
}

/// <summary>Une classe qui s'inscrit aupres d'un registre FortRise.</summary>
internal interface IRegisterable
{
  abstract static void Register(IModContent content, IModRegistry registry);
}
