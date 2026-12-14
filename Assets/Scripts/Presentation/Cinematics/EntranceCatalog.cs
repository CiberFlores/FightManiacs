using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Guiones de entrada de los 10 luchadores (20 s cada uno). Cada uno sigue su arte marcial: llegada con su actitud, el ritual
    /// propio (saludo de karate, Wai Khru del Muay Thai, Siu Nim Tao del Wing Chun, ginga de capoeira…), una demostración con sus
    /// golpes reales del arte (ids de sus MoveData) rematada a cámara lenta, y la pose final con el rótulo. Las técnicas que no son
    /// del arte (cabezazos, golpes de palma genéricos) no salen en la presentación.
    /// </summary>
    public static class EntranceCatalog
    {
        static readonly Dictionary<string, EntranceScript> _scripts = new Dictionary<string, EntranceScript>();

        public static IEnumerable<string> Ids => new[] { "rocco", "kaito", "brutus", "mira", "dagan", "leng", "tavo", "nadia", "hana", "alison", "joel", "angel" };

        public static EntranceScript For(string fighterId)
        {
            fighterId = fighterId ?? "";
            if (_scripts.TryGetValue(fighterId, out var s)) return s;
            s = Build(fighterId);
            _scripts[fighterId] = s;
            return s;
        }

        static EntranceScript Build(string id)
        {
            switch (id)
            {
                case "rocco": return Rocco();
                case "kaito": return Kaito();
                case "brutus": return Brutus();
                case "mira": return Mira();
                case "dagan": return Dagan();
                case "leng": return Leng();
                case "tavo": return Tavo();
                case "nadia": return Nadia();
                case "hana": return Hana();
                case "alison": return Alison();
                case "joel": return Joel();
                case "angel": return Angel();
                default: return Generic(id);
            }
        }

        // ---------- Planos reutilizables (ejes de escena del luchador: x = lado de la cámara, y = arriba, z = hacia el rival) ----------
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // 2026-12-12 (petición del usuario): la cámara no sube por encima del luchador ni lo graba de espaldas o solo por las
        // piernas; todos los planos lo muestran a él, a la altura del cuerpo y desde delante. Fuera la grúa alta, el plano de
        // piernas y el de por encima del hombro; el plano final ya no es un contrapicado desde el suelo.

        /// <summary>Llegada de cuerpo entero: va por delante de él mientras anda, a la altura del pecho.</summary>
        static EntranceScript Arrive(this EntranceScript s, float sec)
            => s.Cam(sec, V(1.9f, 1.25f, 3.5f), V(1.5f, 1.3f, 2.6f), V(0f, 1.0f, 0f), V(0f, 1.1f, 0f), 42f, 40f, track: 1f, linear: true);
        /// <summary>Sube de los pies al pecho mientras sigue andando.</summary>
        static EntranceScript RiseTrack(this EntranceScript s, float sec)
            => s.Cam(sec, V(2.3f, 0.9f, 2.6f), V(1.85f, 1.55f, 1.9f), V(0f, 1.0f, 0f), V(0f, 1.5f, 0f), 40f, 35f, track: 1f);
        /// <summary>Se acerca a él mientras llega, de cuerpo entero a medio cuerpo (sustituye a la grúa alta).</summary>
        static EntranceScript Approach(this EntranceScript s, float sec)
            => s.Cam(sec, V(2.6f, 1.45f, 3.6f), V(1.9f, 1.4f, 2.4f), V(0f, 1.0f, 0f), V(0f, 1.2f, 0f), 42f, 38f, track: 1f);
        /// <summary>De frente, por el lado de la mano adelantada, mientras anda (sustituye al plano desde la espalda).</summary>
        static EntranceScript Front(this EntranceScript s, float sec)
            => s.Cam(sec, V(-1.3f, 1.35f, 3.4f), V(-1.0f, 1.4f, 2.5f), V(0f, 1.1f, 0f), V(0f, 1.2f, 0f), 41f, 39f, track: 1f);
        /// <summary>Primerísimo plano de la cara (empuje lento), por el lado de la mano adelantada: la de atrás guarda la cara y la taparía.</summary>
        static EntranceScript Face(this EntranceScript s, float sec)
            => s.Cam(sec, V(-0.95f, 1.6f, 1.55f), V(-0.8f, 1.62f, 1.3f), V(0.05f, 1.48f, 0.1f), V(0.05f, 1.5f, 0.1f), 32f, 27f);
        /// <summary>Manos, pecho y cara (vendas, guantes, cinturón): medio cuerpo, sin cortar la cabeza.</summary>
        static EntranceScript Hands(this EntranceScript s, float sec)
            => s.Cam(sec, V(1.15f, 1.4f, 2.0f), V(0.95f, 1.45f, 1.7f), V(0f, 1.3f, 0.1f), V(0f, 1.38f, 0.1f), 36f, 33f);
        /// <summary>De perfil por el lado de la mano adelantada, a la altura del pecho: se lee cada golpe y, en las patadas con la
        /// pierna de atrás, se ve el pecho y no la espalda.</summary>
        static EntranceScript Profile(this EntranceScript s, float sec)
            => s.Cam(sec, V(-3.1f, 1.3f, 0.6f), V(-2.8f, 1.25f, 1.1f), V(0f, 1.15f, 0.5f), V(0f, 1.15f, 0.6f), 40f, 37f);
        /// <summary>Ángulo bajo y algo abierto para el remate a cámara lenta (cabe un giro completo).</summary>
        static EntranceScript Slow(this EntranceScript s, float sec)
            => s.Cam(sec, V(-2.1f, 0.6f, 2.0f), V(-1.8f, 0.75f, 1.65f), V(0f, 1.2f, 0.35f), V(0f, 1.25f, 0.45f), 38f, 33f);
        /// <summary>Plano heroico final: de frente, a la altura del pecho, con un acercamiento lento (se le ve entero de muslos arriba).</summary>
        static EntranceScript Hero(this EntranceScript s, float sec)
            => s.Cam(sec, V(1.0f, 1.2f, 2.5f), V(0.75f, 1.25f, 2.15f), V(0f, 1.15f, 0f), V(0f, 1.2f, 0f), 44f, 41f);

        // ---------- Guiones ----------

        /// <summary>Boxeo: llega botando, sombra con guantes, uno-dos, gancho al cuerpo, uppercut y el gancho de KO a cámara lenta.</summary>
        static EntranceScript Rocco() => new EntranceScript("rocco")
            .Walk(3.6f, 4.5f, 1.05f).Ritual(4.4f).Guard(0.3f)
            .Move(9800, 0.45f).Move(9801, 0.5f).Move(9803, 0.6f, impact: 2).Move(9804, 0.8f, impact: 2).Guard(0.35f)
            .Move(9807, 2.2f, 0.35f, impact: 3).Guard(0.4f).Move(9808, 0.7f, impact: 2).Move(9809, 0.7f, impact: 2)
            .Pose(5.0f)
            .Arrive(2.0f).RiseTrack(1.6f).Arc(2.6f, 20f, 110f, 2.4f, 2.2f, 1.5f, 1.4f, 1.35f, 34f, 32f).Face(1.8f)
            .Profile(2.65f).Slow(2.55f).Arc(1.8f, -30f, 60f, 3.2f, 3.0f, 1.2f, 1.3f, 1.15f, 40f, 38f).Hero(5.0f)
            .Cue(3.5f, EntranceCue.Stomp, 0.2f).Cue(8.0f, EntranceCue.Whoosh, 0.6f).Cue(11.0f, EntranceCue.Aura)
            .Cue(15.0f, EntranceCue.Whoosh, 0.5f).Cue(15.4f, EntranceCue.Title, 4.2f);

        /// <summary>Karate: entra sereno, saludo (rei) y kata con kiai; kizami-zuki, gyaku-zuki, mawashi-geri y tobi-geri a cámara lenta.</summary>
        static EntranceScript Kaito() => new EntranceScript("kaito")
            .Walk(3.4f, 4.5f, 0.95f).Ritual(4.6f).Guard(0.3f)
            .Move(9860, 0.45f).Move(9861, 0.5f).Move(9863, 0.85f, impact: 2).Guard(0.3f)
            .Move(9864, 2.1f, 0.4f, impact: 3).Guard(0.4f).Move(9862, 0.75f, impact: 2).Move(9865, 0.85f, impact: 2)
            .Pose(5.5f)
            .Approach(3.4f).Arc(4.6f, 30f, 150f, 2.6f, 2.4f, 1.4f, 1.35f, 1.2f, 36f, 32f).Profile(2.4f).Slow(2.1f)
            .Arc(2.0f, -40f, 40f, 3.0f, 2.9f, 1.1f, 1.2f, 1.0f, 40f, 38f).Face(1.5f).Hero(4.0f)
            .Cue(3.2f, EntranceCue.Stomp, 0.15f).Cue(8.3f, EntranceCue.Whoosh, 0.6f).Cue(10.4f, EntranceCue.Aura)
            .Cue(16.0f, EntranceCue.Title, 3.6f);

        /// <summary>Sambo (pesado): pasos que hacen temblar el suelo, se prepara como un luchador, mazazo y barrido, uppercut gigante y rugido.</summary>
        static EntranceScript Brutus() => new EntranceScript("brutus")
            .Walk(4.2f, 5.0f, 0.8f).Ritual(4.0f).Guard(0.3f)
            .Move(9760, 0.5f).Move(9761, 0.55f, impact: 2).Move(9764, 0.75f, impact: 2).Guard(0.3f) // jab, directo y patada frontal (repertorio de Tripo, 2026-12-02)
            .Move(9765, 2.3f, 0.35f, impact: 3).Guard(0.3f).Roar(2.2f)
            .Pose(4.6f)
            .Arrive(2.2f).RiseTrack(2.0f).Hands(2.0f).Arc(2.0f, 100f, 20f, 2.5f, 2.6f, 1.6f, 1.5f, 1.3f, 36f, 34f)
            .Profile(2.4f).Slow(2.3f)
            .Cam(2.5f, V(1.5f, 1.1f, 2.6f), V(1.2f, 1.2f, 2.2f), V(0f, 1.35f, 0f), V(0f, 1.4f, 0f), 38f, 32f) // rugido: de frente, no desde el suelo
            .Hero(4.6f)
            .Cue(0.9f, EntranceCue.Stomp, 0.3f).Cue(1.95f, EntranceCue.Stomp, 0.3f).Cue(3.0f, EntranceCue.Stomp, 0.35f)
            .Cue(4.1f, EntranceCue.Stomp, 0.6f).Cue(8.2f, EntranceCue.Whoosh, 0.6f).Cue(13.3f, EntranceCue.Aura)
            .Cue(13.7f, EntranceCue.Shake, 0.12f).Cue(14.3f, EntranceCue.Stomp, 1f).Cue(15.8f, EntranceCue.Title, 3.8f);

        /// <summary>Capoeira: llega en ginga, juega en la roda, encadena patadas (meia-lua, martelo), armada a cámara lenta y rasteira.</summary>
        static EntranceScript Mira() => new EntranceScript("mira")
            .Walk(3.0f, 4.0f).Ritual(5.0f)
            .Move(9962, 0.75f).Move(9963, 0.85f, impact: 2).Move(9964, 0.8f, impact: 2).Guard(0.2f)
            .Move(9967, 2.0f, 0.38f, impact: 3).Guard(0.3f).Move(9966, 0.75f, impact: 2).Guard(0.35f)
            .Pose(6.0f)
            .Arc(3.0f, 60f, 10f, 2.8f, 2.6f, 1.0f, 1.1f, 1.0f, 40f, 38f, track: 1f)
            .Arc(5.0f, 10f, 210f, 2.6f, 2.6f, 1.2f, 1.3f, 1.0f, 38f, 36f).Profile(2.6f).Slow(2.0f)
            .Cam(1.4f, V(1.8f, 1.0f, 2.3f), V(1.6f, 1.05f, 2.0f), V(0f, 0.95f, 0.2f), V(0f, 1.0f, 0.2f), 40f, 38f) // la cámara baja sola si la pose es a ras de suelo
            .Cam(1.6f, V(-1.3f, 1.1f, 1.7f), V(-1.1f, 1.15f, 1.45f), V(0f, 1.0f, 0.1f), V(0f, 1.05f, 0.1f), 36f, 31f) // esquiva baja: cara a 1 m
            .Hero(4.4f)
            .Cue(3.0f, EntranceCue.Whoosh, 0.5f).Cue(10.6f, EntranceCue.Whoosh, 0.6f).Cue(11.0f, EntranceCue.Aura)
            .Cue(15.8f, EntranceCue.Title, 3.8f);

        /// <summary>Muay Thai: Wai Khru Ram Muay (wai, brazos en alas, rodilla en alto y pisotón), jab-directo, rodilla y codo, y la
        /// patada giratoria a cámara lenta.</summary>
        static EntranceScript Dagan() => new EntranceScript("dagan")
            .Walk(3.2f, 4.5f).Ritual(5.6f).Guard(0.2f)
            .Move(401, 0.45f).Move(402, 0.5f).Move(541, 0.55f, impact: 2).Move(547, 0.65f, impact: 2).Guard(0.25f)
            .Move(406, 2.2f, 0.38f, impact: 3).Guard(0.3f).Move(408, 0.85f, impact: 2)
            .Pose(5.25f)
            .Front(1.6f).RiseTrack(1.6f).Arc(3.0f, 30f, 110f, 3.0f, 2.8f, 1.35f, 1.45f, 1.25f, 40f, 38f)
            .Cam(2.6f, V(-1.4f, 1.5f, 1.6f), V(-1.15f, 1.55f, 1.35f), V(0f, 1.4f, 0f), V(0f, 1.5f, 0f), 34f, 30f)
            .Profile(2.6f).Slow(2.2f).Arc(1.15f, -20f, 50f, 3.2f, 3.0f, 1.3f, 1.3f, 1.2f, 40f, 38f).Hero(5.25f)
            .Cue(3.2f, EntranceCue.Whoosh, 0.5f).Cue(9.0f, EntranceCue.Aura).Cue(15.2f, EntranceCue.Title, 4.3f);

        /// <summary>Wing Chun: Siu Nim Tao (Yee Jee Kim Yeung Ma, Tan/Fook/Wu Sau), Tan Da, puños en cadena y la palma explosiva a cámara lenta.</summary>
        static EntranceScript Leng() => new EntranceScript("leng")
            .Walk(3.2f, 4.0f, 0.9f).Ritual(5.3f)
            .Move(9903, 0.55f).Move(9900, 0.32f).Move(9901, 0.36f).Move(9902, 0.36f).Move(9901, 0.32f).Move(9901, 0.36f)
            .Move(9902, 0.36f).Guard(0.2f)
            .Move(9909, 1.75f, 0.33f, impact: 3).Guard(0.3f).Move(9905, 0.55f, impact: 2).Guard(0.27f)
            .Pose(5.8f)
            .Approach(3.2f).Hands(2.8f).Arc(2.5f, 120f, 60f, 2.0f, 2.0f, 1.35f, 1.35f, 1.25f, 32f, 32f).Profile(2.83f)
            .Slow(1.75f).Arc(1.12f, -30f, 30f, 3.0f, 3.0f, 1.2f, 1.2f, 1.1f, 40f, 40f).Face(1.6f).Hero(4.2f)
            .Cue(8.5f, EntranceCue.Whoosh, 0.6f).Cue(11.4f, EntranceCue.Aura).Cue(15.9f, EntranceCue.Title, 3.7f);

        /// <summary>Jiu-jitsu brasileño: se aprieta el cinturón y saluda, jab corto y palma, derribo a dos piernas a cámara lenta, llave y patada desde abajo.</summary>
        static EntranceScript Tavo() => new EntranceScript("tavo")
            .Walk(3.6f, 5.0f, 0.9f).Ritual(4.8f).Guard(0.3f)
            .Move(9880, 0.45f).Move(9881, 0.6f).Move(9883, 0.55f, impact: 2).Guard(0.3f)
            .Move(9886, 1.9f, 0.35f, impact: 3).Guard(0.4f).Move(9884, 0.75f, impact: 2).Move(9885, 0.7f, impact: 2)
            .Pose(5.65f)
            .Arrive(1.8f).RiseTrack(1.8f).Hands(2.4f).Arc(2.4f, 70f, -20f, 2.4f, 2.4f, 1.3f, 1.3f, 1.1f, 36f, 34f)
            .Profile(2.2f).Slow(1.9f)
            .Cam(1.85f, V(1.8f, 1.0f, 2.3f), V(1.6f, 1.05f, 2.0f), V(0f, 0.95f, 0.3f), V(0f, 1.0f, 0.3f), 40f, 38f)
            .Face(1.4f).Hero(4.25f)
            .Cue(5.5f, EntranceCue.Slam, 0.5f).Cue(10.6f, EntranceCue.Aura).Cue(11.9f, EntranceCue.Stomp, 0.5f)
            .Cue(15.9f, EntranceCue.Title, 3.7f);

        /// <summary>MMA: entra botando, choca los guantes, jab-directo, patada baja y a la cabeza, rodilla voladora a cámara lenta, uppercut y codo.</summary>
        static EntranceScript Nadia() => new EntranceScript("nadia")
            .Walk(3.0f, 4.5f, 1.1f).Ritual(4.6f).Guard(0.2f)
            .Move(9940, 0.37f).Move(9941, 0.5f).Move(9943, 0.75f, impact: 2).Move(9944, 0.72f, impact: 2).Guard(0.26f)
            .Move(9945, 2.05f, 0.35f, impact: 3).Guard(0.35f).Move(9946, 0.8f, impact: 2).Move(9947, 0.65f, impact: 2)
            .Pose(5.75f)
            .Front(1.5f).RiseTrack(1.5f).Arc(2.4f, 20f, 100f, 2.3f, 2.2f, 1.45f, 1.4f, 1.3f, 34f, 32f).Face(2.2f)
            .Profile(2.8f).Slow(2.05f).Arc(1.8f, -40f, 30f, 3.0f, 2.9f, 1.2f, 1.25f, 1.1f, 40f, 38f).Hero(5.75f)
            .Cue(7.8f, EntranceCue.Whoosh, 0.6f).Cue(10.4f, EntranceCue.Aura).Cue(14.7f, EntranceCue.Title, 4.9f);

        /// <summary>Taekwondo: saludo y poomsae, patada rápida, doble patada, circular y de hacha, de gancho a cámara lenta y patada voladora.</summary>
        static EntranceScript Hana() => new EntranceScript("hana")
            .Walk(2.4f, 4.0f).Ritual(5.0f)
            .Move(742, 0.5f).Move(747, 0.55f).Move(744, 0.85f, impact: 2).Move(748, 0.8f, impact: 2).Guard(0.3f)
            .Move(891, 2.3f, 0.36f, impact: 3).Guard(0.3f)
            .Beat(EntranceAnim.Move, 0.8f, V(0f, 0f, -1.4f), Vector3.zero, 1f, 745, fade: 0.08f, impact: 2).Guard(0.3f)
            .Pose(5.9f)
            .Approach(2.4f).Arc(5.0f, -30f, 110f, 2.5f, 2.4f, 1.4f, 1.35f, 1.2f, 36f, 32f).Profile(3.0f).Slow(2.3f)
            .Cam(1.4f, V(3.0f, 1.2f, 0f), V(2.8f, 1.2f, 0.6f), V(0f, 1.2f, -0.3f), V(0f, 1.2f, 0.4f), 42f, 40f, track: 1f)
            .Face(1.5f).Hero(4.4f)
            .Cue(7.4f, EntranceCue.Whoosh, 0.6f).Cue(10.4f, EntranceCue.Aura).Cue(13.0f, EntranceCue.Whoosh, 0.6f)
            .Cue(15.7f, EntranceCue.Title, 3.9f);

        // Plantel de Tripo (2026-12-02): Alison, Joel y Ángel entran con el guion de su arte y sus propios movimientos.
        static EntranceScript Alison() => new EntranceScript("alison")
            .Walk(3.2f, 4.5f, 1.05f).Ritual(4.6f).Guard(0.2f)
            .Move(9820, 0.45f).Move(9822, 0.3f).Move(9824, 0.85f, impact: 2).Move(9826, 0.55f, impact: 2).Guard(0.25f)
            .Move(9825, 2.1f, 0.36f, impact: 3).Guard(0.3f).Move(9828, 0.8f, impact: 2).Move(9827, 0.65f, impact: 2)
            .Pose(5.75f)
            .Arrive(1.6f).RiseTrack(1.6f).Arc(2.6f, 0f, 90f, 2.4f, 2.3f, 1.4f, 1.4f, 1.25f, 34f, 32f).Face(2.0f)
            .Profile(2.6f).Slow(2.1f).Arc(1.75f, -30f, 40f, 3.1f, 3.0f, 1.2f, 1.25f, 1.1f, 40f, 38f).Hero(5.75f)
            .Cue(8.0f, EntranceCue.Whoosh, 0.6f).Cue(10.4f, EntranceCue.Aura).Cue(14.6f, EntranceCue.Title, 5.0f);

        static EntranceScript Joel() => new EntranceScript("joel")
            .Walk(3.2f, 4.5f).Ritual(5.6f).Guard(0.2f)
            .Move(9920, 0.45f).Move(9926, 0.5f).Move(9923, 0.55f, impact: 2).Move(9921, 0.65f, impact: 2).Guard(0.25f)
            .Move(9924, 2.2f, 0.38f, impact: 3).Guard(0.3f).Move(9927, 0.85f, impact: 2)
            .Pose(5.25f)
            .Front(1.6f).RiseTrack(1.6f).Arc(3.0f, 30f, 110f, 3.0f, 2.8f, 1.35f, 1.45f, 1.25f, 40f, 38f)
            .Cam(2.6f, V(-1.4f, 1.5f, 1.6f), V(-1.15f, 1.55f, 1.35f), V(0f, 1.4f, 0f), V(0f, 1.5f, 0f), 34f, 30f)
            .Profile(2.6f).Slow(2.2f).Arc(1.15f, -20f, 50f, 3.2f, 3.0f, 1.3f, 1.3f, 1.2f, 40f, 38f).Hero(5.25f)
            .Cue(3.2f, EntranceCue.Whoosh, 0.5f).Cue(9.0f, EntranceCue.Aura).Cue(15.2f, EntranceCue.Title, 4.3f);

        static EntranceScript Angel() => new EntranceScript("angel")
            .Walk(3.2f, 4.5f).Ritual(5.6f).Guard(0.2f)
            .Move(9840, 0.45f).Move(9841, 0.5f).Move(9846, 0.55f, impact: 2).Move(9842, 0.65f, impact: 2).Guard(0.25f)
            .Move(9845, 2.2f, 0.38f, impact: 3).Guard(0.3f).Move(9844, 0.85f, impact: 2)
            .Pose(5.25f)
            .Front(1.6f).RiseTrack(1.6f).Arc(3.0f, 30f, 110f, 3.0f, 2.8f, 1.35f, 1.45f, 1.25f, 40f, 38f)
            .Cam(2.6f, V(-1.4f, 1.5f, 1.6f), V(-1.15f, 1.55f, 1.35f), V(0f, 1.4f, 0f), V(0f, 1.5f, 0f), 34f, 30f)
            .Profile(2.6f).Slow(2.2f).Arc(1.15f, -20f, 50f, 3.2f, 3.0f, 1.3f, 1.3f, 1.2f, 40f, 38f).Hero(5.25f)
            .Cue(3.2f, EntranceCue.Whoosh, 0.5f).Cue(9.0f, EntranceCue.Aura).Cue(15.2f, EntranceCue.Title, 4.3f);


        /// <summary>Luchador sin guion propio: llega, guardia, rugido y pose.</summary>
        static EntranceScript Generic(string id) => new EntranceScript(id)
            .Walk(4.0f, 4.5f).Guard(6.0f).Roar(3.0f).Pose(7.0f)
            .Arrive(2.0f).RiseTrack(2.0f).Arc(6.0f, 0f, 120f, 2.6f, 2.4f, 1.4f, 1.4f, 1.2f, 36f, 32f).Slow(3.0f).Hero(7.0f)
            .Cue(10.0f, EntranceCue.Aura).Cue(13.4f, EntranceCue.Title, 6.0f);
    }
}
