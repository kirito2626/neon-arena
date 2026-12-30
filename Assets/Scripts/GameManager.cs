using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Title, Playing, Paused, GameOver }
public enum EnemyKind { Grunt, Tank, Shooter, Splitter, Mini, Tentacle }
public enum PickupType { Health, Rapid, Bomb }

/// <summary>Прямоугольное препятствие на арене (ось-выровненное по X/Z).</summary>
public class WallBlock
{
    public GameObject go;
    public float cx, cz, hx, hz;
    public float grow;
}

public class Bullet
{
    public GameObject go;
    public Transform t;
    public Vector3 dir;
    public float speed;
    public float life;
    public int damage;
    public bool enemy;
    public bool alive;
}

public class Pickup
{
    public PickupType type;
    public GameObject go;
    public Transform t;
    public Transform visual;
    public float life;
    public float phase;
    public Renderer ring;
}

public class Spark
{
    public Transform t;
    public Renderer r;
    public MaterialPropertyBlock block;
    public Vector3 pos;
    public Vector3 vel;
    public float size;
    public float life;
    public float maxLife;
    public float grow;
    public float drag;
    public Color color;
}

public class Shockwave
{
    public Transform t;
    public Renderer r;
    public MaterialPropertyBlock block;
    public float life;
    public float maxLife;
    public float fromSize;
    public float toSize;
    public Color color;
}

public class ScorePopup
{
    public Vector3 pos;
    public string text;
    public Color color;
    public float life;
    public float maxLife;
}

/// <summary>
/// Ядро игры «Неоновая Арена»: состояние, волны, враги, пули, бонусы, эффекты, звук.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    public const string Version = "1.2.0";
    public const float Half = 11.2f;

    public GameState State { get; private set; } = GameState.Title;
    public int Health { get; private set; } = 100;
    public int MaxHealth { get; private set; } = 100;
    public int Score { get; private set; }
    public int Best { get; private set; }
    public int Wave { get; private set; }
    public int Combo { get; private set; }
    public int KillsInWave { get; private set; }
    public int WaveTotal { get; private set; }
    public float DamageFlash { get; private set; }
    public bool NewRecord { get; private set; }
    public float BannerTimer { get; private set; }
    public string BannerText { get; private set; } = "";
    public Color BannerColor { get; private set; }
    public float BannerDuration { get; private set; } = 1f;
    public float Muted { get; private set; }
    public float MuteLevel { get; private set; } = 1f;
    public float GameOverAge { get; private set; }
    public float SpeedMul => 1f + Mathf.Min(0.45f, (Wave - 1) * 0.03f);
    public bool IsPlaying => State == GameState.Playing;
    public float ComboMult => 1f + Mathf.Min(Combo, 20) * 0.1f;
    public Vector3 PlayerPos => Player != null ? Player.transform.position : Vector3.zero;

    public PlayerController Player { get; private set; }
    public Camera Cam { get; private set; }

    // Материалы и текстуры (создаются в Awake).
    [System.NonSerialized] public Material playerMat, coreMat, ringMat, glowMat, gruntMat, tankMat, shooterMat, splitterMat, miniMat, tentacleMat, wallMat, wallEdgeMat, floorMat, bulletMat, pickupRingMat;
    [System.NonSerialized] public AudioClip sndShoot, sndHit, sndExplode, sndHurt, sndDash, sndPickup, sndWave, sndClick, sndGameOver, music;

    public readonly List<Enemy> Enemies = new List<Enemy>();
    public readonly List<WallBlock> Walls = new List<WallBlock>();
    public readonly List<Pickup> Pickups = new List<Pickup>();
    public readonly List<Spark> Sparks = new List<Spark>();
    public readonly List<Shockwave> Shockwaves = new List<Shockwave>();
    public readonly List<ScorePopup> Popups = new List<ScorePopup>();
    readonly List<Bullet> playerBullets = new List<Bullet>();
    readonly List<Bullet> enemyBullets = new List<Bullet>();

    readonly List<EnemyKind> spawnQueue = new List<EnemyKind>();
    float spawnTimer;
    float spawnInterval = 0.8f;
    float comboTimer;
    float waveClearTimer;
    bool waitingNextWave;
    float gameOverTimer;
    int bestAtStart;
    float shake;
    Vector3 camBasePos;
    Quaternion camBaseRot;
    AudioSource musicSource, sfxSource;
    GameObject fxRoot;
    int frameCount;

    // ---------- Инициализация ----------
    void Awake()
    {
        I = this;
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;
        Best = PlayerPrefs.GetInt("neon_best", 0);
        MuteLevel = PlayerPrefs.GetFloat("neon_volume", 1f);
        if (MuteLevel <= 0.01f) MuteLevel = 1f;

        Cam = Camera.main;
        if (Cam == null)
        {
            GameObject cgo = new GameObject("Main Camera");
            cgo.tag = "MainCamera";
            Cam = cgo.AddComponent<Camera>();
            cgo.AddComponent<AudioListener>();
        }
        camBasePos = Cam.transform.position;
        camBaseRot = Cam.transform.rotation;

        CreateAssets();
        CreateArena();

        GameObject fx = new GameObject("FX");
        fxRoot = fx;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = 0.45f * MuteLevel;
        musicSource.clip = music;
        musicSource.Play();

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.volume = MuteLevel;

        GameObject pgo = new GameObject("Player");
        Player = pgo.AddComponent<PlayerController>();
        Player.Init(this);
        Player.SetVisible(true);
        Announce("НЕОНОВАЯ АРЕНА", new Color(0.25f, 0.9f, 1f), 2.5f);
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        PlayerPrefs.Save();
        Time.timeScale = 1f;
    }

    void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }

    // ---------- Создание графических ресурсов ----------
    static Texture2D MakeTex(int w, int h, Color32[] px, bool clamp = false, bool mips = true)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, mips);
        t.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        t.SetPixels32(px);
        t.Apply(mips);
        return t;
    }

    static Texture2D GlowTexture()
    {
        const int S = 96;
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f;
                float dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * a;
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        return MakeTex(S, S, px, true, true);
    }

    static Texture2D RingTexture()
    {
        const int S = 128;
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f;
                float dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.055f, 2f));
                float inner = Mathf.Clamp01((0.78f - d) / 0.78f);
                float a = Mathf.Clamp01(band + inner * inner * 0.18f);
                a *= Mathf.Clamp01((1f - d) / 0.04f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        return MakeTex(S, S, px, true, true);
    }

    static Texture2D GridTexture()
    {
        const int S = 256;
        Color32[] px = new Color32[S * S];
        Color baseC = new Color(0.030f, 0.040f, 0.085f);
        Color lineC = new Color(0.15f, 0.62f, 0.85f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                float du = Mathf.Min(u, 1f - u), dv = Mathf.Min(v, 1f - v);
                float d = Mathf.Min(du, dv);
                float line = Mathf.Clamp01(1f - d / 0.012f);
                line = line * line;
                float halo = Mathf.Clamp01(1f - d / 0.09f);
                halo = halo * halo * halo * 0.35f;
                float gl = Mathf.Clamp01(line + halo);
                // лёгкая точечная подсветка внутри клеток
                float cu = Mathf.Abs(u - 0.5f), cv = Mathf.Abs(v - 0.5f);
                float dot = Mathf.Clamp01(1f - Mathf.Sqrt(cu * cu + cv * cv) / 0.045f);
                dot = dot * dot * 0.35f;
                Color c = baseC + lineC * gl * 0.75f + new Color(0.12f, 0.4f, 0.9f) * dot * 0.35f;
                px[y * S + x] = c;
            }
        return MakeTex(S, S, px, false, true);
    }

    Material Solid(string name, Color baseCol, Color emission, float power)
    {
        Shader sh = Shader.Find("Neon/Solid");
        Material m = new Material(sh);
        m.name = name;
        m.SetColor("_Color", baseCol);
        m.SetColor("_EmissionColor", emission);
        m.SetFloat("_Emission", power);
        return m;
    }

    Material Additive(string name, Texture tex, Color col)
    {
        Shader sh = Shader.Find("Neon/Additive");
        Material m = new Material(sh);
        m.name = name;
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Color", col);
        return m;
    }

    void CreateAssets()
    {
        Texture2D glowTex = GlowTexture();
        Texture2D ringTex = RingTexture();
        Texture2D gridTex = GridTexture();

        playerMat = Solid("PlayerMat", new Color(0.06f, 0.48f, 0.62f), new Color(0.10f, 0.85f, 1f), 1.7f);
        coreMat = Solid("CoreMat", new Color(0.9f, 0.98f, 1f), new Color(0.6f, 0.95f, 1f), 2.2f);
        gruntMat = Solid("GruntMat", new Color(0.55f, 0.07f, 0.22f), new Color(1f, 0.18f, 0.55f), 1.6f);
        tankMat = Solid("TankMat", new Color(0.5f, 0.05f, 0.06f), new Color(1f, 0.16f, 0.2f), 1.5f);
        shooterMat = Solid("ShooterMat", new Color(0.62f, 0.3f, 0.05f), new Color(1f, 0.55f, 0.14f), 1.6f);
        splitterMat = Solid("SplitterMat", new Color(0.3f, 0.12f, 0.55f), new Color(0.62f, 0.36f, 1f), 1.6f);
        miniMat = Solid("MiniMat", new Color(0.42f, 0.3f, 0.55f), new Color(0.82f, 0.62f, 1f), 1.5f);
        tentacleMat = Solid("TentacleMat", new Color(0.04f, 0.36f, 0.3f), new Color(0.16f, 0.95f, 0.72f), 1.7f);
        wallMat = Solid("WallMat", new Color(0.035f, 0.06f, 0.12f), new Color(0.12f, 0.45f, 0.9f), 0.9f);
        wallEdgeMat = Solid("WallEdgeMat", new Color(0.08f, 0.42f, 0.55f), new Color(0.25f, 0.85f, 1f), 1.6f);

        ringMat = Additive("RingMat", ringTex, new Color(1f, 1f, 1f, 0.8f));
        glowMat = Additive("GlowMat", glowTex, Color.white);
        pickupRingMat = Additive("PickupRingMat", ringTex, Color.white);
        bulletMat = Additive("BulletMat", glowTex, Color.white);

        Shader unlit = Shader.Find("Neon/Unlit");
        floorMat = new Material(unlit);
        floorMat.name = "FloorMat";
        floorMat.SetTexture("_MainTex", gridTex);
        floorMat.SetColor("_Color", Color.white);
        floorMat.SetVector("_Tiling", new Vector4(8f, 8f, 0f, 0f));

        sndShoot = NeonAudio.Shoot();
        sndHit = NeonAudio.Hit();
        sndExplode = NeonAudio.Explode();
        sndHurt = NeonAudio.Hurt();
        sndDash = NeonAudio.Dash();
        sndPickup = NeonAudio.Pickup();
        sndWave = NeonAudio.Wave();
        sndClick = NeonAudio.Click();
        sndGameOver = NeonAudio.GameOver();
        music = NeonAudio.CreateMusic();
    }

    static void StripCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (r != null) r.receiveShadows = false;
    }

    public static Transform CreatePrimitiveLocal(PrimitiveType type, string name, Transform parent, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        StripCollider(go);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // ---------- Стены и коллизии (2D, в плоскости X/Z) ----------

    public static float RectDist(float px, float pz, float cx, float cz, float hx, float hz)
    {
        float dx = Mathf.Max(Mathf.Abs(px - cx) - hx, 0f);
        float dz = Mathf.Max(Mathf.Abs(pz - cz) - hz, 0f);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static bool Slab(float center, float half, float origin, float dir, ref float tmin, ref float tmax)
    {
        if (Mathf.Abs(dir) < 1e-6f) return Mathf.Abs(origin - center) <= half;
        float inv = 1f / dir;
        float t1 = (center - half - origin) * inv;
        float t2 = (center + half - origin) * inv;
        if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
        if (t1 > tmin) tmin = t1;
        if (t2 < tmax) tmax = t2;
        return tmin <= tmax;
    }

    /// <summary>Пересекает ли отрезок a-b (в плоскости X/Z) хотя бы одну стену.</summary>
    public bool SegmentBlocked(Vector3 a, Vector3 b, float pad = 0f)
    {
        for (int i = 0; i < Walls.Count; i++)
        {
            WallBlock w = Walls[i];
            float tmin = 0f, tmax = 1f;
            if (!Slab(w.cx, w.hx + pad, a.x, b.x - a.x, ref tmin, ref tmax)) continue;
            if (!Slab(w.cz, w.hz + pad, a.z, b.z - a.z, ref tmin, ref tmax)) continue;
            return true;
        }
        return false;
    }

    public bool IsWallAt(Vector3 p, float pad = 0f)
    {
        for (int i = 0; i < Walls.Count; i++)
        {
            WallBlock w = Walls[i];
            if (p.x > w.cx - w.hx - pad && p.x < w.cx + w.hx + pad && p.z > w.cz - w.hz - pad && p.z < w.cz + w.hz + pad) return true;
        }
        return false;
    }

    public Vector3 ResolveCircle(Vector3 pos, float radius, out bool blocked)
    {
        blocked = false;
        pos.y = 0f;
        for (int iter = 0; iter < 3; iter++)
        {
            bool any = false;
            for (int i = 0; i < Walls.Count; i++)
            {
                WallBlock w = Walls[i];
                float nx = Mathf.Clamp(pos.x, w.cx - w.hx, w.cx + w.hx);
                float nz = Mathf.Clamp(pos.z, w.cz - w.hz, w.cz + w.hz);
                float dx = pos.x - nx, dz = pos.z - nz;
                float d2 = dx * dx + dz * dz;
                if (d2 >= radius * radius) continue;
                if (d2 > 1e-8f)
                {
                    float d = Mathf.Sqrt(d2);
                    pos.x = nx + dx / d * radius;
                    pos.z = nz + dz / d * radius;
                }
                else
                {
                    float l = pos.x - (w.cx - w.hx), r = (w.cx + w.hx) - pos.x;
                    float b = pos.z - (w.cz - w.hz), t = (w.cz + w.hz) - pos.z;
                    float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
                    if (m == l) pos.x = w.cx - w.hx - radius;
                    else if (m == r) pos.x = w.cx + w.hx + radius;
                    else if (m == b) pos.z = w.cz - w.hz - radius;
                    else pos.z = w.cz + w.hz + radius;
                }
                any = true;
            }
            if (!any) break;
            blocked = true;
        }
        return pos;
    }

    /// <summary>Выталкивает точку из стен, чтобы туда можно было поставить объект радиуса radius.</summary>
    public Vector3 FindFreePoint(Vector3 p, float radius)
    {
        Vector3 cur = new Vector3(Mathf.Clamp(p.x, -Half + 1f, Half - 1f), 0f, Mathf.Clamp(p.z, -Half + 1f, Half - 1f));
        for (int iter = 0; iter < 4; iter++)
        {
            bool moved = false;
            for (int i = 0; i < Walls.Count; i++)
            {
                WallBlock w = Walls[i];
                if (cur.x > w.cx - w.hx - radius && cur.x < w.cx + w.hx + radius && cur.z > w.cz - w.hz - radius && cur.z < w.cz + w.hz + radius)
                {
                    float l = cur.x - (w.cx - w.hx - radius);
                    float r = (w.cx + w.hx + radius) - cur.x;
                    float b = cur.z - (w.cz - w.hz - radius);
                    float t = (w.cz + w.hz + radius) - cur.z;
                    float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
                    if (m == l) cur.x = w.cx - w.hx - radius;
                    else if (m == r) cur.x = w.cx + w.hx + radius;
                    else if (m == b) cur.z = w.cz - w.hz - radius;
                    else cur.z = w.cz + w.hz + radius;
                    moved = true;
                }
            }
            cur.x = Mathf.Clamp(cur.x, -Half + 0.9f, Half - 0.9f);
            cur.z = Mathf.Clamp(cur.z, -Half + 0.9f, Half - 0.9f);
            if (!moved) break;
        }
        cur.y = 0f;
        return cur;
    }

    /// <summary>
    /// Ищет ближайшую точку на поверхности стены (внутренней или внешней рамки арены)
    /// и нормаль от стены наружу. Нужно спруту для крепления щупалец.
    /// </summary>
    public bool FindWallAnchor(Vector3 from, float maxDist, out Vector3 anchor, out Vector3 normal)
    {
        anchor = from; normal = Vector3.forward;
        bool found = false;
        float best = maxDist;
        for (int i = 0; i < Walls.Count; i++)
        {
            WallBlock w = Walls[i];
            float nx = Mathf.Clamp(from.x, w.cx - w.hx, w.cx + w.hx);
            float nz = Mathf.Clamp(from.z, w.cz - w.hz, w.cz + w.hz);
            Vector3 pt = new Vector3(nx, 0f, nz);
            Vector3 d = pt - from; d.y = 0f;
            float dist = d.magnitude;
            Vector3 n;
            if (dist < 0.05f)
            {
                // Точка внутри стены — берём ближайшую грань.
                float l = from.x - (w.cx - w.hx), r = (w.cx + w.hx) - from.x;
                float b = from.z - (w.cz - w.hz), t = (w.cz + w.hz) - from.z;
                float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
                if (m == l) { pt = new Vector3(w.cx - w.hx, 0f, from.z); n = Vector3.left; dist = l; }
                else if (m == r) { pt = new Vector3(w.cx + w.hx, 0f, from.z); n = Vector3.right; dist = r; }
                else if (m == b) { pt = new Vector3(from.x, 0f, w.cz - w.hz); n = Vector3.back; dist = b; }
                else { pt = new Vector3(from.x, 0f, w.cz + w.hz); n = Vector3.forward; dist = t; }
            }
            else
            {
                n = -d / dist;
            }
            if (dist < best) { best = dist; anchor = pt; normal = n; found = true; }
        }
        // Внешняя рамка арены (чуть внутри, чтобы щупальце «лежало» на стене).
        float B = Half - 0.15f;
        float czc = Mathf.Clamp(from.z, -B, B);
        float cxc = Mathf.Clamp(from.x, -B, B);
        Vector3[] pts = {
            new Vector3(B, 0f, czc), new Vector3(-B, 0f, czc),
            new Vector3(cxc, 0f, B), new Vector3(cxc, 0f, -B)
        };
        Vector3[] ns = { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
        for (int i = 0; i < 4; i++)
        {
            float dist = Vector3.Distance(from, pts[i]);
            if (dist < best) { best = dist; anchor = pts[i]; normal = ns[i]; found = true; }
        }
        return found;
    }

    void ClearWalls()
    {
        for (int i = 0; i < Walls.Count; i++)
            if (Walls[i].go != null) Destroy(Walls[i].go);
        Walls.Clear();
    }

    void GenerateWalls(int w)
    {
        ClearWalls();
        // Количество растёт с волной, но с элементом случайности.
        int baseCount = Mathf.Clamp(2 + w / 2, 2, 6);
        int count = Mathf.Clamp(baseCount + Random.Range(-1, 2), 2, 7);
        const float wallH = 0.62f;
        float bodyGrow = Random.Range(0f, 1f);
        float playerX = Player != null ? PlayerPos.x : 0f;
        float playerZ = Player != null ? PlayerPos.z : 0f;

        for (int i = 0; i < count; i++)
        {
            for (int tries = 0; tries < 50; tries++)
            {
                bool horizontal = Random.value < 0.5f;
                float len = Random.Range(1.9f, 3.9f) + Mathf.Min(0.9f, w * 0.06f);
                float thick = Random.Range(0.55f, 0.85f);
                float hx = horizontal ? len * 0.5f : thick * 0.5f;
                float hz = horizontal ? thick * 0.5f : len * 0.5f;
                const float margin = 1.9f;
                float rangeX = Half - margin - hx;
                float rangeZ = Half - margin - hz;
                if (rangeX < 0.5f || rangeZ < 0.5f) continue;
                float cx = Random.Range(-rangeX, rangeX);
                float cz = Random.Range(-rangeZ, rangeZ);

                // Не застраиваем центр (точку спавна игрока) и место, где игрок стоит сейчас.
                if (RectDist(0f, 0f, cx, cz, hx, hz) < 3.6f) continue;
                if (RectDist(playerX, playerZ, cx, cz, hx, hz) < 2.4f) continue;
                bool ok = true;
                for (int j = 0; j < Walls.Count; j++)
                {
                    WallBlock o = Walls[j];
                    float ddx = Mathf.Max(0f, Mathf.Abs(cx - o.cx) - (hx + o.hx));
                    float ddz = Mathf.Max(0f, Mathf.Abs(cz - o.cz) - (hz + o.hz));
                    float sep = Mathf.Sqrt(ddx * ddx + ddz * ddz);
                    if (sep < 1.5f) { ok = false; break; }
                }
                if (!ok) continue;

                GameObject go = new GameObject("WallBlock_" + i);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(cx, 0f, cz);
                WallBlock wb = new WallBlock { go = go, cx = cx, cz = cz, hx = hx, hz = hz, grow = 0f };
                Transform body = CreatePrimitiveLocal(PrimitiveType.Cube, "Body", go.transform, wallMat);
                body.localPosition = new Vector3(0f, wallH * 0.5f, 0f);
                body.localScale = new Vector3(hx * 2f, wallH, hz * 2f);
                // Неоновая окантовка сверху.
                float ew = 0.075f, ey = wallH + 0.025f, wz = hz * 2f, wx = hx * 2f;
                Transform e1 = CreatePrimitiveLocal(PrimitiveType.Cube, "Edge", go.transform, wallEdgeMat);
                e1.localPosition = new Vector3(0f, ey, hz - 0.01f); e1.localScale = new Vector3(wx + ew, 0.06f, ew);
                Transform e2 = CreatePrimitiveLocal(PrimitiveType.Cube, "Edge", go.transform, wallEdgeMat);
                e2.localPosition = new Vector3(0f, ey, -hz + 0.01f); e2.localScale = new Vector3(wx + ew, 0.06f, ew);
                Transform e3 = CreatePrimitiveLocal(PrimitiveType.Cube, "Edge", go.transform, wallEdgeMat);
                e3.localPosition = new Vector3(hx - 0.01f, ey, 0f); e3.localScale = new Vector3(ew, 0.06f, wz + ew);
                Transform e4 = CreatePrimitiveLocal(PrimitiveType.Cube, "Edge", go.transform, wallEdgeMat);
                e4.localPosition = new Vector3(-hx + 0.01f, ey, 0f); e4.localScale = new Vector3(ew, 0.06f, wz + ew);
                go.transform.localScale = new Vector3(1f, 0.15f, 1f);
                Walls.Add(wb);

                Shockwave(new Vector3(cx, 0f, cz), new Color(0.3f, 0.85f, 1f, 0.8f), Mathf.Max(hx, hz) * 1.4f, Mathf.Max(hx, hz) * 5f, 0.45f);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 corner = new Vector3(cx + (k % 2 == 0 ? -hx : hx), 0f, cz + (k < 2 ? -hz : hz));
                    SpawnSpark(corner, Vector3.zero, 0.7f, 0.3f, new Color(0.35f, 0.9f, 1f, 0.8f), 1.2f);
                }
                bodyGrow = Random.Range(0.2f, 0.5f);
                break;
            }
        }
        if (Walls.Count > 0)
        {
            PlaySfx(sndWave, 0.35f, 1.45f);
            Debug.Log($"[NEON] walls generated for wave {w}: count={Walls.Count} requested={count}");
        }
    }

    void UpdateWalls(float dt)
    {
        for (int i = 0; i < Walls.Count; i++)
        {
            WallBlock w = Walls[i];
            if (w.grow >= 1f || w.go == null) continue;
            w.grow = Mathf.Min(1f, w.grow + dt * 3.2f);
            float g = 1f - (1f - w.grow) * (1f - w.grow);
            w.go.transform.localScale = new Vector3(1f, Mathf.Lerp(0.15f, 1f, g), 1f);
        }
    }

    void CreateArena()
    {
        // Пол
        Transform floor = CreatePrimitiveLocal(PrimitiveType.Quad, "Floor", transform, floorMat);
        floor.rotation = Quaternion.Euler(90f, 0f, 0f);
        floor.position = Vector3.zero;
        floor.localScale = new Vector3(Half * 2f, Half * 2f, 1f);

        // Стены-рамка
        float wallH = 0.55f, wallT = 0.45f;
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2;
            float sign = i % 2 == 0 ? -1f : 1f;
            Transform wall = CreatePrimitiveLocal(PrimitiveType.Cube, "Wall", transform, wallMat);
            if (alongX)
            {
                wall.position = new Vector3(0f, wallH * 0.5f, sign * (Half + wallT * 0.5f));
                wall.localScale = new Vector3(Half * 2f + wallT * 2f, wallH, wallT);
            }
            else
            {
                wall.position = new Vector3(sign * (Half + wallT * 0.5f), wallH * 0.5f, 0f);
                wall.localScale = new Vector3(wallT, wallH, Half * 2f + wallT * 2f);
            }
        }

        // Светящиеся линии по периметру
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2;
            float sign = i % 2 == 0 ? -1f : 1f;
            Transform strip = CreatePrimitiveLocal(PrimitiveType.Quad, "Strip", transform, ringMat);
            strip.rotation = Quaternion.Euler(90f, 0f, 0f);
            strip.position = new Vector3(alongX ? 0f : sign * (Half - 0.08f), 0.06f, alongX ? sign * (Half - 0.08f) : 0f);
            strip.localScale = alongX ? new Vector3(Half * 2f, 0.5f, 1f) : new Vector3(0.5f, Half * 2f, 1f);
            Renderer r = strip.GetComponent<Renderer>();
            MaterialPropertyBlock b = new MaterialPropertyBlock();
            b.SetColor("_Color", new Color(0.12f, 0.8f, 1f, 0.75f));
            r.SetPropertyBlock(b);
        }

        // Угловые маячки
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Transform beacon = CreatePrimitiveLocal(PrimitiveType.Cube, "Beacon", transform, tankMat);
                beacon.position = new Vector3(sx * (Half - 0.1f), 0.8f, sz * (Half - 0.1f));
                beacon.localScale = new Vector3(0.35f, 1.6f, 0.35f);
            }

        // Камера: настраиваем обзор арены.
        Cam.orthographic = false;
        Cam.fieldOfView = 46f;
        Cam.nearClipPlane = 0.3f;
        Cam.farClipPlane = 200f;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = new Color(0.015f, 0.02f, 0.05f);
        Cam.transform.position = new Vector3(0f, 26f, -18f);
        Cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 0.2f) - Cam.transform.position, Vector3.up);
        camBasePos = Cam.transform.position;
        camBaseRot = Cam.transform.rotation;
    }

    // ---------- Игровой цикл ----------
    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        if (BannerTimer > 0f) BannerTimer -= udt;
        if (GameOverAge >= 0f) GameOverAge += udt;
        if (DamageFlash > 0f) DamageFlash = Mathf.Max(0f, DamageFlash - udt * 2.2f);
        HandleGlobalInput();
        UpdateEffects(Time.deltaTime);
        UpdatePopups(Time.deltaTime);

        if (State != GameState.Playing)
        {
            if (State == GameState.Paused) ApplyCamera();
            return;
        }

        float dt = Time.deltaTime;
        if (comboTimer > 0f)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f) Combo = 0;
        }

        if (waitingNextWave)
        {
            waveClearTimer -= dt;
            if (waveClearTimer <= 0f) { waitingNextWave = false; StartWave(Wave + 1); }
        }
        else if (spawnQueue.Count > 0)
        {
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                spawnTimer = spawnInterval;
                EnemyKind k = spawnQueue[0];
                spawnQueue.RemoveAt(0);
                SpawnEnemy(k, RandomSpawnPos());
            }
        }
        else if (Enemies.Count == 0 && KillsInWave >= WaveTotal)
        {
            WaveCleared();
        }

        UpdateBullets(dt);
        UpdatePickups(dt);
        UpdateWalls(dt);
        ApplyCamera();

        // Журнал отладки для автоматических тестов.
        frameCount++;
        if (frameCount % 120 == 0)
            Debug.Log($"[NEON] state={State} score={Score} wave={Wave} hp={Health} enemies={Enemies.Count} bullets={playerBullets.Count} picks={Pickups.Count} queue={spawnQueue.Count} walls={Walls.Count}");
    }

    void HandleGlobalInput()
    {
        if (Input.GetKeyDown(KeyCode.M)) ToggleMute();

        if (State == GameState.Playing)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Pause();
        }
        else if (State == GameState.Paused)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Resume();
        }
        else if (State == GameState.Title)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) StartGame();
        }
        else if (State == GameState.GameOver)
        {
            if (gameOverTimer <= 0f && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))) StartGame();
            if (Input.GetKeyDown(KeyCode.Escape)) ToTitle();
        }
        if (gameOverTimer > 0f) gameOverTimer -= Time.unscaledDeltaTime;
    }

    public void ToggleMute()
    {
        if (MuteLevel > 0.01f) { MuteLevel = 0f; AudioListener.volume = 0f; }
        else { MuteLevel = 1f; AudioListener.volume = 1f; }
        if (musicSource != null) musicSource.volume = 0.45f * MuteLevel;
        if (sfxSource != null) sfxSource.volume = MuteLevel;
    }

    public void StartGame()
    {
        PlaySfx(sndClick, 0.7f);
        ClearWorld();
        Time.timeScale = 1f;
        bestAtStart = Best;
        Health = MaxHealth;
        Score = 0;
        Combo = 0;
        comboTimer = 0f;
        KillsInWave = 0;
        WaveTotal = 0;
        waitingNextWave = false;
        GameOverAge = -1f;
        DamageFlash = 0f;
        NewRecord = false;
        State = GameState.Playing;
        Player.ResetForRound();
        waveClearTimer = 0f;
        StartWave(1);
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
        PlaySfx(sndClick, 0.6f);
    }

    public void Resume()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
        PlaySfx(sndClick, 0.6f);
    }

    public void ToTitle()
    {
        ClearWorld();
        Time.timeScale = 1f;
        State = GameState.Title;
        GameOverAge = -1f;
        DamageFlash = 0f;
        if (Player != null) Player.ResetForRound();
        Announce("НЕОНОВАЯ АРЕНА", new Color(0.25f, 0.9f, 1f), 2.5f);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    /// <summary>Убирает лишних врагов (для автотеста).</summary>
    public void ClearForTest()
    {
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            Enemy e = Enemies[i];
            if (e == null) continue;
            e.dead = true;
            Enemies.RemoveAt(i);
            Destroy(e.gameObject);
        }
    }

    void ClearWorld()
    {
        foreach (Enemy e in Enemies) if (e != null) Destroy(e.gameObject);
        Enemies.Clear();
        ClearWalls();
        foreach (Pickup p in Pickups) if (p != null && p.go != null) Destroy(p.go);
        Pickups.Clear();
        for (int i = 0; i < playerBullets.Count; i++) if (playerBullets[i].go != null) Destroy(playerBullets[i].go);
        playerBullets.Clear();
        for (int i = 0; i < enemyBullets.Count; i++) if (enemyBullets[i].go != null) Destroy(enemyBullets[i].go);
        enemyBullets.Clear();
        spawnQueue.Clear();
        Popups.Clear();
        shake = 0f;
    }

    // ---------- Волны ----------
    public void StartWave(int w)
    {
        Wave = w;
        spawnQueue.Clear();
        KillsInWave = 0;
        int budget = Mathf.RoundToInt(5f + w * 2.6f);
        int tentacles = w >= 3 ? Mathf.Max(1, Mathf.FloorToInt(budget * 0.08f)) : 0;
        int grunts = Mathf.RoundToInt(budget * 0.56f);
        int shooters = w >= 3 ? Mathf.RoundToInt(budget * 0.22f) : 0;
        int splitters = w >= 5 ? Mathf.RoundToInt(budget * 0.14f) : 0;
        int tanks = w >= 4 ? Mathf.Max(1, Mathf.RoundToInt(budget * 0.09f)) : 0;
        for (int i = 0; i < grunts; i++) spawnQueue.Add(EnemyKind.Grunt);
        for (int i = 0; i < shooters; i++) spawnQueue.Add(EnemyKind.Shooter);
        for (int i = 0; i < splitters; i++) spawnQueue.Add(EnemyKind.Splitter);
        for (int i = 0; i < tanks; i++) spawnQueue.Add(EnemyKind.Tank);
        for (int i = 0; i < tentacles; i++) spawnQueue.Add(EnemyKind.Tentacle);
        // Перемешиваем.
        for (int i = spawnQueue.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            EnemyKind tmp = spawnQueue[i];
            spawnQueue[i] = spawnQueue[j];
            spawnQueue[j] = tmp;
        }
        WaveTotal = spawnQueue.Count;
        spawnInterval = Mathf.Max(0.35f, 1.05f - w * 0.045f);
        spawnTimer = 0.5f;
        waitingNextWave = false;
        waveClearTimer = 0f;
        GenerateWalls(w);
        Announce("ВОЛНА " + w, new Color(0.3f, 0.92f, 1f), 1.8f);
        PlaySfx(sndWave, 0.8f);
        Debug.Log($"[NEON] start wave {w}: total={WaveTotal} grunts={grunts} shooters={shooters} splitters={splitters} tanks={tanks} tentacles={tentacles} walls={Walls.Count}");
    }

    void WaveCleared()
    {
        scoreAdd(120 * Wave);
        Announce("ВОЛНА ОЧИЩЕНА  +" + (120 * Wave), new Color(0.45f, 1f, 0.6f), 1.6f);
        waitingNextWave = true;
        waveClearTimer = 2.4f;
        // Бонус: аптечка в центре каждые 2 волны.
        if (Wave % 2 == 0) SpawnPickup(PickupType.Health, RandomSpawnPos(4f));
        PlaySfx(sndPickup, 0.5f, 1.2f);
    }

    Vector3 RandomSpawnPos(float margin = 0f)
    {
        Vector3 p = Vector3.zero;
        for (int tries = 0; tries < 24; tries++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            float r = Random.Range(6.5f, Half - 1.3f - margin);
            p = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            if (Player != null && (p - PlayerPos).sqrMagnitude < 20f) continue;
            if (Walls.Count > 0)
            {
                bool inside = false;
                for (int i = 0; i < Walls.Count; i++)
                {
                    if (RectDist(p.x, p.z, Walls[i].cx, Walls[i].cz, Walls[i].hx, Walls[i].hz) < 1.3f) { inside = true; break; }
                }
                if (inside) continue;
            }
            return p;
        }
        return p;
    }

    // ---------- Враги ----------
    public Material MaterialFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Tank: return tankMat;
            case EnemyKind.Shooter: return shooterMat;
            case EnemyKind.Splitter: return splitterMat;
            case EnemyKind.Mini: return miniMat;
            case EnemyKind.Tentacle: return tentacleMat;
            default: return gruntMat;
        }
    }

    public Color ColorFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Tank: return new Color(1f, 0.16f, 0.2f);
            case EnemyKind.Shooter: return new Color(1f, 0.55f, 0.14f);
            case EnemyKind.Splitter: return new Color(0.62f, 0.36f, 1f);
            case EnemyKind.Mini: return new Color(0.82f, 0.62f, 1f);
            case EnemyKind.Tentacle: return new Color(0.2f, 0.95f, 0.72f);
            default: return new Color(1f, 0.18f, 0.55f);
        }
    }

    public Enemy SpawnEnemy(EnemyKind kind, Vector3 pos, float delay = 0f)
    {
        pos = FindFreePoint(pos, RadiusFor(kind) + 0.2f);
        GameObject go = new GameObject("Enemy_" + kind);
        go.transform.position = new Vector3(pos.x, 0f, pos.z);
        Enemy e = go.AddComponent<Enemy>();
        e.Init(this, kind, Wave);
        Enemies.Add(e);
        SpawnSpark(go.transform.position, Vector3.zero, RadiusFor(kind) * 3.2f, 0.45f, ColorFor(kind) * 0.9f, 1.2f);
        return e;
    }

    public float RadiusFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Tank: return 0.95f;
            case EnemyKind.Shooter: return 0.5f;
            case EnemyKind.Splitter: return 0.75f;
            case EnemyKind.Mini: return 0.34f;
            case EnemyKind.Tentacle: return 0.62f;
            default: return 0.55f;
        }
    }

    public void OnEnemyKilled(Enemy e)
    {
        Vector3 pos = e.transform.position;
        Enemies.Remove(e);
        KillsInWave++;
        AddCombo();
        int gained = Mathf.RoundToInt(e.score * ComboMult);
        Score += gained;
        if (Score > Best) { Best = Score; if (!NewRecord) { NewRecord = true; } }
        Popups.Add(new ScorePopup { pos = pos + Vector3.up * 0.6f, text = "+" + gained, color = ColorFor(e.kind), life = 0.8f, maxLife = 0.8f });

        Explosion(pos, ColorFor(e.kind), e.radius);
        Shake(e.radius * 0.12f);
        PlaySfx(sndExplode, 0.6f, Random.Range(0.85f, 1.2f));

        if (e.kind == EnemyKind.Splitter)
        {
            for (int i = 0; i < 3; i++)
            {
                float ang = (i / 3f) * Mathf.PI * 2f + Random.value;
                Vector3 off = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.9f;
                Vector3 p = new Vector3(Mathf.Clamp(pos.x + off.x, -Half + 1f, Half - 1f), 0f, Mathf.Clamp(pos.z + off.z, -Half + 1f, Half - 1f));
                SpawnEnemy(EnemyKind.Mini, p);
            }
        }

        // Шанс выпадения бонуса.
        if (e.kind != EnemyKind.Mini)
        {
            float r = Random.value;
            if (r < 0.10f) SpawnPickup(PickupType.Health, pos);
            else if (r < 0.16f) SpawnPickup(PickupType.Rapid, pos);
            else if (r < 0.21f) SpawnPickup(PickupType.Bomb, pos);
        }
    }

    void AddCombo()
    {
        Combo++;
        comboTimer = 2.6f;
    }

    public void OnPlayerShoot(Vector3 muzzle, Vector3 dir, bool rapid)
    {
        SpawnBullet(muzzle, dir, 26f, rapid ? 1.1f : 0.9f, 1, false);
        SpawnSpark(muzzle, Vector3.zero, 0.75f, 0.12f, new Color(0.5f, 0.95f, 1f, 0.8f), 0.8f);
        PlaySfx(sndShoot, 0.5f, Random.Range(0.92f, 1.08f));
    }

    public void OnPlayerDash(Vector3 pos, Vector3 dir)
    {
        PlaySfx(sndDash, 0.7f, Random.Range(0.95f, 1.05f));
        for (int i = 0; i < 8; i++)
        {
            Vector3 v = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * (-dir) * Random.Range(2f, 6f);
            SpawnSpark(new Vector3(pos.x, 0.25f, pos.z), v, Random.Range(0.4f, 0.8f), Random.Range(0.25f, 0.5f), new Color(0.25f, 0.9f, 1f, 0.7f), 0.5f, 2.5f);
        }
    }

    public void OnPlayerHurt(int dmg, Vector3 pos)
    {
        Health = Mathf.Max(0, Health - dmg);
        DamageFlash = 1f;
        Combo = 0;
        Shake(0.5f);
        PlaySfx(sndHurt, 0.9f);
        Explosion(pos, new Color(1f, 0.25f, 0.3f), 0.7f);
        if (Health <= 0) GameOver();
    }

    void GameOver()
    {
        State = GameState.GameOver;
        GameOverAge = 0f;
        gameOverTimer = 0.8f;
        Time.timeScale = 0.2f;
        NewRecord = Score > 0 && Score > bestAtStart;
        PlayerPrefs.SetInt("neon_best", Best);
        PlayerPrefs.Save();
        PlaySfx(sndGameOver, 1f);
        Announce("УНИЧТОЖЕН", new Color(1f, 0.25f, 0.35f), 2.2f);
        Shake(1.0f);
        Explosion(PlayerPos, new Color(0.3f, 0.9f, 1f), 1.3f);
        if (Player != null) Player.SetVisible(false);
        Debug.Log($"[NEON] GAMEOVER score={Score} best={Best} wave={Wave}");
    }

    public void AddScore(int baseScore, Vector3 pos, Color color)
    {
        int gained = Mathf.RoundToInt(baseScore * ComboMult);
        Score += gained;
        if (Score > Best) Best = Score;
        Popups.Add(new ScorePopup { pos = pos + Vector3.up * 0.6f, text = "+" + gained, color = color, life = 1f, maxLife = 1f });
    }

    void scoreAdd(int baseScore)
    {
        Score += baseScore;
        if (Score > Best) Best = Score;
    }

    // ---------- Пули ----------
    void SpawnBullet(Vector3 pos, Vector3 dir, float speed, float life, int damage, bool enemy)
    {
        Bullet b = new Bullet();
        GameObject go = new GameObject(enemy ? "EnemyBullet" : "Bullet");
        b.go = go;
        b.t = go.transform;
        b.dir = dir;
        b.speed = speed;
        b.life = life;
        b.damage = damage;
        b.enemy = enemy;
        b.alive = true;
        go.transform.position = new Vector3(pos.x, 0.45f, pos.z);
        Color c = enemy ? new Color(1f, 0.35f, 0.15f, 1f) : new Color(0.35f, 0.95f, 1f, 1f);
        go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z).normalized, Vector3.up);

        Transform glow = CreatePrimitiveLocal(PrimitiveType.Quad, "Glow", go.transform, bulletMat);
        glow.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glow.localPosition = new Vector3(0f, 0f, 0f);
        glow.localScale = new Vector3(enemy ? 1.5f : 1.9f, enemy ? 1.5f : 1.1f, 1f);
        Renderer gr = glow.GetComponent<Renderer>();
        MaterialPropertyBlock gb = new MaterialPropertyBlock();
        gb.SetColor("_Color", new Color(c.r, c.g, c.b, enemy ? 0.7f : 0.6f));
        gr.SetPropertyBlock(gb);

        Transform core = CreatePrimitiveLocal(PrimitiveType.Quad, "Core", go.transform, bulletMat);
        core.localRotation = Quaternion.Euler(90f, 0f, 0f);
        core.localPosition = new Vector3(0f, 0f, 0f);
        core.localScale = new Vector3(enemy ? 0.75f : 1.0f, enemy ? 0.75f : 0.42f, 1f);
        Renderer cr = core.GetComponent<Renderer>();
        MaterialPropertyBlock cb = new MaterialPropertyBlock();
        cb.SetColor("_Color", new Color(1f, 1f, 1f, 0.95f));
        cr.SetPropertyBlock(cb);

        if (enemy) enemyBullets.Add(b); else playerBullets.Add(b);
    }

    public void FireEnemyBullet(Vector3 pos, Vector3 dir)
    {
        SpawnBullet(pos, dir.normalized, 7.6f, 3.2f, 10, true);
        PlaySfx(sndShoot, 0.28f, 0.7f);
    }

    void UpdateBullets(float dt)
    {
        for (int i = playerBullets.Count - 1; i >= 0; i--)
        {
            Bullet b = playerBullets[i];
            Vector3 prev = b.t.position;
            Vector3 p = prev + b.dir * b.speed * dt;
            p.y = 0.45f;
            b.t.position = p;
            b.life -= dt;
            bool dead = b.life <= 0f || Mathf.Abs(p.x) > Half || Mathf.Abs(p.z) > Half;
            if (!dead && IsWallAt(p, 0.06f))
            {
                dead = true;
                float t = 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    float tt = (k + 1) / 5f;
                    Vector3 mid = Vector3.Lerp(prev, p, tt);
                    if (IsWallAt(mid, 0.06f)) { t = tt; break; }
                }
                SpawnSpark(Vector3.Lerp(prev, p, t), Vector3.zero, 0.7f, 0.2f, new Color(0.4f, 0.9f, 1f, 0.75f), 0.6f);
            }
            if (!dead)
            {
                for (int j = Enemies.Count - 1; j >= 0; j--)
                {
                    Enemy e = Enemies[j];
                    if (e == null || e.dead) continue;
                    Vector3 d = e.transform.position - p;
                    d.y = 0f;
                    float rr = e.radius + 0.18f;
                    if (d.sqrMagnitude <= rr * rr)
                    {
                        dead = true;
                        e.TakeDamage(b.damage, b.dir, 2.2f);
                        break;
                    }
                }
            }
            if (dead)
            {
                SpawnSpark(p, Vector3.zero, 0.6f, 0.16f, b.enemy ? new Color(1f, 0.4f, 0.2f, 0.7f) : new Color(0.5f, 0.95f, 1f, 0.7f), 0.4f);
                Destroy(b.go);
                playerBullets.RemoveAt(i);
            }
        }

        for (int i = enemyBullets.Count - 1; i >= 0; i--)
        {
            Bullet b = enemyBullets[i];
            Vector3 prev = b.t.position;
            Vector3 p = prev + b.dir * b.speed * dt;
            p.y = 0.45f;
            b.t.position = p;
            b.life -= dt;
            bool dead = b.life <= 0f || Mathf.Abs(p.x) > Half || Mathf.Abs(p.z) > Half;
            if (!dead && IsWallAt(p, 0.06f))
            {
                dead = true;
                SpawnSpark(p, Vector3.zero, 0.55f, 0.15f, new Color(1f, 0.5f, 0.25f, 0.7f), 0.4f);
            }
            if (!dead && Player != null && Player.gameObject.activeSelf)
            {
                Vector3 d = PlayerPos - p;
                d.y = 0f;
                float rr = PlayerController.Radius + 0.16f;
                if (d.sqrMagnitude <= rr * rr)
                {
                    dead = true;
                    Player.TakeDamage(b.damage, p - b.dir);
                }
            }
            if (dead)
            {
                SpawnSpark(p, Vector3.zero, 0.55f, 0.15f, new Color(1f, 0.45f, 0.2f, 0.7f), 0.4f);
                Destroy(b.go);
                enemyBullets.RemoveAt(i);
            }
        }
    }

    // ---------- Бонусы ----------
    public void SpawnPickup(PickupType type, Vector3 pos)
    {
        if (Pickups.Count >= 8) return;
        pos = FindFreePoint(pos, 0.6f);
        Color c;
        switch (type)
        {
            case PickupType.Health: c = new Color(0.35f, 1f, 0.55f); break;
            case PickupType.Rapid: c = new Color(1f, 0.85f, 0.3f); break;
            default: c = new Color(1f, 0.45f, 0.3f); break;
        }
        GameObject go = new GameObject("Pickup_" + type);
        go.transform.position = new Vector3(pos.x, 0f, pos.z);
        Pickup p = new Pickup { type = type, go = go, t = go.transform, life = 14f, phase = Random.value * 6f };

        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        p.visual = visual;

        Transform glow = CreatePrimitiveLocal(PrimitiveType.Quad, "Halo", go.transform, glowMat);
        glow.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glow.localPosition = new Vector3(0f, 0.09f, 0f);
        glow.localScale = new Vector3(2.4f, 2.4f, 1f);
        Renderer gr = glow.GetComponent<Renderer>();
        MaterialPropertyBlock gb = new MaterialPropertyBlock();
        gb.SetColor("_Color", new Color(c.r, c.g, c.b, 0.35f));
        gr.SetPropertyBlock(gb);

        Transform ring = CreatePrimitiveLocal(PrimitiveType.Quad, "Ring", go.transform, pickupRingMat);
        ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.localPosition = new Vector3(0f, 0.07f, 0f);
        ring.localScale = new Vector3(1.7f, 1.7f, 1f);
        p.ring = ring.GetComponent<Renderer>();
        MaterialPropertyBlock rb = new MaterialPropertyBlock();
        rb.SetColor("_Color", new Color(c.r, c.g, c.b, 0.9f));
        p.ring.SetPropertyBlock(rb);

        Material m = Solid("PickupCore_" + type, c * 0.5f, c, 1.8f);
        Transform core = CreatePrimitiveLocal(PrimitiveType.Cube, "Core", visual, m);
        core.localPosition = new Vector3(0f, 0.62f, 0f);
        core.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        core.localRotation = Quaternion.Euler(45f, 0f, 45f);

        Transform inner = CreatePrimitiveLocal(PrimitiveType.Cube, "Pulse", visual, coreMat);
        inner.localPosition = new Vector3(0f, 0.62f, 0f);
        inner.localScale = new Vector3(0.2f, 0.2f, 0.2f);

        Pickups.Add(p);
        SpawnSpark(pos, Vector3.zero, 1.2f, 0.4f, c, 0.8f);
    }

    void UpdatePickups(float dt)
    {
        for (int i = Pickups.Count - 1; i >= 0; i--)
        {
            Pickup p = Pickups[i];
            if (p == null || p.go == null) { Pickups.RemoveAt(i); continue; }
            p.life -= dt;
            p.phase += dt * 3f;
            Vector3 pos = p.t.position;
            Vector3 toP = PlayerPos - pos;
            toP.y = 0f;
            float dist = toP.magnitude;
            if (dist < 3.2f && Player != null && Player.gameObject.activeSelf)
            {
                float pull = Mathf.Lerp(14f, 4f, dist / 3.2f);
                pos += toP.normalized * pull * dt;
                p.t.position = pos;
            }
            if (p.visual != null)
            {
                p.visual.localPosition = new Vector3(0f, Mathf.Sin(p.phase) * 0.12f, 0f);
                p.visual.localRotation = Quaternion.Euler(0f, p.phase * 60f, 0f);
            }
            bool blink = p.life > 3f || (Mathf.FloorToInt(p.life * 10f) % 2 == 0);
            if (p.ring != null) p.ring.enabled = blink;

            if (dist < 0.8f && Player != null && Player.gameObject.activeSelf)
            {
                Collect(p);
                Destroy(p.go);
                Pickups.RemoveAt(i);
                continue;
            }
            if (p.life <= 0f)
            {
                Destroy(p.go);
                Pickups.RemoveAt(i);
            }
        }
    }

    void Collect(Pickup p)
    {
        Color c;
        switch (p.type)
        {
            case PickupType.Health:
                c = new Color(0.35f, 1f, 0.55f);
                Health = Mathf.Min(MaxHealth, Health + 25);
                Popups.Add(new ScorePopup { pos = p.t.position + Vector3.up, text = "+25 HP", color = c, life = 1f, maxLife = 1f });
                break;
            case PickupType.Rapid:
                c = new Color(1f, 0.85f, 0.3f);
                Player.AddRapid(7f);
                Player.GrantProtection(0.6f);
                Popups.Add(new ScorePopup { pos = p.t.position + Vector3.up, text = "СКОРОСТРЕЛЬНОСТЬ", color = c, life = 1.2f, maxLife = 1.2f });
                break;
            default:
                c = new Color(1f, 0.45f, 0.3f);
                Player.GrantProtection(1.2f);
                Bomb(p.t.position);
                Popups.Add(new ScorePopup { pos = p.t.position + Vector3.up, text = "ИМПУЛЬС!", color = c, life = 1.2f, maxLife = 1.2f });
                break;
        }
        PlaySfx(sndPickup, 0.8f, p.type == PickupType.Health ? 1.1f : 1.25f);
        SpawnSpark(p.t.position, Vector3.zero, 2.4f, 0.5f, c, 1.2f);
    }

    void Bomb(Vector3 pos)
    {
        Shockwave(pos, new Color(1f, 0.55f, 0.35f, 0.9f), 1f, 16f, 0.55f);
        Shake(0.8f);
        PlaySfx(sndExplode, 0.9f, 0.7f);
        // Чистим вражеские пули.
        for (int i = enemyBullets.Count - 1; i >= 0; i--)
        {
            SpawnSpark(enemyBullets[i].t.position, Vector3.zero, 0.6f, 0.2f, new Color(1f, 0.5f, 0.3f, 0.6f), 0.5f);
            Destroy(enemyBullets[i].go);
            enemyBullets.RemoveAt(i);
        }
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            Enemy e = Enemies[i];
            if (e == null || e.dead) continue;
            Vector3 d = e.transform.position - pos;
            d.y = 0f;
            e.TakeDamage(8f, d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward, 5f);
            if (e != null && !e.dead) e.TakeDamage(999f, Vector3.forward, 0f);
        }
    }

    // ---------- Эффекты ----------
    public void SpawnSpark(Vector3 pos, Vector3 vel, float size, float life, Color color, float grow = 0f, float drag = 0f)
    {
        if (Sparks.Count > 380) return;
        GameObject go = new GameObject("Spark");
        go.transform.SetParent(fxRoot != null ? fxRoot.transform : transform, false);
        go.transform.position = new Vector3(pos.x, 0.1f + (Sparks.Count % 5) * 0.004f, pos.z);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(size, size, 1f);
        Renderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = glowMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
        Spark s = new Spark { t = go.transform, r = r, block = new MaterialPropertyBlock(), pos = go.transform.position, vel = new Vector3(vel.x, 0f, vel.z), size = size, life = life, maxLife = life, grow = grow, drag = drag, color = color };
        s.block.SetColor("_Color", color);
        r.SetPropertyBlock(s.block);
        Sparks.Add(s);
    }

    static Mesh quadMesh;
    static Mesh QuadMesh
    {
        get
        {
            if (quadMesh == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            return quadMesh;
        }
    }

    public void Shockwave(Vector3 pos, Color color, float fromSize, float toSize, float life)
    {
        GameObject go = new GameObject("Shockwave");
        go.transform.SetParent(fxRoot != null ? fxRoot.transform : transform, false);
        go.transform.position = new Vector3(pos.x, 0.12f, pos.z);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(fromSize, fromSize, 1f);
        Renderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = ringMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
        Shockwave sw = new Shockwave { t = go.transform, r = r, block = new MaterialPropertyBlock(), life = life, maxLife = life, fromSize = fromSize, toSize = toSize, color = color };
        sw.block.SetColor("_Color", color);
        r.SetPropertyBlock(sw.block);
        Shockwaves.Add(sw);
    }

    void Explosion(Vector3 pos, Color color, float radius)
    {
        Shockwave(pos, new Color(color.r, color.g, color.b, 0.9f), radius * 1.2f, radius * 5.5f, 0.35f);
        int n = Mathf.Clamp(Mathf.RoundToInt(radius * 10f), 6, 16);
        for (int i = 0; i < n; i++)
        {
            float ang = Random.value * Mathf.PI * 2f;
            Vector3 v = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Random.Range(1.5f, 6.5f);
            SpawnSpark(pos, v, Random.Range(0.35f, 0.85f), Random.Range(0.25f, 0.55f), new Color(color.r, color.g, color.b, 0.85f), 0.7f, 3f);
        }
        SpawnSpark(pos, Vector3.zero, radius * 4.5f, 0.3f, new Color(1f, 1f, 1f, 0.7f), 0.6f);
    }

    void UpdateEffects(float dt)
    {
        if (dt <= 0f) return;
        for (int i = Sparks.Count - 1; i >= 0; i--)
        {
            Spark s = Sparks[i];
            s.life -= dt;
            if (s.life <= 0f)
            {
                if (s.t != null) Destroy(s.t.gameObject);
                Sparks.RemoveAt(i);
                continue;
            }
            s.vel = Vector3.MoveTowards(s.vel, Vector3.zero, 0f);
            if (s.drag > 0f) s.vel *= Mathf.Clamp01(1f - s.drag * dt);
            s.pos += s.vel * dt;
            if (s.t != null)
            {
                s.t.position = new Vector3(s.pos.x, s.t.position.y, s.pos.z);
                float k = s.life / s.maxLife;
                float sz = s.size * (1f + s.grow * (1f - k));
                s.t.localScale = new Vector3(sz, sz, 1f);
                Color c = s.color;
                c.a = s.color.a * Mathf.Clamp01(k * 2.2f);
                s.block.SetColor("_Color", c);
                if (s.r != null) s.r.SetPropertyBlock(s.block);
            }
        }
        for (int i = Shockwaves.Count - 1; i >= 0; i--)
        {
            Shockwave w = Shockwaves[i];
            w.life -= dt;
            if (w.life <= 0f)
            {
                if (w.t != null) Destroy(w.t.gameObject);
                Shockwaves.RemoveAt(i);
                continue;
            }
            float k = 1f - w.life / w.maxLife;
            float ease = 1f - (1f - k) * (1f - k);
            float sz = Mathf.Lerp(w.fromSize, w.toSize, ease);
            if (w.t != null) w.t.localScale = new Vector3(sz, sz, 1f);
            Color c = w.color;
            c.a = w.color.a * (1f - k) * (1f - k);
            w.block.SetColor("_Color", c);
            if (w.r != null) w.r.SetPropertyBlock(w.block);
        }
    }

    void UpdatePopups(float dt)
    {
        for (int i = Popups.Count - 1; i >= 0; i--)
        {
            ScorePopup p = Popups[i];
            p.life -= dt;
            p.pos += Vector3.up * dt * 1.4f;
            if (p.life <= 0f) Popups.RemoveAt(i);
        }
    }

    public void Shake(float amount)
    {
        shake = Mathf.Max(shake, amount);
    }

    void ApplyCamera()
    {
        if (Cam == null) return;
        if (shake > 0.001f)
        {
            shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 2.4f);
            Vector2 r = Random.insideUnitCircle * shake;
            Cam.transform.position = camBasePos + new Vector3(r.x, 0f, r.y) * 0.6f;
        }
        else
        {
            Cam.transform.position = camBasePos;
        }
    }

    public void Announce(string text, Color color, float duration)
    {
        BannerText = text;
        BannerColor = color;
        BannerDuration = duration;
        BannerTimer = duration;
    }

    public void PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, volume);
    }

    public class EnemyKindInfo { }

    /// <summary>Снимок состояния для HUD и автотестов.</summary>
    public string DebugSnapshot()
    {
        return $"state={State} score={Score} best={Best} wave={Wave} hp={Health} enemies={Enemies.Count} pb={playerBullets.Count} eb={enemyBullets.Count} picks={Pickups.Count} queue={spawnQueue.Count} kills={KillsInWave}/{WaveTotal}";
    }
}
