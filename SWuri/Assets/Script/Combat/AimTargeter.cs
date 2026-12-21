using System;
using UnityEngine;

// 화면 가운데 조준 원 안에 들어온 몬스터를 '현재 타겟(Current)'으로 정함
// - SpellCaster: 시전할 때 Current에게 스펠을 날림
// - CrosshairUI: Current가 있으면 조준점을 잠금 표시
// Player에 붙임
public class AimTargeter : MonoBehaviour
{
    public static AimTargeter Instance { get; private set; }

    [Header("조준")]
    [SerializeField] private Camera cam;                                   // 비우면 Camera.main
    [SerializeField, Range(0.01f, 0.3f)] private float aimRadius = 0.06f;  // 조준 원 반지름 (화면 높이 대비 비율)
    [SerializeField, Range(1f, 2f)] private float keepMultiplier = 1.4f;   // 잡은 타겟은 원보다 넓게 유지 (깜빡임 방지)
    [SerializeField] private float maxDistance = 40f;                      // 이보다 먼 몬스터는 타겟 안 함

    [Header("가림 판정")]
    [SerializeField] private bool requireLineOfSight = true;               // 나무·바위 뒤 몬스터는 타겟 안 함
    [SerializeField] private Transform[] losIgnore;                        // 가림으로 치지 않을 것 (예: 타고 있는 Boat)

    public ITargetable Current { get; private set; }
    public float AimRadius => aimRadius;                                   // CrosshairUI가 원 크기 맞출 때 사용
    public event Action<ITargetable> TargetChanged;                        // 타겟이 바뀔 때 (null = 타겟 없음)

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
        SetTarget(null);
    }

    // 카메라가 Update에서 회전한 뒤에 판정하려고 LateUpdate
    private void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        // 플레이 중이 아니면(일시정지·컷신·게임오버) 타겟 해제
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            SetTarget(null);
            return;
        }

        ITargetable best = null;
        float bestDist = float.MaxValue;
        float bestDepth = float.MaxValue;

        foreach (ITargetable t in Targets.All)
        {
            if (t == null || t.IsDead) continue;

            float limit = ReferenceEquals(t, Current) ? aimRadius * keepMultiplier : aimRadius;
            // [변경] 몸 상자가 있으면(몬스터·보스) 상자로, 없으면 기존처럼 점 하나로 판정
            float screenDist, depth;
            bool inAim = (t is IAimBounds ab)
                ? InAimBox(ab.AimBounds, limit, out screenDist, out depth)
                : InAim(t.AimPoint, limit, out screenDist, out depth);
            if (!inAim) continue;
            if (requireLineOfSight && IsBlocked(t)) continue;

            // 조준점에 가장 가까운 몬스터 우선, 둘 다 조준점이 몸 안이면(거리 0) 카메라에 가까운 쪽
            if (screenDist < bestDist || (screenDist == bestDist && depth < bestDepth))
            {
                bestDist = screenDist;
                bestDepth = depth;
                best = t;
            }
        }
        SetTarget(best);
    }

    // 화면 가운데에서 얼마나 떨어져 있는지 (원 안이면 true)
    private bool InAim(Vector3 worldPos, float limit, out float screenDist, out float depth)
    {
        screenDist = float.MaxValue;
        Vector3 vp = cam.WorldToViewportPoint(worldPos);    // (0,0)=왼쪽 아래, (1,1)=오른쪽 위, z=카메라 앞 거리
        depth = vp.z;
        if (vp.z <= 0f || vp.z > maxDistance) return false; // 카메라 뒤이거나 너무 멂

        // 가로를 화면 비율만큼 늘려서 타원이 아닌 '원'으로 판정
        Vector2 d = new Vector2((vp.x - 0.5f) * cam.aspect, vp.y - 0.5f);
        screenDist = d.magnitude;
        return screenDist <= limit;
    }

    // [추가] 몸 상자를 화면에 투영한 사각형과 조준 원이 겹치는지
    // - screenDist: 화면 가운데에서 사각형까지 거리 (가운데가 사각형 안이면 0)
    // - 상자 일부가 카메라 뒤에 있으면(아주 가까움) 중심점 판정으로 대신함
    private bool InAimBox(Bounds b, float limit, out float screenDist, out float depth)
    {
        screenDist = float.MaxValue;
        Vector3 vc = cam.WorldToViewportPoint(b.center);
        depth = vc.z;
        if (vc.z <= 0f || vc.z > maxDistance) return false;

        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 vp = cam.WorldToViewportPoint(corner);
            if (vp.z <= 0f) return InAim(b.center, limit, out screenDist, out depth);
            float x = (vp.x - 0.5f) * cam.aspect;   // 가로를 화면 비율만큼 늘려서 '원' 판정
            float y = vp.y - 0.5f;
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }

        float dx = Mathf.Max(minX, 0f, -maxX);   // 가운데(0,0)에서 사각형까지 가로 거리
        float dy = Mathf.Max(minY, 0f, -maxY);
        screenDist = Mathf.Sqrt(dx * dx + dy * dy);
        return screenDist <= limit;
    }

    // 카메라 → 몬스터 사이에 단단한 물체(나무·바위·지형)가 있는지
    private bool IsBlocked(ITargetable t)
    {
        Vector3 from = cam.transform.position;
        Vector3 dir = t.AimPoint - from;
        float dist = dir.magnitude;
        if (dist < 0.01f) return false;

        // 트리거(몬스터 몸)는 무시하고 단단한 콜라이더만 검사
        RaycastHit[] hits = Physics.RaycastAll(from, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.transform.IsChildOf(transform.root)) continue;                       // 플레이어 자신
            if (ReferenceEquals(h.collider.GetComponentInParent<ITargetable>(), t)) continue; // 타겟 자신 (보스처럼 단단한 몸)
            if (IsIgnored(h.transform)) continue;                                       // 타고 있는 배 등
            return true;
        }
        return false;
    }

    private bool IsIgnored(Transform t)
    {
        if (losIgnore == null) return false;
        foreach (Transform ig in losIgnore)
            if (ig != null && t.IsChildOf(ig)) return true;
        return false;
    }

    private void SetTarget(ITargetable t)
    {
        if (ReferenceEquals(t, Current)) return;
        Current = t;
        TargetChanged?.Invoke(t);
    }
}