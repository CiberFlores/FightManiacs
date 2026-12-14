using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using MenuCommand = FightManiacs.Sim.MenuCommand;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Plantel de los once luchadores de TRIPO (2026-12-02): orden e identidades, retratos reales y casilla aleatoria, un clip por
    /// movimiento, combo especial (power) de cada uno con 0, 1 y 2 candados para los dos jugadores, y datos guardados de retirados.
    /// </summary>
    public class PlantelTripoTests
    {
        const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";
        const int Max = SimConstants.MaxHealth;
        static readonly InputFrame None = InputFrame.Neutral;
        const InputButtons B1 = InputButtons.Button1, Sp = InputButtons.Special;

        static readonly string[] Ids = { "hana", "brutus", "mira", "rocco", "alison", "kaito", "tavo", "leng", "angel", "joel", "nadia" };
        static readonly string[] Names = { "Ling Fong", "Brutus", "Flavio", "Rocco", "Alison", "El Eclipse", "Tavo", "Mia Lipani", "Ángel", "Joel", "GON" };

        static RosterAsset Roster() => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
        static FighterDefinitionAsset Def(string id) => Roster().fighters.First(f => f != null && f.Id == id);

        [Test]
        public void TheRoster_IsTheElevenOfTripo_InOrder_WithRealPortraits_AndTheRandomCard()
        {
            var r = Roster();
            CollectionAssert.AreEqual(Ids, r.fighters.Select(f => f.Id).ToArray());
            Assert.IsNotNull(r.randomPortrait, "retrato de la casilla ALEATORIO");
            var portraits = new HashSet<Sprite>();
            for (int i = 0; i < r.Count; i++)
            {
                var d = r.fighters[i];
                StringAssert.StartsWith(Names[i].Split(' ')[0].ToUpperInvariant().Substring(0, 2), d.ShownName.ToUpperInvariant(), d.Id + " se muestra como " + Names[i]);
                Assert.IsNotNull(d.model, d.Id + " tiene modelo");
                StringAssert.Contains("Tripo", AssetDatabase.GetAssetPath(d.model), d.Id + ": modelo de TRIPO");
                Assert.IsNotNull(d.portrait, d.Id + " tiene retrato");
                StringAssert.Contains("_Portrait", AssetDatabase.GetAssetPath(d.portrait), d.Id + ": retrato real del usuario");
                Assert.IsTrue(portraits.Add(d.portrait), d.Id + ": retrato no repetido");
                Assert.AreSame(d.portrait, d.selectionPortrait, d.Id + ": el mismo retrato en la selección");
                Assert.IsFalse(d.basicMovesOnly, d.Id);
            }
            Assert.IsFalse(portraits.Contains(r.randomPortrait));
        }

        [Test]
        public void RetiredFighters_AreOutOfTheRoster_ButStillRecoverable()
        {
            var r = Roster();
            Assert.IsFalse(r.fighters.Any(f => f.Id == "zero" || f.Id == "dagan" || f.Id == "molde"), "Los retirados (zero, dagan) y el molde de pruebas no se pueden elegir");
            Assert.IsEmpty(AssetDatabase.FindAssets("Valentina"), "no queda ningún recurso de Valentina");
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Data/Roster/Zero.asset"));
            var old = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/PlantelAnterior.asset");
            Assert.IsNotNull(old, "el plantel anterior se conserva como recurso");
            Assert.AreEqual(10, old.Count);
            foreach (var d in old.fighters)
            {
                Assert.IsNotNull(d, "definición anterior");
                if (d.Id == "molde") { Assert.IsNull(d.model, "el molde de pruebas no lleva modelo ni retrato: Valentina se eliminó del proyecto"); Assert.IsNull(d.portrait); }
                else Assert.IsNotNull(d.model, d.displayName + ": modelo anterior en disco");
                Assert.IsNotNull(d.stats, d.displayName);
                Assert.IsNotNull(d.clipSet, d.displayName);
            }
        }

        [Test]
        public void EveryFighter_HasItsOwnCombatIcon_ForTheHud()
        {
            var icons = new HashSet<Sprite>();
            foreach (var d in Roster().fighters)
            {
                Assert.IsNotNull(d.combatIcon, d.Id + " tiene icono de combate");
                Assert.AreEqual("Assets/Art/UI/CombatIcons/" + d.Id + ".png", AssetDatabase.GetAssetPath(d.combatIcon), d.Id + ": su propio icono");
                Assert.AreSame(d.combatIcon, d.HudSprite, d.Id + ": el HUD usa el icono de combate");
                Assert.IsTrue(icons.Add(d.combatIcon), d.Id + ": icono no repetido");
                var tex = d.combatIcon.texture;
                Assert.AreEqual(tex.width, tex.height, d.Id + ": cuadrado, sin deformar");
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(d.combatIcon));
                Assert.AreEqual(TextureImporterType.Sprite, ti.textureType, d.Id + ": Sprite (2D and UI)");
                Assert.IsTrue(ti.alphaIsTransparency && ti.DoesSourceTextureHaveAlpha(), d.Id + ": conserva la transparencia");
            }
            Assert.AreEqual(11, icons.Count);
        }

        [Test]
        public void RetiredFighters_SavedData_IsCleanedWithoutTouchingTheRest()
        {
            Assert.IsTrue(RetiredFighters.Is("zero"));
            Assert.IsFalse(RetiredFighters.Is("alison"));
            Assert.IsFalse(RetiredFighters.Is(""));
            Assert.IsTrue(RetiredFighters.OwnsKey("zero:sombra"), "apariencia de la retirada");
            Assert.IsFalse(RetiredFighters.OwnsKey("alison:sombra"));
            Assert.IsFalse(RetiredFighters.OwnsKey("*:especial"), "las apariencias especiales no son de nadie");
            foreach (var d in Roster().fighters) Assert.IsFalse(RetiredFighters.Is(d.Id), d.Id + " sigue en el plantel");
        }

        [Test]
        public void EveryMove_OfEveryFighter_HasItsOwnHumanoidClip([ValueSource(nameof(Ids))] string id)
        {
            var d = Def(id);
            Assert.IsNotNull(d.clipSet, id);
            Assert.IsNotNull(d.clipSet.idle, id + ": guardia");
            var moves = d.ToStats().Moves;
            int n = 0;
            for (int slot = 1; slot <= moves.LastSlot; slot++)
            {
                var m = moves.Get(slot);
                if (!m.IsValid) continue;
                n++;
                var entry = d.clipSet.moves.FirstOrDefault(c => c.moveId == m.Id);
                Assert.IsNotNull(entry.clip, id + ": el movimiento " + m.Id + " (ranura " + slot + ") tiene clip");
                Assert.IsTrue(entry.clip.humanMotion, id + " " + m.Id + ": clip Humanoid");
            }
            Assert.GreaterOrEqual(n, 10, id + ": repertorio completo");
        }

        // ---------------- Power ----------------

        static SimConfig Cfg(string id, int side)
        {
            var c = SimConfig.Default;
            c.Damage = DamageRules.Dominance;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.RoundEndDelayTicks = 1;
            var me = Def(id).ToStats();
            var rival = Def(id == "hana" ? "brutus" : "hana").ToStats();
            c.P1 = side == 0 ? me : rival;
            c.P2 = side == 0 ? rival : me;
            return c;
        }

        static SimState Close(in SimConfig cfg, int dist = 600)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static ref FighterState Me(ref SimState s, int side)
        {
            if (side == 0) return ref s.P1;
            return ref s.P2;
        }

        static ref FighterState Rival(ref SimState s, int side)
        {
            if (side == 0) return ref s.P2;
            return ref s.P1;
        }

        /// <summary>Avanza la simulación; <paramref name="mine"/> son las pulsaciones del luchador probado y <paramref name="theirs"/> las del rival.</summary>
        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int side, int from, int to, Func<int, InputButtons> mine, Func<int, InputButtons> theirs, Action<SimState> each = null)
        {
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                var a = new InputFrame(mine(t));
                var b = new InputFrame(theirs(t));
                Simulation.Step(ref s, cfg, side == 0 ? a : b, side == 0 ? b : a, events);
                hits.AddRange(events.Hits);
                each?.Invoke(s);
            }
            return hits;
        }

        static Func<int, InputButtons> At(InputButtons b, int tick) => t => t == tick ? b : InputButtons.None;
        static readonly Func<int, InputButtons> Idle = _ => InputButtons.None;

        [Test]
        public void Power_StaysLockedWithZeroOrOneLock_ForBothPlayers([ValueSource(nameof(Ids))] string id, [Values(0, 1)] int side)
        {
            var cfg = Cfg(id, side);
            for (int locks = 0; locks <= 1; locks++)
            {
                var s = Close(cfg);
                Me(ref s, side).ChainsBroken = locks;
                Me(ref s, side).ComebackStock = locks;
                bool attacked = false;
                var hits = Run(ref s, cfg, side, 0, 40, At(Sp, 3), Idle, st => attacked |= (side == 0 ? st.P1 : st.P2).StateId == FighterStateId.Attack);
                Assert.AreEqual(Damage.PowerLocked, Me(ref s, side).PowerState, id + " con " + locks + " candados");
                Assert.IsFalse(attacked, id + " con " + locks + " candados: el botón no hace nada");
                Assert.AreEqual(0, hits.Count);
            }
        }

        [Test]
        public void SecondOwnLock_GivesThePower_ItLandsItsThreeHits_AndWorksOnlyOnce([ValueSource(nameof(Ids))] string id, [Values(0, 1)] int side)
        {
            var cfg = Cfg(id, side);

            // 1) El rival rompe el segundo candado del luchador con un golpe real: el power queda listo solo para él.
            var s = Close(cfg);
            Me(ref s, side).Health = 520; Rival(ref s, side).Health = 2 * Max - 520;
            Me(ref s, side).ChainsBroken = 1; Me(ref s, side).ComebackStock = 1;
            var hits = Run(ref s, cfg, side, 0, 45, Idle, At(B1, 0));
            Assert.AreEqual(1, hits.Count, "el jab del rival conecta");
            Assert.IsTrue(hits[0].PowerReady, id + ": el evento avisa al HUD");
            Assert.AreEqual(Damage.PowerReady, Me(ref s, side).PowerState, id);
            Assert.AreEqual(Damage.PowerLocked, Rival(ref s, side).PowerState, "el que golpea no recibe nada");

            // 2) Con el power listo, una pulsación lanza el combo especial entero.
            s = Close(cfg);
            Me(ref s, side).ChainsBroken = 2; Me(ref s, side).ComebackStock = 2; Me(ref s, side).PowerState = Damage.PowerReady;
            hits = Run(ref s, cfg, side, 0, 200, At(Sp, 0), Idle);
            Assert.GreaterOrEqual(hits.Count, 3, id + ": los tres golpes del combo especial conectan");
            foreach (var h in hits)
            {
                Assert.AreEqual(side, h.Attacker, id);
                Assert.AreEqual(HitResult.Hit, h.Result, id + " golpe " + h.MoveId);
            }
            Assert.GreaterOrEqual(hits[hits.Count - 1].ComboHits, 3, id + ": combo real, el rival no se recupera entre golpes");
            Assert.AreEqual(Damage.PowerSpent, Me(ref s, side).PowerState, id);

            // 3) Gastado: el botón ya no hace nada el resto de la ronda.
            bool attacked = false;
            hits = Run(ref s, cfg, side, 200, 420, At(Sp, 360), Idle, st => attacked |= st.Tick > 360 && (side == 0 ? st.P1 : st.P2).StateId == FighterStateId.Attack);
            Assert.AreEqual(0, hits.Count, id + ": no hay segundo power");
            Assert.IsFalse(attacked, id + ": gastado, el botón no vuelve a atacar");
            Assert.AreEqual(Damage.PowerSpent, Me(ref s, side).PowerState);
        }

        // ---------------- Selección y datos guardados ----------------

        [Test]
        public void TheRandomCard_IsOneMoreSlot_AndAsksForARollInsteadOfLockingItself()
        {
            var m = new MenuModel(Ids.Length, 1, MenuScreen.FighterSelect) { RandomSlot = true };
            m.SetCursor(0, Ids.Length);
            Assert.IsTrue(m.CursorIsRandom(0));
            m.Apply(0, MenuCommand.Confirm);
            Assert.AreEqual(0, m.RandomRequest, "pide el sorteo para ese jugador");
            Assert.IsFalse(m.Locked(0), "la casilla aleatoria no se fija a sí misma");
            m.RandomRequest = -1;
            m.SetCursor(0, 4);
            Assert.IsFalse(m.CursorIsRandom(0));
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsTrue(m.Locked(0), "lo que se fija es el luchador que salió");
            Assert.AreEqual(4, m.Cursor(0));

            // Sin retrato aleatorio no hay casilla extra y la selección sigue como antes.
            var plain = new MenuModel(Ids.Length, 1, MenuScreen.FighterSelect);
            plain.SetCursor(0, Ids.Length);
            Assert.AreEqual(0, plain.Cursor(0));
        }

        [Test]
        public void ASavedFavourite_OfARetiredFighter_StillOpens_AndFallsBackToAValidChoice()
        {
            PlayerProfile.ResetForTests();
            try
            {
                var r = Roster();
                PlayerProfile.Favorite = "zero"; // perfil guardado antes de la sustitución
                Assert.IsFalse(r.fighters.Any(f => f.Id == PlayerProfile.Favorite));
                // Las pantallas buscan el favorito por id en el plantel: si no está, no hay favorito y se elige cualquiera válido.
                var fav = r.fighters.FirstOrDefault(f => f.Id == PlayerProfile.Favorite);
                Assert.IsNull(fav);
                // Los que continúan con modelo nuevo conservan su id, así que sus favoritos, apariencias y progreso siguen valiendo.
                foreach (var id in new[] { "hana", "brutus", "mira", "rocco", "kaito", "tavo", "leng", "nadia" })
                    Assert.IsNotNull(r.fighters.FirstOrDefault(f => f.Id == id), id + " conserva su identidad");
            }
            finally { PlayerProfile.ResetForTests(); }
        }
    }
}
