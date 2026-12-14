using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// NPC driver: follows the right-hand lane along the street grid, picks random turns,
    /// brakes for obstacles, honks at the player and panics when shots are fired nearby.
    /// </summary>
    public class TrafficDriver : MonoBehaviour, IVehicleDriver
    {
        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Handbrake { get; private set; }

        VehicleController v;
        GameObject npc;
        int from, to;
        bool headingToExit;
        Vector3 target;
        float panicUntil, blockedTime, reverseUntil;

        public void Setup(VehicleController vehicle, int a, int b)
        {
            v = vehicle;
            if (!npc)
                npc = Util.Prim(PrimitiveType.Sphere, "Driver", v.transform.Find("Visual"), new Vector3(-0.4f, 1.35f, 0.1f),
                    Vector3.one * 0.38f, MaterialLibrary.Lit(new Color(0.55f, 0.4f, 0.3f)), false, false);
            npc.SetActive(true);
            from = a; to = b;
            headingToExit = true;
            target = GameManager.Instance.City.LaneExit(from, to);
            panicUntil = blockedTime = reverseUntil = 0f;
            v.AIDriver = this;
            enabled = true;
        }

        void OnEnable() { GameEvents.Gunshot += OnGunshot; }
        void OnDisable() { GameEvents.Gunshot -= OnGunshot; }

        void OnGunshot(Vector3 p, GameObject shooter)
        {
            if (Vector3.Distance(p, transform.position) < 45f) panicUntil = Time.time + 10f;
        }

        /// <summary>The NPC driver gets out (carjacked) and runs.</summary>
        public void Eject(bool dead = false)
        {
            if (!enabled) return;
            enabled = false;
            if (v) v.AIDriver = null;
            if (npc) npc.SetActive(false);
            Throttle = 0f;
            if (!dead && PedestrianManager.Instance)
                PedestrianManager.Instance.SpawnFleeing(transform.position - transform.right * 2.4f, transform.position);
        }

        void Update()
        {
            if (!v || v.Health.IsDead || v.PlayerDriver) { Throttle = 0f; Handbrake = true; return; }
            var city = GameManager.Instance.City;
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;

            if (Util.FlatDist(pos, target) < 5f)
            {
                if (headingToExit)
                {
                    var nbs = city.Neighbors[to];
                    int next = nbs[Random.Range(0, nbs.Count)];
                    for (int k = 0; k < 4 && next == from && nbs.Count > 1; k++) next = nbs[Random.Range(0, nbs.Count)];
                    from = to; to = next;
                    target = city.LaneEntry(from, to);
                    headingToExit = false;
                }
                else
                {
                    target = city.LaneExit(from, to);
                    headingToExit = true;
                }
            }

            Vector3 local = transform.InverseTransformPoint(target);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Steer = Mathf.Clamp(angle / 30f, -1f, 1f);

            bool panic = Time.time < panicUntil;
            float desired = panic ? 20f : 12f;
            if (!headingToExit) desired = panic ? 12f : 7f;
            if (Mathf.Abs(angle) > 45f) desired = Mathf.Min(desired, 6f);

            // Obstacle check ahead (vehicles, people)
            Vector3 o = pos + Vector3.up * 1.1f + transform.forward * 2.5f;
            float look = panic ? 8f : 13f;
            bool blocked = false;
            if (Physics.SphereCast(o, 0.6f, transform.forward, out var hit, look, ~0, QueryTriggerInteraction.Ignore))
            {
                var hv = hit.collider.GetComponentInParent<VehicleController>();
                var hh = hit.collider.GetComponentInParent<Health>();
                if (hv || hh)
                {
                    blocked = true;
                    desired = 0f;
                    bool isPlayer = hh && (hh.Kind == HealthKind.Player || (hv && hv.PlayerDriver));
                    if (isPlayer && blockedTime > 1.5f) v.Honk();
                }
            }
            blockedTime = blocked ? blockedTime + dt : 0f;

            float speed = v.ForwardSpeed;
            Throttle = Mathf.Clamp((desired - speed) * 0.3f, -1f, 1f);
            Handbrake = desired <= 0f && Mathf.Abs(speed) < 0.5f;

            // Blocked for a long time (e.g. by a parked car): back up and swerve
            if (blockedTime > 6f) { reverseUntil = Time.time + 1.5f; blockedTime = 0f; }
            if (Time.time < reverseUntil) { Throttle = -0.7f; Steer = 1f; Handbrake = false; }
        }
    }

    /// <summary>Keeps a pooled set of traffic cars alive around the player.</summary>
    public class TrafficManager : MonoBehaviour
    {
        public static TrafficManager Instance { get; private set; }
        readonly List<VehicleController> active = new List<VehicleController>();
        readonly Stack<VehicleController> pool = new Stack<VehicleController>();
        float timer;

        void Awake() { Instance = this; }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.5f;
            var gm = GameManager.Instance;
            Vector3 focus = gm.FocusPosition;
            var cam = gm.Cam.Cam;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var v = active[i];
                if (!v) { active.RemoveAt(i); continue; }
                if (v.PlayerDriver || v.IsMissionVehicle) continue;
                float d = Util.FlatDist(v.transform.position, focus);
                bool deadAndOld = v.Health.IsDead && d > 60f && !Util.IsOnScreen(cam, v.transform.position);
                if (d > 210f || (d > 130f && !Util.IsOnScreen(cam, v.transform.position)) || deadAndOld)
                {
                    v.gameObject.SetActive(false);
                    active.RemoveAt(i);
                    pool.Push(v);
                }
            }

            int wanted = GraphicsManager.TrafficCount;
            int liveCount = 0;
            foreach (var v in active) if (v && !v.PlayerDriver) liveCount++;
            if (liveCount < wanted) TrySpawn(focus, cam);
        }

        void TrySpawn(Vector3 focus, Camera cam)
        {
            var city = GameManager.Instance.City;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int n = Random.Range(0, city.Nodes.Length);
                var nbs = city.Neighbors[n];
                int nb = nbs[Random.Range(0, nbs.Count)];
                Vector3 pos = city.LaneMid(n, nb, out float yaw);
                float d = Util.FlatDist(pos, focus);
                if (d < 60f || d > 170f) continue;
                if (d < 130f && Util.IsOnScreen(cam, pos)) continue;
                if (VehicleNear(pos, 9f)) continue;

                var v = pool.Count > 0 ? pool.Pop() : CreateTrafficCar();
                v.Repaint(MaterialLibrary.CarColors[Random.Range(0, MaterialLibrary.CarColors.Length)]);
                v.ResetForPool(pos, yaw);
                v.gameObject.SetActive(true);
                v.Body.velocity = v.transform.forward * 8f;
                v.GetComponent<TrafficDriver>().Setup(v, n, nb);
                active.Add(v);
                return;
            }
        }

        static bool VehicleNear(Vector3 p, float r)
        {
            foreach (var v in VehicleController.All)
                if (v && (v.transform.position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        VehicleController CreateTrafficCar()
        {
            var v = VehicleController.CreateCar("Traffic Car", MaterialLibrary.CarColors[0], Vector3.zero, 0f);
            v.gameObject.AddComponent<TrafficDriver>();
            v.transform.SetParent(transform, true);
            return v;
        }
    }
}
