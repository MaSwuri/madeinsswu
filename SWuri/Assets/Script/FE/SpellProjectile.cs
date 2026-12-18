using UnityEngine;

public class SpellProjectile : MonoBehaviour
{
    private Vector3 moveDir;
    private float speed;
    private float damage;
    private float hitRadius = 0.25f;
    private bool targetBoss;
    private Transform ownerRoot;
    private float lifeTimer;
    private bool initialized;

    public void Init(Vector3 direction, float moveSpeed, float hitDamage, bool hitsBoss, float lifeTime, Transform owner, float radius = 0.25f)
    {
        moveDir = direction.normalized;
        speed = moveSpeed;
        damage = hitDamage;
        targetBoss = hitsBoss;
        lifeTimer = lifeTime;
        ownerRoot = owner;
        hitRadius = radius;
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
                    player.TakeDamage(Mathf.RoundToInt(damage));
                    Destroy(gameObject);
                    return;
                }
            }

            if (hit.distance > 0.01f)
            {
                Destroy(gameObject);
                return;
            }
        }

        transform.position += moveDir * moveDist;
    }
}
