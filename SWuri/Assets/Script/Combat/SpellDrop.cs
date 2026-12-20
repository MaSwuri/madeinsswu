using System;
using UnityEngine;

// 드랍된 스펠 선물 상자 (FBX)
// 튀어 오름 → 빙글빙글 떠 있음 → 플레이어(카메라 앞)로 날아옴 → 닿으면 해금 알림
// 플레이어가 배 위에 있어 주우러 갈 수 없으므로 자동으로 날아옴
public class SpellDrop : MonoBehaviour
{
    // [변경] 스프라이트 1장 대신 속성별 상자 모델 (자식 오브젝트 4개 중 하나만 켬)
    [Header("속성별 모델 (프리팹 자식)")]
    [SerializeField] private GameObject normalModel;   // 하양 상자
    [SerializeField] private GameObject fireModel;     // 빨강 상자
    [SerializeField] private GameObject waterModel;    // 파랑 상자
    [SerializeField] private GameObject grassModel;    // 초록 상자

    [Header("움직임")]
    [SerializeField] private float popHeight = 1.2f;       // 튀어 오르는 높이
    [SerializeField] private float hoverTime = 0.8f;       // 떠 있는 시간 (어떤 몬스터가 떨궜는지 보이게)
    [SerializeField] private float spinSpeed = 180f;       // [추가] 초당 회전 각도
    [SerializeField] private float flySpeed = 4f;          // 날아오기 시작 속도
    [SerializeField] private float flyAccel = 20f;         // 점점 빨라짐
    [SerializeField] private float collectDistance = 0.5f; // 이 거리 안이면 획득
    [SerializeField] private float shrinkDistance = 3f;    // [추가] 카메라와 이 거리 안부터 작아짐 (화면 가림 방지)

    private SpellData spell;
    private Action<SpellData, bool> onFinished;
    private Vector3 start;
    private Vector3 baseScale;
    private float time;
    private float speed;
    private bool done;

    public void Init(SpellData s, Action<SpellData, bool> finished)
    {
        spell = s;
        onFinished = finished;
        start = transform.position;
        baseScale = transform.localScale;
        speed = flySpeed;
        transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f); // 상자마다 다른 방향에서 시작
        ShowModel(s.elementType);
    }

    // [추가] 속성에 맞는 상자만 켜기
    private void ShowModel(MagicElement e)
    {
        GameObject pick = e switch
        {
            MagicElement.Fire => fireModel,
            MagicElement.Water => waterModel,
            MagicElement.Grass => grassModel,
            _ => normalModel,
        };
        if (pick == null) pick = normalModel;   // 비어 있으면 기본 상자

        if (normalModel != null) normalModel.SetActive(pick == normalModel);
        if (fireModel != null) fireModel.SetActive(pick == fireModel);
        if (waterModel != null) waterModel.SetActive(pick == waterModel);
        if (grassModel != null) grassModel.SetActive(pick == grassModel);
    }

    private void Update()
    {
        time += Time.deltaTime;

        // [변경] 빌보드 대신 제자리에서 빙글빙글 (Y축)
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        // 1. 튀어 올라 둥실둥실
        if (time < hoverTime)
        {
            float k = Mathf.Clamp01(time / 0.3f);
            float y = popHeight * Mathf.Sin(k * Mathf.PI * 0.5f) + Mathf.Sin(time * 6f) * 0.08f;
            transform.position = start + Vector3.up * y;
            return;
        }

        // 2. 카메라 앞(화면 아래쪽)으로 날아옴 → 화면 안으로 빨려 들어오는 느낌
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 to = cam.transform.position + cam.transform.forward * 0.8f - cam.transform.up * 0.3f;

        speed += flyAccel * Time.deltaTime;
        transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);

        // [추가] 가까워질수록 작아짐 (3D 상자가 화면을 덮지 않게)
        float dist = Vector3.Distance(transform.position, to);
        transform.localScale = baseScale * Mathf.Clamp01(dist / shrinkDistance + 0.15f);

        if (dist <= collectDistance) Finish(true);
    }

    private void Finish(bool collected)
    {
        if (done) return;
        done = true;
        onFinished?.Invoke(spell, collected);
        Destroy(gameObject);
    }

    // 씬 전환 등으로 날아오다 사라지면 '획득 실패'로 알림 (DropSystem의 pending 정리)
    private void OnDestroy()
    {
        if (done) return;
        done = true;
        onFinished?.Invoke(spell, false);
    }
}