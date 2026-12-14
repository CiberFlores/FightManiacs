using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Fases de una carga de escena (la pantalla las muestra tal cual; no hay progreso inventado).</summary>
    public enum LoadPhase : int
    {
        Idle = 0,
        LoadingScene,        // LoadSceneAsync con allowSceneActivation = false: progreso real 0–0,9
        ActivatingScene,     // activación: no se conoce su porcentaje (indeterminado)
        PreparingMatch,      // MatchController inicializando luchadores, vistas y entradas (indeterminado)
        WaitingForPlayers,   // compuerta de sesión (en local se autoriza sola; LAN/online esperarán aquí)
        Ready,               // todo preparado de verdad
        Revealing,           // la presentación se retira
        Done,
        Failed,
    }

    public enum LoadStyle : int { Quick = 0, Match = 1 }

    /// <summary>
    /// Progreso honesto de la carga, por etapas con peso. <c>AsyncOperation.progress</c> llega como máximo a 0,9 mientras
    /// la activación está retenida: eso equivale a «escena cargada», no a «todo listo», así que solo completa la etapa de escena
    /// (60 %). Activación, preparación de la pelea y compuerta suman el resto y solo al final el valor llega a 1.
    /// </summary>
    public sealed class LoadProgress
    {
        public const float SceneWeight = 0.60f, ActivationWeight = 0.10f, PrepareWeight = 0.25f, ReadyWeight = 0.05f;
        public const float AsyncCeiling = 0.9f;

        float _scene;
        bool _activated, _prepared, _complete;
        float _value;

        public float Value => _value;
        public bool Complete => _complete;
        public LoadPhase Phase { get; private set; }

        /// <summary>True mientras se trabaja en una etapa de la que no se conoce el porcentaje.</summary>
        public bool Indeterminate => Phase == LoadPhase.ActivatingScene || Phase == LoadPhase.PreparingMatch || Phase == LoadPhase.WaitingForPlayers;

        public string Status
        {
            get
            {
                switch (Phase)
                {
                    case LoadPhase.LoadingScene: return "Cargando escenario";
                    case LoadPhase.ActivatingScene: return "Activando escenario";
                    case LoadPhase.PreparingMatch: return "Preparando luchadores";
                    case LoadPhase.WaitingForPlayers: return "Esperando a los jugadores";
                    case LoadPhase.Ready:
                    case LoadPhase.Revealing:
                    case LoadPhase.Done: return "Listo";
                    case LoadPhase.Failed: return "Error de carga";
                    default: return "Iniciando";
                }
            }
        }

        public void Begin()
        {
            _scene = 0f; _activated = _prepared = _complete = false; _value = 0f;
            Phase = LoadPhase.LoadingScene;
        }

        /// <summary>Progreso de <c>AsyncOperation.progress</c> (0–0,9 con la activación retenida).</summary>
        public void SetSceneProgress(float asyncProgress)
        {
            _scene = Mathf.Max(_scene, Mathf.Clamp01(asyncProgress / AsyncCeiling));
            Recompute();
        }

        public void SceneLoaded() { _scene = 1f; Phase = LoadPhase.ActivatingScene; Recompute(); }
        public void SceneActivated() { _activated = true; Phase = LoadPhase.PreparingMatch; Recompute(); }
        public void MatchPrepared() { _prepared = true; Phase = LoadPhase.WaitingForPlayers; Recompute(); }
        public void SetPhase(LoadPhase phase) { Phase = phase; }

        public void Finish()
        {
            _scene = 1f; _activated = _prepared = _complete = true;
            Phase = LoadPhase.Ready;
            Recompute();
        }

        public void Fail() { Phase = LoadPhase.Failed; }

        void Recompute()
        {
            float v = _scene * SceneWeight + (_activated ? ActivationWeight : 0f) + (_prepared ? PrepareWeight : 0f) + (_complete ? ReadyWeight : 0f);
            _value = Mathf.Max(_value, Mathf.Clamp01(v)); // nunca retrocede
            if (!_complete) _value = Mathf.Min(_value, 0.999f); // 100 % solo cuando todo está listo
        }

        /// <summary>Valor mostrado: se acerca suavemente al real pero nunca lo supera.</summary>
        public static float Smooth(float shown, float real, float dt, float speed = 1.4f)
            => Mathf.Min(real, shown + Mathf.Max(0.05f, (real - shown) * 4f) * speed * dt);
    }

    /// <summary>Estado de la compuerta de inicio: separa carga local, preparación de jugadores, sincronización y autorización.</summary>
    public enum MatchGateStage : int { LocalAssets = 0, PlayersReady = 1, SessionSync = 2, StartAuthorized = 3 }

    /// <summary>
    /// Punto de extensión para LAN y online (aún no implementados): la carga local termina en <see cref="MatchGateStage.LocalAssets"/> y la
    /// pelea solo empieza cuando la sesión devuelve <see cref="StartAuthorized"/>. La versión local autoriza en cuanto está lista.
    /// </summary>
    public interface IMatchStartGate
    {
        MatchGateStage Stage { get; }
        bool StartAuthorized { get; }
        string WaitingText { get; }
        void LocalReady();
    }

    /// <summary>
    /// Compuerta que puede fallar (Versus Online, 2026-12-09): el rival se fue, se canceló el combate o no terminó de cargar.
    /// <see cref="SceneLoader"/> deja de esperar y falla la carga con <see cref="FailReason"/>.
    /// </summary>
    public interface IMatchStartGateFailure
    {
        bool Failed { get; }
        string FailReason { get; }
    }

    public sealed class LocalMatchStartGate : IMatchStartGate
    {
        public MatchGateStage Stage { get; private set; } = MatchGateStage.LocalAssets;
        public bool StartAuthorized => Stage == MatchGateStage.StartAuthorized;
        public string WaitingText => StartAuthorized ? "" : "Esperando a los jugadores";

        /// <summary>Local: no hay nadie más que esperar, así que se autoriza al terminar la carga.</summary>
        public void LocalReady() => Stage = MatchGateStage.StartAuthorized;
    }

    /// <summary>Línea de tiempo de la presentación VS (pura): qué valor tiene cada elemento en el instante t.</summary>
    public static class VsSequence
    {
        public struct Frame
        {
            public float Background, Light, Panel1, Panel2, Vs, Sparks, Names, Stage, Bar;
            public bool Complete;
        }

        /// <summary>Duración mínima de la presentación (la carga real puede alargarla, nunca acortar la espera de la carga).</summary>
        public static float Duration(HudMotionLevel level)
            => level == HudMotionLevel.Full ? 2.5f : level == HudMotionLevel.Reduced ? 0.8f : 0f;

        static float Ramp(float t, float a, float b) { float v = Mathf.Clamp01((t - a) / (b - a)); return 1f - (1f - v) * (1f - v) * (1f - v); }

        public static Frame Evaluate(float t, HudMotionLevel level)
        {
            if (level == HudMotionLevel.Off) return new Frame { Background = 1, Light = 1, Panel1 = 1, Panel2 = 1, Vs = 1, Sparks = 0, Names = 1, Stage = 1, Bar = 1, Complete = true };
            if (level == HudMotionLevel.Reduced)
            {
                float f = Ramp(t, 0f, 0.5f);
                return new Frame { Background = f, Light = f, Panel1 = f, Panel2 = f, Vs = f, Sparks = 0, Names = f, Stage = f, Bar = f, Complete = t >= 0.8f };
            }
            return new Frame
            {
                Background = Ramp(t, 0f, 0.35f),
                Light = Ramp(t, 0.2f, 0.6f),
                Panel1 = Ramp(t, 0.4f, 1.0f),
                Panel2 = Ramp(t, 0.55f, 1.15f),
                Vs = Ramp(t, 1.15f, 1.55f),
                Sparks = Ramp(t, 1.2f, 1.8f),
                Names = Ramp(t, 1.4f, 1.9f),
                Stage = Ramp(t, 1.8f, 2.3f),
                Bar = Ramp(t, 0.3f, 0.7f),
                Complete = t >= 2.5f,
            };
        }

        /// <summary>Escala del VS: golpe de escala al aparecer y reposo en 1.</summary>
        public static float VsScale(float vs, HudMotionLevel level) => level == HudMotionLevel.Full ? 1f + 0.55f * (1f - vs) : 1f;
    }

    /// <summary>
    /// Compuerta del combate: mientras está bloqueada la simulación no avanza y nadie puede atacar (la presentación VS, el anuncio de
    /// ronda y la cuenta atrás). La libera <see cref="MatchIntro"/> en el instante correcto.
    /// </summary>
    public static class MatchGate
    {
        public static bool Locked { get; private set; }
        /// <summary>La última liberación vino de una secuencia de inicio con anuncio propio (el HUD no repite «RONDA / ¡LUCHA!»).</summary>
        public static bool IntroAnnounced { get; set; }
        public static int Unlocks { get; private set; }

        public static void Lock() { Locked = true; IntroAnnounced = true; }
        public static void Unlock() { if (!Locked) return; Locked = false; Unlocks++; }
        public static void Reset() { Locked = false; IntroAnnounced = false; Unlocks = 0; }
    }
}
