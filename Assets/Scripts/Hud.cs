using UnityEngine;

/// <summary>
/// Меню и HUD на IMGUI. Не зависит от uGUI/TextMeshPro и работает в любом рендер-пайплайне.
/// </summary>
public class Hud : MonoBehaviour
{
    GameManager gm;
    Texture2D white, barBg, glowBar;
    GUIStyle titleStyle, subStyle, hudStyle, smallStyle, btnStyle, bannerStyle, bigStyle;
    float scale = 1f;
    float time;

    void Awake()
    {
        white = MakeTex(Color.white);
        barBg = MakeTex(new Color(0.08f, 0.1f, 0.16f, 0.85f));
        glowBar = MakeTex(Color.white);
    }

    static Texture2D MakeTex(Color c)
    {
        Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    void OnDestroy()
    {
        Destroy(white);
        Destroy(barBg);
        Destroy(glowBar);
    }

    void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(86f) };
        titleStyle.normal.textColor = Color.white;
        subStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
        subStyle.normal.textColor = new Color(0.72f, 0.78f, 0.9f);
        hudStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 26, fontStyle = FontStyle.Bold };
        hudStyle.normal.textColor = Color.white;
        smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
        smallStyle.normal.textColor = new Color(0.72f, 0.78f, 0.9f, 0.9f);
        bigStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 64 };
        bigStyle.normal.textColor = Color.white;
        bannerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 64 };
        btnStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 28 };
        btnStyle.normal.textColor = Color.white;
        btnStyle.hover.textColor = new Color(0.3f, 0.95f, 1f);
        btnStyle.active.textColor = new Color(1f, 0.9f, 0.4f);
        btnStyle.focused.textColor = Color.white;
    }

    void Update()
    {
        time += Time.unscaledDeltaTime;
        if (gm == null) gm = GameManager.I;
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    bool NeonButton(Rect r, string text, Color accent, out bool hover)
    {
        hover = r.Contains(Event.current.mousePosition);
        bool hoverNow = hover;
        Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), hoverNow ? new Color(accent.r, accent.g, accent.b, 0.9f) : new Color(accent.r, accent.g, accent.b, 0.45f));
        Fill(r, hoverNow ? new Color(0.10f, 0.16f, 0.26f, 0.95f) : new Color(0.05f, 0.085f, 0.15f, 0.95f));
        GUIStyle s = new GUIStyle(btnStyle);
        s.normal.textColor = hoverNow ? Color.white : new Color(0.86f, 0.93f, 1f);
        bool clicked = GUI.Button(r, text, s);
        if (clicked && gm != null) gm.PlaySfx(gm.sndClick, 0.7f);
        return clicked;
    }

    void OnGUI()
    {
        if (gm == null) gm = GameManager.I;
        if (gm == null) return;
        EnsureStyles();
        scale = Mathf.Max(0.6f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float W = Screen.width / scale;
        float H = Screen.height / scale;

        if (gm.State == GameState.Playing)
            DrawPopups();

        if (gm.State == GameState.Playing || gm.State == GameState.Paused)
            DrawHud(W, H);

        if (gm.State == GameState.Playing)
            DrawBanner(W, H);

        if (gm.State == GameState.Title) DrawTitle(W, H);
        else if (gm.State == GameState.Paused) DrawPause(W, H);
        else if (gm.State == GameState.GameOver) DrawGameOver(W, H);

        // Красная вспышка урона.
        if (gm.DamageFlash > 0f)
            Fill(new Rect(0, 0, W, H), new Color(1f, 0.1f, 0.15f, gm.DamageFlash * 0.22f));

        // Кнопка звука.
        if (gm.State != GameState.Title)
        {
            Rect mr = new Rect(W - 224, 16, 204, 40);
            if (NeonButton(mr, gm.MuteLevel > 0.01f ? "ЗВУК: ВКЛ [M]" : "ЗВУК: ВЫКЛ [M]", new Color(0.4f, 0.6f, 0.9f), out _))
                gm.ToggleMute();
        }
    }

    void DrawPopups()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        GUIStyle s = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 24 };
        for (int i = 0; i < gm.Popups.Count; i++)
        {
            ScorePopup p = gm.Popups[i];
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(p.pos.x, 0.6f, p.pos.z));
            if (sp.z < 0f) continue;
            float a = Mathf.Clamp01(p.life / (p.maxLife * 0.5f));
            Color c = p.color;
            c.a = a;
            s.normal.textColor = c;
            float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
            GUI.Label(new Rect(x - 150, y - 20, 300, 40), p.text, s);
        }
    }

    void DrawHud(float W, float H)
    {
        // Здоровье
        float hpFrac = gm.MaxHealth > 0 ? Mathf.Clamp01(gm.Health / (float)gm.MaxHealth) : 0f;
        Rect hpBg = new Rect(36, 32, 300, 26);
        Fill(new Rect(hpBg.x - 2, hpBg.y - 2, hpBg.width + 4, hpBg.height + 4), new Color(0.55f, 0.7f, 0.9f, 0.45f));
        Fill(hpBg, new Color(0.04f, 0.07f, 0.12f, 0.9f));
        Color hc = Color.Lerp(new Color(1f, 0.25f, 0.3f), new Color(0.25f, 1f, 0.6f), hpFrac);
        Fill(new Rect(hpBg.x, hpBg.y, hpBg.width * hpFrac, hpBg.height), hc);
        GUIStyle hs = new GUIStyle(hudStyle) { fontSize = 22 };
        hs.normal.textColor = new Color(0.95f, 0.98f, 1f);
        GUI.Label(new Rect(hpBg.x, hpBg.y - 26, 400, 28), "ЦЕЛОСТНОСТЬ  " + gm.Health + " / " + gm.MaxHealth, hs);

        // Рывок
        Rect dashBg = new Rect(hpBg.x, hpBg.y + 46, 220, 14);
        float dash = gm.Player != null ? gm.Player.DashReady : 1f;
        bool dashReady = dash >= 0.999f;
        Fill(dashBg, new Color(0.04f, 0.07f, 0.12f, 0.9f));
        Fill(new Rect(dashBg.x, dashBg.y, dashBg.width * dash, dashBg.height), dashReady ? new Color(0.25f, 0.9f, 1f) : new Color(0.4f, 0.55f, 0.75f));
        GUIStyle ds = new GUIStyle(hudStyle) { fontSize = 17 };
        ds.normal.textColor = dashReady ? new Color(0.55f, 0.95f, 1f) : new Color(0.65f, 0.72f, 0.85f);
        GUI.Label(new Rect(hpBg.x + 230, dashBg.y - 8, 320, 30), dashReady ? "РЫВОК ГОТОВ [ПРОБЕЛ]" : "РЫВОК: ПЕРЕЗАРЯДКА", ds);

        // Скорстрельность
        if (gm.Player != null && gm.Player.RapidTimer > 0f)
        {
            Rect rb = new Rect(hpBg.x, dashBg.y + 26, 220, 10);
            Fill(rb, new Color(1f, 0.85f, 0.3f, 0.9f));
            GUIStyle rs = new GUIStyle(hudStyle) { fontSize = 16 };
            rs.normal.textColor = new Color(1f, 0.88f, 0.4f);
            GUI.Label(new Rect(hpBg.x + 230, rb.y - 9, 320, 28), "СКОРОСТРЕЛЬНОСТЬ  " + gm.Player.RapidTimer.ToString("0.0") + "с", rs);
        }

        // Счёт и волна (центр сверху)
        GUIStyle cs = new GUIStyle(hudStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 34 };
        cs.normal.textColor = Color.white;
        GUI.Label(new Rect(W * 0.5f - 300, 12, 600, 60), "СЧЁТ  " + gm.Score.ToString("000000"), cs);
        GUIStyle ws = new GUIStyle(hudStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
        ws.normal.textColor = new Color(0.55f, 0.92f, 1f);
        int remaining = gm.WaveTotal > 0 ? Mathf.Max(0, gm.WaveTotal - gm.KillsInWave) + gm.Enemies.Count : gm.Enemies.Count;
        string waveText = "ВОЛНА " + gm.Wave + "   •   ВРАГИ  " + remaining;
        GUI.Label(new Rect(W * 0.5f - 300, 70, 600, 44), waveText, ws);

        // Комбо
        if (gm.Combo >= 2)
        {
            GUIStyle cbs = new GUIStyle(hudStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
            float k = Mathf.Clamp01(gm.Combo / 20f);
            cbs.normal.textColor = Color.Lerp(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.35f, 0.3f), k);
            GUI.Label(new Rect(W * 0.5f - 300, 112, 600, 44), "КОМБО x" + gm.Combo + "   •   МНОЖИТЕЛЬ x" + gm.ComboMult.ToString("0.0"), cbs);
        }

        // Рекорд
        GUIStyle best = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight };
        GUI.Label(new Rect(W - 280, 62, 260, 34), "РЕКОРД  " + gm.Best.ToString("000000"), best);

        // Подсказка снизу
        GUIStyle hint = new GUIStyle(smallStyle) { fontSize = 16 };
        hint.normal.textColor = new Color(0.7f, 0.78f, 0.92f, 0.75f);
        GUI.Label(new Rect(0, H - 54, W, 34), "WASD / стрелки — движение     •     мышь — прицел     •     ЛКМ — огонь     •     ПРОБЕЛ / SHIFT — рывок     •     ESC — пауза", hint);
    }

    void DrawBanner(float W, float H)
    {
        if (gm.BannerTimer <= 0f || string.IsNullOrEmpty(gm.BannerText)) return;
        float total = Mathf.Max(0.01f, gm.BannerDuration);
        float t = gm.BannerDuration - gm.BannerTimer;
        float a = Mathf.Clamp01(Mathf.Min(t / 0.25f, gm.BannerTimer / 0.45f));
        GUIStyle s = new GUIStyle(bannerStyle);
        s.normal.textColor = new Color(gm.BannerColor.r, gm.BannerColor.g, gm.BannerColor.b, a);
        GUI.Label(new Rect(0, H * 0.3f, W, 96), gm.BannerText, s);
    }

    void DrawTitle(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0.01f, 0.015f, 0.035f, 0.62f));

        // Заголовок
        float y = H * 0.14f;
        GUIStyle t = new GUIStyle(titleStyle) { fontSize = 96 };
        t.normal.textColor = new Color(0.25f, 0.9f, 1f);
        GUI.Label(new Rect(0, y - 6, W, 110), "НЕОНОВАЯ АРЕНА", t);
        t.normal.textColor = new Color(1f, 0.25f, 0.6f, 0.9f);
        GUI.Label(new Rect(0, y, W, 110), "НЕОНОВАЯ АРЕНА", t);
        t.normal.textColor = Color.white;
        GUI.Label(new Rect(0, y, W, 110), "НЕОНОВАЯ АРЕНА", t);

        GUIStyle sub = new GUIStyle(subStyle) { fontSize = 26 };
        sub.normal.textColor = new Color(0.8f, 0.86f, 0.98f);
        GUI.Label(new Rect(0, y + 110, W, 36), "Выживи в бесконечных волнах. Держи ритм. Не дай арене погаснуть.", sub);

        // Кнопки
        float bx = W * 0.5f - 230, by = y + 180;
        if (NeonButton(new Rect(bx, by, 460, 70), "ИГРАТЬ  [ENTER]", new Color(0.2f, 0.9f, 1f), out _)) gm.StartGame();
        if (NeonButton(new Rect(bx, by + 90, 460, 58), "ВЫЙТИ ИЗ ИГРЫ", new Color(1f, 0.35f, 0.55f), out _)) gm.QuitGame();

        // Управление
        float cy = by + 186;
        GUIStyle up = new GUIStyle(subStyle) { fontSize = 21, alignment = TextAnchor.UpperCenter };
        up.normal.textColor = new Color(0.78f, 0.85f, 0.97f);
        GUI.Label(new Rect(0, cy, W, 180),
            "WASD / стрелки — движение        мышь — прицел        ЛКМ — огонь\n" +
            "ПРОБЕЛ / SHIFT — рывок (неуязвимость)        ESC — пауза        M — звук\n\n" +
            "Бонусы:  зелёный — лечение,  жёлтый — скорострельность,  оранжевый — импульс\n" +
            "Частицы:  розовые — обычные,  красные — танки,  оранжевые — стрелки,  фиолетовые — делящиеся", up);

        GUIStyle best = new GUIStyle(subStyle) { fontSize = 22 };
        best.normal.textColor = new Color(1f, 0.85f, 0.4f);
        if (gm.Best > 0) GUI.Label(new Rect(0, H - 96, W, 40), "ЛУЧШИЙ РЕЗУЛЬТАТ:  " + gm.Best.ToString("000000"), best);

        GUIStyle ver = new GUIStyle(subStyle) { fontSize = 16, alignment = TextAnchor.LowerRight };
        ver.normal.textColor = new Color(0.5f, 0.62f, 0.8f, 0.85f);
        GUI.Label(new Rect(W - 180, H - 34, 160, 24), "версия " + GameManager.Version, ver);
    }

    void DrawPause(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0.01f, 0.015f, 0.035f, 0.72f));
        GUIStyle t = new GUIStyle(titleStyle) { fontSize = 84 };
        t.normal.textColor = new Color(0.3f, 0.92f, 1f);
        GUI.Label(new Rect(0, H * 0.22f, W, 100), "ПАУЗА", t);
        float bx = W * 0.5f - 220, by = H * 0.22f + 140;
        if (NeonButton(new Rect(bx, by, 440, 64), "ПРОДОЛЖИТЬ", new Color(0.25f, 0.9f, 1f), out _)) gm.Resume();
        if (NeonButton(new Rect(bx, by + 80, 440, 58), "НАЧАТЬ ЗАНОВО", new Color(1f, 0.85f, 0.35f), out _)) gm.StartGame();
        if (NeonButton(new Rect(bx, by + 150, 440, 58), "В МЕНЮ", new Color(1f, 0.35f, 0.55f), out _)) gm.ToTitle();
        GUIStyle s = new GUIStyle(smallStyle) { fontSize = 19 };
        GUI.Label(new Rect(0, by + 224, W, 30), "ESC — продолжить", s);
    }

    void DrawGameOver(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0.02f, 0.01f, 0.03f, 0.68f));
        GUIStyle t = new GUIStyle(titleStyle) { fontSize = 88 };
        t.normal.textColor = new Color(1f, 0.28f, 0.42f);
        GUI.Label(new Rect(0, H * 0.14f, W, 104), "ИГРА ОКОНЧЕНА", t);

        GUIStyle s1 = new GUIStyle(bigStyle) { fontSize = 56 };
        s1.normal.textColor = Color.white;
        GUI.Label(new Rect(0, H * 0.14f + 118, W, 70), "СЧЁТ  " + gm.Score.ToString("000000"), s1);

        GUIStyle s2 = new GUIStyle(subStyle) { fontSize = 25 };
        s2.normal.textColor = new Color(0.82f, 0.88f, 0.98f);
        GUI.Label(new Rect(0, H * 0.14f + 190, W, 34), "Волна: " + gm.Wave + "        Рекорд: " + gm.Best.ToString("000000"), s2);
        if (gm.NewRecord)
        {
            GUIStyle nr = new GUIStyle(subStyle) { fontSize = 28, fontStyle = FontStyle.Bold };
            nr.normal.textColor = new Color(1f, 0.85f, 0.35f);
            GUI.Label(new Rect(0, H * 0.14f + 226, W, 36), "★ НОВЫЙ РЕКОРД ★", nr);
        }

        float bx = W * 0.5f - 250, by = H * 0.14f + 290;
        if (NeonButton(new Rect(bx, by, 500, 66), "СЫГРАТЬ ЕЩЁ РАЗ  [ENTER]", new Color(0.25f, 0.9f, 1f), out _)) gm.StartGame();
        if (NeonButton(new Rect(bx, by + 82, 500, 58), "В МЕНЮ", new Color(1f, 0.35f, 0.55f), out _)) gm.ToTitle();
    }
}
