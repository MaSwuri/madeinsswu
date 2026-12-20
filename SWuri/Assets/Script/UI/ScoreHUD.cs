using TMPro;
using UnityEngine;

// HUD 점수·처치 수 표시
// - 점수: GameManager.Run.Score (한 판 전체 누적, 스테이지가 바뀌어도 이어짐)
// - 처치 수: MobStageDirector가 연결되어 있으면 "이번 스테이지 처치 / 목표" (1_mob)
//            비어 있으면 점수만 표시 (3_boss)
// 값이 바뀔 때만 글자를 다시 씀 (매 프레임 문자열을 만들지 않게)
public class ScoreHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private MobStageDirector director;              // 비우면 처치 수 표시 안 함
    [SerializeField] private string scoreFormat = "Score: {0}";      // {0} = 점수 (한글 폰트 설정 후 "점수 {0}" 등으로)
    [SerializeField] private string killFormat = "   Kills: {0}/{1}"; // {0} = 처치, {1} = 목표

    private int lastScore = -1;
    private int lastKills = -1;

    private void Update()
    {
        if (scoreText == null) return;

        GameManager gm = GameManager.Instance;
        int score = gm != null && gm.Run != null ? gm.Run.Score : 0;
        int kills = director != null ? director.Kills : -1;

        if (score == lastScore && kills == lastKills) return;   // 바뀐 게 없으면 그대로
        lastScore = score;
        lastKills = kills;

        string text = string.Format(scoreFormat, score);
        if (director != null) text += string.Format(killFormat, director.Kills, director.KillsToClear);
        scoreText.text = text;
    }
}