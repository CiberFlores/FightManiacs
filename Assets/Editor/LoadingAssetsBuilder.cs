using System.Collections.Generic;
using System.IO;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Crea (sin sobrescribir lo existente) los datos de las pantallas de carga: material del fondo, perfil del escenario actual,
    /// catálogo de escenarios, catálogo de consejos y las piezas de arte nuevas de la pantalla VS.
    /// </summary>
    public static class LoadingAssetsBuilder
    {
        public const string StageCatalogPath = "Assets/Resources/Stages/StageCatalog.asset";
        public const string TipCatalogPath = "Assets/Resources/Stages/TipCatalog.asset";
        public const string BackgroundMaterialPath = "Assets/Resources/Loading/CinematicBackground.mat";

        [MenuItem("Fight Maniacs/Build Loading Screen Assets")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            Directory.CreateDirectory("Assets/Data/Stages");
            Directory.CreateDirectory("Assets/Resources/Stages");
            Directory.CreateDirectory("Assets/Resources/Loading");

            string art = HudArtBuilder.Build(false); // solo escribe las piezas que falten

            int created = 0;

            if (AssetDatabase.LoadAssetAtPath<Material>(BackgroundMaterialPath) == null)
            {
                var shader = Shader.Find("FightManiacs/UI/CinematicBackground");
                if (shader == null) return "Falta el shader FightManiacs/UI/CinematicBackground (¿error de compilación del shader?)";
                AssetDatabase.CreateAsset(new Material(shader), BackgroundMaterialPath);
                created++;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(StageCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StageCatalogAsset>();
                foreach (var name in new[] { "ring", "Stage_RodaDoSol", "Stage_AndenCero", "Stage_PatioMascaras" })
                {
                    var profile = AssetDatabase.LoadAssetAtPath<StageProfileAsset>("Assets/Data/Stages/" + name + ".asset");
                    if (profile != null) catalog.stages.Add(profile);
                }
                AssetDatabase.CreateAsset(catalog, StageCatalogPath);
                created++;
            }

            if (AssetDatabase.LoadAssetAtPath<TipCatalogAsset>(TipCatalogPath) == null)
            {
                var tips = ScriptableObject.CreateInstance<TipCatalogAsset>();
                tips.tips = DefaultTips();
                AssetDatabase.CreateAsset(tips, TipCatalogPath);
                created++;
            }

            AssetDatabase.SaveAssets();
            return art + " | " + created + " recursos de carga creados";
        }

        static TipEntry T(string id, string es, string en = null, TipModes modes = TipModes.All, TipDevice device = TipDevice.Any)
        {
            var t = new TipEntry { id = id, modes = modes, device = device, lines = new List<TipLine> { new TipLine { language = "es", text = es } } };
            if (en != null) t.lines.Add(new TipLine { language = "en", text = en });
            return t;
        }

        // Solo describen mecánicas que existen en el juego.
        static List<TipEntry> DefaultTips() => new List<TipEntry>
        {
            T("block", "Mantén atrás para bloquear de pie y abajo + atrás para bloquear los golpes bajos.", "Hold back to block standing and down-back to block low attacks."),
            T("sidestep", "Los desplazamientos laterales te ayudan a controlar el espacio y a esquivar golpes lineales.", "Sidesteps help you control space and dodge linear attacks."),
            T("training", "Practica tus combos en el modo Entrenamiento: el panel mide la ventaja real de cada ataque.", "Practice your combos in Training mode: the panel measures each attack's real advantage.", TipModes.Versus | TipModes.VersusCpu),
            T("recovery", "Observa la recuperación del rival antes de contraatacar: un ataque fallado se puede castigar.", "Watch your rival's recovery before countering: a whiffed attack can be punished."),
            T("fast", "Los ataques rápidos pueden interrumpir movimientos lentos.", "Fast attacks can interrupt slow moves."),
            T("throw", "Si te agarran, pulsa a tiempo el botón de escape para soltarte.", "If you are grabbed, press the escape button in time to break free."),
            T("parry", "Algunos luchadores pueden desviar golpes con la parada: la altura del golpe importa.", "Some fighters can parry strikes: the height of the attack matters."),
            T("juggle", "Un lanzador deja al rival en el aire, pero los combos aéreos tienen un límite de golpes."),
            T("counter", "Golpear mientras el rival prepara un ataque produce un contraataque con más daño."),
            T("backdash", "Pulsa atrás dos veces para retroceder rápido: los primeros frames son invulnerables."),
            T("pause", "Pausa con {PAUSE}; desde ahí puedes pedir la revancha o volver a la selección."),
            T("cpu", "Sube el nivel de la CPU desde el menú principal cuando domines al rival.", null, TipModes.VersusCpu),
            T("record", "Con teclado: F11 graba tus entradas y F12 las reproduce con el muñeco para practicar castigos.", null, TipModes.Training, TipDevice.Keyboard),
        };
    }
}
