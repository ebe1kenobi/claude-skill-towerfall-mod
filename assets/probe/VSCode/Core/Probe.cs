using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Ce que le jeu montre, ecrit dans un fichier - et ce qu'on lui demande, lu dans un
  /// autre.
  ///
  /// <b>Ce mod n'ajoute rien au jeu.</b> Il existe pour qu'on puisse le regarder et le
  /// commander de l'exterieur, sans etre devant. Trois seances de mise au point y sont
  /// passees faute de cela : chaque question - "ou sont les archers ?", "quel ecran est
  /// affiche ?" - demandait un aller-retour d'une minute avec quelqu'un devant l'ecran.
  ///
  /// <b>Deux fichiers, et rien d'autre.</b> Pas de socket, pas de port, pas de service :
  /// un fichier qu'on ecrase et un fichier qu'on consomme. C'est lisible avec n'importe
  /// quoi, cela survit a un plantage du jeu, et cela ne peut pas laisser une porte
  /// ouverte derriere soi.
  ///
  /// <b>L'etat est ecrit en clair, une donnee par ligne.</b> Du JSON demanderait un
  /// analyseur pour repondre a "sur quelle option suis-je" ; ici un simple filtre suffit.
  /// </summary>
  public class Probe : IHookable
  {
    /// <summary>Images entre deux ecritures d'etat. Six par seconde suffisent a suivre.</summary>
    private const int EVERY = 10;

    private static int tick;

    /// <summary>Le dossier d'echange, sous les sauvegardes du mod.</summary>
    public static string Root => TFModFortRiseProbeModule.SavePath;

    /// <summary>Ce que le jeu montre. Reecrit en entier a chaque fois.</summary>
    private static string StateFile => Path.Combine(Root, "state.txt");

    /// <summary>Ce qu'on demande. CONSOMME : efface des qu'il est lu.</summary>
    private static string InputFile => Path.Combine(Root, "input.txt");

    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(TFGame), "Update"),
          postfix: new HarmonyMethod(typeof(Probe), nameof(Update_patch)));
    }

    public static void Update_patch()
    {
      try
      {
        // Les ordres sont lus a CHAQUE image : quand on en depose, on veut qu'ils
        // partent tout de suite, pas dans un sixieme de seconde.
        ReadInput();
        AutoAdvance.Tick();

        if (++tick < EVERY)
        {
          return;
        }

        tick = 0;
        WriteState();
      }
      catch (Exception e)
      {
        Logger.Error("Probe.Update: " + e.Message);
      }
    }

    /// <summary>
    /// Le nom du mode versus selectionne, et la liste de tous les modes disponibles.
    ///
    /// FortRise tient un registre des modes : leur valeur d'enumeration ne veut rien
    /// dire hors de lui - un mod ajoute recoit un nombre attribue au chargement - mais
    /// il sait rendre le nom. On demande donc au registre plutot que de convertir un
    /// entier qui changerait a la prochaine installation.
    /// </summary>
    private static string ModeName()
    {
      MatchSettings settings = MainMenu.VersusMatchSettings;

      if (settings == null)
      {
        return "-";
      }

      try
      {
        foreach (IVersusGameModeEntry entry in GameModeRegistry.VersusGameModes)
        {
          if (entry != null && entry.Modes == settings.Mode)
          {
            return entry.Name;
          }
        }
      }
      catch (Exception)
      {
      }

      return settings.Mode.ToString();
    }

    /// <summary>Tous les modes proposes, dans l'ordre ou la fleche droite les parcourt.</summary>
    private static string ModeList()
    {
      try
      {
        var names = new List<string>();

        foreach (IVersusGameModeEntry entry in GameModeRegistry.VersusGameModes)
        {
          if (entry != null)
          {
            names.Add(entry.Name);
          }
        }

        return string.Join(" | ", names);
      }
      catch (Exception)
      {
        return "-";
      }
    }

    /// <summary>Les emplacements ou un archer est entre, separes par des virgules.</summary>
    private static string Joined()
    {
      if (TFGame.Players == null)
      {
        return "-";
      }

      var joined = new List<string>();

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (TFGame.Players[i])
        {
          joined.Add(i.ToString());
        }
      }

      return joined.Count == 0 ? "aucun" : string.Join(",", joined);
    }

    // ------------------------------------------------------------------
    // Les ordres
    // ------------------------------------------------------------------

    /// <summary>
    /// Lit et CONSOMME le fichier d'ordres.
    ///
    /// Efface avant d'executer : si un ordre fait tomber le jeu, il ne sera pas rejoue
    /// au redemarrage, en boucle. Un outil de mise au point ne doit jamais pouvoir
    /// empecher de relancer.
    /// </summary>
    private static void ReadInput()
    {
      if (!File.Exists(InputFile))
      {
        return;
      }

      string[] lines;

      try
      {
        lines = File.ReadAllLines(InputFile);
        File.Delete(InputFile);
      }
      catch (IOException)
      {
        // Le fichier est encore en cours d'ecriture : on repassera a l'image suivante.
        return;
      }

      foreach (string raw in lines)
      {
        string line = raw.Trim();

        if (line.Length == 0 || line.StartsWith("#"))
        {
          continue;
        }

        if (string.Equals(line, "clear", StringComparison.OrdinalIgnoreCase))
        {
          VirtualKeys.Clear();
          continue;
        }

        string[] parts = line.Split(' ');

        // Prendre ou rendre un emplacement de manette. "join" ne prend que le vide,
        // "take" force : ecraser une manette reelle retire le controle a quelqu'un, ce
        // qui doit se demander explicitement.
        if (parts.Length > 1
            && (parts[0] is "join" or "take" or "release")
            && int.TryParse(parts[1], out int slot))
        {
          string done = parts[0] == "release"
              ? VirtualPads.Release(slot)
              : VirtualPads.Join(slot, parts[0] == "take");

          Logger.Info("[Probe] " + done);
          continue;
        }
        if (AutoAdvance.Command(parts))
        {
          continue;
        }

        int frames = parts.Length > 1 && int.TryParse(parts[1], out int n) ? n : 4;

        if (!VirtualKeys.Enqueue(parts[0], frames))
        {
          Logger.Info($"[Probe] ordre incompris : {line}");
        }
      }
    }

    // ------------------------------------------------------------------
    // L'etat
    // ------------------------------------------------------------------

    private static void WriteState()
    {
      var text = new StringBuilder();

      Scene scene = Engine.Instance?.Scene;

      text.AppendLine("time=" + DateTime.Now.ToString("HH:mm:ss"));
      text.AppendLine("scene=" + (scene == null ? "-" : scene.GetType().Name));
      // La fenetre a-t-elle le focus ? Sans cette ligne on ne peut pas distinguer "la
      // touche n'a pas marche" de "le jeu ne lisait pas le clavier", et c'est
      // exactement la confusion qui vient de couter un essai.
      text.AppendLine("active=" + (Engine.Instance != null && Engine.Instance.IsActive));
      text.AppendLine("queue=" + VirtualKeys.Pending);
      text.AppendLine("holding=" + VirtualKeys.Holding);
      text.AppendLine("vk.calls=" + VirtualKeys.Calls);
      text.AppendLine("auto=" + AutoAdvance.Describe);

      // Qui tient quel emplacement : sans cela on ne sait pas si une touche envoyee
      // atteindra quelqu'un. Une etoile marque les emplacements que la sonde occupe.
      text.AppendLine("inputs=" + VirtualPads.Describe());

      // QUI a rejoint. Sans cette ligne, l'ecran de selection est muet : on appuie sans
      // savoir si l'archer est entre, et l'on ne peut pas distinguer "la touche n'est
      // pas passee" de "elle est passee mais sur la mauvaise entree".
      text.AppendLine("players=" + Joined());

      if (scene is MainMenu menu)
      {
        Menu(text, menu);
      }
      else if (scene is Level level)
      {
        Arena(text, level);
      }

      try
      {
        Directory.CreateDirectory(Root);
        File.WriteAllText(StateFile, text.ToString());
      }
      catch (IOException)
      {
        // Quelqu'un lit le fichier a cet instant : on reecrira dans dix images.
      }
    }

    /// <summary>
    /// L'ecran de menu : son etat, et ce qui y est ecrit.
    ///
    /// <b>Les libelles sont trouves par REFLEXION, et c'est le seul moyen tenable.</b>
    /// Ce depot ajoute une trentaine d'ecrans, chacun avec ses propres classes de
    /// boutons ; enumerer les types connus reviendrait a tenir cette liste a jour pour
    /// toujours, et a ne rien voir des ecrans a venir. On cherche donc, sur chaque
    /// entite de la scene, un texte et un drapeau de selection, quel que soit le type
    /// qui les porte.
    /// </summary>
    private static void Menu(StringBuilder text, MainMenu menu)
    {
      text.AppendLine("menu.state=" + menu.State);
      text.AppendLine("menu.canact=" + menu.CanAct);

      // **Le mode de jeu choisi, par son NOM.** Le bouton qui le porte ne garde aucune
      // chaine - il lit les reglages du match au moment de se dessiner - donc la liste
      // des libelles ne le montre pas. Sans cette ligne, choisir un mode revient a
      // appuyer a droite en comptant sans jamais savoir ou l'on est, ce qui est
      // exactement ce qu'un pilote ne doit pas avoir a faire.
      text.AppendLine("versus.mode=" + ModeName());

      var items = new List<string>();
      var kinds = new List<string>();
      string selected = null;

      foreach (KeyValuePair<int, Layer> layer in menu.Layers)
      {
        foreach (Entity entity in layer.Value.Entities)
        {
          if (!IsMenuEntity(entity))
          {
            continue;
          }

          string kind = entity.GetType().Name;

          if (!kinds.Contains(kind))
          {
            kinds.Add(kind);
          }

          string label = LabelOf(entity) ?? kind;
          bool on = SelectedOf(entity);

          items.Add(on ? ">" + label : label);

          if (on && selected == null)
          {
            selected = label;
          }
        }
      }

      text.AppendLine("ui.selected=" + (selected ?? "-"));
      text.AppendLine("ui.items=" + string.Join(" | ", items));

      // Les FAMILLES de boutons presentes : quand un libelle manque, c'est par la qu'on
      // saura quoi lire, sans avoir a deviner.
      text.AppendLine("ui.kinds=" + string.Join(",", kinds));

      // Les modes disponibles ne sont ecrits que sur l'ecran qui les propose : ailleurs
      // ils encombreraient l'etat sans rien apprendre.
      if (menu.State == MainMenu.MenuState.VersusOptions)
      {
        text.AppendLine("versus.modes=" + ModeList());
      }
    }

    /// <summary>
    /// Le libelle d'un bouton, trouve sans savoir comment il s'appelle.
    ///
    /// <b>Chercher des noms de champs connus ne marchait pas, et ne pouvait pas.</b> Le
    /// premier essai lisait "Text", "Title", "Label", "Name" - or <c>BladeButton</c>,
    /// le bouton du menu principal, garde le sien dans un champ PRIVE nomme <c>name</c>,
    /// en minuscule. Chaque famille de boutons du jeu a le sien, et ce depot en ajoute
    /// une trentaine : la liste ne serait jamais finie.
    ///
    /// On prend donc le probleme a l'envers : on lit TOUTES les chaines que porte
    /// l'entite et l'on garde la premiere qui ressemble a un libelle. C'est vrai des
    /// boutons d'aujourd'hui comme de ceux qu'on ecrira demain.
    ///
    /// Le champ retenu est MEMORISE par type : la reflexion complete ne se fait qu'une
    /// fois par famille de bouton, pas six fois par seconde.
    /// </summary>
    private static string LabelOf(Entity entity)
    {
      Type type = entity.GetType();

      if (labels.TryGetValue(type, out MemberInfo known))
      {
        return known == null ? null : Text(Value(entity, known));
      }

      const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic
          | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

      foreach (FieldInfo field in type.GetFields(Any))
      {
        if (field.FieldType != typeof(string))
        {
          continue;
        }

        string text = Text(Value(entity, field));

        if (text != null)
        {
          labels[type] = field;
          return text;
        }
      }

      foreach (PropertyInfo property in type.GetProperties(Any))
      {
        if (property.PropertyType != typeof(string) || !property.CanRead
            || property.GetIndexParameters().Length > 0)
        {
          continue;
        }

        string text = Text(Value(entity, property));

        if (text != null)
        {
          labels[type] = property;
          return text;
        }
      }

      labels[type] = null;
      return null;
    }

    /// <summary>Ou trouver le libelle, par famille de bouton. Null : cette famille n'en a pas.</summary>
    private static readonly Dictionary<Type, MemberInfo> labels = new Dictionary<Type, MemberInfo>();

    private static object Value(object target, MemberInfo member)
    {
      try
      {
        return member is FieldInfo field
            ? field.GetValue(target)
            : ((PropertyInfo)member).GetValue(target);
      }
      catch (Exception)
      {
        return null;
      }
    }

    /// <summary>Une chaine qui peut etre un libelle : courte, non vide, sur une ligne.</summary>
    private static string Text(object value)
    {
      if (value is not string text)
      {
        return null;
      }

      text = text.Trim();

      // Un libelle sur plusieurs lignes tiendrait sur une seule dans l'etat, et la barre
      // verticale y separe deja les entrees : les deux sont neutralises.
      return text.Length > 0 && text.Length <= 48
          ? text.Replace((char)10, ' ').Replace((char)13, ' ').Replace('|', '/')
          : null;
    }

    /// <summary>
    /// Est-ce une entite de MENU ?
    ///
    /// On demande a l'entite plutot qu'a une liste de types : tout ce que le jeu et ses
    /// mods posent dans un menu descend de <c>MenuItem</c>, et ce qui n'en descend pas
    /// mais porte un drapeau de selection joue le meme role.
    /// </summary>
    private static bool IsMenuEntity(Entity entity)
    {
      return entity is MenuItem || Member(entity, "Selected") is bool;
    }

    private static bool SelectedOf(Entity entity)
    {
      return Member(entity, "Selected") is bool on && on;
    }

    /// <summary>Un champ ou une propriete de ce nom, publique ou non.</summary>
    private static object Member(object target, string name)
    {
      const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic
          | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

      try
      {
        Type type = target.GetType();

        FieldInfo field = type.GetField(name, Any);

        if (field != null)
        {
          return field.GetValue(target);
        }

        PropertyInfo property = type.GetProperty(name, Any);

        return property != null && property.CanRead ? property.GetValue(target) : null;
      }
      catch (Exception)
      {
        return null;
      }
    }

    /// <summary>La manche en cours : ou l'on regarde, et ou sont les archers.</summary>
    private static void Arena(StringBuilder text, Level level)
    {
      try
      {
        Session session = level.Session;

        if (session?.MatchSettings != null)
        {
          text.AppendLine("level.mode=" + session.MatchSettings.Mode);
          text.AppendLine("level.round=" + session.RoundIndex);
        }

        Grid grid = level.Tiles?.Grid;

        if (grid != null)
        {
          text.AppendLine($"level.size={grid.CellsX * (int)grid.CellWidth}"
              + $"x{grid.CellsY * (int)grid.CellHeight}");
        }

        text.AppendLine($"camera={level.Camera.X:0},{level.Camera.Y:0}"
            + $" zoom={level.Camera.Zoom:0.00}");

        text.AppendLine("level.ending=" + level.Ending);

        foreach (Entity entity in level[GameTags.Player])
        {
          if (entity is Player player)
          {
            text.AppendLine($"player.{player.PlayerIndex}={player.X:0},{player.Y:0}"
                + $" state={player.State} dead={player.Dead}");
          }
        }
      }
      catch (Exception e)
      {
        text.AppendLine("level.error=" + e.Message);
      }
    }
  }
}
