using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// SpellData 미리보기 (테스트 씬 전용).
/// 원본 Client 의 SkillTester(버튼 목록) + SkillManager(시전 연출)를 SkillManager·EnemyController 없이 흉내 낸다.
/// 버튼을 누르면 caster(지팡이 끝) → target(과녁)으로 CastType 별 연출과 소리를 재생한다.
/// 데미지는 주지 않고, 적중 순간 과녁을 찌그러뜨리고 Console 에 baseDamage 를 찍는다.
/// </summary>
public class SpellPreviewTester : MonoBehaviour
{
    [Header("스펠 (컴포넌트를 붙이면 자동으로 채워짐. 다시 채우기: 톱니 메뉴 > Fill All SpellData)")]
    [SerializeField] List<SpellData> spells = new List<SpellData>();

    [Header("위치")]
    [Tooltip("지팡이 끝 (투사체·빔·차지가 시작되는 곳)")]
    [SerializeField] Transform caster;
    [Tooltip("과녁 (몬스터 대신)")]
    [SerializeField] Transform target;
    [Tooltip("과녁 위치에서 몸 중앙까지 높이 (m). 투사체·폭발이 맞는 지점")]
    [SerializeField] float aimHeight = 0f;

    [Header("원본 SkillManager 기본값")]
    [SerializeField, Min(0.1f)] float effectScale = 1f;
    [SerializeField, Min(0.1f)] float projectileScale = 1f;
    [SerializeField, Min(0.1f)] float projectileSpeed = 15f;
    [SerializeField, Min(0.1f)] float areaEffectTime = 1.2f;
    [SerializeField, Min(0f)] float areaEffectTail = 0.3f;

    [Header("속성 기본 소리 (자동 채움. 다시 채우기: 톱니 메뉴 > Fill Default Sounds)")]
    [SerializeField] AudioClip[] castNormal, castFire, castWater, castGrass;
    [SerializeField] AudioClip[] hitNormal, hitFire, hitWater, hitGrass;
    [SerializeField, Range(0f, 1f)] float volume = 0.85f;

    static readonly string[] Tabs = { "All", "Normal", "Fire", "Water", "Grass" };

    AudioSource audioSource;
    Vector3 targetScale;
    Coroutine squash;
    Vector2 scroll;
    int tab;

    Vector3 Origin => caster.position;
    Vector3 Aim => target.position + Vector3.up * aimHeight;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;   // 거리와 상관없이 들리게
        if (target != null) targetScale = target.localScale;
    }

    void OnDestroy() => Time.timeScale = 1f;

    // ─────────────────────────────────────────────
    // 버튼 (원본 SkillTester 와 같은 구성)
    // ─────────────────────────────────────────────

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 380, Screen.height - 20), GUI.skin.box);
        GUILayout.Label($"Spell Preview ({spells.Count(s => s != null)}개)   Time Scale {Time.timeScale:0.00}");
        Time.timeScale = GUILayout.HorizontalSlider(Time.timeScale, 0.1f, 1f);
        tab = GUILayout.Toolbar(tab, Tabs);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (SpellData s in spells.Where(s => s != null)
                                      .OrderBy(s => s.elementType).ThenBy(s => s.tier).ThenBy(s => s.name))
        {
            if (tab > 0 && s.elementType.ToString() != Tabs[tab]) continue;
            string warn = MissingPrefab(s) ? "  (!) 프리팹 없음" : "";
            if (GUILayout.Button($"T{s.tier}  {s.spellName}  ({s.name}, {s.castType}){warn}")) Cast(s);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    static bool MissingPrefab(SpellData s) => s.castType switch
    {
        CastType.Projectile => s.projectilePrefab == null,
        CastType.WandCharge => s.chargePrefab == null,
        CastType.Beam => s.beamPrefab == null,
        _ => s.explosionPrefab == null,
    };

    // ─────────────────────────────────────────────
    // 시전 (원본 SkillManager.CastSpell 과 같은 흐름)
    // ─────────────────────────────────────────────

    public void Cast(SpellData s)
    {
        if (s == null) return;
        if (caster == null || target == null)
        {
            Debug.LogWarning("[SpellPreview] Caster 와 Target 을 연결하세요.");
            return;
        }

        bool ok = s.castType switch
        {
            CastType.Projectile => CastProjectile(s),
            CastType.WandCharge => CastCharge(s),
            CastType.Beam => CastBeam(s),
            _ => CastInstant(s),
        };
        if (!ok) return;

        Play(s.castSound, CastDefaults(s.elementType));
        Debug.Log($"[SpellPreview] {s.spellName} ({s.name}) {s.castType} 시전");
    }

    // 투사체: 지팡이 끝 → 과녁으로 날아감 → 닿으면 폭발 → (damageDelay 후) 적중
    bool CastProjectile(SpellData s)
    {
        if (s.projectilePrefab == null) { Debug.LogWarning($"[{s.spellName}] projectilePrefab 이 비어 있습니다."); return false; }

        Vector3 dir = Aim - Origin;
        Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : caster.rotation;
        GameObject p = Instantiate(s.projectilePrefab, Origin, rot);
        EffectUtil.Scale(p, projectileScale);
        StartCoroutine(FlyProjectile(p, s));
        return true;
    }

    IEnumerator FlyProjectile(GameObject p, SpellData s)
    {
        float hitDistance = 0.4f * Mathf.Max(1f, projectileScale);
        for (float t = 0f; t < 5f && p != null; t += Time.deltaTime)
        {
            Vector3 aim = Aim;
            p.transform.position = Vector3.MoveTowards(p.transform.position, aim, projectileSpeed * Time.deltaTime);
            Vector3 d = aim - p.transform.position;
            if (d.sqrMagnitude > 0.0001f) p.transform.rotation = Quaternion.LookRotation(d);
            if (d.sqrMagnitude <= hitDistance * hitDistance) break;
            yield return null;
        }
        if (p == null) yield break;

        Vector3 at = p.transform.position + s.explosionOffset;
        Destroy(p);

        float scale = effectScale * s.explosionScale;
        float length;
        if (s.effectDuration <= 0f && IsLooping(s.explosionPrefab))
        {
            // 계속 반복되는 이펙트: 장판처럼 areaEffectTime 만 보여 주고 정리 (원본과 같음)
            length = areaEffectTime;
            GameObject fx = Instantiate(s.explosionPrefab, at, Quaternion.identity);
            EffectUtil.Scale(fx, scale);
            fx.AddComponent<EffectAutoStop>().Begin(length, areaEffectTail);
        }
        else
        {
            length = EffectUtil.SpawnScaled(s.explosionPrefab, at, Quaternion.identity, scale, s.effectDuration, this);
        }
        StartCoroutine(HitAfter(s, s.ResolveDamageDelay(length)));
    }

    // 장판(즉발): 과녁 발밑에 이펙트 → 연출 시간이 끝나면 적중
    bool CastInstant(SpellData s)
    {
        float length = 0f;
        if (s.explosionPrefab != null)
        {
            GameObject area = Instantiate(s.explosionPrefab, FloorPoint() + s.explosionOffset, Quaternion.identity);
            EffectUtil.Scale(area, effectScale * s.explosionScale);
            length = AreaLength(s, area);
            StartCoroutine(EndArea(area, length));
        }
        StartCoroutine(HitAfter(s, s.ResolveDamageDelay(length)));
        return true;
    }

    // 빔: 지팡이 끝에서 과녁을 계속 겨눔 → 끝나는 순간 과녁 위치 폭발 + 적중
    bool CastBeam(SpellData s)
    {
        if (s.beamPrefab == null) { Debug.LogWarning($"[{s.spellName}] beamPrefab 이 비어 있습니다."); return false; }

        GameObject beam = Instantiate(s.beamPrefab, Origin, Quaternion.identity);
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
        AimBeam(beam, s, baseScale);
        StartCoroutine(RunBeam(beam, s, baseScale, length));
        StartCoroutine(BeamEnd(s, s.ResolveDamageDelay(length)));
        return true;
    }

    IEnumerator RunBeam(GameObject beam, SpellData s, Vector3 baseScale, float length)
    {
        for (float t = 0f; t < length && beam != null; t += Time.deltaTime)
        {
            AimBeam(beam, s, baseScale);
            yield return null;
        }
        if (beam == null) yield break;
        float tail = EffectUtil.StopEmitting(beam);
        Destroy(beam, Mathf.Min(tail, areaEffectTail) + 0.05f);
    }

    void AimBeam(GameObject beam, SpellData s, Vector3 baseScale)
    {
        beam.transform.position = Origin;
        Vector3 dir = Aim - Origin;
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

    IEnumerator BeamEnd(SpellData s, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (s.explosionPrefab != null)
            EffectUtil.SpawnScaled(s.explosionPrefab, Aim + s.explosionOffset, Quaternion.identity, effectScale * s.explosionScale);
        Hit(s);
    }

    // 차지: 지팡이 끝에 이펙트가 붙어 재생 → 끝나면 과녁 위치 폭발 + 적중
    bool CastCharge(SpellData s)
    {
        if (s.chargePrefab == null) { Debug.LogWarning($"[{s.spellName}] chargePrefab 이 비어 있습니다."); return false; }

        GameObject charge = Instantiate(s.chargePrefab, Origin, caster.rotation, caster);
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
        StartCoroutine(FinishCharge(charge, length, s));
        return true;
    }

    IEnumerator FinishCharge(GameObject charge, float length, SpellData s)
    {
        float delay = s.ResolveDamageDelay(length);
        if (delay < length)
        {
            yield return new WaitForSeconds(delay);
            HitAfterCharge(s);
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
            HitAfterCharge(s);
        }
    }

    void HitAfterCharge(SpellData s)
    {
        if (s.explosionPrefab != null)
            EffectUtil.SpawnScaled(s.explosionPrefab, Aim + s.explosionOffset, Quaternion.identity, effectScale * s.explosionScale);
        Hit(s);
    }

    // ─────────────────────────────────────────────
    // 적중 (원본 EnemyController.TakeDamage → SkillManager.SpawnHitEffect 와 같은 연출)
    // ─────────────────────────────────────────────

    IEnumerator HitAfter(SpellData s, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Hit(s);
    }

    void Hit(SpellData s)
    {
        Play(s.hitSound, HitDefaults(s.elementType));
        if (s.impactPrefab != null)
            EffectUtil.SpawnScaled(s.impactPrefab, Aim + s.impactOffset, Quaternion.identity, effectScale * s.impactScale);

        if (squash != null) StopCoroutine(squash);
        squash = StartCoroutine(Squash());
        Debug.Log($"[SpellPreview] {s.spellName} 적중 (baseDamage {s.baseDamage})");
    }

    IEnumerator Squash()
    {
        Vector3 b = targetScale;
        Vector3 sq = new Vector3(b.x * 1.25f, b.y * 0.7f, b.z * 1.25f);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            if (target != null) target.localScale = Vector3.Lerp(sq, b, t / 0.2f);
            yield return null;
        }
        if (target != null) target.localScale = b;
    }

    // ─────────────────────────────────────────────
    // 보조 (원본과 같은 규칙)
    // ─────────────────────────────────────────────

    // 과녁 발밑의 실제 바닥 (과녁 자신의 Collider 는 무시)
    Vector3 FloorPoint()
    {
        Vector3 from = target.position + Vector3.up;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore)
                                        .OrderBy(h => h.distance))
        {
            if (!h.transform.IsChildOf(target)) return h.point + Vector3.up * 0.03f;
        }
        return target.position;
    }

    // 장판·빔 연출 시간: Effect Duration → 루프면 areaEffectTime → 아니면 한 사이클 (최대 areaEffectTime)
    float AreaLength(SpellData s, GameObject instance)
    {
        if (s.effectDuration > 0f) return s.effectDuration;
        if (IsLooping(instance)) return areaEffectTime;
        return Mathf.Min(EffectUtil.GetDuration(instance), areaEffectTime);
    }

    IEnumerator EndArea(GameObject area, float length)
    {
        yield return new WaitForSeconds(length);
        if (area == null) yield break;
        float tail = EffectUtil.StopEmitting(area);
        Destroy(area, Mathf.Min(tail, areaEffectTail) + 0.05f);
    }

    static bool IsLooping(GameObject go)
    {
        if (go == null) return false;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.main.loop) return true;
        return false;
    }

    // 소리: SpellData 에 지정된 소리 → 없으면 속성 기본 소리 중 하나
    void Play(AudioClip clip, AudioClip[] defaults)
    {
        if (clip == null && defaults != null && defaults.Length > 0)
            clip = defaults[UnityEngine.Random.Range(0, defaults.Length)];
        if (clip != null) audioSource.PlayOneShot(clip, volume);
    }

    AudioClip[] CastDefaults(MagicElement e) => e switch
    {
        MagicElement.Fire => castFire,
        MagicElement.Water => castWater,
        MagicElement.Grass => castGrass,
        _ => castNormal,
    };

    AudioClip[] HitDefaults(MagicElement e) => e switch
    {
        MagicElement.Fire => hitFire,
        MagicElement.Water => hitWater,
        MagicElement.Grass => hitGrass,
        _ => hitNormal,
    };

#if UNITY_EDITOR
    // 컴포넌트를 처음 붙일 때 자동으로 채운다
    void Reset()
    {
        FillSpells();
        FillSounds();
    }

    [ContextMenu("Fill All SpellData")]
    void FillSpells()
    {
        spells = FindAll<SpellData>("t:SpellData").ToList();
        EditorUtility.SetDirty(this);
    }

    [ContextMenu("Fill Default Sounds")]
    void FillSounds()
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

    static IEnumerable<T> FindAll<T>(string filter) where T : UnityEngine.Object =>
        AssetDatabase.FindAssets(filter)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null);

    static AudioClip[] Clips(string prefix) =>
        FindAll<AudioClip>($"{prefix} t:AudioClip").Where(c => c.name.StartsWith(prefix)).OrderBy(c => c.name).ToArray();
#endif
}
