// Pantalla de inicio: a la izquierda, lo siguiente que hacer; a la derecha, sobre el tapete, las historietas, tus escenarios y los personajes.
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
        ScrollView iniRollo; VisualElement iniMios;
        void Inicio()
        {
            screen = Screen.Menu; ClearScreen(); var r = Ui.El("tl tl-inicio", screenLayer); var sig = Siguiente(); int hechas = Retos.Todos.Count(x => TallerStore.Terminada(x.id)); var mios = TallerStore.Listar();
            var izq = Ui.El("tl-in-izq", r); Ui.Text("Laboratorio IA", "tl-marca", izq);
            Ui.Text("<line-height=86%>Dibuja un circuito y mira cómo aprende.", "tl-titular", izq);
            Ui.Text("Suelta a alguien que no sabe nada. Se equivocará cientos de veces en unos segundos, y al final llegará.", "tl-texto", izq);
            // una sola cosa que hacer: la siguiente leccion; con las ocho terminadas, crear
            var crear = new Action(ElegirPlantilla); if (sig != null) { Boton(hechas == 0 ? "Empezar la lección 1" : $"Seguir: lección {Numero(sig)}", "play", () => AbrirLeccion(sig), "tl-btn-grande", izq).name = "seguir"; Boton("Crear mi escenario", "mas", crear, "tl-btn-linea", izq).name = "crear"; }
            else Boton("Crear mi escenario", "mas", crear, "tl-btn-grande", izq).name = "crear";
            copiado = EscenarioCopiado(); if (copiado != null) { var m = copiado; Boton($"Abrir «{m.nombre}», el que has copiado", null, () => { m.id = TallerStore.NuevoId(); TallerStore.Guardar(m, null, false); AbrirTaller(m, null, true); }, "tl-btn-linea", izq); }
            Ui.El("fill", izq);
            var pie = Ui.El("tl-in-pie", izq); Enlace("Cómo aprende una IA", TebeoComo, pie, null); if (mios.Count > 0) Enlace($"Tus escenarios ({mios.Count})", () => iniRollo.ScrollTo(iniMios), pie, null);
            Enlace("Arena y combates", () => ShowScenes("versus"), pie, "Sumo, fútbol, boxeo, tanques… con cerebros que aprenden."); if (VideosRoot() != null) Enlace("Vídeos", ShowVideos, pie, "Los vídeos hechos con el laboratorio.");   // solo donde esté la carpeta videos/
            Enlace("Cerebros guardados", ShowBrains, pie, "Los cerebros de la arena y del laboratorio anterior."); if (Store.HayAntiguos) Enlace("Experimentos antiguos", ShowMyExperiments, pie, "Lo que guardaste con la versión anterior.");
            Enlace("Ajustes", AjustesSencillos, pie, null); Enlace("Salir", () => Application.Quit(), pie, null);

            var der = Ui.El("tl-in-der", r); der.generateVisualContent += Cuadricula; var sv = iniRollo = new ScrollView(ScrollViewMode.Vertical); sv.AddToClassList("tl-scroll"); sv.verticalScrollerVisibility = ScrollerVisibility.Auto; sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden; der.Add(sv); var cs = sv.contentContainer.style; cs.paddingLeft = 40; cs.paddingRight = 28; cs.paddingTop = 38; cs.paddingBottom = 20;
            Ui.Text("Aprende con 8 historietas", "tl-in-h", sv); Ui.Text(hechas == 0 ? "Cada una plantea una pregunta. La respuesta la descubres probando." : hechas < Retos.Todos.Count ? $"Llevas {hechas} de {Retos.Todos.Count}." : "Las has terminado todas. Puedes repetir la que quieras.", "tl-in-p", sv);
            var g = Ui.El("tl-portadas", sv); int n = 1; foreach (var t in Retos.Todos) { Portada(g, Historietas.Portada(t.id), n - 1, $"{n}. {t.mapa.nombre}", t.pregunta, TallerStore.Terminada(t.id) ? "Hecha" : t == sig ? hechas == 0 ? "Empieza aquí" : "Te toca" : null, () => AbrirLeccion(t)); n++; }
            iniMios = null; if (mios.Count > 0) { iniMios = Ui.Text("Tus escenarios", "tl-in-h", sv); var f = Ui.El("tl-tableros", sv); foreach (var m in mios) Tablero(f, m, m.nombre, m.record > 0 ? $"Dominado en {Narrador.Num(m.record)} prácticas" : "Sin dominar"); }
            Ui.Text("Conoce a los cuatro", "tl-in-h", sv); Ui.Text("Cada uno aprende de una forma distinta, y las cuatro se usan de verdad.", "tl-in-p", sv);
            var c = Ui.El("tl-portadas", sv); n = 0; foreach (var a in Aprendices) { var k = a.k; Portada(c, Historietas.Ficha(k), n++, Fichas[k].titulo, a.corto, null, () => TebeoPersonaje(k)); }
            Boton("Ver quién gana en cada lección", null, TebeoComparar, "tl-btn-linea tl-in-comparar", sv);
        }

        /// Una portada: dibujo quieto que se mueve al senalarla. Asi el inicio no gasta nada mientras nadie lo toca.
        void Portada(VisualElement padre, Escena e, int forma, string titulo, string sub, string sello, Action abre)
        {
            var b = new Button(() => { sfx.Click(); abre(); }); b.AddToClassList("tl-portada"); padre.Add(b); var v = new Vineta(e, forma, false) { papel = () => Tinta.Tapete }; b.Add(v);
            if (sello != null) { var s = Ui.Text(sello, "tl-sello" + (sello == "Hecha" ? " tl-sello-ok" : ""), b); s.pickingMode = PickingMode.Ignore; } Ui.Text(titulo, "tl-tablero-t", b).pickingMode = PickingMode.Ignore; Ui.Text(sub, "tl-tablero-s", b).pickingMode = PickingMode.Ignore;
            b.RegisterCallback<PointerEnterEvent>(_ => v.Mover(true)); b.RegisterCallback<PointerLeaveEvent>(_ => v.Mover(false)); b.RegisterCallback<FocusInEvent>(_ => { if (root.ClassListContains("teclado")) v.Mover(true); }); b.RegisterCallback<FocusOutEvent>(_ => v.Mover(false));
        }

        /// Si en el portapapeles hay un escenario de otra persona, el inicio ofrece abrirlo. Si no, no sale nada.
        Mapa copiado; static string portaPrueba;   // las comprobaciones automaticas usan uno falso para no tocar el de verdad
        static string Portapapeles { get => portaPrueba ?? GUIUtility.systemCopyBuffer; set { if (portaPrueba != null) portaPrueba = value; else GUIUtility.systemCopyBuffer = value; } }
        static Mapa EscenarioCopiado() { var m = Codigo.Leer(Portapapeles); if (m == null) return null; var c = Codigo.De(m); return TallerStore.Listar().Any(x => Codigo.De(x) == c) ? null : m; }
        void OnApplicationFocus(bool si) { if (!si || screen != Screen.Menu || root == null || modalLayer == null || modalLayer.childCount > 0) return; var m = EscenarioCopiado(); if ((m == null ? "" : Codigo.De(m)) != (copiado == null ? "" : Codigo.De(copiado))) Inicio(); }

        static void Cuadricula(MeshGenerationContext c)
        {
            var p = c.painter2D; var r = c.visualElement.contentRect; p.strokeColor = Tinta.A(Tinta.Linea, .28f); p.lineWidth = 1; p.BeginPath();
            for (float x = 32; x < r.width; x += 32) { p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); } for (float y = 32; y < r.height; y += 32) { p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); } p.Stroke();
        }

        void Tablero(VisualElement padre, Mapa m, string titulo, string sub)
        {
            var b = new Button(() => { sfx.Click(); AbrirTaller(m, null, true); }); b.AddToClassList("tl-tablero"); padre.Add(b); b.Add(new MiniMapa(m)); Ui.Text(titulo, "tl-tablero-t", b).pickingMode = PickingMode.Ignore; var s = Ui.Text(sub, "tl-tablero-s", b); s.pickingMode = PickingMode.Ignore; if (m.record > 0) s.AddToClassList("tl-dominado");
            var x = new Button(); x.text = "Borrar"; x.AddToClassList("tl-tablero-x"); b.Add(x);
            x.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); Confirm("Borrar escenario", $"Se borrará «{m.nombre}» y lo que aprendió su cerebro. No se puede deshacer.", () => { TallerStore.Borrar(m.id); CloseModal(); Inicio(); }); });
        }

        // ---------------------------------------------------------------- piezas comunes
        Button Boton(string texto, string signo, Action a, string cls, VisualElement padre)
        {
            Button b = null; b = new Button(() => { sfx.Click(); if (!root.ClassListContains("teclado")) b.Blur(); a(); }); foreach (var c in ("tl-btn " + cls).Split(' ')) if (c != "") b.AddToClassList(c);
            if (signo != null) b.Add(new Signo(signo)); if (texto != null) { var l = Ui.Text(texto, "tl-btn-tx", b); l.pickingMode = PickingMode.Ignore; } padre?.Add(b); return b;
        }
        void Enlace(string t, Action a, VisualElement padre, string pista) { var b = Boton(t, null, a, "tl-enlace", padre); if (pista != null) Ui.Hint(b, hintLayer, pista); }

        void AjustesSencillos()
        {
            var m = Modal("Ajustes"); m.AddToClassList("tl-ajustes");
            void Fila(string n, VisualElement c) { var f = Ui.El("tl-fila", m); Ui.Text(n, "tl-fila-n", f); f.Add(c); }
            void Nivel(string n, float v, Action<float> a) { var d = new Deslizador(v); d.Cambia += a; d.Suelta += _ => sfx.Click(); d.Q(className: "tl-desl-marca").style.display = DisplayStyle.None; Fila(n, d); }
            void Opciones(string n, string[] ops, int sel, Action<int> a)
            { var g = Ui.El("tl-seg"); var bs = new List<Button>(); for (int i = 0; i < ops.Length; i++) { int k = i; bs.Add(Boton(ops[i], null, () => { a(k); for (int q = 0; q < bs.Count; q++) bs[q].EnableInClassList("tl-on", q == k); }, "tl-seg-b" + (i == sel ? " tl-on" : ""), g)); } Fila(n, g); }
            Nivel("Volumen", Settings.MasterVolume, v => Settings.MasterVolume = v); Opciones("Efectos", new[] { "No", "Sí" }, Settings.Sfx ? 1 : 0, i => Settings.Sfx = i == 1);
            Opciones("Música", new[] { "No", "Sí" }, Settings.Music ? 1 : 0, i => Settings.Music = i == 1); Nivel("Volumen de la música", Settings.MusicVolume, v => Settings.MusicVolume = v);
            Opciones("Pantalla completa", new[] { "No", "Sí" }, Settings.Fullscreen ? 1 : 0, i => { Settings.Fullscreen = i == 1; Settings.ApplyDisplay(); });
            Opciones("Aspecto", new[] { "Claro", "Oscuro" }, Settings.DarkMode ? 1 : 0, i => { Settings.DarkMode = i == 1; ApplyTheme(); });
            Opciones("Animaciones", new[] { "No", "Sí" }, Settings.Animaciones ? 1 : 0, i => { Settings.Animaciones = i == 1; Vineta.Quietas = i == 0; });
            Opciones("Gráficos", new[] { "Ligeros", "Normales", "Altos" }, Settings.Calidad, i => { Settings.Calidad = i; AplicarCalidad(); });
            Ui.Text("«Ligeros» gasta menos batería y va mejor en portátiles sin tarjeta gráfica.", "tl-nota", m);
            Boton("Ajustes de la arena y del laboratorio anterior", null, ShowSettings, "tl-enlace", m);
        }
    }
}
