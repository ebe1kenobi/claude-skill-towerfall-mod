using System;
using System.Collections.Generic;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using Monocle;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Des touches que personne n'a pressees, et que tout le jeu voit.
  ///
  /// <b>Une seule prise suffit, et elle est au bon endroit.</b>
  /// <c>MInput.KeyboardData.Update</c> pose <c>CurrentState = Keyboard.GetState()</c>,
  /// et <c>CurrentState</c> est un CHAMP PUBLIC. Tout le reste - les menus, l'ecran de
  /// selection, les manettes clavier, le jeu lui-meme - lit a travers
  /// <c>MInput.Keyboard.Check</c> et <c>Pressed</c>, qui lisent ce champ et le
  /// precedent. En repassant derriere cette methode pour fusionner nos touches dans
  /// l'etat, on n'a plus rien de particulier a savoir : chaque ecran repond comme si
  /// quelqu'un tapait.
  ///
  /// <b>C'est ce qui evite d'ecrire un pilote par ecran.</b> L'autre voie - appeler les
  /// actions des menus une par une - demanderait de connaitre chaque menu, chaque
  /// bouton, et de suivre chaque mod qui en ajoute. Ici il n'y a qu'un point, et il ne
  /// depend d'aucun ecran.
  ///
  /// <b>Le "precedent" vient gratuitement</b>, et c'est ce qui fait marcher
  /// <c>Pressed</c> : le jeu recopie <c>CurrentState</c> dans <c>PreviousState</c> avant
  /// de relire le clavier, donc notre etat fusionne d'hier devient son passe. Une touche
  /// tenue deux images est donc "pressee" une fois puis "maintenue", exactement comme
  /// une vraie.
  /// </summary>
  public class VirtualKeys : IHookable
  {
    /// <summary>Une touche a tenir, et pour combien d'images encore.</summary>
    private sealed class Held
    {
      public Keys Key;
      public int Frames;
    }

    /// <summary>
    /// La file des gestes a jouer.
    ///
    /// Une FILE et non un etat : commander un menu, c'est enchainer "bas, bas, valider,
    /// attendre, retour". Poser un etat obligerait a revenir a chaque image pour poser
    /// le suivant, ce qu'un fichier lu de l'exterieur ne permet pas.
    /// </summary>
    private static readonly Queue<Held> queue = new Queue<Held>();

    private static Held current;

    /// <summary>
    /// Images de relachement forcé entre deux gestes.
    ///
    /// Sans elles, "bas" suivi de "bas" ne ferait qu'un seul appui tenu deux fois plus
    /// longtemps : le jeu ne verrait jamais la touche remonter, et <c>Pressed</c> ne
    /// serait vrai qu'une fois. Deux images de vide separent donc chaque geste du
    /// suivant.
    /// </summary>
    private const int GAP = 2;

    private static int gap;

    public static void Load(IHarmony harmony)
    {
      // Le type est imbrique dans MInput : on le prend par son nom complet plutot que
      // par typeof, qui ne compile pas sur un type interne au jeu.
      Type keyboard = AccessTools.Inner(typeof(MInput), "KeyboardData");

      if (keyboard == null)
      {
        Logger.Error("[Probe] MInput.KeyboardData introuvable : aucune touche virtuelle");
        return;
      }

      // **Les DEUX rafraichissements, et c'est indispensable.**
      //
      // MInput.Update n'appelle Keyboard.Update() que si Engine.Instance.IsActive -
      // c'est-a-dire si la FENETRE EST AU PREMIER PLAN. Sinon il appelle UpdateNull, qui
      // pose un etat vide. Or piloter le jeu depuis un terminal veut dire, par
      // construction, que la fenetre n'a pas le focus : n'accrocher que Update revenait
      // a n'avoir de touches virtuelles que lorsqu'on n'en a pas besoin.
      //
      // Le meme postfixe sert aux deux : il repart des touches reelles - vides dans le
      // cas nul - et y ajoute la sienne.
      int hooked = 0;

      foreach (string name in new[] { "Update", "UpdateNull" })
      {
        System.Reflection.MethodInfo method = AccessTools.DeclaredMethod(keyboard, name);

        if (method == null)
        {
          Logger.Error($"[Probe] MInput.KeyboardData.{name} introuvable");
          continue;
        }

        harmony.Patch(method,
            postfix: new HarmonyMethod(typeof(VirtualKeys), nameof(Update_patch)));

        hooked++;
      }

      if (hooked == 0)
      {
        Logger.Error("[Probe] aucune touche virtuelle : rien n'a pu etre accroche");
      }
    }

    /// <summary>Met un geste en file. Rend faux si la touche est inconnue.</summary>
    public static bool Enqueue(string keyName, int frames)
    {
      if (string.IsNullOrWhiteSpace(keyName))
      {
        return false;
      }

      if (string.Equals(keyName, "wait", StringComparison.OrdinalIgnoreCase))
      {
        // Une attente est un geste sans touche : la file avance, rien n'est presse.
        queue.Enqueue(new Held { Key = Keys.None, Frames = Math.Max(1, frames) });
        return true;
      }

      if (!Enum.TryParse(keyName, true, out Keys key))
      {
        return false;
      }

      queue.Enqueue(new Held { Key = key, Frames = Math.Max(1, frames) });
      return true;
    }

    /// <summary>Vide la file. Sert quand on veut reprendre la main tout de suite.</summary>
    public static void Clear()
    {
      queue.Clear();
      current = null;
      gap = 0;
    }

    /// <summary>Gestes encore en attente, celui en cours compris.</summary>
    public static int Pending => queue.Count + (current != null ? 1 : 0);

    /// <summary>La touche tenue en ce moment, ou "-".</summary>
    public static string Holding => current != null && current.Key != Keys.None
        ? current.Key.ToString()
        : "-";

    /// <summary>
    /// Fusionne la touche du moment dans l'etat que le jeu vient de lire.
    /// </summary>
    public static void Update_patch(object __instance)
    {
      try
      {
        Advance();

        if (current == null || current.Key == Keys.None)
        {
          return;
        }

        var data = __instance as MInput.KeyboardData;

        if (data == null)
        {
          return;
        }

        // On repart des touches REELLES et l'on ajoute la notre : le clavier physique
        // doit continuer de marcher pendant qu'on pilote, sans quoi on ne pourrait plus
        // reprendre la main.
        Keys[] real = data.CurrentState.GetPressedKeys();
        var merged = new Keys[real.Length + 1];

        Array.Copy(real, merged, real.Length);
        merged[real.Length] = current.Key;

        data.CurrentState = new KeyboardState(merged);
      }
      catch (Exception e)
      {
        Logger.Error("VirtualKeys.Update: " + e.Message);
      }
    }

    /// <summary>Fait avancer la file d'une image.</summary>
    private static void Advance()
    {
      if (gap > 0)
      {
        gap--;
        current = null;
        return;
      }

      if (current != null)
      {
        current.Frames--;

        if (current.Frames > 0)
        {
          return;
        }

        current = null;
        gap = GAP;
        return;
      }

      if (queue.Count > 0)
      {
        current = queue.Dequeue();
      }
    }
  }
}
