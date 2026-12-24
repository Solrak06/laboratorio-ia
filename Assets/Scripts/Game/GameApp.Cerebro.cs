// «Su cerebro»: panel de la derecha del Taller. Ensena el cerebro pensando y deja quitarle piezas para ver que se rompe.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        VistaCerebro tVista; Label tCerT, tCerN, tCerAhora, tCerExamen; Button tCerQuita, tCerPon; float tCerRitmo;
        readonly HashSet<int> tFuera = new HashSet<int>(); int tFueraV; Politica tRota, tRotaDe; int tRotaV; Task<int> tExamen; Politica tExamenDe; int tNota = -1;

        void CrearCerebro(VisualElement hoja)
        {
            tCerT = Ui.Text("", "tl-h", hoja); tCerN = Ui.Text("", "tl-nota", hoja); tVista = new VistaCerebro(); hoja.Add(tVista); tVista.Tocar += TocarPieza;
            tCerAhora = Ui.Text("", "tl-cer-ahora", hoja); tCerExamen = Ui.Text("", "tl-cer-examen", hoja); var f = Ui.El("tl-cer-botones", hoja);
            tCerQuita = Boton("", null, QuitarAlAzar, "tl-btn-linea", f); tCerPon = Boton("", null, () => { tFuera.Clear(); CambianPiezas(); }, "tl-btn-llano", f);
        }

        /// El cerebro que se ve, sin las piezas que se le han quitado.
        Politica SinPiezas(Politica p)
        {
            if (p == null || tFuera.Count == 0) return p; if (tRotaDe != p || tRotaV != tFueraV) { tRota = p.Sin(tFuera); tRotaDe = p; tRotaV = tFueraV; } return tRota;
        }
        void TocarPieza(int i) { if (!tFuera.Remove(i)) tFuera.Add(i); sfx.Click(); CambianPiezas(); }
        void QuitarAlAzar()
        {
            var p = PoliticaEntera(); if (p == null) return; var l = Enumerable.Range(0, p.Piezas).Where(i => !tFuera.Contains(i) && (p.tabla == null || p.tabla[i] != 255)).ToList();
            for (int n = CuantasQuitar(p); n > 0 && l.Count > 0; n--) { int k = Random.Range(0, l.Count); tFuera.Add(l[k]); l.RemoveAt(k); } CambianPiezas();
        }
        static int Usadas(Politica p) => p.tabla == null ? p.Piezas : p.tabla.Count(x => x != 255);
        static int CuantasQuitar(Politica p) => Mathf.Max(2, Usadas(p) / 8);
        void CambianPiezas() { tFueraV++; tv.Usar(PoliticaVista(), true); ActualizarEntreno(true); }

        void PonCerebro()
        {
            if (tCaja == null || !tVerCerebro || tConstruir || tv.ml == null) return; var p = PoliticaEntera(); bool rata = tMapa.quien == CharacterKind.Rata, activo = tEnt != null && tEnt.Activo; tCerT.text = rata ? "Su cuaderno" : "Su cerebro";
            var vista = PoliticaVista(); tVista.SePuedeTocar = p != null && !activo; tVista.Poner(tv.ml, vista, tFuera); if (p == null) tCerAhora.text = "";
            tCerN.text = p == null ? rata ? "Está en blanco. Pulsa Entrenar y verás cómo lo rellena." : "Aún no ha pensado nada. Pulsa Entrenar y verás cómo se encienden sus neuronas."
                : rata ? $"{Narrador.Num(Usadas(p))} situaciones apuntadas. Cada cuadro es una, con lo que conviene hacer." : $"{p.Piezas} neuronas. Cuanto más naranja, más trabaja." + (activo ? "" : " Toca una para apagarla.");
            bool puede = p != null && !activo; tCerQuita.style.display = puede ? DisplayStyle.Flex : DisplayStyle.None; tCerPon.style.display = puede && tFuera.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (puede) { tCerQuita.Q<Label>().text = rata ? $"Arrancar {CuantasQuitar(p)} al azar" : $"Apagar {CuantasQuitar(p)} al azar"; tCerPon.Q<Label>().text = rata ? "Devolverlas" : "Encenderlas"; }
            if (tFuera.Count == 0 || p == null) { tNota = -1; tExamenDe = null; } else if (vista != tExamenDe && tExamen == null) { tNota = -1; tExamenDe = vista; var ml = tv.ml; tExamen = Task.Run(() => Entrenador.Llega(ml, vista)); }
            string q = rata ? tFuera.Count == 1 ? "un apunte" : $"{Narrador.Num(tFuera.Count)} apuntes" : tFuera.Count == 1 ? "una neurona" : $"{tFuera.Count} neuronas"; tCerExamen.style.display = tFuera.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            tCerExamen.text = tNota < 0 ? $"Sin {q}: probando…" : $"Sin {q} llega {(tNota == 0 ? "0" : tNota.ToString())} de 10 veces.";
        }

        /// Diez veces por segundo como mucho: mas no se aprecia y gastaria de mas.
        void PiensaCerebro()
        {
            if (tExamen != null && tExamen.IsCompleted) { if (tExamen.Status == TaskStatus.RanToCompletion && tExamenDe == PoliticaVista()) tNota = tExamen.Result; else tExamenDe = null; tExamen = null; PonCerebro(); }
            if (!tVerCerebro || tConstruir || tVista == null) return; tCerRitmo -= Time.unscaledDeltaTime; if (tCerRitmo > 0) return; tCerRitmo = .1f; var o = tv.Sentidos; if (o == null || PoliticaEntera() == null) return; tVista.Sentir(o);
            tCerFrase -= .1f; if (tCerFrase <= 0) { tCerFrase = .5f; tCerAhora.text = tVista.Frase(); }   // la frase cambia mas despacio para que de tiempo a leerla
        }
        float tCerFrase;
    }
}
