using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>KO con Feel y Damage Numbers Pro (2026-11-24): la lógica pura de presentación, sin escena.</summary>
    public class KoFinaleTests
    {
        [SetUp] public void SetUp() { GameSettings.Persist = false; GameSettings.ResetForTests(); }
        [TearDown] public void TearDown() { GameSettings.ResetForTests(); GameSettings.Persist = true; }

        static HitEvent Hit(int damage, bool ko = false, bool counter = false, bool launched = false, HitResult r = HitResult.Hit)
            => new HitEvent { Tick = 100, Attacker = 0, Defender = 1, Result = r, Damage = damage, Ko = ko, CounterHit = counter, Launched = launched, PointX = 400, PointY = 1500 };

        // ---------- Feel: qué secuencia por golpe ----------

        [Test]
        public void EachConfirmedHit_GetsItsFeelPreset_AndThrowsGetNone()
        {
            Assert.AreEqual(FightFeelPreset.HitLight, FightFeelLogic.ForHit(Hit(30)));
            Assert.AreEqual(FightFeelPreset.HitHeavy, FightFeelLogic.ForHit(Hit(90)));
            Assert.AreEqual(FightFeelPreset.HitHeavy, FightFeelLogic.ForHit(Hit(30, launched: true)), "lanzar es golpe fuerte");
            Assert.AreEqual(FightFeelPreset.HitCritical, FightFeelLogic.ForHit(Hit(30, counter: true)), "contraataque = crítico real");
            Assert.AreEqual(FightFeelPreset.FinalHit, FightFeelLogic.ForHit(Hit(12, ko: true)), "el golpe que tumba es el definitivo");
            Assert.AreEqual(FightFeelPreset.Block, FightFeelLogic.ForHit(Hit(0, r: HitResult.Blocked)));
            Assert.AreEqual(FightFeelPreset.Parry, FightFeelLogic.ForHit(Hit(0, r: HitResult.Parried)), "el parry tiene su propia secuencia (Módulo 1)");
            Assert.IsNull(FightFeelLogic.ForHit(Hit(0, r: HitResult.Thrown)));
            Assert.IsNull(FightFeelLogic.ForHit(Hit(0, r: HitResult.Escaped)));
            Assert.LessOrEqual(FightFeelLogic.Intensity(Hit(999)), 1.3f, "la intensidad está acotada (no tapa al luchador)");
            Assert.AreEqual(15, FightFeelLogic.Count);
            Assert.AreEqual("FMF_KO_LogoReveal", FightFeelLogic.PrefabName(FightFeelPreset.KoLogoReveal));
        }

        // ---------- Números de daño ----------

        [Test]
        public void DamageNumbers_OnlyForRealDamage_WithTheRightKind()
        {
            Assert.IsTrue(DamageNumberLogic.ShouldShow(Hit(25)));
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0)), "golpe sin daño");
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0, r: HitResult.Blocked)), "bloqueado");
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(40, r: HitResult.Thrown)), "agarre sin daño aún");
            Assert.AreEqual(DamageNumberKind.Light, DamageNumberLogic.Kind(Hit(25)));
            Assert.AreEqual(DamageNumberKind.Heavy, DamageNumberLogic.Kind(Hit(80)));
            Assert.AreEqual(DamageNumberKind.Critical, DamageNumberLogic.Kind(Hit(25, counter: true)));
            Assert.AreEqual(DamageNumberKind.Final, DamageNumberLogic.Kind(Hit(25, ko: true, counter: true)), "el final manda");
        }

        [Test]
        public void DamageNumberPrefabs_ShowTheFigureOnce_AndTheFinalOneStaysInFrame()
        {
            foreach (DamageNumberKind kind in System.Enum.GetValues(typeof(DamageNumberKind)))
            {
                var go = Resources.Load<GameObject>("DamageNumbers/" + DamageNumberLogic.PrefabName(kind));
                Assert.IsNotNull(go, kind + ": el prefab existe");
                var dn = go.GetComponent<DamageNumbersPro.DamageNumber>();
                Assert.IsFalse(dn.enableOffsetFadeIn || dn.enableOffsetFadeOut, kind + ": sin copias desplazadas al aparecer o irse (un 4 se leía «44»)");
                Assert.IsFalse(dn.enableCombination, kind + ": cada impacto es su número, sin sumar");
                Assert.IsFalse(dn.enableLeftText, kind + ": la cifra sola, sin prefijos");
            }
            var final = Resources.Load<GameObject>("DamageNumbers/" + DamageNumberLogic.PrefabName(DamageNumberKind.Final)).GetComponent<DamageNumbersPro.DamageNumber>();
            Assert.LessOrEqual(final.lerpSettings.maxY, 0.25f, "el número final se queda junto al impacto (la cámara del K.O. va muy cerca)");
        }

        [Test]
        public void DamageNumberKey_IsUniquePerImpact_AndStableAcrossResimulation()
        {
            var a = Hit(30); var b = Hit(30); b.Attacker = 1; b.Defender = 0; var c = Hit(30); c.Tick = 101;
            Assert.AreEqual(DamageNumberLogic.Key(a), DamageNumberLogic.Key(Hit(30)), "el mismo golpe re-simulado tiene la misma clave");
            Assert.AreNotEqual(DamageNumberLogic.Key(a), DamageNumberLogic.Key(b));
            Assert.AreNotEqual(DamageNumberLogic.Key(a), DamageNumberLogic.Key(c));
            var p = DamageNumberLogic.Position(Hit(30), DamageNumberKind.Light);
            Assert.AreEqual(0.4f, p.x, 1e-4f); Assert.Greater(p.y, 1.5f, "encima del contacto");
            Assert.Less(DamageNumberLogic.Position(Hit(30, ko: true), DamageNumberKind.Final).y, 1.5f, "el final, a la altura del pecho (cámara del KO)");
        }

        [Test]
        public void NewOptions_DefaultOn_AndCanBeTurnedOff()
        {
            Assert.IsTrue(GameSettings.DamageNumbers);
            Assert.IsTrue(GameSettings.Vibration);
            GameSettings.DamageNumbers = false;
            GameSettings.Vibration = false;
            Assert.IsFalse(GameSettings.DamageNumbers);
            Assert.IsFalse(GameSettings.Vibration);
        }

        [Test]
        public void Rumble_RespectsTheVibrationOption_AndIgnoresBadPlayers()
        {
            var rumble = new RumbleController(_ => null);
            rumble.Pulse(0, new RumbleSettings(0.5f, 0.5f, 0.1f));
            Assert.AreEqual(1, rumble.Pulses);
            rumble.Pulse(5, new RumbleSettings(0.5f, 0.5f, 0.1f));
            Assert.AreEqual(1, rumble.Pulses, "jugador inexistente: nada");
            GameSettings.Vibration = false;
            rumble.Pulse(1, new RumbleSettings(0.5f, 0.5f, 0.1f));
            Assert.AreEqual(1, rumble.Pulses, "vibración desactivada en Opciones");
            rumble.Update(0.02f); // sin mando: no falla
        }

        // ---------- Secuencia final ----------

        static SimState Over(int winner, int hp1, int hp2, MatchPhase phase = MatchPhase.MatchOver)
        {
            var s = SimState.CreateInitial(1);
            s.Phase = phase; s.MatchWinner = winner; s.P1.Health = hp1; s.P2.Health = hp2;
            return s;
        }

        [Test]
        public void Finale_ClassifiesTheRealResult_IncludingTheDecisiveRound()
        {
            Assert.AreEqual(FinaleKind.Ko, KoFinaleLogic.Classify(Over(1, 500, 0)));
            Assert.AreEqual(FinaleKind.Ko, KoFinaleLogic.Classify(Over(2, 0, 300)), "gana P2");
            Assert.AreEqual(FinaleKind.Ko, KoFinaleLogic.Classify(Over(1, 500, 0, MatchPhase.RoundOver)), "la ronda decisiva ya cuenta");
            Assert.AreEqual(FinaleKind.DoubleKo, KoFinaleLogic.Classify(Over(3, 0, 0)));
            Assert.AreEqual(FinaleKind.Time, KoFinaleLogic.Classify(Over(1, 600, 200)), "por tiempo NO es KO");
            Assert.AreEqual(FinaleKind.Draw, KoFinaleLogic.Classify(Over(3, 400, 400)));
            Assert.AreEqual(FinaleKind.None, KoFinaleLogic.Classify(Over(0, 500, 0, MatchPhase.RoundOver)), "fin de ronda que no decide");
            Assert.AreEqual(FinaleKind.None, KoFinaleLogic.Classify(Over(1, 500, 0, MatchPhase.Fighting)));
        }

        [Test]
        public void FinaleTimeline_FollowsTheOrder_AndShrinksWithReducedMotion()
        {
            var t = KoFinaleLogic.For(FinaleKind.Ko, HudMotionLevel.Full, 2.2f);
            Assert.That(t.CameraAt, Is.GreaterThan(KoCinematic.RevealAt), "primero las letras, luego la cámara");
            Assert.That(t.CelebrateAt, Is.GreaterThanOrEqualTo(t.CameraAt));
            Assert.That(t.StatsAt, Is.GreaterThan(t.ResultsAt + 2f), "el cartel entra antes que las estadísticas");
            Assert.That(t.InteractiveAt, Is.InRange(6f, 8.5f), "6–8 s hasta los botones");
            var time = KoFinaleLogic.For(FinaleKind.Time, HudMotionLevel.Full, 2.2f);
            Assert.Less(time.CameraAt, t.CameraAt, "sin K.O. no hay que esperar a las letras");
            var off = KoFinaleLogic.For(FinaleKind.Ko, HudMotionLevel.Off, 2.2f);
            Assert.LessOrEqual(off.InteractiveAt, 1f, "sin animaciones, casi inmediato");
            Assert.Less(KoFinaleLogic.For(FinaleKind.Ko, HudMotionLevel.Reduced, 2.2f).InteractiveAt, t.InteractiveAt);
        }

        // ---------- Encuadre de victoria ----------

        [Test]
        public void VictoryShot_WinnerLeftAndBig_LoserOnTheFloorInFrame_InsideTheArena()
        {
            var w = new Vector3(-0.5f, 0f, 0f); var l = new Vector3(1.6f, 0f, 0.3f);
            var shot = VictoryFraming.Compute(w, l, 1.8f, 16f / 9f, 4.5f, new VictoryPresentation());
            Assert.AreEqual(VictoryFraming.WinnerScreenX, shot.WinnerViewport.x, 0.02f, "ganador en el tercio izquierdo");
            Assert.That(shot.WinnerTopViewport.y, Is.InRange(0.6f, 0.99f), "el puño en alto entra en cuadro");
            Assert.That(shot.LoserViewport.x, Is.InRange(0.45f, 0.96f), "derrotado a la derecha");
            Assert.That(shot.LoserViewport.y, Is.InRange(0.1f, 0.55f), "derrotado en el suelo, por encima de los botones");
            Assert.Less(shot.Position.y, w.y + 1.8f * 0.9f, "plano contrapicado: cámara por debajo de la cara");
            Assert.Less(new Vector2(shot.Position.x, shot.Position.z).magnitude, 4.5f, "dentro de la arena");
            Vector3 toCam = shot.Position - w; toCam.y = 0f;
            Assert.Less(Vector3.Angle(shot.WinnerFacing, toCam), 60f, "el ganador mira hacia la cámara (3/4)");
        }

        [Test]
        public void VictoryShot_AdaptsToTheFighterHeight_AndToTheProfile()
        {
            var w = Vector3.zero; var l = new Vector3(2f, 0f, 0f);
            var tall = VictoryFraming.Compute(w, l, 2.2f, 16f / 9f, 0f, new VictoryPresentation());
            var shortOne = VictoryFraming.Compute(w, l, 1.5f, 16f / 9f, 0f, new VictoryPresentation());
            Assert.Greater(tall.Position.y, shortOne.Position.y, "la altura de la cámara sigue a la del luchador");
            var high = VictoryFraming.Compute(w, l, 1.8f, 16f / 9f, 0f, new VictoryPresentation { cameraHeight = 0.9f });
            Assert.Greater(high.Position.y, VictoryFraming.Compute(w, l, 1.8f, 16f / 9f, 0f, new VictoryPresentation()).Position.y, "el perfil manda");
            var p = new VictoryPresentation { feminine = true };
            Assert.AreEqual("GANADORA", p.WinnerWord); Assert.AreEqual("LUCHADORA", p.FighterWord);
            Assert.AreEqual("GANADOR", new VictoryPresentation().WinnerWord);
        }

        [Test]
        public void StepBack_GivesTheCelebrationRoom_OnlyWhenNeeded_AndStaysInTheArena()
        {
            var close = KoFinaleLogic.StepBack(new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0f, 0f), 0f);
            Assert.Less(close.x, 0f, "se aparta del derrotado");
            Assert.AreEqual(KoFinaleLogic.MinGap - 0.8f, close.magnitude, 1e-3f);
            Assert.AreEqual(Vector3.zero, KoFinaleLogic.StepBack(Vector3.zero, new Vector3(2.5f, 0f, 0f), 0f), "con sitio, no se mueve");
            Assert.LessOrEqual(KoFinaleLogic.StepBack(Vector3.zero, new Vector3(0.05f, 0f, 0f), 0f).magnitude, KoFinaleLogic.MaxStep + 1e-4f);
            var wall = KoFinaleLogic.StepBack(new Vector3(-3.6f, 0f, 0f), new Vector3(-3.0f, 0f, 0f), 4.5f);
            Assert.LessOrEqual((new Vector3(-3.6f, 0f, 0f) + wall).magnitude, 4.5f - 0.7f + 1e-3f, "no atraviesa la pared");
        }

        [Test]
        public void Viewport_ProjectsLikeACamera()
        {
            var v = VictoryFraming.ToViewport(new Vector3(0f, 0f, 5f), Vector3.zero, Vector3.forward, 60f, 16f / 9f);
            Assert.AreEqual(0.5f, v.x, 1e-4f); Assert.AreEqual(0.5f, v.y, 1e-4f);
            Assert.Less(VictoryFraming.ToViewport(new Vector3(0f, 0f, -5f), Vector3.zero, Vector3.forward, 60f, 1f).z, 0f, "detrás de la cámara");
            Assert.Greater(VictoryFraming.ToViewport(new Vector3(1f, 0f, 5f), Vector3.zero, Vector3.forward, 60f, 16f / 9f).x, 0.5f, "a la derecha");
        }
    }
}
