using System;
using System.Collections.Generic;
using System.Text;
using FortRise;
using HarmonyLib;
using TowerFall;

namespace TFModFortRiseProbe
{
  /// <summary>
  /// Ce que le tirage des coffres va REELLEMENT utiliser, une ligne par manche.
  ///
  /// <b>Huit mods ecrivent dans la meme table, et aucun ne voit ce que les autres y
  /// mettent.</b> Un pickup traverse trois etapes avant d'avoir un poids : le
  /// <c>Chance</c> declare a son inscription, le masque que son crochet de tour
  /// modifie, et le produit des deux que le constructeur du <c>TreasureSpawner</c>
  /// calcule - apres quoi les exclusions de variantes, le melange de fleches et les
  /// postfixes des mods peuvent encore tout reecrire. Chaque mod ne journalise que son
  /// intention ; personne ne journalise le resultat.
  ///
  /// <b>D'ou cette sonde, posee au seul endroit qui voit la verite</b> : en postfix du
  /// constructeur, donc apres tout le monde. Elle ne modifie rien - elle lit
  /// <c>TreasureRates</c> tel quel et le nomme. Comparer ce qu'un mod a demande a ce
  /// qui est ressorti separe en une lecture "le crochet a mal calcule" de "quelqu'un a
  /// ecrase apres coup", qui sont deux enquetes completement differentes.
  ///
  /// Le poids est RELATIF : ce qui compte n'est pas 0,001 dans l'absolu mais sa part du
  /// total. Un objet a 0,001 dans un tirage ou tout le reste vaut 1 sort une fois sur
  /// mille ; le meme, si un voisin monte a 20, ne sort plus jamais. La ligne donne donc
  /// aussi le pourcentage, qui est la seule facon de lire un taux.
  /// </summary>
  public class TreasureTrace : IHookable
  {
    public static void Load(IHarmony harmony)
    {
      // Les DEUX constructeurs, et il en faut bien deux : celui a quatre arguments
      // porte le calcul, mais le versus passe par celui a deux, qui le chaine. Un
      // postfix sur le seul chemin utilise en versus suffirait aujourd'hui et manquerait
      // le jour ou un mod fabrique son spawner autrement.
      var full = AccessTools.DeclaredConstructor(typeof(TreasureSpawner),
          [typeof(Session), typeof(int[]), typeof(float), typeof(bool)]);

      if (full == null)
      {
        Logger.Error("[Trésors] constructeur du TreasureSpawner introuvable : aucune trace");
        return;
      }

      harmony.Patch(full, postfix: new HarmonyMethod(typeof(TreasureTrace), nameof(Ctor_post)));

      // **Le constructeur a DEUX arguments aussi, et il n'est pas redondant.** Il chaine
      // vers celui-ci, donc notre postfix tombe AVANT les postfixes que les mods posent
      // sur lui - c'est ainsi que le mode TEST des pickups ecrit son taux apres notre
      // ligne, qui l'annonce alors a zero. En repassant a la fin du chemin court on voit
      // l'etat REELLEMENT final ; la ligne est tue si rien n'a bouge.
      var chained = AccessTools.DeclaredConstructor(typeof(TreasureSpawner),
          [typeof(Session), typeof(VersusTowerData)]);

      if (chained != null)
      {
        harmony.Patch(chained, postfix: new HarmonyMethod(typeof(TreasureTrace), nameof(Chained_post)));
      }
    }

    /// <summary>Le meme compte rendu, une fois les postfixes des mods passes.</summary>
    private static void Chained_post(TreasureSpawner __instance)
    {
      Report(__instance, null);
    }

    /// <summary>La derniere ligne ecrite, pour ne pas la repeter a chaque manche.</summary>
    private static string last;

    private static void Ctor_post(TreasureSpawner __instance, int[] mask)
    {
      Report(__instance, mask);
    }

    /// <summary>
    /// Le compte rendu proprement dit.
    /// </summary>
    /// <param name="mask">
    /// Le masque de la tour APRES le passage des crochets, ou null quand on ne l'a pas.
    ///
    /// <b>C'est la moitie du calcul, et sans elle on ne peut pas conclure.</b> Le poids
    /// final vaut masque x Chance : un pickup a zero peut l'etre parce que son crochet n'a
    /// rien pose - c'est son reglage - ou parce que le Chance vaut zero alors que le
    /// masque, lui, est bien rempli - et c'est alors la table de la TOUR qui est en cause,
    /// pas le mod. Les deux se corrigent a des endroits opposes.
    /// </param>
    private static void Report(TreasureSpawner __instance, int[] mask)
    {
      try
      {
        float[] rates = __instance?.TreasureRates;

        if (rates == null)
        {
          return;
        }

        float total = 0f;

        foreach (float rate in rates)
        {
          if (rate > 0f)
          {
            total += rate;
          }
        }

        var line = new StringBuilder();
        line.Append("[Trésors] tirage : ");

        if (total <= 0f)
        {
          line.Append("VIDE - aucun objet ne peut tomber");
        }
        else
        {
          bool first = true;

          for (int i = 0; i < rates.Length; i++)
          {
            if (rates[i] <= 0f)
            {
              continue;
            }

            if (!first)
            {
              line.Append(" | ");
            }

            first = false;

            line.Append($"{NameOf(i)}={rates[i]:0.####}"
                + $" ({rates[i] / total * 100f:0.##}%)");
          }

          line.Append($" | total {total:0.###}");
        }

        line.Append(Silent(rates, mask));

        // Une ligne par TOUR et non par manche : la table est refabriquee a chaque
        // manche, identique tant qu'on ne change ni de tour ni de reglage. Repetee, elle
        // noierait le journal ; tue, elle laisserait croire que rien ne se passe.
        string text = line.ToString();

        if (text == last)
        {
          return;
        }

        last = text;
        Logger.Info(text);
      }
      catch (Exception e)
      {
        Logger.Error("TreasureTrace.Ctor_post: " + e.Message);
      }
    }

    /// <summary>
    /// Les pickups de mod INSCRITS mais a zero, nommes un par un.
    ///
    /// <b>C'est la moitie manquante, et c'est elle qui repond a la question qu'on pose
    /// vraiment.</b> Une ligne qui ne montre que les taux non nuls dit "PlayTag n'est pas
    /// dans le tirage" sans dire pourquoi, et les deux causes possibles demandent des
    /// gestes opposes : un pickup ABSENT de cette liste n'a pas ete inscrit - le mod est
    /// desactive, ou son inscription a echoue - tandis qu'un pickup PRESENT ici a bien
    /// ete inscrit et vaut zero parce que son propre reglage le veut : variante non
    /// cochee, taux sur OFF, ou mode TEST qui pose son taux ailleurs.
    ///
    /// Seuls les pickups de MOD sont listes. Les cases vanilla a zero sont la norme - une
    /// tour n'offre jamais tout - et les enumerer noierait les quelques-unes qu'on est
    /// venu regarder.
    /// </summary>
    private static string Silent(float[] rates, int[] mask)
    {
      var names = new List<string>();

      try
      {
        foreach (KeyValuePair<string, IPickupEntry> entry in PickupsRegistry.GetAllPickups())
        {
          int index = (int)entry.Value.Pickups;

          if (index >= 0 && index < rates.Length && rates[index] <= 0f)
          {
            // Le masque dit LEQUEL des deux facteurs manque. Un masque a zero veut dire
            // que le crochet du mod n'a rien demande ; un masque rempli avec un poids nul
            // veut dire que le Chance de la tour vaut zero pour cette case, ce qui n'a
            // rien a voir et ne se corrige pas au meme endroit.
            string got = mask != null && index < mask.Length
                ? $",masque={mask[index]}"
                : "";

            names.Add($"{entry.Key}[x{entry.Value.Configuration.Chance:0.###}{got}]");
          }
        }
      }
      catch
      {
        return "";
      }

      if (names.Count == 0)
      {
        return " || tous les pickups de mod sont dans le tirage";
      }

      names.Sort(StringComparer.OrdinalIgnoreCase);

      return " || inscrits mais A ZERO (leur propre reglage les eteint) : "
          + string.Join(", ", names);
    }

    /// <summary>
    /// Le nom d'un index de la table.
    ///
    /// L'enumeration <c>Pickups</c> du jeu s'arrete a vingt et un : au-dela ce sont les
    /// pickups des mods, dont l'index est attribue a l'inscription et n'a donc AUCUN nom
    /// dans l'enumeration. Sans le registre, la ligne dirait "21=1" - c'est-a-dire
    /// exactement rien, alors que ce sont ces cases-la qu'on vient regarder.
    /// </summary>
    private static string NameOf(int index)
    {
      try
      {
        IReadOnlyDictionary<string, IPickupEntry> pickups = PickupsRegistry.GetAllPickups();

        foreach (KeyValuePair<string, IPickupEntry> entry in pickups)
        {
          if ((int)entry.Value.Pickups == index)
          {
            // Le Chance d'inscription est rappele : c'est le facteur par lequel le
            // masque est multiplie, et l'oublier a l'inscription le laisse a 1 - mille
            // fois trop haut pour qui compte en milliemes. Le voir dans la ligne evite
            // d'avoir a aller le chercher dans le code du mod.
            return $"{entry.Key}[x{entry.Value.Configuration.Chance:0.###}]";
          }
        }
      }
      catch
      {
        // Le registre n'est qu'un confort : sans lui l'index reste lisible.
      }

      return Enum.IsDefined(typeof(Pickups), index)
          ? ((Pickups)index).ToString()
          : index.ToString();
    }
  }
}
