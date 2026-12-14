using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum TipDevice : int { Any = 0, Gamepad = 1, Keyboard = 2 }

    [Flags]
    public enum TipModes : int { All = 0, Versus = 1, VersusCpu = 2, Training = 4 }

    /// <summary>Un consejo de combate con varias lenguas y filtros por modo y dispositivo.</summary>
    [Serializable]
    public sealed class TipEntry
    {
        public string id;
        [Tooltip("0 = todos los modos")] public TipModes modes = TipModes.All;
        public TipDevice device = TipDevice.Any;
        public List<TipLine> lines = new List<TipLine>();

        public string TextFor(string language)
        {
            foreach (var l in lines) if (l.language == language) return l.text;
            foreach (var l in lines) if (l.language == "es") return l.text; // respaldo: español
            return lines.Count > 0 ? lines[0].text : "";
        }
    }

    [Serializable]
    public struct TipLine
    {
        public string language;
        [TextArea(1, 3)] public string text;
    }

    /// <summary>Elige consejos sin repetirlos seguidos, filtrando por modo y dispositivo (lógica pura).</summary>
    public sealed class TipPicker
    {
        readonly List<string> _recent = new List<string>();
        readonly int _memory;
        System.Random _rng;

        public TipPicker(int memory = 4, int seed = 12345) { _memory = Mathf.Max(0, memory); _rng = new System.Random(seed); }

        public static bool Matches(TipEntry t, GameMode mode, TipDevice device)
        {
            bool modeOk = t.modes == TipModes.All
                          || (mode == GameMode.Versus && (t.modes & TipModes.Versus) != 0)
                          || (mode == GameMode.VersusCpu && (t.modes & TipModes.VersusCpu) != 0)
                          || (mode == GameMode.Training && (t.modes & TipModes.Training) != 0);
            bool devOk = t.device == TipDevice.Any || t.device == device;
            return modeOk && devOk;
        }

        public TipEntry Pick(IList<TipEntry> all, GameMode mode, TipDevice device)
        {
            var pool = new List<TipEntry>();
            foreach (var t in all) if (t != null && Matches(t, mode, device) && !_recent.Contains(t.id)) pool.Add(t);
            if (pool.Count == 0)
            {
                _recent.Clear(); // todos usados recientemente: se vuelve a empezar
                foreach (var t in all) if (t != null && Matches(t, mode, device)) pool.Add(t);
            }
            if (pool.Count == 0) return null;

            var pick = pool[_rng.Next(pool.Count)];
            _recent.Add(pick.id);
            while (_recent.Count > _memory) _recent.RemoveAt(0);
            return pick;
        }

        /// <summary>Sustituye las marcas de control por el texto del dispositivo ({CONFIRM}, {PAUSE}, {ATTACK1}).</summary>
        public static string Format(string text, TipDevice device)
        {
            bool pad = device == TipDevice.Gamepad;
            return text
                .Replace("{CONFIRM}", pad ? "A" : "Intro")
                .Replace("{PAUSE}", pad ? "Start" : "Esc")
                .Replace("{ATTACK1}", pad ? "X" : "U");
        }
    }

    /// <summary>Datos de un luchador para la pantalla VS (con respaldo en el retrato del HUD y, si no hay, el provisional).</summary>
    public readonly struct VsFighter
    {
        public readonly string Name, Style, Quote, Id;
        public readonly Color Accent;
        public readonly Sprite Image;   // imagen VS → render VS → foto 3D → null (provisional)
        public readonly int Player;     // 0 = P1, 1 = P2 (importa si ambos eligen el mismo luchador)

        public VsFighter(int player, Runtime.FighterDefinitionAsset def, Color fallbackAccent)
        {
            Player = player;
            if (def == null)
            {
                Name = ""; Style = ""; Quote = ""; Id = "";
                Accent = fallbackAccent; Image = null;
            }
            else
            {
                Name = def.ShownName; Style = def.styleName; Quote = def.quote; Id = def.Id;
                Accent = def.HudAccent;
                // Imagen VS propia → render VS de su Master Rig (2026-11-30) → su foto en 3D de la selección → provisional.
                Image = def.VsSprite != null ? def.VsSprite : LuchadorArte.HasRender(def) ? LuchadorArte.Render(def) : VsSnapshots.For(player, def.Id);
            }
        }

        public bool Provisional => Image == null;
    }
}
