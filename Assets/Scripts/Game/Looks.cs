// Aspecto de un cerebro guardado (personalidad visual): color del cuerpo, ojos, cejas, boca y complemento.
// Solo cambia el dibujo del personaje: la simulacion y el aprendizaje no se ven afectados.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LaboratorioIA.Game
{
    [Serializable]
    public class BrainLook
    {
        public string color = "";            // "" = color original del personaje
        public string eyes = "normal", brows = "normal", mouth = "normal", extra = "ninguno";
        public bool IsDefault => string.IsNullOrEmpty(color) && eyes == "normal" && brows == "normal" && mouth == "normal" && extra == "ninguno";
        public BrainLook Clone() => (BrainLook)MemberwiseClone();
    }

    public static class Looks
    {
        public static readonly (string hex, string name)[] Colors =
        {
            ("", "Original"), ("#F07A21", "Naranja"), ("#E5483B", "Rojo"), ("#F2C230", "Amarillo"), ("#5FBF5A", "Verde"), ("#2FB3A6", "Turquesa"),
            ("#3E8EDE", "Azul"), ("#7A5BD6", "Morado"), ("#E86FA8", "Rosa"), ("#8C5A3C", "Marron"), ("#F4F1EA", "Blanco"), ("#4A4A55", "Grafito"),
        };
        public static readonly (string id, string name)[] Eyes = { ("normal", "Normales"), ("grandes", "Grandes"), ("pequenos", "Pequenos"), ("dormilon", "Dormilon"), ("bizco", "Bizco"), ("arriba", "Soñador") };
        public static readonly (string id, string name)[] Brows = { ("normal", "Normales"), ("enfadado", "Enfadado"), ("triste", "Triste"), ("sorpresa", "Sorprendido"), ("gruesas", "Gruesas"), ("sin", "Sin cejas") };
        public static readonly (string id, string name)[] Mouths = { ("normal", "Sonrisa"), ("grande", "Sonrisa grande"), ("seria", "Seria"), ("o", "Boca de «oh»"), ("dientes", "Dientes"), ("sin", "Sin boca") };
        public static readonly (string id, string name)[] Extras =
        {
            ("ninguno", "Ninguno"), ("gorra", "Gorra"), ("gafas", "Gafas de sol"), ("pajarita", "Pajarita"), ("corona", "Corona"), ("antena", "Antena"),
            ("lazo", "Lazo"), ("chistera", "Chistera"), ("bigote", "Bigote"), ("auriculares", "Auriculares"),
        };

        public static Color ParseColor(string hex, Color fallback) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material Mat(Color c, float glow = 0)
        {
            string k = ColorUtility.ToHtmlStringRGB(c) + glow;
            if (mats.TryGetValue(k, out var m) && m) return m;
            m = new Material(Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            if (glow > 0 && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * glow);
            return mats[k] = m;
        }

        /// Escala una pieza respecto a un punto (su centro visible). La boca del cubo tiene el origen en el del modelo:
        /// escalarla sin mas la sacaba de la cara.
        static void ScaleAbout(Transform t, float k, Vector3 pivot)
        {
            t.localScale *= k;
            var r = t.GetComponent<Renderer>();
            var c = r ? r.bounds.center : t.position;
            t.position += pivot - c;
        }

        static Transform Find(Transform root, string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);

        /// Pieza decorativa colgada de 'parent' con posicion, giro y tamano en coordenadas del mundo.
        static Transform Prim(PrimitiveType type, Transform parent, Vector3 worldPos, Quaternion worldRot, Vector3 worldSize, Color c, float glow = 0)
        {
            var g = GameObject.CreatePrimitive(type);
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.name = "Aspecto_" + type;
            g.transform.SetParent(parent, true);
            g.transform.SetPositionAndRotation(worldPos, worldRot);
            var ls = parent.lossyScale;
            g.transform.localScale = new Vector3(worldSize.x / Mathf.Max(1e-4f, ls.x), worldSize.y / Mathf.Max(1e-4f, ls.y), worldSize.z / Mathf.Max(1e-4f, ls.z));
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mat(c, glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// Donde va cada cosa en cada personaje, en metros y en el espacio del modelo (x derecha, y arriba, z frente),
        /// sacado de los scripts de Blender (app/art/blender). Antes los complementos se colocaban respecto al cuerpo
        /// entero: en la persona las gafas acababan en el pecho y la pajarita en los pies, y en los animales la gorra
        /// atravesaba el lomo.
        public struct Anchor
        {
            public string part, mainMat;      // pieza a la que se cuelgan (para que se muevan con ella) y material del cuerpo
            public Vector3 head, headR;       // centro y semiejes de la cabeza
            public float top;                 // altura de lo mas alto de la cabeza (pelo u orejas incluidos)
            public float eyeY, eyeZ, eyeDX, eyeR;
            public Vector3 neck, mouth;
        }

        static Anchor A(string part, string mat, Vector3 head, Vector3 r, float top, float eyeY, float eyeZ, float eyeDX, float eyeR, Vector3 neck, Vector3 mouth) =>
            new Anchor { part = part, mainMat = mat, head = head, headR = r, top = top, eyeY = eyeY, eyeZ = eyeZ, eyeDX = eyeDX, eyeR = eyeR, neck = neck, mouth = mouth };

        static readonly Dictionary<string, Anchor> Anchors = new Dictionary<string, Anchor>
        {
            ["Cubo_Cuerpo"] = A("Cubo_Cuerpo", "M_CuboNaranja", new Vector3(0, 0.28f, 0), new Vector3(0.28f, 0.28f, 0.28f), 0.56f, 0.36f, 0.29f, 0.13f, 0.1f, new Vector3(0, 0.085f, 0.29f), new Vector3(0, 0.2f, 0.29f)),
            ["Persona_Cuerpo"] = A("Persona_Cuerpo", "M_Camiseta", new Vector3(0, 1.15f, 0), new Vector3(0.17f, 0.17f, 0.17f), 1.32f, 1.15f, 0.165f, 0.06f, 0.04f, new Vector3(0, 0.96f, 0.12f), new Vector3(0, 1.065f, 0.165f)),
            ["Rata_Cuerpo"] = A("Rata_Cuerpo", "M_Rata", new Vector3(0, 0.18f, 0.19f), new Vector3(0.08f, 0.075f, 0.1f), 0.25f, 0.195f, 0.262f, 0.046f, 0.022f, new Vector3(0, 0.105f, 0.205f), new Vector3(0, 0.14f, 0.33f)),
            ["Coche_Carroceria"] = A("Coche_Carroceria", "M_CocheRojo", new Vector3(0, 0.41f, -0.06f), new Vector3(0.23f, 0.1f, 0.25f), 0.51f, 0.42f, 0.2f, 0.1f, 0.075f, new Vector3(0, 0.22f, 0.49f), new Vector3(0, 0.3f, 0.47f)),
            ["Perro_Cuerpo"] = A("Perro_Cuerpo", "M_Perro", new Vector3(0, 0.55f, 0.3f), new Vector3(0.16f, 0.15f, 0.15f), 0.7f, 0.6f, 0.44f, 0.065f, 0.038f, new Vector3(0, 0.41f, 0.37f), new Vector3(0, 0.47f, 0.5f)),
            ["Cerdo_Cuerpo"] = A("Cerdo_Cuerpo", "M_Cerdo", new Vector3(0, 0.52f, 0.42f), new Vector3(0.22f, 0.2f, 0.18f), 0.72f, 0.6f, 0.58f, 0.09f, 0.036f, new Vector3(0, 0.35f, 0.54f), new Vector3(0, 0.43f, 0.63f)),
            ["Ganso_Cuello"] = A("Ganso_Cuello", "M_Ganso", new Vector3(0, 0.78f, 0.27f), new Vector3(0.08f, 0.075f, 0.1f), 0.855f, 0.8f, 0.335f, 0.05f, 0.026f, new Vector3(0, 0.6f, 0.25f), new Vector3(0, 0.765f, 0.4f)),
            ["Zombi_Cuerpo"] = A("Zombi_Cuerpo", "M_RopaZombi", new Vector3(0, 1.11f, 0.05f), new Vector3(0.17f, 0.18f, 0.17f), 1.3f, 1.15f, 0.215f, 0.062f, 0.04f, new Vector3(0, 0.95f, 0.17f), new Vector3(0, 1.04f, 0.21f)),
        };

        /// Ancla del modelo: por el nombre de sus piezas. Los tanques usan la torreta; lo desconocido, sus limites.
        public static Anchor AnchorOf(Transform model)
        {
            foreach (var kv in Anchors) if (Find(model, kv.Key)) return kv.Value;
            var tur = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Tanque") && t.name.EndsWith("_Torreta"));
            if (tur)
            {
                string body = tur.name.Replace("_Torreta", "");
                string mat = body == "Tanque_Jimmy" ? "M_CuboNaranja" : body == "Tanque_Marron" ? "M_TanqueMarron" : body == "Tanque_Gris" ? "M_TanqueGris" : "M_TanqueVerde";
                return A(tur.name, mat, new Vector3(0, 0.33f, 0), new Vector3(0.19f, 0.12f, 0.2f), 0.45f, 0.37f, 0.17f, 0.07f, 0.035f, new Vector3(0, 0.27f, 0.36f), new Vector3(0, 0.3f, 0.2f));
            }
            // generico: a partir de los limites del modelo (en su espacio)
            var rs = model.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && r.name != "contorno").ToList();
            var b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            float ks = Mathf.Max(1e-4f, model.lossyScale.x);
            foreach (var r in rs)
            {
                var c = model.InverseTransformPoint(r.bounds.center); var e = r.bounds.size / ks;
                if (first) { b = new Bounds(c, e); first = false; } else b.Encapsulate(new Bounds(c, e));
            }
            float h = b.size.y * 0.3f;
            var hc = new Vector3(0, b.max.y - h * 0.5f, b.center.z);
            return A(rs.Count > 0 ? rs[0].name : "", rs.Count > 0 && rs[0].sharedMaterial ? MatName(rs[0].sharedMaterial) : "", hc, new Vector3(b.extents.x * 0.6f, h * 0.5f, b.extents.z * 0.6f), b.max.y,
                     hc.y + h * 0.1f, b.max.z, b.extents.x * 0.3f, b.extents.x * 0.15f, new Vector3(0, hc.y - h * 0.6f, b.max.z), new Vector3(0, hc.y - h * 0.25f, b.max.z));
        }

        static string MatName(Material m) { if (m == null) return ""; var n = m.name.Replace(" (Instance)", ""); int d = n.IndexOf('.'); return d > 0 ? n.Substring(0, d) : n; }

        /// Aplica el aspecto a un modelo recien instanciado (ANTES de que su animador guarde las posiciones de reposo).
        public static void Apply(Transform model, BrainLook look)
        {
            if (model == null || look == null || look.IsDefault) return;
            var rends = model.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && r.name != "contorno" && r.sharedMaterial != null).ToList();
            if (rends.Count == 0) return;
            var anchor = AnchorOf(model);
            // cuerpo: Cubo_Cuerpo o la pieza del ancla; el color cambia el material principal del personaje en todas sus piezas
            var bodyT = Find(model, "Cubo_Cuerpo") ?? Find(model, anchor.part);
            var body = bodyT ? bodyT.GetComponent<Renderer>() : null;
            if (body == null) body = rends.OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).First();
            if (!string.IsNullOrEmpty(look.color))
            {
                Material tinted = null;
                foreach (var r in rends)
                {
                    var sm = r.sharedMaterials; bool any = false;
                    for (int i = 0; i < sm.Length; i++)
                        if (sm[i] != null && MatName(sm[i]) == anchor.mainMat)
                        {
                            if (tinted == null) { tinted = new Material(sm[i]); tinted.SetColor("_BaseColor", ParseColor(look.color, Color.white)); }
                            sm[i] = tinted; any = true;
                        }
                    if (any) r.sharedMaterials = sm;
                }
            }
            // cara (solo Jimmy, el cubo)
            var eyeL = Find(model, "Cubo_OjoI"); var eyeR = Find(model, "Cubo_OjoD");
            if (eyeL == null || eyeR == null) { ApplyExtra(model, look, anchor); return; }
            var pupL = Find(model, "Cubo_PupilaI"); var pupR = Find(model, "Cubo_PupilaD");
            var browL = Find(model, "Cubo_CejaI"); var browR = Find(model, "Cubo_CejaD");
            var mouth = Find(model, "Cubo_Boca");
            var b = body.bounds;
            var eyeMid = (eyeL.position + eyeR.position) * 0.5f;
            var face = eyeMid - b.center; face.y = 0; face = face.sqrMagnitude > 1e-6f ? face.normalized : model.forward;
            var up = model.up;
            float S = b.size.y;
            void ScaleT(Transform t, float k) { if (t) t.localScale *= k; }
            switch (look.eyes)
            {
                case "grandes": ScaleT(eyeL, 1.3f); ScaleT(eyeR, 1.3f); ScaleT(pupL, 1.2f); ScaleT(pupR, 1.2f); break;
                case "pequenos": ScaleT(eyeL, 0.72f); ScaleT(eyeR, 0.72f); ScaleT(pupL, 0.85f); ScaleT(pupR, 0.85f); break;
                case "dormilon":
                    foreach (var t in new[] { eyeL, eyeR, pupL, pupR }) if (t) { t.position -= up * S * 0.02f; var s = t.localScale; t.localScale = new Vector3(s.x, s.y, s.z * 0.55f); }
                    // parpados: media cupula del color del cuerpo sobre cada ojo
                    var lidC = !string.IsNullOrEmpty(look.color) ? ParseColor(look.color, Color.white) : body.sharedMaterial.GetColor("_BaseColor");
                    foreach (var e in new[] { eyeL, eyeR }) Prim(PrimitiveType.Cube, body.transform, e.position + up * S * 0.045f + face * S * 0.012f, Quaternion.LookRotation(face, up), new Vector3(S * 0.2f, S * 0.07f, S * 0.03f), lidC * 0.92f);
                    break;
                case "bizco":
                    foreach (var p in new[] { pupL, pupR }) if (p) { var toMid = eyeMid - p.position; toMid -= Vector3.Dot(toMid, face) * face; p.position += toMid.normalized * S * 0.035f; }
                    break;
                case "arriba":
                    foreach (var p in new[] { pupL, pupR }) if (p) p.position += up * S * 0.035f;
                    break;
            }
            foreach (var br in new[] { browL, browR })
            {
                if (br == null) continue;
                float side = Mathf.Sign(Vector3.Dot(br.position - eyeMid, Vector3.Cross(up, face)));
                switch (look.brows)
                {
                    case "enfadado": br.rotation = Quaternion.AngleAxis(side * 22f, face) * br.rotation; br.position -= up * S * 0.01f; break;   // extremo interior abajo
                    case "triste": br.rotation = Quaternion.AngleAxis(-side * 20f, face) * br.rotation; break;   // extremo interior arriba
                    case "sorpresa": br.position += up * S * 0.05f; break;
                    case "gruesas": br.localScale = Vector3.Scale(br.localScale, new Vector3(1.15f, 1.9f, 1.9f)); break;
                    case "sin": br.gameObject.SetActive(false); break;
                }
            }
            if (mouth)
            {
                var mpos = mouth.GetComponent<Renderer>() ? mouth.GetComponent<Renderer>().bounds.center : mouth.position;
                var rot = Quaternion.LookRotation(face, up);
                switch (look.mouth)
                {
                    case "grande": ScaleAbout(mouth, 1.5f, mpos); break;
                    case "seria": mouth.gameObject.SetActive(false); Prim(PrimitiveType.Cube, body.transform, mpos + face * S * 0.01f, rot, new Vector3(S * 0.16f, S * 0.022f, S * 0.02f), new Color(0.12f, 0.1f, 0.1f)); break;
                    case "o": mouth.gameObject.SetActive(false); Prim(PrimitiveType.Sphere, body.transform, mpos + face * S * 0.01f, rot, new Vector3(S * 0.09f, S * 0.11f, S * 0.03f), new Color(0.15f, 0.08f, 0.09f)); break;
                    case "dientes":
                        ScaleAbout(mouth, 1.3f, mpos);
                        Prim(PrimitiveType.Cube, body.transform, mpos + face * S * 0.012f + up * S * 0.005f, rot, new Vector3(S * 0.12f, S * 0.035f, S * 0.02f), new Color(0.98f, 0.98f, 0.96f));
                        break;
                    case "sin": mouth.gameObject.SetActive(false); break;
                }
            }
            ApplyExtra(model, look, anchor);
        }

        static void ApplyExtra(Transform model, BrainLook look, Anchor an)
        {
            if (look.extra == "ninguno") return;
            float k = model.lossyScale.x;
            Vector3 P(Vector3 local) => model.TransformPoint(local);
            var up = model.up; var face = model.forward; var right = model.right;
            var p = Find(model, an.part) ?? model;
            var rot = Quaternion.LookRotation(face, up);
            float W = an.headR.x * 2 * k;                          // ancho de la cabeza
            float S = Mathf.Max(an.headR.x, an.headR.z) * 2 * k;   // tamano de referencia
            var top = P(new Vector3(an.head.x, an.top, an.head.z));
            var eyeMid = P(new Vector3(0, an.eyeY, an.eyeZ));
            switch (look.extra)
            {
                case "gorra":
                    Prim(PrimitiveType.Sphere, p, top - up * S * 0.06f, rot, new Vector3(W * 0.98f, S * 0.4f, S * 0.98f), new Color(0.85f, 0.2f, 0.2f));
                    Prim(PrimitiveType.Cube, p, top - up * S * 0.06f + face * S * 0.55f, rot * Quaternion.Euler(-8, 0, 0), new Vector3(W * 0.72f, S * 0.035f, S * 0.42f), new Color(0.78f, 0.16f, 0.16f));
                    Prim(PrimitiveType.Sphere, p, top + up * S * 0.13f, rot, Vector3.one * S * 0.07f, Color.white);
                    break;
                case "gafas":
                {
                    var dark = new Color(0.1f, 0.1f, 0.13f);
                    float dx = an.eyeDX * k, lens = Mathf.Max(an.eyeR * 2.6f * k, dx * 1.25f);
                    var at = eyeMid + face * Mathf.Max(an.eyeR * 0.6f * k, 0.012f * k);
                    foreach (var sgn in new[] { -1, 1 })
                        Prim(PrimitiveType.Cylinder, p, at + right * sgn * dx, rot * Quaternion.Euler(90, 0, 0), new Vector3(lens, lens * 0.05f, lens * 0.8f), dark);
                    Prim(PrimitiveType.Cube, p, at, rot, new Vector3(Mathf.Max(0.01f * k, dx * 2 - lens), lens * 0.1f, lens * 0.08f), dark);
                    break;
                }
                case "pajarita":
                {
                    var c = new Color(0.86f, 0.18f, 0.3f);
                    var at = P(an.neck);
                    float b = Mathf.Clamp(S * 0.22f, 0.04f * k, 0.12f * k);
                    foreach (var sgn in new[] { -1, 1 })
                        Prim(PrimitiveType.Cube, p, at + right * sgn * b * 0.75f, rot * Quaternion.Euler(0, 0, 45), new Vector3(b, b, b * 0.35f), c);
                    Prim(PrimitiveType.Sphere, p, at + face * b * 0.1f, rot, Vector3.one * b * 0.6f, c * 0.85f);
                    break;
                }
                case "corona":
                {
                    var gold = new Color(1f, 0.8f, 0.2f);
                    float R = W * 0.42f;
                    Prim(PrimitiveType.Cylinder, p, top + up * S * 0.03f, rot, new Vector3(R * 2, S * 0.05f, R * 2), gold, 0.15f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i / 5f * Mathf.PI * 2;
                        var q = top + up * S * 0.12f + (Mathf.Cos(a) * right + Mathf.Sin(a) * face) * R * 0.85f;
                        Prim(PrimitiveType.Sphere, p, q, rot, new Vector3(S * 0.09f, S * 0.16f, S * 0.09f), gold, 0.15f);
                    }
                    Prim(PrimitiveType.Sphere, p, top + up * S * 0.05f + face * R, rot, Vector3.one * S * 0.07f, new Color(0.85f, 0.15f, 0.25f), 0.3f);
                    break;
                }
                case "antena":
                    Prim(PrimitiveType.Cylinder, p, top + up * S * 0.16f, rot, new Vector3(S * 0.03f, S * 0.17f, S * 0.03f), new Color(0.3f, 0.3f, 0.35f));
                    Prim(PrimitiveType.Sphere, p, top + up * S * 0.36f, rot, Vector3.one * S * 0.1f, new Color(1f, 0.3f, 0.3f), 0.8f);
                    break;
                case "lazo":
                {
                    var c = new Color(0.95f, 0.45f, 0.65f);
                    var at = top + up * S * 0.02f + right * W * 0.3f;
                    foreach (var sgn in new[] { -1, 1 })
                        Prim(PrimitiveType.Sphere, p, at + right * sgn * S * 0.09f, rot * Quaternion.Euler(0, 0, sgn * 20), new Vector3(S * 0.16f, S * 0.11f, S * 0.07f), c);
                    Prim(PrimitiveType.Sphere, p, at, rot, Vector3.one * S * 0.07f, c * 0.85f);
                    break;
                }
                case "chistera":
                {
                    var blk = new Color(0.12f, 0.11f, 0.13f);
                    float R = W * 0.4f;
                    Prim(PrimitiveType.Cylinder, p, top + up * S * 0.01f, rot, new Vector3(R * 2.2f, S * 0.015f, R * 2.2f), blk);
                    Prim(PrimitiveType.Cylinder, p, top + up * S * 0.24f, rot, new Vector3(R * 1.45f, S * 0.22f, R * 1.45f), blk);
                    Prim(PrimitiveType.Cylinder, p, top + up * S * 0.07f, rot, new Vector3(R * 1.48f, S * 0.04f, R * 1.48f), new Color(0.8f, 0.2f, 0.25f));
                    break;
                }
                case "bigote":
                {
                    var c = new Color(0.25f, 0.16f, 0.1f);
                    var at = Vector3.Lerp(P(an.mouth), eyeMid, 0.35f) + face * 0.012f * k;
                    float m = Mathf.Clamp(S * 0.15f, 0.025f * k, 0.09f * k);
                    foreach (var sgn in new[] { -1, 1 })
                        Prim(PrimitiveType.Sphere, p, at + right * sgn * m * 0.48f, rot * Quaternion.Euler(0, 0, -sgn * 12), new Vector3(m, m * 0.33f, m * 0.27f), c);
                    break;
                }
                case "auriculares":
                {
                    var c = new Color(0.2f, 0.22f, 0.28f);
                    var hc = P(an.head);
                    float hw = an.headR.x * k;
                    float hTop = Vector3.Dot(top - hc, up);
                    Prim(PrimitiveType.Cube, p, top + up * S * 0.03f, rot, new Vector3(hw * 2 + S * 0.12f, S * 0.05f, S * 0.08f), c);
                    foreach (var sgn in new[] { -1, 1 })
                    {
                        Prim(PrimitiveType.Cube, p, hc + right * sgn * (hw + S * 0.04f) + up * hTop * 0.5f, rot, new Vector3(S * 0.04f, hTop, S * 0.07f), c);
                        Prim(PrimitiveType.Cylinder, p, hc + right * sgn * (hw + S * 0.05f), Quaternion.LookRotation(face, right * sgn), new Vector3(S * 0.28f, S * 0.05f, S * 0.28f), new Color(0.3f, 0.75f, 0.95f));
                    }
                    break;
                }
            }
        }
    }
}
