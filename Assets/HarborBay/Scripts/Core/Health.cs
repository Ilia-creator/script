using System;
using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    public enum HealthKind { Player, Civilian, Police, Vehicle }

    /// <summary>Damageable component shared by players, pedestrians, police and vehicles.</summary>
    public class Health : MonoBehaviour
    {
        public static readonly List<Health> All = new List<Health>();

        public HealthKind Kind;
        public float Max = 100f;
        public float Current = 100f;
        public float Armor;
        public float DamageMultiplier = 1f;
        public float AimHeight = 1.3f;
        public bool Invulnerable;
        public bool IsDead { get; private set; }

        public event Action<Health, GameObject> Died;
        public event Action<float, GameObject> Damaged;

        public Vector3 AimPoint => transform.position + Vector3.up * AimHeight;

        public void Init(HealthKind kind, float max, float aimHeight)
        {
            Kind = kind; Max = max; Current = max; AimHeight = aimHeight; IsDead = false;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void ResetHealth() { IsDead = false; Current = Max; }

        public void Heal(float amount) { if (!IsDead) Current = Mathf.Min(Max, Current + amount); }

        public void Damage(float amount, GameObject source)
        {
            if (IsDead || Invulnerable || amount <= 0f) return;
            amount *= DamageMultiplier;
            if (Armor > 0f)
            {
                float absorbed = Mathf.Min(Armor, amount * 0.7f);
                Armor -= absorbed;
                amount -= absorbed;
            }
            Current -= amount;
            bool killed = Current <= 0f;
            Damaged?.Invoke(amount, source);
            if (WantedSystem.Instance) WantedSystem.Instance.ReportDamage(this, source, killed);
            if (killed)
            {
                Current = 0f;
                IsDead = true;
                Died?.Invoke(this, source);
            }
        }
    }
}
