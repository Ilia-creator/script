using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// 1–5 star wanted level driven by "heat" from witnessed crimes. Police escalate with each star:
    /// more cars, faster, more accurate, a helicopter from 4 stars. Break line of sight long enough to lose them.
    /// At 1 star police try to arrest you instead of shooting.
    /// </summary>
    public class WantedSystem : MonoBehaviour
    {
        public static WantedSystem Instance { get; private set; }

        public int Stars { get; private set; }
        public float Heat { get; private set; }
        public Vector3 LastKnown { get; private set; }
        public float LastSeenTime { get; private set; } = -999f;

        static readonly float[] HeatForStar = { 0f, 0.5f, 4f, 9f, 16f, 26f };
        static readonly float[] AccuracyTable = { 0f, 0.15f, 0.3f, 0.4f, 0.5f, 0.6f };
        static readonly float[] DamageTable = { 0f, 0f, 7f, 9f, 11f, 13f };
        static readonly float[] FireIntervalTable = { 9f, 9f, 1.6f, 1.3f, 1.1f, 0.9f };

        public float Accuracy => AccuracyTable[Stars];
        public float Damage => DamageTable[Stars];
        public float FireInterval => FireIntervalTable[Stars];
        public float SpeedMultiplier => 1f + 0.05f * Stars;
        public float EvadeTime => 5f + 3f * Stars;
        public bool Seen => Stars > 0 && Time.time - LastSeenTime < 2f;
        public float EvadeProgress => Stars == 0 ? 0f : Mathf.Clamp01((Time.time - LastSeenTime - 2f) / EvadeTime);

        readonly List<PoliceDriver> units = new List<PoliceDriver>();
        readonly Stack<VehicleController> pool = new Stack<VehicleController>();
        PoliceHeli heli;
        float spawnTimer, arrestTimer;

        void Awake() { Instance = this; }
        void OnEnable() { GameEvents.Gunshot += OnGunshot; }
        void OnDisable() { GameEvents.Gunshot -= OnGunshot; }

        // ---------- Crime reporting ----------

        void OnGunshot(Vector3 p, GameObject shooter)
        {
            if (GameManager.Instance.IsPlayerSource(shooter) && Witnessed(p)) AddHeat(0.6f, p);
        }

        public void ReportDamage(Health victim, GameObject source, bool killed)
        {
            if (!GameManager.Instance || !GameManager.Instance.IsPlayerSource(source)) return;
            Vector3 p = victim.transform.position;
            var veh = victim.GetComponent<VehicleController>();
            switch (victim.Kind)
            {
                case HealthKind.Civilian: AddHeat(killed ? 3f : 1f, p); break;
                case HealthKind.Police: AddHeat(killed ? 8f : 0.5f, p); break;
                case HealthKind.Vehicle:
                    if (veh && veh.IsPolice) AddHeat(killed ? 6f : 0.15f, p);
                    else if (killed && Witnessed(p)) AddHeat(2f, p);
                    break;
            }
        }

        public void ReportCarjack(Vector3 p)
        {
            if (Witnessed(p)) AddHeat(1f, p);
        }

        public bool Witnessed(Vector3 p)
        {
            if (Stars > 0) return true;
            foreach (var ped in Pedestrian.All)
                if (ped.Alive && (ped.transform.position - p).sqrMagnitude < 30f * 30f) return true;
            foreach (var u in units)
                if (u && (u.transform.position - p).sqrMagnitude < 70f * 70f) return true;
            foreach (var v in VehicleController.All)
                if (v.IsPolice && (v.transform.position - p).sqrMagnitude < 40f * 40f) return true;
            return false;
        }

        public void AddHeat(float h, Vector3 where)
        {
            Heat += h;
            int s = 0;
            for (int i = 1; i < HeatForStar.Length; i++) if (Heat >= HeatForStar[i]) s = i;
            if (s > Stars) SetStars(s);
            else if (Stars > 0) ReportSighting(where);
        }

        /// <summary>Raise the wanted level directly (used by missions and crimes).</summary>
        public void SetStars(int s)
        {
            s = Mathf.Clamp(s, 0, 5);
            if (s == 0) { Clear(); return; }
            if (s <= Stars) return;
            bool fresh = Stars == 0;
            Stars = s;
            Heat = Mathf.Max(Heat, HeatForStar[s]);
            ReportSighting(GameManager.Instance.FocusPosition);
            if (fresh) spawnTimer = 0.5f;
            AudioManager.Play2D(ProceduralAudio.Alert, 0.6f);
        }

        public void ReportSighting(Vector3 p)
        {
            LastSeenTime = Time.time;
            LastKnown = p;
        }

        public void Clear()
        {
            Stars = 0;
            Heat = 0f;
            arrestTimer = 0f;
            foreach (var u in units) if (u) u.StandDown();
            if (heli) heli.Leave();
        }

        // ---------- Update ----------

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm.Paused) return;
            float dt = Time.deltaTime;
            Vector3 focus = gm.FocusPosition;
            var cam = gm.Cam.Cam;

            if (Stars > 0 && Time.time - LastSeenTime > EvadeTime + 2f)
            {
                Clear();
                GameEvents.ShowToast("You lost the cops.", 2.5f);
            }

            // Recycle units that are gone or no longer needed
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var u = units[i];
                if (!u) { units.RemoveAt(i); continue; }
                var v = u.Vehicle;
                if (v.PlayerDriver) { units.RemoveAt(i); continue; }
                float d = Util.FlatDist(v.transform.position, focus);
                bool unneeded = Stars == 0 || v.Health.IsDead || !u.enabled;
                if (unneeded && (d > 120f || !Util.IsOnScreen(cam, v.transform.position)) || d > 260f)
                {
                    v.gameObject.SetActive(false);
                    pool.Push(v);
                    units.RemoveAt(i);
                }
            }

            if (Stars == 0) return;

            // Escalation: one car per star, helicopter at 4+
            int alive = 0;
            foreach (var u in units) if (u && u.enabled && !u.Vehicle.Health.IsDead) alive++;
            spawnTimer -= dt;
            if (alive < Stars && spawnTimer <= 0f)
            {
                spawnTimer = 3f;
                SpawnUnit(focus, cam);
            }
            if (Stars >= 4 && (!heli || !heli.Active))
            {
                if (!heli) heli = PoliceHeli.Create();
                heli.Begin(focus + new Vector3(80f, 45f, 80f));
            }

            // Arrest at one star: stand still on foot next to a stopped cruiser
            if (Stars == 1 && !gm.PlayerInVehicle)
            {
                bool copClose = false;
                foreach (var u in units)
                    if (u && u.enabled && Util.FlatDist(u.transform.position, focus) < 6f && Mathf.Abs(u.Vehicle.ForwardSpeed) < 2f)
                        copClose = true;
                bool still = gm.Player.CC.velocity.magnitude < 1.5f;
                arrestTimer = copClose && still ? arrestTimer + dt : Mathf.Max(0f, arrestTimer - dt);
                if (arrestTimer > 2.5f) { arrestTimer = 0f; gm.OnArrested(); }
            }
            else arrestTimer = 0f;
        }

        void SpawnUnit(Vector3 focus, Camera cam)
        {
            var city = GameManager.Instance.City;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                int n = Random.Range(0, city.Nodes.Length);
                var nbs = city.Neighbors[n];
                int nb = nbs[Random.Range(0, nbs.Count)];
                Vector3 pos = city.LaneMid(n, nb, out float yaw);
                float d = Util.FlatDist(pos, focus);
                if (d < 80f || d > 170f) continue;
                if (attempt < 10 && Util.IsOnScreen(cam, pos)) continue;

                VehicleController v;
                if (pool.Count > 0) v = pool.Pop();
                else
                {
                    v = VehicleController.CreateCar("Police Cruiser", new Color(0.08f, 0.1f, 0.18f), pos, yaw, true);
                    v.gameObject.AddComponent<PoliceDriver>();
                    v.transform.SetParent(transform, true);
                }
                v.ResetForPool(pos, yaw);
                v.gameObject.SetActive(true);
                var driver = v.GetComponent<PoliceDriver>();
                driver.Setup(v);
                units.Add(driver);
                return;
            }
        }

        public void Unregister(PoliceDriver d) => units.Remove(d);
    }
}
