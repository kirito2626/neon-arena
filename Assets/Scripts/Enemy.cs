using UnityEngine;

/// <summary>
/// Враг одного из шести типов. Визуал собирается из примитивов и кольца-подсветки.
/// Спрут (Tentacle) щупальцами цепляется за стену рядом с игроком, подтягивается к ней,
/// замирает на мгновение и делает рывок в сторону игрока.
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

    // --- Спрут (Tentacle) ---
    enum SquidState { Approach, Pulled, Telegraph, Lunge, Recover }
    SquidState sqState = SquidState.Approach;
    float sqTimer;
    float sqLungeTime;
    float sqSparkTimer;
    Vector3 sqLungeDir = Vector3.forward;
    Vector3 sqWallAnchor;
    Vector3 sqWallNormal = Vector3.forward;
    Vector3 sqTargetAnchor;
    Vector3 sqTargetNormal = Vector3.forward;
    bool sqHasTarget;
    const int SqArms = 6;
    const int SqSegsPerArm = 8;
    const float SqPullSpeed = 21f;
    GameObject tentacleRoot;
    Transform[] sqSegs;
    MaterialPropertyBlock sqBlock;
    Color sqColor = new Color(0.2f, 0.95f, 0.72f, 1f);
    Vector3[] sqAnchors;
    float sqLungeDuration = 0.32f;
    const float SqLungeSpeed = 26f;
    public int AttachCount;
    public int LungeCount;
    public bool IsAttached => sqState == SquidState.Pulled || sqState == SquidState.Telegraph;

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
            case EnemyKind.Tentacle:
                hp = 7f + Mathf.Floor(wave * 0.5f);
                speed = 2.6f; score = 60; contactDamage = 16; radius = 0.62f;
                sqState = SquidState.Approach;
                sqTimer = 0f;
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
            case EnemyKind.Tentacle:
                AddPart(PrimitiveType.Sphere, "Body", visual, mat, new Vector3(0f, 0.52f, 0f), new Vector3(1.12f, 0.95f, 1.12f), Quaternion.identity);
                AddPart(PrimitiveType.Sphere, "Core", visual, gm.coreMat, new Vector3(0f, 0.52f, 0f), new Vector3(0.46f, 0.46f, 0.46f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "EyeL", visual, gm.coreMat, new Vector3(-0.24f, 0.6f, 0.5f), new Vector3(0.16f, 0.12f, 0.12f), Quaternion.identity);
                AddPart(PrimitiveType.Cube, "EyeR", visual, gm.coreMat, new Vector3(0.24f, 0.6f, 0.5f), new Vector3(0.16f, 0.12f, 0.12f), Quaternion.identity);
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

        if (kind == EnemyKind.Tentacle) BuildTentacles();
    }

    void BuildTentacles()
    {
        tentacleRoot = new GameObject("Tentacles_" + GetInstanceID());
        tentacleRoot.transform.SetParent(gm.transform, false);
        sqBlock = new MaterialPropertyBlock();
        sqBlock.SetColor("_Color", sqColor * 0.85f);
        sqBlock.SetColor("_EmissionColor", sqColor);
        sqBlock.SetFloat("_Emission", 1.7f);
        sqSegs = new Transform[SqArms * SqSegsPerArm];
        for (int i = 0; i < sqSegs.Length; i++)
        {
            Transform s = GameManager.CreatePrimitiveLocal(PrimitiveType.Cube, "TentacleSeg", tentacleRoot.transform, gm.tentacleMat);
            s.GetComponent<Renderer>().SetPropertyBlock(sqBlock);
            s.localScale = new Vector3(0.14f, 0.14f, 0.3f);
            sqSegs[i] = s;
        }
    }

    void OnDestroy()
    {
        if (tentacleRoot != null) Destroy(tentacleRoot);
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
        if (kind == EnemyKind.Tentacle)
        {
            vel = UpdateSquid(dt, pos, dirP, dist);
        }
        else if (kind == EnemyKind.Tank)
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
        if (gm.Walls.Count > 0)
        {
            bool wallBlocked;
            Vector3 before = pos;
            pos = gm.ResolveCircle(pos, radius, out wallBlocked);
            if (wallBlocked && kind == EnemyKind.Tentacle && sqState == SquidState.Lunge)
            {
                // Врезался в стену — рывок закончен.
                sqLungeTime = 0f;
                sqState = SquidState.Recover;
                sqTimer = 1.0f;
            }
            if (wallBlocked && kind != EnemyKind.Tentacle)
            {
                // Обходим препятствие: скользим вдоль стены в сторону игрока.
                Vector3 push = pos - before;
                push.y = 0f;
                if (push.sqrMagnitude > 0.000001f)
                {
                    Vector3 n = push.normalized;
                    Vector3 t = Vector3.Cross(Vector3.up, n);
                    if (t.sqrMagnitude > 0.0001f)
                    {
                        t.Normalize();
                        Vector3 probeA = before + t * 1.4f;
                        Vector3 probeB = before - t * 1.4f;
                        bool ba, bb;
                        gm.ResolveCircle(probeA, radius, out ba);
                        gm.ResolveCircle(probeB, radius, out bb);
                        float da = (probeA - gm.PlayerPos).sqrMagnitude + (ba ? 50f : 0f);
                        float db = (probeB - gm.PlayerPos).sqrMagnitude + (bb ? 50f : 0f);
                        Vector3 side = da <= db ? t : -t;
                        bool dummy;
                        pos = gm.ResolveCircle(pos + side * (sp * dt * 0.85f), radius, out dummy);
                    }
                }
            }
        }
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

        if (kind == EnemyKind.Tentacle) UpdateTentacles(pos, dt);
    }

    // ---------- Спрут: поведение и щупальца ----------

    void AttachTentacles(Vector3 anchor, Vector3 normal)
    {
        sqWallAnchor = new Vector3(anchor.x, 0f, anchor.z);
        sqWallNormal = new Vector3(normal.x, 0f, normal.z).normalized;
        Vector3 tangent = new Vector3(-sqWallNormal.z, 0f, sqWallNormal.x);
        sqAnchors = new Vector3[SqArms];
        for (int k = 0; k < SqArms; k++)
        {
            float spread = (k - (SqArms - 1) * 0.5f) * 0.62f;
            Vector3 probe = sqWallAnchor + tangent * spread + sqWallNormal * 0.15f;
            Vector3 a, n;
            if (gm.FindWallAnchor(probe, 2.0f, out a, out n))
                sqAnchors[k] = new Vector3(a.x, 0.14f, a.z);
            else
                sqAnchors[k] = new Vector3(sqWallAnchor.x, 0.14f, sqWallAnchor.z);
        }
        sqState = SquidState.Pulled;
        sqTimer = 1.6f;
        sqSparkTimer = 0f;
        AttachCount++;
        gm.PlaySfx(gm.sndDash, 0.5f, 1.5f);
        gm.Shake(0.22f);
        gm.SpawnSpark(sqWallAnchor, Vector3.zero, 1.6f, 0.4f, new Color(sqColor.r, sqColor.g, sqColor.b, 0.8f), 1.0f);
        Debug.Log("[NEON] squid attached to wall anchor=(" + sqWallAnchor.x.ToString("0.0") + "," + sqWallAnchor.z.ToString("0.0") + ")");
    }

    Vector3 UpdateSquid(float dt, Vector3 pos, Vector3 dirP, float dist)
    {
        float sp = speed * gm.SpeedMul;
        Vector3 vel = Vector3.zero;
        bool playerAlive = gm.Player != null && gm.Player.gameObject.activeSelf;
        switch (sqState)
        {
            case SquidState.Approach:
            {
                // Цель — точка у стены рядом с игроком.
                sqTimer -= dt;
                if (!sqHasTarget || sqTimer <= 0f)
                {
                    Vector3 a, n;
                    int count = gm.Walls.Count;
                    if (gm.FindWallAnchor(gm.PlayerPos, 100f, out a, out n))
                    {
                        sqTargetAnchor = new Vector3(a.x + n.x * (radius + 0.45f), 0f, a.z + n.z * (radius + 0.45f));
                        sqTargetNormal = n;
                        sqHasTarget = true;
                    }
                    sqTimer = 0.6f;
                    if (count == 0 && !sqHasTarget) { vel = dirP * sp; break; }
                }
                // Дошли до выбранной стены — цепляемся щупальцами.
                Vector3 na, nn;
                bool atWall = gm.FindWallAnchor(pos, 2.7f, out na, out nn);
                if (!sqHasTarget)
                {
                    atWall = false;
                }
                if (atWall)
                {
                    Vector3 ad = new Vector3(na.x, 0f, na.z) - new Vector3(gm.PlayerPos.x, 0f, gm.PlayerPos.z);
                    ad.y = 0f;
                    if (sqTargetAnchor.sqrMagnitude > 0.001f && (new Vector3(pos.x, 0f, pos.z) - sqTargetAnchor).magnitude < 1.2f || ad.magnitude < 7.5f)
                    {
                        AttachTentacles(na, nn);
                        break;
                    }
                }
                Vector3 to = sqTargetAnchor - pos;
                to.y = 0f;
                // Если игрок далеко от стены — сначала идём к стене рядом с ним.
                if (!sqHasTarget)
                {
                    vel = dirP * sp;
                }
                else
                {
                    vel = to.sqrMagnitude > 0.01f ? to.normalized * sp * 1.15f : dirP * sp;
                }
                break;
            }
            case SquidState.Pulled:
            {
                sqTimer -= dt;
                Vector3 target = sqWallAnchor + sqWallNormal * (radius + 0.15f);
                Vector3 d = target - pos;
                d.y = 0f;
                sqSparkTimer -= dt;
                if (sqSparkTimer <= 0f)
                {
                    sqSparkTimer = 0.05f;
                    gm.SpawnSpark(new Vector3(sqWallAnchor.x, 0f, sqWallAnchor.z), Vector3.zero, 0.55f, 0.2f, new Color(sqColor.r, sqColor.g, sqColor.b, 0.6f), 0.9f);
                }
                if (d.magnitude < 0.4f || sqTimer <= 0f)
                {
                    // Притянулся вплотную — замах перед рывком.
                    sqState = SquidState.Telegraph;
                    sqTimer = 0.6f;
                    sqSparkTimer = 0f;
                    gm.PlaySfx(gm.sndWave, 0.5f, 1.8f);
                }
                else
                {
                    vel = d.normalized * SqPullSpeed;
                }
                break;
            }
            case SquidState.Telegraph:
            {
                sqTimer -= dt;
                sqSparkTimer -= dt;
                if (sqSparkTimer <= 0f)
                {
                    sqSparkTimer = 0.05f;
                    Vector3 T = sqWallAnchor + sqWallNormal * (radius + 0.15f);
                    // Пунктир к игроку показывает, куда будет рывок.
                    gm.SpawnSpark(Vector3.Lerp(T, gm.PlayerPos, 0.55f), Vector3.zero, 0.55f, 0.16f, new Color(1f, 0.3f, 0.3f, 0.55f), 0.5f);
                    gm.SpawnSpark(Vector3.Lerp(T, gm.PlayerPos, 0.8f), Vector3.zero, 0.5f, 0.16f, new Color(1f, 0.3f, 0.3f, 0.4f), 0.5f);
                }
                // Дрожит от напряжения.
                if (tentacleRoot != null)
                {
                    Vector3 jitter = new Vector3(Mathf.Sin(phase * 31f), 0f, Mathf.Cos(phase * 27f)) * 0.05f;
                    tentacleRoot.transform.localPosition = jitter;
                }
                if (sqTimer <= 0f)
                {
                    sqLungeDir = playerAlive ? dirP : Vector3.forward;
                    sqLungeTime = sqLungeDuration;
                    sqState = SquidState.Lunge;
                    sqSparkTimer = 0f;
                    LungeCount++;
                    gm.PlaySfx(gm.sndDash, 0.75f, 0.75f);
                    gm.Shake(0.3f);
                }
                break;
            }
            case SquidState.Lunge:
            {
                sqLungeTime -= dt;
                float k = Mathf.Clamp01(sqLungeTime / sqLungeDuration);
                vel = sqLungeDir * SqLungeSpeed * (0.3f + 0.7f * k);
                sqSparkTimer -= dt;
                if (sqSparkTimer <= 0f)
                {
                    sqSparkTimer = 0.03f;
                    gm.SpawnSpark(new Vector3(pos.x, 0.35f, pos.z), Vector3.zero, 0.9f, 0.3f, new Color(sqColor.r, sqColor.g, sqColor.b, 0.65f), 0.6f);
                }
                if (sqLungeTime <= 0f)
                {
                    sqState = SquidState.Recover;
                    sqTimer = 1.0f;
                }
                break;
            }
            default: // Recover
            {
                sqTimer -= dt;
                if (sqTimer <= 0f)
                {
                    sqState = SquidState.Approach;
                    sqHasTarget = false;
                    sqTimer = 0f;
                }
                break;
            }
        }
        if (sqState != SquidState.Telegraph && tentacleRoot != null)
            tentacleRoot.transform.localPosition = Vector3.zero;
        return vel;
    }

    void UpdateTentacles(Vector3 pos, float dt)
    {
        if (sqSegs == null) return;
        Vector3 body = new Vector3(pos.x, 0.5f, pos.z);
        bool attached = (sqState == SquidState.Pulled || sqState == SquidState.Telegraph) && sqAnchors != null;
        bool streaming = sqState == SquidState.Lunge || sqState == SquidState.Recover;
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; else fwd.Normalize();
        Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
        float wobble = Mathf.Sin(phase * 2.1f);
        for (int k = 0; k < SqArms; k++)
        {
            float ang = k / (float)SqArms * Mathf.PI * 2f + phase * 0.25f;
            Vector3 start = body + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.42f;
            Vector3 end;
            float curve;
            if (attached)
            {
                end = sqAnchors[k];
                curve = 0.35f * Mathf.Sin(phase * 3.4f + k * 1.3f);
            }
            else if (streaming)
            {
                float trailing = sqState == SquidState.Lunge ? 1.7f : 1.15f;
                end = body - fwd * (trailing + 0.25f * Mathf.Sin(phase * 4f + k)) + side * ((k - 2.5f) * 0.22f) + Vector3.up * (-0.3f);
                curve = 0.25f * Mathf.Sin(phase * 5f + k);
            }
            else
            {
                float reach = 1.25f + 0.3f * Mathf.Sin(phase * 2.4f + k * 1.1f);
                Vector3 d = new Vector3(Mathf.Cos(ang + wobble * 0.4f), 0f, Mathf.Sin(ang + wobble * 0.4f));
                end = body + d * reach;
                end.y = 0.18f;
                curve = 0.45f * Mathf.Sin(phase * 3f + k * 1.7f);
            }
            Vector3 mid = Vector3.Lerp(start, end, 0.5f);
            Vector3 perp = Vector3.Cross(Vector3.up, end - start);
            if (perp.sqrMagnitude > 0.0001f) perp.Normalize();
            Vector3 control = mid + perp * curve + Vector3.up * 0.25f;
            Vector3 prev = start;
            for (int j = 0; j < SqSegsPerArm; j++)
            {
                float t = (j + 1) / (float)SqSegsPerArm;
                Vector3 p = (1 - t) * (1 - t) * start + 2f * (1 - t) * t * control + t * t * end;
                Transform seg = sqSegs[k * SqSegsPerArm + j];
                if (seg == null) continue;
                Vector3 d = p - prev;
                float len = d.magnitude;
                seg.position = Vector3.Lerp(prev, p, 0.5f);
                if (len > 0.001f)
                    seg.rotation = Quaternion.LookRotation(d / len, Vector3.up);
                float thick = Mathf.Lerp(0.2f, 0.09f, t);
                seg.localScale = new Vector3(thick, thick, Mathf.Max(0.12f, len * 1.08f));
                prev = p;
            }
        }
        // Прилив цвета во время замаха.
        if (sqBlock != null)
        {
            float hot = sqState == SquidState.Telegraph ? 0.5f + 0.5f * Mathf.Sin(phase * 24f) : (sqState == SquidState.Lunge ? 1f : 0f);
            Color c = Color.Lerp(sqColor, new Color(1f, 0.35f, 0.3f), hot * 0.7f);
            sqBlock.SetColor("_Color", c * 0.85f);
            sqBlock.SetColor("_EmissionColor", c);
            sqBlock.SetFloat("_Emission", 1.7f + hot * 1.5f);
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
