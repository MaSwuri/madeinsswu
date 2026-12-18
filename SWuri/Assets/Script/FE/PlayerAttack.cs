using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    [Header("공격 설정")]
    public float attackDamage = 25f;
    public float attackCooldown = 0.35f;
    public float projectileSpeed = 24f;
    public float projectileLifeTime = 3f;

    [Header("발사 위치 및 이펙트 (비워두면 기본 마법탄 생성)")]
    public Transform firePoint;          // HandHolder 등 연결 가능
    public GameObject projectilePrefab;  // URP 마법 탄 프리팹 연결 가능

    private float cooldownTimer;
    private Camera mainCam;

    void Start()
    {
        mainCam = Camera.main;
    }

    void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (mainCam == null)
        {
            mainCam = Camera.main;
            if (mainCam == null) return;
        }

        bool firePressed = false;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            firePressed = true;
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            firePressed = true;

        if (firePressed && cooldownTimer <= 0f)
        {
            Shoot();
            cooldownTimer = attackCooldown;
        }
    }

    void Shoot()
    {
        Ray aimRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 aimPoint = aimRay.GetPoint(50f);

        RaycastHit[] aimHits = Physics.RaycastAll(aimRay, 100f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(aimHits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in aimHits)
        {
            if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
            if (h.transform.GetComponentInParent<SpellProjectile>() != null) continue;
            aimPoint = h.point;
            break;
        }

        Vector3 spawnPos = firePoint != null
            ? firePoint.position
            : mainCam.transform.position + mainCam.transform.forward * 0.8f;

        Vector3 shootDir = aimPoint - spawnPos;
        if (shootDir.sqrMagnitude < 0.001f) shootDir = mainCam.transform.forward;
        shootDir.Normalize();

        GameObject proj;
        if (projectilePrefab != null)
        {
            proj = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(shootDir));
        }
        else
        {
            proj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            proj.transform.position = spawnPos;
            proj.transform.localScale = Vector3.one * 0.35f;
            Destroy(proj.GetComponent<Collider>());

            Renderer r = proj.GetComponent<Renderer>();
            if (r != null)
            {
                if (r.material.HasProperty("_BaseColor"))
                    r.material.SetColor("_BaseColor", new Color(0.2f, 0.85f, 1f));
                else
                    r.material.color = new Color(0.2f, 0.85f, 1f);
            }
        }

        SpellProjectile sp = proj.GetComponent<SpellProjectile>();
        if (sp == null) sp = proj.AddComponent<SpellProjectile>();

        sp.Init(shootDir, projectileSpeed, attackDamage, true, projectileLifeTime, transform, 0.25f);
    }
}
