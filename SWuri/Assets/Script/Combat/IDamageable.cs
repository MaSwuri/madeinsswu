// 맞을 수 있는 모든 것(몬스터, 보스, 플레이어)의 공통 약속
public interface IDamageable
{
    bool IsDead { get; }
    void TakeDamage(float damage, SpellData spell = null);
}