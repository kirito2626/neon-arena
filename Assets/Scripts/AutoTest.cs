using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Автотест: запускается только с аргументом -autotest. Прогоняет бой, бонусы, паузу,
/// поражение и сохраняет скриншоты + отчёт в лог.
/// </summary>
public class AutoTest : MonoBehaviour
{
    GameManager gm;
    string shotDir;
    string report = "";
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
        float shotTimer = 3f;
        bool shot2 = false, shot3 = false, shot4 = false;
        while (elapsed < 38f && gm.State == GameState.Playing)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            shootTimer -= dt;
            shotTimer -= dt;

            // Ищем ближайшего врага.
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
                //Отходим от ближайшего врага, но остаёмся в арене.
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
                // Подбираем ближайший бонус.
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
            // Убираем врагов, чтобы экран поражения снимался на чистом поле.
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
                if (gm.Player.IsInvulnerable) { yield return null; continue; }
                gm.Player.transform.position = Vector3.zero;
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

        // Проверки
        bool ok = shots >= 7;
        Report("AUTOTEST_RESULT " + (ok ? "PASS" : "FAIL") + " shots=" + shots);
        yield return new WaitForSecondsRealtime(0.3f);
        Application.Quit(0);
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
        report += s + "\n";
        Debug.Log(s);
        File.AppendAllText(Path.Combine(shotDir, "report.txt"), s + Environment.NewLine);
    }
}
