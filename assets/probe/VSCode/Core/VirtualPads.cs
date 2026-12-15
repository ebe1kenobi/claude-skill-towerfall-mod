using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Monocle;
using MonoMod.Utils;
using TowerFall;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Des manettes virtuelles, pour les ecrans qui en exigent plusieurs.
  ///
  /// <b>Un seul clavier ne suffit pas a lancer une partie.</b> L'ecran de selection
  /// refuse de passer a la suite tant que DEUX archers ne sont pas entres, et chacun
  /// doit valider sur SA propre entree. Piloter le jeu avec un unique clavier virtuel
  /// s'arrete donc net a cet ecran - ce qui est precisement l'ecran qu'il faut traverser
  /// pour arriver a une manche.
  ///
  /// <b>On donne donc a un emplacement libre un clavier a lui.</b> C'est ce que fait
  /// deja le mod d'IA pour ses agents : une <c>KeyboardConfig</c> par emplacement, avec
  /// des touches que personne n'utilise. Le jeu ne fait aucune difference entre cette
  /// entree et celle d'un joueur ; il n'y a rien a simuler, juste une entree de plus.
  ///
  /// <b>On ne prend jamais un emplacement OCCUPE sans le dire.</b> Les manettes reelles
  /// sont attribuees au demarrage : ecraser celle de quelqu'un lui retirerait le
  /// controle au milieu de sa partie. On n'occupe que le vide, et <c>take</c> - qui
  /// force - repose ce qu'il a trouve quand on le lui rend.
  /// </summary>
  public static class VirtualPads
  {
    /// <summary>
    /// Le clavier d'un emplacement virtuel.
    ///
    /// Le pave numerique pour le premier, les touches de fonction hautes pour les
    /// suivants : aucune de ces touches n'est utilisee par le jeu ni par les
    /// configurations d'origine, donc rien ne repond deux fois.
    /// </summary>
    private static KeyboardConfig ConfigFor(int slot)
    {
      var config = KeyboardConfig.GetDefault();

      switch (slot)
      {
        case 1:
          config.Up = [Keys.NumPad8];
          config.Down = [Keys.NumPad2];
          config.Left = [Keys.NumPad4];
          config.Right = [Keys.NumPad6];
          config.Jump = [Keys.NumPad0];
          config.Shoot = [Keys.NumPad1];
          config.AltShoot = [Keys.NumPad7];
          config.Dodge = [Keys.NumPad9];
          config.Arrows = [Keys.NumPad5];
          config.MenuAlt = [Keys.Decimal];
          config.Start = [Keys.Add];
          break;

        default:
          config.Up = [Keys.F13];
          config.Down = [Keys.F14];
          config.Left = [Keys.F15];
          config.Right = [Keys.F16];
          config.Jump = [Keys.F17];
          config.Shoot = [Keys.F18];
          config.AltShoot = [Keys.F19];
          config.Dodge = [Keys.F20];
          config.Arrows = [Keys.F21];
          config.MenuAlt = [Keys.F22];
          config.Start = [Keys.F23];
          break;
      }

      return config;
    }

    /// <summary>Ce qui occupait l'emplacement avant nous, pour le lui rendre.</summary>
    private static readonly Dictionary<int, PlayerInput> displaced =
        new Dictionary<int, PlayerInput>();

    /// <summary>Les emplacements que nous tenons.</summary>
    private static readonly HashSet<int> ours = new HashSet<int>();

    /// <summary>
    /// Installe un clavier virtuel sur un emplacement.
    /// </summary>
    /// <param name="force">
    /// Vrai pour prendre un emplacement DEJA occupe. A n'employer qu'en connaissance de
    /// cause : la manette qui s'y trouvait cesse de repondre jusqu'a ce qu'on rende
    /// l'emplacement.
    /// </param>
    public static string Join(int slot, bool force)
    {
      if (TFGame.PlayerInputs == null || slot < 0 || slot >= TFGame.PlayerInputs.Length)
      {
        return $"emplacement {slot} hors du tableau";
      }

      PlayerInput here = TFGame.PlayerInputs[slot];

      if (here != null && !force)
      {
        return $"emplacement {slot} deja tenu par {here.GetType().Name}"
            + " - utiliser 'take' pour le prendre quand meme";
      }

      if (!ours.Contains(slot))
      {
        displaced[slot] = here;
      }

      TFGame.PlayerInputs[slot] = new KeyboardInput(ConfigFor(slot), slot);
      ours.Add(slot);

      int rebound = Rebind(slot);

      return $"emplacement {slot} pris par un clavier virtuel"
          + (rebound > 0 ? $" ({rebound} portrait rebranche)" : "");
    }

    /// <summary>Rend un emplacement a ce qui l'occupait.</summary>
    public static string Release(int slot)
    {
      if (!ours.Contains(slot))
      {
        return $"emplacement {slot} n'est pas a nous";
      }

      if (TFGame.PlayerInputs != null && slot < TFGame.PlayerInputs.Length)
      {
        TFGame.PlayerInputs[slot] = displaced.TryGetValue(slot, out PlayerInput before)
            ? before
            : null;
      }

      ours.Remove(slot);
      displaced.Remove(slot);

      return $"emplacement {slot} rendu";
    }

    /// <summary>
    /// Rebranche les portraits de l'ecran de selection sur la nouvelle entree.
    ///
    /// <b>Sans cela, prendre un emplacement ne sert a rien sur cet ecran.</b> Chaque
    /// <c>RollcallElement</c> RETIENT l'entree qu'il a trouvee a sa construction, dans un
    /// champ prive <c>input</c>, et c'est celle-la qu'il interroge - pas
    /// <c>TFGame.PlayerInputs</c>. Remplacer l'entree apres coup laissait donc le
    /// portrait sourd : on appuyait, rien n'entrait, et l'ecran refusait de passer a la
    /// suite faute de deux archers.
    ///
    /// On ne peut pas non plus prendre l'emplacement AVANT d'arriver la : le mod d'IA
    /// repose l'entree qu'il avait mise de cote quand le portrait se construit. Il faut
    /// donc prendre ici, et rebrancher.
    /// </summary>
    private static int Rebind(int slot)
    {
      Scene scene = Engine.Instance?.Scene;

      if (scene == null)
      {
        return 0;
      }

      int done = 0;

      foreach (KeyValuePair<int, Layer> layer in scene.Layers)
      {
        foreach (Entity entity in layer.Value.Entities)
        {
          if (entity is not RollcallElement)
          {
            continue;
          }

          using var data = DynamicData.For(entity);

          if (data.Get("playerIndex") is int index && index == slot)
          {
            data.Set("input", TFGame.PlayerInputs[slot]);
            done++;
          }
        }
      }

      return done;
    }

    /// <summary>Ce qui tient chaque emplacement, pour le fichier d'etat.</summary>
    public static string Describe()
    {
      if (TFGame.PlayerInputs == null)
      {
        return "-";
      }

      var parts = new List<string>();

      for (int i = 0; i < TFGame.PlayerInputs.Length; i++)
      {
        PlayerInput input = TFGame.PlayerInputs[i];

        string what = input == null ? "vide" : input.GetType().Name;

        parts.Add($"{i}:{what}{(ours.Contains(i) ? "*" : "")}");
      }

      return string.Join(",", parts);
    }
  }
}
