using UnityEngine;
using UnityEngine.UI;

// 화면 가운데 조준점
// - 크기를 AimTargeter의 조준 원과 맞춰서 "이 원 안에 넣으면 잡힌다"가 보이게 함
// - 타겟이 잡히면 색·크기 변경, 플레이 중이 아니면 숨김
// HUD Canvas에 붙임
public class CrosshairUI : MonoBehaviour
{
    [SerializeField] private Image crosshair;                                  // 가운데 원 이미지
    [SerializeField] private bool matchAimRadius = true;                       // 원 크기를 조준 판정 크기와 맞춤
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] private Color lockColor = new Color(1f, 0.35f, 0.3f, 1f);
    [SerializeField] private float lockScale = 1.15f;
    [SerializeField] private float lerpSpeed = 15f;

    private Canvas rootCanvas;

    private void Awake()
    {
        Canvas c = GetComponentInParent<Canvas>();
        if (c != null) rootCanvas = c.rootCanvas;
    }

    private void Update()
    {
        if (crosshair == null) return;

        // 커서를 잠그는 상황(= 스테이지 플레이 중)에만 보임
        bool show = GameManager.Instance == null || GameManager.Instance.ShouldLockCursor;
        crosshair.enabled = show;
        if (!show) return;

        AimTargeter aim = AimTargeter.Instance;
        bool locked = aim != null && aim.Current != null;

        // 조준 원 크기 맞추기: 화면 높이 × 반지름 × 2 (Canvas 배율 보정)
        if (matchAimRadius && aim != null && rootCanvas != null)
        {
            float px = aim.AimRadius * 2f * Screen.height / rootCanvas.scaleFactor;
            crosshair.rectTransform.sizeDelta = new Vector2(px, px);
        }

        float k = lerpSpeed * Time.unscaledDeltaTime;
        crosshair.color = Color.Lerp(crosshair.color, locked ? lockColor : idleColor, k);
        crosshair.rectTransform.localScale = Vector3.Lerp(
            crosshair.rectTransform.localScale, Vector3.one * (locked ? lockScale : 1f), k);
    }
}