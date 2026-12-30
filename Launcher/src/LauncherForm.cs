using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NeonLauncher
{
    public class LauncherForm : Form
    {
        const string AppTitle = "НЕОНОВАЯ АРЕНА — Лаунчер";
        static readonly Color BgColor = Color.FromArgb(8, 12, 22);
        static readonly Color PanelColor = Color.FromArgb(14, 20, 36);
        static readonly Color BorderColor = Color.FromArgb(30, 44, 74);
        static readonly Color Cyan = Color.FromArgb(64, 230, 255);
        static readonly Color TextMain = Color.FromArgb(235, 242, 252);
        static readonly Color TextDim = Color.FromArgb(140, 156, 184);
        static readonly Color Green = Color.FromArgb(90, 240, 140);
        static readonly Color Pink = Color.FromArgb(255, 90, 150);
        static readonly Color Gold = Color.FromArgb(255, 210, 90);

        LauncherCore core;
        LaunchOptions opts;
        bool busy;
        bool updateAvailable;
        bool autoStart;
        bool firstCheckDone;
        bool serverError;
        ManifestInfo latest;
        CancellationTokenSource cts;
        Process gameProcess;
        string installedVersion;

        // Элементы
        Label headerLabel, headerSubLabel, stateLabel, installedLabel, latestLabel, statusLabel, progressLabel;
        Panel progressTrack, progressFill, card;
        RichTextBox notesBox;
        Button actionButton, refreshButton, folderButton, argsButton;
        System.Windows.Forms.Timer pollTimer;

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public LauncherForm(LaunchOptions options)
        {
            opts = options;
            core = new LauncherCore(opts);
            autoStart = opts.Auto;

            Text = AppTitle;
            ClientSize = new Size(940, 640);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgColor;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 10f);
            Icon = LoadAppIcon();

            BuildUi();

            core.StatusChanged += delegate(string s)
            {
                if (InvokeRequired) { BeginInvoke(new Action<string>(delegate(string t) { statusLabel.Text = Shorten(t, 78); }), s); return; }
                statusLabel.Text = Shorten(s, 78);
            };
            core.DownloadProgressChanged += delegate(double frac, long bytes, long total)
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<double, long, long>(delegate(double f, long b, long t) { SetProgress(f, b, t); }), frac, bytes, total);
                    return;
                }
                SetProgress(frac, bytes, total);
            };
            core.LogWritten += delegate(string line)
            {
                if (InvokeRequired) { BeginInvoke(new Action<string>(delegate(string l) { SetStatusLine(l); }), line); return; }
                SetStatusLine(line);
            };

            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = 1500;
            pollTimer.Tick += delegate
            {
                if (gameProcess == null) return;
                try
                {
                    if (gameProcess.HasExited) { gameProcess = null; UpdateButtons(); }
                }
                catch { gameProcess = null; }
            };
            pollTimer.Start();

            Shown += async delegate
            {
                try { await CheckAsync(); } catch (Exception ex) { ShowError(ex.Message); }
                if (!string.IsNullOrEmpty(opts.ScreenshotPath))
                {
                    await SaveScreenshotAsync(opts.ScreenshotPath, opts.ShotDelayMs);
                    return;
                }
                if (autoStart && updateAvailable) await InstallAndLaunchAsync(false);
                else if (autoStart && !updateAvailable && core.GetInstalledVersion() != null) LaunchGame();
            };
            FormClosing += delegate
            {
                pollTimer.Stop();
                core.Log("Launcher closed.");
            };
        }

        static Icon LoadAppIcon()
        {
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) return ic;
            }
            catch { }
            return null;
        }

        void SetStatusLine(string logLine)
        {
            // Показываем только короткие пользовательские события, а не служебный лог.
            if (logLine.IndexOf("STATUS ", StringComparison.Ordinal) >= 0)
            {
                int idx = logLine.IndexOf("STATUS ", StringComparison.Ordinal);
                statusLabel.Text = Shorten(logLine.Substring(idx + 7), 78);
            }
        }

        static string Shorten(string s, int max)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        Panel MakeRoundedCard()
        {
            Panel p = new Panel();
            p.BackColor = PanelColor;
            p.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderColor, 1.5f))
                using (GraphicsPath path = RoundRect(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), 14))
                    e.Graphics.DrawPath(pen, path);
            };
            return p;
        }

        static GraphicsPath RoundRect(Graphics g, Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        Button MakeButton(string text, Color accent, int width, int height)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(accent.R * 6 / 10, accent.G * 6 / 10, accent.B * 6 / 10);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(accent.R / 4, accent.G / 4, accent.B / 4);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(accent.R / 3, accent.G / 3, accent.B / 3);
            b.BackColor = Color.FromArgb(accent.R / 10, accent.G / 10, accent.B / 10);
            b.ForeColor = accent;
            b.Size = new Size(width, height);
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            return b;
        }

        void BuildUi()
        {
            headerLabel = new Label();
            headerLabel.Text = "НЕОНОВАЯ АРЕНА";
            headerLabel.Font = new Font("Segoe UI", 26f, FontStyle.Bold);
            headerLabel.ForeColor = Cyan;
            headerLabel.BackColor = Color.Transparent;
            headerLabel.AutoSize = false;
            headerLabel.SetBounds(36, 24, 560, 52);
            Controls.Add(headerLabel);

            headerSubLabel = new Label();
            headerSubLabel.Text = "Выживи в бесконечных волнах. Лаунчер сам установит и обновит игру.";
            headerSubLabel.Font = new Font("Segoe UI", 10f);
            headerSubLabel.ForeColor = TextDim;
            headerSubLabel.BackColor = Color.Transparent;
            headerSubLabel.SetBounds(38, 80, 700, 24);
            Controls.Add(headerSubLabel);

            // Кнопки-ссылки справа сверху: папка, параметры запуска.
            folderButton = MakeLink("Папка игры");
            folderButton.SetBounds(640, 30, 120, 26);
            folderButton.Click += delegate { OpenFolder(); };
            Controls.Add(folderButton);

            argsButton = MakeLink("Настройки");
            argsButton.SetBounds(772, 30, 120, 26);
            argsButton.Click += delegate { EditGameArgs(); };
            Controls.Add(argsButton);

            // Карточка состояния.
            card = MakeRoundedCard();
            card.SetBounds(30, 122, 880, 60);
            Controls.Add(card);

            stateLabel = new Label();
            stateLabel.Text = "Проверка обновлений…";
            stateLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            stateLabel.ForeColor = TextMain;
            stateLabel.BackColor = PanelColor;
            stateLabel.SetBounds(20, 10, 840, 26);
            card.Controls.Add(stateLabel);

            installedLabel = new Label();
            installedLabel.Text = "Установлено: —";
            installedLabel.ForeColor = TextDim;
            installedLabel.BackColor = PanelColor;
            installedLabel.Font = new Font("Segoe UI", 9.5f);
            installedLabel.SetBounds(20, 34, 400, 20);
            card.Controls.Add(installedLabel);

            latestLabel = new Label();
            latestLabel.Text = "Последняя версия: —";
            latestLabel.ForeColor = TextDim;
            latestLabel.BackColor = PanelColor;
            latestLabel.Font = new Font("Segoe UI", 9.5f);
            latestLabel.TextAlign = ContentAlignment.TopRight;
            latestLabel.SetBounds(460, 34, 400, 20);
            card.Controls.Add(latestLabel);

            // Заголовок описания изменений и текстовое поле.
            Label notesHead = new Label();
            notesHead.Text = "ЧТО НОВОГО В ОБНОВЛЕНИИ";
            notesHead.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            notesHead.ForeColor = TextDim;
            notesHead.BackColor = Color.Transparent;
            notesHead.SetBounds(40, 200, 400, 20);
            Controls.Add(notesHead);

            notesBox = new RichTextBox();
            notesBox.ReadOnly = true;
            notesBox.BorderStyle = BorderStyle.None;
            notesBox.BackColor = PanelColor;
            notesBox.ForeColor = TextMain;
            notesBox.Font = new Font("Segoe UI", 10.5f);
            notesBox.DetectUrls = false;
            notesBox.SetBounds(40, 226, 860, 250);
            notesBox.Text = "Проверяем сервер обновлений…";
            Controls.Add(notesBox);

            // Прогресс.
            progressTrack = new Panel();
            progressTrack.BackColor = Color.FromArgb(22, 32, 54);
            progressTrack.SetBounds(40, 494, 860, 8);
            Controls.Add(progressTrack);

            progressFill = new Panel();
            progressFill.BackColor = Cyan;
            progressFill.SetBounds(0, 0, 0, 8);
            progressTrack.Controls.Add(progressFill);

            progressLabel = new Label();
            progressLabel.ForeColor = TextDim;
            progressLabel.Font = new Font("Segoe UI", 9.5f);
            progressLabel.SetBounds(40, 506, 860, 20);
            progressLabel.Text = "";
            Controls.Add(progressLabel);

            statusLabel = new Label();
            statusLabel.Text = "";
            statusLabel.ForeColor = Color.FromArgb(110, 130, 160);
            statusLabel.Font = new Font("Segoe UI", 8.5f);
            statusLabel.AutoEllipsis = true;
            statusLabel.SetBounds(40, 530, 860, 18);
            statusLabel.Text = "";
            Controls.Add(statusLabel);

            // Кнопки.
            actionButton = MakeButton("ПРОВЕРКА…", Cyan, 260, 52);
            actionButton.SetBounds(40, 566, 260, 52);
            actionButton.Enabled = false;
            actionButton.Click += async delegate { await OnActionClick(); };
            Controls.Add(actionButton);
            AcceptButton = actionButton;

            refreshButton = MakeButton("ПРОВЕРИТЬ ОБНОВЛЕНИЯ", Color.FromArgb(120, 170, 255), 280, 52);
            refreshButton.SetBounds(320, 566, 280, 52);
            refreshButton.Click += async delegate { await CheckAsync(); };
            Controls.Add(refreshButton);

            Button closeButton = MakeButton("ЗАКРЫТЬ", Color.FromArgb(200, 110, 140), 160, 52);
            closeButton.SetBounds(760, 566, 140, 52);
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            Label versionFoot = new Label();
            versionFoot.Text = "Neon Launcher 1.0  •  обновления по HTTPS с проверкой SHA-256";
            versionFoot.ForeColor = Color.FromArgb(80, 96, 124);
            versionFoot.Font = new Font("Segoe UI", 8f);
            versionFoot.SetBounds(40, 624, 500, 14);
            Controls.Add(versionFoot);

            UpdateLabels();
        }

        Button MakeLink(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = BgColor;
            b.ForeColor = Color.FromArgb(120, 160, 220);
            b.Font = new Font("Segoe UI", 9f);
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            return b;
        }

        async Task SaveScreenshotAsync(string path, int delayMs)
        {
            // Служебный режим для автотеста: даём окну отрисоваться, снимаем его и выходим.
            Text = "НЕОНОВАЯ АРЕНА — Лаунчер [autoshot]";
            await Task.Delay(Math.Max(200, delayMs));
            Refresh();
            Application.DoEvents();
            try
            {
                Rectangle r = Bounds;
                using (Bitmap bmp = new Bitmap(r.Width, r.Height))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                core.Log("Screenshot saved: " + path + " state=" + stateLabel.Text + " action=" + actionButton.Text);
            }
            catch (Exception ex)
            {
                core.Log("Screenshot failed: " + ex.Message);
            }
            Close();
        }

        void UpdateLabels()
        {
            installedVersion = core.GetInstalledVersion();
            installedLabel.Text = "Установлено: " + (installedVersion ?? "игра ещё не установлена");
            latestLabel.Text = "Последняя версия: " + (latest != null ? latest.version : "—");
        }

        void SetProgress(double frac, long bytes, long total)
        {
            int w = progressTrack.Width;
            int fill = frac < 0 ? 0 : (int)Math.Round(w * Math.Max(0.0, Math.Min(1.0, frac)));
            progressFill.Width = fill;
            if (frac < 0)
                progressLabel.Text = "Скачано " + FormatBytes(bytes);
            else
            {
                string pct = (frac * 100.0).ToString("0") + "%";
                if (total > 0) progressLabel.Text = pct + "   •   " + FormatBytes(bytes) + " из " + FormatBytes(total);
                else progressLabel.Text = pct + "   •   " + FormatBytes(bytes);
            }
        }

        static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " Б";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " КБ";
            return (bytes / 1024.0 / 1024.0).ToString("0.0") + " МБ";
        }

        void UpdateButtons()
        {
            bool running = gameProcess != null;
            try { if (running && gameProcess.HasExited) running = false; } catch { running = false; }

            if (busy)
            {
                actionButton.Enabled = false;
                return;
            }
            if (!firstCheckDone)
            {
                actionButton.Text = "ПРОВЕРКА…";
                actionButton.Enabled = false;
                return;
            }
            actionButton.Enabled = true;
            if (running)
            {
                actionButton.Text = "ИГРА ЗАПУЩЕНА";
                actionButton.ForeColor = Green;
                actionButton.Enabled = false;
                return;
            }
            if (updateAvailable && latest != null)
            {
                if (core.GetInstalledVersion() == null)
                {
                    actionButton.Text = "УСТАНОВИТЬ ИГРУ";
                    actionButton.ForeColor = Cyan;
                }
                else
                {
                    actionButton.Text = "ОБНОВИТЬ ДО " + latest.version;
                    actionButton.ForeColor = Gold;
                }
            }
            else if (core.GetInstalledVersion() != null)
            {
                actionButton.Text = serverError ? "ИГРАТЬ (СЕРВЕР НЕДОСТУПЕН)" : "ИГРАТЬ";
                actionButton.ForeColor = Green;
            }
            else if (serverError)
            {
                actionButton.Text = "ПОВТОРИТЬ ПРОВЕРКУ";
                actionButton.ForeColor = Cyan;
            }
            else
            {
                actionButton.Text = "ИГРАТЬ";
                actionButton.Enabled = false;
            }
        }

        async Task CheckAsync()
        {
            if (busy) return;
            busy = true;
            updateAvailable = false;
            serverError = false;
            progressFill.Width = 0;
            progressLabel.Text = "";
            stateLabel.Text = "Проверка обновлений…";
            stateLabel.ForeColor = TextMain;
            notesBox.Text = "Проверяем сервер обновлений…";
            UpdateButtons();
            core.Log("Check started: " + core.ManifestUrl);
            try
            {
                ManifestInfo m = await core.FetchManifestAsync();
                latest = m;
                installedVersion = core.GetInstalledVersion();
                updateAvailable = LauncherCore.IsNewer(m.version, installedVersion);
                UpdateLabels();

                if (updateAvailable)
                {
                    if (installedVersion == null)
                    {
                        stateLabel.Text = "Игра не установлена — доступна версия " + m.version;
                        stateLabel.ForeColor = Cyan;
                    }
                    else
                    {
                        stateLabel.Text = "Доступно обновление: " + installedVersion + "  →  " + m.version;
                        stateLabel.ForeColor = Gold;
                    }
                }
                else
                {
                    stateLabel.Text = "У вас последняя версия — " + installedVersion;
                    stateLabel.ForeColor = Green;
                }
                notesBox.Text = BuildNotes(m);
                statusLabel.Text = m.size > 0 ? "Размер загрузки: " + FormatBytes(m.size) : "";
                core.Log("Check ok: latest=" + m.version + " installed=" + (installedVersion ?? "-") + " update=" + updateAvailable);
            }
            catch (Exception ex)
            {
                latest = null;
                updateAvailable = false;
                serverError = true;
                installedVersion = core.GetInstalledVersion();
                UpdateLabels();
                stateLabel.Text = "Не удалось проверить обновления";
                stateLabel.ForeColor = Pink;
                notesBox.Text = "Сервер обновлений сейчас недоступен:\n\n" + ex.Message + "\n\nАдрес: " + core.ManifestUrl +
                    "\n\nПроверьте интернет-соединение и нажмите «Проверить обновления».\n" +
                    (installedVersion != null ? "\nУстановленная игра при этом остаётся на месте — её можно запустить, даже когда сервер недоступен." : "");
                statusLabel.Text = "";
                core.Log("Check failed: " + ex.Message);
            }
            busy = false;
            firstCheckDone = true;
            UpdateButtons();
            if (!updateAvailable) UpdateButtons();
        }

        string BuildNotes(ManifestInfo m)
        {
            string text = "";
            if (!string.IsNullOrEmpty(m.releasedAt)) text += "Версия " + m.version + "  •  " + m.releasedAt + "\n\n";
            else text += "Версия " + m.version + "\n\n";
            text += (m.notes ?? "").Trim();
            return text;
        }

        async Task OnActionClick()
        {
            if (busy) return;
            installedVersion = core.GetInstalledVersion();
            if (serverError)
            {
                // Сервер был недоступен: если игра установлена — запускаем её,
                // иначе пробуем проверить обновления ещё раз.
                if (installedVersion != null) LaunchGame();
                else await CheckAsync();
                return;
            }
            if (updateAvailable) await InstallAndLaunchAsync(true);
            else if (installedVersion != null) LaunchGame();
            else await CheckAsync();
        }

        async Task InstallAndLaunchAsync(bool launch)
        {
            if (busy || latest == null) return;
            busy = true;
            actionButton.Enabled = false;
            refreshButton.Enabled = false;
            stateLabel.Text = "Установка версии " + latest.version + "…";
            stateLabel.ForeColor = Cyan;
            notesBox.Text = BuildNotes(latest);
            cts = new CancellationTokenSource();
            bool ok = false;
            try
            {
                await core.InstallAsync(latest, cts.Token);
                ok = true;
            }
            catch (OperationCanceledException)
            {
                stateLabel.Text = "Загрузка отменена";
                stateLabel.ForeColor = TextDim;
                notesBox.AppendText("\n\nЗагрузка отменена. Можно повторить установку в любой момент.");
            }
            catch (Exception ex)
            {
                stateLabel.Text = "Ошибка установки";
                stateLabel.ForeColor = Pink;
                notesBox.AppendText("\n\nОШИБКА: " + ex.Message + "\n\nУстановка не применена, прежняя версия игры (если была) сохранена.");
                core.Log("Install failed: " + ex);
                MessageBox.Show(this, "Не удалось установить игру:\n\n" + ex.Message, "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            cts = null;
            busy = false;
            refreshButton.Enabled = true;
            installedVersion = core.GetInstalledVersion();
            UpdateLabels();
            if (ok)
            {
                updateAvailable = false;
                progressFill.Width = progressTrack.Width;
                stateLabel.Text = "Готово! Установлена версия " + installedVersion;
                stateLabel.ForeColor = Green;
                progressLabel.Text = "";
                UpdateButtons();
                if (launch) { await Task.Delay(350); LaunchGame(); }
            }
            else
            {
                UpdateButtons();
                if (!ok) { progressFill.Width = 0; progressLabel.Text = ""; }
            }
        }

        void LaunchGame()
        {
            try
            {
                gameProcess = core.LaunchGame();
                stateLabel.Text = "Игра запущена — приятной игры!";
                stateLabel.ForeColor = Green;
                UpdateButtons();
            }
            catch (Exception ex)
            {
                stateLabel.Text = "Не удалось запустить игру";
                stateLabel.ForeColor = Pink;
                MessageBox.Show(this, "Не удалось запустить игру:\n\n" + ex.Message, "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenFolder()
        {
            try
            {
                string dir = core.GameDir;
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void EditGameArgs()
        {
            using (Form dlg = new Form())
            {
                dlg.Text = "Настройки лаунчера";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(560, 260);
                dlg.BackColor = BgColor;
                dlg.ForeColor = TextMain;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.Font = new Font("Segoe UI", 10f);

                Label l1 = new Label();
                l1.Text = "Адрес сервера обновлений (URL файла manifest.json):";
                l1.SetBounds(16, 14, 530, 22);
                l1.ForeColor = TextDim;
                dlg.Controls.Add(l1);

                TextBox tbUrl = new TextBox();
                tbUrl.Text = core.Config.manifestUrl ?? "";
                tbUrl.SetBounds(16, 40, 528, 26);
                tbUrl.BackColor = PanelColor;
                tbUrl.ForeColor = TextMain;
                tbUrl.BorderStyle = BorderStyle.FixedSingle;
                dlg.Controls.Add(tbUrl);

                Label l2 = new Label();
                l2.Text = "Дополнительные аргументы запуска игры (например, -screen-fullscreen 0):";
                l2.SetBounds(16, 84, 530, 22);
                l2.ForeColor = TextDim;
                dlg.Controls.Add(l2);

                TextBox tb = new TextBox();
                tb.Text = core.Config.gameArgs ?? "";
                tb.SetBounds(16, 110, 528, 26);
                tb.BackColor = PanelColor;
                tb.ForeColor = TextMain;
                tb.BorderStyle = BorderStyle.FixedSingle;
                dlg.Controls.Add(tb);

                Label hint = new Label();
                hint.Text = "Сервер обновлений задаётся разработчиком; меняйте адрес только если знаете,\nоткуда получать обновления.";
                hint.ForeColor = Color.FromArgb(100, 116, 146);
                hint.Font = new Font("Segoe UI", 8.5f);
                hint.SetBounds(16, 146, 530, 34);
                dlg.Controls.Add(hint);

                Button ok = MakeButton("СОХРАНИТЬ", Cyan, 170, 40);
                ok.SetBounds(200, 200, 170, 40);
                ok.DialogResult = DialogResult.OK;
                dlg.Controls.Add(ok);
                Button cancel = MakeButton("ОТМЕНА", TextDim, 130, 40);
                cancel.SetBounds(390, 200, 130, 40);
                cancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                dlg.ShowDialog(this);
                if (dlg.DialogResult == DialogResult.OK)
                {
                    string newUrl = tbUrl.Text.Trim();
                    Uri parsed;
                    if (!string.IsNullOrEmpty(newUrl) && !Uri.TryCreate(newUrl, UriKind.Absolute, out parsed))
                    {
                        MessageBox.Show(this, "Адрес сервера обновлений должен быть полным URL, например https://…/manifest.json", "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    core.Config.manifestUrl = newUrl;
                    core.Config.gameArgs = tb.Text.Trim();
                    core.WriteConfig(core.Config);
                    core.SetManifestUrl(newUrl);
                    var ignored = CheckAsync();
                }
            }
        }

        void ShowError(string message)
        {
            stateLabel.Text = "Ошибка";
            stateLabel.ForeColor = Pink;
            MessageBox.Show(this, message, "Неоновая Арена", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
