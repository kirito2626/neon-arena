using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NeonLauncher
{
    /// <summary>
    /// Консольный режим (сборка neon-launcher-cli.exe): проверка, установка, запуск.
    /// Коды возврата: 0 — успех/актуально, 2 — есть обновление (только с -check), 1 — ошибка.
    /// </summary>
    public static class CliRunner
    {
        public static int Run(LaunchOptions opts)
        {
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
            Console.WriteLine("Neon Launcher CLI");

            if (opts.Help)
            {
                PrintHelp();
                return 0;
            }
            try
            {
                LauncherCore core = new LauncherCore(opts);
                core.LogWritten += delegate(string line) { if (opts.Verbose) Console.WriteLine("[log] " + line); };
                core.StatusChanged += delegate(string s) { Console.WriteLine(":: " + s); };
                core.DownloadProgressChanged += delegate(double frac, long bytes, long total)
                {
                    if (opts.Quiet) return;
                    string pct = frac >= 0 ? (frac * 100.0).ToString("0") + "%" : "";
                    Console.Write("\r  " + FormatBytes(bytes) + (total > 0 ? " / " + FormatBytes(total) + "  " + pct : "") + "    ");
                };

                Console.WriteLine("DataDir: " + core.DataDir);
                Console.WriteLine("Manifest: " + core.ManifestUrl);
                Console.WriteLine("Installed: " + (core.GetInstalledVersion() ?? "(не установлена)"));

                ManifestInfo m = core.FetchManifestAsync().GetAwaiter().GetResult();
                Console.WriteLine("Latest: " + m.version + (string.IsNullOrEmpty(m.releasedAt) ? "" : "  (" + m.releasedAt + ")"));
                Console.WriteLine("Package: " + m.url);
                Console.WriteLine("SHA256: " + m.sha256);
                if (!string.IsNullOrEmpty(m.notes)) Console.WriteLine("Notes:\n" + m.notes);

                bool needInstall = core.GetInstalledVersion() == null || LauncherCore.IsNewer(m.version, core.GetInstalledVersion());
                Console.WriteLine(needInstall ? "Result: update required" : "Result: up to date");

                if (opts.CheckOnly)
                    return needInstall ? 2 : 0;

                if (needInstall)
                {
                    using (CancellationTokenSource cts = new CancellationTokenSource())
                    {
                        core.InstallAsync(m, cts.Token).GetAwaiter().GetResult();
                    }
                    Console.WriteLine();
                    Console.WriteLine("Installed version: " + core.GetInstalledVersion());
                }

                if (opts.Auto)
                {
                    core.LaunchGame();
                    Console.WriteLine("Game launched.");
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine();
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
        }

        static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " Б";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " КБ";
            return (bytes / 1024.0 / 1024.0).ToString("0.0") + " МБ";
        }

        static void PrintHelp()
        {
            Console.WriteLine("Использование: neon-launcher-cli.exe [параметры]");
            Console.WriteLine("  -manifest URL     адрес manifest.json (по умолчанию из launcher.config.json)");
            Console.WriteLine("  -data-dir PATH    папка с установленной игрой и логом");
            Console.WriteLine("  -check            только проверить обновления: 0 — актуально, 2 — есть обновление");
            Console.WriteLine("  -auto             скачать обновление (если нужно) и запустить игру");
            Console.WriteLine("  -quiet            без строки прогресса");
            Console.WriteLine("  -verbose          печатать лог");
            Console.WriteLine("  -h, --help        эта справка");
        }
    }
}
