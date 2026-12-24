// Camara elevada en diagonal que encuadra el nivel. Boton derecho: girar; central: desplazar; rueda: zoom.
using System;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public class CameraRig : MonoBehaviour
    {
        public Camera cam;
        public Vector3 target;
        public float yaw = 35f, pitch = 50f, distance = 22f;
        float tYaw, tPitch, tDist; Vector3 tTarget;
        public Func<bool> pointerOverUi;
        public bool userControl = true;
        public bool ambient;          // menu: deriva lenta
        public Rect viewportHint = new Rect(0, 0, 1, 1);  // zona libre de interfaz (para encuadrar)
        public float minDist = 1f, maxDist = 90f, minPitch = -80f, maxPitch = 89f;   // camara libre: se puede girar del todo

        /// Coloca la camara en una vista concreta (por ejemplo, para seguir desde donde estaba una camara animada).
        public void SetView(Vector3 tgt, float yawDeg, float pitchDeg, float dist, bool instant = true)
        {
            tTarget = tgt; tYaw = yawDeg; tPitch = Mathf.Clamp(pitchDeg, minPitch, maxPitch); tDist = Mathf.Clamp(dist, minDist, maxDist);
            if (instant) { target = tTarget; yaw = tYaw; pitch = tPitch; distance = tDist; Apply(); }
        }
        Vector3 lastMouse;

        public void Frame(float halfX, float halfY, bool instant = false)
        {
            tTarget = Vector3.zero;
            bool tall = halfY > halfX * 1.4f;
            tYaw = tall ? 22f : 35f; tPitch = tall ? 56f : 52f;
            // radio del nivel (con muros y algo de margen) y tamano de la zona libre de interfaz
            float r = Mathf.Sqrt(halfX * halfX + halfY * halfY) + 0.8f;
            float tanV = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2f);
            float tanH = tanV * cam.aspect;
            float freeV = tanV * Mathf.Max(0.2f, viewportHint.height), freeH = tanH * Mathf.Max(0.2f, viewportHint.width);
            // en perspectiva elevada el nivel se ve escorzado en vertical (aprox. por el seno del angulo)
            float needV = r * Mathf.Lerp(0.62f, 1f, Mathf.Sin(tPitch * Mathf.Deg2Rad) - 0.5f);
            tDist = Mathf.Max(needV / freeV, r / freeH) * 1.02f;
            if (instant) { target = tTarget; distance = tDist; yaw = tYaw; pitch = tPitch; Apply(); }
        }

        void Start() { tYaw = yaw; tPitch = pitch; tDist = distance; tTarget = target; }

        void LateUpdate()
        {
            if (cam == null) return;
            bool over = pointerOverUi != null && pointerOverUi();
            if (ambient) tYaw += Time.deltaTime * 2.5f;
            else if (userControl)
            {
                var m = Input.mousePosition; var d = m - lastMouse;
                if (Input.GetMouseButton(1) && !over) { tYaw += d.x * 0.25f; tPitch = Mathf.Clamp(tPitch - d.y * 0.2f, minPitch, maxPitch); }
                if (Input.GetMouseButton(2) && !over)
                {
                    var right = Quaternion.Euler(0, tYaw, 0) * Vector3.right; var fwd = Quaternion.Euler(0, tYaw, 0) * Vector3.forward;
                    tTarget -= (right * d.x + fwd * d.y) * distance * 0.0015f;
                }
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0 && !over) tDist = Mathf.Clamp(tDist * (1 - wheel * 0.1f), minDist, maxDist);
            }
            lastMouse = Input.mousePosition;
            float k = 1 - Mathf.Exp(-Time.deltaTime * 8f);
            yaw = Mathf.LerpAngle(yaw, tYaw, k); pitch = Mathf.Lerp(pitch, tPitch, k);
            distance = Mathf.Lerp(distance, tDist, k); target = Vector3.Lerp(target, tTarget, k);
            Apply();
        }

        void Apply()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0);
            cam.transform.position = target + rot * new Vector3(0, 0, -distance);
            cam.transform.rotation = rot;
            // desplaza el centro optico hacia la zona libre de interfaz
            var center = viewportHint.center;
            // el centro del nivel aparece en el centro de la zona libre (desplazamiento de lente, sin distorsion)
            cam.lensShift = new Vector2(0.5f - center.x, 0.5f - center.y);
        }
    }
}
