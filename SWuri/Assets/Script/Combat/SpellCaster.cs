using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
#endif

// 스펠 시전: 조준 중인 몬스터(AimTargeter.Current)에게 SpellData 연출을 재생하고, 적중하면 데미지
// - 타겟이 없으면 화면 가운데 방향으로 쏘고 빗나감 (이펙트만, 데미지 없음)
// - 입력(키보드·음성)은 여기서 받지 않음: 누가 Cast(spell) / CastByName(이름)을 부르면 시전
// - 연출 규칙은 테스트 씬의 SpellPreviewTester와 같음 (테스트 씬에서 본 모습 그대로 게임에서 나옴)
// Player에 붙임
public class SpellCaster : MonoBehaviour
{
    public static SpellCaster Instance { get; private set; }
    public Transform CastPoint => castPoint;   // 지팡이 기준 위치 (WandCharge가 차징 이펙트를 붙일 때 사용)

    // 스펠 목록은 여기 두지 않고 SpellDatabase 에셋 하나만 사용 (CastByName 참고)
    [Header("해금")]
    [SerializeField] private bool requireUnlock = false;     // 켜면 RunState에서 해금된 스펠만 시전 (해금 방식 정해지면 사용)

    [Header("위치")]
    [SerializeField] private Transform castPoint;            // 지팡이 끝 (차지 이펙트 위치, 조준점 출발을 끄면 투사체·빔 시작점)
    [Tooltip("켜면 투사체·빔이 지팡이 끝이 아니라 화면 가운데 조준점에서 출발")]
    [SerializeField] private bool castFromCrosshair = true;  // [추가]
    [Tooltip("조준점 출발일 때 카메라 앞 몇 m에서 생길지 (너무 가까우면 화면을 가림)")]
    [SerializeField, Min(0.3f)] private float crosshairLaunchDistance = 1.5f;  // [추가]
    [SerializeField] private float missDistance = 30f;       // 타겟이 없을 때 날아갈 최대 거리

    [Header("시전")]
    [SerializeField] private float castCooldown = 0.5f;      // 연속 시전 방지 (초)

    [Header("연출 기본값 (SpellPreviewTester와 같은 값)")]
    [SerializeField, Min(0.1f)] private float effectScale = 1f;
    [SerializeField, Min(0.1f)] private float projectileScale = 1f;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 15f;
    [SerializeField, Min(0.1f)] private float areaEffectTime = 1.2f;
    [SerializeField, Min(0f)] private float areaEffectTail = 0.3f;

    [Header("속성 기본 소리 (톱니 메뉴 > Fill Default Sounds)")]
    [SerializeField] private AudioClip[] castNormal, castFire, castWater, castGrass;
    [SerializeField] private AudioClip[] hitNormal, hitFire, hitWater, hitGrass;
    [SerializeField, Range(0f, 1f)] private float volume = 0.85f;

#if UNITY_EDITOR
    [Header("에디터 테스트: Z / X / C / V 키로 시전")]
    [SerializeField] private SpellData[] testSlots = new SpellData[4];
#endif

    private AudioSource audioSource;
    private float cooldownTimer;

    // 한 번의 시전이 노리는 곳
    // - [변경] 타겟이 있으면 "시전 순간 조준점이 가리키던 몸 위의 지점"을 노리고, 타겟이 움직이면 그 지점을 따라감
    //   (몸 중심 + 시전 순간의 차이 offset. 예: 머리를 조준했으면 계속 머리 쪽으로 날아감)
    // - 타겟이 죽었거나 처음부터 없으면(빗나감) 마지막 위치에 고정
    private class AimInfo
    {
        public ITargetable target;
        public Vector3 last;
        public Vector3 offset;   // [추가] 몸 중심(AimPoint) → 조준점이 가리킨 지점

        public bool CanHit => target != null && !target.IsDead;

        public Vector3 Point
        {
            get
            {
                if (CanHit) last = target.AimPoint + offset;
                return last;
            }
        }
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;   // 거리와 상관없이 들리게
    }

    private void OnEnable() => Instance = this;
    private void OnDisable() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

#if UNITY_EDITOR
        // 음성 연결 전 키보드 테스트 (숫자 1은 배 출발 테스트 키라 피함)
        if (Input.GetKeyDown(KeyCode.Z)) Cast(testSlots[0]);
        if (Input.GetKeyDown(KeyCode.X)) Cast(testSlots[1]);
        if (Input.GetKeyDown(KeyCode.C)) Cast(testSlots[2]);
        if (Input.GetKeyDown(KeyCode.V)) Cast(testSlots[3]);
#endif
    }

    // ─────────────────────────────────────────────
    // 시전 (외부에서 부르는 곳)
    // ─────────────────────────────────────────────

    // 음성 인식 결과(스펠 이름)로 시전할 때 사용
    public bool CastByName(string spellName)
    {
        SpellDatabase db = GameManager.Instance != null ? GameManager.Instance.SpellDatabase : null;
        if (db == null)
        {
            Debug.LogError("[SpellCaster] SpellDatabase가 없습니다. Managers 프리팹의 GameManager에 연결하세요.", this);
            return false;
        }

        foreach (SpellData s in db.All)
            if (s != null && (s.spellName == spellName || s.name == spellName)) return Cast(s);

        Debug.LogWarning($"[SpellCaster] '{spellName}' 스펠이 SpellDatabase에 없습니다.");
        return false;
    }

    public bool Cast(SpellData s)
    {
        if (s == null) return false;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return false; // 일시정지·컷신 중 X
        if (cooldownTimer > 0f) return false;
        if (castPoint == null) { Debug.LogWarning("[SpellCaster] Cast Point(지팡이 끝)를 연결하세요.", this); return false; }

        if (requireUnlock && GameManager.Instance != null && GameManager.Instance.Run != null
            && !GameManager.Instance.Run.IsUnlocked(s))
        {
            Debug.Log($"[SpellCaster] {s.spellName}: 아직 해금되지 않음");
            return false;
        }

        AimInfo aim = MakeAim();   // 시전 순간의 타겟을 고정 (시전 뒤 조준을 옮겨도 이 타겟을 노림)

        bool ok = s.castType switch
        {
            CastType.Projectile => CastProjectile(s, aim),
            CastType.WandCharge => CastCharge(s, aim),
            CastType.Beam => CastBeam(s, aim),
            _ => CastInstant(s, aim),
        };
        if (!ok) return false;

        cooldownTimer = castCooldown;
        Play(s.castSound, CastDefaults(s.elementType));
        GameEvents.RaiseSpellCast(s, 1f);   // 영창 보너스는 음성 연결 후 (지금은 1)
        return true;
    }

    // [추가] 투사체·빔이 출발하는 곳
    // - castFromCrosshair 켜짐: 화면 가운데(조준점)에서 카메라 앞 crosshairLaunchDistance m
    //   → 조준점에서 나가 조준점이 가리키는 곳으로 날아가서, 화면에서는 조준점 위를 따라 날아가는 것처럼 보임
    // - 꺼짐 또는 카메라 없음: 지팡이 끝(castPoint)
    private Vector3 LaunchPoint()
    {
        Camera cam = Camera.main;
        if (!castFromCrosshair || cam == null) return castPoint.position;
        return cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).GetPoint(crosshairLaunchDistance);
    }

    // 노릴 곳 정하기: 조준 중인 몬스터 → 없으면 화면 가운데 방향의 지형·허공
    private AimInfo MakeAim()
    {
        AimInfo aim = new AimInfo();
        if (AimTargeter.Instance != null) aim.target = AimTargeter.Instance.Current;

        // 화면 가운데(조준점)에서 나가는 레이
        Camera cam = Camera.main;
        Ray ray = cam != null ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                              : new Ray(castPoint.position, castPoint.forward);

        if (aim.CanHit)
        {
            // [변경] 몸 중심 대신 조준점이 가리키는 지점을 노림
            // - 조준점 레이 위에서 몸 중심과 같은 깊이의 점 = 화면에서 조준점과 겹쳐 보이는 위치
            // - 조준점이 몸 가장자리 밖(조준 원 여유 범위)이면 히트박스 상자 안의 가장 가까운 점으로 당김
            Vector3 center = aim.target.AimPoint;
            Vector3 p = ray.GetPoint(Mathf.Max(0f, Vector3.Dot(center - ray.origin, ray.direction)));
            if (aim.target is IAimBounds ab) p = ab.AimBounds.ClosestPoint(p);
            aim.offset = p - center;
            aim.last = p;
            return aim;
        }

        // 빗나감: 화면 가운데에서 쏜 레이가 처음 닿는 단단한 곳, 없으면 missDistance 앞
        aim.target = null;
        aim.last = ray.GetPoint(missDistance);

        RaycastHit[] hits = Physics.RaycastAll(ray, missDistance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.transform.IsChildOf(transform.root)) continue;   // 플레이어 자신
            aim.last = h.point;
            break;
        }
        return aim;
    }

    // ─────────────────────────────────────────────
    // CastType별 연출 (SpellPreviewTester와 같은 흐름)
    // ─────────────────────────────────────────────

    // 투사체: 지팡이 끝 → 타겟으로 날아감(살아 있으면 따라감) → 닿으면 폭발 → (damageDelay 후) 적중
    private bool CastProjectile(SpellData s, AimInfo aim)
    {
        if (s.projectilePrefab == null) { Debug.LogWarning($"[{s.spellName}] projectilePrefab이 비어 있습니다."); return false; }

        Vector3 start = LaunchPoint();   // [변경] 조준점(화면 가운데)에서 출발
        Vector3 dir = aim.Point - start;
        Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : castPoint.rotation;
        GameObject p = Instantiate(s.projectilePrefab, start, rot);
        EffectUtil.Scale(p, projectileScale);
        StartCoroutine(FlyProjectile(p, s, aim));
        return true;
    }

    private IEnumerator FlyProjectile(GameObject p, SpellData s, AimInfo aim)
    {
        float hitDistance = 0.4f * Mathf.Max(1f, projectileScale);
        for (float t = 0f; t < 5f && p != null; t += Time.deltaTime)
        {
            Vector3 to = aim.Point;
            p.transform.position = Vector3.MoveTowards(p.transform.position, to, projectileSpeed * Time.deltaTime);
            Vector3 d = to - p.transform.position;
            if (d.sqrMagnitude > 0.0001f) p.transform.rotation = Quaternion.LookRotation(d);
            if (d.sqrMagnitude <= hitDistance * hitDistance) break;
            yield return null;
        }
        if (p == null) yield break;

        Vector3 at = p.transform.position + s.explosionOffset;
        Destroy(p);

        float length = SpawnExplosion(s, at);
        StartCoroutine(HitAfter(s, aim, s.ResolveDamageDelay(length)));
    }

    // 투사체 폭발: 반복 이펙트면 장판처럼 areaEffectTime만, 아니면 한 번 재생
    private float SpawnExplosion(SpellData s, Vector3 at)
    {
        if (s.explosionPrefab == null) return 0f;
        float scale = effectScale * s.explosionScale;

        if (s.effectDuration <= 0f && IsLooping(s.explosionPrefab))
        {
            GameObject fx = Instantiate(s.explosionPrefab, at, Quaternion.identity);
            EffectUtil.Scale(fx, scale);
            fx.AddComponent<EffectAutoStop>().Begin(areaEffectTime, areaEffectTail);
            return areaEffectTime;
        }
        return EffectUtil.SpawnScaled(s.explosionPrefab, at, Quaternion.identity, scale, s.effectDuration, this);
    }

    // 장판(즉발): 타겟 발밑에 이펙트 → 연출 시간이 끝나면 적중
    private bool CastInstant(SpellData s, AimInfo aim)
    {
        float length = 0f;
        if (s.explosionPrefab != null)
        {
            GameObject area = Instantiate(s.explosionPrefab, FloorPoint(aim.Point) + s.explosionOffset, Quaternion.identity);
            EffectUtil.Scale(area, effectScale * s.explosionScale);
            length = AreaLength(s, area);
            StartCoroutine(EndArea(area, length));
        }
        StartCoroutine(HitAfter(s, aim, s.ResolveDamageDelay(length)));
        return true;
    }

    // 빔: 지팡이 끝에서 타겟을 계속 겨눔 → 끝나는 순간 타겟 위치 폭발 + 적중
    private bool CastBeam(SpellData s, AimInfo aim)
    {
        if (s.beamPrefab == null) { Debug.LogWarning($"[{s.spellName}] beamPrefab이 비어 있습니다."); return false; }

        GameObject beam = Instantiate(s.beamPrefab, LaunchPoint(), Quaternion.identity);
        Vector3 baseScale = beam.transform.localScale;
        if (s.beamLength > 0f)
        {
            foreach (ParticleSystem ps in beam.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }

        float length = AreaLength(s, beam);
        AimBeam(beam, s, baseScale, aim);
        StartCoroutine(RunBeam(beam, s, baseScale, length, aim));
        StartCoroutine(BeamEnd(s, aim, s.ResolveDamageDelay(length)));
        return true;
    }

    private IEnumerator RunBeam(GameObject beam, SpellData s, Vector3 baseScale, float length, AimInfo aim)
    {
        for (float t = 0f; t < length && beam != null; t += Time.deltaTime)
        {
            AimBeam(beam, s, baseScale, aim);
            yield return null;
        }
        if (beam == null) yield break;
        float tail = EffectUtil.StopEmitting(beam);
        Destroy(beam, Mathf.Min(tail, areaEffectTail) + 0.05f);
    }

    private void AimBeam(GameObject beam, SpellData s, Vector3 baseScale, AimInfo aim)
    {
        Vector3 start = LaunchPoint();   // [변경] 조준점(화면 가운데)에서 출발
        beam.transform.position = start;
        Vector3 dir = aim.Point - start;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion offset = Quaternion.Euler(s.beamRotationOffset);
        beam.transform.rotation = Quaternion.LookRotation(dir.normalized) * offset;

        if (s.beamLength > 0f)
        {
            // 에셋에서 빔이 뻗는 축 = 회전 보정을 되돌렸을 때의 앞(Z) 방향
            Vector3 axis = Quaternion.Inverse(offset) * Vector3.forward;
            Vector3 a = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            int i = a.x >= a.y && a.x >= a.z ? 0 : (a.y >= a.z ? 1 : 2);
            Vector3 scale = baseScale;
            scale[i] = baseScale[i] * dir.magnitude / s.beamLength;
            beam.transform.localScale = scale;
        }
    }

    private IEnumerator BeamEnd(SpellData s, AimInfo aim, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (s.explosionPrefab != null)
            EffectUtil.SpawnScaled(s.explosionPrefab, aim.Point + s.explosionOffset, Quaternion.identity, effectScale * s.explosionScale);
        Hit(s, aim);
    }

    // 차지: 지팡이 끝에 이펙트가 붙어 재생 → 끝나면 타겟 위치 폭발 + 적중
    private bool CastCharge(SpellData s, AimInfo aim)
    {
        if (s.chargePrefab == null) { Debug.LogWarning($"[{s.spellName}] chargePrefab이 비어 있습니다."); return false; }

        GameObject charge = Instantiate(s.chargePrefab, castPoint.position, castPoint.rotation, castPoint);
        float length;
        if (s.effectDuration > 0f)
        {
            length = s.effectDuration;
        }
        else
        {
            EffectUtil.ForceSingleCycle(charge);
            length = EffectUtil.GetDuration(charge);
        }
        StartCoroutine(FinishCharge(charge, length, s, aim));
        return true;
    }

    private IEnumerator FinishCharge(GameObject charge, float length, SpellData s, AimInfo aim)
    {
        float delay = s.ResolveDamageDelay(length);
        if (delay < length)
        {
            yield return new WaitForSeconds(delay);
            HitAfterCharge(s, aim);
            yield return new WaitForSeconds(length - delay);
        }
        else
        {
            yield return new WaitForSeconds(length);
        }

        float tail = EffectUtil.StopEmitting(charge);
        if (charge != null) Destroy(charge, tail + 0.1f);

        if (delay >= length)
        {
            if (delay > length) yield return new WaitForSeconds(delay - length);
            HitAfterCharge(s, aim);
        }
    }

    private void HitAfterCharge(SpellData s, AimInfo aim)
    {
        if (s.explosionPrefab != null)
            EffectUtil.SpawnScaled(s.explosionPrefab, aim.Point + s.explosionOffset, Quaternion.identity, effectScale * s.explosionScale);
        Hit(s, aim);
    }

    // ─────────────────────────────────────────────
    // 적중
    // ─────────────────────────────────────────────

    private IEnumerator HitAfter(SpellData s, AimInfo aim, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Hit(s, aim);
    }

    private void Hit(SpellData s, AimInfo aim)
    {
        Play(s.hitSound, HitDefaults(s.elementType));
        if (s.impactPrefab != null)
            EffectUtil.SpawnScaled(s.impactPrefab, aim.Point + s.impactOffset, Quaternion.identity, effectScale * s.impactScale);

        // 타겟이 아직 살아 있을 때만 데미지 (빗나감이거나, 다른 스펠에 먼저 죽었으면 연출만)
        if (aim.CanHit) aim.target.TakeDamage(s.baseDamage, s);
    }

    // ─────────────────────────────────────────────
    // 보조 (SpellPreviewTester와 같은 규칙)
    // ─────────────────────────────────────────────

    // point 아래의 실제 바닥 (몬스터 몸·트리거는 무시)
    // [변경] 아래로 찾는 거리 5m → 100m: 보스처럼 몸 중심이 높은(5.5m) 대상도 바닥까지 닿게
    // - 가장 가까운 바닥부터 보므로 거리를 늘려도 발밑 바닥이 먼저 잡힘
    private Vector3 FloorPoint(Vector3 point)
    {
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up, Vector3.down, 100f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<ITargetable>() != null) continue;   // 보스처럼 단단한 몸은 바닥이 아님
            return h.point + Vector3.up * 0.03f;
        }
        return point;
    }

    // 장판·빔 연출 시간: Effect Duration → 루프면 areaEffectTime → 아니면 한 사이클 (최대 areaEffectTime)
    private float AreaLength(SpellData s, GameObject instance)
    {
        if (s.effectDuration > 0f) return s.effectDuration;
        if (IsLooping(instance)) return areaEffectTime;
        return Mathf.Min(EffectUtil.GetDuration(instance), areaEffectTime);
    }

    private IEnumerator EndArea(GameObject area, float length)
    {
        yield return new WaitForSeconds(length);
        if (area == null) yield break;
        float tail = EffectUtil.StopEmitting(area);
        Destroy(area, Mathf.Min(tail, areaEffectTail) + 0.05f);
    }

    private static bool IsLooping(GameObject go)
    {
        if (go == null) return false;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.main.loop) return true;
        return false;
    }

    // 소리: SpellData에 지정된 소리 → 없으면 속성 기본 소리 중 하나 (나중에 SoundManager로 옮김)
    private void Play(AudioClip clip, AudioClip[] defaults)
    {
        if (clip == null && defaults != null && defaults.Length > 0)
            clip = defaults[Random.Range(0, defaults.Length)];
        if (clip != null) audioSource.PlayOneShot(clip, volume * SettingsMenu.SfxVolume);
    }

    private AudioClip[] CastDefaults(MagicElement e) => e switch
    {
        MagicElement.Fire => castFire,
        MagicElement.Water => castWater,
        MagicElement.Grass => castGrass,
        _ => castNormal,
    };

    private AudioClip[] HitDefaults(MagicElement e) => e switch
    {
        MagicElement.Fire => hitFire,
        MagicElement.Water => hitWater,
        MagicElement.Grass => hitGrass,
        _ => hitNormal,
    };

#if UNITY_EDITOR
    // 컴포넌트를 처음 붙일 때 자동으로 채움
    private void Reset()
    {
        FillSounds();
    }

    [ContextMenu("Fill Default Sounds")]
    private void FillSounds()
    {
        castNormal = Clips("SFX_Cast_Normal");
        castFire = Clips("SFX_Cast_Fire");
        castWater = Clips("SFX_Cast_Water");
        castGrass = Clips("SFX_Cast_Grass");
        hitNormal = Clips("SFX_Hit_Explosion_펑");
        hitFire = Clips("SFX_Hit_Explosion_Fire");
        hitWater = Clips("SFX_Hit_Explosion_Water");
        hitGrass = Clips("SFX_Hit_Explosion_Grass");
        EditorUtility.SetDirty(this);
    }

    private static IEnumerable<T> FindAll<T>(string filter) where T : Object =>
        AssetDatabase.FindAssets(filter)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null);

    private static AudioClip[] Clips(string prefix) =>
        FindAll<AudioClip>($"{prefix} t:AudioClip").Where(c => c.name.StartsWith(prefix)).OrderBy(c => c.name).ToArray();
#endif
}