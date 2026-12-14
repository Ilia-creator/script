using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>Shared hitscan, tracer and explosion effects (pooled).</summary>
    public class WeaponFx : MonoBehaviour
    {
        static WeaponFx instance;
        readonly List<LineRenderer> tracers = new List<LineRenderer>();
        readonly List<float> tracerOff = new List<float>();
        int next;

        public static void Create()
        {
            var go = new GameObject("WeaponFx");
            instance = go.AddComponent<WeaponFx>();
            for (int i = 0; i < 16; i++)
            {
                var t = new GameObject("Tracer").AddComponent<LineRenderer>();
                t.transform.SetParent(go.transform, false);
                t.positionCount = 2;
                t.startWidth = 0.05f; t.endWidth = 0.02f;
                t.sharedMaterial = MaterialLibrary.Neon(MaterialLibrary.Gold);
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.enabled = false;
                instance.tracers.Add(t);
                instance.tracerOff.Add(0f);
            }
        }

        void Update()
        {
            for (int i = 0; i < tracers.Count; i++)
                if (tracers[i].enabled && Time.time > tracerOff[i]) tracers[i].enabled = false;
        }

        public static void Tracer(Vector3 a, Vector3 b, Color c)
        {
            if (!instance) return;
            var t = instance.tracers[instance.next];
            instance.tracerOff[instance.next] = Time.time + 0.05f;
            instance.next = (instance.next + 1) % instance.tracers.Count;
            t.sharedMaterial = MaterialLibrary.Neon(c);
            t.SetPosition(0, a);
            t.SetPosition(1, b);
            t.enabled = true;
        }

        /// <summary>Fires one hitscan ray, draws a tracer and applies damage. Returns what was hit.</summary>
        public static Health Shoot(Vector3 origin, Vector3 dir, float range, float damage, GameObject source, Color color)
        {
            Vector3 end = origin + dir * range;
            Health victim = null;
            if (Physics.Raycast(origin, dir, out var hit, range, ~0, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                victim = hit.collider.GetComponentInParent<Health>();
                if (victim && source && victim.gameObject == source) victim = null;
                if (victim) victim.Damage(damage, source);
                if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForceAtPosition(dir * 300f, hit.point);
            }
            Tracer(origin, end, color);
            return victim;
        }

        public static void Explosion(Vector3 pos, float radius, float damage, GameObject source)
        {
            AudioManager.Play3D(ProceduralAudio.Explosion, pos, 1f);
            var seen = new HashSet<Health>();
            foreach (var col in Physics.OverlapSphere(pos, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (h && seen.Add(h))
                {
                    float k = 1f - Mathf.Clamp01(Vector3.Distance(pos, col.ClosestPoint(pos)) / radius);
                    h.Damage(damage * (0.3f + 0.7f * k), source);
                }
                if (col.attachedRigidbody && !col.attachedRigidbody.isKinematic)
                    col.attachedRigidbody.AddExplosionForce(12000f, pos, radius, 2f);
            }
            if (instance) instance.StartCoroutine(instance.Fireball(pos, radius));
            GameEvents.RaiseGunshot(pos, source);
        }

        IEnumerator Fireball(Vector3 pos, float radius)
        {
            var ball = Util.Prim(PrimitiveType.Sphere, "Fireball", null, pos, Vector3.one, MaterialLibrary.Neon(MaterialLibrary.Sunset), false, false);
            var core = Util.Prim(PrimitiveType.Sphere, "Core", ball.transform, Vector3.zero, Vector3.one * 0.6f, MaterialLibrary.Neon(MaterialLibrary.Gold), false, false);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.6f;
                float s = Mathf.Lerp(1f, radius * 1.6f, Mathf.Sqrt(t)) * (1f - t * 0.6f);
                ball.transform.localScale = Vector3.one * s;
                yield return null;
            }
            Destroy(ball);
        }
    }
}
