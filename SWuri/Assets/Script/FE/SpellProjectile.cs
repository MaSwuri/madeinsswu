using UnityEngine;

public class SpellProjectile : MonoBehaviour
{
    private Vector3 moveDir;
    private float speed;
    private float damage;
    private float hitRadius = 0.25f;   // 대상(플레이어/보스)을 맞히는 반경
    private float wallRadius = 0.25f;  // 땅·벽에 부딪히는 반경
    private bool targetBoss;
    private Transform ownerRoot;
    private float lifeTimer;
    private bool initialized;

    // 플레이어가 맞았을 때의 연출 (SetHitFeedback을 부르지 않으면 아무것도 안 함)
    private AudioClip hitSfx;
    private float hitSfxVolume;
    private float shakeStrength;
    private float shakeDuration;

    public void SetHitFeedback(AudioClip sfx, float sfxVolume, float cameraShakeStrength, float cameraShakeDuration)
    {
        hitSfx = sfx;
        hitSfxVolume = sfxVolume;
        shakeStrength = cameraShakeStrength;
        shakeDuration = cameraShakeDuration;
    }

    public void Init(Vector3 direction, float moveSpeed, float hitDamage, bool hitsBoss, float lifeTime, Transform owner, float radius = 0.25f, float environmentRadius = -1f)
    {
        moveDir = direction.normalized;
        speed = moveSpeed;
        damage = hitDamage;
        targetBoss = hitsBoss;
        lifeTimer = lifeTime;
        ownerRoot = owner;
        hitRadius = radius;
        wallRadius = environmentRadius > 0f ? environmentRadius : radius; // 안 넘기면 판정 반경과 같음
        initialized = true;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDir);
        }
    }

    void Update()
    {
        if (!initialized) return;

        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        float moveDist = speed * Time.deltaTime;
        RaycastHit[] hits = Physics.SphereCastAll(
            transform.position,
            hitRadius,
            moveDir,
            moveDist,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.transform;
            if (ownerRoot != null && (t == ownerRoot || t.IsChildOf(ownerRoot)))
                continue;
            if (t.GetComponentInParent<SpellProjectile>() != null)
                continue;

            if (targetBoss)
            {
                BossController boss = hit.collider.GetComponentInParent<BossController>();
                if (boss != null)
                {
                    boss.TakeDamage(damage);
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                PlayerHealth player = hit.collider.GetComponentInParent<PlayerHealth>();
                if (player != null)
                {
                    float hpBefore = player.currentHp;
                    player.TakeDamage(Mathf.RoundToInt(damage));
                    // 무적 시간 등으로 데미지가 안 들어갔으면 연출도 생략
                    if (player.currentHp < hpBefore) PlayHitFeedback();
                    Destroy(gameObject);
                    return;
                }
            }

            // 땅·벽 반경이 따로면 여기서는 대상만 검사하고, 지형은 아래에서 검사
            if (wallRadius < hitRadius) continue;

            if (hit.distance > 0.01f)
            {
                Destroy(gameObject);
                return;
            }
        }

        if (wallRadius < hitRadius && HitsEnvironment(moveDist))
        {
            Destroy(gameObject);
            return;
        }

        transform.position += moveDir * moveDist;
    }

    // 작은 반경(wallRadius)으로 땅·벽에 부딪혔는지 검사
    private bool HitsEnvironment(float moveDist)
    {
        RaycastHit[] hits = Physics.SphereCastAll(transform.position, wallRadius, moveDir, moveDist, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.transform;
            if (ownerRoot != null && (t == ownerRoot || t.IsChildOf(ownerRoot))) continue;
            if (t.GetComponentInParent<SpellProjectile>() != null) continue;
            if (hit.distance > 0.01f) return true;
        }
        return false;
    }

    // 투사체는 바로 삭제되므로, 소리와 흔들림은 투사체와 별개로 재생
    private void PlayHitFeedback()
    {
        if (hitSfx != null)
            AudioSource.PlayClipAtPoint(hitSfx, transform.position, hitSfxVolume * SettingsMenu.SfxVolume);
        PlayerCameraShake.Shake(shakeStrength, shakeDuration);
    }
}
