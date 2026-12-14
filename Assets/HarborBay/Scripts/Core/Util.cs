using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HarborBay
{
    /// <summary>Small helpers used everywhere: primitive building, flat math, line of sight.</summary>
    public static class Util
    {
        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
            Material mat, bool collider = true, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (mat) r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat,
            bool collider = true, bool shadows = true)
            => Prim(PrimitiveType.Cube, name, parent, localPos, size, mat, collider, shadows);

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        public static float FlatDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>True when nothing blocks the segment, or the first thing hit belongs to target.</summary>
        public static bool LineOfSight(Vector3 from, Vector3 to, Transform target)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.01f) return true;
            if (Physics.Raycast(from, d / dist, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
                return target != null && hit.collider.transform.IsChildOf(target);
            return true;
        }

        public static bool IsOnScreen(Camera cam, Vector3 worldPos)
        {
            if (!cam) return false;
            Vector3 v = cam.WorldToViewportPoint(worldPos);
            return v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }

        public static T Pick<T>(IList<T> list, System.Random rng) => list[rng.Next(list.Count)];

        public static string Money(int v) => "$" + v.ToString("N0");
    }

    /// <summary>Global events so systems can react without hard references.</summary>
    public static class GameEvents
    {
        public static event Action<Vector3, GameObject> Gunshot;
        public static event Action<string, float> Toast;

        public static void RaiseGunshot(Vector3 pos, GameObject shooter) => Gunshot?.Invoke(pos, shooter);
        public static void ShowToast(string msg, float seconds = 3f) => Toast?.Invoke(msg, seconds);

        // Clears static state when entering play mode with domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Gunshot = null;
            Toast = null;
            Health.All.Clear();
            VehicleController.All.Clear();
            Pedestrian.All.Clear();
        }
    }
}
