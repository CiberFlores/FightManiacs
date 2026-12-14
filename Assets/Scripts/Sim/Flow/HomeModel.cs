namespace FightManiacs.Sim
{
    /// <summary>Los once modos de la pantalla de inicio, en el orden en que se muestran.</summary>
    public enum HomeMode : int { Arcade, Versus, VersusCpu, Training, Online, Ranked, Ghost, Tournament, Gallery, Options, Quit, FourPlayers }

    /// <summary>Estado real de un modo: operativo, parcial (funciona con limitaciones declaradas) o en desarrollo (no se puede entrar).</summary>
    public enum ModeStatus : int { Operational, Partial, InDevelopment }

    /// <summary>Datos de una entrada del menú principal. Nada aquí es decorativo: el estado dice lo que existe de verdad.</summary>
    public sealed class HomeEntry
    {
        public HomeMode Mode;
        /// <summary>Identificador del icono (<c>MenuIcon_&lt;IconId&gt;</c>).</summary>
        public string IconId;
        public string Title;
        public string Description;
        public ModeStatus Status;
        /// <summary>A dónde lleva: pantalla o escena de destino (texto para el panel de información y para los tests).</summary>
        public string Destination;
        /// <summary>Para Parcial y En desarrollo: qué falta. Vacío si el modo está completo.</summary>
        public string Missing;

        public bool IsEnterable => Status != ModeStatus.InDevelopment;
    }

    /// <summary>
    /// Catálogo estático de modos. La lista de la izquierda tiene los 9 de la portada (en su orden); «Contra CPU» y «Torneo» se
    /// llegan desde las tarjetas de la derecha. Online, Competitivo, Fantasma y Torneo no existen todavía y se declaran como tales.
    /// </summary>
    public static class HomeCatalog
    {
        /// <summary>Modos de la lista de la izquierda.</summary>
        public const int Count = 10;

        /// <summary>Orden de la lista, como en la portada.</summary>
        static readonly HomeMode[] ListOrder =
        {
            HomeMode.Arcade, HomeMode.Versus, HomeMode.FourPlayers, HomeMode.Online, HomeMode.Ranked, HomeMode.Ghost,
            HomeMode.Training, HomeMode.Gallery, HomeMode.Options, HomeMode.Quit,
        };

        static readonly HomeEntry[] Entries =
        {
            new HomeEntry
            {
                Mode = HomeMode.Arcade, IconId = "arcade", Title = "ARCADE", Status = ModeStatus.Partial,
                Description = "Enfréntate a una serie de rivales controlados por la IA, de menos a más dificultad.",
                Destination = "Selección de luchador → escalera de rivales → resultados",
                Missing = "Sin historia, finales, puntuación ni récords guardados.",
            },
            new HomeEntry
            {
                Mode = HomeMode.Versus, IconId = "versus", Title = "VERSUS LOCAL", Status = ModeStatus.Operational,
                Description = "Dos jugadores en el mismo equipo, con mando o teclado.",
                Destination = "Selección de luchadores y escenario → combate",
            },
            new HomeEntry
            {
                Mode = HomeMode.VersusCpu, IconId = "cpu", Title = "CONTRA CPU", Status = ModeStatus.Operational,
                Description = "Un combate contra la IA con cuatro niveles de dificultad.",
                Destination = "Selección de luchador y rival → combate",
            },
            new HomeEntry
            {
                Mode = HomeMode.Training, IconId = "training", Title = "ENTRENAMIENTO", Status = ModeStatus.Operational,
                Description = "Muñeco, datos de fotogramas, grabación y repetición de movimientos.",
                Destination = "Selección de luchador y muñeco → arena de entrenamiento",
            },
            new HomeEntry
            {
                Mode = HomeMode.Online, IconId = "online", Title = "ONLINE", Status = ModeStatus.Operational,
                Description = "Combates 1 contra 1 por internet (Photon Fusion): salas públicas o privadas con código.",
                Destination = "Crear sala, buscar partida o unirse con código → selección → combate",
                Missing = "",
            },
            new HomeEntry
            {
                Mode = HomeMode.Ranked, IconId = "ranked", Title = "COMPETITIVO", Status = ModeStatus.InDevelopment,
                Description = "Partidas clasificatorias con rango.",
                Destination = "(sin destino todavía)",
                Missing = "Requiere el modo online, emparejamiento y un sistema de clasificación. No existen rangos ni jugadores.",
            },
            new HomeEntry
            {
                Mode = HomeMode.Ghost, IconId = "ghost", Title = "FANTASMA", Status = ModeStatus.Operational,
                Description = "Vence a 12 fantasmas (ecos espectrales de los luchadores) y gana apariencias para la Galería.",
                Destination = "Sala del Fantasma → combate contra la IA → recompensa",
                Missing = "",
            },
            new HomeEntry
            {
                Mode = HomeMode.Tournament, IconId = "tournament", Title = "TORNEO", Status = ModeStatus.InDevelopment,
                Description = "Cuadro de eliminatorias entre varios jugadores.",
                Destination = "(sin destino todavía)",
                Missing = "Sin cuadro de eliminatorias ni gestión de participantes.",
            },
            new HomeEntry
            {
                Mode = HomeMode.FourPlayers, IconId = "versus", Title = "4 JUGADORES", Status = ModeStatus.InDevelopment,
                Description = "Hasta cuatro luchadores en la misma pelea: todos contra todos o por parejas, con cuatro mandos.",
                Destination = "(en desarrollo: planificado)",
                Missing = "Falta la simulación con cuatro luchadores, la cámara que encuadre a los cuatro, la barra de Dominio para cuatro y la asignación de cuatro mandos.",
            },
            new HomeEntry
            {
                Mode = HomeMode.Gallery, IconId = "gallery", Title = "GALERÍA", Status = ModeStatus.Operational,
                Description = "Los luchadores del plantel con su estilo y sus datos de combate.",
                Destination = "Visor del plantel (datos reales del roster)",
                Missing = "",
            },
            new HomeEntry
            {
                Mode = HomeMode.Options, IconId = "options", Title = "OPCIONES", Status = ModeStatus.Operational,
                Description = "Vídeo, audio, efectos, controles, idioma y accesibilidad.",
                Destination = "Panel de opciones (se guardan solas)",
            },
            new HomeEntry
            {
                Mode = HomeMode.Quit, IconId = "quit", Title = "SALIR DEL JUEGO", Status = ModeStatus.Operational,
                Description = "Cierra el juego.",
                Destination = "Escritorio",
            },
        };

        /// <summary>Entrada de la lista de la izquierda (0..Count-1).</summary>
        public static HomeEntry Get(int index) => Get(ListOrder[index]);
        public static HomeEntry Get(HomeMode mode) { foreach (var e in Entries) if (e.Mode == mode) return e; return null; }

        /// <summary>Posición del modo en la lista de la izquierda, o -1 si solo está en las tarjetas.</summary>
        public static int IndexOf(HomeMode mode) { for (int i = 0; i < ListOrder.Length; i++) if (ListOrder[i] == mode) return i; return -1; }

        /// <summary>Tarjetas de la derecha (accesos directos, en páginas de 3 como la portada aprobada: escenario grande, evento y
        /// recompensas). Cada una lleva a un modo real; las que están en desarrollo abren su aviso. «4 jugadores» ya está en la lista.</summary>
        public static readonly HomeCard[] Cards =
        {
            new HomeCard("ESCENARIOS", "VERSUS LOCAL", HomeMode.Versus, "versus", "ESCENARIOS"),
            new HomeCard("TORNEO", "FIGHT MANIACS", HomeMode.Tournament, "tournament", "EVENTO ESPECIAL"),
            new HomeCard("MODO FANTASMA", "GANA RECOMPENSAS", HomeMode.Ghost, "ghost", "RECOMPENSAS"),
            new HomeCard("CONTRA CPU", "4 NIVELES DE IA", HomeMode.VersusCpu, "cpu", "DESAFÍO"),
            new HomeCard("ENTRENAMIENTO", "AVANZADO", HomeMode.Training, "training", "PRÁCTICA"),
            new HomeCard("TEMPORADA 1", "MODO COMPETITIVO", HomeMode.Ranked, "ranked", "PRÓXIMAMENTE"),
        };

        public const int CardsPerPage = 3;
        public static int CardPages => (Cards.Length + CardsPerPage - 1) / CardsPerPage;

        public static string StatusLabel(ModeStatus s)
        {
            switch (s)
            {
                case ModeStatus.Operational: return "OPERATIVO";
                case ModeStatus.Partial: return "PARCIAL";
                default: return "EN DESARROLLO";
            }
        }
    }

    /// <summary>Tarjeta de la columna derecha de la portada: acceso directo a un modo (no inventa modos nuevos).</summary>
    public sealed class HomeCard
    {
        public readonly string Title, Subtitle, IconId, Tag;
        public readonly HomeMode Mode;
        public HomeCard(string title, string subtitle, HomeMode mode, string iconId, string tag = "")
        {
            Title = title; Subtitle = subtitle; Mode = mode; IconId = iconId; Tag = tag;
        }
        public HomeEntry Entry => HomeCatalog.Get(Mode);
    }

    public enum HomeOutcome : int { None, Moved, Open, Notice, NoticeClosed }

    /// <summary>
    /// Navegación de la pantalla de inicio sin Unity: foco, activación y aviso de «en desarrollo». Un modo en desarrollo nunca
    /// devuelve <see cref="HomeOutcome.Open"/>: abre un aviso que explica qué falta y que se cierra con Confirmar o Volver.
    /// La activación es de un solo disparo por orden, así que una orden duplicada en el mismo fotograma no entra dos veces.
    /// </summary>
    public sealed class HomeModel
    {
        public int Index { get; private set; }
        /// <summary>Tarjeta enfocada en la columna derecha (−1 = el foco está en la lista). → y RB pasan a las tarjetas, ← y LB vuelven.</summary>
        public int Card { get; private set; } = -1;
        public bool InCards => Card >= 0;
        /// <summary>Página del carrusel de tarjetas que se ve (la de la tarjeta enfocada).</summary>
        public int CardPage { get; private set; }
        public bool NoticeOpen { get; private set; }
        public HomeEntry Entry => InCards ? HomeCatalog.Cards[Card].Entry : HomeCatalog.Get(Index);
        public HomeMode Opened { get; private set; } = HomeMode.Quit;
        public bool HasOpened { get; private set; }

        public HomeModel(int startIndex = 0) { Index = Wrap(startIndex); }

        static int Wrap(int v) => ((v % HomeCatalog.Count) + HomeCatalog.Count) % HomeCatalog.Count;

        /// <summary>Foco directo (ratón sobre un botón). No cambia nada con el aviso abierto.</summary>
        public bool Focus(int index)
        {
            if (NoticeOpen || HasOpened || index < 0 || index >= HomeCatalog.Count || (index == Index && !InCards)) return false;
            Index = index;
            Card = -1;
            return true;
        }

        /// <summary>Activa la entrada indicada (clic): enfoca y confirma.</summary>
        public HomeOutcome Activate(int index)
        {
            if (NoticeOpen || HasOpened || index < 0 || index >= HomeCatalog.Count) return HomeOutcome.None;
            Index = index;
            Card = -1;
            return Apply(MenuCommand.Confirm);
        }

        /// <summary>Foco directo en una tarjeta (ratón).</summary>
        public bool FocusCard(int card)
        {
            if (NoticeOpen || HasOpened || card < 0 || card >= HomeCatalog.Cards.Length || card == Card) return false;
            Card = card;
            CardPage = card / HomeCatalog.CardsPerPage;
            return true;
        }

        /// <summary>Activa una tarjeta (clic): enfoca y confirma.</summary>
        public HomeOutcome ActivateCard(int card)
        {
            if (NoticeOpen || HasOpened || card < 0 || card >= HomeCatalog.Cards.Length) return HomeOutcome.None;
            Card = card;
            CardPage = card / HomeCatalog.CardsPerPage;
            return Apply(MenuCommand.Confirm);
        }

        /// <summary>Pasa la página del carrusel de tarjetas (sin mover el foco de la lista).</summary>
        public void NextCardPage() { CardPage = (CardPage + 1) % HomeCatalog.CardPages; if (InCards) Card = CardPage * HomeCatalog.CardsPerPage; }

        public HomeOutcome Apply(MenuCommand command)
        {
            if (HasOpened) return HomeOutcome.None;
            if (NoticeOpen)
            {
                if (command == MenuCommand.Confirm || command == MenuCommand.Back) { NoticeOpen = false; return HomeOutcome.NoticeClosed; }
                return HomeOutcome.None;
            }
            switch (command)
            {
                case MenuCommand.Up when InCards: MoveCard(-1); return HomeOutcome.Moved;
                case MenuCommand.Down when InCards: MoveCard(1); return HomeOutcome.Moved;
                case MenuCommand.Up: Index = Wrap(Index - 1); return HomeOutcome.Moved;
                case MenuCommand.Down: Index = Wrap(Index + 1); return HomeOutcome.Moved;
                case MenuCommand.Right when !InCards: Card = CardPage * HomeCatalog.CardsPerPage; return HomeOutcome.Moved;
                case MenuCommand.Left when InCards: Card = -1; return HomeOutcome.Moved;
                case MenuCommand.Confirm:
                    if (!Entry.IsEnterable) { NoticeOpen = true; return HomeOutcome.Notice; }
                    HasOpened = true;
                    Opened = Entry.Mode;
                    return HomeOutcome.Open;
            }
            return HomeOutcome.None;
        }

        /// <summary>La pantalla de inicio vuelve a estar activa tras haber abierto un modo (por ejemplo al salir de Opciones).</summary>
        public void Reset() { HasOpened = false; NoticeOpen = false; }

        void MoveCard(int d)
        {
            int n = HomeCatalog.Cards.Length;
            Card = ((Card + d) % n + n) % n;
            CardPage = Card / HomeCatalog.CardsPerPage;
        }
    }
}
