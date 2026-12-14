using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Police cruiser AI: drives the street grid (A*) to the player's last known position,
    /// rams vehicles, stops and shoots at players on foot (2+ stars), reverses out when stuck.
    /// </summary>
    public class PoliceDriver : MonoBehaviour, IVehicleDriver
    {
        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Handbrake { get; private set; }
        public VehicleController Vehicle { get; private set; }

        List<Vector3> path;
        int pathIndex;
        float repathTimer, stuckTime, reverseUntil, nextShot;
        bool standingDown;
        AudioSource siren;
        GameObject officer;

        public void Setup(VehicleController v)
        {
            Vehicle = v;
            v.AIDriver = this;
            enabled = true;
            standingDown = false;
            path = null;
            stuckTime = 0f;
            nextShot = Time.time + 2f;
            if (!officer)
                officer = Util.Prim(PrimitiveType.Sphere, "Officer", v.transform.Find("Visual"), new Vector3(-0.4f, 1.35f, 0.1f),
                    Vector3.one * 0.38f, MaterialLibrary.Lit(new Color(0.1f, 0.12f, 0.3f)), false, false);
            officer.SetActive(true);
            if (!siren)
            {
                siren = gameObject.AddComponent<AudioSource>();
                siren.clip = ProceduralAudio.Siren;
                siren.loop = true;
                siren.spatialBlend = 1f;
                siren.minDistance = 8f;
                siren.maxDistance = 120f;
                siren.dopplerLevel = 0.5f;
            }
            siren.volume = 0.45f * GameSettings.SfxVolume;
            siren.Play();
        }

        /// <summary>Wanted level cleared: siren off, cruise away.</summary>
        public void StandDown()
        {
            standingDown = true;
            if (siren) siren.Stop();
        }

        /// <summary>Officer leaves the car (stolen by the player).</summary>
        public void Abandon()
        {
            enabled = false;
            if (Vehicle) Vehicle.AIDriver = null;
            if (siren) siren.Stop();
            if (officer) officer.SetActive(false);
            if (WantedSystem.Instance) WantedSystem.Instance.Unregister(this);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var ws = WantedSystem.Instance;
            if (!Vehicle || Vehicle.Health.IsDead || gm.Paused)
            {
                Throttle = 0f; Handbrake = true;
                if (siren && Vehicle && Vehicle.Health.IsDead) siren.Stop();
                return;
            }
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;
            float speed = Vehicle.ForwardSpeed;

            if (standingDown || ws.Stars == 0)
            {
                Steer = 0f; Throttle = Mathf.Clamp((9f - speed) * 0.3f, -1f, 1f); Handbrake = false;
                return;
            }

            Transform focusT = gm.Focus;
            Vector3 fp = focusT.position;
            Vector3 aim = gm.FocusAimPoint;
            float dist = Vector3.Distance(pos, fp);
            Vector3 eye = pos + Vector3.up * 1.9f;
            bool sees = dist < 80f && Util.LineOfSight(eye, aim, focusT);
            if (sees) ws.ReportSighting(fp);

            Vector3 goal = sees ? fp : ws.LastKnown;
            Vector3 steerTarget;
            if (sees && dist < 35f) steerTarget = goal;
            else
            {
                repathTimer -= dt;
                if (path == null || repathTimer <= 0f)
                {
                    path = gm.City.FindPath(pos, goal);
                    pathIndex = 0;
                    repathTimer = 1.5f;
                    while (pathIndex < path.Count - 1 && Util.FlatDist(pos, path[pathIndex]) < 14f) pathIndex++;
                }
                if (pathIndex < path.Count - 1 && Util.FlatDist(pos, path[pathIndex]) < 10f) pathIndex++;
                steerTarget = path[pathIndex];
            }

            Vector3 local = transform.InverseTransformPoint(steerTarget);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Steer = Mathf.Clamp(angle / 25f, -1f, 1f);

            float desired = 30f * ws.SpeedMultiplier;
            if (Mathf.Abs(angle) > 60f) desired = 9f;
            bool onFoot = !gm.PlayerInVehicle;
            if (onFoot && sees && dist < 14f) desired = 0f;
            if (!sees && Util.FlatDist(pos, goal) < 12f) desired = 5f;

            Throttle = Mathf.Clamp((desired - speed) * 0.25f, -1f, 1f);
            Handbrake = (desired <= 0f && Mathf.Abs(speed) < 1f) || (Mathf.Abs(angle) > 70f && speed > 14f);

            if (Time.time < reverseUntil) { Throttle = -1f; Steer = -Steer; Handbrake = false; }
            else if (Throttle > 0.3f && Mathf.Abs(speed) < 1f)
            {
                stuckTime += dt;
                if (stuckTime > 1.6f) { reverseUntil = Time.time + 1.3f; stuckTime = 0f; }
            }
            else stuckTime = 0f;

            if (ws.Stars >= 2 && sees && dist < 40f && Time.time > nextShot)
            {
                nextShot = Time.time + ws.FireInterval * Random.Range(0.8f, 1.3f);
                Vector3 origin = eye + (aim - eye).normalized * 1.3f;
                float miss = (1f - ws.Accuracy) * 2.2f * Mathf.Clamp(dist / 20f, 0.5f, 2f);
                Vector3 dir = (aim + Random.insideUnitSphere * miss - origin).normalized;
                WeaponFx.Shoot(origin, dir, 60f, ws.Damage, gameObject, MaterialLibrary.Cyan);
                AudioManager.Play3D(ProceduralAudio.Gunshot, origin, 0.7f, 1.1f);
            }
        }
    }

    /// <summary>Police helicopter (4+ stars): circles overhead, spots you from above and fires.</summary>
    public class PoliceHeli : MonoBehaviour
    {
        public bool Active { get; private set; }
        Health health;
        Transform rotor;
        Light spot;
        float orbit, nextShot, leaveUntil;
        bool leaving;
        Vector3 vel;

        public static PoliceHeli Create()
        {
            var go = new GameObject("Police Heli");
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(2.4f, 2.2f, 6f);
            var h = go.AddComponent<PoliceHeli>();
            h.health = go.AddComponent<Health>();
            h.health.Init(HealthKind.Police, 500f, 0f);
            h.health.Died += (hh, src) => h.OnShotDown(src);
            var dark = MaterialLibrary.Lit(new Color(0.08f, 0.1f, 0.2f));
            Util.Box("Body", go.transform, Vector3.zero, new Vector3(2.4f, 2.2f, 4f), dark, false);
            Util.Box("Stripe", go.transform, new Vector3(0, -0.3f, 0), new Vector3(2.45f, 0.4f, 4.05f), MaterialLibrary.Lit(Color.white), false);
            Util.Box("Tail", go.transform, new Vector3(0, 0.4f, -4f), new Vector3(0.5f, 0.5f, 4.5f), dark, false);
            Util.Box("Skid", go.transform, new Vector3(0, -1.4f, 0), new Vector3(2.6f, 0.15f, 4f), dark, false);
            h.rotor = Util.Box("Rotor", go.transform, new Vector3(0, 1.3f, 0), new Vector3(0.4f, 0.08f, 11f), dark, false).transform;
            Util.Box("Beacon", go.transform, new Vector3(0, 1.2f, -1.6f), Vector3.one * 0.35f, MaterialLibrary.Neon(new Color(1f, 0.1f, 0.15f)), false);
            var lightGo = new GameObject("Spotlight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0, -1.2f, 1.5f);
            h.spot = lightGo.AddComponent<Light>();
            h.spot.type = LightType.Spot;
            h.spot.range = 80f;
            h.spot.spotAngle = 30f;
            h.spot.intensity = 4f;
            h.spot.color = new Color(0.9f, 0.95f, 1f);
            go.SetActive(false);
            return h;
        }

        public void Begin(Vector3 from)
        {
            transform.position = from;
            health.ResetHealth();
            leaving = false;
            Active = true;
            gameObject.SetActive(true);
            transform.rotation = Quaternion.identity;
        }

        public void Leave()
        {
            if (!Active || leaving) return;
            leaving = true;
            leaveUntil = Time.time + 6f;
        }

        void OnShotDown(GameObject src)
        {
            WeaponFx.Explosion(transform.position, 8f, 120f, src);
            Active = false;
            gameObject.SetActive(false);
            GameEvents.ShowToast("Police chopper down!", 2f);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm.Paused) return;
            float dt = Time.deltaTime;
            rotor.Rotate(0, 1400f * dt, 0, Space.Self);
            var env = gm.Environment;
            spot.enabled = env && env.IsNight;

            if (leaving)
            {
                transform.position += (Vector3.up * 8f + transform.forward * 20f) * dt;
                if (Time.time > leaveUntil) { Active = false; gameObject.SetActive(false); }
                return;
            }
            var ws = WantedSystem.Instance;
            if (ws.Stars < 4) { Leave(); return; }

            Vector3 focus = gm.FocusPosition;
            orbit += 0.25f * dt;
            Vector3 desired = focus + new Vector3(Mathf.Cos(orbit), 0, Mathf.Sin(orbit)) * 25f + Vector3.up * 32f;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref vel, 2f, 35f);
            Vector3 look = Util.Flat(focus - transform.position);
            if (look.sqrMagnitude > 1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look) * Quaternion.Euler(12f, 0, 0), 2f * dt);
            spot.transform.rotation = Quaternion.LookRotation(focus - spot.transform.position);

            Vector3 aim = gm.FocusAimPoint;
            Vector3 eye = transform.position - Vector3.up * 1.8f;
            bool sees = Vector3.Distance(eye, aim) < 140f && Util.LineOfSight(eye, aim, gm.Focus);
            if (sees) ws.ReportSighting(focus);
            if (sees && Time.time > nextShot)
            {
                nextShot = Time.time + 1.4f;
                float miss = (1f - ws.Accuracy) * 3f;
                Vector3 dir = (aim + Random.insideUnitSphere * miss - eye).normalized;
                WeaponFx.Shoot(eye, dir, 120f, ws.Damage, gameObject, MaterialLibrary.Cyan);
                AudioManager.Play3D(ProceduralAudio.Gunshot, eye, 0.8f, 1.2f);
            }
        }
    }
}
