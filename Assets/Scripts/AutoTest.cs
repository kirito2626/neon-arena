using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Автотест: запускается только с аргументом -autotest. Прогоняет бой, бонусы, паузу,
/// поражение и сохраняет скриншоты + отчёт в лог. Дополнительно проверяет стены волн
/// и врага-спрута (прикрепление щупальцами к стене и рывок).
/// </summary>
public class AutoTest : MonoBehaviour
{
    GameManager gm;
    string shotDir;
    int shots;

    IEnumerator Start()
    {
        gm = GameManager.I;
        shotDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Shots");
        Directory.CreateDirectory(shotDir);
        yield return new WaitForSeconds(1.5f);
        yield return Shot("01_title");
        Report("title: " + gm.DebugSnapshot());

        // ---- Бой ----
        gm.StartGame();
        yield return new WaitForSeconds(0.5f);
        Report("after StartGame: " + gm.DebugSnapshot());

        float elapsed = 0f;
        float shootTimer = 0f;
        bool shot2 = false, shot3 = false, shot4 = false;
        while (elapsed < 40f && gm.State == GameState.Playing)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            shootTimer -= dt;

            Enemy nearest = null;
            float best = 1e9f;
            for (int i = 0; i < gm.Enemies.Count; i++)
            {
                Enemy e = gm.Enemies[i];
                if (e == null || e.dead) continue;
                float d = (e.transform.position - gm.PlayerPos).sqrMagnitude;
                if (d < best) { best = d; nearest = e; }
            }
            if (nearest != null)
            {
                Vector3 to = nearest.transform.position - gm.PlayerPos;
                to.y = 0f;
                Vector3 dir = to.normalized;
                if (shootTimer <= 0f)
                {
                    shootTimer = 0.13f;
                    gm.OnPlayerShoot(new Vector3(gm.PlayerPos.x + dir.x * 0.85f, 0.44f, gm.PlayerPos.z + dir.z * 0.85f), dir, false);
                }
                Vector3 want = Vector3.zero;
                for (int i = 0; i < gm.Enemies.Count; i++)
                {
                    Enemy e = gm.Enemies[i];
                    if (e == null || e.dead) continue;
                    Vector3 d = gm.PlayerPos - e.transform.position;
                    d.y = 0f;
                    float dm = d.magnitude;
                    if (dm < 5.5f && dm > 0.01f) want += d / dm * (5.5f - dm);
                }
                want += (Vector3.zero - gm.PlayerPos).normalized * 0.35f;
                if (want.sqrMagnitude > 0.001f)
                {
                    Vector3 np = gm.PlayerPos + want.normalized * 7.5f * dt;
                    np.y = 0f;
                    bool blocked;
                    np = gm.ResolveCircle(np, PlayerController.Radius, out blocked);
                    float lim = GameManager.Half - 1f;
                    np.x = Mathf.Clamp(np.x, -lim, lim);
                    np.z = Mathf.Clamp(np.z, -lim, lim);
                    gm.Player.transform.position = np;
                }
            }

            if (!shot2 && elapsed > 0.6f) { shot2 = true; yield return Shot("02_wave1"); Report("wave1: " + gm.DebugSnapshot()); }
            if (!shot3 && elapsed > 9f) { shot3 = true; yield return Shot("03_fight"); Report("t=9: " + gm.DebugSnapshot()); }
            if (!shot4 && elapsed > 21f) { shot4 = true; yield return Shot("04_fight_later"); Report("t=21: " + gm.DebugSnapshot()); }

            if (gm.Pickups.Count > 0)
            {
                Pickup p = gm.Pickups[0];
                if (p != null && p.go != null)
                {
                    Vector3 pos = p.t.position;
                    gm.Player.transform.position = new Vector3(pos.x, 0f, pos.z);
                }
            }
            yield return null;
        }
        Report("combat end: " + gm.DebugSnapshot() + " elapsed=" + elapsed.ToString("0.0"));

        // ---- Стены: должны быть на каждой волне, каждая волна — новая раскладка ----
        yield return WallsTest();

        // ---- Спрут: спавн у стены, прикрепление щупальцами, замах и рывок ----
        yield return SquidTest();

        // ---- Бонусы ----
        if (gm.State == GameState.Playing)
        {
            gm.SpawnPickup(PickupType.Rapid, gm.PlayerPos);
            yield return new WaitForSeconds(0.2f);
            gm.SpawnPickup(PickupType.Bomb, gm.PlayerPos);
            yield return new WaitForSeconds(0.2f);
            gm.Player.transform.position = new Vector3(gm.Player.transform.position.x, 0f, gm.Player.transform.position.z);
            yield return new WaitForSeconds(0.4f);
            Report("after pickups: " + gm.DebugSnapshot() + " rapid=" + gm.Player.RapidTimer.ToString("0.0"));
        }

        // ---- Пауза ----
        if (gm.State == GameState.Playing)
        {
            gm.Pause();
            yield return new WaitForSecondsRealtime(0.4f);
            Report("paused: " + gm.DebugSnapshot() + " timescale=" + Time.timeScale);
            yield return Shot("05_pause");
            gm.Resume();
            yield return new WaitForSecondsRealtime(0.3f);
            Report("resumed: " + gm.DebugSnapshot() + " timescale=" + Time.timeScale);
        }

        // ---- Поражение ----
        if (gm.State == GameState.Playing)
        {
            gm.Player.ClearProtection();
            for (int i = gm.Enemies.Count - 1; i >= 0; i--)
            {
                Enemy e = gm.Enemies[i];
                if (e == null) continue;
                e.dead = true;
                gm.Enemies.RemoveAt(i);
                Destroy(e.gameObject);
            }
            int safety = 0;
            while (gm.State == GameState.Playing && safety < 400)
            {
                safety++;
                if (gm.Player.IsInvulnerable) { gm.Player.ClearProtection(); yield return null; continue; }
                gm.Player.transform.position = gm.FindFreePoint(Vector3.zero, 0.7f);
                gm.Player.TakeDamage(999, new Vector3(1f, 0f, 0f));
                yield return null;
            }
        }
        yield return new WaitForSecondsRealtime(1.2f);
        Report("gameover: " + gm.DebugSnapshot() + " gameOverAge=" + gm.GameOverAge.ToString("0.0"));
        yield return Shot("06_gameover");

        // ---- Возврат в меню и рестарт ----
        gm.ToTitle();
        yield return new WaitForSecondsRealtime(0.4f);
        Report("toTitle: " + gm.DebugSnapshot());
        gm.StartGame();
        yield return new WaitForSecondsRealtime(0.6f);
        Report("restart: " + gm.DebugSnapshot());
        yield return Shot("07_restart");

        bool ok = shots >= 7 && wallsOk && squidOk;
        Report("AUTOTEST_RESULT " + (ok ? "PASS" : "FAIL") + " shots=" + shots + " wallsOk=" + wallsOk + " squidOk=" + squidOk);
        yield return new WaitForSecondsRealtime(0.3f);
        Application.Quit(0);
    }

    bool wallsOk, squidOk;

    // Убираем врагов, чтобы тестам стены и спрута ничего не мешало.
    void ClearEnemies()
    {
        for (int i = gm.Enemies.Count - 1; i >= 0; i--)
        {
            Enemy e = gm.Enemies[i];
            if (e == null) continue;
            e.dead = true;
            gm.Enemies.RemoveAt(i);
            Destroy(e.gameObject);
        }
    }

    string WallsSignature()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < gm.Walls.Count; i++)
        {
            WallBlock w = gm.Walls[i];
            sb.Append(w.cx.ToString("0.00")).Append(',').Append(w.cz.ToString("0.00")).Append(',').Append(w.hx.ToString("0.00")).Append(',').Append(w.hz.ToString("0.00")).Append(';');
        }
        return sb.ToString();
    }

    IEnumerator WallsTest()
    {
        bool ok = true;
        if (gm.State != GameState.Playing) gm.StartGame();
        yield return new WaitForSeconds(0.3f);
        ClearEnemies();
        // Волны генерируют стены; проверяем 1..5.
        for (int w = 1; w <= 5; w++)
        {
            gm.StartWave(w);
            yield return new WaitForSeconds(0.4f);
            int count = gm.Walls.Count;
            string sig = WallsSignature();
            bool centerFree = true;
            bool playerFree = true;
            for (int i = 0; i < gm.Walls.Count; i++)
            {
                WallBlock b = gm.Walls[i];
                if (GameManager.RectDist(0f, 0f, b.cx, b.cz, b.hx, b.hz) < 2.5f) centerFree = false;
                if (GameManager.RectDist(gm.PlayerPos.x, gm.PlayerPos.z, b.cx, b.cz, b.hx, b.hz) < 0.8f) playerFree = false;
                if (Mathf.Abs(b.cx) + b.hx > GameManager.Half - 0.5f || Mathf.Abs(b.cz) + b.hz > GameManager.Half - 0.5f) ok = false;
            }
            Report("walls wave " + w + ": count=" + count + " centerFree=" + centerFree + " playerFree=" + playerFree + " sig=" + sig.GetHashCode().ToString("X8"));
            if (count < 2) ok = false;
            if (!centerFree || !playerFree) ok = false;
            // Пуля должна разбиваться о стену.
            if (w == 1 && gm.Walls.Count > 0)
            {
                WallBlock wb = gm.Walls[0];
                bool blockedSegment = gm.SegmentBlocked(new Vector3(wb.cx - wb.hx - 0.5f, 0, wb.cz), new Vector3(wb.cx + wb.hx + 0.5f, 0, wb.cz));
                bool inside = gm.IsWallAt(new Vector3(wb.cx, 0f, wb.cz));
                Report("walls collision probe: segmentBlocked=" + blockedSegment + " inside=" + inside);
                if (!blockedSegment || !inside) ok = false;
            }
            ClearEnemies();
        }
        wallsOk = ok;
    }

    IEnumerator SquidTest()
    {
        bool ok = true;
        if (gm.State != GameState.Playing) gm.StartGame();
        // Ставим волну со спрутами (с 3-й волны).
        gm.StartWave(4);
        yield return new WaitForSeconds(0.3f);
        ClearEnemies();
        // Игрок — в центр, на всякий случай без стен рядом.
        gm.Player.transform.position = Vector3.zero;
        // Ищем стену и ставим спрута рядом с ней, между стеной и игроком.
        if (gm.Walls.Count == 0) { Report("squid: no walls to test"); squidOk = false; yield break; }
        WallBlock wall = gm.Walls[0];
        Vector3 fromCenter = new Vector3(wall.cx, 0f, wall.cz).normalized;
        Vector3 spawnPos = new Vector3(wall.cx, 0f, wall.cz) - fromCenter * (Mathf.Max(wall.hx, wall.hz) + 1.6f);
        spawnPos = gm.FindFreePoint(spawnPos, 0.9f);
        Enemy squid = gm.SpawnEnemy(EnemyKind.Tentacle, spawnPos);
        squid.hp = 999f; // не умрёт от выстрелов игрока, но сам тест по нему не стреляет
        Report("squid: spawned at " + spawnPos.ToString("0.0") + " walls=" + gm.Walls.Count + " kind=" + squid.kind);

        // Ждём прикрепления щупальцами и рывка (счётчики внутри Enemy).
        float t = 0f;
        float minDistToWall = 999f;
        Vector3 startPos = squid.transform.position;
        gm.Player.GrantProtection(999f);
        while (t < 10f && squid != null && (squid.AttachCount == 0 || squid.LungeCount == 0))
        {
            t += Time.deltaTime;
            Vector3 p = squid.transform.position;
            minDistToWall = Mathf.Min(minDistToWall, GameManager.RectDist(p.x, p.z, wall.cx, wall.cz, wall.hx, wall.hz));
            yield return null;
        }
        int attachCount = squid != null ? squid.AttachCount : 0;
        int lungeCount = squid != null ? squid.LungeCount : 0;
        float moved = Vector3.Distance(startPos, squid != null ? squid.transform.position : startPos);
        Report("squid: after " + t.ToString("0.0") + "s attach=" + attachCount + " lunge=" + lungeCount + " moved=" + moved.ToString("0.0") + " minDistToWall=" + minDistToWall.ToString("0.0"));
        if (attachCount < 1 || lungeCount < 1) ok = false;

        // Снимок в момент, когда щупальца прикреплены к стене.
        if (gm.State == GameState.Playing)
        {
            gm.ClearForTest();
            gm.Player.transform.position = gm.FindFreePoint(Vector3.zero, 0.7f);
            gm.Player.GrantProtection(3f);
            WallBlock wallShot = gm.Walls[0];
            Vector3 inward = new Vector3(wallShot.cx, 0f, wallShot.cz).normalized;
            Vector3 sp2 = gm.FindFreePoint(new Vector3(wallShot.cx, 0f, wallShot.cz) - inward * (Mathf.Max(wallShot.hx, wallShot.hz) + 2.2f), 0.9f);
            Enemy sq2 = gm.SpawnEnemy(EnemyKind.Tentacle, sp2);
            float waitT = 0f;
            while (waitT < 4f && sq2 != null && !sq2.IsAttached)
            {
                waitT += Time.deltaTime;
                yield return null;
            }
            if (sq2 != null && sq2.IsAttached) { yield return Shot("09_squid_attached"); Report("attached shot at " + waitT.ToString("0.00") + "s"); }
            else Report("attached shot failed to catch IsAttached");
        }

        // Снимок со стенами и спрутом: ставим волну и прикреплённого спрута, снимаем.
        ClearEnemies();
        gm.Player.transform.position = Vector3.zero;
        gm.StartWave(5);
        yield return new WaitForSeconds(0.5f);
        ClearEnemies();
        for (int i = 0; i < 2 && i < gm.Walls.Count; i++)
        {
            WallBlock wb = gm.Walls[i];
            Vector3 dirn = new Vector3(wb.cx, 0f, wb.cz).normalized;
            Vector3 sp = gm.FindFreePoint(new Vector3(wb.cx, 0f, wb.cz) - dirn * (Mathf.Max(wb.hx, wb.hz) + 1.0f), 0.9f);
            gm.SpawnEnemy(EnemyKind.Tentacle, sp);
            if (i == 0) gm.SpawnEnemy(EnemyKind.Tank, gm.FindFreePoint(new Vector3(wb.cx, 0f, wb.cz) + dirn * 2.2f, 1.2f));
        }
        yield return new WaitForSeconds(2.2f);
        yield return Shot("08_walls_squid");
        Report("walls_squid shot: " + gm.DebugSnapshot());

        squidOk = ok;
        gm.ClearForTest();
        gm.Player.ClearProtection();
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        shots++;
        string path = Path.Combine(shotDir, name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        yield return null;
        yield return new WaitForSecondsRealtime(0.15f);
    }

    void Report(string line)
    {
        string s = "[AUTOTEST] " + line;
        Debug.Log(s);
        File.AppendAllText(Path.Combine(shotDir, "report.txt"), s + Environment.NewLine);
    }
}
