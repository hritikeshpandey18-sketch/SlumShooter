using System;
using UnityEngine;

// Hit points for the player and the enemies.
public class Health : MonoBehaviour
{
    public float maxHealth = 100f;

    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;
    public float Fraction => maxHealth > 0 ? Current / maxHealth : 0f;

    public event Action<float, Transform> OnDamaged; // amount, attacker
    public event Action OnDied;

    void Awake() => Current = maxHealth;

    public void TakeDamage(float amount, Transform attacker = null)
    {
        if (IsDead) return;
        Current = Mathf.Max(0f, Current - amount);
        OnDamaged?.Invoke(amount, attacker);
        if (IsDead) OnDied?.Invoke();
    }

    public void Heal(float amount)
    {
        if (IsDead) return;
        Current = Mathf.Min(maxHealth, Current + amount);
    }
}
