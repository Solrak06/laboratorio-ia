// Efectos caricaturescos: burbujas de emocion, estrellas de mareo, confeti, humo y polvo.
using System.Collections.Generic;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class Fx
    {
        public static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static Camera cam;

        public static Material Mat(string n) => Mats.TryGetValue(n, out var m) ? m : null;

        public static Transform Quad(string matName, Transform parent, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "fx_" + matName;
            q.transform.SetParent(parent, false);
            q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = Mat(matName);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        public static void FaceCamera(Transform t)
        {
            if (cam == null) cam = Camera.main;
            if (cam && t) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, cam.transform.up);
        }

        static ParticleSystem Base(string name, Transform parent, string mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(mat);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static ParticleSystem Confetti(Transform parent)
        {
            var ps = Base("Confeti", parent, "fx_confeti", 90);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.gravityModifier = 1.1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.94f, 0.45f, 0.2f), 0), new GradientColorKey(new Color(0.98f, 0.8f, 0.25f), 0.33f),
                              new GradientColorKey(new Color(0.2f, 0.7f, 0.65f), 0.66f), new GradientColorKey(new Color(0.85f, 0.4f, 0.6f), 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30; sh.radius = 0.1f;
            ps.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-8, 8);
            return ps;
        }

        public static ParticleSystem Puff(Transform parent)
        {
            var ps = Base("Humo", parent, "fx_humo", 20);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.4f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            return ps;
        }

        public static ParticleSystem Dust(Transform parent)
        {
            var ps = Base("Polvo", parent, "fx_humo", 40);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.5f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = new Color(0.93f, 0.88f, 0.8f, 0.8f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.12f;
            ps.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
            return ps;
        }
    }
}
