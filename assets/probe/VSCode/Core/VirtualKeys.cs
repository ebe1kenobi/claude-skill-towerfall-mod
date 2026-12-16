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
      // **On insere notre appel DANS Engine.Update, juste apres MInput.Update().**
      //
      // MInput.Update appelle Keyboard.Update() quand la fenetre a le focus, et
      // Keyboard.UpdateNull() sinon - or piloter depuis un terminal veut dire que la
      // fenetre n'a PAS le focus. Jusqu'a FortRise 5.3.4 on accrochait donc ces deux
      // methodes par postfixe. Sous FortRise 5.5.0 (net10, JIT a niveaux) cela ne tient
      // plus : le JIT recompile l'appelant au bout de quelques secondes et y INLINE
      // l'appele, ce qui contourne le detour. Constate le 2026-12-16 : postfixe sur
      // KeyboardData.Update jamais appele ; postfixe sur MInput.Update appele ~40 s puis
      // plus jamais (file de touches figee), sans une ligne d'erreur.
      //
      // Engine.Update, lui, est appele par appel virtuel depuis Game.Tick : jamais inline.
      // Un transpileur y ajoute notre appel apres celui de MInput.Update, a l'endroit ou
      // l'etat du clavier vient d'etre pose et ou la scene ne l'a pas encore lu.
      System.Reflection.MethodInfo engineUpdate = AccessTools.DeclaredMethod(typeof(Engine), "Update");

      if (engineUpdate == null)
      {
        Logger.Error("[Probe] Engine.Update introuvable : aucune touche virtuelle");
        return;
      }

      harmony.Patch(engineUpdate,
          transpiler: new HarmonyMethod(typeof(VirtualKeys), nameof(EngineUpdate_transpiler)));

      if (inserted == 0)
      {
        Logger.Error("[Probe] appel a MInput.Update introuvable dans Engine.Update : aucune touche virtuelle");
      }
    }

    private static int inserted;

    /// <summary>Ajoute <c>VirtualKeys.AfterInput()</c> apres chaque <c>call MInput.Update</c>.</summary>
    public static IEnumerable<CodeInstruction> EngineUpdate_transpiler(IEnumerable<CodeInstruction> instructions)
    {
      System.Reflection.MethodInfo after = AccessTools.Method(typeof(VirtualKeys), nameof(AfterInput));

      foreach (CodeInstruction ins in instructions)
      {
        yield return ins;

        if ((ins.opcode == System.Reflection.Emit.OpCodes.Call || ins.opcode == System.Reflection.Emit.OpCodes.Callvirt)
            && ins.operand is System.Reflection.MethodInfo m
            && m.Name == "Update"
            && m.DeclaringType != null && m.DeclaringType.Name == "MInput"
            && m.GetParameters().Length == 0)
        {
          yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, after);
          inserted++;
        }
      }
    }

    /// <summary>Nombre d'images ou l'on est passe (diagnostic, ligne vk.calls de state.txt).</summary>
    public static long Calls;

    /// <summary>Appele chaque image par Engine.Update, l'etat du clavier tout juste lu.</summary>
    public static void AfterInput()
    {
      Calls++;
      Update_patch(MInput.Keyboard);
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
