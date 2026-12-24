// El Taller: una sola pantalla para dibujar un escenario, entrenar y experimentar.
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
        TallerView tv; Mapa tMapa, tEntrenado, tAntesMapa; Reto tReto; Entrenador tEnt; readonly List<Foto> tFotos = new List<Foto>(); int[] tVisitas;
        bool tConstruir, tSucio, tCargado, tDominadoVisto; char tPieza = Mapa.Pared; int tVersion = -1; float tRefresco; string tFrase = "";
        readonly List<Mapa> tAtras = new List<Mapa>(), tAdelante = new List<Mapa>();
        VisualElement tPanel, tHueco, tLentes; Label tNarra, tCuenta; Button tEntrenar, tHistoria, tPrueba, tModoC, tModoE; LineaDeVida tVida; VisualElement tPieConstruir, tPieEntrenar; TextField tNombre;
        List<int> tPase; int tPaseI; float tPaseT;

        Mapa NuevoMapa() { var m = Mapa.Vacio(12, 9); m.id = TallerStore.NuevoId(); m.nombre = "Mi escenario"; return m; }

        // ---------------------------------------------------------------- entrar y salir
        void AbrirTaller(Mapa m, Reto reto, bool entrenar)
        {
            CerrarTaller(); screen = Screen.Taller; tMapa = m; tReto = reto; tAntesMapa = null; tAtras.Clear(); tAdelante.Clear(); tFotos.Clear(); tVisitas = null; tCargado = false; tSucio = false; tPase = null; tDominadoVisto = false; tProbadas.Clear(); SinResultado();
            if (view.root) Destroy(view.root.gameObject); menuAgents.Clear();
            if (!tv)
            {
                tv = new GameObject("Taller").AddComponent<TallerView>(); tv.prefab = n => prefabMap.TryGetValue(n, out var g) ? g : prefabMap["Cubo"]; tv.baseMat = tileMat; tv.lineMat = lineMat; tv.shadowMat = shadowMat; tv.lavaMat = lavaMat;
                tv.AlTerminar = AlTerminarIntento;
            }
            tv.gameObject.SetActive(true); AplicarCalidad(); cam.enabled = true; cam.backgroundColor = FondoMesa; RenderSettings.fog = false; LuzTaller();
            rig.enabled = true; rig.ambient = false; rig.userControl = true;
            if (reto == null) { var ml = new MapaListo(m); var h = TallerStore.Historia(m.id, ml); if (h != null) { tFotos.AddRange(h.Value.fotos); tVisitas = h.Value.visitas; tCargado = true; tEntrenado = m.Copia(); tDominadoVisto = h.Value.dominadoEn > 0; } }
            Pantalla(); tDentro = DentroDeSerie(); Modo(!entrenar); tv.Usar(tCargado ? tFotos[tFotos.Count - 1].pol : null, true); Encuadrar(true);
        }

        /// Guarda lo que haga falta y suelta hilos, mallas y memoria.
        void CerrarTaller()
        {
            if (tv == null || tMapa == null) return;
            tEnt?.Pausar(); GuardarTaller(); tEnt?.Dispose(); tEnt = null; tv.Quitar(); tv.gameObject.SetActive(false); tMapa = null; tFotos.Clear(); if (tVida != null) tVida.antes = null; tAntesMapa = null;
            CamaraNormal();
        }

        void GuardarTaller()
        {
            if (tMapa == null || tReto != null || !(tSucio || tEnt != null && tEnt.Practicas > 0)) return;
            bool activo = tEnt != null && tEnt.Activo; if (activo) return;   // con el hilo en marcha no se escribe: se guarda al pausar, al dominar o al salir
            try { TallerStore.Guardar(tMapa, tEnt, tCargado); tSucio = false; } catch (Exception e) { Toast("No se pudo guardar: " + e.Message); }
        }

        Color FondoMesa => Settings.DarkMode ? Tinta.C(0x121714) : Tinta.C(0xDDE3DC);
        void LuzTaller()
        {
            sun.transform.rotation = Quaternion.Euler(56, -28, 0); sun.intensity = 1.05f; sun.color = new Color(1f, .98f, .95f); sun.shadowStrength = .55f;
            RenderSettings.ambientSkyColor = new Color(.62f, .63f, .63f); RenderSettings.ambientEquatorColor = new Color(.56f, .56f, .55f); RenderSettings.ambientGroundColor = new Color(.42f, .43f, .42f);
        }

        // ---------------------------------------------------------------- interfaz
        void Pantalla()
        {
            ClearScreen(); var r = Ui.El("tl tl-taller", screenLayer); r.pickingMode = PickingMode.Ignore;
            var top = Ui.El("tl-barra", r); var volver = Boton("Inicio", "atras", ShowMenu, "tl-btn-llano", top); volver.name = "volver";
            tLeccion = Ui.Text("", "tl-lec", top); tLeccion.style.display = tReto != null ? DisplayStyle.Flex : DisplayStyle.None; if (tReto != null) tLeccion.text = "Lección " + Numero(tReto); tNombre = new TextField { value = tMapa.nombre, maxLength = 40, isDelayed = true }; tNombre.AddToClassList("tl-nombre"); if (tReto != null) tNombre.AddToClassList("tl-nombre-lec"); top.Add(tNombre); Ui.Hint(tNombre, hintLayer, "Haz clic para cambiarle el nombre.");
            tNombre.RegisterValueChangedCallback(e => { var n = e.newValue.Trim(); if (n == "") { tNombre.SetValueWithoutNotify(tMapa.nombre); return; } if (n == tMapa.nombre) return; HacerMio(); tMapa.nombre = n; tNombre.SetValueWithoutNotify(n); tSucio = true; GuardarTaller(); });
            var seg = Ui.El("tl-seg tl-modo", top); tModoC = Boton("Construir", null, () => Modo(true), "tl-seg-b", seg); tModoE = Boton("Entrenar", null, () => Modo(false), "tl-seg-b", seg);
            Ui.El("fill", top); tHistorieta = Boton("Ver la historieta", null, () => { if (tReto != null) TebeoLeccion(tReto); }, "tl-btn-llano", top); if (tReto == null) tHistorieta.style.display = DisplayStyle.None; Boton("Cómo funciona", null, TebeoComo, "tl-btn-llano", top);

            var medio = Ui.El("tl-medio", r); medio.pickingMode = PickingMode.Ignore; var sp = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; sp.AddToClassList("tl-panel"); medio.Add(sp); tPanel = sp; tHueco = Ui.El("tl-hueco", medio); tHueco.pickingMode = PickingMode.Ignore; tHueco.RegisterCallback<GeometryChangedEvent>(e => Encuadrar(true)); CrearDentro(medio);
            tLentes = Ui.El("tl-lentes", tHueco); tLentes.pickingMode = PickingMode.Ignore; tLentes.RegisterCallback<GeometryChangedEvent>(e => { if (e.oldRect.height != e.newRect.height) Encuadrar(true); }); Lentes();

            var pie = Ui.El("tl-pie", r);
            tPieConstruir = Ui.El("tl-pie-fila", pie); var a = Ui.El("tl-pie-izq", tPieConstruir); Boton("Entrenar", "play", () => { Modo(false); AlternarEntreno(); }, "tl-btn-grande", a).name = "a-entrenar"; var dc = Ui.El("tl-pie-der tl-pie-txt", tPieConstruir); tNarraC = Ui.Text("", "tl-narra tl-narra-c", dc); tNarraD = Ui.Text("", "tl-nota", dc);
            tPieEntrenar = Ui.El("tl-pie-fila", pie); a = Ui.El("tl-pie-izq", tPieEntrenar); tEntrenar = Boton("Entrenar", "play", AlternarEntreno, "tl-btn-grande", a); tCuenta = Ui.Text("", "tl-cuenta", a); tRuta = Ui.El("tl-ruta", a);
            var d = Ui.El("tl-pie-der", tPieEntrenar); var fila = Ui.El("tl-narra-fila", d); tNarra = Ui.Text("", "tl-narra", fila);
            tHistoria = Boton("Ver cómo aprendió", "play", VerHistoria, "tl-btn-linea", fila); tPrueba = Boton("", null, ProbarPropuesta, "tl-btn-si", fila); CrearVotos(fila);
            tVida = new LineaDeVida(); d.Add(tVida); tVida.Elegir += ElegirMomento; Ui.Hint(tVida, hintLayer, "La vida de este cerebro. Arrastra para ver cómo se movía en cada momento.");
            tFrase = ""; tVersion = -1;
        }
        Label tNarraC, tNarraD, tLeccion; Button tHistorieta;

        void Modo(bool construir)
        {
            tConstruir = construir; ParaHistoria(); tModoC.EnableInClassList("tl-on", construir); tModoE.EnableInClassList("tl-on", !construir);
            tPieConstruir.style.display = construir ? DisplayStyle.Flex : DisplayStyle.None; tPieEntrenar.style.display = construir ? DisplayStyle.None : DisplayStyle.Flex; tLentes.style.display = construir ? DisplayStyle.None : DisplayStyle.Flex;
            if (construir) { tEnt?.Pausar(); PanelConstruir(); } else { GuardarTaller(); PanelExperimento(); }
            tv.Construir(new MapaListo(tMapa)); tv.Usar(!construir && tFotos.Count > 0 ? PoliticaVista() : null, true); tv.MostrarFantasmas(false); tv.Cursor(0, 0, ' ', false); tv.Camino(construir); VerDentro(tDentro); ActualizarEntreno(true); PistaConstruir(); Encuadrar(false);
        }

        void Lentes()
        {
            tLentes.Clear(); void L(string t, string s, Func<bool> v, Action<bool> p, string pista) { Button b = null; b = Boton(t, s, () => { p(!v()); b.EnableInClassList("tl-on", v()); tv.Rastro(VisitasAhora()); }, "tl-lente" + (v() ? " tl-on" : ""), tLentes); Ui.Hint(b, hintLayer, pista); }
            tBotonDentro = Boton("Por dentro", "cerebro", () => { Settings.Panel = tDentro > 0 ? 0 : tDentroAntes; VerDentro(Settings.Panel); }, "tl-lente" + (tDentro > 0 ? " tl-on" : ""), tLentes); Ui.Hint(tBotonDentro, hintLayer, "Cómo aprende, con los datos de cada ronda, y qué piensa su cerebro.");
            L("Qué haría", "flechas", () => tv.verFlechas, x => tv.verFlechas = x, "Flechas: hacia dónde iría si lo soltaras en cada casilla."); L("Qué siente", "ojos", () => tv.verRayos, x => tv.verRayos = x, "Líneas: lo que ve. Flecha amarilla: la brújula. Naranja: el olfato.");
            L("Dónde ha estado", "rastro", () => tv.verRastro, x => tv.verRastro = x, "Las casillas más naranjas son las que más ha pisado al practicar.");
            Button ve = null; ve = Boton($"Velocidad ×{tv.velocidad:0}", null, () => { tv.velocidad = tv.velocidad >= 4 ? 1 : tv.velocidad * 2; ve.Q<Label>().text = $"Velocidad ×{tv.velocidad:0}"; }, "tl-lente", tLentes); Ui.Hint(ve, hintLayer, "Solo cambia lo rápido que se ve. El entrenamiento siempre va al máximo.");
        }

        // ---------------------------------------------------------------- construir
        static readonly (char c, string n, string ayuda)[] Piezas =
        {
            (Mapa.Pared, "Pared", "No se puede atravesar: hay que rodearla."), (Mapa.Lava, "Lava", "Si la pisa, pierde."), (Mapa.Queso, "Queso", "Da premio al comerlo, pero no es la meta."), (Mapa.Semaforo, "Semáforo", "En rojo, el que se mueve pierde. Solo cabe uno."),
            (Mapa.ZombiH, "Zombi", "Va y viene en línea recta. Si lo toca, pierde."), ('A', "Salida", "Desde aquí empieza cada intento."), ('B', "Meta", "Aquí tiene que llegar."), ('x', "Borrar", "Quita lo que toques."),
        };

        Button tDs, tRh; Action tMedidas; Vineta tDemo; Label tDemoT; int tDemoN;
        void PanelConstruir()
        {
            tPanel.Clear(); tMedidas = null; Ui.Text("Elige una pieza y pinta", "tl-h", tPanel); var g = Ui.El("tl-piezas tl-piezas-c", tPanel);
            foreach (var p in Piezas) { var b = Boton(null, null, () => { tPieza = p.c; foreach (var x in g.Children()) x.EnableInClassList("tl-on", (char)x.userData == p.c); Demo(); }, "tl-pieza" + (tPieza == p.c ? " tl-on" : ""), g); b.userData = p.c; b.Add(new Glifo(p.c)); Ui.Text(p.n, "tl-pieza-t", b).pickingMode = PickingMode.Ignore; }
            tDemo = new Vineta(Historietas.Pieza(tPieza), 0, false) { papel = ColorPapel, debajo = true }; tDemo.AddToClassList("tl-demo"); tDemo.Vuelta = () => { if (++tDemoN >= 3) tDemo.Mover(false); }; tPanel.Add(tDemo); tDemoT = Ui.Text("", "tl-demo-t", tPanel); Demo();
            var t = Ui.El("tl-tam", tPanel); Medida(t, "Ancho", () => tMapa.ancho, v => Cambiar(m => m.Redimensionar(v, m.alto))); Medida(t, "Alto", () => tMapa.alto, v => Cambiar(m => m.Redimensionar(m.ancho, v)));
            var o = Ui.El("tl-ordenes", tPanel); tDs = Boton("Deshacer", "deshacer", () => Deshacer(tAtras, tAdelante), "tl-btn-llano", o); tRh = Boton("Rehacer", "rehacer", () => Deshacer(tAdelante, tAtras), "tl-btn-llano", o);
            Boton("Empezar de otra forma", null, ElegirPlantilla, "tl-btn-llano tl-compartir", o); Boton("Vaciar todo", null, () => Cambiar(m => m.celdas = new string(Mapa.Suelo, m.ancho * m.alto)), "tl-btn-llano tl-compartir", o);
            var co = Boton("Copiar para compartir", null, () => { Portapapeles = Codigo.De(tMapa); Toast("Copiado. Pégalo en un mensaje: quien lo copie podrá abrirlo desde su inicio."); }, "tl-btn-llano tl-compartir", o); Ui.Hint(co, hintLayer, "Copia este escenario como texto, con sus sentidos y sus premios.");
            RefrescaConstruir();
        }
        /// Tras cada trazo solo cambian estos botones y numeros: rehacer el panel entero reiniciaria la animacion.
        void RefrescaConstruir() { tDs?.SetEnabled(tAtras.Count > 0); tRh?.SetEnabled(tAdelante.Count > 0); tMedidas?.Invoke(); }
        void Demo()
        {
            var p = Piezas.First(x => x.c == tPieza); tDemo.Mover(false); tDemoN = 0; tDemo.Poner(Historietas.Pieza(tPieza)); tDemo.schedule.Execute(() => { if (tDemoN == 0) tDemo.Mover(true); }).StartingIn(120);
            tDemoT.text = $"{p.ayuda} {(tPieza == 'A' || tPieza == 'B' ? "Haz clic donde la quieras." : tPieza == Mapa.ZombiH ? "Tócalo otra vez para girarlo, y otra para quitarlo." : tPieza == 'x' ? "Arrastra para borrar varias." : "Haz clic o arrastra. Tócala otra vez para quitarla.")}";
        }
        void Medida(VisualElement p, string n, Func<int> v, Action<int> pon)
        { var f = Ui.El("tl-medida", p); Ui.Text(n, "tl-medida-n", f); Boton(null, "menos", () => pon(v() - 1), "tl-paso", f); var l = Ui.Text("", "tl-medida-v", f); tMedidas += () => l.text = v().ToString(); Boton(null, "mas", () => pon(v() + 1), "tl-paso", f); }

        /// Lo que importa mientras se dibuja: si se puede llegar y cuanto hay que andar (la linea de puntos).
        void PistaConstruir()
        {
            if (tNarraC == null || !tConstruir) return; var ml = tv.ml; bool mal = ml != null && !ml.HayCamino; tNarraC.EnableInClassList("tl-mal", mal); if (ml == null) return;
            int n = mal ? 0 : Mathf.RoundToInt(ml.d0), r = Mathf.RoundToInt(new Vector2(ml.metaX - ml.inicioX, ml.metaY - ml.inicioY).magnitude);
            tNarraC.text = mal ? "Así no puede llegar: no hay ningún camino hasta la meta. Abre un hueco." : $"Se puede llegar. El camino más corto son {n} casillas: la línea de puntos."; tNarraD.text = mal ? "Toca una pared con la misma pieza para quitarla, o usa Borrar." : (n > r + 2 ? $"En línea recta serían {r}, así que tendrá que dar un rodeo. " : "Va casi en línea recta: ponle algo en medio para complicárselo. ") + "Botón derecho: girar la vista. Todo se guarda solo.";
        }

        /// Todo cambio del dibujo pasa por aqui: se puede deshacer, se guarda y olvida lo aprendido (era para otro escenario).
        void Cambiar(Action<Mapa> f)
        {
            var antes = tMapa.Copia(); f(tMapa); if (tMapa.celdas == antes.celdas && tMapa.ancho == antes.ancho && tMapa.inicioX == antes.inicioX && tMapa.inicioY == antes.inicioY && tMapa.metaX == antes.metaX && tMapa.metaY == antes.metaY) return;
            Apuntar(antes); Redibujar(); RefrescaConstruir();
        }
        void Apuntar(Mapa antes) { tAtras.Add(antes); if (tAtras.Count > 60) tAtras.RemoveAt(0); tAdelante.Clear(); }
        void Redibujar()
        {
            bool tam = tv.ml == null || tv.ml.w != tMapa.ancho || tv.ml.h != tMapa.alto; HacerMio(); Olvidar(); SinResultado(); tAntesMapa = null; tVida.antes = null; tMapa.record = -1; tSucio = true; tv.Construir(new MapaListo(tMapa)); tv.Usar(null, true); tv.Camino(tConstruir); PistaConstruir(); if (tam) Encuadrar(false);
        }
        void Deshacer(List<Mapa> de, List<Mapa> a)
        {
            if (de.Count == 0) return; var m = de[de.Count - 1]; de.RemoveAt(de.Count - 1); a.Add(tMapa.Copia());
            tMapa.ancho = m.ancho; tMapa.alto = m.alto; tMapa.celdas = m.celdas; tMapa.inicioX = m.inicioX; tMapa.inicioY = m.inicioY; tMapa.metaX = m.metaX; tMapa.metaY = m.metaY; Redibujar(); RefrescaConstruir();
        }
        /// Un reto que se modifica pasa a ser un escenario propio; el reto original no se toca.
        void HacerMio() { if (tReto == null) return; tReto = null; tMapa.id = TallerStore.NuevoId(); tMapa.nombre += " (mío)"; tNombre.SetValueWithoutNotify(tMapa.nombre); tLeccion.style.display = tHistorieta.style.display = DisplayStyle.None; PonRuta(); }
        void SinResultado() { tVoto = tRes = tBase = tAhora = 0; tPregunta = false; }

        Mapa trazoAntes; char trazoPieza; Vector2Int trazoUlt;
        void EntradaConstruir()
        {
            bool encima = PointerOverUi(); int x = -1, y = -1; bool dentro = !encima && tv.Casilla(cam.ScreenPointToRay(Input.mousePosition), out x, out y); tv.Cursor(x, y, trazoAntes != null ? trazoPieza : tPieza, dentro);
            if (Input.GetMouseButtonDown(0) && dentro) EmpezarTrazo(x, y); else if (Input.GetMouseButton(0) && dentro) SeguirTrazo(x, y); if (Input.GetMouseButtonUp(0)) AcabarTrazo();
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); if (ctrl && Input.GetKeyDown(KeyCode.Z)) Deshacer(tAtras, tAdelante); if (ctrl && Input.GetKeyDown(KeyCode.Y)) Deshacer(tAdelante, tAtras);
        }
        void EmpezarTrazo(int x, int y)
        {
                trazoAntes = tMapa.Copia(); trazoUlt = new Vector2Int(x, y); char hay = tMapa.Celda(x, y); trazoPieza = tPieza == 'x' || hay == tPieza && tPieza != Mapa.ZombiH ? 'x' : tPieza;
                if (tPieza == Mapa.ZombiH && (hay == Mapa.ZombiH || hay == Mapa.ZombiV)) trazoPieza = hay == MejorRonda(x, y) ? (hay == Mapa.ZombiH ? Mapa.ZombiV : Mapa.ZombiH) : 'x';
                else if (tPieza == Mapa.ZombiH) trazoPieza = MejorRonda(x, y); Pintar(x, y);
        }
        void SeguirTrazo(int x, int y)
        {
                if (trazoAntes == null || x == trazoUlt.x && y == trazoUlt.y) return;   // si el raton va deprisa se rellenan las casillas intermedias
                int n = Mathf.Max(Mathf.Abs(x - trazoUlt.x), Mathf.Abs(y - trazoUlt.y)); var de = trazoUlt; for (int i = 1; i <= n; i++) Pintar(Mathf.RoundToInt(Mathf.Lerp(de.x, x, i / (float)n)), Mathf.RoundToInt(Mathf.Lerp(de.y, y, i / (float)n))); trazoUlt = new Vector2Int(x, y);
        }
        void AcabarTrazo()
        {
            if (trazoAntes == null) return; var a = trazoAntes; trazoAntes = null; if (a.celdas != tMapa.celdas || a.inicioX != tMapa.inicioX || a.inicioY != tMapa.inicioY || a.metaX != tMapa.metaX || a.metaY != tMapa.metaY) { Apuntar(a); RefrescaConstruir(); GuardarTaller(); }
        }
        /// El zombi se coloca mirando hacia donde tiene mas sitio para andar.
        char MejorRonda(int x, int y)
        {
            bool L(int a, int b) { char c = tMapa.Celda(a, b); return c != Mapa.Pared && c != Mapa.Lava && c != Mapa.Semaforo; } int h = 0, v = 0;
            for (int i = 1; L(x + i, y); i++) h++; for (int i = 1; L(x - i, y); i++) h++; for (int i = 1; L(x, y + i); i++) v++; for (int i = 1; L(x, y - i); i++) v++; return h >= v ? Mapa.ZombiH : Mapa.ZombiV;
        }
        void Pintar(int x, int y)
        {
            bool ok = trazoPieza == 'A' ? tMapa.MoverInicio(x, y) : trazoPieza == 'B' ? tMapa.MoverMeta(x, y) : tMapa.Poner(x, y, trazoPieza == 'x' ? Mapa.Suelo : trazoPieza);
            if (!ok) return; sfx.Click(); Redibujar();
        }

        // ---------------------------------------------------------------- experimentar
        static readonly (CharacterKind k, string n, string corto)[] Aprendices =
        {
            (CharacterKind.Cubo, "Cubo", "Tiene una red de neuronas. Repite más lo que le dio premio."), (CharacterKind.Rata, "Rata", "Lleva un cuaderno. Apunta qué tal le fue cada movimiento."),
            (CharacterKind.Persona, "Persona", "Sale en grupo. Entre todas imitan a las que mejor lo hacen."), (CharacterKind.Coche, "Coche", "Evoluciona. Los mejores coches tienen hijos parecidos."),
        };

        void PanelExperimento()
        {
            tPanel.Clear(); Ui.Text("Quién aprende", "tl-h", tPanel); var g = Ui.El("tl-quien", tPanel); var yo = Aprendices.First(a => a.k == tMapa.quien);
            foreach (var a in Aprendices) { var b = Boton(null, null, () => { if (tMapa.quien != a.k) Experimento(m => m.quien = a.k); }, "tl-cara" + (a.k == tMapa.quien ? " tl-on" : ""), g); b.Add(new Retrato(a.k)); Ui.Text(a.n, "tl-cara-t", b).pickingMode = PickingMode.Ignore; }
            Ui.Text(yo.corto, "tl-nota", tPanel); Boton("Verlo en viñetas", null, () => TebeoPersonaje(tMapa.quien), "tl-aprende", tPanel);

            // la explicacion de lo que se senala sale siempre en el mismo sitio, debajo del grupo
            void Explica(VisualElement v, Label l, string normal, string x) { v.RegisterCallback<PointerEnterEvent>(_ => l.text = x); v.RegisterCallback<PointerLeaveEvent>(_ => l.text = normal); v.RegisterCallback<FocusInEvent>(_ => l.text = x); v.RegisterCallback<FocusOutEvent>(_ => l.text = normal); }
            Ui.Text("Qué siente", "tl-h", tPanel); var s = Ui.El("tl-sentidos", tPanel); const string sn = "En verde, lo que siente. Toca para encender o apagar."; var se = Ui.Text(sn, "tl-explica", tPanel);
            void Se(string n, string sig, bool v, Action<Mapa> c, string pista) => Explica(Boton(n, sig, () => Experimento(c), "tl-sentido" + (v ? " tl-on" : ""), s), se, sn, pista);
            Se("Brújula", "brujula", tMapa.brujula, m => m.brujula = !m.brujula, "Señala la meta en línea recta, aunque haya paredes en medio."); Se("Ojos", "ojos", tMapa.ojos, m => m.ojos = !m.ojos, "Ve paredes, peligros, quesos y el semáforo, si los tiene cerca.");
            Se("Olfato", "olfato", tMapa.olfato, m => m.olfato = !m.olfato, "Huele por dónde va el camino bueno. Es la mayor ayuda."); Se("Mapa", "mapa", tMapa.mapa, m => m.mapa = !m.mapa, "Sabe en qué casilla está. Se aprende el sitio de memoria.");

            Ui.Text("Qué le da premio", "tl-h", tPanel); const string pn = "Arrastra para dar más premio o menos."; var pe = new Label(pn); pe.AddToClassList("tl-explica"); pe.AddToClassList("tl-explica-p");
            void Pr(string n, float v, Action<Mapa, float> c, string pista) { var f = Ui.El("tl-premio", tPanel); Ui.Text(n, "tl-premio-n", f); var d = new Deslizador(v); f.Add(d); var t = Ui.Text(Cuanto(v), "tl-premio-v", f); d.Cambia += x => t.text = Cuanto(x); d.Suelta += x => { if (Mathf.Abs(x - v) > .01f) Experimento(m => c(m, x)); }; Explica(f, pe, pn, pista); }
            Pr("Llegar", tMapa.llegar, (m, x) => m.llegar = x, "Premio grande al tocar la meta."); Pr("Acercarse", tMapa.acercarse, (m, x) => m.acercarse = x, "Un poco de premio por cada paso en la buena dirección.");
            if (tMapa.Tiene(Mapa.Queso)) Pr("Comer queso", tMapa.queso, (m, x) => m.queso = x, "Premio por cada queso. Si es mucho, puede olvidarse de la meta.");
            if (tMapa.Tiene(Mapa.Lava, Mapa.Semaforo) || tMapa.Tiene(Mapa.ZombiH, Mapa.ZombiV)) Pr("Evitar el peligro", tMapa.peligro, (m, x) => m.peligro = x, "Puntos que pierde si le pillan o se quema."); Pr("Darse prisa", tMapa.prisa, (m, x) => m.prisa = x, "Pierde un poquito de premio por cada instante que pasa."); tPanel.Add(pe);
        }
        static string Cuanto(float v) => v < .03f ? "nada" : v < .4f ? "poco" : v <= .6f ? "normal" : v < .9f ? "mucho" : "máximo";

        /// Cambia una sola cosa y vuelve a aprender desde cero; lo anterior queda en gris para comparar.
        void Experimento(Action<Mapa> cambio)
        {
            bool seguia = tEnt != null && tEnt.Activo, habia = tFotos.Count > 1; tEnt?.Pausar();
            if (habia) { tVida.antes = new List<Foto>(tFotos); tAntesMapa = tEntrenado.Copia(); }
            int bs = tEnt != null && tEnt.DominadoEn > 0 ? tEnt.DominadoEn : tCargado && tDominadoVisto && tFotos.Count > 0 ? tFotos[tFotos.Count - 1].practicas : tBase; SinResultado(); tBase = bs;   // se compara con lo ultimo que llego a dominar
            cambio(tMapa); if (tReto == null) { tMapa.record = -1; tSucio = true; } Olvidar(); if (tAntesMapa != null) tVida.antesTexto = Narrador.Diferencia(tAntesMapa, tMapa);
            tv.Construir(new MapaListo(tMapa)); tv.Usar(null, true); PanelExperimento(); if (seguia || habia) AlternarEntreno(); else ActualizarEntreno(true);
        }
        void Olvidar() { tFuera.Clear(); tFueraV++; ParaHistoria(); tEnt?.Dispose(); tEnt = null; tFotos.Clear(); tVisitas = null; tCargado = false; tDominadoVisto = false; tVersion = -1; tVida.elegida = -1; }

        /// Siempre hay algo que probar: primero la idea del reto; luego, cambios sueltos que en este escenario aun no se han probado.
        readonly HashSet<string> tProbadas = new HashSet<string>(); (string t, string q, Action<Mapa> f) tIdea;
        (string t, string q, Action<Mapa> f) Propuesta()
        {
            var l = new List<(string, string, Action<Mapa>)>(); if (tReto != null) l.Add((tReto.prueba, tReto.duda, tReto.cambio));
            if (tMapa.olfato) l.Add(("Apágale el olfato", "¿Y si se queda sin olfato?", m => m.olfato = false)); else l.Add(("Devuélvele el olfato", "¿Y si recupera el olfato?", m => m.olfato = true));
            if (tMapa.quien != CharacterKind.Rata) l.Add(("Prueba con la rata", "¿Y si lo intenta la rata?", m => m.quien = CharacterKind.Rata)); if (tMapa.quien != CharacterKind.Cubo) l.Add(("Prueba con el cubo", "¿Y si lo intenta el cubo?", m => m.quien = CharacterKind.Cubo));
            if (tMapa.acercarse > .1f) l.Add(("Prémiale solo al llegar", "¿Y si solo le das premio al llegar?", m => m.acercarse = 0)); if (!tMapa.mapa) l.Add(("Enséñale el mapa", "¿Y si sabe en qué casilla está?", m => m.mapa = true)); if (tMapa.quien != CharacterKind.Coche) l.Add(("Prueba con el coche", "¿Y si lo intenta el coche?", m => m.quien = CharacterKind.Coche)); if (tMapa.ojos) l.Add(("Ciérrale los ojos", "¿Y si no puede ver?", m => m.ojos = false));
            string ahora = JsonUtility.ToJson(tMapa); return l.FirstOrDefault(x => { if (tProbadas.Contains(x.Item1)) return false; var c = tMapa.Copia(); x.Item3(c); return JsonUtility.ToJson(c) != ahora; });   // nunca propone lo que ya esta puesto
        }
        /// Antes de probar nada, la persona dice que cree que va a pasar: asi se fija en el resultado.
        void ProbarPropuesta() { if (tIdea.f == null) return; tPregunta = true; tFrase = ""; ActualizarEntreno(true); }

        // ---------------------------------------------------------------- entrenar
        void AlternarEntreno()
        {
            ParaHistoria(); tPregunta = false; if (tEnt != null && tEnt.Activo) { tEnt.Pausar(); tVersion = -1; ActualizarEntreno(true); GuardarTaller(); return; }
            var ml = new MapaListo(tMapa); if (!ml.HayCamino) { ActualizarEntreno(true); return; }
            if (tEnt == null || tCargado || tEnt.Dominado)
            {   // cerebro nuevo; si ya habia uno, se queda en gris para comparar
                if (tFotos.Count > 1) { tVida.antes = new List<Foto>(tFotos); tAntesMapa = tEntrenado.Copia(); tVida.antesTexto = Narrador.Diferencia(tAntesMapa, tMapa); }
                tRes = 0; Olvidar(); tEnt = new Entrenador(ml, UnityEngine.Random.Range(1, 1 << 20)); tEntrenado = tMapa.Copia(); tv.Construir(ml);
            }
            if (tFuera.Count > 0) { tFuera.Clear(); tFueraV++; tv.Usar(PoliticaVista(), false); } tVida.elegida = -1; tEnt.Arrancar(); tVersion = -1; ActualizarEntreno(true);
        }

        Politica PoliticaVista() => SinPiezas(PoliticaEntera());
        Politica PoliticaEntera() => tFotos.Count == 0 ? null : tVida != null && tVida.elegida >= 0 && tVida.elegida < tFotos.Count ? tFotos[tVida.elegida].pol : tFotos[tFotos.Count - 1].pol;
        int[] VisitasAhora() => tEnt != null ? tEnt.visitas : tVisitas;
        void ElegirMomento(int i) { if (tPase == null || !tPaseMueve) ParaHistoria(); tv.Usar(PoliticaVista(), true); tFrase = ""; ActualizarEntreno(true); }

        void ActualizarEntreno(bool ya)
        {
            if (tVida == null || tMapa == null || tv.ml == null) return; bool activo = tEnt != null && tEnt.Activo;
            if (tEnt != null && tEnt.Version != tVersion)
            {
                tVersion = tEnt.Version; int sel = tVida.elegida; var elegida = sel >= 0 && sel < tFotos.Count ? tFotos[sel] : null; tEnt.CopiarFotos(tFotos); if (elegida != null) tVida.elegida = tFotos.IndexOf(elegida);   // el aclarado de fotos puede moverla o quitarla
                if (!tConstruir) { tv.Usar(PoliticaVista(), false); tv.Rastro(VisitasAhora()); }
            }
            if (tEnt != null && tEnt.Fallo != null) { Debug.LogException(tEnt.Fallo); Toast("El entrenamiento se ha parado por un error: " + tEnt.Fallo.Message); tEnt.Dispose(); tEnt = null; }
            tVida.fotos.Clear(); tVida.fotos.AddRange(tFotos); tVida.Refrescar(); if (tConstruir) return;
            tv.Entrenando = activo; tv.MostrarFantasmas(activo && tVida.elegida < 0);
            bool dom = tEnt != null ? tEnt.Dominado : tCargado && tDominadoVisto; int n = tEnt != null ? tEnt.Practicas : tFotos.Count > 0 ? tFotos[tFotos.Count - 1].practicas : 0;
            Texto(tEntrenar, activo ? "Pausa" : dom || tCargado ? "Entrenar de nuevo" : n > 0 ? "Seguir" : "Entrenar", activo ? "pausa" : "play"); tEntrenar.EnableInClassList("tl-activo", activo);
            MirarResultado(dom); tCuenta.text = tVoto > 0 && tRes == 0 ? $"{Narrador.Num(n)} prácticas. Has dicho: {Votos[tVoto].ToLowerInvariant()}." : n > 0 ? tEnt != null ? $"{Narrador.Num(n)} prácticas en {Tiempo(tEnt.Segundos)}" : $"{Narrador.Num(n)} prácticas" : "Todavía no ha practicado";
            if (dom && tEnt != null && !tDominadoVisto) { tDominadoVisto = true; AlDominar(); }
            string f = tPase != null || tVida.elegida >= 0 ? FraseMomento() : tPregunta ? tIdea.q + " ¿Qué crees que pasará?" : tRes > 0 ? FraseResultado() : Narrador.Frase(tEnt != null ? tEnt.m : tv.ml, tFotos, activo, dom, dom && tEnt != null ? tEnt.DominadoEn : n, tEnt != null ? tEnt.Segundos : 0);
            if (f != tFrase) { tFrase = f; tNarra.text = f; tNarra.EnableInClassList("tl-mal", tv.ml != null && !tv.ml.HayCamino); }
            bool sabe = tReto != null && tRes > 0 && tPase == null && !tPregunta; tHistoria.style.display = tFotos.Count > 2 && !activo && !tPregunta && !sabe ? DisplayStyle.Flex : DisplayStyle.None; Texto(tHistoria, tPase != null ? "Parar" : "Ver cómo aprendió", tPase != null ? "pausa" : "play");
            PonCerebro(); PonAprende(); PonRuta(); tVotos.style.display = tPregunta ? DisplayStyle.Flex : DisplayStyle.None; tSaber.style.display = sabe ? DisplayStyle.Flex : DisplayStyle.None;
            if (!tPregunta) tIdea = dom && !activo && tPase == null ? Propuesta() : default; bool prop = tIdea.f != null && !tPregunta && !sabe; tPrueba.style.display = prop ? DisplayStyle.Flex : DisplayStyle.None; if (prop) tPrueba.Q<Label>().text = tIdea.t;
        }
        static string Tiempo(double s) => s < 60 ? $"{Math.Max(1, (int)s)} s" : $"{(int)s / 60} min {(int)s % 60} s";
        static void Texto(Button b, string t, string signo) { var l = b.Q<Label>(); if (l.text != t) l.text = t; var s = b.Q<Signo>(); if (s != null && s.k != signo) { s.k = signo; s.MarkDirtyRepaint(); } }

        string FraseMomento()
        {
            var f = tVida.elegida >= 0 && tVida.elegida < tFotos.Count ? tFotos[tVida.elegida] : tFotos.Count > 0 ? tFotos[tFotos.Count - 1] : null; if (f == null) return ""; int a = Mathf.RoundToInt(f.aciertos * 10), c = Mathf.RoundToInt(f.caidas * 10);
            string q = f.practicas == 0 ? "Antes de practicar" : $"Con {Narrador.Num(f.practicas)} prácticas"; return a == 0 ? c >= 5 ? $"{q}: no llega nunca y casi siempre pierde." : $"{q}: no llega nunca." : a >= 10 ? $"{q}: llega siempre, en unos {f.segundos:0} segundos." : $"{q}: llega {a} de cada 10 veces.";
        }

        void AlDominar()
        {
            sfx.Pop(); if (tReto != null) TallerStore.PonerMarca(tReto.id, tEnt.DominadoEn); else { tMapa.record = tEnt.DominadoEn; tSucio = true; } GuardarTaller(); tv.Usar(PoliticaVista(), true); Fiesta();
        }

        // «Ver como aprendio»: un intento con cada foto importante, de la primera a la ultima
        bool tPaseMueve;
        void VerHistoria()
        {
            if (tPase != null) { ParaHistoria(); tv.Usar(PoliticaVista(), true); ActualizarEntreno(true); return; }
            tEnt?.Pausar(); tPase = new List<int> { 0 }; foreach (float u in new[] { .05f, .3f, .6f, .85f }) { int i = tFotos.FindIndex(f => f.aciertos >= u); if (i > tPase[tPase.Count - 1]) tPase.Add(i); } if (tPase[tPase.Count - 1] != tFotos.Count - 1) tPase.Add(tFotos.Count - 1);
            if (tPase.Count < 4) { int a = tPase[tPase.Count - 1] / 2; if (!tPase.Contains(a)) { tPase.Add(a); tPase.Sort(); } } tPaseI = -1; SiguienteMomento();
        }
        void SiguienteMomento()
        {
            tPaseI++; tPaseT = 0; if (tPaseI >= tPase.Count) { ParaHistoria(); tv.Usar(PoliticaVista(), true); ActualizarEntreno(true); return; }
            tVida.elegida = tPase[tPaseI] >= tFotos.Count - 1 ? -1 : tPase[tPaseI]; tPaseMueve = true; tv.Usar(PoliticaVista(), true); tFrase = ""; ActualizarEntreno(true); tPaseMueve = false;
        }
        void ParaHistoria() { if (tPase == null) return; tPase = null; if (tVida != null) tVida.elegida = -1; tFrase = ""; }
        void AlTerminarIntento(bool llego) { if (tPase != null) SiguienteMomento(); }

        bool tActivoAntes;
        void UpdateTaller()
        {
            if (tMapa == null) return; bool escribiendo = root.panel?.focusController?.focusedElement is TextElement || (root.panel?.focusController?.focusedElement as VisualElement)?.GetFirstAncestorOfType<TextField>() != null;
            if (tConstruir) { if (modalLayer.childCount == 0 && !escribiendo) EntradaConstruir(); }
            else if (!escribiendo && modalLayer.childCount == 0 && Input.GetKeyDown(KeyCode.Space) && !(root.panel?.focusController?.focusedElement is Button)) AlternarEntreno();
            if (tPase != null) { tPaseT += Time.deltaTime * Mathf.Max(1, tv.velocidad); if (tPaseT > (tPaseI == 0 ? 5f : 14f)) SiguienteMomento(); }
            if (!HayTebeo) { PiensaCerebro(); if (tDentro == 1 && !tConstruir) tRonda.Avanza(Time.unscaledDeltaTime, tEnt != null && tEnt.Activo); } if (tFiesta > 0) tFiesta -= Time.unscaledDeltaTime;
            tRefresco -= Time.unscaledDeltaTime; if (tRefresco <= 0 && tEnt != null) { tRefresco = .12f; bool ac = tEnt.Activo; if (ac || tActivoAntes || tEnt.Version != tVersion) ActualizarEntreno(false); tActivoAntes = ac; }   // parado no se recalcula nada
        }

        // ---------------------------------------------------------------- camara
        void Encuadrar(bool ya)
        {
            if (tv == null || tv.ml == null || tHueco == null || screen != Screen.Taller) return; var w = tHueco.worldBound; var t = root.worldBound; if (w.width < 50 || t.width < 50 || float.IsNaN(w.width)) return;
            w.yMin += Mathf.Max(52, tLentes.layout.height + 14); /* los botones de arriba nunca tapan el tapete, tampoco si ocupan dos filas */ rig.viewportHint = new Rect(w.x / t.width, 1 - w.yMax / t.height, w.width / t.width, w.height / t.height); const float cab = 55f; float hx = tv.ml.hw + .95f, hz = tv.ml.hh + .95f, tan = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2), asp = t.width / t.height;
            float libreV = tan * rig.viewportHint.height * .97f, libreH = tan * asp * rig.viewportHint.width * .97f, z = 0, d = 14; var q = Quaternion.Inverse(Quaternion.Euler(cab, 0, 0));
            for (; d < 130; d += .5f)
            {   // la distancia mas corta a la que cabe entero, centrado en alto
                float lo = 0, hi = 0, an = 0; for (int it = 0; it < 4; it++) { lo = 9; hi = -9; an = 0; foreach (var c in new[] { new Vector3(hx, 0, -hz), new Vector3(hx, .9f, hz), new Vector3(hx, 0, hz) }) { var v = q * (c - new Vector3(0, 0, z)); float p = v.z + d; lo = Mathf.Min(lo, v.y / p); hi = Mathf.Max(hi, v.y / p); an = Mathf.Max(an, v.x / p); } z += (lo + hi) / 2 * d / Mathf.Sin(cab * Mathf.Deg2Rad); }
                if (hi - lo <= libreV * 2 && an <= libreH) break;
            }
            rig.SetView(new Vector3(0, 0, z), 0, cab, d, ya); var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; if (rp) rp.shadowDistance = d + 18;
        }
    }
}
