using System.IO;
using System.Linq;
using System.Text;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Escribe <c>docs/COMBOS.md</c>: los combos de los 10 luchadores comprobados en la simulación (cada golpe conecta y cancela en
    /// el siguiente), con sus comandos, golpes y daño, más los combos con nombre del Arsenal. Se genera de los datos: no se edita a mano.
    /// </summary>
    public static class ComboListBuilder
    {
        public const string OutputPath = "docs/COMBOS.md";

        [MenuItem("Fight Maniacs/Generar lista de combos (docs\\COMBOS.md)")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";
            MoveListLogic.ClearComboCache();
            var sb = new StringBuilder();
            sb.Append("# Lista de combos de Fight Maniacs\n\n");
            sb.Append("Generada de los datos del juego con *Fight Maniacs → Generar lista de combos*. Cada combo de esta lista se ha **comprobado en la simulación**: ");
            sb.Append("todos sus golpes conectan contra un rival quieto y cada uno cancela en el siguiente. Los mismos combos salen en el juego en la lista de movimientos (tecla **M** o pausa → Lista de movimientos).\n\n");
            sb.Append("**Cómo leer los comandos** (mirando al rival): 1, 2, 3, 4 = botones; → adelante, ← atrás, ↓ abajo, ↘ abajo-adelante, ↙ abajo-atrás; ");
            sb.Append("↓↘→ = cuarto de círculo adelante; ↓↙← = cuarto de círculo atrás; →↓↘ = «dragón». En un combo, pulsa el siguiente comando cuando el golpe anterior conecte. ");
            sb.Append("El daño es el base (sistema clásico); con Dominio cambia según zonas, cadenas y furia.\n\n");

            int total = 0;
            var log = new StringBuilder();
            foreach (var def in roster.fighters.Where(f => f != null))
            {
                var routes = MoveListLogic.VerifiedCombos(def);
                var named = MoveListLogic.Combos(def);
                sb.Append("## ").Append(def.displayName);
                if (!string.IsNullOrEmpty(def.martialArts)) sb.Append(" · ").Append(def.martialArts);
                sb.Append(" (").Append(def.styleName).Append(")\n\n");
                if (named.Count > 0)
                {
                    sb.Append("**Combos con nombre:** ");
                    sb.Append(string.Join(" · ", named.Select(c => c.Name + " (" + c.Input + ")")));
                    sb.Append("\n\n");
                }
                sb.Append("| # | Comando | Golpes | Resultado |\n|---|---|---|---|\n");
                for (int i = 0; i < routes.Count; i++)
                {
                    var r = routes[i];
                    sb.Append("| ").Append(i + 1).Append(" | **").Append(MoveListLogic.RouteInput(def, r)).Append("** | ")
                      .Append(MoveListLogic.RouteName(def, r)).Append(" | ").Append(MoveListLogic.RouteInfo(r)).Append(" |\n");
                }
                if (routes.Count == 0) sb.Append("| – | – | Sin combos de cancelación | – |\n");
                sb.Append("\nRemate de furia: **1+2** con la furia activa (se activa con **2+4** gastando 1 de ímpetu).\n\n");
                total += routes.Count;
                var cfg = ComboRoutes.ConfigFor(def.ToStats(), DamageRules.Classic);
                var all = ComboRoutes.Enumerate(cfg.P1.Moves);
                log.Append(def.displayName).Append(" ").Append(routes.Count).Append("/").Append(all.Count);
                foreach (var slots in all) { var r = ComboRoutes.Verify(cfg, slots); if (!r.Verified) log.Append(" [no: ").Append(string.Join(",", r.Ids)).Append(" llega ").Append(r.Hits).Append("]"); }
                log.Append("; ");
            }
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputPath);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            return "Lista de combos: " + total + " combos comprobados en " + path + " | " + log;
        }
    }
}
