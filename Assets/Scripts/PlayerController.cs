using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Игрок: движение WASD/стрелки, прицел мышью, огонь ЛКМ, рывок ПРОБЕЛ/SHIFT.
/// </summary>
public class PlayerController : MonoBehaviour
{
    public const float MoveSpeed = 9.6f;
    public const float DashSpeed = 34f;
    public const float DashDuration = 0.15f;
    public const float DashCooldown = 1.15f;
    public const float Radius = 0.5f;

    GameManager gm;
    readonly List<Renderer> bodyRenderers = new List<Renderer>();
    Renderer ringRenderer;
    Renderer glowRenderer;
    MaterialPropertyBlock glowBlock, ringBlock;

    Vector3 velocity;
    Vector3 aimDir = Vector3.forward;
    Vector3 dashDir;
    float dashTimer, dashCooldown, invulnTimer, rapidTimer, fireTimer, trailTimer, flash, idleTime;

    public bool IsDashing => dashTimer > 0f;
    public bool IsInvulnerable => invulnTimer > 0f || dashTimer > 0f;
    public float RapidTimer => rapidTimer;
    public float DashReady => 1f - Mathf.Clamp01(dashCooldown / DashCooldown);
    public float DashCooldownLeft => Mathf.Max(0f, dashCooldown);

    public void Init(GameManager manager)
    {
        gm = manager;
        bodyRenderers.Clear();

        Transform core = GameManager.CreatePrimitiveLocal(PrimitiveType.Sphere, "Core", transform, gm.playerMat);
        core.localPosition = new Vector3(0f, 0.34f, 0f);
        core.localScale = new Vector3(0.95f, 0.44f, 0.95f);
        bodyRenderers.Add(core.GetComponent<Renderer>());

        Transform tip = GameManager.CreatePrimitiveLocal(PrimitiveType.Cube, "Tip", transform, gm.coreMat);
        tip.localPosition = new Vector3(0f, 0.36f, 0.62f);
        tip.localScale = new Vector3(0.2f, 0.13f, 0.74f);
        bodyRenderers.Add(tip.GetComponent<Renderer>());

        Transform wl = GameManager.CreatePrimitiveLocal(PrimitiveType.Cube, "WingL", transform, gm.playerMat);
        wl.localPosition = new Vector3(-0.46f, 0.3f, -0.12f);
        wl.localRotation = Quaternion.Euler(0f, 22f, 0f);
        wl.localScale = new Vector3(0.16f, 0.1f, 0.56f);
        bodyRenderers.Add(wl.GetComponent<Renderer>());

        Transform wr = GameManager.CreatePrimitiveLocal(PrimitiveType.Cube, "WingR", transform, gm.playerMat);
        wr.localPosition = new Vector3(0.46f, 0.3f, -0.12f);
        wr.localRotation = Quaternion.Euler(0f, -22f, 0f);
        wr.localScale = new Vector3(0.16f, 0.1f, 0.56f);
        bodyRenderers.Add(wr.GetComponent<Renderer>());

        Transform ringGo = GameManager.CreatePrimitiveLocal(PrimitiveType.Quad, "Ring", transform, gm.ringMat);
        ringGo.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ringGo.localPosition = new Vector3(0f, 0.055f, 0f);
        ringGo.localScale = new Vector3(2.05f, 2.05f, 1f);
        ringRenderer = ringGo.GetComponent<Renderer>();
        ringBlock = new MaterialPropertyBlock();

        Transform glowGo = GameManager.CreatePrimitiveLocal(PrimitiveType.Quad, "Glow", transform, gm.glowMat);
        glowGo.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glowGo.localPosition = new Vector3(0f, 0.04f, 0f);
        glowGo.localScale = new Vector3(4.8f, 4.8f, 1f);
        glowRenderer = glowGo.GetComponent<Renderer>();
        glowBlock = new MaterialPropertyBlock();
    }

    public void ResetForRound()
    {
        gameObject.SetActive(true);
        transform.position = Vector3.zero;
        transform.rotation = Quaternion.identity;
        velocity = Vector3.zero;
        aimDir = Vector3.forward;
        dashTimer = 0f;
        dashCooldown = 0f;
        invulnTimer = 0f;
        rapidTimer = 0f;
        fireTimer = 0f;
        trailTimer = 0f;
        flash = 0f;
        for (int i = 0; i < bodyRenderers.Count; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].enabled = true;
    }

    public void GrantProtection(float seconds)
    {
        invulnTimer = Mathf.Max(invulnTimer, seconds);
    }

    public void ClearProtection()
    {
        invulnTimer = 0f;
    }

    public void AddRapid(float seconds)
    {
        rapidTimer = Mathf.Max(rapidTimer, seconds);
    }

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    void UpdateAim(Vector3 pos)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, Vector3.zero);
        float enter;
        if (plane.Raycast(ray, out enter))
        {
            Vector3 hit = ray.GetPoint(enter);
            Vector3 d = hit - pos;
            d.y = 0f;
            if (d.sqrMagnitude > 0.04f) aimDir = d.normalized;
        }
    }

    void Update()
    {
        if (gm == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool playing = gm.State == GameState.Playing;
        if (invulnTimer > 0f) invulnTimer -= dt;
        if (rapidTimer > 0f) rapidTimer -= dt;
        if (dashCooldown > 0f) dashCooldown -= dt;
        if (fireTimer > 0f) fireTimer -= dt;
        if (flash > 0f) flash -= dt;

        Vector3 pos = transform.position;
        pos.y = 0f;

        if (playing)
        {
            UpdateAim(pos);

            float h = 0f, v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            Vector3 inputDir = new Vector3(h, 0f, v);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            bool dashPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            if (dashPressed && dashCooldown <= 0f && dashTimer <= 0f)
            {
                dashDir = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : aimDir;
                dashTimer = DashDuration;
                dashCooldown = DashCooldown;
                invulnTimer = Mathf.Max(invulnTimer, DashDuration + 0.12f);
                trailTimer = 0f;
                gm.OnPlayerDash(pos, dashDir);
            }

            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                velocity = dashDir * DashSpeed;
                trailTimer -= dt;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.018f;
                    gm.SpawnSpark(new Vector3(pos.x, 0.42f, pos.z), Vector3.zero, 0.32f, 1.7f, new Color(0.2f, 0.9f, 1f, 0.5f), 0.25f, 0f);
                }
                if (dashTimer <= 0f) velocity = dashDir * MoveSpeed;
            }
            else
            {
                Vector3 target = inputDir * MoveSpeed;
                velocity = Vector3.MoveTowards(velocity, target, 80f * dt);
            }

            pos += velocity * dt;
            float lim = GameManager.Half - 0.7f;
            if (pos.x > lim) { pos.x = lim; velocity.x = 0f; }
            if (pos.x < -lim) { pos.x = -lim; velocity.x = 0f; }
            if (pos.z > lim) { pos.z = lim; velocity.z = 0f; }
            if (pos.z < -lim) { pos.z = -lim; velocity.z = 0f; }
            if (gm.Walls.Count > 0)
            {
                bool blocked;
                Vector3 before = pos;
                pos = gm.ResolveCircle(pos, Radius, out blocked);
                if (blocked)
                {
                    // Движение вдоль стены не гасим, только компоненту, упёршуюся в неё.
                    Vector3 push = pos - before;
                    if (Mathf.Abs(push.x) > Mathf.Abs(push.z)) velocity.x = 0f; else velocity.z = 0f;
                }
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aimDir, Vector3.up), 1f - Mathf.Exp(-25f * dt));

            if (Input.GetMouseButton(0) && fireTimer <= 0f)
            {
                fireTimer = rapidTimer > 0f ? 0.07f : 0.135f;
                Vector3 muzzle = new Vector3(pos.x + aimDir.x * 0.85f, 0.44f, pos.z + aimDir.z * 0.85f);
                gm.OnPlayerShoot(muzzle, aimDir, rapidTimer > 0f);
            }
        }
        else
        {
            velocity = Vector3.MoveTowards(velocity, Vector3.zero, 60f * dt);
            pos += velocity * dt;
            idleTime += dt;
            aimDir = new Vector3(Mathf.Cos(idleTime * 0.7f), 0f, Mathf.Sin(idleTime * 0.7f));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aimDir, Vector3.up), 1f - Mathf.Exp(-6f * dt));
        }

        transform.position = pos;

        // Медленное вращение неонового кольца под кораблём.
        Transform r = ringRenderer != null ? ringRenderer.transform : null;
        if (r != null) r.Rotate(0f, 0f, 75f * dt, Space.Self);

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f);
        bool blink = invulnTimer <= 0f || (Mathf.FloorToInt(Time.unscaledTime * 18f) % 2 == 0);
        for (int i = 0; i < bodyRenderers.Count; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].enabled = blink;

        Color gc = rapidTimer > 0f
            ? Color.Lerp(new Color(1f, 0.84f, 0.3f, 1f), new Color(0.2f, 0.95f, 1f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 22f))
            : new Color(0.14f, 0.9f, 1f, 1f);
        gc.a = (0.42f + 0.12f * pulse) * (blink ? 1f : 0.35f);
        if (flash > 0f) gc = Color.Lerp(gc, Color.white, 0.7f);
        if (glowBlock != null)
        {
            glowBlock.SetColor("_Color", gc);
            if (glowRenderer != null) glowRenderer.SetPropertyBlock(glowBlock);
        }
        Color rc = gc;
        rc.a = blink ? 0.85f : 0.25f;
        if (ringBlock != null)
        {
            ringBlock.SetColor("_Color", rc);
            if (ringRenderer != null) ringRenderer.SetPropertyBlock(ringBlock);
        }
    }

    public bool TakeDamage(int dmg, Vector3 fromPos)
    {
        if (gm == null || gm.State != GameState.Playing) return false;
        if (IsInvulnerable) return false;

        Vector3 dir = transform.position - fromPos;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
        invulnTimer = 1.25f;
        velocity = dir * 13f;
        flash = 0.25f;

        gm.OnPlayerHurt(dmg, transform.position);
        return true;
    }
}
