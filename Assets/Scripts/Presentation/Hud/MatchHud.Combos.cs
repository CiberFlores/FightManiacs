using FightManiacs.Sim;
using TMPro;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Anuncio de combos con nombre (Martillo, Hígado, Ráfaga…): al completarlo aparece el nombre bajo el temporizador, del
    /// color del jugador, con los golpes y el daño total del combo. Funciona con los dos sistemas de daño.
    /// </summary>
    public sealed partial class MatchHud
    {
        public const float ComboAnnounceSeconds = 1.8f;

        readonly ComboTracker[] _combo = { new ComboTracker(), new ComboTracker() };
        RectTransform _comboRoot;
        TextMeshProUGUI _comboName, _comboDetail;
        float _comboTime = 99f;
        bool _comboSubscribed;

        // ---------- Lectura para pruebas ----------
        public string ComboAnnouncement => _comboTime < ComboAnnounceSeconds && _comboName != null ? _comboName.text : "";
        public string ComboAnnouncementDetail => _comboTime < ComboAnnounceSeconds && _comboDetail != null ? _comboDetail.text : "";
        public int ComboAnnouncementPlayer { get; private set; } = -1;

        void BuildCombos()
        {
            // Bajo el reloj y la calavera, en el centro de la franja superior.
            _comboRoot = Node(_top, Full, "ComboAnnounce", Around(new Vector2(RefWidth * 0.5f, 300f), 900f, 120f));
            _comboName = Txt("Name", _comboRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(900f, 76f), 68, Color.white, TextAnchor.MiddleCenter, true, FontStyle.BoldAndItalic);
            _comboDetail = Txt("Detail", _comboRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f),
                new Vector2(700f, 32f), 26, new Color(1f, 0.92f, 0.75f), TextAnchor.MiddleCenter, true, FontStyle.Bold);
            _comboRoot.gameObject.SetActive(false);
        }

        void SubscribeCombos()
        {
            if (_comboSubscribed || driver == null) return;
            driver.HitOccurred += OnComboHit;
            driver.RoundEventOccurred += OnComboRound;
            _comboSubscribed = true;
        }

        void UnsubscribeCombos()
        {
            if (_comboSubscribed && driver != null)
            {
                driver.HitOccurred -= OnComboHit;
                driver.RoundEventOccurred -= OnComboRound;
            }
            _comboSubscribed = false;
        }

        void OnComboRound(RoundEvent e) { _combo[0].Reset(); _combo[1].Reset(); }

        void OnComboHit(HitEvent e)
        {
            int p = e.Attacker & 1;
            string name = _combo[p].OnHit(e);
            if (name == null) return;
            ComboAnnouncementPlayer = p;
            _comboName.text = "¡" + name + "!";
            _comboDetail.text = ComboTracker.Detail(_combo[p].Hits, _combo[p].TotalDamage);
            var c = p == 0 ? P1Color : P2Color;
            _comboName.color = Color.Lerp(c, Color.white, 0.25f);
            _comboTime = 0f;
        }

        void UpdateCombos(float dt, HudMotionLevel level)
        {
            if (_comboRoot == null) return;
            _comboTime += dt;
            bool show = _comboTime < ComboAnnounceSeconds;
            if (_comboRoot.gameObject.activeSelf != show) _comboRoot.gameObject.SetActive(show);
            if (!show) return;
            float t = _comboTime;
            float scale = level == HudMotionLevel.Off ? 1f : t < 0.14f ? Mathf.Lerp(1.6f, 1f, t / 0.14f) : 1f;
            _comboRoot.localScale = Vector3.one * scale;
            float a = t < ComboAnnounceSeconds - 0.45f ? 1f : Mathf.Clamp01((ComboAnnounceSeconds - t) / 0.45f);
            var nc = _comboName.color; nc.a = a; _comboName.color = nc;
            var dc = _comboDetail.color; dc.a = a; _comboDetail.color = dc;
        }
    }
}
