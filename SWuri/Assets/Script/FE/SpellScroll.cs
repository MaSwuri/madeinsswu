using UnityEngine;

// 몬스터가 떨어뜨린 주문 두루마리: 잠깐 둥실 떠오른 뒤 플레이어에게 날아와서 자동으로 먹어짐
public class SpellScroll : MonoBehaviour
{
    SpellEntry spell;
    SpellDropManager manager;
    float popUpTime = 0.8f;
    float flySpeed = 12f;

    Transform target;
    Vector3 startPos;
    float t;
    float speed;
    bool done;

    public void Init(SpellEntry s, SpellDropManager m, float popUp, float fly)
    {
        spell = s;
        manager = m;
        popUpTime = popUp;
        flySpeed = fly;
    }

    void Start()
    {
        startPos = transform.position;

        // 날아갈 곳: 화면 카메라(플레이어 눈) → 없으면 Player
        if (Camera.main != null) target = Camera.main.transform;
        else
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p != null) target = p.transform;
        }
    }

    void Update()
    {
        if (done) return;
        t += Time.deltaTime;
        transform.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World); // 빙글빙글

        if (t < popUpTime)
        {
            // 위로 톡 튀어 오르기
            float k = t / popUpTime;
            transform.position = startPos + Vector3.up * (Mathf.Sin(k * Mathf.PI * 0.5f) * 0.8f);
            return;
        }

        if (target == null)
        {
            if (t > popUpTime + 1f) Finish(); // 갈 곳이 없으면 그냥 먹은 걸로
            return;
        }

        // 점점 빨라지면서 플레이어에게 날아오기
        speed = Mathf.Min(flySpeed, speed + flySpeed * 2f * Time.deltaTime);
        Vector3 goal = target.position - target.up * 0.3f; // 화면 가운데보다 살짝 아래로
        transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, transform.localScale * 0.97f, 0.5f);

        if (Vector3.Distance(transform.position, goal) < 0.6f) Finish();
    }

    void Finish()
    {
        done = true;
        if (manager != null && spell != null) manager.Collect(spell);
        Destroy(gameObject);
    }
}
