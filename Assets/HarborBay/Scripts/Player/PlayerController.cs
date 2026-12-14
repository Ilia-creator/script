using System.Collections;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Third-person on-foot controller: run, sprint, jump, ledge climb, swim, cover,
    /// shooting and entering vehicles. One instance per protagonist.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public CharacterProfile Profile;
        public int Index;
        public CharacterController CC { get; private set; }
        public Health Health { get; private set; }
        public WeaponController Weapon { get; private set; }
        public VehicleController CurrentVehicle { get; private set; }

        public bool Controlled;
        public bool InCover, Swimming, Climbing, IsAiming;
        public float SprintBoostUntil;

        public const float Gravity = -22f;
        const float JumpVelocity = 7.2f;

        Vector3 velocity;
        Vector3 coverNormal;
        Transform visual;
        Renderer jacket;
        GameObject gunVisual;
        float bob;

        public static PlayerController Create(CharacterProfile profile, int index, Vector3 position)
        {
            var go = new GameObject(profile.Name);
            go.transform.position = position;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.45f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;

            var pc = go.AddComponent<PlayerController>();
            pc.Profile = profile;
            pc.Index = index;
            pc.CC = cc;
            pc.Health = go.AddComponent<Health>();
            pc.Health.Init(HealthKind.Player, 200f, 1.3f);
            pc.Weapon = go.AddComponent<WeaponController>();
            pc.BuildVisual();
            pc.Weapon.Init(pc.gunVisual.transform);
            pc.Health.Died += (h, src) => GameManager.Instance.OnPlayerDown(pc);
            return pc;
        }

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var p = Profile;
            Util.Prim(PrimitiveType.Capsule, "Legs", visual, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.42f),
                MaterialLibrary.Lit(p.Pants), false);
            jacket = Util.Box("Jacket", visual, new Vector3(0, 1.12f, 0), new Vector3(0.62f, 0.62f, 0.38f),
                MaterialLibrary.Lit(p.OutfitColors[0]), false).GetComponent<Renderer>();
            Util.Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0, 1.6f, 0), new Vector3(0.34f, 0.36f, 0.34f),
                MaterialLibrary.Lit(p.Skin), false);
            Util.Box("Hair", visual, new Vector3(0, 1.75f, -0.03f), new Vector3(0.33f, 0.12f, 0.34f),
                MaterialLibrary.Lit(p.Hair), false);
            Util.Box("ArmL", visual, new Vector3(-0.4f, 1.05f, 0), new Vector3(0.16f, 0.55f, 0.16f),
                MaterialLibrary.Lit(p.OutfitColors[0]), false);
            Util.Box("ArmR", visual, new Vector3(0.4f, 1.05f, 0.1f), new Vector3(0.16f, 0.55f, 0.16f),
                MaterialLibrary.Lit(p.OutfitColors[0]), false);
            gunVisual = Util.Box("Gun", visual, new Vector3(0.4f, 1.2f, 0.45f), new Vector3(0.1f, 0.14f, 0.38f),
                MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.14f)), false);
        }

        public void SetOutfit(int i)
        {
            var mat = MaterialLibrary.Lit(Profile.OutfitColors[Mathf.Clamp(i, 0, Profile.OutfitColors.Length - 1)]);
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
                if (r.name == "Jacket" || r.name.StartsWith("Arm")) r.sharedMaterial = mat;
        }

        public void SetControlled(bool on)
        {
            Controlled = on;
            if (!on) { IsAiming = false; ExitCover(); }
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            CC.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            CC.enabled = true;
            velocity = Vector3.zero;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Paused || Climbing || Health.IsDead) return;
            float dt = Time.deltaTime;

            if (!Controlled)
            {
                // Idle body: just keep it on the ground.
                if (!CC.isGrounded) { velocity.y += Gravity * dt; CC.Move(Vector3.up * velocity.y * dt); }
                gunVisual.SetActive(Weapon.Current != null && !Weapon.Current.Melee);
                return;
            }

            var inp = MobileInput.I;
            var cam = gm.Cam;
            Vector3 wish = cam.FlatForward * inp.Move.y + cam.FlatRight * inp.Move.x;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            Swimming = transform.position.y < CityGenerator.WaterLevel - 1.15f;

            if (inp.Down(Btn.Interact) && TryEnterVehicle()) return;
            if (inp.Down(Btn.Cover) && !Swimming) { if (InCover) ExitCover(); else TryEnterCover(); }

            bool firing = inp.Held(Btn.Fire) && !Swimming;
            IsAiming = firing;
            bool sprint = inp.Held(Btn.Sprint) || Time.time < SprintBoostUntil;

            float speed;
            if (Swimming) speed = sprint ? 3.6f : 2.4f;
            else if (InCover) speed = 1.8f;
            else if (firing) speed = 3.2f;
            else speed = sprint ? (Time.time < SprintBoostUntil ? 10f : 7.5f) : 4.3f;

            Vector3 move = wish * speed;

            if (InCover)
            {
                if (Vector3.Dot(wish, coverNormal) > 0.7f) ExitCover();
                else
                {
                    move = Vector3.ProjectOnPlane(move, coverNormal);
                    // Leave cover if we slide off the end of the wall
                    Vector3 chest = transform.position + Vector3.up * 0.8f;
                    if (!Physics.Raycast(chest + move.normalized * 0.4f, -coverNormal, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        move = Vector3.zero;
                }
            }

            if (Swimming)
            {
                float targetY = CityGenerator.WaterLevel - 1.35f;
                velocity.y = (targetY - transform.position.y) * 3f;
                if (inp.Down(Btn.Jump)) TryClimb();
            }
            else if (CC.isGrounded)
            {
                velocity.y = -2f;
                if (inp.Down(Btn.Jump) && !InCover && !TryClimb()) velocity.y = JumpVelocity;
            }
            else velocity.y += Gravity * dt;

            CC.Move((move + Vector3.up * velocity.y) * dt);

            // Facing
            Vector3 face = firing ? cam.FlatForward : (InCover ? -coverNormal : wish);
            if (face.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 12f * dt);

            if (firing) Weapon.TryFire(cam.Cam);

            // Visual feedback: crouch in cover, bob while running, lie flat while swimming
            bob += move.magnitude * dt * 2.2f;
            float crouch = InCover ? 0.7f : 1f;
            visual.localScale = Vector3.Lerp(visual.localScale, new Vector3(1, crouch, 1), 10f * dt);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(Swimming ? 70f : 0f, 0, 0), 6f * dt);
            visual.localPosition = new Vector3(0, Swimming ? 0.9f : Mathf.Abs(Mathf.Sin(bob)) * 0.06f, 0);
            gunVisual.SetActive(Weapon.Current != null && !Weapon.Current.Melee);

            if (transform.position.y < -25f) Teleport(gm.City.PlayerSpawn, 0f);
        }

        bool TryClimb()
        {
            Vector3 fwd = transform.forward;
            Vector3 chest = transform.position + Vector3.up * 1.0f;
            if (!Physics.Raycast(chest, fwd, out var wall, 1.0f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (wall.collider.attachedRigidbody && !wall.collider.attachedRigidbody.isKinematic) return false;

            Vector3 probe = transform.position + fwd * (wall.distance + 0.45f) + Vector3.up * 3.0f;
            if (!Physics.Raycast(probe, Vector3.down, out var top, 3.0f, ~0, QueryTriggerInteraction.Ignore)) return false;
            float h = top.point.y - transform.position.y;
            if (h < 0.4f || h > 2.7f) return false;

            Vector3 standPos = top.point + Vector3.up * 0.05f;
            if (Physics.CheckCapsule(standPos + Vector3.up * 0.4f, standPos + Vector3.up * 1.5f, 0.3f, ~0,
                    QueryTriggerInteraction.Ignore)) return false;
            StartCoroutine(ClimbRoutine(standPos));
            return true;
        }

        IEnumerator ClimbRoutine(Vector3 target)
        {
            Climbing = true;
            CC.enabled = false;
            Vector3 start = transform.position;
            Vector3 up = new Vector3(start.x, target.y, start.z);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.35f;
                transform.position = Vector3.Lerp(start, up, t);
                yield return null;
            }
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.2f;
                transform.position = Vector3.Lerp(up, target, t);
                yield return null;
            }
            CC.enabled = true;
            velocity = Vector3.zero;
            Climbing = false;
        }

        void TryEnterCover()
        {
            Vector3 chest = transform.position + Vector3.up * 0.8f;
            Vector3 dir = GameManager.Instance.Cam.FlatForward;
            if (!Physics.Raycast(chest, dir, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(chest, transform.forward, out hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                GameEvents.ShowToast("No cover nearby", 1.2f);
                return;
            }
            if (hit.collider.attachedRigidbody && !hit.collider.attachedRigidbody.isKinematic) return;
            coverNormal = Util.Flat(hit.normal).normalized;
            if (coverNormal.sqrMagnitude < 0.5f) return;
            Vector3 snap = hit.point + coverNormal * 0.45f;
            snap.y = transform.position.y;
            CC.Move(snap - transform.position);
            InCover = true;
            Health.DamageMultiplier = 0.35f;
        }

        public void ExitCover()
        {
            InCover = false;
            if (Health) Health.DamageMultiplier = 1f;
        }

        bool TryEnterVehicle()
        {
            VehicleController best = null;
            float bestD = 4.5f;
            foreach (var v in VehicleController.All)
            {
                if (!v || v.Health.IsDead || v.PlayerDriver || v.Drowned) continue;
                float d = Vector3.Distance(transform.position, v.transform.position);
                if (d < bestD) { bestD = d; best = v; }
            }
            if (!best) return false;
            ExitCover();
            IsAiming = false;
            CurrentVehicle = best;
            best.OnPlayerEnter(this);
            gameObject.SetActive(false);
            GameManager.Instance.OnPlayerVehicleChanged();
            return true;
        }

        public void ExitVehicle(bool bail)
        {
            var v = CurrentVehicle;
            if (!v) return;
            CurrentVehicle = null;
            v.OnPlayerExit();

            Vector3 basePos = v.transform.position;
            Vector3[] offsets = { -v.transform.right * 2.3f, v.transform.right * 2.3f, Vector3.up * 2.2f };
            Vector3 exit = basePos + offsets[2];
            foreach (var o in offsets)
            {
                Vector3 p = basePos + o + Vector3.up * 0.3f;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                { exit = p; break; }
            }
            gameObject.SetActive(true);
            Teleport(exit, v.transform.eulerAngles.y);
            if (bail)
            {
                Health.Damage(15f, null);
                GameEvents.ShowToast("Bailed out!", 1.5f);
            }
            GameManager.Instance.OnPlayerVehicleChanged();
        }

        /// <summary>Removes the player from a vehicle without the normal exit (respawn, explosion).</summary>
        public void ForceLeaveVehicle()
        {
            if (CurrentVehicle) ExitVehicle(false);
        }
    }
}
