// Editor del aspecto de un cerebro (color y cara) con vista previa 3D en una textura.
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
        Transform lookPreviewRoot, lookPreviewModel; Camera lookPreviewCam; RenderTexture lookPreviewRt; VisualElement lookPreviewImg;

        /// Dibuja el editor de aspecto. kind() = personaje del cerebro; changed se llama en cada cambio.
        VisualElement LookEditor(VisualElement parent, BrainLook look, Func<CharacterKind> kind, Action changed = null)
        {
            var box = Ui.El("col", parent); box.style.marginTop = 6;
            var topRow = Ui.El("row", box); topRow.style.alignItems = Align.FlexStart;
            lookPreviewImg = Ui.El("", topRow);
            lookPreviewImg.style.width = 130; lookPreviewImg.style.height = 130; lookPreviewImg.style.flexShrink = 0; lookPreviewImg.style.marginRight = 12;
            lookPreviewImg.style.borderTopLeftRadius = lookPreviewImg.style.borderTopRightRadius = lookPreviewImg.style.borderBottomLeftRadius = lookPreviewImg.style.borderBottomRightRadius = 16;
            var colTop = Ui.El("col", topRow); colTop.style.flexGrow = 1; colTop.style.flexShrink = 1;
            Ui.Text("Color", "bar-group-title", colTop);
            var sw = Ui.El("row", colTop); sw.style.flexWrap = Wrap.Wrap;
            var col = box;
            var swBtns = new List<Button>();
            DropdownField dEyes = null, dBrows = null, dMouth = null, dExtra = null; Label note = null;
            foreach (var (hex, name) in Looks.Colors)
            {
                var h = hex;
                var b = new Button(() => { sfx.Click(); look.color = h; MarkSw(); Refresh(); }) { text = "", tooltip = name };
                b.style.width = 24; b.style.height = 24; b.style.marginRight = 4; b.style.marginBottom = 4; b.style.paddingLeft = b.style.paddingRight = 0;
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 12;
                b.style.backgroundColor = string.IsNullOrEmpty(hex) ? new Color(0.94f, 0.48f, 0.13f) : Looks.ParseColor(hex, Color.white);
                if (string.IsNullOrEmpty(hex)) { var l = Ui.Text("·", "t-tiny", b); l.style.unityTextAlign = TextAnchor.MiddleCenter; }
                sw.Add(b); swBtns.Add(b);
            }
            void MarkSw()
            {
                for (int i = 0; i < swBtns.Count; i++)
                {
                    bool on = Looks.Colors[i].hex == (look.color ?? "");
                    var c = on ? new Color(0.17f, 0.14f, 0.13f) : new Color(0, 0, 0, 0.12f);
                    swBtns[i].style.borderTopColor = swBtns[i].style.borderBottomColor = swBtns[i].style.borderLeftColor = swBtns[i].style.borderRightColor = c;
                    float w = on ? 3 : 1;
                    swBtns[i].style.borderTopWidth = swBtns[i].style.borderBottomWidth = swBtns[i].style.borderLeftWidth = swBtns[i].style.borderRightWidth = w;
                }
            }
            MarkSw();
            DropdownField Dd(string label, (string id, string name)[] opts, Func<string> get, Action<string> set)
            {
                var d = new DropdownField(label, opts.Select(o => o.name).ToList(), Math.Max(0, Array.FindIndex(opts, o => o.id == get())));
                d.labelElement.style.minWidth = 96; d.labelElement.style.width = 96;
                d.RegisterValueChangedCallback(_ => { set(opts[d.index].id); Refresh(); });
                col.Add(d); return d;
            }
            dEyes = Dd("Ojos", Looks.Eyes, () => look.eyes, v => look.eyes = v);
            dBrows = Dd("Cejas", Looks.Brows, () => look.brows, v => look.brows = v);
            dMouth = Dd("Boca", Looks.Mouths, () => look.mouth, v => look.mouth = v);
            dExtra = Dd("Complemento", Looks.Extras, () => look.extra, v => look.extra = v);
            note = Ui.Text("", "t-tiny", col);
            var rnd = Ui.Btn("Al azar", () =>
            {
                var r = new System.Random(Environment.TickCount);
                look.color = Looks.Colors[r.Next(1, Looks.Colors.Length)].hex;
                look.eyes = Looks.Eyes[r.Next(Looks.Eyes.Length)].id; look.brows = Looks.Brows[r.Next(Looks.Brows.Length)].id;
                look.mouth = Looks.Mouths[r.Next(Looks.Mouths.Length)].id; look.extra = Looks.Extras[r.Next(Looks.Extras.Length)].id;
                dEyes.SetValueWithoutNotify(Looks.Eyes.First(o => o.id == look.eyes).name); dBrows.SetValueWithoutNotify(Looks.Brows.First(o => o.id == look.brows).name);
                dMouth.SetValueWithoutNotify(Looks.Mouths.First(o => o.id == look.mouth).name); dExtra.SetValueWithoutNotify(Looks.Extras.First(o => o.id == look.extra).name);
                sfx.Click(); MarkSw(); Refresh();
            }, "btn chip-btn", null, col);
            rnd.style.alignSelf = Align.FlexStart; rnd.style.marginTop = 4;
            void Refresh()
            {
                bool cube = kind() == CharacterKind.Cubo;
                foreach (var d in new[] { dEyes, dBrows, dMouth }) d.SetEnabled(cube);
                note.text = cube ? "" : "La cara se puede editar en Jimmy (el cubo); en los demás personajes, el color y el complemento.";
                BuildLookPreview(kind(), look);
                changed?.Invoke();
            }
            Refresh();
            return box;
        }

        CharacterKind? lookPreviewKind;

        // Giro suave y continuo: el modelo nuevo aparece en el mismo angulo que tenia el anterior (sin saltos).
        static Quaternion LookTurntable() => Quaternion.Euler(0, 180 + Mathf.Sin(Time.unscaledTime * 0.6f) * 28f, 0);

        void BuildLookPreview(CharacterKind kind, BrainLook look)
        {
            if (lookPreviewRoot == null)
            {
                lookPreviewRoot = new GameObject("VistaPreviaAspecto").transform;
                lookPreviewRoot.position = new Vector3(0, -400, 0);
                lookPreviewRt = new RenderTexture(300, 300, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                lookPreviewCam = new GameObject("CamaraAspecto").AddComponent<Camera>();
                lookPreviewCam.transform.SetParent(lookPreviewRoot, false);
                lookPreviewCam.clearFlags = CameraClearFlags.SolidColor; lookPreviewCam.backgroundColor = new Color(0.93f, 0.89f, 0.83f);
                lookPreviewCam.fieldOfView = 30; lookPreviewCam.nearClipPlane = 0.05f; lookPreviewCam.farClipPlane = 12f;
                lookPreviewCam.targetTexture = lookPreviewRt; lookPreviewCam.depth = -5;
                lookPreviewKind = null;
            }
            if (lookPreviewModel) { lookPreviewModel.gameObject.SetActive(false); Destroy(lookPreviewModel.gameObject); }
            var pf = prefabMap.TryGetValue(kind.ToString(), out var g) ? g : prefabMap["Cubo"];
            lookPreviewModel = Instantiate(pf, lookPreviewRoot).transform;
            lookPreviewModel.localPosition = Vector3.zero; lookPreviewModel.localRotation = Quaternion.Euler(0, 180, 0);
            // el cubo trae sus expresiones alternativas (ojos felices y en X) dentro del modelo: en reposo, ocultas
            foreach (var t in lookPreviewModel.GetComponentsInChildren<Transform>(true))
                if (t.name == "Cubo_OjosFeliz" || t.name == "Cubo_OjosX") t.gameObject.SetActive(false);
            // encuadre: solo al cambiar de personaje y con el modelo SIN complementos (antes se recalculaba en cada
            // cambio con el complemento puesto: la camara se acercaba y alejaba de golpe)
            if (lookPreviewKind != kind)
            {
                lookPreviewKind = kind;
                var rs = lookPreviewModel.GetComponentsInChildren<Renderer>();
                var bnd = rs.Length > 0 ? rs[0].bounds : new Bounds(lookPreviewRoot.position, Vector3.one);
                foreach (var r in rs) bnd.Encapsulate(r.bounds);
                float h = Mathf.Max(bnd.size.y, bnd.size.x * 0.8f, bnd.size.z * 0.6f) * 1.18f;   // margen para gorros y antenas
                var target = bnd.center + Vector3.up * bnd.size.y * 0.06f;
                lookPreviewCam.transform.position = target + new Vector3(0.35f, 0.25f, -1f).normalized * (h * 2.4f + 0.3f);
                lookPreviewCam.transform.LookAt(target);
            }
            Looks.Apply(lookPreviewModel, look);
            lookPreviewModel.localRotation = LookTurntable();
            if (lookPreviewImg != null) lookPreviewImg.style.backgroundImage = Background.FromRenderTexture(lookPreviewRt);
        }

        void UpdateLookPreview()
        {
            if (lookPreviewRoot == null) return;
            if (lookPreviewImg == null || lookPreviewImg.panel == null) { DestroyLookPreview(); return; }
            if (lookPreviewModel) lookPreviewModel.localRotation = LookTurntable();
        }

        void DestroyLookPreview()
        {
            if (lookPreviewRoot) Destroy(lookPreviewRoot.gameObject);
            if (lookPreviewRt) lookPreviewRt.Release();
            lookPreviewRoot = null; lookPreviewModel = null; lookPreviewCam = null; lookPreviewRt = null; lookPreviewKind = null;
        }

        /// Cambiar el aspecto de un cerebro ya guardado.
        void EditBrainLook(BrainRecord b)
        {
            var m = Modal($"Aspecto de «{b.name}»");
            Ui.Text("Solo cambia como se ve: lo aprendido no se toca.", "t-small", m);
            var look = (b.look ?? new BrainLook()).Clone();
            var nf = new TextField("Nombre") { value = b.name }; m.Add(nf);
            LookEditor(m, look, () => b.kind);
            var row = Ui.El("row", m); row.style.justifyContent = Justify.FlexEnd; row.style.marginTop = 12;
            Ui.Btn("Cancelar", () => ShowBrains(), "btn", null, row).style.marginRight = 8;
            Ui.Btn("Guardar", () =>
            {
                b.look = look; if (!string.IsNullOrWhiteSpace(nf.value)) b.name = nf.value.Trim();
                BrainStore.SaveMeta(b);
                if (activeBrain != null && activeBrain.id == b.id) { activeBrain.look = look; activeBrain.name = b.name; }
                Toast($"Aspecto de «{b.name}» guardado"); ShowBrains();
            }, "btn btn-primary", "icono_guardar", row);
        }

    }
}
