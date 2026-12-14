using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Módulo 1 del encargo «Ultimate Feel» (2026-11-24): niveles de golpe, números de daño, presets de Feel, sangre y opciones de
    /// accesibilidad. Lógica pura; el combate real se comprueba en <c>CombatFeedbackPlayTests</c>.
    /// </summary>
    public class CombatFeedbackTests
    {
        [SetUp]
        public void SetUp()
        {
            GameSettings.Persist = false; GameSettings.ResetForTests();
            HudPreferences.Persist = false; HudPreferences.SetTransient(HudMotionLevel.Full);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.ResetForTests(); GameSettings.Persist = true;
            HudPreferences.Persist = true; HudPreferences.Reload();
        }

        static HitEvent Hit(int damage, HitResult r = HitResult.Hit, bool ko = false, bool counter = false, bool launched = false,
                            MoveHeight height = MoveHeight.High, ReactionKind reaction = ReactionKind.Normal, bool guardBreak = false)
            => new HitEvent
            {
                Tick = 200, Attacker = 0, Defender = 1, Result = r, Damage = damage, Ko = ko, CounterHit = counter, Launched = launched,
                Height = height, Reaction = reaction, GuardBreak = guardBreak, PointX = 400, PointY = 1500,
            };

        // ---------- Niveles ----------

        [Test]
        public void Tiers_FollowTheRealDamage_WithCounterAsCritical_AndKoAsFinal()
        {
            Assert.AreEqual(HitTier.Light, CombatTiers.Tier(Hit(40)), "jab de Molde (40)");
            Assert.AreEqual(HitTier.Medium, CombatTiers.Tier(Hit(50)), "directo de Molde (50)");
            Assert.AreEqual(HitTier.Medium, CombatTiers.Tier(Hit(74)));
            Assert.AreEqual(HitTier.Heavy, CombatTiers.Tier(Hit(75)));
            Assert.AreEqual(HitTier.Heavy, CombatTiers.Tier(Hit(90)), "patada al cuerpo de Molde (90)");
            Assert.AreEqual(HitTier.Heavy, CombatTiers.Tier(Hit(30, launched: true)), "lanzar es fuerte");
            Assert.AreEqual(HitTier.Critical, CombatTiers.Tier(Hit(30, counter: true)), "contraataque = crítico real");
            Assert.AreEqual(HitTier.Final, CombatTiers.Tier(Hit(12, ko: true, counter: true)), "el golpe que tumba manda");
            Assert.AreEqual(CombatTiers.HeavyDamage, 75, "el mismo umbral que FeedbackLogic.IsHeavy");
            Assert.IsTrue(FeedbackLogic.IsHeavy(Hit(75)) && !FeedbackLogic.IsHeavy(Hit(74)));
        }

        // ---------- Números de daño ----------

        [Test]
        public void Numbers_ShowOnlyRealDamage_IncludingTheChipOfABlock()
        {
            Assert.IsTrue(DamageNumberLogic.ShouldShow(Hit(40)));
            Assert.IsTrue(DamageNumberLogic.ShouldShow(Hit(12, HitResult.Blocked)), "daño residual del Dominio: es vida restada");
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0, HitResult.Blocked)), "bloqueo sin daño: efecto de bloqueo, sin número");
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0, HitResult.Parried)));
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0, HitResult.Thrown)), "el agarre que conecta aún no hace daño");
            Assert.IsFalse(DamageNumberLogic.ShouldShow(Hit(0, HitResult.Escaped)));
            Assert.AreEqual(DamageNumberKind.Light, DamageNumberLogic.Kind(Hit(40)));
            Assert.AreEqual(DamageNumberKind.Medium, DamageNumberLogic.Kind(Hit(50)));
            Assert.AreEqual(DamageNumberKind.Heavy, DamageNumberLogic.Kind(Hit(90)));
            Assert.AreEqual(DamageNumberKind.Critical, DamageNumberLogic.Kind(Hit(40, counter: true)));
            Assert.AreEqual(DamageNumberKind.Final, DamageNumberLogic.Kind(Hit(40, ko: true)));
            Assert.AreEqual(5, DamageNumberLogic.Count);
        }

        [Test]
        public void Numbers_StayInsideTheSafeArea_BelowTheHud_AndBesideTheFace()
        {
            var go = new GameObject("CamaraDePrueba");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 40f; cam.aspect = 16f / 9f;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // mira a +Z
                var safe = DamageNumberLogic.SafeViewport;

                // Arriba del todo (donde están las barras de vida) y con 0,3 m de subida: baja hasta que la subida quepa bajo el HUD.
                var top = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.97f, 5f));
                var kept = DamageNumberLogic.KeepInView(top, cam, 0.3f, safe);
                float riseVp = cam.WorldToViewportPoint(kept + Vector3.up * 0.3f).y;
                Assert.LessOrEqual(riseVp, safe.yMax + 1e-3f, "ni al final de su subida toca la franja del HUD");
                Assert.AreEqual(5f, cam.WorldToViewportPoint(kept).z, 1e-3f, "misma profundidad");

                // Fuera por la derecha: vuelve a la pantalla.
                var right = cam.ViewportToWorldPoint(new Vector3(1.1f, 0.4f, 5f));
                Assert.AreEqual(safe.xMax, cam.WorldToViewportPoint(DamageNumberLogic.KeepInView(right, cam, 0f, safe)).x, 1e-3f);

                // Ya dentro: no se toca.
                var inside = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.4f, 5f));
                Assert.AreEqual(inside, DamageNumberLogic.KeepInView(inside, cam, 0.2f, safe));

                // Se aparta de la cara hacia el lado contrario al atacante (el atacante a la izquierda → el número a la derecha).
                var start = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.45f, 5f));
                var placed = DamageNumberLogic.Place(start, new Vector3(-1f, 0f, 5f), new Vector3(0f, 0f, 5f), cam, 0.2f);
                Assert.AreEqual(DamageNumberLogic.SideOffset, placed.x - start.x, 1e-3f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Numbers_ComeBackToTheSafeArea_WhenTheCameraMovesCloser()
        {
            var go = new GameObject("CamaraDePrueba");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 40f; cam.aspect = 16f / 9f;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var safe = DamageNumberLogic.SafeViewport;

                // Un número a la altura de la cara, dentro de la zona segura con la cámara de combate, con 0,2 m por subir.
                var pos = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.6f, 5f));
                var rise = Vector3.up * 0.2f;
                Assert.IsFalse(DamageNumberLogic.Reframe(pos, pos + rise, cam, safe, out _), "dentro: no se toca");

                // La cámara del K.O. se acerca y baja: el mismo punto del mundo sube en pantalla hasta el temporizador.
                go.transform.position = new Vector3(0f, -0.6f, 3.2f);
                Assert.Greater(cam.WorldToViewportPoint(pos).y, safe.yMax, "sin corregir acabaría sobre el HUD");
                Assert.IsTrue(DamageNumberLogic.Reframe(pos, pos + rise, cam, safe, out var fixedPos));
                var vp = cam.WorldToViewportPoint(fixedPos);
                Assert.AreEqual(cam.WorldToViewportPoint(pos).z, vp.z, 1e-3f, "misma profundidad");
                Assert.LessOrEqual(cam.WorldToViewportPoint(fixedPos + rise).y, safe.yMax + 1e-3f, "ni al acabar de subir toca la franja del HUD");

                // Lo que se dibuja ahora cabe en la zona segura menos lo que le queda por subir, y ahí queda justo.
                var room = DamageNumberLogic.SafeFor(fixedPos, fixedPos + rise, cam, safe);
                Assert.Less(room.yMax, safe.yMax, "se reserva la subida");
                Assert.AreEqual(room.yMax, vp.y, 1e-3f);
                var full = DamageNumberLogic.SafeFor(fixedPos, fixedPos, cam, safe);
                Assert.AreEqual(safe.yMax, full.yMax, 1e-5f, "sin subida pendiente: la zona entera");
                Assert.AreEqual(safe.xMin, full.xMin, 1e-5f);
                Assert.AreEqual(safe.xMax, full.xMax, 1e-5f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- Feel ----------

        [Test]
        public void Feel_HasAPresetPerTier_AndDistinguishesBlockStrengthAndParry()
        {
            Assert.AreEqual(FightFeelPreset.HitLight, FightFeelLogic.ForHit(Hit(40)));
            Assert.AreEqual(FightFeelPreset.HitMedium, FightFeelLogic.ForHit(Hit(50)));
            Assert.AreEqual(FightFeelPreset.HitHeavy, FightFeelLogic.ForHit(Hit(90)));
            Assert.AreEqual(FightFeelPreset.HitCritical, FightFeelLogic.ForHit(Hit(40, counter: true)));
            Assert.AreEqual(FightFeelPreset.FinalHit, FightFeelLogic.ForHit(Hit(40, ko: true)));
            Assert.AreEqual(FightFeelPreset.Block, FightFeelLogic.ForHit(Hit(0, HitResult.Blocked), 40), "jab bloqueado");
            Assert.AreEqual(FightFeelPreset.BlockHeavy, FightFeelLogic.ForHit(Hit(0, HitResult.Blocked), 90), "patada de 90 bloqueada");
            Assert.AreEqual(FightFeelPreset.BlockHeavy, FightFeelLogic.ForHit(Hit(0, HitResult.Blocked, guardBreak: true)), "guardia rota");
            Assert.AreEqual(FightFeelPreset.BlockHeavy, FightFeelLogic.ForHit(Hit(12, HitResult.Blocked)), "bloqueo que costó vida");
            Assert.AreEqual(FightFeelPreset.Parry, FightFeelLogic.ForHit(Hit(0, HitResult.Parried)));
            Assert.IsNull(FightFeelLogic.ForHit(Hit(0, HitResult.Thrown)));
            foreach (var p in new[] { FightFeelPreset.HitMedium, FightFeelPreset.BlockHeavy, FightFeelPreset.Parry })
            {
                Assert.IsTrue(FightFeelLogic.IsShared(p), p + " se carga con los de combate");
                Assert.IsNotNull(Resources.Load<GameObject>("Feel/" + FightFeelLogic.PrefabName(p)), p + ": existe su prefab editable");
            }
            Assert.IsFalse(FightFeelLogic.IsShared(FightFeelPreset.VictoryStats), "los de interfaz siguen creándose en cada uso");
        }

        // ---------- Sangre ----------

        [Test]
        public void Blood_HasFourLevels_GrabsDoNotBleed_AndTheDirectionFollowsTheStrike()
        {
            var budget = FxBudget.For(FxQuality.High);
            var heavy = Hit(90);
            int Amount(BloodLevel b) { var p = ImpactFxPlanner.Plan(heavy, Vector3.right, b, budget); return p.Drops + p.Spray + p.Stains; }
            Assert.AreEqual(0, Amount(BloodLevel.Off));
            Assert.Less(Amount(BloodLevel.Reduced), Amount(BloodLevel.Full));
            Assert.Greater(Amount(BloodLevel.Intense), Amount(BloodLevel.Full), "intensa: más sangre que la normal");
            Assert.AreEqual(4, FxPreferences.BloodLevels);
            Assert.AreEqual("Intensa", FxPreferences.BloodLabel(BloodLevel.Intense));
            Assert.AreEqual("Normal", FxPreferences.BloodLabel(BloodLevel.Full));
            Assert.AreEqual(1f, BloodLogic.Cap(BloodLevel.Intense), "intensa no apaga la sangre del cuerpo");

            Assert.IsFalse(ImpactFxPlanner.Plan(Hit(0, HitResult.Thrown), Vector3.right, BloodLevel.Full, budget).HasBlood, "agarre sin daño: sin sangre");
            Assert.IsFalse(ImpactFxPlanner.Plan(Hit(0, HitResult.Blocked), Vector3.right, BloodLevel.Intense, budget).HasBlood);

            float Up(HitEvent e) => ImpactFxPlanner.Plan(e, Vector3.right, BloodLevel.Full, budget).Direction.y;
            Assert.Greater(Up(Hit(70, launched: true)), Up(Hit(70)), "el lanzamiento proyecta hacia arriba");
            Assert.Less(Up(Hit(70, height: MoveHeight.Mid, reaction: ReactionKind.Bound)), 0f, "el golpe que rebota contra el suelo, hacia abajo");
            Assert.Less(Up(Hit(70, height: MoveHeight.Low)), Up(Hit(70, height: MoveHeight.High)), "el bajo sale más rasante que el alto");
            Assert.Greater(ImpactFxPlanner.Plan(heavy, Vector3.right, BloodLevel.Full, budget).Direction.x, 0.5f, "sale en la dirección del golpe");
        }

        // ---------- Opciones ----------

        [Test]
        public void ShakeAndFlash_HaveThreeLevels_AndReducedMotionAlsoTonesDownTheShake()
        {
            Assert.AreEqual(2, GameSettings.ShakeLevel, "por defecto, normal");
            Assert.AreEqual(1f, FightCamera.ShakeScale);
            GameSettings.ShakeLevel = 1;
            Assert.AreEqual(0.5f, FightCamera.ShakeScale);
            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            Assert.AreEqual(0.25f, FightCamera.ShakeScale, 1e-4f, "suave y reducido");
            HudPreferences.SetTransient(HudMotionLevel.Off);
            Assert.AreEqual(0f, FightCamera.ShakeScale);
            GameSettings.FlashLevel = 0;
            Assert.AreEqual(0f, GameSettings.FlashScale);
            GameSettings.FlashLevel = 5;
            Assert.AreEqual(2, GameSettings.FlashLevel, "se acota al máximo");
            Assert.AreEqual("Suave", GameSettings.LevelLabel(1, true));
        }
    }
}
