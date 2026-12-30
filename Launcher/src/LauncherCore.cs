using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NeonLauncher
{
    public class LaunchOptions
    {
        public string ManifestUrl;
        public string DataDir;
        public bool Cli;
        public bool Auto;
        public bool CheckOnly;
        public bool Quiet;
        public bool Verbose;
        public string ScreenshotPath;
        public int ShotDelayMs = 1500;
        public bool Help;

        public static LaunchOptions Parse(string[] args)
        {
            LaunchOptions o = new LaunchOptions();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-cli" || a == "--cli") o.Cli = true;
                else if (a == "-auto" || a == "--auto") o.Auto = true;
                else if (a == "-check" || a == "--check") o.CheckOnly = true;
                else if (a == "-quiet" || a == "--quiet") o.Quiet = true;
                else if (a == "-verbose" || a == "--verbose") o.Verbose = true;
                else if ((a == "-shot-delay" || a == "--shot-delay") && i + 1 < args.Length) { int ms; if (int.TryParse(args[++i], out ms)) o.ShotDelayMs = ms; }
                else if (a == "-h" || a == "--help" || a == "/?") o.Help = true;
                else if ((a == "-manifest" || a == "--manifest") && i + 1 < args.Length) { o.ManifestUrl = args[++i]; }
                else if ((a == "-data" || a == "-data-dir" || a == "--data-dir") && i + 1 < args.Length) { o.DataDir = args[++i]; }
                else if ((a == "-screenshot" || a == "--screenshot") && i + 1 < args.Length) { o.ScreenshotPath = args[++i]; }
            }
            return o;
        }
    }

    public class LauncherConfig
    {
        public string manifestUrl = "https://github.com/kirito2626/neon-arena/releases/latest/download/manifest.json";
        public string gameArgs = "";
    }

    public class ManifestInfo
    {
        public string version;
        public string notes;
        public string url;
        public string sha256;
        public long size;
        public string executable;
        public string releasedAt;
    }

    public class InstallState
    {
        public string version;
        public string installedAt;
        public string sha256;
        public string executable;
    }

    /// <summary>
    /// Логика лаунчера: манифест, скачивание, проверка SHA-256, атомарная установка и запуск.
    /// </summary>
    public class LauncherCore
    {
        public string LauncherDir { get; private set; }
        public string DataDir { get; private set; }
        public string GameDir { get; private set; }
        public string StateFile { get; private set; }
        public string LogFile { get; private set; }
        public string ConfigFile { get; private set; }
        public string TmpDir { get; private set; }
        public string ManifestUrl { get; private set; }

        public void SetManifestUrl(string url)
        {
            if (!string.IsNullOrEmpty(url)) ManifestUrl = NormalizeUrl(url.Trim());
        }
        public LauncherConfig Config { get; private set; }
        public ManifestInfo Manifest { get; set; }

        public event Action<string> StatusChanged;
        public event Action<string> LogWritten;
        public event Action<double, long, long> DownloadProgressChanged;

        public LauncherCore(LaunchOptions opts)
        {
            // .NET Framework по умолчанию может не включить TLS 1.2 для HTTPS GitHub.
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            LauncherDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(opts.DataDir))
                DataDir = Path.GetFullPath(opts.DataDir);
            else
                DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NeonArenaLauncher");

            GameDir = Path.Combine(DataDir, "Game");
            StateFile = Path.Combine(DataDir, "install.json");
            LogFile = Path.Combine(DataDir, "launcher.log");
            TmpDir = Path.Combine(DataDir, "tmp");
            ConfigFile = Path.Combine(LauncherDir, "launcher.config.json");

            try { Directory.CreateDirectory(DataDir); } catch { }

            Config = LoadConfig();
            SetManifestUrl(string.IsNullOrEmpty(opts.ManifestUrl) ? Config.manifestUrl : opts.ManifestUrl);
        }

        /// <summary>Превращает относительный адрес манифеста в абсолютный путь от папки лаунчера.</summary>
        static string NormalizeUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            Uri abs;
            if (Uri.TryCreate(url, UriKind.Absolute, out abs)) return abs.ToString();
            string full = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, url));
            return new Uri(full).ToString();
        }

        LauncherConfig LoadConfig()
        {
            LauncherConfig cfg = new LauncherConfig();
            try
            {
                if (File.Exists(ConfigFile))
                {
                    string json = File.ReadAllText(ConfigFile, Encoding.UTF8).TrimStart('\uFEFF');
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    LauncherConfig loaded = ser.Deserialize<LauncherConfig>(json);
                    if (loaded != null && !string.IsNullOrEmpty(loaded.manifestUrl)) cfg = loaded;
                }
                else
                {
                    WriteConfig(cfg);
                }
            }
            catch (Exception ex)
            {
                Log("config read failed, using defaults: " + ex.Message);
            }
            return cfg;
        }

        public void WriteConfig(LauncherConfig cfg)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(cfg);
                File.WriteAllText(ConfigFile, json, new UTF8Encoding(false));
            }
            catch { }
        }

        public void Log(string message)
        {
            string line = string.Format("[{0}] {1}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), message);
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogFile, line + "\r\n", Encoding.UTF8);
            }
            catch { }
            Action<string> h = LogWritten;
            if (h != null) { try { h(line); } catch { } }
        }

        void Report(string text)
        {
            Log("STATUS " + text);
            Action<string> h = StatusChanged;
            if (h != null) h(text);
        }

        public static string ResolveUrl(string baseUrl, string relative)
        {
            if (string.IsNullOrEmpty(relative)) return baseUrl;
            Uri abs;
            if (Uri.TryCreate(relative, UriKind.Absolute, out abs)) return abs.ToString();
            Uri b;
            if (Uri.TryCreate(baseUrl, UriKind.Absolute, out b)) return new Uri(b, relative).ToString();
            return Path.Combine(Path.GetDirectoryName(baseUrl), relative);
        }

        static Uri ToUri(string url)
        {
            Uri uri;
            if (Uri.TryCreate(url, UriKind.Absolute, out uri)) return uri;
            string full = Path.GetFullPath(url);
            return new Uri(full);
        }

        public async Task<string> FetchStringAsync(string url)
        {
            Uri uri = ToUri(url);
            if (uri.IsFile)
            {
                string path = uri.LocalPath;
                if (!File.Exists(path)) throw new Exception("Файл не найден: " + path);
                using (StreamReader sr = new StreamReader(path, Encoding.UTF8, true))
                    return await sr.ReadToEndAsync();
            }
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent = "NeonArenaLauncher/1.0";
                req.Timeout = 12000;
                req.ReadWriteTimeout = 20000;
                req.Accept = "application/json, text/plain, */*";
                using (WebResponse resp = await GetResponseWithTimeout(req))
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                    return await sr.ReadToEndAsync();
            }
            catch (WebException wex)
            {
                HttpWebResponse hr = wex.Response as HttpWebResponse;
                if (hr != null)
                    throw new Exception("Сервер вернул ошибку " + (int)hr.StatusCode + " (" + hr.StatusDescription + ").");
                throw new Exception("Нет связи с сервером обновлений: " + wex.Message);
            }
        }

        public async Task<ManifestInfo> FetchManifestAsync()
        {
            string json = await FetchStringAsync(ManifestUrl);
            json = json.TrimStart('\uFEFF');
            ManifestInfo m;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                m = ser.Deserialize<ManifestInfo>(json);
            }
            catch (Exception ex)
            {
                throw new Exception("Некорректный формат манифеста: " + ex.Message);
            }
            if (m == null) throw new Exception("Манифест пуст.");
            if (string.IsNullOrEmpty(m.version)) throw new Exception("В манифесте не указана версия.");
            if (string.IsNullOrEmpty(m.url)) throw new Exception("В манифесте не указан адрес архива.");
            if (string.IsNullOrEmpty(m.sha256)) throw new Exception("В манифесте не указана контрольная сумма.");
            m.url = ResolveUrl(ManifestUrl, m.url);
            if (string.IsNullOrEmpty(m.executable)) m.executable = "NeonArena.exe";
            if (string.IsNullOrEmpty(m.notes)) m.notes = "Описание изменений не указано.";
            m.sha256 = m.sha256.Trim().ToLowerInvariant();
            Manifest = m;
            return m;
        }

        public static string CreateMissingNotice()
        {
            return "Описание изменений не указано.";
        }

        public static bool IsNewer(string candidate, string current)
        {
            if (string.IsNullOrEmpty(current)) return true;
            if (string.IsNullOrEmpty(candidate)) return false;
            Version a, b;
            if (Version.TryParse(candidate, out a) && Version.TryParse(current, out b))
                return a > b;
            return !string.Equals(candidate.Trim(), current.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public InstallState ReadState()
        {
            try
            {
                if (!File.Exists(StateFile)) return null;
                string json = File.ReadAllText(StateFile, Encoding.UTF8).TrimStart('\uFEFF');
                JavaScriptSerializer ser = new JavaScriptSerializer();
                return ser.Deserialize<InstallState>(json);
            }
            catch (Exception ex)
            {
                Log("state read failed: " + ex.Message);
                return null;
            }
        }

        void WriteState(InstallState st)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(st);
            File.WriteAllText(StateFile, json, new UTF8Encoding(false));
        }

        public string GetInstalledVersion()
        {
            InstallState st = ReadState();
            if (st == null || string.IsNullOrEmpty(st.version)) return null;
            string exeName = string.IsNullOrEmpty(st.executable) ? "NeonArena.exe" : st.executable;
            if (!File.Exists(Path.Combine(GameDir, exeName))) return null;
            return st.version;
        }

        public static string ComputeSha256(string path)
        {
            using (FileStream fs = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static async Task<WebResponse> GetResponseWithTimeout(WebRequest req)
        {
            // В старом .NET Framework GetResponseAsync() не слушает токен отмены,
            // поэтому гоняем запрос с таймаутом, чтобы окно не зависало при обрыве связи.
            TaskCompletionSource<WebResponse> tcs = new TaskCompletionSource<WebResponse>();
            req.BeginGetResponse(delegate(IAsyncResult ar)
            {
                try { tcs.TrySetResult(req.EndGetResponse(ar)); }
                catch (WebException ex) { tcs.TrySetException(ex); }
                catch (Exception ex) { tcs.TrySetException(ex); }
            }, null);
            Task<WebResponse> delay = Task.Delay(15000).ContinueWith<WebResponse>(delegate(Task t)
            {
                throw new Exception("Сервер не ответил вовремя (таймаут 15 секунд).");
            });
            Task<WebResponse> first = await Task.WhenAny<WebResponse>(new Task<WebResponse>[] { tcs.Task, delay });
            if (first != tcs.Task)
            {
                try { await delay; } catch (Exception ex) { throw new Exception(ex.Message); }
                throw new Exception("Сервер не ответил вовремя (таймаут 15 секунд).");
            }
            return await tcs.Task;
        }

        public async Task DownloadAsync(string url, string dest, CancellationToken ct, Action<string> progressCallback = null)
        {
            Uri uri = ToUri(url);
            if (uri.IsFile)
            {
                string src = uri.LocalPath;
                if (!File.Exists(src)) throw new Exception("Файл не найден: " + src);
                using (FileStream input = File.OpenRead(src))
                using (FileStream output = File.Create(dest))
                {
                    long total = input.Length;
                    long done = 0;
                    byte[] buffer = new byte[131072];
                    int read;
                    ReportProgress(total > 0 ? 0.0 : -1.0, 0, total);
                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
                    {
                        await output.WriteAsync(buffer, 0, read, ct);
                        done += read;
                        ReportProgress(total > 0 ? (double)done / total : -1.0, done, total);
                    }
                }
                return;
            }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
            req.UserAgent = "NeonArenaLauncher/1.0";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 60000;
            req.AllowAutoRedirect = true;
            try
            {
                using (ct.Register(delegate { try { req.Abort(); } catch { } }))
                using (WebResponse resp = await GetResponseWithTimeout(req))
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = File.Create(dest))
                {
                    long total = resp.ContentLength;
                    long done = 0;
                    byte[] buffer = new byte[131072];
                    int read;
                    ReportProgress(total > 0 ? 0.0 : -1.0, 0, total);
                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
                    {
                        await output.WriteAsync(buffer, 0, read, ct);
                        done += read;
                        ReportProgress(total > 0 ? Math.Min(1.0, (double)done / total) : -1.0, done, total);
                    }
                    if (total > 0 && done < total)
                        throw new Exception("Соединение прервалось: скачано " + done + " из " + total + " байт.");
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse hr = wex.Response as HttpWebResponse;
                if (hr != null)
                    throw new Exception("Не удалось скачать архив: сервер вернул " + (int)hr.StatusCode + ".");
                throw new Exception("Не удалось скачать архив: " + wex.Message);
            }
        }

        void ReportProgress(double fraction, long bytes, long total)
        {
            Action<double, long, long> h = DownloadProgressChanged;
            if (h != null) h(fraction, bytes, total);
        }

        static string FindPackageRoot(string staging, string exeName)
        {
            string direct = Path.Combine(staging, exeName);
            if (File.Exists(direct)) return staging;
            string[] found = Directory.GetFiles(staging, exeName, SearchOption.AllDirectories);
            if (found.Length == 0) return null;
            return Path.GetDirectoryName(found[0]);
        }

        void SwapDirectory(string sourceRoot, string target, string stagingRoot)
        {
            string old = Path.Combine(DataDir, "Game.old");
            if (Directory.Exists(old)) Directory.Delete(old, true);
            bool hadOld = Directory.Exists(target);
            if (hadOld) Directory.Move(target, old);
            try
            {
                if (PathsEqual(sourceRoot, stagingRoot))
                    Directory.Move(stagingRoot, target);
                else
                    Directory.Move(sourceRoot, target);
            }
            catch
            {
                try { if (Directory.Exists(target)) Directory.Delete(target, true); } catch { }
                if (hadOld) { try { Directory.Move(old, target); } catch { } }
                throw;
            }
            if (Directory.Exists(old))
            {
                try { Directory.Delete(old, true); } catch { }
            }
        }

        static bool PathsEqual(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        static void TryDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        static void TryDeleteDir(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
        }

        public async Task InstallAsync(ManifestInfo m, CancellationToken ct)
        {
            if (m == null) throw new Exception("Нет данных о версии для установки.");
            string exeName = string.IsNullOrEmpty(m.executable) ? "NeonArena.exe" : m.executable;
            Directory.CreateDirectory(TmpDir);
            string zipPath = Path.Combine(TmpDir, "download-" + Guid.NewGuid().ToString("N") + ".zip");
            string staging = Path.Combine(TmpDir, "staging-" + Guid.NewGuid().ToString("N"));
            try
            {
                Report("Скачивание версии " + m.version + "…");
                await DownloadAsync(m.url, zipPath, ct);
                ct.ThrowIfCancellationRequested();

                Report("Проверка контрольной суммы…");
                string actual = ComputeSha256(zipPath);
                string expected = (m.sha256 ?? "").Trim().ToLowerInvariant();
                if (actual != expected)
                {
                    Log("sha256 mismatch: expected=" + expected + " actual=" + actual + " url=" + m.url);
                    throw new Exception("Контрольная сумма не совпала: архив повреждён или подменён. Установка отменена.");
                }
                if (m.size > 0 && new FileInfo(zipPath).Length != m.size)
                    throw new Exception("Размер архива не совпадает с указанным в манифесте.");

                Report("Распаковка…");
                ZipFile.ExtractToDirectory(zipPath, staging);
                string root = FindPackageRoot(staging, exeName);
                if (root == null) throw new Exception("В архиве не найден " + exeName + ".");

                string processName = Path.GetFileNameWithoutExtension(exeName);
                Process[] running = Process.GetProcessesByName(processName);
                if (running.Length > 0)
                    throw new Exception("Игра сейчас запущена. Закройте её и повторите установку.");

                Report("Установка файлов…");
                SwapDirectory(root, GameDir, staging);
                WriteState(new InstallState { version = m.version, installedAt = DateTime.UtcNow.ToString("o"), sha256 = expected, executable = exeName });
                if (!File.Exists(Path.Combine(GameDir, exeName)))
                    throw new Exception("После установки не найден " + exeName + ".");
                Report("Установлена версия " + m.version + ".");
            }
            finally
            {
                TryDeleteFile(zipPath);
                TryDeleteDir(staging);
            }
        }

        public Process LaunchGame()
        {
            InstallState st = ReadState();
            string exeName = (st != null && !string.IsNullOrEmpty(st.executable)) ? st.executable : "NeonArena.exe";
            string exe = Path.Combine(GameDir, exeName);
            if (!File.Exists(exe)) throw new Exception("Игра не установлена. Сначала установите игру.");
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.WorkingDirectory = GameDir;
            psi.UseShellExecute = true;
            if (Config != null && !string.IsNullOrEmpty(Config.gameArgs)) psi.Arguments = Config.gameArgs;
            Process p = Process.Start(psi);
            Log("Game launched: " + exe);
            return p;
        }
    }
}
