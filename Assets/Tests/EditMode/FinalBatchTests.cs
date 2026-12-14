using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Lote final (2026-11-22): sin patadas de espaldas, patadas de frente en su lugar, carrera para todos, cadenas propias que
    /// conectan de verdad y sangre que se queda en el cuerpo.
    /// </summary>
    public sealed class FinalBatchTests
    {
        // Espejo de FinalBatchBuilder (lo que se pidió).
        static readonly (string fighter, int id)[] Removed = { ("Mira", 534), ("Mira", 831), ("Mira", 833), ("Mira", 834), ("Kaito", 107), ("Brutus", 823) }; // Hana 746 vuelve el 2026-12-02 con la toma original de Mixamo (encargo del piloto de Tripo: «patada con giro»)
        static readonly (string fighter, int id, string clip)[] Reskins =
            { ("Mira", 302, "CpArmadaEsquiva"), ("Mira", 538, "CpMartelo12"), ("Dagan", 423, "KcTormenta3"), 
              ("Dagan", 409, "DgReversion"), ("Dagan", 411, "DgProyeccion"),
              ("Dagan", 404, "DgPatadaFrontal"), ("Molde", 601, "RmMolde"), // Brutus 621: fuera del repertorio de Tripo desde el 2026-12-02
              ("Molde", 506, "CpMeiaLuaFrente"), ("Mira", 536, "CpMeiaLuaFrente") }; // Hana 748: desde el 2026-12-02 usa la toma original de Mixamo a su velocidad (LingFongTripoPilotPlayTests)
        const string RunClip = "CeCorrer3";

        static List<FighterDefinitionAsset> Roster()
            => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/PlantelAnterior.asset").fighters.Where(f => f != null).ToList();

        static FighterDefinitionAsset Def(string n) => Roster().First(f => f.displayName == n);

        static IEnumerable<MoveDataAsset> Moves(FighterStatsAsset st)
        {
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null) yield return m;
            if (st.variantMoves != null) foreach (var v in st.variantMoves) if (v != null) yield return v;
        }

        [Test]
        public void BackKicks_AreGone_FromMovesetsAndClipSets()
        {
            foreach (var (fighter, id) in Removed)
            {
                var d = Def(fighter);
                Assert.IsFalse(Moves(d.stats).Any(m => m.id == id), fighter + " ya no tiene la patada " + id);
                Assert.IsFalse(d.clipSet.moves.Any(m => m.moveId == id), fighter + ": sin clip para " + id);
            }
            foreach (var clip in new[] { "CpChapaGiratoria2", "CpCompassoMocap", "CpChapeuDeCouro", "CpCompassoAtras", "CpMarteloChaoSemMao", "CpMarteloChao", "SpinKick", "TkdSpinKick" })
                foreach (var d in Roster())
                    Assert.IsFalse(d.clipSet.moves.Any(m => m.clip != null && m.clip.name == clip), d.displayName + " ya no usa " + clip);
        }

        [Test]
        public void ReplacedKicks_UseTheForwardTakes_WithTheSameFrameData()
        {
            foreach (var (fighter, id, clip) in Reskins)
            {
                var d = Def(fighter);
                var m = Moves(d.stats).First(x => x.id == id);
                var entry = d.clipSet.moves.First(x => x.moveId == id);
                Assert.AreEqual(clip, entry.clip.name, fighter + " " + id);
                Assert.AreEqual(m.startup - 1 + m.active + m.recovery, Mathf.RoundToInt(entry.clip.length * 60f), 1, fighter + " " + id + ": dura su frame data");
            }
        }

        [Test]
        public void EveryFighter_HasTheRunCycle()
        {
            foreach (var d in Roster())
            {
                Assert.IsNotNull(d.clipSet.run, d.displayName + " corre");
                Assert.AreEqual(RunClip, d.clipSet.run.name);
            }
        }

        [Test]
        public void EveryMove_HasAnAnimation_AndDagansThrowHasItsVictim()
        {
            foreach (var d in Roster())
                foreach (var m in Moves(d.stats))
                    Assert.IsTrue(d.clipSet.moves.Any(x => x.moveId == m.id && x.clip != null), d.displayName + " " + m.id + " " + m.name + " sin animación");
            var victim = Def("Dagan").clipSet.VictimClipFor(411);
            Assert.IsNotNull(victim, "el rival agarrado por Dagan tiene su toma");
            Assert.AreEqual("DgProyeccionVictima", victim.name);
            Assert.AreEqual(43, Mathf.RoundToInt(victim.length * 60f) + 1, 1, "dura lo mismo que el agarre");
        }

        [Test]
        public void EveryFighter_HasMoreVerifiedCombos_ThanBeforeTheBatch()
        {
            // Antes del lote (docs/COMBOS.md del 2026-11-08): 64 combos comprobados en total. Ahora cada luchador tiene sus cadenas propias.
            var before = new Dictionary<string, int> { { "Molde", 5 }, { "Kaito", 15 }, { "Brutus", 4 /* 6 hasta el 2026-12-02: el Brutus de Tripo tiene menos cadenas, las de sambo del encargo (BrutusTripoPlayTests) */ }, { "Mira", 9 }, { "Dagan", 5 }, { "Leng", 5 }, { "Rocco", 7 }, { "Tavo", 2 }, { "Nadia", 5 }, { "Hana", 4 } };
            int total = 0;
            foreach (var d in Roster().Where(x => !x.basicMovesOnly))
            {
                int n = ComboRoutes.Verified(ComboRoutes.ConfigFor(d.ToStats(), DamageRules.Classic)).Count;
                Assert.GreaterOrEqual(n, before[d.displayName], d.displayName + ": combos comprobados");
                total += n;
            }
            Assert.GreaterOrEqual(total, 70, "más de 70 combos que conectan enteros (eran más de 100 con Kaito y Nadia, retirados el 2026-11-25)");
        }

        [Test]
        public void HeavyHeadHits_AlternateBetweenTheUsualReaction_AndTheUsersThreeTakes()
        {
            var names = new[] { "CeGolpeCabeza", "CeGolpeCabeza2", "CeUppercutRecibido" };
            foreach (var d in Roster())
            {
                var v = d.clipSet.hitHeadVariants;
                Assert.AreEqual(names, v.Select(c => c != null ? c.name : "-").ToArray(), d.displayName);
                foreach (var c in v) Assert.AreEqual(31, Mathf.RoundToInt(c.length * 60f), 1, c.name + ": vuelve a la postura en el aturdimiento");
            }
            // En un combo a la cabeza (golpes impares = reacción fuerte) salen las cuatro, y cada variante resuelve su clip.
            var set = Def("Molde").clipSet;
            var seen = new HashSet<string>();
            for (int hits = 1; hits <= 15; hits += 2)
            {
                var f = new FighterState { StateId = FighterStateId.Hitstun, StateFrame = 3, ComboHits = hits, LastHitZone = (int)BodyZone.Head + 1, Health = 400 };
                var r = ClipPoseSelector.Select(f, MoveSet.Default);
                Assert.AreEqual(ClipKind.HitHead, r.Kind);
                seen.Add(set.Resolve(set.Adapt(r)).name);
            }
            Assert.AreEqual(4, seen.Count, string.Join(", ", seen));
        }

        [Test]
        public void BodyBlood_GoesToTheHitZone_DripsDown_AndRespectsTheBloodOption()
        {
            var head = new HitEvent { Defender = 1, Result = HitResult.Hit, Damage = 90, Height = MoveHeight.High, PointY = 1600 };
            var z = BloodLogic.Apply(Vector4.zero, head);
            Assert.Greater(z[BloodLogic.Head], 0.25f, "un golpe fuerte a la cabeza sangra (cinematográfica: 90/300)");
            Assert.Greater(z[BloodLogic.Torso], 0f, "y chorrea al torso");
            Assert.AreEqual(0f, z[BloodLogic.Legs]);
            var blocked = head; blocked.Result = HitResult.Blocked;
            Assert.AreEqual(Vector4.zero, BloodLogic.Apply(Vector4.zero, blocked), "bloquear no sangra");
            var low = new HitEvent { Result = HitResult.Hit, Damage = 40, Height = MoveHeight.Low, PointY = 300 };
            Assert.AreEqual(BloodLogic.Legs, BloodLogic.ZoneOf(low));
            var dominio = new HitEvent { Result = HitResult.Hit, Damage = 40, Zone = (int)BodyZone.Arms + 1, PointY = 1600 };
            Assert.AreEqual(BloodLogic.Arms, BloodLogic.ZoneOf(dominio), "con Dominio manda la zona de la simulación");
            for (int i = 0; i < 20; i++) z = BloodLogic.Apply(z, head);
            Assert.LessOrEqual(z[BloodLogic.Head], 1f);
            Assert.AreEqual(0f, BloodLogic.Cap(BloodLevel.Off));
            Assert.Less(BloodLogic.Cap(BloodLevel.Reduced), BloodLogic.Cap(BloodLevel.Full));
        }

        [Test]
        public void BloodShaders_Compile()
        {
            foreach (var n in new[] { FighterBlood.ShaderName, "FightManiacs/Fx/BloodDrop", "FightManiacs/Fx/BloodPool" })
            {
                var sh = Shader.Find(n);
                Assert.IsNotNull(sh, n);
                Assert.IsTrue(sh.isSupported, n + " compila");
                Assert.IsFalse(ShaderUtil.ShaderHasError(sh), n + " sin errores");
            }
        }

        [Test]
        public void BloodBake_KeepsTheMesh_AndAddsRestPositionZonesAndAFullSubmesh()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prototypes/XBot_Prototype.fbx");
            var go = Object.Instantiate(prefab);
            try
            {
                var an = go.GetComponentInChildren<Animator>();
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var src = r.sharedMesh;
                    Assert.IsTrue(FighterBlood.Bake(r, an), r.name + " se hornea");
                    var m = r.sharedMesh;
                    Assert.AreEqual(src.vertexCount, m.vertexCount);
                    Assert.AreEqual(src.subMeshCount + 1, m.subMeshCount, "submalla extra con toda la malla");
                    var zones = new List<Vector4>(); m.GetUVs(3, zones);
                    Assert.AreEqual(m.vertexCount, zones.Count);
                    Assert.IsTrue(zones.Any(z => z.x > 0.5f) && zones.Any(z => z.w > 0.5f), r.name + ": hay cabeza y piernas");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
