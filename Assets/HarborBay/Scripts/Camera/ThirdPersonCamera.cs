using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Orbit camera with shoulder offset on foot, a wider chase view in vehicles,
    /// auto-recentring behind moving vehicles and wall collision.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public float Yaw;
        public float Pitch = 12f;
        public Camera Cam { get; private set; }

        float currentDist = 4f;
        float lastLookTime = -10f;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public Vector3 FlatForward => Util.Flat(Quaternion.Euler(0, Yaw, 0) * Vector3.forward);
        public Vector3 FlatRight => Util.Flat(Quaternion.Euler(0, Yaw, 0) * Vector3.right);

        public static ThirdPersonCamera Create()
        {
            Camera cam = Camera.main;
            if (!cam)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = GraphicsManager.FarClip;
            cam.fieldOfView = 62f;
            var tpc = cam.gameObject.AddComponent<ThirdPersonCamera>();
            tpc.Cam = cam;
            return tpc;
        }

        public void SetTarget(Transform t, bool snapBehind)
        {
            Target = t;
            if (snapBehind && t) { Yaw = t.eulerAngles.y; Pitch = 12f; }
        }

        void LateUpdate()
        {
            if (!Target) return;
            var gm = GameManager.Instance;
            var inp = MobileInput.I;
            float dt = Time.unscaledDeltaTime;

            if (!gm.Paused && inp)
            {
                Yaw += inp.Look.x;
                Pitch = Mathf.Clamp(Pitch - inp.Look.y, -25f, 65f);
                if (inp.Look.sqrMagnitude > 0.0001f) lastLookTime = Time.unscaledTime;
            }

            var vehicle = Target.GetComponent<VehicleController>();
            bool aiming = gm.Player && gm.Player.IsAiming;
            float desiredDist = vehicle ? 8.5f : (aiming ? 2.8f : 4.3f);
            float height = vehicle ? 2.3f : 1.6f;
            float shoulder = vehicle ? 0f : 0.55f;

            if (vehicle && Time.unscaledTime - lastLookTime > 1.5f && vehicle.ForwardSpeed > 3f)
            {
                Yaw = Mathf.LerpAngle(Yaw, Target.eulerAngles.y, 2.5f * dt);
                Pitch = Mathf.Lerp(Pitch, 10f, 2f * dt);
            }

            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = Target.position + Vector3.up * height + rot * Vector3.right * shoulder;
            Vector3 back = rot * Vector3.back;

            // Collision: nearest hit that is not part of the target
            float allowed = desiredDist;
            int n = Physics.SphereCastNonAlloc(pivot, 0.25f, back, hits, desiredDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(Target)) continue;
                if (hits[i].collider.attachedRigidbody && !hits[i].collider.attachedRigidbody.isKinematic) continue;
                if (hits[i].distance > 0f) allowed = Mathf.Min(allowed, hits[i].distance);
            }
            currentDist = allowed < currentDist ? allowed : Mathf.Lerp(currentDist, allowed, 4f * dt);

            transform.position = pivot + back * currentDist;
            transform.rotation = rot;
        }
    }
}
