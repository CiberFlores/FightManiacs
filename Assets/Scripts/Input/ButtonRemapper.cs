using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Input
{
    /// <summary>
    /// Cambios del jugador en el mapeo de botones (overrides del Input System), guardados en PlayerPrefs como JSON. Cada proveedor de
    /// entrada los aplica a sus copias del asset de controles al crearse y cada vez que cambian.
    /// </summary>
    public static class BindingOverrides
    {
        public const string PrefsKey = "fm.input.bindings";
        public static bool Persist = true;
        static string _json;
        static bool _loaded;

        public static event Action Changed;

        public static string Json
        {
            get
            {
                if (!_loaded) { _json = Persist ? PlayerPrefs.GetString(PrefsKey, "") : ""; _loaded = true; }
                return _json ?? "";
            }
        }

        public static void Save(string json)
        {
            _json = json ?? "";
            _loaded = true;
            if (Persist) { PlayerPrefs.SetString(PrefsKey, _json); PlayerPrefs.Save(); }
            Changed?.Invoke();
        }

        public static void ApplyTo(InputActionAsset asset)
        {
            if (asset == null) return;
            // Sin mapeo guardado y sin cambios previos no se toca el asset: recalcular sus asignaciones sin motivo altera el estado del
            // Input System (y en las pruebas con dispositivos virtuales deja índices inválidos al restaurarlo).
            if (Json.Length == 0 && !HasOverrides(asset)) return;
            asset.RemoveAllBindingOverrides();
            if (Json.Length > 0)
            {
                try { asset.LoadBindingOverridesFromJson(Json); }
                catch (Exception) { /* datos guardados de otra versión: se ignoran */ }
            }
        }

        static bool HasOverrides(InputActionAsset asset)
        {
            foreach (var map in asset.actionMaps)
                foreach (var b in map.bindings)
                    if (!string.IsNullOrEmpty(b.overridePath)) return true;
            return false;
        }

        public static void ResetForTests() { _json = ""; _loaded = true; }
    }

    /// <summary>
    /// Remapeo de los botones de combate 1–4 por grupo (teclado P1, teclado P2, mando) con escucha interactiva: pulsa la tecla o el
    /// botón nuevo; si ya lo usaba otro golpe del mismo grupo, se intercambian. Trabaja sobre su propia copia del asset.
    /// </summary>
    public sealed class ButtonRemapper : IDisposable
    {
        public static readonly string[] Groups = { "KeyboardP1", "KeyboardP2", "Gamepad" };
        public static readonly string[] GroupNames = { "Teclado P1", "Teclado P2", "Mando" };
        public static readonly string[] ButtonNames = { "Botón 1 · puño adelantado", "Botón 2 · puño trasero", "Botón 3 · patada adelantada", "Botón 4 · patada trasera", "Combo especial · power" };
        /// <summary>Acciones remapeables: los cuatro golpes y «Combo especial».</summary>
        public static readonly string[] ActionNames = { "Button1", "Button2", "Button3", "Button4", LocalInputProvider.SpecialAction };
        public const int Count = 5;
        public const int SpecialIndex = 4;

        readonly InputActionAsset _asset;
        readonly InputAction[] _buttons = new InputAction[Count];
        InputActionRebindingExtensions.RebindingOperation _op;

        public bool Listening => _op != null;
        public int ListeningGroup { get; private set; } = -1;
        public int ListeningButton { get; private set; } = -1;
        /// <summary>Último resultado: "" mientras nada, o un aviso (intercambio, cancelado…).</summary>
        public string LastMessage { get; private set; } = "";

        public ButtonRemapper(InputActionAsset template)
        {
            _asset = UnityEngine.Object.Instantiate(template);
            _asset.hideFlags |= HideFlags.DontUnloadUnusedAsset; // no lo descarga Unity al cambiar de escena
            BindingOverrides.ApplyTo(_asset);
            var map = _asset.FindActionMap(LocalInputProvider.MapName, true);
            for (int i = 0; i < Count; i++) _buttons[i] = map.FindAction(ActionNames[i], true);
        }

        public static int BindingIndex(InputAction action, string group)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite || string.IsNullOrEmpty(b.groups)) continue;
                foreach (var g in b.groups.Split(';')) if (g == group) return i;
            }
            return -1;
        }

        public string Display(int group, int button)
        {
            var a = _buttons[button];
            int i = BindingIndex(a, Groups[group]);
            if (i < 0) return "—";
            // Mando: con el nombre del botón del mando conectado (Cuadrado/Triángulo/Equis/Círculo en PlayStation).
            if (Groups[group] == "Gamepad") return PadNames.Button(a.bindings[i].effectivePath, PadNames.AnyPlayStation());
            string s = a.GetBindingDisplayString(i);
            return string.IsNullOrEmpty(s) ? "—" : s.ToUpperInvariant();
        }

        public string EffectivePath(int group, int button)
        {
            var a = _buttons[button];
            int i = BindingIndex(a, Groups[group]);
            return i < 0 ? "" : a.bindings[i].effectivePath;
        }

        /// <summary>Empieza a escuchar la tecla o el botón nuevo (Esc cancela).</summary>
        public bool Begin(int group, int button)
        {
            if (Listening) return false;
            var a = _buttons[button];
            int index = BindingIndex(a, Groups[group]);
            if (index < 0) return false;
            string oldPath = a.bindings[index].effectivePath;
            ListeningGroup = group;
            ListeningButton = button;
            LastMessage = "";
            a.Disable();
            _op = a.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath(group == 2 ? "<Gamepad>" : "<Keyboard>")
                .WithControlsExcluding("<Mouse>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(op => Done(a, index, oldPath, true))
                .OnCancel(op => Done(a, index, oldPath, false))
                .Start();
            return true;
        }

        void Done(InputAction action, int index, string oldPath, bool completed)
        {
            string newPath = action.bindings[index].effectivePath;
            _op?.Dispose();
            _op = null;
            if (completed)
            {
                // Si otro golpe del mismo grupo ya usaba esa tecla, se queda con la anterior (intercambio).
                for (int k = 0; k < Count; k++)
                {
                    if (k == ListeningButton) continue;
                    var other = _buttons[k];
                    int oi = BindingIndex(other, Groups[ListeningGroup]);
                    if (oi >= 0 && other.bindings[oi].effectivePath == newPath)
                    {
                        other.ApplyBindingOverride(oi, oldPath);
                        LastMessage = k == SpecialIndex ? "Intercambiado con el combo especial" : "Intercambiado con el botón " + (k + 1);
                    }
                }
                BindingOverrides.Save(_asset.SaveBindingOverridesAsJson());
            }
            else LastMessage = "Cancelado";
            ListeningGroup = ListeningButton = -1;
        }

        /// <summary>Aplica un control concreto sin escuchar (para pruebas y para restaurar).</summary>
        public void Assign(int group, int button, string path)
        {
            var a = _buttons[button];
            int i = BindingIndex(a, Groups[group]);
            if (i < 0) return;
            string old = a.bindings[i].effectivePath;
            a.ApplyBindingOverride(i, path);
            for (int k = 0; k < Count; k++)
            {
                if (k == button) continue;
                int oi = BindingIndex(_buttons[k], Groups[group]);
                if (oi >= 0 && _buttons[k].bindings[oi].effectivePath == path) _buttons[k].ApplyBindingOverride(oi, old);
            }
            BindingOverrides.Save(_asset.SaveBindingOverridesAsJson());
        }

        public void Cancel() => _op?.Cancel();

        public void ResetAll()
        {
            Cancel();
            _asset.RemoveAllBindingOverrides();
            BindingOverrides.Save("");
            LastMessage = "Mapeo de fábrica";
        }

        public void Dispose()
        {
            _op?.Cancel();
            _op?.Dispose();
            _op = null;
            if (_asset != null) UnityEngine.Object.Destroy(_asset);
        }
    }
}
