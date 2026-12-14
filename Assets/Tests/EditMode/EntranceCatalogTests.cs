using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Guiones de las cinemáticas de entrada: duración, golpes reales del luchador y planos de cámara válidos.</summary>
    public sealed class EntranceCatalogTests
    {
        static List<FighterDefinitionAsset> Roster()
            => AssetDatabase.FindAssets("t:FighterDefinitionAsset", new[] { "Assets/Data/Roster" })
                .Select(g => AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null).ToList();

        [Test]
        public void EveryFighter_HasItsOwnScript()
        {
            var roster = Roster();
            Assert.GreaterOrEqual(roster.Count, 10);
            foreach (var d in roster)
                if (d.Id != "molde") // el molde de pruebas no es un personaje: sin cinemática
                CollectionAssert.Contains(EntranceCatalog.Ids.ToList(), d.Id, d.Id + " no tiene cinemática propia");
        }

        [Test]
        public void EveryScript_LastsExactly20Seconds_InBodyAndCamera()
        {
            foreach (var id in EntranceCatalog.Ids)
            {
                var s = EntranceCatalog.For(id);
                Assert.AreEqual(EntranceScript.Duration, s.AnimSeconds, 0.011f, id + ": pista de cuerpo");
                Assert.AreEqual(EntranceScript.Duration, s.ShotSeconds, 0.011f, id + ": pista de cámara");
                Assert.AreEqual(20f, EntranceScript.Duration);
            }
        }

        [Test]
        public void EveryScript_HasRitual_Demonstration_SlowMotionFinisher_AndFinalTitle()
        {
            foreach (var id in EntranceCatalog.Ids)
            {
                var s = EntranceCatalog.For(id);
                Assert.IsTrue(s.Anim.Any(b => b.Kind == EntranceAnim.Walk), id + ": llegada");
                Assert.IsTrue(s.Anim.Any(b => b.Kind == EntranceAnim.Ritual), id + ": ritual de su arte");
                Assert.GreaterOrEqual(s.Anim.Count(b => b.Kind == EntranceAnim.Move), 4, id + ": demostración con sus golpes");
                Assert.IsTrue(s.Anim.Any(b => b.Kind == EntranceAnim.Move && b.Speed < 0.5f && b.Impact >= 3), id + ": remate a cámara lenta");
                Assert.AreEqual(EntranceAnim.Pose, s.Anim[s.Anim.Count - 1].Kind, id + ": acaba en su pose");
                var title = s.Cues.Where(c => c.Kind == EntranceCue.Title).ToList();
                Assert.AreEqual(1, title.Count, id + ": un rótulo");
                Assert.GreaterOrEqual(title[0].At, 12f, id + ": el rótulo va al final");
                Assert.LessOrEqual(title[0].At + title[0].Value, EntranceScript.Duration + 0.01f, id + ": el rótulo cabe");
                for (int i = 1; i < s.Cues.Count; i++) Assert.GreaterOrEqual(s.Cues[i].At, s.Cues[i - 1].At, id + ": efectos en orden");
            }
        }

        [Test]
        public void TheDemonstration_UsesOnlyTheFightersOwnAnimatedMoves()
        {
            foreach (var d in Roster().Where(x => !x.basicMovesOnly))
            {
                var s = EntranceCatalog.For(d.Id);
                foreach (var b in s.Anim.Where(b => b.Kind == EntranceAnim.Move))
                    Assert.IsTrue(d.clipSet != null && d.clipSet.HasClipFor(b.MoveId), d.Id + ": el golpe " + b.MoveId + " no es suyo o no tiene animación");
            }
        }

        [Test]
        public void TheDemonstration_HasNoTechniquesForeignToTheArt()
        {
            // Cabezazos y codazos de martillo del arsenal genérico no salen en las presentaciones (sí en el combate).
            var names = new Dictionary<int, string>();
            foreach (var g in AssetDatabase.FindAssets("t:MoveDataAsset"))
            {
                var m = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && !names.ContainsKey(m.id)) names[m.id] = m.name;
            }
            foreach (var id in EntranceCatalog.Ids)
                foreach (var b in EntranceCatalog.For(id).Anim.Where(b => b.Kind == EntranceAnim.Move))
                {
                    names.TryGetValue(b.MoveId, out var n);
                    if (id != "kaito" && id != "nadia") StringAssert.DoesNotContain("Cabezazo", n ?? "", id); // El Eclipse (lucha libre) y GON sí lo tienen como técnica propia
                }
        }

        [Test]
        public void TheCamera_NeverGoesUnderTheFloor_NorInsideTheBody_AndAlwaysSeesTheFighter()
        {
            const float aspect = 16f / 9f;
            foreach (var id in EntranceCatalog.Ids)
            {
                var s = EntranceCatalog.For(id);
                for (float t = 0f; t <= EntranceScript.Duration; t += 0.05f)
                {
                    int i = s.ShotAt(t, out float local);
                    var shot = s.Shots[i];
                    EntranceScript.Evaluate(shot, local, out var pos, out var look, out float fov);
                    s.BodyAt(t, out var body, out _);
                    pos += body * shot.Track; look += body * shot.Track;
                    Assert.GreaterOrEqual(pos.y, 0.1f, $"{id} t={t:0.00}: cámara bajo el suelo");
                    Assert.Greater(fov, 15f, id); Assert.Less(fov, 70f, id);

                    // Distancia al cuerpo (segmento vertical de 0 a 1,8 m sobre su posición animada).
                    var feet = body; var head = body + Vector3.up * 1.8f;
                    float yk = Mathf.Clamp(pos.y, feet.y, head.y);
                    float dist = Vector3.Distance(pos, new Vector3(body.x, yk, body.z));
                    Assert.Greater(dist, 0.55f, $"{id} t={t:0.00}: cámara dentro del luchador");

                    // Alguna parte del cuerpo tiene que verse (los planos de pies o de cara son a propósito).
                    bool seen = false;
                    foreach (float h in new[] { 0.15f, 0.5f, 1.1f, 1.6f }) seen |= InView(pos, look, fov, aspect, body + Vector3.up * h);
                    Assert.IsTrue(seen, $"{id} t={t:0.00}: el luchador se sale del plano");
                }
            }
        }

        [Test]
        public void TheCamera_StaysAtBodyHeight_InFrontOfTheFighter_AndShowsTheTorso()
        {
            // 2026-12-12: la cámara no sube por encima del luchador ni lo graba de espaldas; el torso sale siempre salvo en los
            // planos bajos de las poses a ras de suelo (capoeira, jiu-jitsu), que miran por debajo de la cintura a propósito.
            const float aspect = 16f / 9f;
            foreach (var id in EntranceCatalog.Ids)
            {
                var s = EntranceCatalog.For(id);
                for (float t = 0f; t <= EntranceScript.Duration; t += 0.05f)
                {
                    var shot = s.Shots[s.ShotAt(t, out float local)];
                    EntranceScript.Evaluate(shot, local, out var pos, out var look, out float fov);
                    s.BodyAt(t, out var body, out _);
                    pos += body * shot.Track; look += body * shot.Track;
                    Assert.LessOrEqual(pos.y, EntranceScript.MaxCameraHeight, $"{id} t={t:0.00}: cámara por encima del luchador");
                    Assert.GreaterOrEqual(pos.z - body.z, -0.05f, $"{id} t={t:0.00}: cámara a la espalda del luchador");
                    if (look.y < 0.8f) continue;
                    bool torso = InView(pos, look, fov, aspect, body + Vector3.up * 1.1f) || InView(pos, look, fov, aspect, body + Vector3.up * 1.5f);
                    Assert.IsTrue(torso, $"{id} t={t:0.00}: no se ve el torso del luchador");
                }
            }
        }

        [Test]
        public void TheOrbit_GoesTheWayTheScriptSays_AndKeepsItsRadius()
        {
            var s = new EntranceScript("x").Arc(2f, 0f, 180f, 2f, 2f, 1f, 1f, 1f, 30f, 30f);
            EntranceScript.Evaluate(s.Shots[0], 1f, out var mid, out var look, out _);
            Assert.AreEqual(2f, new Vector2(mid.x - look.x, mid.z - look.z).magnitude, 0.01f);
            Assert.Greater(mid.z, 1.9f, "a mitad de una media vuelta de 0° a 180° la cámara está delante (90°)");
        }

        static bool InView(Vector3 pos, Vector3 look, float fov, float aspect, Vector3 p)
        {
            var f = (look - pos).normalized;
            var r = Vector3.Cross(Vector3.up, f).normalized;
            var u = Vector3.Cross(f, r);
            var d = p - pos;
            float z = Vector3.Dot(d, f);
            if (z <= 0.1f) return false;
            float tanV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float x = Vector3.Dot(d, r) / (z * tanV * aspect), y = Vector3.Dot(d, u) / (z * tanV);
            return Mathf.Abs(x) <= 0.92f && Mathf.Abs(y) <= 0.92f;
        }
    }
}
