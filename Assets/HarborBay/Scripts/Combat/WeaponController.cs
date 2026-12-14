using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    public class WeaponData
    {
        public string Name;
        public float Damage, FireRate, Range, Spread, ReloadTime;
        public int Clip, Pellets = 1, Price;
        public bool Melee;
    }

    public static class WeaponCatalog
    {
        public static readonly WeaponData Fists = new WeaponData
            { Name = "Fists", Damage = 12, FireRate = 2.2f, Range = 1.8f, Melee = true };
        public static readonly WeaponData Pistol = new WeaponData
            { Name = "Pistol", Damage = 26, FireRate = 3.2f, Range = 60, Spread = 0.012f, Clip = 12, ReloadTime = 1.3f, Price = 0 };
        public static readonly WeaponData SMG = new WeaponData
            { Name = "SMG", Damage = 14, FireRate = 10f, Range = 45, Spread = 0.03f, Clip = 30, ReloadTime = 1.8f, Price = 1500 };
        public static readonly WeaponData Shotgun = new WeaponData
            { Name = "Shotgun", Damage = 13, FireRate = 1.1f, Range = 22, Spread = 0.07f, Clip = 6, Pellets = 7, ReloadTime = 2.4f, Price = 2500 };

        public static readonly WeaponData[] All = { Fists, Pistol, SMG, Shotgun };

        public static WeaponData Get(string name)
        {
            foreach (var w in All) if (w.Name == name) return w;
            return Fists;
        }
    }

    /// <summary>Hitscan weapons with aim assist, clips and reloads. Infinite reserve ammo for the vertical slice.</summary>
    public class WeaponController : MonoBehaviour
    {
        public WeaponData Current = WeaponCatalog.Pistol;
        readonly Dictionary<string, int> clip = new Dictionary<string, int>();
        float nextFire, reloadEnd;
        Transform muzzle;

        public bool Reloading => Time.time < reloadEnd;
        public int Ammo => Current.Melee ? 0 : (clip.TryGetValue(Current.Name, out var a) ? a : Current.Clip);

        public void Init(Transform muzzleTransform) { muzzle = muzzleTransform; }

        public void Equip(string name)
        {
            Current = WeaponCatalog.Get(name);
            reloadEnd = 0f;
        }

        public void StartReload()
        {
            if (Current.Melee || Reloading || Ammo == Current.Clip) return;
            reloadEnd = Time.time + Current.ReloadTime;
            clip[Current.Name] = Current.Clip;
        }

        public void TryFire(Camera cam)
        {
            if (Time.time < nextFire || Reloading || Current == null) return;
            nextFire = Time.time + 1f / Current.FireRate;

            if (Current.Melee) { Punch(); return; }
            if (Ammo <= 0) { StartReload(); return; }
            clip[Current.Name] = Ammo - 1;

            Vector3 origin = muzzle ? muzzle.position + muzzle.forward * 0.25f : transform.position + Vector3.up * 1.4f;

            // Aim where the crosshair points, starting the ray in front of the player so it never hits them.
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.55f, 0f));
            float skip = Vector3.Distance(cam.transform.position, transform.position) + 0.6f;
            Vector3 rayStart = ray.GetPoint(skip);
            Vector3 aimPoint = Physics.Raycast(rayStart, ray.direction, out var camHit, Current.Range, ~0, QueryTriggerInteraction.Ignore)
                ? camHit.point : ray.GetPoint(Current.Range + skip);

            var assist = FindAssistTarget(ray, origin);
            if (assist) aimPoint = assist.AimPoint;

            for (int i = 0; i < Current.Pellets; i++)
            {
                Vector3 dir = (aimPoint - origin).normalized + Random.insideUnitSphere * Current.Spread;
                WeaponFx.Shoot(origin, dir.normalized, Current.Range, Current.Damage, gameObject, MaterialLibrary.Gold);
            }
            GameEvents.RaiseGunshot(origin, gameObject);
            AudioManager.Play3D(ProceduralAudio.Gunshot, origin, 0.9f, Current == WeaponCatalog.Shotgun ? 0.7f : 1f);

            if (Ammo <= 0) StartReload();
        }

        /// <summary>Soft lock-on: the closest person within a narrow cone of the crosshair.</summary>
        Health FindAssistTarget(Ray ray, Vector3 origin)
        {
            Health best = null;
            float bestScore = float.MaxValue;
            const float maxAngle = 9f;
            foreach (var h in Health.All)
            {
                if (!h || h.IsDead || h.gameObject == gameObject) continue;
                if (h.Kind != HealthKind.Civilian && h.Kind != HealthKind.Police) continue;
                Vector3 to = h.AimPoint - ray.origin;
                float dist = Vector3.Distance(origin, h.AimPoint);
                if (dist > Current.Range) continue;
                float angle = Vector3.Angle(ray.direction, to);
                if (angle > maxAngle) continue;
                float score = angle + dist * 0.05f + (h.Kind == HealthKind.Police ? -1f : 0f);
                if (score >= bestScore) continue;
                if (!Util.LineOfSight(origin, h.AimPoint, h.transform)) continue;
                best = h;
                bestScore = score;
            }
            return best;
        }

        void Punch()
        {
            Vector3 c = transform.position + transform.forward * 0.9f + Vector3.up * 1.1f;
            foreach (var col in Physics.OverlapSphere(c, 0.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = col.GetComponentInParent<Health>();
                if (!h || h.gameObject == gameObject) continue;
                h.Damage(Current.Damage, gameObject);
                AudioManager.Play3D(ProceduralAudio.Punch, c, 0.8f);
                break;
            }
        }
    }
}
