using System;
using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>Clips de un luchador: uno por estado y uno por movimiento (por id de <c>MoveData</c>). Solo datos de presentación.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Fighter Clip Set", fileName = "FighterClips")]
    public sealed class FighterClipSetAsset : ScriptableObject
    {
        [Serializable]
        public struct MoveClip
        {
            [Tooltip("Id del MoveData al que acompaña este clip.")]
            public int moveId;
            public AnimationClip clip;
            [Tooltip("Velocidad de reproducción (0 = 1). Alinea el golpe del clip con el frame activo de este movimiento cuando el clip se hizo para otro.")]
            public float timeScale;
        }

        public AnimationClip idle;
        public AnimationClip walkBack;
        public AnimationClip strafe;
        public AnimationClip block;
        public AnimationClip hitReaction;
        public AnimationClip knockout;

        [Header("Sistema Dominio y animaciones propias (sin clip: reacción genérica o guardia)")]
        public AnimationClip hitHead;
        public AnimationClip hitTorso;
        public AnimationClip hitLegs;
        public AnimationClip guardBreak;
        public AnimationClip furyRoar;
        public AnimationClip crouchGuard;

        [Tooltip("Recuperación tras un derribo (estado Knockdown, 40 ticks): se levanta a la guardia. Sin clip, el KO a medio caer como antes.")]
        public AnimationClip knockdownRecover;

        [Tooltip("Caminar hacia delante en guardia (bucle; 1,2 m/s). Sin clip, el luchador avanza en su guardia como antes.")]
        public AnimationClip walkForward;
        [Tooltip("Segundos de clip por segundo de simulación al caminar adelante (0 = el valor común de ClipPoseSelector). " +
                 "Se calcula con la zancada del clip y la velocidad de ese luchador para que los pies no patinen.")]
        public float walkForwardRate;
        [Tooltip("Igual que walkForwardRate, para caminar hacia atrás (y el paso atrás rápido, en proporción).")]
        public float walkBackRate;
        [Tooltip("Entrada en la selección de luchador al pasar el cursor (SelEntrada_<Arte>). Sin clip, el ritual de entrada acelerado.")]
        public AnimationClip selectIntro;
        [Tooltip("Paso atrás rápido (backdash). Sin clip, el de caminar hacia atrás acelerado, como antes.")]
        public AnimationClip backdash;
        [Tooltip("Carrera (doble toque adelante, 2026-11-22). Sin clip, el paso adelante muy acelerado.")]
        public AnimationClip run;
        [Tooltip("Otras reacciones fuertes a la cabeza (2026-11-22, tomas del usuario): se alternan con hitHead golpe a golpe.")]
        public List<AnimationClip> hitHeadVariants = new List<AnimationClip>();
        [Tooltip("Segundos de clip por segundo de simulación en carrera (0 = ClipPoseSelector.RunSpeed).")]
        public float runRate;
        [Tooltip("Segunda reacción a golpes al cuerpo (se alterna con hitTorso). Sin clip, siempre hitTorso.")]
        public AnimationClip hitTorsoAlt;
        [Tooltip("Levantarse del suelo: lo hace quien cayó KO, durante el anuncio de la ronda siguiente.")]
        public AnimationClip getUp;
        [Tooltip("Paso lateral en guardia hacia su izquierda / su derecha (bucle, 1,44 m/s). Sin clip, el desplazamiento rápido a cámara lenta.")]
        public AnimationClip sidestepLeft, sidestepRight;
        [Tooltip("Reacción ligera de cabeza (se alterna con hitHead). Sin clip, siempre hitHead.")]
        public AnimationClip hitHeadAlt;
        [Tooltip("Celebración en bucle al ganar la ronda y en la pantalla de victoria.")]
        public AnimationClip victory;
        [Tooltip("Exhausto en bucle al perder una ronda sin caer KO (por tiempo).")]
        public AnimationClip defeat;

        [Header("Cinemática de entrada (EntranceDirector; sin clip: caminar atrás invertido, guardia o rugido)")]
        [Tooltip("Velocidad (m/s) a la que avanzan los pies en el clip de llegada (0 = 1,2, la de los paseos propios).")]
        public float entranceWalkSpeed;
        [Tooltip("Caminar hacia delante con la actitud de su arte (bucle).")]
        public AnimationClip entranceWalk;
        [Tooltip("Ritual o demostración de su arte marcial (saludo, kata, Wai Khru, ginga…). Empieza y acaba en su guardia.")]
        public AnimationClip entranceRitual;
        [Tooltip("Pose final de la presentación (se mantiene el último fotograma).")]
        public AnimationClip entrancePose;

        [Tooltip("Clips de ataque. Un movimiento sin clip se ve en la guardia hasta que tenga animación.")]
        public List<MoveClip> moves = new List<MoveClip>();

        /// <summary>
        /// Clips que se reproducen SIN la corrección de pies del clip (las metas de IK que Unity guarda al importar la toma).
        /// Son clips retocados a mano (patadas con la rodilla estirada): sus metas siguen siendo las de la toma original y, si se
        /// aplican, devuelven el pie a su sitio y doblan otra vez la rodilla. Los rellena <c>KickChainBuilder</c>.
        /// </summary>
        public List<AnimationClip> freeFootClips = new List<AnimationClip>();

        /// <summary>
        /// Agarres con toma de víctima (2026-11-22): el RIVAL agarrado por el golpe <c>moveId</c> de este luchador reproduce este clip,
        /// frame a frame con el del agarrador (lo aplica <c>FighterView</c>; la simulación no cambia).
        /// </summary>
        public List<MoveClip> victimMoves = new List<MoveClip>();

        /// <summary>Otras celebraciones (2026-11-22): se alternan con <see cref="victory"/> ronda a ronda.</summary>
        public List<AnimationClip> victoryAlts = new List<AnimationClip>();

        /// <summary>Bucle en el suelo del derrotado por KO cuando acaba la partida (vacío = se queda en el último fotograma del KO).</summary>
        public AnimationClip koFloor;

        /// <summary>Celebración de la ronda <paramref name="round"/>: la principal y las alternas por turnos.</summary>
        public AnimationClip VictoryFor(int round)
        {
            int n = 1 + (victoryAlts != null ? victoryAlts.Count : 0);
            int k = ((round % n) + n) % n;
            var c = k == 0 ? victory : victoryAlts[k - 1];
            return c != null ? c : victory;
        }

        public AnimationClip VictimClipFor(int moveId)
        {
            if (victimMoves != null) foreach (var m in victimMoves) if (m.moveId == moveId) return m.clip;
            return null;
        }

        /// <summary>Clip para una petición; nunca devuelve null si hay idle (los movimientos sin clip caen a la guardia).</summary>
        public AnimationClip Resolve(in ClipRequest request)
        {
            AnimationClip clip = null;
            switch (request.Kind)
            {
                case ClipKind.WalkBack: clip = walkBack; break;
                case ClipKind.Backdash: clip = backdash != null ? backdash : walkBack; break;
                case ClipKind.Strafe: clip = strafe; break;
                case ClipKind.Block: clip = block; break;
                case ClipKind.HitReaction: clip = hitReaction; break;
                case ClipKind.Knockout: clip = knockout; break;
                case ClipKind.HitHead:
                    // MoveId de una reacción = variante (0 = hitHead; n = hitHeadVariants[n-1]), ver ClipPoseSelector.HeadVariant.
                    if (request.MoveId > 0 && hitHeadVariants != null && request.MoveId <= hitHeadVariants.Count) clip = hitHeadVariants[request.MoveId - 1];
                    if (clip == null) clip = hitHead != null ? hitHead : hitReaction;
                    break;
                case ClipKind.HitTorso: clip = hitTorso != null ? hitTorso : hitReaction; break;
                case ClipKind.HitLegs: clip = hitLegs != null ? hitLegs : hitReaction; break;
                case ClipKind.GuardBreak: clip = guardBreak != null ? guardBreak : hitReaction; break;
                case ClipKind.FuryRoar: clip = furyRoar; break;
                case ClipKind.CrouchGuard: clip = crouchGuard; break;
                case ClipKind.KnockdownRecover: clip = knockdownRecover != null ? knockdownRecover : knockout; break;
                case ClipKind.WalkForward: clip = walkForward; break;
                case ClipKind.Run: clip = run != null ? run : walkForward; break;
                case ClipKind.HitTorsoAlt: clip = hitTorsoAlt != null ? hitTorsoAlt : (hitTorso != null ? hitTorso : hitReaction); break;
                case ClipKind.SidestepLeft: clip = sidestepLeft != null ? sidestepLeft : strafe; break;
                case ClipKind.SidestepRight: clip = sidestepRight != null ? sidestepRight : strafe; break;
                case ClipKind.HitHeadAlt: clip = hitHeadAlt != null ? hitHeadAlt : (hitHead != null ? hitHead : hitReaction); break;
                case ClipKind.Move:
                    foreach (var m in moves)
                        if (m.moveId == request.MoveId) { clip = m.clip; break; }
                    break;
            }
            return clip != null ? clip : idle;
        }

        /// <summary>
        /// Ajusta una petición a los clips que tiene este luchador: sin clip de recuperación, el derribo sigue mostrando el KO en el
        /// mismo instante que antes de existir la recuperación (comportamiento anterior intacto).
        /// </summary>
        public ClipRequest Adapt(in ClipRequest request)
        {
            // Sin carrera propia: el paso adelante acelerado (o la guardia si tampoco hay paso).
            if (request.Kind == ClipKind.Run && run == null)
                return Adapt(new ClipRequest(ClipKind.WalkForward, 0, request.Seconds / ClipPoseSelector.RunSpeed * 2.4f * ClipPoseSelector.WalkForwardSpeed, true));
            if (request.Kind == ClipKind.Run && runRate > 0f)
                return new ClipRequest(ClipKind.Run, 0, request.Seconds / ClipPoseSelector.RunSpeed * runRate, true);
            if (request.Kind == ClipKind.KnockdownRecover && knockdownRecover == null)
                return new ClipRequest(ClipKind.Knockout, 0, ClipPoseSelector.AirborneMaxSeconds + request.Seconds, false);
            // Sin clip de caminar adelante, la guardia a su ritmo normal (como antes de existir el paseo).
            if (request.Kind == ClipKind.WalkForward && walkForward == null)
                return new ClipRequest(ClipKind.Idle, 0, request.Seconds / ClipPoseSelector.WalkForwardSpeed, true);
            // Paso de pelea propio (2026-11-17): cada luchador reproduce su ciclo a la tasa que casa su zancada con su velocidad.
            if (request.Kind == ClipKind.WalkForward && walkForwardRate > 0f)
                return new ClipRequest(ClipKind.WalkForward, 0, request.Seconds / ClipPoseSelector.WalkForwardSpeed * walkForwardRate, request.Loop);
            if (request.Kind == ClipKind.WalkBack && walkBack != null && walkBackRate > 0f)
                return new ClipRequest(ClipKind.WalkBack, 0, request.Seconds / ClipPoseSelector.WalkBackSpeed * walkBackRate, request.Loop);
            if (request.Kind == ClipKind.HitTorsoAlt && hitTorsoAlt == null)
                return new ClipRequest(ClipKind.HitTorso, 0, request.Seconds, request.Loop);
            if (request.Kind == ClipKind.HitHeadAlt && hitHeadAlt == null)
                return new ClipRequest(ClipKind.HitHead, 0, request.Seconds, request.Loop);
            // Sin paso lateral propio de ese lado: el desplazamiento rápido de Mixamo a cámara lenta, como antes.
            if ((request.Kind == ClipKind.SidestepLeft && sidestepLeft == null) || (request.Kind == ClipKind.SidestepRight && sidestepRight == null))
                return new ClipRequest(ClipKind.Strafe, 0, request.Seconds / ClipPoseSelector.SidestepClipSpeed * ClipPoseSelector.StrafeSpeed, true);
            return request;
        }

        /// <summary>Velocidad con la que se muestrea el clip de esa petición (1 salvo en movimientos con ajuste). Solo visual y determinista.</summary>
        public float TimeScaleFor(in ClipRequest request)
        {
            if (request.Kind != ClipKind.Move) return 1f;
            foreach (var m in moves)
                if (m.moveId == request.MoveId) return m.timeScale > 0f ? m.timeScale : 1f;
            return 1f;
        }

        /// <summary>True si el movimiento tiene su propio clip (no cae a la guardia).</summary>
        public bool HasClipFor(int moveId)
        {
            foreach (var m in moves)
                if (m.moveId == moveId && m.clip != null) return true;
            return false;
        }
    }
}
