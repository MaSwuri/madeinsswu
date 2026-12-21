using TMPro;
using UnityEngine;

// 처치 점수 팝업: 몬스터 머리 위에 "+300"이 떠오르며 흐려지고 사라짐
// - 글자 색은 몬스터 속성 색 (물 파랑 / 불 주황빨강 / 풀 초록 / 노말 흰색)
// - GameManager가 점수를 더할 때 ScorePopup.Spawn(위치, 점수, 몬스터 속성)으로 만듦 (씬에 따로 놓을 필요 없음)
// - 항상 카메라를 바라보고, 거리와 상관없이 화면에서 비슷한 크기로 보임
// - 폰트: ScoreHUD가 자기 폰트를 Font에 넣어 줌 (HUD와 같은 폰트). 없으면 TMP 설정의 기본 폰트
public class ScorePopup : MonoBehaviour
{
    // 모양 (필요하면 여기 숫자만 조정)
    private const float Duration = 1.0f;       // 보이는 시간(초)
    private const float RiseHeight = 1.2f;     // 떠오르는 높이(m, 10m 거리 기준)
    private const float FontSize = 5f;
    private const float SizePerMeter = 0.1f;   // 거리 1m당 크기 배율 (10m에서 1배)
    private const float PopScale = 1.4f;       // 처음 튀어나올 때 크기
    private const float PopTime = 0.15f;       // 원래 크기로 돌아오는 시간(초)
    // 속성별 글자 색
    private static readonly Color WaterColor  = new Color(0.35f, 0.7f, 1f);    // 파랑
    private static readonly Color FireColor   = new Color(1f, 0.42f, 0.2f);    // 주황빨강
    private static readonly Color GrassColor  = new Color(0.45f, 0.9f, 0.35f); // 초록
    private static readonly Color NormalColor = Color.white;                   // 노말

    // 속성별 색 (조준점 CrosshairUI도 같은 색을 씀)
    public static Color ElementColor(MagicElement e) => e switch
    {
        MagicElement.Water => WaterColor,
        MagicElement.Fire => FireColor,
        MagicElement.Grass => GrassColor,
        _ => NormalColor,
    };

    public static TMP_FontAsset Font;   // ScoreHUD가 지정

    private TextMeshPro tmp;
    private Vector3 startPos;
    private float t;

    // 팝업 틀: 처음 한 번만 만들고(꺼 둔 상태) 이후에는 복제해서 씀
    // - TMP 텍스트를 AddComponent로 새로 만들면 그 순간 기본 폰트를 찾느라 경고가 날 수 있어서,
    //   폰트를 넣어 둔 틀을 복제하는 방식으로 매번 새로 만들지 않음
    // - 씬이 바뀌면 틀도 같이 사라지고, 다음 팝업 때 다시 만듦
    private static ScorePopup template;

    public static void Spawn(Vector3 worldPos, int score, MagicElement element)
    {
        TMP_FontAsset font = Font != null ? Font : TMP_Settings.defaultFontAsset;
        if (font == null) return;   // 폰트가 없으면 글자가 안 그려지고 경고만 쌓이므로 만들지 않음

        ScorePopup popup = Instantiate(GetTemplate(font), worldPos, Quaternion.identity);
        popup.name = "ScorePopup";
        popup.tmp = popup.GetComponent<TextMeshPro>();
        popup.tmp.text = "+" + score;
        popup.tmp.color = ElementColor(element);
        popup.startPos = worldPos;
        popup.t = 0f;
        popup.Apply(0f);
        popup.gameObject.SetActive(true);
    }

    private static ScorePopup GetTemplate(TMP_FontAsset font)
    {
        if (template != null)
        {
            if (template.tmp.font != font) template.tmp.font = font;
            return template;
        }

        GameObject go = new GameObject("ScorePopupTemplate");
        go.SetActive(false);   // 틀 자체는 화면에 안 보이고 Update도 안 돌게

        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.font = font;
        text.fontSize = FontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.outlineWidth = 0.25f;                       // 검은 테두리 (밝은 배경에서도 보이게)
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.rectTransform.sizeDelta = new Vector2(10f, 2f);

        template = go.AddComponent<ScorePopup>();
        template.tmp = text;
        return template;
    }

    private void Update()
    {
        t += Time.deltaTime;
        if (t >= Duration)
        {
            Destroy(gameObject);
            return;
        }
        Apply(t / Duration);
    }

    // k: 0(시작) ~ 1(끝)
    private void Apply(float k)
    {
        Camera cam = Camera.main;
        float distScale = 1f;
        if (cam != null)
        {
            transform.rotation = cam.transform.rotation;   // 카메라를 정면으로
            distScale = Mathf.Max(0.5f, Vector3.Distance(cam.transform.position, startPos) * SizePerMeter);
        }

        float ease = 1f - (1f - k) * (1f - k);              // 처음엔 빠르게, 끝엔 천천히 떠오름
        transform.position = startPos + Vector3.up * RiseHeight * distScale * ease;

        float pop = t < PopTime ? Mathf.Lerp(PopScale, 1f, t / PopTime) : 1f;
        transform.localScale = Vector3.one * distScale * pop;

        if (tmp != null) tmp.alpha = k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f;   // 후반부에 흐려짐
    }
}
