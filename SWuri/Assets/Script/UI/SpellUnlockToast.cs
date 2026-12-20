using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 새 스펠 해금 알림: "새 주문 획득! 불꽃"을 잠깐 보여줌
// 여러 개가 연달아 오면 차례대로 표시
// HUD Canvas의 알림 오브젝트에 붙임
public class SpellUnlockToast : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;      // 투명도 조절용
    [SerializeField] private TMP_Text label;
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.3f;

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
        queue.Enqueue(spell);
        if (running == null) running = StartCoroutine(ShowQueue());
    }

    private IEnumerator ShowQueue()
    {
        while (queue.Count > 0)
        {
            SpellData s = queue.Dequeue();
            label.text = $"새 주문 획득!\n<b>{s.spellName}</b>";
            yield return Fade(0f, 1f);
            yield return new WaitForSecondsRealtime(showTime);
            yield return Fade(1f, 0f);
        }
        running = null;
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