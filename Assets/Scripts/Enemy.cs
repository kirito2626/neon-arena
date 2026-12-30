using UnityEngine;

/// <summary>
/// Враг одного из пяти типов. Визуал собирается из примитивов и кольца-подсветки.
/// </summary>
public class Enemy : MonoBehaviour
{
    public EnemyKind kind;
    public float hp;
    public float maxHp;
    public float radius = 0.55f;
    public float speed = 3f;
    public int score = 10;
    public int contactDamage = 10;
    public bool dead;

    GameManager gm;
    Transform visual;
    Renderer[] parts;
    Renderer ringRenderer;
    MaterialPropertyBlock ringBlock;
    MaterialPropertyBlock bodyBlock;
    Color baseColor;
    Vector3 knock;
    float hitFlash;
    float phase;
    float spawnT;
    float fireTimer;
    float fireInterval = 2.2f;
    float chargeTimer;
    float chargeCooldown;
    Vector3 chargeDir;
    float chargeSpeed = 19f;

    public void Init(GameManager manager, EnemyKind k, int wave)
    {
        gm = manager;
        kind = k;
        phase = Random.value * 6.28f;
        fireTimer = Random.Range(1.2f, 2.6f);

        switch (k)
        {
            case EnemyKind.Tank:
                hp = 12f + Mathf.Floor(wave * 0.6f);
                speed = 2.0f; score = 50; contactDamage = 20; radius = 0.95f;
                chargeCooldown = Random.Range(1.5f, 3f);
                break;
            case EnemyKind.Shooter:
                hp = 2f + Mathf.Floor(wave * 0.35f);
                speed = 2.6f; score = 20; contactDamage = 8; radius = 0.5f;
                fireInterval = Mathf.Max(1.1f, 2.4f - wave * 0.06f);
                break;
            case EnemyKind.Splitter:
                hp = 6f + Mathf.Floor(wave * 0.45f);
                speed = 2.4f; score = 30; contactDamage = 14; radius = 0.75f;
                break;
            case EnemyKind.Mini:
                hp = 1f;
                speed = 4.6f; score = 5; contactDamage = 6; radius = 0.34f;
                break;
            default:
                hp = 3f + Mathf.Floor(wave * 0.4f);
                speed = 3.1f; score = 10; contactDamage = 10; radius = 0.55f;
                break;
        }
        maxHp = hp;
        baseColor = gm.ColorFor(k);
        BuildVisual();
    }

    void BuildVisual()
    {
        Material mat = gm.MaterialFor(kind);
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.localPosition = Vector3.zero;

        switch (kind)
        {
            case EnemyKind.Tank:
                AddPart(PrimitiveType.Cube, "Body", visual, mat, new Vector3(0f, 0.5f, 0f), new Vector3(1.55f, 0.72f, 1.55f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "Top", visual, gm.coreMat, new Vector3(0f, 0.95f, 0f), new Vector3(0.7f, 0.3f, 0.7f), Quaternion.Euler(0f, 45f, 0f));
                AddPart(PrimitiveType.Cube, "BarrelL", visual, mat, new Vector3(-0.55f, 0.5f, 0.62f), new Vector3(0.3f, 0.3f, 0.8f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "BarrelR", visual, mat, new Vector3(0.55f, 0.5f, 0.62f), new Vector3(0.3f, 0.3f, 0.8f), Quaternion.identity);
                break;
            case EnemyKind.Shooter:
                AddPart(PrimitiveType.Sphere, "Body", visual, mat, new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.75f, 0.95f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "CannonL", visual, gm.coreMat, new Vector3(-0.32f, 0.45f, 0.5f), new Vector3(0.16f, 0.16f, 0.55f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "CannonR", visual, gm.coreMat, new Vector3(0.32f, 0.45f, 0.5f), new Vector3(0.16f, 0.16f, 0.55f), Quaternion.identity);
                break;
            case EnemyKind.Splitter:
                AddPart(PrimitiveType.Sphere, "Body", visual, mat, new Vector3(0f, 0.55f, 0f), new Vector3(1.35f, 1.1f, 1.35f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "Core", visual, gm.coreMat, new Vector3(0f, 0.55f, 0f), new Vector3(0.55f, 0.55f, 0.55f), Quaternion.Euler(45f, 0f, 45f));
                break;
            case EnemyKind.Mini:
                AddPart(PrimitiveType.Cube, "Body", visual, mat, new Vector3(0f, 0.36f, 0f), new Vector3(0.5f, 0.42f, 0.62f), Quaternion.identity);
                break;
            default:
                AddPart(PrimitiveType.Sphere, "Body", visual, mat, new Vector3(0f, 0.45f, 0f), new Vector3(1.05f, 0.78f, 1.05f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "Fin", visual, mat, new Vector3(0f, 0.78f, -0.05f), new Vector3(0.16f, 0.42f, 0.62f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "Eye", visual, gm.coreMat, new Vector3(0f, 0.5f, 0.5f), new Vector3(0.3f, 0.14f, 0.18f), Quaternion.identity);
                break;
        }

        Transform ring = GameManager.CreatePrimitiveLocal(PrimitiveType.Quad, "Ring", transform, gm.ringMat);
        ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.localPosition = new Vector3(0f, 0.065f, 0f);
        float rs = radius * 3.1f;
        ring.localScale = new Vector3(rs, rs, 1f);
        ringRenderer = ring.GetComponent<Renderer>();
        ringBlock = new MaterialPropertyBlock();
        ringBlock.SetColor("_Color", new Color(baseColor.r, baseColor.g, baseColor.b, 0.8f));
        ringRenderer.SetPropertyBlock(ringBlock);

        bodyBlock = new MaterialPropertyBlock();
    }

    void AddPart(PrimitiveType type, string name, Transform parent, Material mat, Vector3 pos, Vector3 scale, Quaternion rot)
    {
        Transform t = GameManager.CreatePrimitiveLocal(type, name, parent, mat);
        t.localPosition = pos;
        t.localScale = scale;
        t.localRotation = rot;
        Renderer r = t.GetComponent<Renderer>();
        r.SetPropertyBlock(bodyBlock ?? (bodyBlock = new MaterialPropertyBlock()));
    }

    void Update()
    {
        if (gm == null || dead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (hitFlash > 0f)
        {
            hitFlash = Mathf.Max(0f, hitFlash - dt);
            UpdateFlash();
        }

        if (gm.State != GameState.Playing) return;

        Vector3 pos = transform.position;
        pos.y = 0f;
        Vector3 toP = gm.PlayerPos - pos;
        toP.y = 0f;
        float dist = toP.magnitude;
        Vector3 dirP = dist > 0.001f ? toP / dist : Vector3.forward;

        float sp = speed * gm.SpeedMul;
        Vector3 vel;
        if (kind == EnemyKind.Tank)
        {
            if (chargeTimer > 0f)
            {
                chargeTimer -= dt;
                vel = chargeDir * chargeSpeed;
                if (chargeTimer <= 0f) chargeCooldown = 3.2f;
            }
            else
            {
                chargeCooldown -= dt;
                vel = dirP * sp;
                if (chargeCooldown <= 0f && dist < 8.5f && dist > 2.2f && gm.Player != null && gm.Player.gameObject.activeSelf)
                {
                    chargeTimer = 0.4f;
                    chargeDir = dirP;
                    chargeCooldown = 99f;
                    gm.SpawnSpark(pos, Vector3.zero, radius * 3.2f, 0.4f, new Color(1f, 0.35f, 0.2f, 0.7f), 1.2f);
                    gm.PlaySfx(gm.sndDash, 0.45f, 0.6f);
                }
            }
        }
        else
        {
            vel = dirP * sp;
        }

        if (kind == EnemyKind.Shooter)
        {
            fireTimer -= dt;
            if (fireTimer <= 0f && dist < 13f && gm.Player != null && gm.Player.gameObject.activeSelf)
            {
                fireTimer = fireInterval * Random.Range(0.85f, 1.15f);
                Vector3 muzzle = new Vector3(pos.x + dirP.x * (radius + 0.35f), 0.45f, pos.z + dirP.z * (radius + 0.35f));
                // небольшое предсказание движения игрока
                gm.FireEnemyBullet(muzzle, dirP);
                gm.SpawnSpark(muzzle, Vector3.zero, 0.7f, 0.18f, new Color(1f, 0.55f, 0.2f, 0.7f), 0.6f);
            }
        }

        knock = Vector3.MoveTowards(knock, Vector3.zero, 26f * dt);
        pos += (vel + knock) * dt;
        float lim = GameManager.Half - 0.75f;
        pos.x = Mathf.Clamp(pos.x, -lim, lim);
        pos.z = Mathf.Clamp(pos.z, -lim, lim);
        transform.position = pos;

        if (dist > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dirP, Vector3.up), 1f - Mathf.Exp(-8f * dt));

        // Урон при касании игрока.
        if (dist < radius + PlayerController.Radius && gm.Player != null && gm.Player.gameObject.activeSelf)
        {
            if (gm.Player.TakeDamage(contactDamage, pos))
            {
                knock = -dirP * (kind == EnemyKind.Tank ? 4f : 9f);
                if (kind == EnemyKind.Mini)
                {
                    TakeDamage(999f, -dirP, 0f);
                    return;
                }
            }
        }

        // Анимация: вращение, пульс, появление.
        spawnT += dt;
        phase += dt * 3.2f;
        float grow = Mathf.Clamp01(spawnT / 0.3f);
        grow = 1f - (1f - grow) * (1f - grow);
        float bob = 1f + 0.05f * Mathf.Sin(phase);
        if (visual != null) visual.localScale = Vector3.one * (grow * bob);

        if (ringRenderer != null)
        {
            float a = (0.55f + 0.25f * Mathf.Sin(phase * 1.5f)) * grow;
            ringBlock.SetColor("_Color", new Color(baseColor.r, baseColor.g, baseColor.b, a));
            ringRenderer.SetPropertyBlock(ringBlock);
        }
    }

    void UpdateFlash()
    {
        float k = hitFlash > 0f ? 1f : 0f;
        if (k <= 0f)
        {
            bodyBlock.SetColor("_Color", new Color(baseColor.r * 0.55f, baseColor.g * 0.55f, baseColor.b * 0.55f, 1f));
            bodyBlock.SetFloat("_Emission", 1.6f);
        }
        else
        {
            bodyBlock.SetColor("_Color", Color.Lerp(new Color(baseColor.r * 0.55f, baseColor.g * 0.55f, baseColor.b * 0.55f, 1f), Color.white, 0.75f));
            bodyBlock.SetFloat("_Emission", 5f);
        }
        if (visual == null) return;
        Renderer[] rs = visual.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < rs.Length; i++) rs[i].SetPropertyBlock(bodyBlock);
    }

    public bool TakeDamage(float amount, Vector3 dir, float kb)
    {
        if (dead) return false;
        hp -= amount;
        hitFlash = 0.14f;
        UpdateFlash();
        if (kb > 0f) knock += dir * kb;
        if (hp <= 0f)
        {
            dead = true;
            gm.OnEnemyKilled(this);
            Destroy(gameObject);
            return true;
        }
        gm.PlaySfx(gm.sndHit, 0.5f, Random.Range(0.9f, 1.15f));
        return false;
    }
}
