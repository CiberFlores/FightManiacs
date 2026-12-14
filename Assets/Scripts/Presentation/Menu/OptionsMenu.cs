using System;
using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum OptionKind : int { Choice, Slider, Toggle, Info, Action }

    /// <summary>Una fila del panel de opciones: etiqueta, valor mostrado y qué hace cambiarla (-1 / +1).</summary>
    public sealed class OptionRow
    {
        public string Label;
        public OptionKind Kind;
        public Func<string> Value;
        public Action<int> Change;
        /// <summary>Aviso corto bajo la fila (por ejemplo, que el ajuste aún no tiene sistema detrás).</summary>
        public string Hint = "";
        /// <summary>Descripción breve de una línea (pantalla de Opciones de 2026-11-30, bajo el título de la fila).</summary>
        public string Desc = "";
        /// <summary>Icono de la fila (<see cref="PortadaIcons"/>); vacío = el de su categoría.</summary>
        public string Icon = "";
        /// <summary>Acción que pide confirmación antes de aplicarse (en la disposición en columna).</summary>
        public bool Confirm;
        /// <summary>Deslizadores: posición del valor entre su mínimo y su máximo (0..1), para la barra.</summary>
        public Func<float> Fraction;
    }

    /// <summary>
    /// Navegación y contenido del panel de opciones sin vista: pestañas, filas y órdenes (izquierda/derecha cambian, arriba/abajo
    /// mueven, Volver sube un nivel). Todas las filas leen y escriben las preferencias reales, así que lo que se ve es lo que hay.
    /// </summary>
    public sealed class OptionsMenu
    {
        public static readonly string[] TabNames = { "VÍDEO", "AUDIO", "EFECTOS", "CONTROLES", "MANDO PS4", "IDIOMA", "ACCESIBILIDAD" };
        /// <summary>Icono de cada categoría (<see cref="PortadaIcons"/>), en el orden de <see cref="TabNames"/>.</summary>
        public static readonly string[] TabIcons = { "monitor", "speaker", "sparkles", "gamepad", "gamepad", "globe", "access" };

        readonly List<OptionRow>[] _tabs;
        int[] _lastRow;

        /// <summary>Pestaña actual y fila (-1 = barra de pestañas).</summary>
        public int Tab { get; private set; }
        public int Row { get; private set; } = -1;
        public bool Closed { get; private set; }

        /// <summary>
        /// Disposición en columna (pantalla de Opciones de 2026-11-30): las categorías van en vertical (↑ ↓ las cambian, → o Confirmar
        /// entran en sus filas, Volver sale); dentro, ↑ ↓ recorren las filas (con vuelta), ← → cambian el valor, ← en una acción o un
        /// dato vuelve a las categorías y Volver también, con la misma categoría enfocada. Cada categoría recuerda su última fila, y
        /// las acciones con <see cref="OptionRow.Confirm"/> piden confirmación antes de aplicarse. Sin esto, la disposición clásica.
        /// </summary>
        public bool Column { get; set; }
        /// <summary>Diálogo de confirmación abierto (solo en columna) y opción enfocada en él (false = cancelar, la de partida).</summary>
        public bool Confirming { get; private set; }
        public bool ConfirmYes { get; private set; }
        /// <summary>Fila que se aplicará al confirmar.</summary>
        public OptionRow Pending => Confirming && Row >= 0 && Row < CurrentRows.Count ? CurrentRows[Row] : null;

        /// <summary>Nombres de las pestañas de este menú (las de Opciones, o «PERFIL» en el editor de perfil).</summary>
        public string[] Names { get; private set; } = TabNames;
        /// <summary>Es el editor de perfil (una pestaña).</summary>
        public bool IsProfile { get; private set; }

        OptionsMenu(string[] names, List<OptionRow>[] tabs) { Names = names; _tabs = tabs; }

        /// <summary>
        /// Editor de perfil: nombre (se escribe con el teclado; con mando ◂ ▸ elige uno), título, color del avatar, luchador favorito
        /// (su inicial va en el avatar), marco y restablecer. Todo se guarda solo.
        /// </summary>
        public static OptionsMenu Profile(FightManiacs.Runtime.RosterAsset roster)
        {
            var rows = new List<OptionRow>
            {
                new OptionRow
                {
                    Label = "Nombre", Kind = OptionKind.Choice, Value = () => PlayerProfile.Name,
                    Change = d =>
                    {
                        int i = Array.IndexOf(PlayerProfile.NamePresets, PlayerProfile.Name);
                        PlayerProfile.Name = PlayerProfile.NamePresets[(i + d + PlayerProfile.NamePresets.Length) % PlayerProfile.NamePresets.Length];
                    },
                    Hint = "Teclado: Intro y escribe tu nombre (máx. 12), Intro para terminar. Mando: ◂ ▸ elige uno.",
                },
                Choice("Título", () => PlayerProfile.Title, d => PlayerProfile.TitleIndex += d, "Aparece bajo tu nombre en la portada."),
                Choice("Color del avatar", () => PlayerProfile.AvatarColors[PlayerProfile.ColorIndex].name, d => PlayerProfile.ColorIndex += d),
                Choice("Luchador favorito", () => FavoriteName(roster), d => StepFavorite(roster, d), "Su inicial aparece en tu avatar."),
                Choice("Marco", () => PlayerProfile.Frames[PlayerProfile.FrameIndex].name, d => PlayerProfile.FrameIndex += d),
                new OptionRow
                {
                    Label = "Restablecer perfil", Kind = OptionKind.Action, Value = () => "ACEPTAR", Change = d => PlayerProfile.ResetLook(),
                    Hint = "Nombre, título, color, marco y favorito de fábrica. Las monedas, gemas y victorias se conservan.",
                },
            };
            return new OptionsMenu(new[] { "PERFIL" }, new[] { rows }) { IsProfile = true };
        }

        static string FavoriteName(FightManiacs.Runtime.RosterAsset roster)
        {
            if (roster == null || string.IsNullOrEmpty(PlayerProfile.Favorite)) return "Ninguno";
            for (int i = 0; i < roster.Count; i++) if (roster.Get(i).Id == PlayerProfile.Favorite) return roster.Get(i).ShownName;
            return "Ninguno";
        }

        static void StepFavorite(FightManiacs.Runtime.RosterAsset roster, int d)
        {
            if (roster == null || roster.Count == 0) return;
            int cur = -1;
            for (int i = 0; i < roster.Count; i++) if (roster.Get(i).Id == PlayerProfile.Favorite) cur = i;
            int n = roster.Count + 1; // + «Ninguno»
            int next = ((cur + 1 + d) % n + n) % n - 1;
            PlayerProfile.Favorite = next < 0 ? "" : roster.Get(next).Id;
        }

        public OptionsMenu()
        {
            _tabs = new[] { Video(), Audio(), Effects(), Controls(), Gamepad(), Language(), Accessibility() };
            foreach (var t in _tabs)
                t.Add(new OptionRow
                {
                    Label = "Restablecer todas las opciones", Kind = OptionKind.Action, Value = () => "ACEPTAR", Change = d => GameSettings.RestoreDefaults(),
                    Hint = "Vuelve a los valores de fábrica (resolución, calidad, volúmenes, efectos y accesibilidad).",
                    Desc = "Vuelve a los valores predeterminados de fábrica.", Icon = "reset", Confirm = true,
                });
        }

        public IReadOnlyList<OptionRow> Rows(int tab) => _tabs[tab];
        public IReadOnlyList<OptionRow> CurrentRows => _tabs[Tab];

        public void Reopen() { Closed = false; Row = -1; Confirming = false; }

        public void SelectTab(int t) { if (Confirming) return; Remember(); Tab = Mathf.Clamp(t, 0, _tabs.Length - 1); Row = -1; }

        public void SelectRow(int r) { if (Confirming) return; Row = Mathf.Clamp(r, -1, CurrentRows.Count - 1); }

        /// <summary>Última fila visitada de una categoría (columna): al volver a entrar, el foco vuelve a ella.</summary>
        public int RememberedRow(int tab) => _lastRow != null && tab >= 0 && tab < _lastRow.Length ? Mathf.Clamp(_lastRow[tab], 0, Mathf.Max(0, _tabs[tab].Count - 1)) : 0;

        void Remember()
        {
            if (_lastRow == null) _lastRow = new int[_tabs.Length];
            if (Row >= 0) _lastRow[Tab] = Row;
        }

        /// <summary>Abre la confirmación de la fila enfocada (clic en su botón); sin <see cref="OptionRow.Confirm"/>, la aplica.</summary>
        public void Activate(int row)
        {
            if (Closed || Confirming || row < 0 || row >= CurrentRows.Count) return;
            Row = row;
            var r = CurrentRows[row];
            if (r.Kind == OptionKind.Info) return;
            if (Column && r.Confirm) { Confirming = true; ConfirmYes = false; }
            else r.Change?.Invoke(1);
        }

        /// <summary>Enfoca una respuesta del diálogo sin aplicarla (ratón por encima).</summary>
        public void FocusAnswer(bool yes) { if (Confirming) ConfirmYes = yes; }

        /// <summary>Responde al diálogo de confirmación (ratón o pruebas): true aplica la acción, false la cancela.</summary>
        public void Answer(bool yes)
        {
            if (!Confirming) return;
            var r = Pending;
            Confirming = false;
            if (yes) r?.Change?.Invoke(1);
        }

        public void Apply(MenuCommand command)
        {
            if (Closed) return;
            if (Column) { ApplyColumn(command); return; }
            if (Row < 0)
            {
                switch (command)
                {
                    case MenuCommand.Left: Tab = (Tab + _tabs.Length - 1) % _tabs.Length; break;
                    case MenuCommand.Right: Tab = (Tab + 1) % _tabs.Length; break;
                    case MenuCommand.Down:
                    case MenuCommand.Confirm: if (CurrentRows.Count > 0) Row = 0; break;
                    case MenuCommand.Back: Closed = true; break;
                }
                return;
            }

            var row = CurrentRows[Row];
            switch (command)
            {
                case MenuCommand.Up: Row = Row == 0 ? -1 : Row - 1; break;
                case MenuCommand.Down: Row = Mathf.Min(CurrentRows.Count - 1, Row + 1); break;
                case MenuCommand.Left: if (row.Kind != OptionKind.Info && row.Kind != OptionKind.Action) row.Change?.Invoke(-1); break;
                case MenuCommand.Right: if (row.Kind != OptionKind.Info) row.Change?.Invoke(1); break;
                case MenuCommand.Confirm: if (row.Kind != OptionKind.Info) row.Change?.Invoke(1); break;
                case MenuCommand.Back: Row = -1; break;
            }
        }

        void ApplyColumn(MenuCommand command)
        {
            if (Confirming)
            {
                switch (command)
                {
                    case MenuCommand.Left: case MenuCommand.Right: case MenuCommand.Up: case MenuCommand.Down: ConfirmYes = !ConfirmYes; break;
                    case MenuCommand.Confirm: Answer(ConfirmYes); break;
                    case MenuCommand.Back: Answer(false); break;
                }
                return;
            }
            int n = _tabs.Length;
            if (Row < 0)
            {
                switch (command)
                {
                    case MenuCommand.Up: Tab = (Tab + n - 1) % n; break;
                    case MenuCommand.Down: Tab = (Tab + 1) % n; break;
                    case MenuCommand.Right:
                    case MenuCommand.Confirm: if (CurrentRows.Count > 0) Row = RememberedRow(Tab); break;
                    case MenuCommand.Back: Closed = true; break;
                }
                return;
            }
            var row = CurrentRows[Row];
            int count = CurrentRows.Count;
            switch (command)
            {
                case MenuCommand.Up: Row = (Row + count - 1) % count; break;
                case MenuCommand.Down: Row = (Row + 1) % count; break;
                case MenuCommand.Left:
                    if (row.Kind == OptionKind.Info || row.Kind == OptionKind.Action) { Remember(); Row = -1; }
                    else row.Change?.Invoke(-1);
                    break;
                case MenuCommand.Right: if (row.Kind != OptionKind.Info && row.Kind != OptionKind.Action) row.Change?.Invoke(1); break;
                case MenuCommand.Confirm: Activate(Row); break;
                case MenuCommand.Back: Remember(); Row = -1; break;
            }
        }

        // ---------- Filas para la pausa (las mismas preferencias reales que el menú principal) ----------

        public static List<OptionRow> SoundRows() => Audio();

        /// <summary>Opciones de juego: sistema de daño, efectos y accesibilidad.</summary>
        public static List<OptionRow> GameRows()
        {
            var rows = new List<OptionRow> { Controls()[0] };
            rows.AddRange(Effects());
            rows.Add(Toggle("Alto contraste", () => HudPreferences.HighContrast, v => HudPreferences.HighContrast = v));
            return rows;
        }

        /// <summary>Configuración de controles: quién lleva cada dispositivo, intercambio y la referencia de botones y comandos.</summary>
        public static List<OptionRow> ControlRows()
        {
            var rows = new List<OptionRow>();
            var c = Controls();
            rows.Add(c[1]); rows.Add(c[2]); rows.Add(c[3]);
            void Info(string label, string value, string hint = "") => rows.Add(new OptionRow { Label = label, Kind = OptionKind.Info, Value = () => value, Hint = hint });
            Info("Moverse y esquivar", "Palanca · WASD · Flechas", "Hacia el rival avanza, hacia atrás retrocede y se cubre; arriba y abajo esquivan de lado.");
            rows.Add(new OptionRow { Label = "Golpes 1 · 2 · 3 · 4", Kind = OptionKind.Info, Value = PadNames.FaceButtons, Hint = "En teclado, los de «Mapeo de botones». 1 y 2 son puños, 3 y 4 patadas." });
            rows.Add(new OptionRow { Label = "Mandos conectados", Kind = OptionKind.Info, Value = () => PadNames.Summary(PlayerSlots.Shared),
                Hint = "Versus local: con un mando, P1 juega con él y P2 con el teclado (flechas); con dos, cada uno el suyo. SHARE o Tab intercambian." });
            Info("Agarre", "1 + 3", "El rival escapa pulsando 1 o 2 a tiempo.");
            Info("Furia · remate", "2 + 4 · luego 1 + 2", "Con ímpetu (cadenas rotas) 2 + 4 activa la furia; con ella, 1 + 2 lanza tu remate.");
            Info("Esquiva atrás", "← ←", "Algunos luchadores contraatacan justo después.");
            Info("Lista de movimientos", "M", "También desde esta pausa.");
            Info("Pausa", "Esc · OPTIONS (PS4) · Start", "");
            return rows;
        }

        /// <summary>Restablece todas las opciones y deja el panel limpio.</summary>
        public static void RestoreDefaults() => GameSettings.RestoreDefaults();

        // ---------- Contenido ----------

        static int Step(int v, int dir, int count) => ((v + dir) % count + count) % count;

        static OptionRow Choice(string label, Func<string> value, Action<int> change, string hint = "")
            => new OptionRow { Label = label, Kind = OptionKind.Choice, Value = value, Change = change, Hint = hint };

        static OptionRow Toggle(string label, Func<bool> get, Action<bool> set, string hint = "")
            => new OptionRow { Label = label, Kind = OptionKind.Toggle, Value = () => get() ? "SÍ" : "NO", Change = d => set(!get()), Hint = hint };

        static OptionRow Slider(string label, Func<float> get, Action<float> set, float step, Func<float, string> format, string hint = "", float min = 0f, float max = 1f)
            => new OptionRow { Label = label, Kind = OptionKind.Slider, Value = () => format(get()), Change = d => set(get() + d * step), Hint = hint,
                               Fraction = () => Mathf.Clamp01((get() - min) / Mathf.Max(1e-4f, max - min)) };

        static OptionRow Described(OptionRow r, string desc, string icon) { r.Desc = desc; r.Icon = icon; return r; }

        static List<OptionRow> Video() => new List<OptionRow>
        {
            Described(Choice("Resolución", () => GameSettings.ResolutionLabel(GameSettings.ResolutionIndex),
                d => { GameSettings.ResolutionIndex = Step(GameSettings.ResolutionIndex, d, GameSettings.Resolutions.Count); GameSettings.Apply(); },
                Application.isEditor ? "En el Editor la ventana la gobierna la vista Game; se guarda y se aplica en la versión compilada." : ""),
                "Define la resolución de la pantalla del juego.", "monitor"),
            Described(Choice("Modo de pantalla", () => GameSettings.WindowLabel(GameSettings.Window),
                d => { GameSettings.Window = (WindowModeSetting)Step((int)GameSettings.Window, d, 3); GameSettings.Apply(); },
                Application.isEditor ? "En el Editor la ventana la gobierna la vista Game; se guarda y se aplica en la versión compilada." : ""),
                "Determina cómo se muestra el juego en tu pantalla.", "expand"),
            Described(Choice("Calidad gráfica", () => GameSettings.QualityLabel(GameSettings.QualityLevel),
                d => { GameSettings.QualityLevel = Step(GameSettings.QualityLevel, d, QualitySettings.names.Length); GameSettings.Apply(false); }),
                "Ajusta el nivel de detalle gráfico general del juego.", "sliders"),
            Described(Toggle("Sincronización vertical", () => GameSettings.VSync, v => { GameSettings.VSync = v; GameSettings.Apply(false); }),
                "Sincroniza la tasa de fotogramas con la frecuencia de tu monitor.", "sync"),
            Described(Choice("Sombras", () => GameSettings.Shadows == ShadowSetting.Off ? "Apagadas" : GameSettings.Shadows == ShadowSetting.Low ? "Duras" : "Completas",
                d => { GameSettings.Shadows = (ShadowSetting)Step((int)GameSettings.Shadows, d, 3); GameSettings.Apply(false); },
                "Se aplican a las luces de cada escena al cargarla."),
                "Define la calidad y el detalle de las sombras.", "layers"),
        };

        // Descripción breve e icono de cada canal de volumen (pantalla de Opciones de 2026-11-30).
        static readonly string[] VolumeDesc =
        {
            "Volumen de todo el juego.", "Música de los menús y de los combates.", "Golpes, caídas y sonidos del escenario.",
            "Voces de los luchadores y del presentador.", "Sonidos al navegar, confirmar y volver en los menús.",
        };
        static readonly string[] VolumeIcons = { "speaker", "note", "bolt", "mic", "list" };

        static List<OptionRow> Audio()
        {
            var rows = new List<OptionRow>();
            for (int i = 0; i < GameSettings.VolumeNames.Length; i++)
            {
                int bus = i;
                // Voces: el juego aún no tiene ninguna; el ajuste se guarda para cuando las haya (y la fila lo dice).
                string hint = bus == GameSettings.BusVoice ? "El juego todavía no tiene voces: el volumen se guarda para cuando las haya."
                            : bus == 0 ? "" : bus == GameSettings.BusUi ? "Sonidos al navegar, confirmar y volver en los menús." : "Se guarda y se aplica al instante.";
                rows.Add(Described(Slider("Volumen · " + GameSettings.VolumeNames[i], () => GameSettings.Volume(bus),
                    v => { GameSettings.SetVolume(bus, v); GameSettings.Apply(false); }, 0.05f, v => Mathf.RoundToInt(v * 100f) + " %", hint),
                    VolumeDesc[i], VolumeIcons[i]));
            }
            return rows;
        }

        static List<OptionRow> Effects() => new List<OptionRow>
        {
            Described(Choice("Partículas", () => FxPreferences.Quality == FxQuality.High ? "Altas" : FxPreferences.Quality == FxQuality.Medium ? "Medias" : "Bajas",
                d => FxPreferences.Quality = (FxQuality)Step((int)FxPreferences.Quality, d, 3)),
                "Chispas, polvo y fragmentos de los golpes y del escenario.", "sparkles"),
            Described(Choice("Sangre y heridas", () => FxPreferences.BloodLabel(FxPreferences.Blood),
                d => FxPreferences.Blood = (BloodLevel)Step((int)FxPreferences.Blood, d, FxPreferences.BloodLevels),
                "Cuánta sangre se ve en los golpes, el cuerpo, el suelo y la pantalla. Solo presentación: no cambia el daño."),
                "Cuánta sangre se ve en los golpes, el cuerpo y el suelo.", "drop"),
            Described(Choice("Animación de interfaz", () => HudPreferences.Motion == HudMotionLevel.Full ? "Completa" : HudPreferences.Motion == HudMotionLevel.Reduced ? "Reducida" : "Apagada",
                d => HudPreferences.Motion = (HudMotionLevel)Step((int)HudPreferences.Motion, d, 3),
                "Es el mismo ajuste que «Reducir movimiento» en Accesibilidad."),
                "Movimiento de los menús, el marcador y las transiciones.", "motion"),
            // Filas añadidas el 2026-11-24 al final de la pestaña: el orden de siempre no cambia.
            Described(Choice("Sacudida de cámara", () => GameSettings.LevelLabel(GameSettings.ShakeLevel, true),
                d => GameSettings.ShakeLevel = Step(GameSettings.ShakeLevel, d, GameSettings.EffectLevels),
                "Temblor de la cámara en los golpes, bloqueos y el K.O. «Reducir movimiento» también la atenúa."),
                "Temblor de la cámara en los golpes, bloqueos y el K.O.", "shake"),
            Described(Choice("Destellos", () => GameSettings.LevelLabel(GameSettings.FlashLevel, false),
                d => GameSettings.FlashLevel = Step(GameSettings.FlashLevel, d, GameSettings.EffectLevels),
                "Destellos breves a pantalla completa en los golpes fuertes, los contraataques y el golpe final."),
                "Destellos a pantalla completa en los golpes fuertes.", "flash"),
        };

        static List<OptionRow> Controls() => new List<OptionRow>
        {
            Described(Choice("Sistema de daño", () => GameSettings.DamageLabel(GameSettings.DamageSystem),
                d => GameSettings.DamageSystem = GameSettings.DamageSystem == FightManiacs.Sim.DamageMode.Dominance ? FightManiacs.Sim.DamageMode.Classic : FightManiacs.Sim.DamageMode.Dominance,
                "Dominio: una sola barra que se mueve hacia quien lleva ventaja, cadenas que dan ímpetu (2+4 = furia), zonas del cuerpo que se quiebran y resistencia. Se aplica en la siguiente partida."),
                "Dominio (una barra compartida) o Clásico (dos barras).", "shield"),
            Described(Choice("Cámara de combate", () => GameSettings.CameraLabel(GameSettings.Camera),
                d => GameSettings.Camera = (FightCameraMode)Step((int)GameSettings.Camera, d, 3),
                "Automática: detrás de tu luchador en 3/4 contra la CPU y en Entrenamiento; lateral elevada en versus. Las dos giran con los pasos laterales y siguen los lanzamientos. Se aplica al instante."),
                "Encuadre del combate: automático, 3/4 o lateral.", "camera"),
            Described(Choice("Números de daño", () => GameSettings.DamageNumbers ? "Sí" : "No",
                d => GameSettings.DamageNumbers = !GameSettings.DamageNumbers,
                "Muestra sobre el impacto el daño real de cada golpe que conecta (más grande en los golpes fuertes, los contraataques y el golpe final). Solo es presentación: no cambia el combate."),
                "El daño real de cada golpe, sobre el impacto.", "hash"),
            Described(Choice("Vibración del mando", () => GameSettings.Vibration ? "Sí" : "No",
                d => GameSettings.Vibration = !GameSettings.Vibration,
                "Vibración en los golpes fuertes, el golpe final, el K.O. y la pantalla de resultados. Solo en mandos que la admiten (Xbox, DualShock 4 y similares); si el mando no vibra, no pasa nada."),
                "En los golpes fuertes, el K.O. y los resultados.", "vibrate"),
            Described(new OptionRow { Label = "Jugador 1", Kind = OptionKind.Info, Value = () => PlayerSlots.Label(0) }, "Dispositivo que lleva al jugador 1.", "person"),
            Described(new OptionRow { Label = "Jugador 2", Kind = OptionKind.Info, Value = () => PlayerSlots.Label(1) }, "Dispositivo que lleva al jugador 2.", "person"),
            Described(new OptionRow
            {
                Label = "Cambiar mandos P1 ↔ P2", Kind = OptionKind.Action, Value = () => "ACEPTAR", Change = d => PlayerSlots.Shared.Swap(),
                Hint = "Los mandos se asignan solos al conectarlos; en la selección de luchador también sirve Tab o Select.",
            }, "Intercambia los dispositivos de los dos jugadores.", "swap"),
            Described(new OptionRow
            {
                Label = "Menús", Kind = OptionKind.Info, Value = () => "Flechas / WASD · Intro / U · Esc / I",
                Hint = "Mando: cruceta o palanca; Equis (A) confirma, Círculo (B) vuelve. Los botones de golpe se cambian en Pausa › Mapeo de botones.",
            }, "Teclas para moverte por los menús, aceptar y volver.", "list"),
        };

        /// <summary>Pestaña del mando de PS4 (DualShock 4): mandos conectados, botones de combate y de menú, y cómo jugar con uno o dos.</summary>
        static List<OptionRow> Gamepad() => new List<OptionRow>
        {
            Described(new OptionRow { Label = "Mandos conectados", Kind = OptionKind.Info, Value = () => PadNames.Summary(PlayerSlots.Shared),
                Hint = "Conecta el DualShock 4 por USB o Bluetooth: se asigna solo (el primero a P1, el segundo a P2) y aparece un aviso." },
                "Mandos que el juego detecta ahora mismo.", "gamepad"),
            Described(new OptionRow { Label = "Cuadrado · Triángulo", Kind = OptionKind.Info, Value = () => "Golpe 1 · Golpe 2 (puños)",
                Hint = "Cuadrado + Equis = agarre. Triángulo + Círculo = furia (con ímpetu); después Cuadrado + Triángulo, tu remate." },
                "Los dos puños.", "psface"),
            Described(new OptionRow { Label = "Equis · Círculo", Kind = OptionKind.Info, Value = () => "Golpe 3 · Golpe 4 (patadas)",
                Hint = "En los menús, Equis confirma y Círculo vuelve." },
                "Las dos patadas; en los menús, aceptar y volver.", "psface"),
            Described(new OptionRow { Label = "Stick izquierdo · cruceta", Kind = OptionKind.Info, Value = () => "Moverse, cubrirse, esquivar y comandos",
                Hint = "Atrás se cubre (abajo + atrás cubre bajo); arriba o abajo esquivan de lado; ↓↘→ y ↓↙← lanzan especiales." },
                "Movimiento, guardia, esquivas y comandos especiales.", "stick"),
            Described(new OptionRow { Label = "OPTIONS · SHARE · L1 / R1", Kind = OptionKind.Info, Value = () => "Pausa · Intercambiar mandos · Pestañas",
                Hint = "Versus local: con un mando, P1 juega con él y P2 con el teclado (flechas); con dos mandos, cada jugador el suyo." },
                "Pausa, intercambio de mandos y pestañas.", "list"),
        };

        static List<OptionRow> Language() => new List<OptionRow>
        {
            Described(Choice("Idioma", () => GameSettings.Languages[GameSettings.Language], d => GameSettings.Language = Step(GameSettings.Language, d, GameSettings.Languages.Length),
                "Español es el único idioma disponible; no hay otras traducciones todavía."),
                "Idioma de los textos del juego.", "globe"),
        };

        static List<OptionRow> Accessibility() => new List<OptionRow>
        {
            Described(Toggle("Alto contraste", () => HudPreferences.HighContrast, v => HudPreferences.HighContrast = v,
                "Afecta al marcador de combate (zonas del Dominio), a la pantalla de carga y al fondo de la portada clásica."),
                "Colores más marcados en el marcador y en la carga.", "contrast"),
            Described(Slider("Tamaño de texto", () => HudPreferences.TextScale, v => HudPreferences.TextScale = Mathf.Clamp(Mathf.Round(v * 10f) / 10f, 0.8f, 1.6f), 0.1f,
                v => Mathf.RoundToInt(v * 100f) + " %", "Afecta a las pantallas de carga y VS y al anuncio de ronda; el menú usa su propio tamaño fijo.", 0.8f, 1.6f),
                "Textos de la carga, el VS y el anuncio de ronda.", "textsize"),
            Described(Choice("Reducir movimiento", () => HudPreferences.Motion == HudMotionLevel.Full ? "NO" : HudPreferences.Motion == HudMotionLevel.Reduced ? "REDUCIDO" : "SIN ANIMACIÓN",
                d => HudPreferences.Motion = (HudMotionLevel)Step((int)HudPreferences.Motion, d, 3),
                "Es el mismo ajuste que «Animación de interfaz» en Efectos; también suaviza la sacudida de cámara."),
                "Menos animación en los menús y el marcador.", "motion"),
        };
    }
}
