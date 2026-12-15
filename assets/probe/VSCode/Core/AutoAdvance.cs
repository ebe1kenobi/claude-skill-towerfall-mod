using System;
using System.Collections;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using Monocle;
using TowerFall;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Passe tout seul les deux ecrans qui attendent un bouton entre deux manches.
  ///
  /// <b>Pourquoi.</b> Piloter depuis un terminal, c'est deposer un ordre, attendre,
  /// relire l'etat : chaque attente de bouton coutait plusieurs secondes - au titre de
  /// la tour, avant ROUND / FIGHT, puis a chaque ecran des resultats. Une partie de dix
  /// manches en perdait une minute, et les captures tombaient a cote.
  ///
  /// <b>Les deux attentes, lues dans le jeu :</b>
  /// <list type="bullet">
  /// <item>le carton du titre (<c>VersusStart.SessionIntroSequence</c>, premiere manche
  ///   seulement) boucle sur <c>MenuInput.Confirm</c> ; de meme l'ecran des commandes
  ///   (<c>IntroControls</c>) et celui des fleches (<c>TriggerArrowScreen</c>). On y
  ///   APPUIE sur la touche de saut du clavier, qui vaut confirmation dans les menus :
  ///   rien d'autre ne sait faire avancer une coroutine qui attend une touche ;</item>
  /// <item>l'ecran des resultats (<c>VersusRoundResults.Update</c>) attend
  ///   <c>ConfirmOrStart</c> une fois son decompte <c>finished</c> et <c>focused</c>.
  ///   On appelle directement ce qu'il appellerait : <c>Session.GotoNextRound</c>.</item>
  /// </list>
  ///
  /// Et entre les deux, le <b>ralenti automatique</b> (<c>ReplayViewer</c>, « INSTANT
  /// REPLAY », SKIP ENTREE) qui suit chaque mort : six secondes par manche. On appelle
  /// <c>Finish</c>, ce que fait le jeu quand on le passe. Seul le ralenti d'avant les
  /// resultats est passe : celui qu'on demande DEPUIS les resultats (MATCH REPLAY) se
  /// regarde.
  ///
  /// <b>La fin de MATCH n'est pas passee</b> (<c>MatchResults</c> non nul) : ce qui suit
  /// est un choix - rejouer, changer de tour - qui revient au pilote.
  ///
  /// Ordre <c>auto off</c> / <c>auto on</c> / <c>auto N</c> (N images de pause sur les
  /// resultats, pour avoir le temps de les capturer). Actif par defaut, 20 images.
  /// </summary>
  public class AutoAdvance : IHookable
  {
    public static bool On = true;

    /// <summary>Images laissees a l'ecran des resultats avant de passer.</summary>
    public static int Pause = 20;

    /// <summary>Images entre deux appuis sur un ecran qui attend.</summary>
    private const int EVERY = 15;

    private static bool titleRunning;
    private static int wait;
    private static int shown;
    private static object lastResults;

    private static bool skipReplay;
    private static System.Reflection.MethodInfo replayFinish;

    private static AccessTools.FieldRef<VersusRoundResults, bool> finished;
    private static AccessTools.FieldRef<VersusRoundResults, bool> focused;
    private static AccessTools.FieldRef<VersusRoundResults, Session> session;

    public static string Describe => On ? $"on ({Pause})" : "off";

    public static void Load(IHarmony harmony)
    {
      finished = AccessTools.FieldRefAccess<VersusRoundResults, bool>("finished");
      focused = AccessTools.FieldRefAccess<VersusRoundResults, bool>("focused");
      session = AccessTools.FieldRefAccess<VersusRoundResults, Session>("session");

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(VersusRoundResults), nameof(VersusRoundResults.Update)),
          postfix: new HarmonyMethod(typeof(AutoAdvance), nameof(Results_post)));

      replayFinish = AccessTools.DeclaredMethod(typeof(ReplayViewer), "Finish");

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(ReplayViewer), "Watch"),
          postfix: new HarmonyMethod(typeof(AutoAdvance), nameof(Watch_post)));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(ReplayViewer), nameof(ReplayViewer.Update)),
          postfix: new HarmonyMethod(typeof(AutoAdvance), nameof(Replay_post)));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(VersusStart), "SessionIntroSequence"),
          postfix: new HarmonyMethod(typeof(AutoAdvance), nameof(Title_post)));
    }

    /// <summary>Lit un ordre <c>auto ...</c>. Faux si la ligne n'en est pas un.</summary>
    public static bool Command(string[] parts)
    {
      if (parts.Length < 2 || !string.Equals(parts[0], "auto", StringComparison.OrdinalIgnoreCase))
      {
        return false;
      }

      if (string.Equals(parts[1], "off", StringComparison.OrdinalIgnoreCase))
      {
        On = false;
      }
      else if (string.Equals(parts[1], "on", StringComparison.OrdinalIgnoreCase))
      {
        On = true;
      }
      else if (int.TryParse(parts[1], out int frames))
      {
        On = true;
        Pause = Math.Max(0, frames);
      }
      else
      {
        return false;
      }

      Logger.Info("[Probe] auto " + Describe);
      return true;
    }

    // ------------------------------------------------------------------
    // Le ralenti d'apres la mort
    // ------------------------------------------------------------------

    /// <summary>
    /// Un ralenti commence. On le passera s'il n'y a pas encore d'ecran des resultats :
    /// c'est le ralenti automatique. Avec un ecran des resultats, on l'a demande.
    /// </summary>
    public static void Watch_post(ReplayViewer __instance)
    {
      try
      {
        skipReplay = On && __instance.Scene is Level level && !Has<VersusRoundResults>(level);
      }
      catch (Exception e)
      {
        skipReplay = false;
        Logger.Error("AutoAdvance.Watch: " + e.Message);
      }
    }

    public static void Replay_post(ReplayViewer __instance)
    {
      if (!skipReplay || !On || replayFinish == null)
      {
        return;
      }

      skipReplay = false;

      try
      {
        replayFinish.Invoke(__instance, null);
      }
      catch (Exception e)
      {
        Logger.Error("AutoAdvance.Replay: " + (e.InnerException?.Message ?? e.Message));
      }
    }

    private static bool Has<T>(Level level)
    {
      foreach (var layer in level.Layers)
      {
        foreach (Entity entity in layer.Value.Entities)
        {
          if (entity is T)
          {
            return true;
          }
        }
      }

      return false;
    }

    // ------------------------------------------------------------------
    // L'ecran des resultats
    // ------------------------------------------------------------------

    public static void Results_post(VersusRoundResults __instance)
    {
      try
      {
        if (!On || __instance.MatchResults != null
            || !finished(__instance) || !focused(__instance))
        {
          return;
        }

        // Une pause compte par ecran : un nouvel ecran repart de zero.
        if (!ReferenceEquals(lastResults, __instance))
        {
          lastResults = __instance;
          shown = 0;
        }

        if (++shown < Pause)
        {
          return;
        }

        // Comme le jeu : plus de focus, puis la manche suivante. Le focus retire
        // empeche un second appel si l'ecran vit encore une image.
        focused(__instance) = false;
        session(__instance).GotoNextRound();
      }
      catch (Exception e)
      {
        Logger.Error("AutoAdvance.Results: " + e.Message);
      }
    }

    // ------------------------------------------------------------------
    // Le carton du titre et les ecrans d'aide de la premiere manche
    // ------------------------------------------------------------------

    /// <summary>
    /// La sequence est un iterateur : on la relaie, pour savoir quand elle tourne. Un
    /// drapeau, pas un compteur : une seule sequence de titre vit a la fois.
    /// </summary>
    public static void Title_post(ref IEnumerator __result)
    {
      __result = Track(__result);
    }

    private static IEnumerator Track(IEnumerator inner)
    {
      titleRunning = true;

      try
      {
        while (inner.MoveNext())
        {
          yield return inner.Current;
        }
      }
      finally
      {
        titleRunning = false;
      }
    }

    /// <summary>Appele a chaque image par la sonde.</summary>
    public static void Tick()
    {
      if (!On || Engine.Instance?.Scene is not Level level)
      {
        titleRunning = false;
        return;
      }

      if (++wait < EVERY)
      {
        return;
      }

      wait = 0;

      // Les ordres deposes passent avant : on ne presse rien par-dessus.
      if (VirtualKeys.Pending > 0 || !(titleRunning || HelpScreenUp(level)))
      {
        return;
      }

      VirtualKeys.Enqueue(ConfirmKey().ToString(), 3);
    }

    private static bool HelpScreenUp(Level level)
    {
      foreach (var layer in level.Layers)
      {
        foreach (Entity entity in layer.Value.Entities)
        {
          if (entity is IntroControls controls && !controls.Finished)
          {
            return true;
          }

          if (entity is TriggerArrowScreen)
          {
            return true;
          }
        }
      }

      return false;
    }

    /// <summary>
    /// La touche de saut du premier clavier : c'est elle que le clavier donne pour
    /// "confirmer" (<c>KeyboardInput.MenuConfirm</c> lit <c>Config.Jump</c>).
    /// </summary>
    private static Keys ConfirmKey()
    {
      try
      {
        foreach (PlayerInput input in TFGame.PlayerInputs)
        {
          if (input is KeyboardInput keyboard && keyboard.Config?.Jump is { Length: > 0 } jump)
          {
            return jump[0];
          }
        }
      }
      catch (Exception)
      {
      }

      return Keys.C;
    }
  }
}
