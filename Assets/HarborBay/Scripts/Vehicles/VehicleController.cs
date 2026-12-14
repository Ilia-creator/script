using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    public interface IVehicleDriver
    {
        float Throttle { get; }   // -1 brake/reverse .. 1 gas
        float Steer { get; }      // -1 left .. 1 right
        bool Handbrake { get; }
    }

    /// <summary>
    /// Arcade car physics on a Rigidbody: raycast suspension, forward drive force, lateral grip,
    /// direct yaw steering. Used by the player, traffic and police. The same class is the base for
    /// motorbikes (narrower, faster) in later districts.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        public static readonly List<VehicleController> All = new List<VehicleController>();

        public string DisplayName = "Car";
        public float MaxSpeed = 32f, Accel = 13f, BrakeDecel = 26f, ReverseSpeed = 9f, TurnRate = 2.1f, Grip = 7f;
        public bool IsPolice, IsMissionVehicle;
        public Color Paint;

        public Rigidbody Body { get; private set; }
        public Health Health { get; private set; }
        public PlayerController PlayerDriver { get; private set; }
        public IVehicleDriver AIDriver;
        public bool Drowned { get; private set; }
        public float BoostUntil;

        public float ForwardSpeed => Vector3.Dot(Body.velocity, transform.forward);
        public bool Boosting => Time.time < BoostUntil;

        readonly Vector3[] wheelPoints =
        {
            new Vector3(-0.85f, 0.5f, 1.35f), new Vector3(0.85f, 0.5f, 1.35f),
            new Vector3(-0.85f, 0.5f, -1.35f), new Vector3(0.85f, 0.5f, -1.35f)
        };
        readonly Transform[] wheelVisuals = new Transform[4];
        const float SuspensionRest = 0.55f, WheelRadius = 0.35f, Spring = 26000f, Damper = 2800f;
        readonly RaycastHit[] rayHits = new RaycastHit[6];

        AudioSource engine;
        float upsideDownTime, underwaterTime, honkCooldown;
        Renderer[] paintRenderers;

        public static VehicleController CreateCar(string name, Color paint, Vector3 pos, float yaw, bool police = false)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1200f;
            rb.drag = 0.05f;
            rb.angularDrag = 2.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.centerOfMass = new Vector3(0, 0.45f, 0);

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1.0f, 0);
            box.size = new Vector3(1.9f, 1.1f, 4.3f);

            var v = go.AddComponent<VehicleController>();
            v.DisplayName = name;
            v.IsPolice = police;
            v.Body = rb;
            v.Health = go.AddComponent<Health>();
            v.Health.Init(HealthKind.Vehicle, 900f, 1f);
            v.Health.Died += v.OnDestroyed;
            v.Health.Damaged += v.OnDamaged;
            v.BuildVisual(paint);
            if (police) { v.MaxSpeed = 36f; v.Accel = 15f; }
            return v;
        }

        void BuildVisual(Color paint)
        {
            Paint = paint;
            var vis = new GameObject("Visual").transform;
            vis.SetParent(transform, false);
            var paintMat = MaterialLibrary.Lit(paint);
            var body = Util.Box("Body", vis, new Vector3(0, 0.78f, 0), new Vector3(1.9f, 0.62f, 4.3f), paintMat, false);
            var cabin = Util.Box("Cabin", vis, new Vector3(0, 1.32f, -0.25f), new Vector3(1.62f, 0.5f, 2.2f),
                MaterialLibrary.Lit(new Color(0.12f, 0.14f, 0.2f)), false);
            var roof = Util.Box("Roof", vis, new Vector3(0, 1.58f, -0.3f), new Vector3(1.55f, 0.06f, 1.9f), paintMat, false);
            paintRenderers = new[] { body.GetComponent<Renderer>(), roof.GetComponent<Renderer>() };
            Util.Box("HeadL", vis, new Vector3(-0.65f, 0.82f, 2.16f), new Vector3(0.4f, 0.14f, 0.04f), MaterialLibrary.Neon(Color.white), false, false);
            Util.Box("HeadR", vis, new Vector3(0.65f, 0.82f, 2.16f), new Vector3(0.4f, 0.14f, 0.04f), MaterialLibrary.Neon(Color.white), false, false);
            Util.Box("Tail", vis, new Vector3(0, 0.85f, -2.16f), new Vector3(1.6f, 0.1f, 0.04f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.2f)), false, false);
            var wheelMat = MaterialLibrary.Lit(new Color(0.08f, 0.08f, 0.09f));
            for (int i = 0; i < 4; i++)
            {
                var w = Util.Prim(PrimitiveType.Cylinder, "Wheel", vis, wheelPoints[i], new Vector3(0.7f, 0.13f, 0.7f), wheelMat, false, false);
                w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                wheelVisuals[i] = w.transform;
            }
            if (IsPolice)
            {
                Util.Box("DoorStripe", vis, new Vector3(0, 0.8f, 0), new Vector3(1.92f, 0.22f, 2.2f), MaterialLibrary.Lit(Color.white), false, false);
                var red = Util.Box("LightRed", vis, new Vector3(-0.4f, 1.7f, -0.3f), new Vector3(0.6f, 0.14f, 0.3f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.15f)), false, false);
                var blue = Util.Box("LightBlue", vis, new Vector3(0.4f, 1.7f, -0.3f), new Vector3(0.6f, 0.14f, 0.3f), MaterialLibrary.Neon(new Color(0.1f, 0.35f, 1f)), false, false);
                var fl = gameObject.AddComponent<PoliceLights>();
                fl.Red = red; fl.Blue = blue;
            }
        }

        public void Repaint(Color c)
        {
            Paint = c;
            var m = MaterialLibrary.Lit(c);
            foreach (var r in paintRenderers) r.sharedMaterial = m;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Restores a pooled vehicle for reuse.</summary>
        public void ResetForPool(Vector3 pos, float yaw)
        {
            Health.ResetHealth();
            Drowned = false;
            upsideDownTime = underwaterTime = 0f;
            BoostUntil = 0f;
            Body.drag = 0.05f;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Body.velocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Repaint(Paint);
        }

        public void OnPlayerEnter(PlayerController p)
        {
            // Carjacking: kick out an NPC driver
            var traffic = GetComponent<TrafficDriver>();
            if (traffic && traffic.enabled)
            {
                traffic.Eject();
                if (WantedSystem.Instance) WantedSystem.Instance.ReportCarjack(transform.position);
            }
            var cop = GetComponent<PoliceDriver>();
            if (cop && cop.enabled) cop.Abandon();
            if (IsPolice && WantedSystem.Instance) WantedSystem.Instance.AddHeat(4f, transform.position);
            AIDriver = null;
            PlayerDriver = p;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            EnsureEngineAudio();
        }

        public void OnPlayerExit()
        {
            PlayerDriver = null;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            if (engine) engine.Stop();
        }

        void EnsureEngineAudio()
        {
            if (!engine)
            {
                engine = gameObject.AddComponent<AudioSource>();
                engine.clip = ProceduralAudio.Engine;
                engine.loop = true;
                engine.spatialBlend = 0.6f;
                engine.dopplerLevel = 0f;
            }
            engine.volume = 0.35f * GameSettings.SfxVolume;
            if (!engine.isPlaying) engine.Play();
        }

        void Update()
        {
            if (PlayerDriver == null || GameManager.Instance.Paused) return;
            var inp = MobileInput.I;
            if (inp.Down(Btn.Interact)) { PlayerDriver.ExitVehicle(Mathf.Abs(ForwardSpeed) > 12f); return; }
            if (inp.Down(Btn.Radio)) RadioSystem.Instance.NextStation();
            if (engine)
            {
                float k = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / MaxSpeed);
                engine.pitch = 0.7f + k * 1.5f + (Boosting ? 0.3f : 0f);
                engine.volume = 0.35f * GameSettings.SfxVolume;
            }
        }

        void ReadInput(out float throttle, out float steer, out bool handbrake)
        {
            throttle = 0f; steer = 0f; handbrake = false;
            if (Health.IsDead || Drowned) { handbrake = true; return; }
            if (PlayerDriver != null)
            {
                var inp = MobileInput.I;
                if (GameManager.Instance.Paused || PlayerDriver.Health.IsDead) { handbrake = true; return; }
                steer = GameSettings.TiltSteering && Application.isMobilePlatform ? inp.SteerTilt : inp.Move.x;
                throttle = (inp.Held(Btn.Gas) ? 1f : 0f) - (inp.Held(Btn.Brake) ? 1f : 0f);
                if (Mathf.Approximately(throttle, 0f) && inp.Move.y > 0.6f) throttle = inp.Move.y;
                handbrake = inp.Held(Btn.Handbrake);
            }
            else if (AIDriver != null)
            {
                throttle = AIDriver.Throttle;
                steer = AIDriver.Steer;
                handbrake = AIDriver.Handbrake;
            }
            else handbrake = true;
        }

        void FixedUpdate()
        {
            ReadInput(out float throttle, out float steer, out bool handbrake);
            float dt = Time.fixedDeltaTime;
            float mass = Body.mass;
            int grounded = 0;

            for (int i = 0; i < 4; i++)
            {
                Vector3 wp = transform.TransformPoint(wheelPoints[i]);
                float len = SuspensionRest + WheelRadius;
                if (WheelRay(wp, -transform.up, len, out var hit))
                {
                    float compression = len - hit.distance;
                    float springF = compression * Spring;
                    float dampF = Vector3.Dot(Body.GetPointVelocity(wp), transform.up) * Damper;
                    Body.AddForceAtPosition(transform.up * Mathf.Max(0f, springF - dampF), wp);
                    grounded++;
                    if (wheelVisuals[i]) wheelVisuals[i].position = hit.point + transform.up * WheelRadius;
                }
                else if (wheelVisuals[i])
                    wheelVisuals[i].localPosition = wheelPoints[i] - Vector3.up * SuspensionRest;
            }

            Vector3 v = Body.velocity;
            float fwd = Vector3.Dot(v, transform.forward);
            float lat = Vector3.Dot(v, transform.right);
            float upgrade = IsPolice || PlayerDriver == null ? 0f : GameManager.Instance.EngineUpgrade;
            float top = MaxSpeed * (1f + 0.08f * upgrade) * (Boosting ? 1.35f : 1f);
            float weatherGrip = GameManager.Instance.Environment ? GameManager.Instance.Environment.GripMultiplier : 1f;

            if (grounded > 0)
            {
                float g = grounded / 4f;
                if (throttle > 0.01f)
                {
                    if (fwd < -1f) Body.AddForce(transform.forward * BrakeDecel * mass * g);
                    else if (fwd < top)
                        Body.AddForce(transform.forward * throttle * Accel * (Boosting ? 1.6f : 1f) * (1f + 0.05f * upgrade) * mass * g);
                }
                else if (throttle < -0.01f)
                {
                    if (fwd > 1f) Body.AddForce(-transform.forward * BrakeDecel * -throttle * mass * g);
                    else if (fwd > -ReverseSpeed) Body.AddForce(transform.forward * throttle * Accel * 0.6f * mass * g);
                }
                else
                {
                    Body.AddForce(-transform.forward * fwd * 0.5f * mass * g); // rolling resistance
                }

                if (handbrake) Body.AddForce(-transform.forward * Mathf.Sign(fwd) * Mathf.Min(Mathf.Abs(fwd) * 2f, 9f) * mass * g);

                float grip = Grip * (handbrake ? 0.22f : 1f) * weatherGrip * (Boosting ? 1.3f : 1f);
                Body.AddForce(-transform.right * lat * grip * mass * g);

                float speedFactor = Mathf.Clamp01(Mathf.Abs(fwd) / 5f);
                float highSpeedDamp = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(Mathf.Abs(fwd) / top));
                float targetYaw = steer * TurnRate * speedFactor * highSpeedDamp * Mathf.Sign(fwd) * (handbrake ? 1.5f : 1f);
                Vector3 av = Body.angularVelocity;
                av.y = Mathf.Lerp(av.y, targetYaw, 8f * dt);
                Body.angularVelocity = av;

                Body.AddForce(-transform.up * Mathf.Abs(fwd) * mass * 0.06f); // downforce
            }

            // Arcade recovery: flip back upright when stuck on the roof or side
            if (transform.up.y < 0.3f && v.magnitude < 2f)
            {
                upsideDownTime += dt;
                if (upsideDownTime > 2f)
                {
                    transform.SetPositionAndRotation(transform.position + Vector3.up * 1.5f, Quaternion.Euler(0, transform.eulerAngles.y, 0));
                    Body.velocity = Vector3.zero;
                    Body.angularVelocity = Vector3.zero;
                    upsideDownTime = 0f;
                }
            }
            else upsideDownTime = 0f;

            // Water: cars sink and stall
            if (transform.position.y < CityGenerator.WaterLevel - 0.4f && !Drowned)
            {
                Body.drag = 3f;
                underwaterTime += dt;
                if (underwaterTime > 1.5f) Drown();
            }
        }

        bool WheelRay(Vector3 origin, Vector3 dir, float len, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(origin, dir, rayHits, len, ~0, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (rayHits[i].rigidbody == Body) continue;
                if (rayHits[i].collider.GetComponentInParent<Pedestrian>()) continue;
                if (rayHits[i].distance < bestD) { bestD = rayHits[i].distance; best = rayHits[i]; found = true; }
            }
            return found;
        }

        void Drown()
        {
            Drowned = true;
            if (PlayerDriver)
            {
                var p = PlayerDriver;
                p.ExitVehicle(false);
                GameEvents.ShowToast("Your ride sank. Swim for it!", 2f);
            }
            if (engine) engine.Stop();
            Health.Damage(99999f, null);
        }

        void OnCollisionEnter(Collision c)
        {
            float impact = c.relativeVelocity.magnitude;
            var other = c.collider.GetComponentInParent<Health>();
            if (other && other.Kind != HealthKind.Vehicle && other != Health && impact > 5f)
            {
                other.Damage(impact * 9f, gameObject); // run someone over
                return;
            }
            if (impact > 8f) Health.Damage((impact - 8f) * 14f, other ? other.gameObject : null);
            if (PlayerDriver && impact > 6f) AudioManager.Play3D(ProceduralAudio.Crash, c.GetContact(0).point, Mathf.Clamp01(impact / 25f));
        }

        void OnDamaged(float amount, GameObject source)
        {
            // Some damage passes through to the driver
            if (PlayerDriver && source && source != PlayerDriver.gameObject) PlayerDriver.Health.Damage(amount * 0.08f, source);
        }

        void OnDestroyed(Health h, GameObject source)
        {
            if (!Drowned)
            {
                if (PlayerDriver) PlayerDriver.Health.Damage(9999f, source);
                if (PlayerDriver) PlayerDriver.ExitVehicle(false);
                WeaponFx.Explosion(transform.position + Vector3.up, 7f, 160f, source);
                Body.AddForce(Vector3.up * 7f, ForceMode.VelocityChange);
            }
            if (PlayerDriver) PlayerDriver.ExitVehicle(false);
            var traffic = GetComponent<TrafficDriver>();
            if (traffic && traffic.enabled) traffic.Eject(dead: true);
            foreach (var r in paintRenderers) r.sharedMaterial = MaterialLibrary.Lit(new Color(0.1f, 0.09f, 0.09f));
            AIDriver = null;
        }

        public void Honk()
        {
            if (Time.time < honkCooldown) return;
            honkCooldown = Time.time + 2.5f;
            AudioManager.Play3D(ProceduralAudio.Honk, transform.position, 0.7f);
        }
    }

    /// <summary>Alternating red/blue light bar.</summary>
    public class PoliceLights : MonoBehaviour
    {
        public GameObject Red, Blue;
        void Update()
        {
            bool phase = Mathf.Repeat(Time.time * 3f, 1f) > 0.5f;
            if (Red) Red.SetActive(phase);
            if (Blue) Blue.SetActive(!phase);
        }
    }
}
