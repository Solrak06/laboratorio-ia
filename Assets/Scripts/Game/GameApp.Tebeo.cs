// El tebeo: paginas a pantalla completa que explican con vinetas una leccion, un personaje, como funciona todo y que se ha aprendido.
// Van en la capa de ventanas (Esc las cierra). Se mueve una sola vineta cada vez, en el orden en que se leen.
using System;
using System.Collections.Generic;
using System.Linq;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        bool HayTebeo => modalLayer.childCount > 0 && modalLayer[0].ClassListContains("tb");
        static string Al(CharacterKind k) => k == CharacterKind.Cubo ? "al cubo" : k == CharacterKind.Rata ? "a la rata" : k == CharacterKind.Persona ? "a la persona" : "al coche";
        static string Con(CharacterKind k) => k == CharacterKind.Cubo ? "el cubo" : k == CharacterKind.Rata ? "la rata" : k == CharacterKind.Persona ? "la persona" : "el coche";
        static Color ColorPapel() => Settings.DarkMode ? Tinta.C(0x1C2320) : Tinta.Papel;

        /// Cabecera (numero, titulo y una frase), hueco para lo que toque y pie con botones.
        VisualElement Pagina(string num, string titulo, string sub, out VisualElement cab, out VisualElement centro, out VisualElement pie)
        {
            modalLayer.Clear(); if (tv && tv.ml != null) tv.Cursor(0, 0, ' ', false); var p = Ui.El("tb", modalLayer); p.pickingMode = PickingMode.Position; cab = Ui.El("tb-cab", p); if (num != null) Ui.Text(num, "tb-num", cab);
            var c = Ui.El("tb-tit", cab); Ui.Text(titulo, "tb-titulo", c); if (sub != null) Ui.Text(sub, "tb-sub", c); centro = Ui.El("tb-centro", p); pie = Ui.El("tb-pie", p); return p;
        }

        /// Una tira de vinetas del mismo alto que entran una detras de otra. La que se senala con el raton es la que se mueve.
        VisualElement Tira(VisualElement padre, IReadOnlyList<Escena> escenas)
        {
            var tira = Ui.El("tb-tira" + (escenas.Count < 4 ? " tb-tira-3" : ""), padre); var vs = new List<Vineta>(); int turno = -1, encima = -1;
            void Turno(int k) { if (k == turno) return; if (turno >= 0) vs[turno].Mover(false); turno = k; vs[k].Mover(true); }
            for (int i = 0; i < escenas.Count; i++)
            {
                int k = i; var v = new Vineta(escenas[i], i) { papel = ColorPapel, pickingMode = PickingMode.Position }; if (i == escenas.Count - 1) v.AddToClassList("tb-ultima"); tira.Add(v); vs.Add(v);
                v.Vuelta = () => { if (encima != k && escenas.Count > 1) Turno((k + 1) % escenas.Count); }; v.RegisterCallback<PointerEnterEvent>(_ => { encima = k; Turno(k); }); v.RegisterCallback<PointerLeaveEvent>(_ => { if (encima == k) encima = -1; });
                if (!Vineta.Quietas) { v.AddToClassList("tb-entra"); v.schedule.Execute(() => v.RemoveFromClassList("tb-entra")).StartingIn(60 + i * 240); }
            }
            vs[0].schedule.Execute(() => { if (turno < 0) Turno(0); }).StartingIn(300);
            tira.RegisterCallback<GeometryChangedEvent>(e =>
            {   // rotulos igual de altos y dibujos que no pasan de cuadrados, sea como sea la ventana
                float w = (tira.contentRect.width - 18 * (escenas.Count - 1)) / escenas.Count; if (!(w > 60)) return; float r = 0; foreach (var v in vs) r = Mathf.Max(r, v.Rotulo.layout.height); if (r < 10) return;
                foreach (var v in vs) if (Mathf.Abs(v.Rotulo.layout.height - r) > .6f) v.Rotulo.style.minHeight = r; tira.style.maxHeight = w / .98f + r;
            });
            return tira;
        }
        static void Dato(VisualElement f, string t, string x) { var d = Ui.El("tb-dato", f); Ui.Text(t, "tb-dato-t", d); Ui.Text(x, "tb-dato-x", d); }

        // ---------------------------------------------------------------- lecciones
        static Reto Siguiente() => Retos.Todos.FirstOrDefault(r => !TallerStore.Terminada(r.id));
        static int Numero(Reto r) => Retos.Todos.FindIndex(x => x.id == r.id) + 1;

        /// Abre la leccion con su historieta delante: el escenario ya esta puesto detras.
        void AbrirLeccion(Reto r) { AbrirTaller(r.mapa.Copia(), r, true); TebeoLeccion(r); }

        void TebeoLeccion(Reto r)
        {
            Pagina(Numero(r).ToString(), r.mapa.nombre, r.pregunta, out var cab, out var centro, out var pie).name = "tebeo-leccion"; Tira(centro, Historietas.Lecciones[r.id]);
            bool ya = tEnt != null || tFotos.Count > 1; Boton(ya ? "Seguir" : $"Entrenar {Al(tMapa.quien)}", "play", () => { CloseModal(); if (tConstruir) Modo(false); if (!ya) AlternarEntreno(); }, "tl-btn-grande", pie);
            if (!ya) Boton("Mirar antes el escenario", null, CloseModal, "tl-btn-linea", pie); Ui.El("fill", pie); Boton("Volver al inicio", null, ShowMenu, "tl-btn-llano", pie);
        }

        /// El final de una leccion: que ha pasado con numeros, que idea hay detras y donde ocurre eso de verdad.
        void TebeoFinal(Reto r)
        {
            bool primera = !TallerStore.Terminada(r.id); TallerStore.Terminar(r.id); sfx.Pop(); int n = Numero(r); var p = Pagina(n.ToString(), "Qué has aprendido", null, out var cab, out var centro, out var pie); p.name = "tebeo-final";
            var f = Ui.El("tb-final", centro); var v = new Vineta(Historietas.Final(tMapa.quien, tRes), n) { papel = ColorPapel }; v.AddToClassList("tb-final-v"); f.Add(v); v.schedule.Execute(() => v.Mover(true)).StartingIn(200);
            var d = Ui.El("tb-final-d", f); Ui.Text(r.aprendido, "tb-idea", d); int mx = Mathf.Max(1, Mathf.Max(tBase, tAhora));
            void Barra(string t, int k, string x, string cls) { var b = Ui.El("tb-barra", d); Ui.Text(t, "tb-barra-t", b); var via = Ui.El("tb-barra-v", b); var c = Ui.El("tb-barra-c " + cls, via); c.style.width = Length.Percent(Mathf.Max(1.5f, 62f * k / mx)); Ui.Text(x, "tb-barra-x", via); }
            if (tBase > 0 && tRes > 0) { Barra("Al principio", tBase, Narrador.Num(tBase) + " prácticas", ""); string dif = Narrador.Diferencia(tMapa, tAntesMapa ?? r.mapa); Barra(dif.Contains(" más") ? "Con el cambio" : Mayus(dif), tAhora, tRes == 4 ? $"{Narrador.Num(tAhora)} y no lo consigue" : Narrador.Num(tAhora) + " prácticas", "tb-barra-si"); Ui.Text(Suerte(r), "tb-nota", d); }
            Ui.Text("En la vida real", "tb-dato-t tb-real", d); Ui.Text(r.real, "tb-dato-x", d);
            var sig = Retos.Todos.Skip(n).FirstOrDefault(x => !TallerStore.Terminada(x.id)) ?? Siguiente();
            if (sig != null) Boton($"Lección {Numero(sig)}: {sig.mapa.nombre}", "play", () => AbrirLeccion(sig), "tl-btn-grande", pie); else Boton("Crear mi escenario", "mas", ElegirPlantilla, "tl-btn-grande", pie);
            Boton("Seguir probando aquí", null, CloseModal, "tl-btn-linea", pie); Ui.El("fill", pie); int hechas = Retos.Todos.Count(x => TallerStore.Terminada(x.id)); Ui.Text(hechas == Retos.Todos.Count ? "Has terminado las 8 lecciones." : $"{hechas} de {Retos.Todos.Count} lecciones", "tb-cuenta", pie);
        }
        /// Entrenar tiene azar: dice si lo que ha salido es lo de siempre o ha sido suerte. Solo si ha probado justo lo que proponia la leccion.
        string Suerte(Reto r)
        {
            var m = r.mapa.Copia(); r.cambio(m); if (tVoto == 0 || r.normal == null || Narrador.Diferencia(tMapa, m) != "igual que ahora" || tMapa.celdas != m.celdas) return "Cada intento es distinto: si lo repites, los números cambian un poco. La suerte también cuenta.";
            return tRes == r.espera || tRes == 4 && r.normal.EndsWith("no conseguirlo") ? $"Es lo normal: {r.normal}." : $"Esta vez ha sido la suerte: {r.normal}. Repítelo y verás.";
        }
        static string Mayus(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;

        // ---------------------------------------------------------------- personajes
        /// Datos comprobados: lo que se le da bien y lo que le cuesta sale de medir a los cuatro cuatro veces en cada leccion (work/medidas-personajes.txt).
        static readonly Dictionary<CharacterKind, (string titulo, string sub, string nombre, string bien, string mal, string uso)> Fichas = new Dictionary<CharacterKind, (string, string, string, string, string, string)>
        {
            [CharacterKind.Cubo] = ("El cubo tiene neuronas", "Practica, compara y refuerza las conexiones que acertaron.", "PPO: ajusta una red de neuronas poco a poco", "Ser regular: dominó las 8 lecciones siempre y ganó en 3.", "Los caminos largos: en Pasillos necesitó 472 prácticas; la rata, 72.", "Enseñar a andar a robots y a jugar a videojuegos."),
            [CharacterKind.Rata] = ("La rata lleva un cuaderno", "Practica, apunta el premio y la próxima vez lo consulta.", "Q-learning: una tabla de situaciones y movimientos", "Los caminos: en El laberinto le bastaron 44 prácticas.", "Elegir entre premios: en La tentación tardó entre 144 y 1.944.", "De esta idea salió la IA que aprendió a jugar a los juegos de Atari."),
            [CharacterKind.Persona] = ("La persona aprende en grupo", "Salen 16, se eligen las 4 mejores y las siguientes las imitan.", "Método de entropía cruzada", "Lo que está quieto: en El muro le bastan unas 500 prácticas.", "Lo que se mueve: en La ronda falló 2 de 4 veces.", "Buscar los mejores ajustes de un programa. Así se logró una IA muy buena al Tetris."),
            [CharacterKind.Coche] = ("El coche evoluciona", "Corren 30, los 9 mejores tienen hijos y vuelta a empezar.", "Algoritmo genético", "Practicar deprisa: hace miles de carreras por segundo.", "Esquivar: en La ronda solo lo logró 1 de 4 veces.", "Diseñar piezas. La NASA sacó así la forma de una antena para sus satélites."),
        };

        void TebeoPersonaje(CharacterKind k)
        {
            var fi = Fichas[k]; Pagina(null, fi.titulo, fi.sub, out var cab, out var centro, out var pie).name = "tebeo-personaje"; Quienes(cab, k);
            Tira(centro, Historietas.DeQuien(k)); var f = Ui.El("tb-datos", centro); Dato(f, "Su nombre de verdad", fi.nombre); Dato(f, "Se le da bien", fi.bien); Dato(f, "Le cuesta", fi.mal); Dato(f, "Para qué se usa", fi.uso);
            bool taller = screen == Screen.Taller && tMapa != null; if (taller && tMapa.quien == k) Boton("Entendido", null, CloseModal, "tl-btn-grande", pie);
            else Boton($"Probar con {Con(k)}", "play", () => { CloseModal(); if (taller) { if (tConstruir) Modo(false); Experimento(m => m.quien = k); if (tEnt == null || !tEnt.Activo) AlternarEntreno(); } else { var r = Retos.Todos[1]; var m = r.mapa.Copia(); m.quien = k; AbrirTaller(m, r, true); AlternarEntreno(); } }, "tl-btn-grande", pie);
            if (!taller || tMapa.quien != k) Boton("Cerrar", null, CloseModal, "tl-btn-linea", pie);
        }
        void Quienes(VisualElement cab, CharacterKind? k)
        {
            Ui.El("fill", cab); var g = Ui.El("tb-quienes", cab); foreach (var a in Aprendices) { var q = a.k; Boton(a.n, null, () => TebeoPersonaje(q), q == k ? "tl-on" : "", g); } Boton("Cara a cara", null, TebeoComparar, k == null ? "tl-on" : "", g);
        }

        /// Practicas hasta dominar cada leccion (mediana de 4 pruebas, cortadas en 12.000). Orden: cubo, rata, persona, coche. Negativo: al menos la mitad de las veces no lo consiguio.
        static readonly Dictionary<string, int[]> Medidas = new Dictionary<string, int[]>
        {
            ["primeros-pasos"] = new[] { 64, 36, 480, 900 }, ["el-muro"] = new[] { 128, 276, 496, 1140 }, ["pasillos"] = new[] { 472, 72, 1056, 3780 }, ["suelo-de-lava"] = new[] { 176, 340, 592, 2430 },
            ["la-tentacion"] = new[] { 104, 676, 464, 1290 }, ["la-ronda"] = new[] { 576, 376, -2, -3 }, ["luz-roja"] = new[] { 168, 104, 2944, 8955 }, ["laberinto"] = new[] { 312, 44, 1472, 2520 },
        };

        /// Los cuatro en las ocho lecciones. Cada numero se puede pulsar para verlo en marcha.
        void TebeoComparar()
        {
            Pagina(null, "Ninguno gana siempre", "Prácticas hasta dominar cada lección: cuantas menos, mejor. Pulsa una para verla en marcha.", out var cab, out var centro, out var pie).name = "tebeo-comparar"; Quienes(cab, null);
            var t = Ui.El("tb-tabla", centro); var h = Ui.El("tb-fila tb-fila-h", t); Ui.El("tb-fila-t", h); foreach (var a in Aprendices) { var c = Ui.El("tb-celda", h); c.Add(new Retrato(a.k)); Ui.Text(a.n, "tb-celda-n", c); }
            foreach (var r in Retos.Todos)
            {
                var m = Medidas[r.id]; int menos = m.Where(x => x > 0).Min(), mas = m.Max(); var f = Ui.El("tb-fila", t); var tx = Ui.El("tb-fila-t", f); Ui.Text($"{Numero(r)}. {r.mapa.nombre}", "tb-fila-n", tx);
                for (int i = 0; i < 4; i++)
                {
                    int v = m[i]; var k = Aprendices[i].k; var b = Boton(null, null, () => { CloseModal(); var n = r.mapa.Copia(); n.quien = k; AbrirTaller(n, r, true); AlternarEntreno(); }, "tb-celda tb-celda-b" + (v == menos ? " tb-gana" : ""), f);
                    Ui.Text(v > 0 ? Narrador.Num(v) : $"falla {-v} de 4", "tb-celda-x", b).pickingMode = PickingMode.Ignore; var via = Ui.El("tb-celda-v", b); via.pickingMode = PickingMode.Ignore; var ba = Ui.El("tb-celda-c" + (v < 0 ? " tb-falla" : ""), via); ba.pickingMode = PickingMode.Ignore; ba.style.width = Length.Percent(v < 0 ? 100 : Mathf.Max(2, 100f * v / (m.Any(x => x < 0) ? 12000 : mas)));
                }
            }
            Ui.Text("Medido en este programa: 4 pruebas por casilla y el valor central. En las tuyas cambiará un poco.", "tb-nota", centro);
            var s = Siguiente(); if (screen == Screen.Menu && s != null) Boton($"Empezar la lección {Numero(s)}", "play", () => AbrirLeccion(s), "tl-btn-grande", pie); else Boton("Entendido", null, CloseModal, "tl-btn-grande", pie); if (screen == Screen.Menu) Boton("Cerrar", null, CloseModal, "tl-btn-linea", pie);
        }

        // ---------------------------------------------------------------- como funciona
        void TebeoComo()
        {
            Pagina(null, "Cómo aprende una IA", "Aquí pasa de verdad: no hay nada grabado ni preparado.", out var cab, out var centro, out var pie).name = "tebeo-como"; Tira(centro, Historietas.ComoFunciona);
            var f = Ui.El("tb-datos", centro); Dato(f, "Práctica", "Un intento de llegar a la meta. Hace cientos en unos segundos."); Dato(f, "Examen", "10 intentos seguidos para ver cuántas veces llega. Es la línea naranja."); Dato(f, "Lo domina", "Tres exámenes seguidos con un fallo como mucho."); Dato(f, "Atajos", "Espacio: entrenar o parar. Ctrl+Z: deshacer. Botón derecho: girar la vista.");
            var s = Siguiente(); if (screen == Screen.Menu && s != null) Boton($"Empezar la lección {Numero(s)}", "play", () => AbrirLeccion(s), "tl-btn-grande", pie); else Boton("Entendido", null, CloseModal, "tl-btn-grande", pie);
            Boton("Conoce a los cuatro personajes", null, () => TebeoPersonaje(CharacterKind.Cubo), "tl-btn-linea", pie);
        }

        // ---------------------------------------------------------------- plantillas
        void ElegirPlantilla()
        {
            Pagina(null, "¿Con qué empiezas?", "Elige un dibujo y cámbialo como quieras. No se puede romper nada.", out var cab, out var centro, out var pie).name = "tebeo-plantillas"; var sv = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; sv.AddToClassList("tl-scroll"); centro.Add(sv); var g = Ui.El("tl-plantillas", sv);
            void P(Mapa m, string idea, Func<Mapa> dame) { var b = new Button(() => { sfx.Click(); var n = dame(); n.id = TallerStore.NuevoId(); if (n.nombre == "En blanco") n.nombre = "Mi escenario"; AbrirTaller(n, null, false); }); b.AddToClassList("tl-plantilla"); g.Add(b); var v = new Vineta(Historietas.Plantilla[m.nombre], g.childCount, false) { papel = ColorPapel }; b.Add(v); var pega = Ui.El("tl-pegado", b); pega.pickingMode = PickingMode.Ignore; pega.Add(new MiniMapa(m, .2f)); b.RegisterCallback<PointerEnterEvent>(_ => v.Mover(true)); b.RegisterCallback<PointerLeaveEvent>(_ => v.Mover(false)); Ui.Text(m.nombre, "tl-tablero-t", b).pickingMode = PickingMode.Ignore; Ui.Text(idea, "tl-tablero-s", b).pickingMode = PickingMode.Ignore; }
            foreach (var r in Retos.Plantillas) { var m = r.mapa; P(m, r.idea, m.Copia); } var l = Mapa.Laberinto(13, 9, 11); l.nombre = "Laberinto al azar"; P(l, "Cada vez sale uno distinto.", () => { var n = Mapa.Laberinto(13, 9, UnityEngine.Random.Range(1, 1 << 30)); n.nombre = "Mi laberinto"; return n; });
            Boton("Volver", "atras", () => { if (screen == Screen.Menu || tMapa == null) CloseModal(); else ShowMenu(); }, "tl-btn-linea", pie);
        }
    }
}
