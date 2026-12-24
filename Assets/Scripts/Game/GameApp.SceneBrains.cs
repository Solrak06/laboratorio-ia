// "Cerebros en escena": consulta de los cerebros que estan aprendiendo en la escena abierta (puede haber varios,
// por ejemplo en las plantillas de dos cerebros). Se abre desde el boton que va antes de "Cerebro nuevo".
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
        class SceneBrain
        {
            public string role;            // "Cerebro 1", "Cerebro 2"...
            public string who;             // a quien controla en la escena
            public CharacterKind kind;
            public ILearner learner;
            public BrainRecord saved;      // null = de un solo uso
            public string family;
            public int attempts, tests;
            public string results;         // resumen de lo conseguido
        }

        List<SceneBrain> BrainsInScene()
        {
            var list = new List<SceneBrain>();
            if (screen == Screen.Laboratorio && session != null)
            {
                var tests = session.history.Where(h => h.test).ToList();
                var lt = tests.LastOrDefault();
                list.Add(new SceneBrain
                {
                    role = "Cerebro", who = $"{session.spec.displayName} en «{session.level.name}»", kind = session.spec.kind, learner = session.learner,
                    saved = activeBrain, family = "laboratorio", attempts = session.trainingAttempts, tests = session.testAttempts,
                    results = (session.goalReached ? $"Objetivo conseguido en el intento {session.goalReachedAtAttempt}. " : "Objetivo pendiente. ")
                              + (lt != null ? $"Última prueba: {lt.successes}/{lt.agents} llegaron." : "Aún sin pruebas."),
                });
            }
            else if (screen == Screen.Arena && arena?.session != null)
            {
                var s = arena.session;
                for (int b = 0; b < s.brains.Length; b++)
                {
                    string ctrl = b == 0 ? "cerebro" : "cerebro2";
                    var who = s.cfg.kinds.Where((k, i) => s.cfg.controllers[i] == ctrl).Select(k => ArenaKind.All[k].nombre).Distinct().ToList();
                    var train = s.history.Where(h => !h.test).ToList();
                    var last = train.Skip(Math.Max(0, train.Count - 10)).ToList();
                    int w = b == 0 ? last.Sum(h => h.wins) : last.Sum(h => h.wins2);
                    int n = last.Sum(h => h.matches);
                    var lt = s.history.LastOrDefault(h => h.test);
                    list.Add(new SceneBrain
                    {
                        role = s.brains.Length > 1 ? $"Cerebro {b + 1}" : "Cerebro", who = who.Count > 0 ? string.Join(", ", who) : "—", kind = s.brainKinds[b],
                        learner = s.brains[b], saved = b == 0 ? activeBrain : null, family = "arena", attempts = s.trainingAttempts, tests = s.testAttempts,
                        results = (n > 0 ? $"Gana el {100.0 * w / n:F0} % de las partidas de los últimos {last.Count} intentos. " : "Aún sin partidas. ")
                                  + (b == 0 && lt != null ? $"Última prueba: V/E/D {lt.wins}/{lt.draws}/{lt.losses}." : ""),
                    });
                }
            }
            return list;
        }

        public void ShowSceneBrains()
        {
            var brains = BrainsInScene();
            var m = Modal(brains.Count > 1 ? $"Cerebros en escena ({brains.Count})" : "Cerebro en escena", wide: true);
            if (brains.Count == 0) { Ui.Text("No hay ninguna escena abierta.", "t-body", m); return; }
            Ui.Text(brains.Count > 1 ? "En esta escena aprenden varios cerebros a la vez, cada uno con lo suyo." : "Lo que hay ahora mismo en la cabeza del agente de esta escena.", "t-small", m);
            var scroll = new ScrollView(); scroll.style.maxHeight = 520; m.Add(scroll);
            foreach (var b in brains)
            {
                var sb = b;
                var card = Ui.El("list-row", scroll.contentContainer); card.style.alignItems = Align.FlexStart; card.style.paddingTop = 10; card.style.paddingBottom = 10;
                var por = Ui.El("brain-portrait", card); por.style.width = 72; por.style.height = 72; por.style.marginRight = 12;
                por.style.backgroundImage = new StyleBackground(Tex("retrato_" + b.kind.ToString().ToLower()));
                var col = Ui.El("col fill", card);
                var head = Ui.El("row", col); head.style.flexWrap = Wrap.Wrap; head.style.alignItems = Align.Center;
                Ui.Text(b.saved != null ? b.saved.name : $"{b.role} de un solo uso", "t-h2", head).style.marginRight = 8;
                Ui.Text(b.saved != null ? "guardado en la biblioteca" : "no se guarda", b.saved != null ? "pill pill-orange" : "pill", head);
                Ui.Text($"{b.role} · controla a: {b.who}", "t-tiny t-orange", col).style.marginTop = 2;
                var bi = BrainInfo.For(b.kind);
                Ui.Text($"{bi.title} — {bi.tagline}", "t-small", col).style.marginTop = 4;
                var kv = Ui.El("col", col); kv.style.marginTop = 6;
                Ui.Kv(kv, "Intentos en esta escena", out var v1); v1.text = $"{b.attempts} (y {b.tests} pruebas)";
                if (b.saved != null) { Ui.Kv(kv, "Experiencia total guardada", out var v2); v2.text = $"{b.saved.attempts + b.attempts - (b.saved == activeBrain ? activeBrainSavedAt : 0)} intentos · {(b.saved.maps.Count == 0 ? "sin otros mapas" : string.Join(", ", b.saved.maps))}"; }
                Ui.Kv(kv, "Resultados", out var v3); v3.text = b.results;
                Ui.Kv(kv, "Último aprendizaje", out var v4); v4.text = b.learner.UpdatesDone == 0 ? "todavía al azar (no ha aprendido nada)" : $"{b.learner.UpdatesDone} actualizaciones · {b.learner.LastUpdateInfo}";
                var probs = b.learner.LastActionProbs;
                if (probs != null && probs.Length == 6 && probs.Any(p => p > 0))
                { Ui.Kv(kv, "Última decisión", out var v5); v5.text = $"avanzar {probs[1] * 100:F0} % · quieto {probs[0] * 100:F0} % · atrás {probs[2] * 100:F0} %"; }
                var btns = Ui.El("row", col); btns.style.marginTop = 8; btns.style.flexWrap = Wrap.Wrap;
                Ui.Btn("Cómo aprende (ficha completa)", () =>
                {
                    var d = Modal(bi.title, wide: true);
                    var sc = new ScrollView(); sc.style.maxHeight = 560; d.Add(sc);
                    BrainDetail(sc.contentContainer, sb.kind);
                    var back = Ui.El("row", d); back.style.justifyContent = Justify.FlexEnd; back.style.marginTop = 8;
                    Ui.Btn("Volver", ShowSceneBrains, "btn", "icono_anterior", back);
                }, "btn chip-btn", "icono_ayuda", btns).style.marginRight = 6;
                if (b.saved == null && b.role != "Cerebro 2")
                {
                    var nf = new TextField { value = CharacterSpec.Get(b.kind).displayName }; nf.style.width = 160; btns.Add(nf);
                    Ui.Btn("Guardar en la biblioteca", () =>
                    {
                        if ((screen == Screen.Arena && arena.Busy) || (screen == Screen.Laboratorio && run.Busy)) { Toast("Deten el entrenamiento para guardarlo"); return; }
                        var rec = new BrainRecord { id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), name = string.IsNullOrWhiteSpace(nf.value) ? "Cerebro" : nf.value.Trim(), kind = sb.kind, family = sb.family, created = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
                        string map = screen == Screen.Laboratorio ? session.level.name : jimmy != null ? jimmy.def.title : arena.session.cfg.title;
                        BrainStore.Save(rec, sb.learner, sb.attempts, map);
                        activeBrain = rec; activeBrainSavedAt = sb.attempts;
                        Toast($"Cerebro «{rec.name}» guardado: a partir de ahora lo aprendido se guarda en el");
                        ShowSceneBrains();
                    }, "btn chip-btn", "icono_guardar", btns).style.marginLeft = 6;
                }
            }
        }
    }
}
