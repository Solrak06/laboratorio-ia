// «Por dentro»: panel de la derecha del Taller. Una pestana cuenta como aprende este personaje con los datos de la ronda que acaba de hacer;
// la otra ensena su cerebro. Aqui estan tambien las preguntas antes de cada experimento y su resultado.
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
        int tDentro, tDentroAntes = 1; bool tVerCerebro => tDentro == 2; VisualElement tCaja, tHojaA, tHojaC, tArea; Button tPestaA, tPestaC; Label tApT, tRondaP, tDiezT; readonly List<VisualElement> tPasos = new List<VisualElement>(); VistaRonda tRonda; Diez tDiez; Vineta tMuestra; CharacterKind? tHojaDe;

        /// Los tres tiempos de cada forma de aprender, y que significan las barras.
        static readonly Dictionary<CharacterKind, string[]> Tiempos = new Dictionary<CharacterKind, string[]>
        {
            [CharacterKind.Cubo] = new[] { "Practica", "Hace 16 intentos seguidos.", "Compara", "¿Ha ido mejor o peor de lo que esperaba?", "Ajusta", "Refuerza un poco las conexiones que acertaron." },
            [CharacterKind.Rata] = new[] { "Practica", "Hace 8 intentos y a ratos prueba cosas nuevas.", "Apunta", "Anota cuánto premio dio cada movimiento.", "Consulta", "La próxima vez hará lo mejor que tenga apuntado." },
            [CharacterKind.Persona] = new[] { "Salen 16", "Cada una lleva una idea un poco distinta.", "Se eligen 4", "Las que más premio han conseguido.", "Se imitan", "Las 16 siguientes se parecerán a esas 4." },
            [CharacterKind.Coche] = new[] { "Corren 30", "Cada coche conduce a su manera.", "Se eligen 9", "Los que más premio han conseguido.", "Tienen hijos", "Mezclan a los padres, con algún cambio al azar." },
        };

        void CrearDentro(VisualElement medio)
        {
            tCaja = Ui.El("tl-cerebro", medio); var s = Ui.El("tl-pesta", tCaja); tPestaA = Boton("Cómo aprende", null, () => { Settings.Panel = 1; VerDentro(1); }, "tl-seg-b", s); tPestaC = Boton("Su cerebro", null, () => { Settings.Panel = 2; VerDentro(2); }, "tl-seg-b", s);
            tHojaA = Ui.El("tl-hoja", tCaja); tHojaC = Ui.El("tl-hoja", tCaja); CrearCerebro(tHojaC); tHojaDe = null;
            tApT = Ui.Text("", "tl-h", tHojaA); tPasos.Clear(); for (int i = 0; i < 3; i++) { var f = Ui.El("tl-paso-r", tHojaA); var c = Ui.El("tl-paso-c", f); Ui.Text("", "tl-paso-t", c); Ui.Text("", "tl-paso-x", c); tPasos.Add(f); }
            tArea = Ui.El("tl-area", tHojaA); tRonda = new VistaRonda(); tRonda.Cambia += f => { for (int i = 0; i < 3; i++) tPasos[i].EnableInClassList("tl-ya", i == f); FraseRonda(); }; tArea.Add(tRonda); tRondaP = Ui.Text("", "tl-ronda-p", tHojaA);
            var d = Ui.El("tl-diez", tHojaA); tDiezT = Ui.Text("", "tl-diez-t", d); tDiez = new Diez(); d.Add(tDiez); Ui.Hint(d, hintLayer, "Cada poco hace un examen de 10 intentos. Con tres seguidos casi perfectos, lo domina.");
        }
        /// 0 = cerrado, 1 = como aprende, 2 = su cerebro.
        void VerDentro(int que)
        {
            tDentro = que; if (que > 0) tDentroAntes = que; bool si = que > 0 && !tConstruir; tCaja.style.display = si ? DisplayStyle.Flex : DisplayStyle.None; tHojaA.style.display = que == 1 ? DisplayStyle.Flex : DisplayStyle.None; tHojaC.style.display = que == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            tPestaA.EnableInClassList("tl-on", que == 1); tPestaC.EnableInClassList("tl-on", que == 2); tBotonDentro?.EnableInClassList("tl-on", que > 0); if (que == 2) { PonCerebro(); tCerRitmo = 0; } PonAprende();
        }
        Button tBotonDentro;
        /// De serie se abre en «como aprende», salvo que la ventana sea tan estrecha que se coma el tapete.
        int DentroDeSerie() => root.worldBound.width > 1 && root.worldBound.width < 1240 ? 0 : Settings.Panel;

        void PonAprende()
        {
            if (tCaja == null || tDentro != 1 || tConstruir || tMapa == null) { Muestra(null); return; } var k = tMapa.quien;
            if (tHojaDe != k) { tHojaDe = k; tApT.text = $"Cómo aprende {Con(k)}"; var q = Tiempos[k]; for (int i = 0; i < 3; i++) { tPasos[i].Q<Label>(className: "tl-paso-t").text = q[i * 2]; tPasos[i].Q<Label>(className: "tl-paso-x").text = q[i * 2 + 1]; tPasos[i].RemoveFromClassList("tl-ya"); } tRonda.Vaciar(); tRonda.ConMedia = k == CharacterKind.Cubo; }
            var r = tEnt?.UltimaRonda; if (r == null) { if (tRonda.Vista != null) { tRonda.Vaciar(); foreach (var p in tPasos) p.RemoveFromClassList("tl-ya"); } } else tRonda.Poner(r); Muestra(r == null ? k : (CharacterKind?)null); FraseRonda();
            int n = tFotos.Count == 0 || tFotos[tFotos.Count - 1].practicas == 0 ? -1 : Mathf.RoundToInt(tFotos[tFotos.Count - 1].aciertos * 10); tDiez.parent.style.display = n < 0 ? DisplayStyle.None : DisplayStyle.Flex; tDiezT.text = $"Último examen: {Mathf.Max(0, n)} de 10"; tDiez.Poner(n);
        }
        /// Antes de practicar no hay datos que ensenar: en su sitio va la primera vineta del personaje, un par de vueltas.
        CharacterKind? tMuestraDe;
        void Muestra(CharacterKind? k)
        {
            if (k == tMuestraDe && (k == null || tMuestra?.panel != null)) return; tMuestraDe = k; tMuestra?.RemoveFromHierarchy(); tMuestra = null; tRonda.style.display = k == null ? DisplayStyle.Flex : DisplayStyle.None; if (k == null) return;
            var v = tMuestra = new Vineta(Historietas.DeQuien(k.Value)[0], 1, false) { papel = ColorPapel, debajo = true }; v.AddToClassList("tl-muestra"); tArea.Add(v); int vueltas = 0; v.Vuelta = () => { if (++vueltas >= 3) v.Mover(false); }; v.schedule.Execute(() => v.Mover(true)).StartingIn(100);
        }
        void FraseRonda()
        {
            var r = tRonda.Vista; if (r == null || tMapa == null) { tRondaP.text = "Pulsa Entrenar y aquí verás cada ronda con sus datos."; return; } int bien = r.elegida.Count(x => x), llegan = r.llega.Count(x => x); string q = $"Ronda {Narrador.Num(r.n)}. ";
            string f = tMapa.quien == CharacterKind.Cubo ? q + $"Cada barra es un intento: más alta, más premio. {bien} de 16 superan la media." : tMapa.quien == CharacterKind.Rata ? q + $"Han llegado {llegan} de 8. En el cuaderno hay {Narrador.Num(Apuntes())} situaciones."
                : tMapa.quien == CharacterKind.Persona ? q + $"Cada barra es una persona: más alta, más premio. Llegan {llegan} de 16." : q + $"Cada barra es un coche: más alta, más premio. Llegan {llegan} de 30.";
            if (tRondaP.text != f) tRondaP.text = f;
        }
        int Apuntes() { var p = PoliticaEntera(); return p?.tabla == null ? 0 : Usadas(p); }

        // ---------------------------------------------------------------- «¿que crees que pasara?»
        /// 0 nada, 1 antes, 2 mas o menos igual, 3 tarda mas, 4 no lo consigue. tVoto: lo que ha dicho la persona. tBase y tAhora: practicas hasta dominarlo.
        int tVoto, tRes, tBase, tAhora; bool tPregunta; VisualElement tVotos; Button tSaber;
        static readonly string[] Votos = { "", "Aprenderá antes", "Más o menos igual", "Tardará más", "No aprenderá" };

        void CrearVotos(VisualElement fila)
        {
            tVotos = Ui.El("tl-votos", fila); for (int i = 1; i <= 4; i++) { int k = i; Boton(Votos[i], null, () => Votar(k), "", tVotos); }
            tSaber = Boton("Qué has aprendido", "play", () => { if (tReto != null) TebeoFinal(tReto); }, "tl-btn-si", fila);
        }
        void Votar(int k) { var f = tIdea.f; if (f == null) return; tPregunta = false; tProbadas.Add(tIdea.t); Experimento(f); tVoto = k; tVersion = -1; ActualizarEntreno(true); }

        /// Compara lo que ha tardado ahora con lo que tardo antes de cambiar nada.
        void MirarResultado(bool dom)
        {
            if (tBase <= 0 || tEnt == null) return; int n = tEnt.Practicas; if (dom) { tAhora = tEnt.DominadoEn; float q = tAhora / (float)tBase; tRes = q < .6f ? 1 : q <= 1.6f ? 2 : 3; }
            else if (tRes == 0 && tEnt.Activo && (n > Mathf.Max(1500, tBase * 5) && tEnt.Segundos > 12 || tEnt.Segundos > 40)) { tRes = 4; tAhora = n; }
        }
        string FraseResultado()
        {
            string b = Narrador.Num(tBase), a = Narrador.Num(tAhora), v = tVoto == 0 ? "" : tVoto == tRes ? "¡Acertaste! " : tVoto == 3 && tRes == 4 || tVoto == 4 && tRes == 3 ? "¡Casi! " : "Sorpresa: ";
            float q = tAhora / (float)Mathf.Max(1, tBase); string f = tRes == 1 ? $"Ha aprendido antes: {a} prácticas en vez de {b}." : tRes == 2 ? $"Ha tardado parecido: {a} prácticas, y antes {b}." : tRes == 3 ? $"Ha tardado {(q < 1.95f ? "bastante más" : $"{q:0} veces más")}: {a} prácticas en vez de {b}."
                : $"No lo consigue: lleva {a} prácticas y antes le bastaron {b}."; return v.EndsWith(": ") ? v + char.ToLowerInvariant(f[0]) + f.Substring(1) : v + f;
        }

        // ---------------------------------------------------------------- recorrido de la leccion
        VisualElement tRuta;
        void PonRuta()
        {
            if (tRuta == null) return; tRuta.style.display = tReto != null ? DisplayStyle.Flex : DisplayStyle.None; if (tReto == null) return; bool dom = tDominadoVisto || tBase > 0, prob = tRes > 0, fin = TallerStore.Terminada(tReto.id) && prob; int ya = !dom ? 0 : !prob ? 1 : 2; string clave = $"{ya}{fin}"; if ((string)tRuta.userData == clave && tRuta.childCount > 0) return; tRuta.userData = clave; tRuta.Clear();
            string[] n = { "Entrena", "Cambia", "Aprende" }; for (int i = 0; i < 3; i++) { bool hecho = i < ya || i == 2 && fin; var p = Ui.El("tl-ruta-p" + (hecho ? " tl-hecho" : i == ya ? " tl-ya" : ""), tRuta); var c = Ui.El("tl-ruta-c", p); if (hecho) c.Add(new Signo("bien")); else Ui.Text((i + 1).ToString(), "tl-ruta-n", c); Ui.Text(n[i], "tl-ruta-t", p); }
        }

        void Fiesta()
        {
            if (Vineta.Quietas || tHueco == null) return; tHueco.Add(new Estallido()); var l = Ui.Text("¡Dominado!", "tl-fiesta tl-fiesta-antes", tHueco); l.pickingMode = PickingMode.Ignore; tFiesta = 2.2f;
            l.schedule.Execute(() => l.RemoveFromClassList("tl-fiesta-antes")).StartingIn(30); l.schedule.Execute(() => l.AddToClassList("tl-fiesta-antes")).StartingIn(1500); l.schedule.Execute(() => l.RemoveFromHierarchy()).StartingIn(1900);
        }
        float tFiesta;
    }
}
