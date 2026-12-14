using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Civilian on the sidewalk: strolls around the block, sometimes crosses the street,
    /// flees from gunfire, dodges fast cars and can be hurt or killed (which raises your wanted level).
    /// </summary>
    public class Pedestrian : MonoBehaviour
    {
        public static readonly List<Pedestrian> All = new List<Pedestrian>();

        enum State { Walk, Flee, Dead }

        public Health Health { get; private set; }
        public bool Alive => state != State.Dead;
        public float DeadSince { get; private set; }

        State state;
        int bi, bj, corner, dirSign = 1;
        Vector3 target, threat;
        float stateUntil, speed;
        Transform visual;
        Collider col;
        Renderer shirt;

        static readonly Color[] Skins = { new Color(0.9f, 0.72f, 0.58f), new Color(0.7f, 0.5f, 0.36f), new Color(0.45f, 0.3f, 0.2f), new Color(0.3f, 0.2f, 0.14f) };

        public static Pedestrian Create(Transform parent)
        {
            var go = new GameObject("Pedestrian");
            go.transform.SetParent(parent, false);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.height = 1.8f; cap.radius = 0.3f; cap.center = new Vector3(0, 0.9f, 0);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var p = go.AddComponent<Pedestrian>();
            p.col = cap;
            p.Health = go.AddComponent<Health>();
            p.Health.Init(HealthKind.Civilian, 50f, 1.3f);
            p.Health.Damaged += (amt, src) => p.Flee(src ? src.transform.position : p.transform.position - p.transform.forward, 10f);
            p.Health.Died += (h, src) => p.Die();

            p.visual = new GameObject("Visual").transform;
            p.visual.SetParent(go.transform, false);
            Util.Prim(PrimitiveType.Capsule, "Legs", p.visual, new Vector3(0, 0.5f, 0), new Vector3(0.45f, 0.5f, 0.4f), MaterialLibrary.Lit(new Color(0.2f, 0.22f, 0.3f)), false, false);
            p.shirt = Util.Box("Shirt", p.visual, new Vector3(0, 1.1f, 0), new Vector3(0.56f, 0.6f, 0.34f), MaterialLibrary.Lit(Color.white), false, false).GetComponent<Renderer>();
            Util.Prim(PrimitiveType.Sphere, "Head", p.visual, new Vector3(0, 1.58f, 0), Vector3.one * 0.32f, MaterialLibrary.Lit(Skins[Random.Range(0, Skins.Length)]), false, false);
            return p;
        }

        void OnEnable() { All.Add(this); GameEvents.Gunshot += OnGunshot; }
        void OnDisable() { All.Remove(this); GameEvents.Gunshot -= OnGunshot; }

        void Restyle()
        {
            var palette = MaterialLibrary.CarColors;
            shirt.sharedMaterial = MaterialLibrary.Lit(palette[Random.Range(0, palette.Length)]);
            visual.localRotation = Quaternion.identity;
            visual.localPosition = Vector3.zero;
            col.enabled = true;
            Health.ResetHealth();
        }

        public void SpawnAtCorner(int i, int j, int c)
        {
            Restyle();
            bi = i; bj = j; corner = c;
            dirSign = Random.value < 0.5f ? 1 : -1;
            transform.position = CityGenerator.SidewalkCorner(i, j, c);
            NextCorner();
            state = State.Walk;
            speed = Random.Range(1.2f, 1.7f);
        }

        public void SpawnFleeing(Vector3 pos, Vector3 threatPos)
        {
            Restyle();
            transform.position = pos;
            NearestBlock();
            Flee(threatPos, 8f);
        }

        void NearestBlock()
        {
            Vector3 p = transform.position - CityGenerator.Origin;
            bi = Mathf.Clamp(Mathf.FloorToInt(p.x / CityGenerator.Cell), 0, CityGenerator.Blocks - 1);
            bj = Mathf.Clamp(Mathf.FloorToInt(p.z / CityGenerator.Cell), 0, CityGenerator.Blocks - 1);
            float best = float.MaxValue;
            for (int c = 0; c < 4; c++)
            {
                float d = Vector3.Distance(transform.position, CityGenerator.SidewalkCorner(bi, bj, c));
                if (d < best) { best = d; corner = c; }
            }
            target = CityGenerator.SidewalkCorner(bi, bj, corner);
        }

        void NextCorner()
        {
            // Occasionally cross the road to a neighbouring block
            if (Random.value < 0.12f)
            {
                int ni = bi + (corner == 1 || corner == 2 ? 1 : -1);
                int nj = bj + (corner >= 2 ? 1 : -1);
                bool horizontal = Random.value < 0.5f;
                if (horizontal && ni >= 0 && ni < CityGenerator.Blocks)
                {
                    bi = ni; corner = corner == 1 ? 0 : corner == 0 ? 1 : corner == 2 ? 3 : 2;
                    target = CityGenerator.SidewalkCorner(bi, bj, corner);
                    return;
                }
                if (!horizontal && nj >= 0 && nj < CityGenerator.Blocks)
                {
                    bj = nj; corner = 3 - corner;
                    target = CityGenerator.SidewalkCorner(bi, bj, corner);
                    return;
                }
            }
            corner = (corner + dirSign + 4) & 3;
            target = CityGenerator.SidewalkCorner(bi, bj, corner);
        }

        void OnGunshot(Vector3 p, GameObject shooter)
        {
            if (Alive && Vector3.Distance(p, transform.position) < 35f) Flee(p, 9f);
        }

        public void Flee(Vector3 from, float seconds)
        {
            if (!Alive) return;
            threat = from;
            state = State.Flee;
            stateUntil = Time.time + seconds;
        }

        void Die()
        {
            state = State.Dead;
            DeadSince = Time.time;
            col.enabled = false;
            visual.localRotation = Quaternion.Euler(-90f, 0, 0);
            visual.localPosition = new Vector3(0, 0.25f, 0);
        }

        void Update()
        {
            if (state == State.Dead || GameManager.Instance.Paused) return;
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;
            Vector3 moveDir;
            float spd;

            // Dodge fast vehicles heading our way
            foreach (var v in VehicleController.All)
            {
                if (!v || Mathf.Abs(v.ForwardSpeed) < 8f) continue;
                Vector3 to = pos - v.transform.position;
                if (to.sqrMagnitude < 64f && Vector3.Dot(to.normalized, v.Body.velocity.normalized) > 0.6f)
                { Flee(v.transform.position, 1.5f); break; }
            }

            if (state == State.Flee)
            {
                moveDir = Util.Flat(pos - threat).normalized;
                if (moveDir.sqrMagnitude < 0.1f) moveDir = transform.forward;
                if (Physics.Raycast(pos + Vector3.up, moveDir, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                    moveDir = Quaternion.Euler(0, 90f, 0) * moveDir;
                spd = 5.5f;
                if (Time.time > stateUntil) { state = State.Walk; NearestBlock(); }
            }
            else
            {
                Vector3 to = Util.Flat(target - pos);
                if (to.magnitude < 0.6f) { NextCorner(); to = Util.Flat(target - pos); }
                moveDir = to.normalized;
                spd = speed;
            }

            pos += moveDir * spd * dt;
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var g, 5f, ~0, QueryTriggerInteraction.Ignore))
                pos.y = g.point.y;
            transform.position = pos;
            if (moveDir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), 10f * dt);
            visual.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * spd * 3f)) * 0.05f, 0);
        }
    }

    /// <summary>Pools pedestrians around the player.</summary>
    public class PedestrianManager : MonoBehaviour
    {
        public static PedestrianManager Instance { get; private set; }
        readonly List<Pedestrian> active = new List<Pedestrian>();
        readonly Stack<Pedestrian> pool = new Stack<Pedestrian>();
        float timer;

        void Awake() { Instance = this; }

        Pedestrian Get()
        {
            var p = pool.Count > 0 ? pool.Pop() : Pedestrian.Create(transform);
            p.gameObject.SetActive(true);
            active.Add(p);
            return p;
        }

        public void SpawnFleeing(Vector3 pos, Vector3 threat) => Get().SpawnFleeing(pos, threat);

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
                var p = active[i];
                float d = Util.FlatDist(p.transform.position, focus);
                bool offscreen = !Util.IsOnScreen(cam, p.transform.position);
                if (d > 150f || (d > 90f && offscreen) || (!p.Alive && Time.time - p.DeadSince > 15f && offscreen))
                {
                    p.gameObject.SetActive(false);
                    active.RemoveAt(i);
                    pool.Push(p);
                }
            }

            if (active.Count >= GraphicsManager.PedestrianCount) return;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int i = Random.Range(0, CityGenerator.Blocks), j = Random.Range(0, CityGenerator.Blocks);
                int c = Random.Range(0, 4);
                Vector3 p = CityGenerator.SidewalkCorner(i, j, c);
                float d = Util.FlatDist(p, focus);
                if (d < 25f || d > 110f) continue;
                if (d < 70f && Util.IsOnScreen(cam, p)) continue;
                Get().SpawnAtCorner(i, j, c);
                break;
            }
        }
    }
}
