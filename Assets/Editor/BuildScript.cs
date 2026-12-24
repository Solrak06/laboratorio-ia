// Genera materiales URP, prefabs (desde los FBX de Blender), ajustes de interfaz y escena, y compila:
//   Unity.exe -batchmode -quit -projectPath app/unity -executeMethod LaboratorioIA.BuildScript.Build -logFile build.log
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace LaboratorioIA
{
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Laboratorio.unity";
        const string MatDir = "Assets/Art/Materials", PrefabDir = "Assets/Art/Prefabs";

        // nombre de material en el FBX -> (color sRGB, suavidad, textura, emision)
        static readonly Dictionary<string, (Color c, float smooth, string tex, float emit)> Palette = new Dictionary<string, (Color, float, string, float)>
        {
            ["M_Crema"] = (new Color32(0xF4, 0xEA, 0xDA, 255), 0.35f, null, 0), ["M_CremaOscuro"] = (new Color32(0xE2, 0xD3, 0xBE, 255), 0.3f, null, 0),
            ["M_Blanco"] = (new Color32(0xFB, 0xF8, 0xF3, 255), 0.45f, null, 0), ["M_Naranja"] = (new Color32(0xF0, 0x7A, 0x22, 255), 0.5f, null, 0),
            ["M_Turquesa"] = (new Color32(0x2B, 0xB3, 0xA8, 255), 0.55f, null, 0), ["M_Amarillo"] = (new Color32(0xF8, 0xC2, 0x3A, 255), 0.5f, null, 0),
            ["M_Rojo"] = (new Color32(0xE0, 0x46, 0x3A, 255), 0.55f, null, 0), ["M_Gris"] = (new Color32(0x5E, 0x60, 0x66, 255), 0.5f, null, 0),
            ["M_GrisClaro"] = (new Color32(0xB9, 0xBC, 0xC0, 255), 0.6f, null, 0), ["M_Verde"] = (new Color32(0x57, 0xC2, 0x6B, 255), 0.45f, null, 0),
            ["M_VerdeClaro"] = (new Color32(0xA6, 0xE8, 0xA6, 255), 0.5f, null, 0.25f), ["M_Hoja"] = (new Color32(0x4A, 0x9E, 0x50, 255), 0.3f, null, 0),
            ["M_HojaClara"] = (new Color32(0x86, 0xC4, 0x6A, 255), 0.3f, null, 0), ["M_Rata"] = (new Color32(0xAD, 0xB1, 0xBB, 255), 0.3f, null, 0),
            ["M_RataClaro"] = (new Color32(0xE2, 0xE3, 0xE7, 255), 0.25f, null, 0), ["M_Rosa"] = (new Color32(0xF2, 0xA3, 0xB3, 255), 0.4f, null, 0),
            ["M_Negro"] = (new Color32(0x1E, 0x1E, 0x22, 255), 0.85f, null, 0), ["M_Terracota"] = (new Color32(0xD9, 0x8C, 0x66, 255), 0.25f, null, 0),
            ["M_Pared"] = (new Color32(0xE6, 0xEC, 0xEF, 255), 0.15f, null, 0), ["M_ParedBaja"] = (new Color32(0x8C, 0xBF, 0xBD, 255), 0.25f, null, 0),
            ["M_Suelo"] = (new Color32(0xDD, 0xD6, 0xCB, 255), 0.2f, null, 0), ["M_Pizarra"] = (new Color32(0x22, 0x52, 0x58, 255), 0.15f, null, 0),
            ["M_Metal"] = (new Color32(0xC8, 0xCA, 0xCC, 255), 0.7f, null, 0), ["M_Vidrio"] = (new Color32(0xC6, 0xE7, 0xEA, 255), 0.85f, null, 0),
            ["M_Baldosa"] = (Color.white, 0.25f, "baldosa", 0), ["M_Bandera"] = (Color.white, 0.2f, "bandera", 0),
            ["M_Poster"] = (Color.white, 0.1f, "pizarra", 0), ["M_Cartel"] = (Color.white, 0.2f, "cartel", 0), ["M_SueloSala"] = (Color.white, 0.2f, "suelo_sala", 0),
            ["M_CuboNaranja"] = (new Color32(0xF5, 0x86, 0x2C, 255), 0.55f, null, 0), ["M_OjoBlanco"] = (new Color32(0xFF, 0xFF, 0xFF, 255), 0.8f, null, 0.05f),
            ["M_Piel"] = (new Color32(0xF1, 0xC0, 0x9C, 255), 0.3f, null, 0), ["M_Pelo"] = (new Color32(0x4A, 0x34, 0x26, 255), 0.3f, null, 0),
            ["M_Camiseta"] = (new Color32(0x2C, 0xB4, 0xC2, 255), 0.25f, null, 0), ["M_Pantalon"] = (new Color32(0x4A, 0x55, 0x80, 255), 0.25f, null, 0),
            ["M_Zapato"] = (new Color32(0xF5, 0xF5, 0xF5, 255), 0.4f, null, 0), ["M_CocheRojo"] = (new Color32(0xE8, 0x40, 0x3A, 255), 0.8f, null, 0),
            ["M_Rueda"] = (new Color32(0x26, 0x26, 0x2A, 255), 0.3f, null, 0), ["M_Llanta"] = (new Color32(0xD7, 0xD9, 0xDC, 255), 0.75f, null, 0),
            ["M_Cristal"] = (new Color32(0x8F, 0xCD, 0xE8, 255), 0.9f, null, 0), ["M_Faro"] = (new Color32(0xFF, 0xF1, 0xB8, 255), 0.6f, null, 0.6f),
            ["M_Vestido"] = (new Color32(0xF5, 0x8A, 0x2A, 255), 0.25f, null, 0), ["M_Blusa"] = (new Color32(0xFB, 0xD8, 0x6A, 255), 0.25f, null, 0),
            ["M_LuzVerde"] = (new Color32(0x3E, 0xD9, 0x5E, 255), 0.7f, null, 0), ["M_LuzRoja"] = (new Color32(0xF2, 0x3A, 0x2C, 255), 0.7f, null, 0),
            // rivales de Jimmy y ring de sumo (app/art/blender/animals.py)
            ["M_Perro"] = (new Color32(0xDB, 0x99, 0x54, 255), 0.35f, null, 0), ["M_PerroOscuro"] = (new Color32(0x8C, 0x54, 0x2E, 255), 0.35f, null, 0),
            ["M_PerroClaro"] = (new Color32(0xF7, 0xE0, 0xBD, 255), 0.35f, null, 0), ["M_Cerdo"] = (new Color32(0xF7, 0xA8, 0xB8, 255), 0.4f, null, 0),
            ["M_CerdoOscuro"] = (new Color32(0xE0, 0x78, 0x8F, 255), 0.4f, null, 0), ["M_Ganso"] = (new Color32(0xF7, 0xF7, 0xF2, 255), 0.45f, null, 0),
            ["M_GansoSombra"] = (new Color32(0xCC, 0xD1, 0xD6, 255), 0.45f, null, 0), ["M_Pico"] = (new Color32(0xFA, 0x94, 0x1F, 255), 0.55f, null, 0),
            ["M_Ring"] = (new Color32(0xEB, 0xDB, 0xBD, 255), 0.2f, null, 0), ["M_RingLinea"] = (new Color32(0x80, 0x4D, 0x24, 255), 0.25f, null, 0),
            ["M_RingBorde"] = (new Color32(0xD6, 0xC2, 0xA3, 255), 0.2f, null, 0),
            ["M_Pantalla"] = (new Color32(0x16, 0x3A, 0x44, 255), 0.85f, null, 0.9f), ["M_Colorete"] = (new Color32(0xF6, 0x7E, 0x6E, 255), 0.2f, null, 0), ["M_Paja"] = (new Color32(0xD2, 0xB8, 0x72, 255), 0.15f, null, 0), ["M_MuroZocalo"] = (new Color32(0x4E, 0x57, 0x66, 255), 0.35f, null, 0),
            ["M_MuroRemate"] = (new Color32(0xEE, 0xE3, 0xCF, 255), 0.45f, null, 0),
            // episodios 02-06 (app/art/blender/props2.py)
            ["M_TanqueMarron"] = (new Color32(0x9E, 0x6B, 0x3D, 255), 0.4f, null, 0), ["M_TanqueGris"] = (new Color32(0x94, 0x99, 0xA3, 255), 0.45f, null, 0),
            ["M_TanqueVerde"] = (new Color32(0x33, 0x9E, 0x8C, 255), 0.45f, null, 0), ["M_Oruga"] = (new Color32(0x2E, 0x2B, 0x2B, 255), 0.3f, null, 0),
            ["M_Corcho"] = (new Color32(0xD1, 0xA3, 0x6B, 255), 0.15f, null, 0), ["M_CorchoOscuro"] = (new Color32(0xA8, 0x7A, 0x4D, 255), 0.15f, null, 0),
            ["M_Mueble"] = (new Color32(0x9E, 0x70, 0x4D, 255), 0.3f, null, 0), ["M_Cojin"] = (new Color32(0x5C, 0x8C, 0xB8, 255), 0.2f, null, 0),
            ["M_CocheViejo"] = (new Color32(0x5C, 0x85, 0x80, 255), 0.35f, null, 0), ["M_Oxido"] = (new Color32(0x9E, 0x5C, 0x33, 255), 0.2f, null, 0),
            ["M_PielZombi"] = (new Color32(0x94, 0xC2, 0x75, 255), 0.3f, null, 0), ["M_RopaZombi"] = (new Color32(0x75, 0x66, 0x85, 255), 0.25f, null, 0),
            ["M_PantalonZombi"] = (new Color32(0x52, 0x57, 0x6B, 255), 0.25f, null, 0), ["M_Puerta"] = (new Color32(0x4D, 0xA8, 0x66, 255), 0.4f, null, 0.15f),
            ["M_Marco"] = (new Color32(0xE0, 0xDB, 0xD1, 255), 0.4f, null, 0), ["M_Lona"] = (new Color32(0xC7, 0xDB, 0xEB, 255), 0.2f, null, 0),
            ["M_Cuerda"] = (new Color32(0xDB, 0x38, 0x33, 255), 0.4f, null, 0), ["M_Guante"] = (new Color32(0xDB, 0x29, 0x24, 255), 0.6f, null, 0),
        };

        static Shader Lit => Shader.Find("Laboratorio/Toon");
        static readonly HashSet<string> Glossy = new HashSet<string> { "M_CocheRojo", "M_OjoBlanco", "M_Cristal", "M_Negro", "M_Vidrio", "M_LuzRoja", "M_LuzVerde", "M_Llanta", "M_CuboNaranja" };

        /// Tipo de superficie de cada material: (detalle 0-6, escala, fuerza, transluciencia, suavidad o -1 = la de la tabla).
        /// 1 pelo/tela, 2 metal pintado, 3 madera, 4 goma, 5 piel, 6 piedra (ver Toon.shader).
        static (float, float, float, float, float) Detail(string n)
        {
            if (n.StartsWith("M_Perro") || n.StartsWith("M_Rata")) return (1, 1.0f, 0.15f, 0.25f, 0.15f);
            if (n.StartsWith("M_Cerdo")) return (5, 1.0f, 0.35f, 0.45f, 0.35f);
            if (n.StartsWith("M_Ganso")) return (1, 1.0f, 0.14f, 0.3f, 0.25f);   // plumon liso (antes parecia toalla)
            if (n.StartsWith("M_Tanque")) return (2, 1.0f, 0.6f, 0, 0.55f);
            if (n == "M_Oruga" || n == "M_Rueda") return (4, 1.0f, 0.7f, 0, 0.1f);
            if (n.StartsWith("M_Corcho") || n == "M_Mueble" || n == "M_Marco") return (3, 1.0f, 0.55f, 0, 0.3f);
            if (n == "M_Cojin" || n.StartsWith("M_Ropa") || n.StartsWith("M_Pantalon") || n == "M_Camiseta" || n == "M_Blusa" || n == "M_Vestido" || n == "M_Lona" || n == "M_Cuerda" || n == "M_Pelo") return (1, 1.2f, 0.07f, 0, 0.12f);   // tejido fino, sin aspecto de rizo
            if (n == "M_PielZombi" || n == "M_Piel") return (5, 1.0f, 0.4f, 0.4f, 0.3f);
            if (n == "M_CocheViejo" || n == "M_Oxido" || n == "M_CocheRojo" || n == "M_Metal" || n == "M_Llanta") return (2, 1.0f, 0.5f, 0, 0.6f);
            if (n == "M_Guante") return (5, 1.2f, 0.25f, 0, 0.7f);
            if (n == "M_Paja") return (3, 2.5f, 0.6f, 0, 0.1f);          // fibras de paja (vetas finas)
            if (n == "M_MuroZocalo") return (6, 1.5f, 0.3f, 0, 0.35f);
            if (n == "M_Blanco") return (6, 0.8f, 0.12f, 0, -1);           // yeso/plastico con poro muy suave
            if (n == "M_Ring" || n == "M_RingBorde" || n == "M_RingLinea" || n == "M_Suelo" || n == "M_Pared") return (6, 0.6f, 0.3f, 0, 0.15f);
            if (n == "M_CuboNaranja") return (0, 1, 0, 0.25f, 0.62f);   // Jimmy: plastico liso y blando
            if (n == "M_Pico" || n == "M_Rosa") return (5, 1.0f, 0.25f, 0.4f, 0.5f);
            return (0, 1, 0, 0, -1);
        }

        static readonly string[] CharacterMats = { "M_Rata", "M_Cubo", "M_Perro", "M_Cerdo", "M_Ganso", "M_Tanque", "M_PielZombi", "M_RopaZombi", "M_PantalonZombi", "M_Piel", "M_Camiseta", "M_Pantalon", "M_Pico", "M_Rosa", "M_Guante", "M_Colorete" };

        static Material LitMat(string name, Color c, float smooth, Texture2D tex = null, float emit = 0)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = Lit;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            // tinte de sombra calido-violaceo (estilo ilustrado) y brillo duro en superficies lisas
            Color.RGBToHSV(c, out var hh, out var ss, out var vv);
            var shade = Color.HSVToRGB(Mathf.Repeat(hh - 0.03f, 1f), Mathf.Clamp01(ss * 1.15f + 0.05f), vv * 0.72f);
            m.SetColor("_ShadeColor", new Color(shade.r / Mathf.Max(0.05f, c.r), shade.g / Mathf.Max(0.05f, c.g), shade.b / Mathf.Max(0.05f, c.b)) * 1f);
            m.SetColor("_ShadeColor", new Color(0.82f, 0.75f, 0.79f));
            m.SetFloat("_ShadeThreshold", 0.42f);
            m.SetFloat("_SpecStrength", Glossy.Contains(name) ? 0.45f : 0f);
            m.SetFloat("_RimStrength", 0.16f);
            if (tex) { m.SetTexture("_BaseMap", tex); }
            m.SetColor("_EmissionColor", emit > 0 ? c * emit : Color.black);
            // sombreado v2: microdetalle procedural, luz envolvente y transluciencia segun el tipo de superficie
            var (kind, scale, strength, sss, gloss) = Detail(name);
            m.SetFloat("_DetailKind", kind); m.SetFloat("_DetailScale", scale); m.SetFloat("_DetailStrength", strength);
            m.SetFloat("_Subsurface", sss); m.SetFloat("_Smoothness", gloss >= 0 ? gloss : smooth);
            m.SetFloat("_ShadeSoftness", 0.22f); m.SetFloat("_Wrap", 0.45f);
            // los personajes llevan un borde de luz mucho mas marcado (se separan del fondo); el decorado, el de siempre
            bool personaje = CharacterMats.Any(p => name.StartsWith(p));
            m.SetFloat("_RimStrength", personaje ? 0.45f : 0.12f);
            m.SetColor("_RimColor", personaje ? new Color(0.96f, 0.98f, 1f) : new Color(1f, 0.96f, 0.9f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// Material de las copias "fantasma" (asi el sombreador transparente entra en la build).
        static Material CopyGhostMat()
        {
            string path = $"{MatDir}/Copia_Fantasma.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Laboratorio/ToonGhost");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetFloat("_Alpha", 0.32f); m.SetColor("_ShadeColor", new Color(0.82f, 0.75f, 0.79f)); m.SetFloat("_ShadeThreshold", 0.42f); m.SetFloat("_RimStrength", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material LavaMat()
        {
            string path = $"{MatDir}/Lava.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Laboratorio/Lava");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetFloat("_Glow", 1.25f); m.SetColor("_Hot", new Color(1f, 0.78f, 0.25f)); m.SetColor("_Mid", new Color(0.95f, 0.3f, 0.04f)); m.SetColor("_Crust", new Color(0.28f, 0.06f, 0.03f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SpriteMat(string name, Color c, Texture2D tex = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
            m.color = c; if (tex) m.mainTexture = tex;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Tex(string name)
        {
            string path = $"Assets/Art/Textures/{name}.png";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel != 8))
            { imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.mipmapEnabled = true; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D SoftDisc(string path, bool ring = false)
        {
            if (!File.Exists(path))
            {
                int s = 128; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f + 0.5f) / (s / 2f), dy = (y - s / 2f + 0.5f) / (s / 2f), d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = ring ? Mathf.Clamp01(1 - Mathf.Abs(d - 0.8f) * 8f) : Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d) ;
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                File.WriteAllBytes(path, t.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void SetupUrp()
        {
            var rp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; }
            Debug.Log("URP asignado: " + (rp != null ? rp.name : "NO ENCONTRADO"));
        }

        static List<GameObject> BuildPrefabs(Dictionary<string, Material> mats)
        {
            Directory.CreateDirectory(PrefabDir);
            var result = new List<GameObject>();
            foreach (var fbx in Directory.GetFiles("Assets/Art/Models", "*.fbx"))
            {
                var path = fbx.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp != null && (imp.importCameras || imp.importLights || imp.importAnimation))
                { imp.importCameras = false; imp.importLights = false; imp.importAnimation = false; imp.SaveAndReimport(); }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                string name = Path.GetFileNameWithoutExtension(path);
                // el FBX llega girado 180 grados respecto a Blender: se envuelve para que +Z sea el frente
                var wrapper = new GameObject(name);
                inst.transform.SetParent(wrapper.transform, false);
                inst.transform.localRotation = Quaternion.Euler(0, 180, 0);
                inst = wrapper;
                int missing = 0;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var sm = r.sharedMaterials;
                    for (int i = 0; i < sm.Length; i++)
                    {
                        string mn = sm[i] ? sm[i].name.Replace(" (Instance)", "") : "";
                        int dot = mn.IndexOf('.'); if (dot > 0) mn = mn.Substring(0, dot);
                        if (mats.TryGetValue(mn, out var m)) sm[i] = m; else { missing++; sm[i] = mats["M_Blanco"]; }
                    }
                    r.sharedMaterials = sm;
                    r.shadowCastingMode = name == "Sala" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                var b = new Bounds(); bool first = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                Debug.Log($"PREFAB {name}: limites centro {b.center} tamano {b.size} materiales sin mapa {missing}");
                if (name != "Sala") AddOutlines(inst, name);
                var pf = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{name}.prefab");
                Object.DestroyImmediate(inst);
                result.Add(pf);
            }
            return result;
        }

        static Material outlineChar, outlineProp;
        static readonly HashSet<string> CharacterPrefabs = new HashSet<string> { "Cubo", "Rata", "Persona", "Coche", "Muneca", "Semaforo", "Meta", "Perro", "Cerdo", "Ganso", "Tanque_Jimmy", "Tanque_Marron", "Tanque_Gris", "Tanque_Verde", "Zombi", "Saco", "Guante" };

        /// Contorno de tinta: copia de cada malla con el sombreador de casco invertido.
        static void AddOutlines(GameObject root, string name)
        {
            if (outlineChar == null)
            {
                outlineChar = new Material(Shader.Find("Laboratorio/Outline")); outlineChar.SetFloat("_Width", 0.0038f);
                AssetDatabase.CreateAsset(outlineChar, $"{MatDir}/Contorno_Personaje.mat");
                outlineProp = new Material(Shader.Find("Laboratorio/Outline")); outlineProp.SetFloat("_Width", 0.0016f);
                AssetDatabase.CreateAsset(outlineProp, $"{MatDir}/Contorno_Pieza.mat");
            }
            var mat = CharacterPrefabs.Contains(name) ? outlineChar : outlineProp;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.Contains("Suelo") || mf.name.Contains("Franja") || mf.name.Contains("Bigotes")) continue;
                var go = new GameObject("contorno");
                go.transform.SetParent(mf.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            }
        }

        static Material[] FxMaterials()
        {
            var list = new List<Material>();
            foreach (var n in new[] { "fx_alerta", "fx_duda", "fx_zzz", "fx_feliz", "fx_estrella", "fx_humo", "fx_confeti" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{n}.png");
                var imp = AssetImporter.GetAtPath($"Assets/Art/Textures/{n}.png") as TextureImporter;
                if (imp != null && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
                var m = SpriteMat(n, Color.white, t);
                m.name = n;
                list.Add(m);
            }
            return list.ToArray();
        }

        static Texture2D[] UiTextures()
        {
            var list = new List<Texture2D>();
            foreach (var dir in new[] { "Assets/UI/Images", "Assets/UI/Icons", "Assets/UI/Cards" })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.png"))
                {
                    var p = f.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (imp != null && (imp.textureType != TextureImporterType.Default || !imp.alphaIsTransparency || imp.mipmapEnabled))
                    { imp.textureType = TextureImporterType.Default; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport(); }
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    if (t) list.Add(t);
                }
            }
            return list.ToArray();
        }

        static VolumeProfile PostProfile()
        {
            const string path = "Assets/Settings/Laboratorio_Posproceso.asset";
            AssetDatabase.DeleteAsset(path);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, path);
            T Add<T>() where T : VolumeComponent { var c = prof.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, prof); return c; }
            var tm = Add<UnityEngine.Rendering.Universal.Tonemapping>(); tm.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
            var ca = Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
            ca.postExposure.Override(-0.15f); ca.contrast.Override(12f); ca.saturation.Override(14f);
            var bl = Add<UnityEngine.Rendering.Universal.Bloom>(); bl.intensity.Override(0.25f); bl.threshold.Override(1.05f); bl.scatter.Override(0.6f);
            var vg = Add<UnityEngine.Rendering.Universal.Vignette>(); vg.intensity.Override(0.16f); vg.smoothness.Override(0.5f);
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            return prof;
        }

        [MenuItem("Laboratorio IA/Generar escena")]
        public static void CreateScene()
        {
            SetupUrp();
            var mats = new Dictionary<string, Material>();
            foreach (var kv in Palette) mats[kv.Key] = LitMat(kv.Key, kv.Value.c, kv.Value.smooth, kv.Value.tex != null ? Tex(kv.Value.tex) : null, kv.Value.emit);
            outlineChar = null; outlineProp = null;
            AssetDatabase.DeleteAsset($"{MatDir}/Contorno_Personaje.mat"); AssetDatabase.DeleteAsset($"{MatDir}/Contorno_Pieza.mat");
            var prefabs = BuildPrefabs(mats);

            Directory.CreateDirectory("Assets/Art/Textures");
            var tile = LitMat("Suelo_Baldosa", Color.white, 0.25f, Tex("baldosa"));
            var line = SpriteMat("Linea", Color.white);
            var shadow = SpriteMat("SombraContacto", new Color(0.25f, 0.2f, 0.15f, 0.42f), SoftDisc("Assets/Art/Textures/sombra_suave.png"));
            var start = LitMat("Inicio", new Color32(0x2B, 0xB3, 0xA8, 255), 0.4f);
            var finish = LitMat("LineaMeta", new Color32(0xF0, 0x7A, 0x22, 255), 0.4f);
            var ghost = SpriteMat("CursorEditor", new Color(0.94f, 0.48f, 0.13f, 0.55f), SoftDisc("Assets/Art/Textures/anillo.png", true));
            var glow = LitMat("BrilloMeta", new Color32(0xA6, 0xE8, 0xA6, 255), 0.5f, null, 0.6f);

            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/Panel.asset");
            if (ps == null) { ps = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(ps, "Assets/UI/Panel.asset"); }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1600, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Theme.tss");
            EditorUtility.SetDirty(ps);

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            var app = new GameObject("LaboratorioIA").AddComponent<GameApp>();
            app.prefabs = prefabs.ToArray();
            app.icons = UiTextures();
            app.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Lab.uss");
            app.tallerSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Taller.uss");
            app.panelSettings = ps;
            app.fxMats = FxMaterials();
            app.tileMat = tile; app.lineMat = line; app.shadowMat = shadow; app.startMat = start; app.finishMat = finish; app.ghostMat = ghost; app.goalGlowMat = glow;
            app.copyGhostMat = CopyGhostMat();
            app.lavaMat = LavaMat();
            // volumen global de posproceso (perfil por defecto de la plantilla URP)
            var volGo = new GameObject("Posproceso");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = PostProfile();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"ESCENA lista: {prefabs.Count} prefabs, {app.icons.Length} imagenes de interfaz, estilo {(app.styleSheet ? "ok" : "FALTA")}");
        }

        /// Destino de compilacion. Nunca puede ser la carpeta del ejecutable de referencia (solo lectura).
        static string SafeOutput()
        {
            string outPath = Path.GetFullPath("Build/LaboratorioIAEstudio.exe");
            string projectRoot = Path.GetFullPath(".");
            string protectedDir = Path.GetFullPath(Path.Combine(projectRoot, "..", "unity", "Build"));
            if (outPath.StartsWith(protectedDir, System.StringComparison.OrdinalIgnoreCase) || projectRoot.EndsWith(Path.DirectorySeparatorChar + "unity"))
                throw new System.Exception("CANDADO: el destino apunta a la referencia protegida (app/unity/Build). Compilacion cancelada.");
            return outPath;
        }

        [MenuItem("Laboratorio IA/Compilar Windows")]
        public static void Build()
        {
            CreateScene();
            PlayerSettings.companyName = "Laboratorio IA";
            PlayerSettings.productName = "Laboratorio IA Estudio";   // datos y preferencias separados de la referencia
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = SafeOutput(),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"BUILD_RESULT {report.summary.result} errores={report.summary.totalErrors} " +
                      $"tamano={report.summary.totalSize} ruta={report.summary.outputPath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
