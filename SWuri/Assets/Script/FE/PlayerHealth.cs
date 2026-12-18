using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    [Header("플레이어 체력")]
    public float maxHp = 100f;
    public float currentHp;
    public float invincibleDuration = 0.6f; // 피격 직후 연속 피해 방지(초)
    public bool showHpBar = true;

    [Header("사망 처리")]
    public bool reloadSceneOnDeath = true;

    private float invincibleTimer;
    private bool isDead;

    void Start()
    {
        currentHp = maxHp;
    }

    void Update()
    {
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

    public void TakeDamage(float damage)
    {
        if (isDead || invincibleTimer > 0f) return;

        currentHp = Mathf.Max(0f, currentHp - damage);
        invincibleTimer = invincibleDuration;
        Debug.Log($"플레이어 피격! 남은 체력: {currentHp} / {maxHp}");

        if (currentHp <= 0f)
        {
            isDead = true;
            Debug.Log("플레이어 사망!");
            if (reloadSceneOnDeath)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }
    }

    void OnGUI()
    {
        if (!showHpBar) return;

        float width = 220f;
        float height = 20f;
        float x = 24f;
        float y = Screen.height - 44f;
        float ratio = maxHp > 0f ? currentHp / maxHp : 0f;

        GUI.Box(new Rect(x - 2, y - 2, width + 4, height + 4), "");
        Color prev = GUI.color;
        GUI.color = new Color(0.2f, 0.78f, 0.35f);
        GUI.DrawTexture(new Rect(x, y, width * ratio, height), Texture2D.whiteTexture);
        GUI.color = prev;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(x, y, width, height), $"HP  {Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}", labelStyle);
    }
}
