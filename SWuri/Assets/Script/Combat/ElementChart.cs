// 속성 상성표 (몬스터 전용, 보스는 속성 없음)
// 물 → 불 → 풀 → 물 : 앞이 뒤에게 유리 (물은 불에, 불은 풀에, 풀은 물에 강함)
// 몇 대 맞으면 죽는지로 정함: 유리 1대 / 보통 2대 / 불리 2대
// 노말 스펠이나 노말 몬스터, 같은 속성끼리는 '보통'
public enum Affinity { Neutral, Advantage, Disadvantage }

public static class ElementChart
{
    // 처치에 필요한 타수 (여기 숫자만 바꾸면 전체 몬스터에 적용)
    public const int HitsAdvantage = 1;
    public const int HitsNeutral = 2;
    public const int HitsDisadvantage = 2;

    // 공격 속성(스펠)이 방어 속성(몬스터)에게 유리한지
    public static Affinity Get(MagicElement attack, MagicElement defend)
    {
        if (attack == MagicElement.Normal || defend == MagicElement.Normal || attack == defend)
            return Affinity.Neutral;
        if (Beats(attack) == defend) return Affinity.Advantage;
        if (Beats(defend) == attack) return Affinity.Disadvantage;
        return Affinity.Neutral;
    }

    public static int HitsToKill(MagicElement attack, MagicElement defend) => Get(attack, defend) switch
    {
        Affinity.Advantage => HitsAdvantage,
        Affinity.Disadvantage => HitsDisadvantage,
        _ => HitsNeutral,
    };

    // 이 속성이 이기는 속성
    private static MagicElement Beats(MagicElement e) => e switch
    {
        MagicElement.Water => MagicElement.Fire,
        MagicElement.Fire => MagicElement.Grass,
        MagicElement.Grass => MagicElement.Water,
        _ => MagicElement.Normal,
    };
}
