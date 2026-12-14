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
    /// <summary>Firma visual de los 10 luchadores: aura distinta, entrada con un golpe propio, rótulo y «tocado» tras un combo.</summary>
    public class FighterSignatureTests
    {
        const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";

        static List<FighterDefinitionAsset> Roster()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            Assert.IsNotNull(roster, "Falta el roster");
            return roster.fighters.Where(f => f != null).ToList();
        }

        [Test]
        public void EveryFighter_HasItsOwnAuraStyle_AndAnEntranceMoveThatExists()
        {
            var roster = Roster();
            Assert.AreEqual(11, roster.Count, "los once de TRIPO (2026-12-02)");
            var styles = new HashSet<(AuraStyle, Color)>(); // once luchadores y diez dibujos: se admite repetir dibujo si el color es otro
            foreach (var d in roster)
            {
                Assert.IsTrue(FighterSignatures.Table.ContainsKey(d.Id), d.displayName + " tiene firma propia");
                var sig = FighterSignatures.For(d);
                Assert.IsTrue(styles.Add((sig.Style, sig.Aura)), d.displayName + ": aura no repetida (" + sig.Style + ")");
                Assert.IsFalse(string.IsNullOrEmpty(sig.Taunt), d.displayName + " tiene frase de entrada");
                if (sig.EntranceSlot > 0 && !d.basicMovesOnly)
                {
                    var moves = d.ToStats().Moves;
                    Assert.IsTrue(moves.Get(sig.EntranceSlot).IsValid, d.displayName + ": el golpe de entrada (ranura " + sig.EntranceSlot + ") existe");
                    int id = moves.Get(sig.EntranceSlot).Id;
                    if (d.clipSet != null)
                        Assert.IsTrue(d.clipSet.moves.Any(m => m.moveId == id && m.clip != null), d.displayName + ": el golpe de entrada tiene clip");
                }
            }
        }

        [Test]
        public void TheTitle_ShowsNameAndMartialArt()
        {
            var angel = Roster().First(d => d.Id == "angel");
            Assert.AreEqual("ÁNGEL · MMA", FighterSignatures.Title(angel));
            Assert.AreEqual("", FighterSignatures.Title(null));
            var unknown = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
            try { Assert.AreEqual(AuraStyle.Flames, FighterSignatures.For(unknown).Style, "uno sin firma usa llamas"); }
            finally { Object.DestroyImmediate(unknown); }
        }

        [Test]
        public void TheAuraShader_CompilesWithoutErrors_AndHasTheNewProperties()
        {
            var shader = Shader.Find(FighterAura.ShaderName);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "el shader del aura compila");
            foreach (var p in new[] { "_Style", "_AuraColor2", "_Daze" })
                Assert.GreaterOrEqual(shader.FindPropertyIndex(p), 0, "propiedad " + p);
        }

        static HitEvent Hit(int combo, bool broken = false, bool ko = false)
            => new HitEvent { Result = HitResult.Hit, Damage = 40, ComboHits = combo, ZoneBroken = broken, Ko = ko };

        [Test]
        public void Daze_StartsWhenAThreeHitComboEnds_AndNotForShorterCombos()
        {
            var d = new DazeTracker();
            d.OnHit(Hit(1)); d.Tick(FighterStateId.Hitstun, 0.1f);
            d.OnHit(Hit(2)); d.Tick(FighterStateId.Hitstun, 0.1f);
            d.Tick(FighterStateId.Idle, 0.1f);
            Assert.IsFalse(d.Active, "dos golpes no bastan");

            d.OnHit(Hit(1)); d.OnHit(Hit(2)); d.OnHit(Hit(3));
            d.Tick(FighterStateId.Hitstun, 0.1f);
            Assert.IsFalse(d.Active, "mientras dura el combo no se tambalea");
            d.Tick(FighterStateId.Idle, 0.02f);
            Assert.IsTrue(d.Active, "al volver al neutral queda tocado");
            Assert.AreEqual(1, d.Count);
            for (int i = 0; i < 10; i++) d.Tick(FighterStateId.Idle, 0.05f);
            Assert.Greater(d.Amount, 0.5f);
            for (int i = 0; i < 40; i++) d.Tick(FighterStateId.Idle, 0.05f);
            Assert.IsFalse(d.Active, "se le pasa en " + DazeTracker.Seconds + " s");
            Assert.AreEqual(0f, d.Amount);
        }

        [Test]
        public void Daze_FromABrokenZone_IsCutByActing_AndAKoClearsIt()
        {
            var d = new DazeTracker();
            d.OnHit(Hit(1, broken: true));
            d.Tick(FighterStateId.Idle, 0.02f);
            Assert.IsTrue(d.Active, "quebrar una zona deja tocado aunque sea un golpe");
            d.Tick(FighterStateId.Attack, 0.02f);
            Assert.IsFalse(d.Active, "atacar corta el tambaleo");

            d.OnHit(Hit(1)); d.OnHit(Hit(2)); d.OnHit(Hit(3, ko: true));
            d.Tick(FighterStateId.KO, 0.02f);
            d.Tick(FighterStateId.Idle, 0.02f);
            Assert.IsFalse(d.Active, "un KO no deja tocado (empieza otra ronda)");

            d.OnHit(new HitEvent { Result = HitResult.Blocked, ComboHits = 5 });
            d.Tick(FighterStateId.Idle, 0.02f);
            Assert.IsFalse(d.Active, "los golpes bloqueados no cuentan");
        }
    }
}
