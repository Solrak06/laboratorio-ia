// Representacion visual de un agente: modelo de Blender + animacion caricaturesca segun su movimiento real.
// La posicion SIEMPRE viene de la simulacion (WorldEnv); aqui solo se interpola y se anima.
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public class AgentView : MonoBehaviour
    {
        public CharacterKind kind;
        public Transform model;
        Transform body, tail, eyeL, eyeR, pupilL, pupilR, armL, armR, legL, legR, happyEyes, xEyes, mouth;
        readonly List<Transform> feet = new List<Transform>(), wheels = new List<Transform>();
        Vector3 prevPos, curPos; float prevYaw, curYaw;
        float speed, turn, prevSpeed, phase, blinkTimer = 2f, stateTime, squash, idleTimer = 2f;
        public enum State { Activo, Eliminado, Meta, Tiempo }
        public State state = State.Activo;
        public bool idleFun;              // menu: saltitos y burbujas al azar
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        Transform shadow, bubble, starsRoot;
        float bubbleTime, bubbleLife;
        ParticleSystem confetti, puff, dust;
        public LineRenderer trail;
        readonly List<Vector3> trailPts = new List<Vector3>();
        float headHeight = 0.7f;

        public static AgentView Create(CharacterKind kind, GameObject prefab, Transform parent, Material shadowMat, Material lineMat, Color trailColor, BrainLook look = null)
        {
            var go = new GameObject("Agente_" + kind);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<AgentView>();
            v.kind = kind;
            v.model = Instantiate(prefab, go.transform).transform;
            v.model.localPosition = Vector3.zero;
            float scale = kind == CharacterKind.Rata ? 1.3f : 1f;   // la rata se dibuja algo mayor (colisionador 0,2 m)
            v.model.localScale = Vector3.one * scale;
            v.headHeight = kind switch { CharacterKind.Persona => 1.55f, CharacterKind.Rata => 0.62f, CharacterKind.Coche => 0.8f, _ => 0.85f };
            Looks.Apply(v.model, look);   // aspecto del cerebro guardado (antes de guardar las posiciones de reposo)
            v.Bind();
            // sombra de contacto suave
            var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(0, 0.012f, 0);
            sh.transform.localRotation = Quaternion.Euler(90, 0, 0);
            float r = CharacterSpec.Get(kind).radius * 2.6f * scale;
            sh.transform.localScale = new Vector3(r, r * (kind == CharacterKind.Coche ? 1.6f : 1.2f), 1);
            sh.GetComponent<Renderer>().sharedMaterial = shadowMat;
            sh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.shadow = sh.transform;
            // estela del recorrido
            var lr = new GameObject("Estela").AddComponent<LineRenderer>();
            lr.transform.SetParent(parent, false);
            lr.sharedMaterial = lineMat;
            lr.widthMultiplier = 0.07f;
            lr.numCapVertices = 3; lr.numCornerVertices = 3;
            lr.startColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0.1f);
            lr.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0.8f);
            lr.positionCount = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.trail = lr;
            v.renderers = v.model.GetComponentsInChildren<Renderer>();
            v.mpb = new MaterialPropertyBlock();
            // efectos
            v.confetti = Fx.Confetti(go.transform); v.confetti.transform.localPosition = new Vector3(0, v.headHeight * 0.7f, 0);
            v.puff = Fx.Puff(go.transform); v.puff.transform.localPosition = new Vector3(0, 0.25f, 0);
            v.dust = Fx.Dust(go.transform); v.dust.transform.localPosition = new Vector3(0, 0.03f, -0.15f);
            return v;
        }

        Transform Find(string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        void Bind()
        {
            switch (kind)
            {
                case CharacterKind.Cubo:
                    body = Find("Cubo_Cuerpo"); eyeL = Find("Cubo_OjoI"); eyeR = Find("Cubo_OjoD");
                    pupilL = Find("Cubo_PupilaI"); pupilR = Find("Cubo_PupilaD");
                    happyEyes = Find("Cubo_OjosFeliz"); xEyes = Find("Cubo_OjosX"); mouth = Find("Cubo_Boca"); break;
                case CharacterKind.Rata:
                    body = Find("Rata_Cuerpo"); tail = Find("Rata_Cola");
                    foreach (var n in new[] { "Rata_PataDI", "Rata_PataDD", "Rata_PataTI", "Rata_PataTD" }) { var f = Find(n); if (f) feet.Add(f); }
                    break;
                case CharacterKind.Persona:
                    body = Find("Persona_Cuerpo"); armL = Find("Persona_BrazoI"); armR = Find("Persona_BrazoD");
                    legL = Find("Persona_PiernaI"); legR = Find("Persona_PiernaD"); break;
                case CharacterKind.Coche:
                    body = Find("Coche_Carroceria");
                    foreach (var n in new[] { "Coche_RuedaDI", "Coche_RuedaDD", "Coche_RuedaTI", "Coche_RuedaTD" }) { var f = Find(n); if (f) wheels.Add(f); }
                    break;
            }
            CacheRest();
            SetExpression(0);
        }

        readonly Dictionary<Transform, (Vector3 p, Quaternion r, Vector3 s)> rest = new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();
        void CacheRest() { foreach (var t in model.GetComponentsInChildren<Transform>(true)) rest[t] = (t.localPosition, t.localRotation, t.localScale); }
        Quaternion R(Transform t) => rest.TryGetValue(t, out var v) ? v.r : Quaternion.identity;
        Vector3 P(Transform t) => rest.TryGetValue(t, out var v) ? v.p : Vector3.zero;
        Vector3 S(Transform t) => rest.TryGetValue(t, out var v) ? v.s : Vector3.one;

        /// 0 normal, 1 feliz, 2 mareado (solo el cubo tiene ojos intercambiables)
        void SetExpression(int e)
        {
            if (happyEyes) happyEyes.gameObject.SetActive(e == 1);
            if (xEyes) xEyes.gameObject.SetActive(e == 2);
            foreach (var t in new[] { eyeL, eyeR, pupilL, pupilR }) if (t) t.gameObject.SetActive(e == 0);
        }

        public static Vector3 W(double x, double y) => new Vector3((float)x, 0, (float)y);
        public static float Yaw(double heading) => 90f - (float)(heading * Mathf.Rad2Deg);

        /// Llamar cuando la simulacion avanza una decision.
        public void PushState(WorldEnv e, bool resetInterp = false) => PushState(e.x, e.y, e.heading, (float)(e.v / e.spec.maxSpeed), (float)(e.w / e.spec.turnRate), resetInterp);

        /// vel y giro van de -1 a 1 (fraccion del maximo del personaje).
        public void PushState(double x, double y, double heading, float vel, float giro, bool resetInterp)
        {
            prevPos = resetInterp ? W(x, y) : curPos; prevYaw = resetInterp ? Yaw(heading) : curYaw;
            curPos = W(x, y); curYaw = Yaw(heading);
            prevSpeed = speed;
            speed = vel; turn = giro;
            if (Mathf.Abs(speed) - Mathf.Abs(prevSpeed) > 0.35f) squash = -0.18f;     // arranque: estirar
            else if (Mathf.Abs(prevSpeed) - Mathf.Abs(speed) > 0.35f) squash = 0.2f;  // frenazo: aplastar
            if (resetInterp)
            {
                trailPts.Clear(); state = State.Activo; stateTime = 0; SetTint(Color.white, 0); SetExpression(0);
                HideBubble(); if (starsRoot) starsRoot.gameObject.SetActive(false);
            }
            trailPts.Add(curPos + Vector3.up * 0.04f);
            if (trailPts.Count > 600) trailPts.RemoveAt(0);
        }

        /// Coloca al agente quieto (menu / escaparate).
        public void Place(float x, float y, float heading)
        {
            prevPos = curPos = W(x, y); prevYaw = curYaw = Yaw(heading);
            speed = 0; turn = 0; state = State.Activo;
            transform.localPosition = curPos; transform.localRotation = Quaternion.Euler(0, curYaw, 0);
        }

        public void SetOutcome(State s)
        {
            if (state != State.Activo) return;
            state = s; stateTime = 0;
            switch (s)
            {
                case State.Eliminado:
                    SetTint(new Color(0.62f, 0.62f, 0.66f), 0.55f); SetExpression(2);
                    puff.Emit(10); ShowEmote("fx_alerta", 0.8f); if (starsRoot) starsRoot.gameObject.SetActive(false); break;
                case State.Meta:
                    SetExpression(1); confetti.Emit(55); ShowEmote("fx_feliz", 1.8f); break;
                case State.Tiempo:
                    ShowEmote("fx_zzz", 2.2f); break;
            }
        }

        // ------------------------------------------------------------------ burbujas
        public void ShowEmote(string mat, float life = 1.3f)
        {
            if (Fx.Mat(mat) == null) return;
            if (bubble == null) { bubble = Fx.Quad(mat, transform, 0.55f); }
            bubble.GetComponent<Renderer>().sharedMaterial = Fx.Mat(mat);
            bubble.gameObject.SetActive(true);
            bubbleTime = 0; bubbleLife = life;
        }
        void HideBubble() { if (bubble) bubble.gameObject.SetActive(false); }

        void ShowStars()
        {
            if (starsRoot == null)
            {
                starsRoot = new GameObject("Estrellas").transform; starsRoot.SetParent(transform, false);
                for (int i = 0; i < 3; i++) Fx.Quad("fx_estrella", starsRoot, 0.16f);
            }
            starsRoot.gameObject.SetActive(true);
        }

        void SetTint(Color c, float amount)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_BaseColor")) continue;
                r.GetPropertyBlock(mpb);
                if (amount <= 0) mpb.Clear(); else mpb.SetColor("_BaseColor", Color.Lerp(r.sharedMaterial.GetColor("_BaseColor"), c, amount));
                r.SetPropertyBlock(mpb);
            }
        }

        bool dim;
        /// Material base de las copias "fantasma" (sombreador Laboratorio/ToonGhost). Lo asigna GameApp.
        public static Material GhostTemplate;
        static readonly Dictionary<Material, Material> ghostMats = new Dictionary<Material, Material>();
        Material[][] solidMats;

        static Material GhostOf(Material m)
        {
            if (m == null || GhostTemplate == null) return m;
            if (ghostMats.TryGetValue(m, out var g) && g) return g;
            g = new Material(GhostTemplate) { name = m.name + " (copia)" };
            foreach (var prop in new[] { "_BaseColor", "_ShadeColor", "_EmissionColor" }) if (m.HasProperty(prop)) g.SetColor(prop, m.GetColor(prop));
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")) g.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
            return ghostMats[m] = g;
        }

        /// Copia secundaria: semitransparente (sin contorno ni sombra) para distinguir al protagonista, que se ve normal.
        public void SetDim(bool on)
        {
            if (dim == on) return;
            dim = on;
            if (renderers == null) return;
            if (solidMats == null) { solidMats = new Material[renderers.Length][]; for (int i = 0; i < renderers.Length; i++) if (renderers[i]) solidMats[i] = renderers[i].sharedMaterials; }
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i]; if (r == null || r is ParticleSystemRenderer || r.name.StartsWith("fx_")) continue;
                if (r.name == "contorno") { r.enabled = !on; continue; }
                var src = solidMats[i];
                if (src == null) continue;
                if (!on) r.sharedMaterials = src;
                else { var gm = new Material[src.Length]; for (int k = 0; k < src.Length; k++) gm[k] = GhostOf(src[k]); r.sharedMaterials = gm; }
                r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (trail) trail.widthMultiplier = on ? 0.03f : 0.07f;
        }

        public void ShowTrail(bool on)
        {
            trail.enabled = on;
            if (on) { trail.positionCount = trailPts.Count; trail.SetPositions(trailPts.ToArray()); }
        }

        // ------------------------------------------------------------------ animacion
        /// f = fraccion (0..1) entre la decision anterior y la actual.
        public void Animate(float f, float dt, float simSpeed)
        {
            AnimateInner(f, dt, simSpeed);
            KeepAboveGround();
        }

        /// Ninguna animacion (inclinarse, caer, aplastarse) puede meter el modelo bajo el suelo:
        /// se mide su punto mas bajo y se eleva lo necesario.
        void KeepAboveGround()
        {
            if (renderers == null || renderers.Length == 0) return;
            float minY = float.MaxValue;
            foreach (var r in renderers) if (r && r.enabled && r.gameObject.activeInHierarchy) minY = Mathf.Min(minY, r.bounds.min.y);
            if (minY == float.MaxValue) return;
            float ground = transform.position.y + 0.015f;   // el suelo esta a 0,003: margen para que no parpadee
            if (minY < ground) model.position += Vector3.up * (ground - minY);
        }

        void AnimateInner(float f, float dt, float simSpeed)
        {
            stateTime += dt;
            float yaw = Mathf.LerpAngle(prevYaw, curYaw, f);
            transform.localPosition = Vector3.Lerp(prevPos, curPos, f);
            transform.localRotation = Quaternion.Euler(0, yaw, 0);
            float sp = Mathf.Abs(speed);
            phase += dt * simSpeed * (4f + 10f * sp) * (state == State.Activo ? 1 : 0);
            squash = Mathf.Lerp(squash, 0, 1 - Mathf.Exp(-dt * 9f));
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            float baseScale = kind == CharacterKind.Rata ? 1.3f : 1f;
            model.localScale = new Vector3(1 + squash * 0.6f, 1 - squash, 1 + squash * 0.6f) * baseScale;

            var em = dust.emission;
            em.rateOverTime = state == State.Activo && sp > 0.55f ? 22f * sp : 0f;
            UpdateBubble(dt);
            if (starsRoot && starsRoot.gameObject.activeSelf)
            {
                starsRoot.localPosition = new Vector3(0, headHeight * 0.55f, 0);
                for (int i = 0; i < starsRoot.childCount; i++)
                {
                    float a = Time.time * 4f + i * 2.094f;
                    var st = starsRoot.GetChild(i);
                    st.localPosition = new Vector3(Mathf.Cos(a) * 0.28f, 0.08f * Mathf.Sin(a * 2), Mathf.Sin(a) * 0.28f);
                    Fx.FaceCamera(st);
                }
            }

            if (state == State.Eliminado)
            {
                // caricatura en tres tiempos: salto de susto girando, caida con dos rebotes (aplastandose) y queda
                // tumbado respirando con estrellas de mareo
                float t = stateTime;
                float y, rotZ, sx = 1, sy = 1;
                if (t < 0.55f)
                {
                    float k = t / 0.55f;
                    y = Mathf.Sin(k * Mathf.PI) * 0.65f;
                    rotZ = 450f * (1 - (1 - k) * (1 - k));
                    sy = 1 + 0.15f * Mathf.Sin(k * Mathf.PI); sx = 1 - 0.07f * Mathf.Sin(k * Mathf.PI);
                }
                else if (t < 1.05f)
                {
                    float k = (t - 0.55f) / 0.5f;
                    float b = k < 0.6f ? Mathf.Sin(k / 0.6f * Mathf.PI) * 0.16f : Mathf.Sin((k - 0.6f) / 0.4f * Mathf.PI) * 0.05f;
                    y = b; rotZ = 450f;
                    float impact = Mathf.Exp(-((k * 0.5f) % 0.3f) * 18f);
                    sx = 1 + 0.25f * impact; sy = 1 - 0.3f * impact;
                }
                else
                {
                    y = 0; rotZ = 450f;
                    float br = 0.025f * Mathf.Sin((t - 1.05f) * 3f);
                    sx = 1.08f - br; sy = 0.88f + br;
                }
                model.localPosition = new Vector3(0, y, 0);
                model.localRotation = Quaternion.Euler(0, 0, rotZ);
                model.localScale = new Vector3(sx, sy, sx) * baseScale;
                if (t > 0.5f && t - dt <= 0.5f) puff.Emit(6);
                if (t > 0.95f && (starsRoot == null || !starsRoot.gameObject.activeSelf)) ShowStars();
                return;
            }
            if (state == State.Meta)
            {
                float k = stateTime * 5f;
                float jump = Mathf.Abs(Mathf.Sin(k)) * 0.45f * Mathf.Exp(-stateTime * 0.9f);
                float land = 1 - Mathf.Abs(Mathf.Cos(k)) * 0.25f * Mathf.Exp(-stateTime);
                model.localPosition = new Vector3(0, jump, 0);
                model.localRotation = Quaternion.Euler(0, stateTime * 420f * Mathf.Exp(-stateTime * 0.8f), 0);
                model.localScale = new Vector3(2 - land, land, 2 - land) * baseScale;
                if (armL) armL.localRotation = R(armL) * Quaternion.Euler(0, 0, -150f);
                if (armR) armR.localRotation = R(armR) * Quaternion.Euler(0, 0, 150f);
                return;
            }
            if (state == State.Tiempo)
            {
                model.localScale = new Vector3(1.05f, 0.9f + 0.02f * Mathf.Sin(Time.time * 2), 1.05f) * baseScale;
                return;
            }

            if (idleFun) IdleFun(dt, baseScale);

            switch (kind)
            {
                case CharacterKind.Cubo:
                    float hop = sp > 0.05f ? Mathf.Abs(Mathf.Sin(phase * 0.6f)) * 0.1f * sp : 0;
                    model.localPosition += new Vector3(0, hop, 0);
                    model.localRotation = Quaternion.Euler(10f * speed, 0, -12f * turn);
                    if (body) body.localScale = new Vector3(1 + hop * 0.8f, 1 - hop * 1.4f, 1 + hop * 0.8f);
                    Blink(dt, eyeL, eyeR);
                    if (pupilL) pupilL.localPosition = P(pupilL) + new Vector3(-0.025f * turn, 0, 0);
                    if (pupilR) pupilR.localPosition = P(pupilR) + new Vector3(-0.025f * turn, 0, 0);
                    break;
                case CharacterKind.Rata:
                    if (body) body.localPosition = P(body) + new Vector3(0, Mathf.Abs(Mathf.Sin(phase)) * 0.02f * sp, 0);
                    for (int i = 0; i < feet.Count; i++)
                    {
                        float ph = phase + (i % 2 == 0 ? 0 : Mathf.PI) + (i >= 2 ? Mathf.PI * 0.5f : 0);
                        feet[i].localPosition = P(feet[i]) + new Vector3(0, Mathf.Max(0, Mathf.Sin(ph)) * 0.03f * sp, Mathf.Cos(ph) * 0.035f * sp);
                    }
                    if (tail) tail.localRotation = R(tail) * Quaternion.Euler(0, Mathf.Sin(Time.time * 3.5f + phase * 0.3f) * 22f - turn * 30f, 0);
                    model.localRotation = Quaternion.Euler(0, 0, -8f * turn);
                    break;
                case CharacterKind.Persona:
                    float swing = Mathf.Sin(phase * 0.8f) * 40f * sp;
                    if (legL) legL.localRotation = R(legL) * Quaternion.Euler(swing, 0, 0);
                    if (legR) legR.localRotation = R(legR) * Quaternion.Euler(-swing, 0, 0);
                    if (armL) armL.localRotation = R(armL) * Quaternion.Euler(-swing * 0.9f, 0, 0);
                    if (armR) armR.localRotation = R(armR) * Quaternion.Euler(swing * 0.9f, 0, 0);
                    model.localPosition += new Vector3(0, Mathf.Abs(Mathf.Sin(phase * 0.8f)) * 0.05f * sp, 0);
                    model.localRotation = Quaternion.Euler(6f * speed, 0, -6f * turn);
                    break;
                case CharacterKind.Coche:
                    foreach (var wl in wheels) wl.localRotation = R(wl) * Quaternion.Euler(phase * 60f * Mathf.Sign(speed == 0 ? 1 : speed), 0, 0);
                    if (body) body.localRotation = R(body) * Quaternion.Euler(-4f * speed + squash * 25f, 0, 8f * turn * sp);
                    if (body) body.localPosition = P(body) + new Vector3(0, Mathf.Abs(Mathf.Sin(phase * 0.5f)) * 0.012f * sp, 0);
                    break;
            }
        }

        void IdleFun(float dt, float baseScale)
        {
            idleTimer -= dt;
            if (idleTimer < 0)
            {
                idleTimer = Random.Range(2.5f, 6f);
                int r = Random.Range(0, 4);
                if (r == 0) ShowEmote("fx_duda", 1.4f);
                else if (r == 1) ShowEmote("fx_feliz", 1.4f);
                else if (r == 2) ShowEmote("fx_alerta", 1.2f);
                squash = -0.25f; stateTime = 0;
            }
            float hop = Mathf.Max(0, Mathf.Sin(Mathf.Clamp01(stateTime * 2.5f) * Mathf.PI)) * 0.25f;
            model.localPosition = new Vector3(0, hop, 0);
            if (kind == CharacterKind.Persona && armR) armR.localRotation = R(armR) * Quaternion.Euler(0, 0, 120f + Mathf.Sin(Time.time * 8f) * 25f);
        }

        void UpdateBubble(float dt)
        {
            if (bubble == null || !bubble.gameObject.activeSelf) return;
            bubbleTime += dt;
            float popIn = EaseOutBack(Mathf.Clamp01(bubbleTime * 5f));
            float popOut = Mathf.Clamp01((bubbleLife - bubbleTime) * 5f);
            float s = 0.55f * popIn * popOut;
            bubble.localScale = Vector3.one * Mathf.Max(0.001f, s);
            bubble.position = transform.position + Vector3.up * (headHeight + 0.35f + 0.05f * Mathf.Sin(bubbleTime * 6f));
            Fx.FaceCamera(bubble);
            if (bubbleTime >= bubbleLife) HideBubble();
        }

        static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2); }

        void Blink(float dt, Transform a, Transform b)
        {
            blinkTimer -= dt;
            float s = blinkTimer < 0.12f ? 0.15f : 1f;
            if (blinkTimer < 0) blinkTimer = Random.Range(1.5f, 4f);
            if (a) a.localScale = new Vector3(S(a).x, S(a).y * s, S(a).z);
            if (b) b.localScale = new Vector3(S(b).x, S(b).y * s, S(b).z);
        }
    }
}
