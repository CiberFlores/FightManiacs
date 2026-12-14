using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pantallas rehechas que se abren desde la portada (2026-11-30): <see cref="GaleriaView"/> y <see cref="FantasmaView"/>. Si existen
    /// (las crea <see cref="MainMenuController"/> con la portada abanico) sustituyen a las capas clásicas de Galería y Fantasma, que
    /// siguen en el código como recuperación. La Galería abierta desde el Fantasma vuelve al Fantasma al salir.
    /// </summary>
    public sealed partial class HomeView
    {
        GaleriaView _galeria;
        FantasmaView _fantasma;
        bool _galleryFromGhost;

        public GaleriaView Galeria
        {
            get => _galeria;
            set
            {
                if (_galeria != null) _galeria.BarRequested -= OnGaleriaBar;
                _galeria = value;
                if (_galeria != null) _galeria.BarRequested += OnGaleriaBar;
            }
        }

        public FantasmaView Fantasma { get => _fantasma; set => _fantasma = value; }

        public bool GaleriaActive => _galeria != null && _galeria.Built && _galleryOpen;
        public bool FantasmaActive => _fantasma != null && _fantasma.Built && _ghostOpen;
        public bool GalleryFromGhost => _galleryFromGhost;
        public FightManiacs.Runtime.RosterAsset Roster => _roster;

        // ---------- Galería ----------

        void OpenGaleria()
        {
            Home.Reset();
            _galleryFromGhost = _ghostOpen;
            int fighter = _galleryFromGhost && _fantasma != null ? _fantasma.SelectedFighter : -1;
            _ghostOpen = false;
            _galleryOpen = true;
            _dressing = false;
            _galeria.Open(fighter, _galleryFromGhost);
        }

        void CloseGaleria()
        {
            _galleryOpen = false;
            _dressing = false;
            _galeria.Close();
            if (_galleryFromGhost) { _galleryFromGhost = false; OpenGhost(); }
        }

        void HandleGaleria(MenuCommand command)
        {
            _galeria.Handle(command);
            ProcessGaleria();
        }

        /// <summary>Cierra la Galería si lo pidió (Volver con el mando o con el ratón).</summary>
        public void ProcessGaleria()
        {
            if (GaleriaActive && _galeria.CloseRequested) CloseGallery();
        }

        void OnGaleriaBar(string id)
        {
            switch (id)
            {
                case "profile": _galleryFromGhost = false; CloseGallery(); OpenProfile(); break;
                case "options": _galleryFromGhost = false; CloseGallery(); ActivateMode(HomeMode.Options, false); break;
            }
        }

        // ---------- Fantasma ----------

        void OpenFantasma()
        {
            Home.Reset();
            _ghostOpen = true;
            _ghostT = 0f;
            _fantasma.Open();
        }

        void HandleFantasma(MenuCommand command)
        {
            _fantasma.Handle(command);
            ProcessFantasma();
        }

        /// <summary>Atiende lo que pidió la sala del Fantasma (luchar, otro modo del menú lateral o volver). También desde su ratón.</summary>
        public void ProcessFantasma()
        {
            if (_fantasma == null || !_ghostOpen) return;
            var req = _fantasma.TakeRequest();
            switch (req.Kind)
            {
                case FantasmaView.RequestKind.Fight:
                {
                    int gi = req.Ghost;
                    int fighter = GhostProgress.OpponentOf(_roster, gi);
                    GhostRun.Current = new GhostRun { Index = gi, Opponent = fighter, Level = GhostProgress.LevelOf(gi) };
                    _ghostOpen = false;
                    _fantasma.Close();
                    GhostStart?.Invoke(fighter); // combate espejo: el jugador lucha con el luchador del fantasma
                    break;
                }
                case FantasmaView.RequestKind.Mode:
                    if (req.Mode == HomeMode.Ghost) break;
                    if (req.Mode == HomeMode.Gallery) { OpenGallery(); break; } // vuelve al Fantasma al salir
                    _ghostOpen = false;
                    _fantasma.Close();
                    ActivateMode(req.Mode, false);
                    break;
                case FantasmaView.RequestKind.Back:
                    _fantasma.Close();
                    CloseGhost();
                    break;
            }
        }
    }
}
