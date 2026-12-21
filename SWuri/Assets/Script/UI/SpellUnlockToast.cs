using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 새 스펠 해금 알림: "새 주문 획득! 불꽃"을 잠깐 보여줌
// 여러 개가 연달아 오면 차례대로 표시ㄴㄴㄴ
// HUD Canvas의 알림 오브젝트에 붙임
public class SpellUnlockToast : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;      // 투명도 조절용
    [SerializeField] private TMP_Text label;
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.3f;

    [Header("속성별 색상 코드 (HEX)")]
    [SerializeField] private string fireColorHex = "#F65D63";   // 불
    [SerializeField] private string grassColorHex = "#78D63C";  // 풀
    [SerializeField] private string waterColorHex = "#7FCCEF";  // 물
    [SerializeField] private string defaultColorHex = "#FFFFFF"; // 기본/예외

    private readonly Queue<SpellData> queue = new Queue<SpellData>();
    private Coroutine running;

    private void Awake()
    {
        if (group != null) group.alpha = 0f;
    }

    private void OnEnable() => GameEvents.SpellUnlocked += OnUnlocked;

    private void OnDisable()
    {
        GameEvents.SpellUnlocked -= OnUnlocked;
        running = null;   // 꺼지면 코루틴도 멈추므로 다시 시작할 수 있게
    }

    private void OnUnlocked(SpellData spell)
    {
        if (spell == null) return;

        // 노말 속성이거나 기본 해금 스펠은 알림 제외
        if (spell.elementType == MagicElement.Normal || spell.unlockedByDefault)
            return;

        queue.Enqueue(spell);
        if (running == null) running = StartCoroutine(ShowQueue());
    }

    private IEnumerator ShowQueue()
    {
        while (queue.Count > 0)
        {
            SpellData s = queue.Dequeue();

            string hex = GetColorHex(s.elementType);
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                label.color = c;

            label.text = $"{s.spellName}";
            yield return Fade(0f, 1f);
            yield return new WaitForSecondsRealtime(showTime);
            yield return Fade(1f, 0f);
        }
        running = null;
    }

    private string GetColorHex(MagicElement element)
    {
        switch (element)
        {
            case MagicElement.Fire:  return fireColorHex;
            case MagicElement.Grass: return grassColorHex;
            case MagicElement.Water: return waterColorHex;
            default:                 return defaultColorHex;
        }
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        group.alpha = to;
    }
}
