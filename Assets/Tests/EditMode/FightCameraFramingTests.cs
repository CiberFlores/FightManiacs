using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Encuadres de la cámara de combate: lateral elevada y seguimiento 3/4 (encargo del 2026-11-21).</summary>
    public class FightCameraFramingTests
    {
        const float SceneFov = 35f, Aspect = 16f / 9f;
        GameObject _go;
        Camera _cam;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("TestCam");
            _cam = _go.AddComponent<Camera>();
            _cam.aspect = Aspect;
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
        }

        static Vector3 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)); }

        bool InView(Vector3 camPos, Vector3 look, float fov, Vector3 p)
        {
            _cam.fieldOfView = fov;
            _cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(look - camPos, Vector3.up));
            var v = _cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        [Test]
        public void Side_WithTheUsualAxis_StaysOnTheUsualSide_AndIsHigherThanBefore()
        {
            Vector3 a = new Vector3(-1.5f, 0f, 0f), b = new Vector3(1.5f, 0f, 0f);
            var side = FightCameraFraming.ChooseSide(FightCameraFraming.Axis(a, b, Vector3.right), Vector3.back);
            FightCameraFraming.Side(a, b, side, SceneFov, Aspect, out var pos, out var look);
            Assert.Less(pos.z, -3f, "mira desde −Z como siempre");
            float pitch = Mathf.Atan2(pos.y - look.y, new Vector2(pos.x - look.x, pos.z - look.z).magnitude) * Mathf.Rad2Deg;
            Assert.AreEqual(FightCameraFraming.SidePitchDegrees, pitch, 0.5f);
            Assert.Greater(pitch, 13f + 2f, "más alta que la cámara original (13°), como pidió el usuario; 21° (2026-11-21) dejaba el 70 % de suelo");
        }

        [Test]
        public void Side_OrbitsWithTheFightAxis_AndNeverFlipsWhenTheyCross()
        {
            Vector3 prev = Vector3.back;
            for (int deg = 0; deg <= 180; deg += 15)
            {
                Vector3 a = Vector3.zero, b = Dir(deg) * 3f;
                var axis = FightCameraFraming.Axis(a, b, Vector3.right);
                var side = FightCameraFraming.ChooseSide(axis, prev);
                FightCameraFraming.Side(a, b, side, SceneFov, Aspect, out var pos, out var look);
                Vector3 view = pos - look; view.y = 0f;
                Assert.AreEqual(0f, Vector3.Dot(view.normalized, axis), 0.01f, $"perpendicular al eje a {deg}°");
                Assert.Greater(Vector3.Dot(side, prev), 0f, $"sin saltar de lado a {deg}°");
                prev = side;
            }
            // Si se cruzan (el eje se invierte), la lateral se queda en su lado.
            var flipped = FightCameraFraming.ChooseSide(-Vector3.right, Vector3.back);
            Assert.Greater(Vector3.Dot(flipped, Vector3.back), 0.99f);
        }

        [Test]
        public void Follow_IsBehindPlayerOne_HigherThanTheReference_AndRotatesWithTheAxis()
        {
            for (int deg = 0; deg < 360; deg += 30)
            {
                Vector3 p1 = new Vector3(2f, 0f, -1f), axis = Dir(deg), p2 = p1 + axis * 3f;
                FightCameraFraming.Follow(p1, p2, axis, out var pos, out var look);
                Assert.Less(Vector3.Dot(pos - p1, axis), -2.5f, $"a la espalda del J1 a {deg}°");
                Assert.GreaterOrEqual(pos.y, FightCameraFraming.FollowHeight, "por encima de la cabeza (más alta que el vídeo)");
                Vector3 right = Vector3.Cross(Vector3.up, axis);
                Assert.Greater(Vector3.Dot(pos - p1, right), 1f, "desplazada al hombro derecho: no tapa al rival");
                Assert.Greater(look.y, 0.5f);
            }
        }

        [Test]
        public void BothModes_FrameTheRivalWhole_AndTheAirborne_AtAnyAngleAndDistance()
        {
            Vector3 prev = Vector3.back;
            foreach (float dist in new[] { 0.8f, 2f, 4f, 7f })
            foreach (float air in new[] { 0f, 1.2f, 2.4f })
            for (int deg = 0; deg < 360; deg += 45)
            {
                Vector3 axis = Dir(deg), p1 = new Vector3(1f, 0f, 2f), p2 = p1 + axis * dist + Vector3.up * air;
                var side = FightCameraFraming.ChooseSide(axis, prev);
                FightCameraFraming.Side(p1, p2, side, SceneFov, Aspect, out var sp, out var sl);
                foreach (var p in new[] { p1, p1 + Vector3.up * 1.8f, p2, p2 + Vector3.up * 1.8f })
                    Assert.IsTrue(InView(sp, sl, SceneFov, p), $"lateral: punto {p} fuera ({dist} m, aire {air}, {deg}°)");
                Assert.Greater(sp.y, 1f, "nunca bajo el suelo");

                FightCameraFraming.Follow(p1, p2, axis, out var fp, out var fl);
                foreach (var p in new[] { p2, p2 + Vector3.up * 1.8f, p1 + Vector3.up * 1.7f })
                    Assert.IsTrue(InView(fp, fl, FightCameraFraming.FollowFov, p), $"3/4: punto {p} fuera ({dist} m, aire {air}, {deg}°)");
                Vector3 h1 = fp - p1; h1.y = 0f; Vector3 h2 = fp - p2; h2.y = 0f;
                Assert.Greater(Mathf.Min(h1.magnitude, h2.magnitude), 0.8f, "nunca dentro de un luchador");
            }
        }

        [Test]
        public void Follow_OnTheGround_KeepsPlayerOneAboveTheHealthBar_AndTheRivalBelowTheTopHud()
        {
            foreach (float dist in new[] { 1.2f, 2.5f, 4f, 6f })
            {
                Vector3 axis = Vector3.right, p1 = Vector3.zero, p2 = axis * dist;
                FightCameraFraming.Follow(p1, p2, axis, out var pos, out var look);
                _cam.fieldOfView = FightCameraFraming.FollowFov;
                _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                float feet = _cam.WorldToViewportPoint(p1).y;
                float rivalHead = _cam.WorldToViewportPoint(p2 + Vector3.up * 1.8f).y;
                Assert.GreaterOrEqual(feet, 0.12f, $"pies del J1 sobre la barra de vida a {dist} m");
                Assert.LessOrEqual(rivalHead, 0.78f, $"cabeza del rival bajo los marcadores a {dist} m");
            }
        }

        [Test]
        public void Auto_FollowsWithOneHuman_AndGoesSideInVersus_TheOptionIsSavedAndRestored()
        {
            Assert.AreEqual(FightCameraMode.Auto, GameSettings.Camera, "por defecto, automática");
            Assert.AreEqual(FightCameraMode.Follow, FightCameraFraming.Resolve(FightCameraMode.Auto, soloPlayer: true));
            Assert.AreEqual(FightCameraMode.Side, FightCameraFraming.Resolve(FightCameraMode.Auto, soloPlayer: false));
            Assert.AreEqual(FightCameraMode.Follow, FightCameraFraming.Resolve(FightCameraMode.Follow, soloPlayer: false));
            Assert.AreEqual(FightCameraMode.Side, FightCameraFraming.Resolve(FightCameraMode.Side, soloPlayer: true));

            GameSettings.Camera = FightCameraMode.Side;
            Assert.AreEqual("Lateral elevada", GameSettings.CameraLabel(GameSettings.Camera));
            GameSettings.ResetForTests();
            Assert.AreEqual(FightCameraMode.Auto, GameSettings.Camera);
        }
    }
}
