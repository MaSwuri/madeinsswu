using System;
using UnityEngine;

// 플레이어 체력 (0이 되면 게임 오버)
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;

    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;

    public event Action<int, int> HealthChanged;   // (현재, 최대) → 체력바 UI용

    private void Awake()
    {
        Current = maxHealth;
    }

    // 체력바 초기 표시
    private void Start()
    {
        HealthChanged?.Invoke(Current, maxHealth);
    }

    // 피해
    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return;

        Current = Mathf.Max(0, Current - amount);
        HealthChanged?.Invoke(Current, maxHealth);

        if (IsDead && GameManager.Instance != null) GameManager.Instance.TriggerGameOver();
    }

    // 회복
    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;

        Current = Mathf.Min(maxHealth, Current + amount);
        HealthChanged?.Invoke(Current, maxHealth);
    }
}