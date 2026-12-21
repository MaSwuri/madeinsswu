using TMPro;
using UnityEngine;

// HUD 점수·남은 시간 표시
// - 남은 시간이 warnSeconds(30초) 이하면 시간 부분이 빨갛게 깜빡임 (TMP 리치 텍스트 색 태그)
// - MobStageDirector가 연결되어 있으면(1_mob): "이번 스테이지 점수 / 목표 점수" + 남은 시간
// - 비어 있으면(3_boss): 한 판 전체 점수만
// 값이 바뀔 때만 글자를 다시 씀 (매 프레임 문자열을 만들지 않게)
public class ScoreHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private MobStageDirector director;                // 비우면 전체 점수만 표시
    [SerializeField] private string scoreFormat = "Score: {0}";        // 디렉터 없을 때: {0} = 전체 점수
    [SerializeField] private string goalFormat = "Score: {0}/{1}";     // 디렉터 있을 때: {0} = 스테이지 점수, {1} = 목표
    [SerializeField] private string timeFormat = "   Time: {0}:{1:00}"; // {0} = 분, {1} = 초

    [Header("남은 시간 경고")]
    [SerializeField] private int warnSeconds = 30;                              // 이 시간 이하면 빨갛게 깜빡임
    [SerializeField] private Color warnColor = new Color(1f, 0.23f, 0.23f);     // 빨강
    [SerializeField, Min(0.05f)] private float blinkInterval = 0.5f;            // 밝게/흐리게 바뀌는 간격(초)
    [SerializeField, Range(0f, 1f)] private float blinkDimAlpha = 0.25f;        // 흐릴 때 투명도

    private int lastScore = -1;
    private int lastSeconds = -1;
    private int lastBlink = -1;

    // [추가] 처치 점수 팝업도 HUD와 같은 폰트를 쓰게 넘겨 줌
    private void Awake()
    {
        if (scoreText != null && scoreText.font != null) ScorePopup.Font = scoreText.font;
    }

    private void Update()
    {
        if (scoreText == null) return;

        int score, seconds;
        if (director != null)
        {
            score = director.StageScore;
            seconds = Mathf.CeilToInt(director.TimeLeft);
        }
        else
        {
            GameManager gm = GameManager.Instance;
            score = gm != null && gm.Run != null ? gm.Run.Score : 0;
            seconds = -1;
        }

        // 깜빡임 단계: -1 = 경고 아님, 0 = 밝게, 1 = 흐리게 (0초가 되면 밝게 고정)
        bool warn = director != null && seconds <= warnSeconds;
        int blink = !warn ? -1 : (seconds <= 0 ? 0 : (int)(Time.time / blinkInterval) % 2);

        if (score == lastScore && seconds == lastSeconds && blink == lastBlink) return;   // 바뀐 게 없으면 그대로
        lastScore = score;
        lastSeconds = seconds;
        lastBlink = blink;

        if (director == null)
        {
            scoreText.text = string.Format(scoreFormat, score);
            return;
        }

        string time = string.Format(timeFormat, seconds / 60, seconds % 60);
        if (warn)
        {
            Color c = warnColor;
            c.a = blink == 1 ? blinkDimAlpha : 1f;
            time = $"<color=#{ColorUtility.ToHtmlStringRGBA(c)}>{time}</color>";
        }
        scoreText.text = string.Format(goalFormat, score, director.TargetScore) + time;
    }
}
