using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace LocalTranslator;

public sealed class MainForm : Form
{
    private readonly RichTextBox _source = new();
    private readonly RichTextBox _result = new();
    private readonly ComboBox _target = new();
    private readonly ComboBox _engineType = new();
    private readonly Button _translate = new();
    private readonly Button _copy = new();
    private readonly Button _clear = new();
    private readonly Button _bookTranslate = new();
    private readonly ProgressBar _bookProgress = new();
    private readonly Label _bookProgressText = new();
    private readonly Label _status = new();
    private readonly Label _stats = new();
    private readonly Label _engineFileLamp = new();
    private readonly Label _engineLamp = new();
    private readonly Label _modelLamp = new();
    private readonly Label _diagnostics = new();
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };

    private TableLayoutPanel? _rootLayout;
    private Panel? _statusCard;

    private Process? _server;
    private CancellationTokenSource? _translationCts;
    private string? _enginePath;
    private string? _modelPath;
    private string _lastServerError = "";
    private const string BaseUrl = "http://127.0.0.1:8080";

    // 现代浅色主题色
    private static readonly Color BgApp = Color.FromArgb(248, 249, 251);
    private static readonly Color BgCard = Color.White;
    private static readonly Color BorderSubtle = Color.FromArgb(226, 230, 236);
    private static readonly Color Accent = Color.FromArgb(37, 99, 235);      // 蓝
    private static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
    private static readonly Color TextPrimary = Color.FromArgb(30, 41, 59);
    private static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);
    private static readonly Color Success = Color.FromArgb(22, 163, 74);
    private static readonly Color Warning = Color.FromArgb(202, 138, 4);
    private static readonly Color Danger = Color.FromArgb(220, 38, 38);
    private static readonly Color Neutral = Color.FromArgb(148, 163, 184);

    public MainForm()
    {
        Text = "Local Translator 0.3 — Hy-MT3";
        MinimumSize = new Size(1020, 740);
        Size = new Size(1280, 900);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        BackColor = BgApp;
        ForeColor = TextPrimary;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        BuildUi();
        ApplyDpiMetrics();

        Shown += async (_, _) => await InitializeRuntimeAsync();
        FormClosing += (_, _) => StopServer();
        DpiChanged += (_, _) => ApplyDpiMetrics();
        HandleCreated += (_, _) => ApplyDpiMetrics();
    }

    private void ApplyDpiMetrics()
    {
        if (_rootLayout is null || _rootLayout.RowStyles.Count < 6)
            return;

        float scale = DeviceDpi / 96f;
        if (scale < 1f) scale = 1f;

        _rootLayout.RowStyles[1].Height = (int)Math.Round(148 * scale);
        _rootLayout.RowStyles[4].Height = (int)Math.Round(56 * scale);
        _rootLayout.RowStyles[5].Height = (int)Math.Round(40 * scale);
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0),
            BackColor = BgApp
        };
        _rootLayout = root;

        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // 工具栏
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 148));     // 状态卡片
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));       // 原文
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));       // 译文
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));      // 底部状态
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));      // 进度条
        Controls.Add(root);

        // ================= 工具栏 =================
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 0, 0, 10),
            Margin = new Padding(0),
            BackColor = BgApp
        };

        toolbar.Controls.Add(MakeLabel("目标语言", TextSecondary));
        StyleCombo(_target, 140);
        _target.Items.AddRange(new object[] { "中文", "English", "日本語" });
        _target.SelectedIndex = 0;
        toolbar.Controls.Add(_target);

        toolbar.Controls.Add(MakeLabel("推理引擎", TextSecondary));
        StyleCombo(_engineType, 110);
        _engineType.Items.AddRange(new object[] { "CPU", "Vulkan" });
        _engineType.SelectedIndex = 0;
        _engineType.SelectedIndexChanged += async (_, _) =>
        {
            if (!IsHandleCreated || IsDisposed)
                return;

            StopEngineProcess();
            _enginePath = null;
            SetLamp(_engineFileLamp, "llama.cpp 文件", "正在查找", Warning);
            SetLamp(_engineLamp, "推理引擎", "正在切换", Warning);
            SetLamp(_modelLamp, "翻译模型", "等待加载", Neutral);
            _status.Text = $"正在切换到 {_engineType.SelectedItem} 版本……";
            await InitializeRuntimeAsync();
        };
        toolbar.Controls.Add(_engineType);

        StylePrimaryButton(_translate, "翻译  (Ctrl+Enter)", 150);
        _translate.Click += async (_, _) => await TranslateAsync();
        toolbar.Controls.Add(_translate);

        StyleSecondaryButton(_copy, "复制译文", 100);
        _copy.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_result.Text))
                Clipboard.SetText(_result.Text);
        };
        toolbar.Controls.Add(_copy);

        StyleSecondaryButton(_clear, "清空", 80);
        _clear.Click += (_, _) =>
        {
            _source.Clear();
            _result.Clear();
            _stats.Text = "";
            _status.Text = "就绪";
            ApplyPlaceholder(_source);
        };
        toolbar.Controls.Add(_clear);

        StyleSecondaryButton(_bookTranslate, "打开 TXT 并翻译整本书", 190);
        _bookTranslate.Click += async (_, _) => await TranslateTxtBookAsync();
        toolbar.Controls.Add(_bookTranslate);

        root.Controls.Add(toolbar, 0, 0);

        // ================= 运行状态卡片 =================
        _statusCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 4, 0, 12)
        };
        // 简单边框感
        _statusCard.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle);
            e.Graphics.DrawRectangle(pen, 0, 0, _statusCard.Width - 1, _statusCard.Height - 1);
        };

        var runtime = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            BackColor = BgCard
        };
        runtime.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        runtime.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var lamps = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 6),
            Margin = new Padding(0),
            BackColor = BgCard
        };

        ConfigureLamp(_engineFileLamp);
        ConfigureLamp(_engineLamp);
        ConfigureLamp(_modelLamp);

        lamps.Controls.Add(_engineFileLamp);
        lamps.Controls.Add(_engineLamp);
        lamps.Controls.Add(_modelLamp);
        runtime.Controls.Add(lamps, 0, 0);

        _diagnostics.Dock = DockStyle.Fill;
        _diagnostics.AutoSize = false;
        _diagnostics.ForeColor = TextSecondary;
        _diagnostics.Font = new Font("Segoe UI", 9F);
        _diagnostics.Padding = new Padding(2, 4, 0, 0);
        _diagnostics.Margin = new Padding(0);
        _diagnostics.TextAlign = ContentAlignment.TopLeft;
        _diagnostics.Text = "启动时自动检查引擎和模型；状态详情会显示在这里。";
        runtime.Controls.Add(_diagnostics, 0, 1);

        _statusCard.Controls.Add(runtime);
        root.Controls.Add(_statusCard, 0, 1);

        SetLamp(_engineFileLamp, "llama.cpp 文件", "尚未检查", Neutral);
        SetLamp(_engineLamp, "推理引擎", "尚未启动", Neutral);
        SetLamp(_modelLamp, "翻译模型", "尚未加载", Neutral);

        // ================= 原文 / 译文 =================
        root.Controls.Add(
            BuildTextPanel("原文（自动识别语言）", _source, "在这里输入或粘贴中文、英文或日文……"),
            0, 2);

        root.Controls.Add(
            BuildTextPanel("译文", _result, "翻译结果将显示在这里……", readOnly: true),
            0, 3);

        // ================= 底部状态栏 =================
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4, 6, 4, 2),
            Margin = new Padding(0, 6, 0, 0),
            BackColor = BgApp
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _status.Text = "正在检查本地运行环境……";
        _status.Dock = DockStyle.Fill;
        _status.AutoSize = false;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.AutoEllipsis = true;
        _status.ForeColor = TextPrimary;
        _status.Font = new Font("Segoe UI", 9.5F);
        _status.Padding = new Padding(2, 4, 8, 4);
        _status.Margin = new Padding(0);

        _stats.TextAlign = ContentAlignment.MiddleRight;
        _stats.Dock = DockStyle.Fill;
        _stats.AutoSize = false;
        _stats.ForeColor = TextSecondary;
        _stats.Font = new Font("Segoe UI", 9F);
        _stats.AutoEllipsis = true;
        _stats.Padding = new Padding(0, 4, 2, 4);
        _stats.Margin = new Padding(0);

        footer.Controls.Add(_status, 0, 0);
        footer.Controls.Add(_stats, 1, 0);
        root.Controls.Add(footer, 0, 4);

        // ================= 整本进度 =================
        var bookProgressPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4, 2, 4, 0),
            Margin = new Padding(0),
            BackColor = BgApp
        };
        bookProgressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bookProgressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _bookProgress.Dock = DockStyle.Fill;
        _bookProgress.Minimum = 0;
        _bookProgress.Maximum = 100;
        _bookProgress.Value = 0;
        _bookProgress.Height = 18;
        _bookProgress.Margin = new Padding(0, 6, 12, 4);
        _bookProgress.Style = ProgressBarStyle.Blocks;

        _bookProgressText.Text = "整本 TXT：尚未开始";
        _bookProgressText.AutoSize = true;
        _bookProgressText.ForeColor = TextSecondary;
        _bookProgressText.Font = new Font("Segoe UI", 9F);
        _bookProgressText.TextAlign = ContentAlignment.MiddleRight;
        _bookProgressText.Margin = new Padding(0, 6, 0, 0);

        bookProgressPanel.Controls.Add(_bookProgress, 0, 0);
        bookProgressPanel.Controls.Add(_bookProgressText, 1, 0);
        root.Controls.Add(bookProgressPanel, 0, 5);

        AcceptButton = _translate;
        KeyPreview = true;
        KeyDown += async (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await TranslateAsync();
            }
            if (e.KeyCode == Keys.Escape && _translationCts is not null)
            {
                _translationCts.Cancel();
                e.SuppressKeyPress = true;
            }
        };

        // 占位符
        SetupPlaceholder(_source, "在这里输入或粘贴中文、英文或日文……");
        SetupPlaceholder(_result, "翻译结果将显示在这里……", isReadOnly: true);
    }

    private static Label MakeLabel(string text, Color color)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = color,
            Font = new Font("Segoe UI", 9.5F),
            Margin = new Padding(0, 10, 6, 0)
        };
    }

    private static void StyleCombo(ComboBox box, int width)
    {
        box.DropDownStyle = ComboBoxStyle.DropDownList;
        box.Width = width;
        box.FlatStyle = FlatStyle.Flat;
        box.Font = new Font("Segoe UI", 10F);
        box.Margin = new Padding(0, 4, 14, 4);
        box.BackColor = BgCard;
        box.ForeColor = TextPrimary;
    }

    private void StylePrimaryButton(Button btn, string text, int minWidth)
    {
        btn.Text = text;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(minWidth, 36);
        btn.Padding = new Padding(14, 4, 14, 4);
        btn.Margin = new Padding(0, 2, 8, 2);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = Accent;
        btn.ForeColor = Color.White;
        btn.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btn.Cursor = Cursors.Hand;
        btn.MouseEnter += (_, _) => btn.BackColor = AccentHover;
        btn.MouseLeave += (_, _) => btn.BackColor = Accent;
    }

    private void StyleSecondaryButton(Button btn, string text, int minWidth)
    {
        btn.Text = text;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(minWidth, 36);
        btn.Padding = new Padding(12, 4, 12, 4);
        btn.Margin = new Padding(0, 2, 8, 2);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderColor = BorderSubtle;
        btn.FlatAppearance.BorderSize = 1;
        btn.BackColor = BgCard;
        btn.ForeColor = TextPrimary;
        btn.Font = new Font("Segoe UI", 9.5F);
        btn.Cursor = Cursors.Hand;
        btn.MouseEnter += (_, _) =>
        {
            btn.BackColor = Color.FromArgb(241, 245, 249);
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        };
        btn.MouseLeave += (_, _) =>
        {
            btn.BackColor = BgCard;
            btn.FlatAppearance.BorderColor = BorderSubtle;
        };
    }

    private static void ConfigureLamp(Label label)
    {
        label.AutoSize = true;
        label.Padding = new Padding(0, 4, 0, 4);
        label.Margin = new Padding(0, 4, 28, 4);
        label.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
    }

    private static void SetLamp(Label label, string name, string state, Color color)
    {
        label.Text = $"●  {name}：{state}";
        label.ForeColor = color;
    }

    private Control BuildTextPanel(string title, RichTextBox box, string placeholder, bool readOnly = false)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0, 4, 0, 6),
            Margin = new Padding(0, 2, 0, 6),
            BackColor = BgApp
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(2, 0, 0, 6)
        }, 0, 0);

        // 外层面板制造轻微卡片感
        var boxHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            Padding = new Padding(1),
            Margin = new Padding(0)
        };
        boxHost.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle);
            e.Graphics.DrawRectangle(pen, 0, 0, boxHost.Width - 1, boxHost.Height - 1);
        };

        box.Dock = DockStyle.Fill;
        box.Font = new Font("Microsoft YaHei UI", 11F);
        box.BorderStyle = BorderStyle.None;
        box.ReadOnly = readOnly;
        box.DetectUrls = false;
        box.WordWrap = true;
        box.AcceptsTab = true;
        box.BackColor = BgCard;
        box.ForeColor = TextPrimary;
        box.Padding = new Padding(8, 6, 8, 6);
        box.Text = "";
        box.Tag = placeholder;
        boxHost.Controls.Add(box);
        panel.Controls.Add(boxHost, 0, 1);

        return panel;
    }

    private void SetupPlaceholder(RichTextBox box, string placeholder, bool isReadOnly = false)
    {
        void ShowPlaceholder()
        {
            if (string.IsNullOrEmpty(box.Text) || box.ForeColor == TextSecondary)
            {
                box.Text = placeholder;
                box.ForeColor = TextSecondary;
            }
        }

        void HidePlaceholder()
        {
            if (box.ForeColor == TextSecondary)
            {
                box.Text = "";
                box.ForeColor = TextPrimary;
            }
        }

        if (!isReadOnly)
        {
            box.GotFocus += (_, _) => HidePlaceholder();
            box.LostFocus += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(box.Text))
                    ShowPlaceholder();
            };
        }

        // 初始显示
        ShowPlaceholder();
    }

    private void ApplyPlaceholder(RichTextBox box)
    {
        if (box.Tag is string placeholder)
        {
            box.Text = placeholder;
            box.ForeColor = TextSecondary;
        }
    }

    private string GetSourceText()
    {
        if (_source.ForeColor == TextSecondary)
            return "";
        return _source.Text.Trim();
    }

    private void SafeUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
            BeginInvoke(action);
        else
            action();
    }

    private async Task InitializeRuntimeAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            await EnsureServerAsync(cts.Token);
            _status.Text = "本地引擎和模型已就绪，可以开始翻译。";
        }
        catch (Exception ex)
        {
            _status.Text = "运行环境未就绪：" + ex.Message;
            _diagnostics.Text = "诊断信息：" + ex.Message +
                (string.IsNullOrWhiteSpace(_lastServerError) ? "" : "\r\n引擎日志：" + _lastServerError);
        }
    }

    private async Task TranslateAsync()
    {
        if (_translationCts is not null)
        {
            _translationCts.Cancel();
            return;
        }

        var source = GetSourceText();
        if (source.Length == 0)
        {
            _status.Text = "请先输入原文。";
            return;
        }

        if (source.Length > 3500)
        {
            _status.Text = "单次测试建议不超过 3,500 个字符；长文请使用整本 TXT 翻译。";
            return;
        }

        SetBusy(true);
        _result.Clear();
        _result.ForeColor = TextPrimary;
        _translationCts = new CancellationTokenSource();
        var sw = Stopwatch.StartNew();

        _bookProgress.Style = ProgressBarStyle.Marquee;
        _bookProgress.MarqueeAnimationSpeed = 25;
        _bookProgressText.Text = "正在准备翻译……";
        _status.Text = "正在启动模型或准备请求……";

        try
        {
            await EnsureServerAsync(_translationCts.Token);

            string target = _target.SelectedItem?.ToString() switch
            {
                "English" => "英语",
                "日本語" => "日语",
                _ => "中文"
            };

            string translated = await TranslateChunkAsync(
                source, target, _translationCts.Token, isBookMode: false);

            _result.Text = translated.Trim();
            _result.ForeColor = TextPrimary;
            sw.Stop();
            _bookProgressText.Text = "单段翻译完成";
            _stats.Text = $"原文 {source.Length:N0} 字符 · 译文 {translated.Length:N0} 字 · 耗时 {sw.Elapsed.TotalSeconds:F1} 秒";
            _status.Text = "翻译完成";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "已取消。";
            _bookProgressText.Text = "翻译已取消";
        }
        catch (Exception ex)
        {
            _status.Text = "错误：" + ex.Message;
            _diagnostics.Text = "诊断信息：" + ex.Message;
        }
        finally
        {
            sw.Stop();
            _translationCts?.Dispose();
            _translationCts = null;
            _bookProgress.Style = ProgressBarStyle.Blocks;
            _bookProgress.MarqueeAnimationSpeed = 0;
            SetBusy(false);
        }
    }

    private async Task TranslateTxtBookAsync()
    {
        if (_translationCts is not null)
        {
            _translationCts.Cancel();
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "选择要翻译的 TXT 文件",
            Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        string inputPath = dialog.FileName;
        string outputPath = Path.Combine(
            Path.GetDirectoryName(inputPath)!,
            Path.GetFileNameWithoutExtension(inputPath) + "_译文.txt");

        string fullText;
        try
        {
            using var reader = new StreamReader(inputPath, System.Text.Encoding.UTF8, true);
            fullText = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "读取 TXT 文件失败：\r\n" + ex.Message,
                "文件读取错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (string.IsNullOrWhiteSpace(fullText))
        {
            MessageBox.Show(this, "这个 TXT 文件没有可翻译的内容。", "提示",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        List<string> chunks = SplitTextForTranslation(fullText, 2600);
        string target = _target.SelectedItem?.ToString() switch
        {
            "English" => "英语",
            "日本語" => "日语",
            _ => "中文"
        };

        var answer = MessageBox.Show(
            this,
            $"文件：{Path.GetFileName(inputPath)}\r\n字符数：{fullText.Length:N0}\r\n分块数：{chunks.Count:N0}\r\n\r\n译文保存位置：\r\n{outputPath}\r\n\r\n若同名译文已存在，将覆盖。继续吗？",
            "整本 TXT 翻译",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (answer != DialogResult.Yes)
            return;

        SetBusy(true);
        _translationCts = new CancellationTokenSource();
        _bookProgress.Minimum = 0;
        _bookProgress.Maximum = Math.Max(1, chunks.Count);
        _bookProgress.Value = 0;
        _bookProgressText.Text = $"0 / {chunks.Count:N0}";
        _result.Clear();
        _result.ForeColor = TextPrimary;
        _status.Text = "正在翻译整本 TXT……";
        _diagnostics.Text = $"原文件：{inputPath}\r\n译文文件：{outputPath}";

        int completed = 0;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await using var output = new FileStream(
                outputPath, FileMode.Create, FileAccess.Write, FileShare.Read,
                64 * 1024, useAsync: true);
            await using var writer = new StreamWriter(output, new System.Text.UTF8Encoding(true));

            foreach (string chunk in chunks)
            {
                _translationCts.Token.ThrowIfCancellationRequested();

                _bookProgress.Style = ProgressBarStyle.Marquee;
                _bookProgress.MarqueeAnimationSpeed = 25;
                _bookProgressText.Text = $"第 {completed + 1:N0}/{chunks.Count:N0} 段：等待模型输出";
                _status.Text = $"正在翻译第 {completed + 1:N0}/{chunks.Count:N0} 段……";

                string translated = await TranslateChunkAsync(
                    chunk, target, _translationCts.Token, isBookMode: true);

                await writer.WriteAsync(translated);
                await writer.FlushAsync(_translationCts.Token);

                completed++;
                _bookProgress.Style = ProgressBarStyle.Blocks;
                _bookProgress.MarqueeAnimationSpeed = 0;
                _bookProgress.Value = completed;
                _bookProgressText.Text = $"{completed:N0}/{chunks.Count:N0}（{completed * 100 / chunks.Count}%）";
                _status.Text = $"整本翻译中：已完成 {completed:N0}/{chunks.Count:N0} 段";
                _stats.Text = $"已完成 {completed * 100 / chunks.Count}%";
                _result.Text = $"整本翻译进行中……\r\n已完成 {completed:N0}/{chunks.Count:N0} 段。\r\n译文持续写入：{outputPath}\r\n\r\n最近完成的片段：\r\n{translated}";
            }

            stopwatch.Stop();
            _bookProgressText.Text = $"完成：{chunks.Count:N0} / {chunks.Count:N0}";
            _status.Text = "整本 TXT 翻译完成。";
            _result.Text = $"整本 TXT 翻译完成！\r\n译文文件：{outputPath}";
            _stats.Text = $"共 {chunks.Count:N0} 段 · 耗时 {stopwatch.Elapsed.TotalMinutes:F1} 分钟";
            MessageBox.Show(this, $"翻译完成！\r\n译文已保存到：\r\n{outputPath}",
                "翻译完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _status.Text = "整本 TXT 翻译已取消；已完成的部分保留在译文文件中。";
            _bookProgressText.Text += "（已取消）";
        }
        catch (Exception ex)
        {
            _status.Text = "整本 TXT 翻译失败：" + ex.Message;
            _diagnostics.Text = "诊断信息：" + ex.Message;
            MessageBox.Show(this,
                $"翻译失败：\r\n{ex.Message}\r\n已完成部分（如果有）保留在译文文件中。",
                "翻译失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _translationCts?.Dispose();
            _translationCts = null;
            _bookProgress.Style = ProgressBarStyle.Blocks;
            _bookProgress.MarqueeAnimationSpeed = 0;
            SetBusy(false);
        }
    }

    private async Task<string> TranslateChunkAsync(string source, string target, CancellationToken ct, bool isBookMode)
    {
        string prompt =
            $"将以下文本翻译为{target}。保持原文段落结构、人物名称和专有名词一致。" +
            "只输出译文，不要解释，不要添加开头或结尾说明：\n\n" + source;

        var body = new
        {
            messages = new[] { new { role = "user", content = prompt } },
            temperature = 0.7,
            top_p = 0.6,
            top_k = 20,
            repeat_penalty = 1.05,
            max_tokens = 4096,
            stream = true
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post, BaseUrl + "/v1/chat/completions")
        {
            Content = JsonContent.Create(body)
        };

        var stopwatch = Stopwatch.StartNew();
        var translated = new System.Text.StringBuilder();
        int currentChunk = _bookProgress.Value + 1;

        using var uiTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        uiTimer.Tick += (_, _) =>
        {
            SafeUi(() =>
            {
                _bookProgressText.Text =
                    $"第 {currentChunk:N0} 段：已生成 {translated.Length:N0} 字 · {stopwatch.Elapsed.TotalSeconds:F0} 秒";
                _status.Text =
                    translated.Length == 0
                        ? $"模型正在处理……等待首个译文字符，已耗时 {stopwatch.Elapsed.TotalSeconds:F0} 秒"
                        : $"模型正在生成译文……已接收 {translated.Length:N0} 字，耗时 {stopwatch.Elapsed.TotalSeconds:F0} 秒";
            });
        };
        uiTimer.Start();

        using var response = await _http.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode)
        {
            string errorBody = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"llama.cpp 返回 {(int)response.StatusCode}：{errorBody}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (true)
        {
            string? line = await reader.ReadLineAsync(ct);
            if (line is null)
                break;

            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                continue;

            string data = line.Substring(5).Trim();
            if (data.Length == 0)
                continue;

            if (data == "[DONE]")
                break;

            using var doc = JsonDocument.Parse(data);
            if (!doc.RootElement.TryGetProperty("choices", out var choices) ||
                choices.GetArrayLength() == 0)
                continue;

            var choice = choices[0];
            if (!choice.TryGetProperty("delta", out var delta) ||
                !delta.TryGetProperty("content", out var contentElement))
                continue;

            string piece = contentElement.GetString() ?? "";
            if (piece.Length == 0)
                continue;

            translated.Append(piece);

            string preview = translated.Length > 700
                ? translated.ToString(translated.Length - 700, 700)
                : translated.ToString();

            SafeUi(() =>
            {
                _bookProgressText.Text =
                    $"第 {currentChunk:N0} 段：已生成 {translated.Length:N0} 字";
                _status.Text =
                    $"模型正在生成译文……已接收 {translated.Length:N0} 字，耗时 {stopwatch.Elapsed.TotalSeconds:F0} 秒";

                if (isBookMode)
                {
                    _result.Text =
                        $"整本翻译进行中……\r\n" +
                        $"当前块已生成 {translated.Length:N0} 字，耗时 {stopwatch.Elapsed.TotalSeconds:F0} 秒。\r\n" +
                        $"译文会在当前块完成后写入文件。\r\n\r\n" +
                        $"当前译文预览：\r\n{preview}";
                }
                else
                {
                    // 单段翻译实时流式显示
                    _result.Text = translated.ToString();
                    _result.SelectionStart = _result.TextLength;
                    _result.ScrollToCaret();
                }
            });
        }

        uiTimer.Stop();
        stopwatch.Stop();

        string result = translated.ToString().Trim();
        if (result.Length == 0)
            throw new InvalidOperationException("模型没有返回译文。请检查 llama-server 日志和模型状态。");

        return result;
    }

    private static List<string> SplitTextForTranslation(string text, int maxChars)
    {
        var chunks = new List<string>();
        var current = new System.Text.StringBuilder();

        string[] paragraphs = System.Text.RegularExpressions.Regex.Split(text, @"(?<=\n)");
        foreach (string paragraph in paragraphs)
        {
            if (paragraph.Length == 0)
                continue;

            if (paragraph.Length > maxChars)
            {
                if (current.Length > 0)
                {
                    chunks.Add(current.ToString());
                    current.Clear();
                }

                int offset = 0;
                while (offset < paragraph.Length)
                {
                    int length = Math.Min(maxChars, paragraph.Length - offset);
                    if (offset + length < paragraph.Length &&
                        char.IsHighSurrogate(paragraph[offset + length - 1]) &&
                        char.IsLowSurrogate(paragraph[offset + length]))
                        length--;
                    chunks.Add(paragraph.Substring(offset, length));
                    offset += length;
                }
                continue;
            }

            if (current.Length + paragraph.Length > maxChars && current.Length > 0)
            {
                chunks.Add(current.ToString());
                current.Clear();
            }
            current.Append(paragraph);
        }

        if (current.Length > 0)
            chunks.Add(current.ToString());

        return chunks;
    }

    private async Task EnsureServerAsync(CancellationToken ct)
    {
        DiscoverFiles();

        if (_enginePath is null)
        {
            SetLamp(_engineFileLamp, "llama.cpp 文件", "未找到 llama-server.exe", Danger);
            SetLamp(_engineLamp, "推理引擎", "未启动", Danger);
            SetLamp(_modelLamp, "翻译模型", "未确认", Neutral);
            throw new FileNotFoundException(
                $"找不到所选的 {(_engineType.SelectedItem?.ToString() ?? "CPU")} 版本 llama-server.exe。请将对应的 llama.cpp 发行包解压到 engine\\{((_engineType.SelectedItem?.ToString() ?? "CPU").ToLowerInvariant())} 文件夹。");
        }
        SetLamp(_engineFileLamp, "llama.cpp 文件", "已找到", Success);

        if (_modelPath is null)
        {
            SetLamp(_modelLamp, "翻译模型", "未找到 GGUF", Danger);
            SetLamp(_engineLamp, "推理引擎", "等待模型文件", Neutral);
            throw new FileNotFoundException(
                "没有找到 GGUF 模型。请将 Hy-MT3-1.8B-Q8_0.gguf 放入 models 文件夹，或放在程序根目录。");
        }
        SetLamp(_modelLamp, "翻译模型", "已找到文件", Warning);

        var healthState = await ProbeHealthAsync(ct);
        if (healthState == HttpStatusCode.OK)
        {
            SetLamp(_engineLamp, "推理引擎", "运行中", Success);
            SetLamp(_modelLamp, "翻译模型", "已加载", Success);
            _diagnostics.Text = $"引擎：{_enginePath}\r\n模型：{_modelPath}";
            return;
        }

        if (healthState is not null)
        {
            SetLamp(_engineLamp, "推理引擎", "运行中，等待模型", Success);
            SetLamp(_modelLamp, "翻译模型", "正在加载", Warning);
            await WaitForHealthyServerAsync(ct);
            return;
        }

        SetLamp(_engineLamp, "推理引擎", "正在启动", Warning);
        SetLamp(_modelLamp, "翻译模型", "正在加载", Warning);

        var psi = new ProcessStartInfo(_enginePath)
        {
            WorkingDirectory = Path.GetDirectoryName(_enginePath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        psi.ArgumentList.Add("--model");
        psi.ArgumentList.Add(_modelPath);
        psi.ArgumentList.Add("--host");
        psi.ArgumentList.Add("127.0.0.1");
        psi.ArgumentList.Add("--port");
        psi.ArgumentList.Add("8080");
        psi.ArgumentList.Add("--ctx-size");
        psi.ArgumentList.Add("8192");
        psi.ArgumentList.Add("--n-gpu-layers");
        psi.ArgumentList.Add(
            string.Equals(_engineType.SelectedItem?.ToString(), "Vulkan", StringComparison.OrdinalIgnoreCase)
                ? "99"
                : "0");
        psi.ArgumentList.Add("--jinja");

        _server = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 llama-server.exe");
        _server.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                _lastServerError = e.Data;
        };
        _server.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                _lastServerError = e.Data;
        };
        _server.BeginErrorReadLine();
        _server.BeginOutputReadLine();

        SetLamp(_engineLamp, "推理引擎", "进程已启动", Warning);
        await WaitForHealthyServerAsync(ct);
    }

    private void DiscoverFiles()
    {
        string root = AppContext.BaseDirectory;
        string engineFolder = Path.Combine(root, "engine");
        string selectedEngine = _engineType.SelectedItem?.ToString() ?? "CPU";
        string selectedFolder = Path.Combine(
            engineFolder,
            selectedEngine.Equals("Vulkan", StringComparison.OrdinalIgnoreCase) ? "vulkan" : "cpu");

        _enginePath = Directory.Exists(selectedFolder)
            ? Directory.GetFiles(selectedFolder, "llama-server.exe", SearchOption.AllDirectories).FirstOrDefault()
            : null;

        if (_enginePath is null &&
            selectedEngine.Equals("CPU", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Path.Combine(engineFolder, "llama-server.exe")))
        {
            _enginePath = Path.Combine(engineFolder, "llama-server.exe");
        }

        string modelsFolder = Path.Combine(root, "models");
        var models = new List<string>();

        if (Directory.Exists(modelsFolder))
            models.AddRange(Directory.GetFiles(modelsFolder, "*.gguf", SearchOption.TopDirectoryOnly));

        models.AddRange(Directory.GetFiles(root, "*.gguf", SearchOption.TopDirectoryOnly));
        models = models.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (models.Count > 1)
        {
            throw new InvalidOperationException(
                "检测到多个 GGUF 模型。为避免误加载，请暂时只保留一个模型文件。找到：" +
                string.Join("、", models.Select(Path.GetFileName)));
        }

        _modelPath = models.SingleOrDefault();
    }

    private async Task<HttpStatusCode?> ProbeHealthAsync(CancellationToken ct)
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try
        {
            using var response = await probe.GetAsync(BaseUrl + "/health", ct);
            return response.StatusCode;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task WaitForHealthyServerAsync(CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddMinutes(5);

        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();

            if (_server is { HasExited: true })
            {
                SetLamp(_engineLamp, "推理引擎", "启动失败", Danger);
                SetLamp(_modelLamp, "翻译模型", "加载失败", Danger);
                throw new InvalidOperationException(
                    "llama-server 已退出，退出代码：" + _server.ExitCode);
            }

            var state = await ProbeHealthAsync(ct);
            if (state == HttpStatusCode.OK)
            {
                SetLamp(_engineLamp, "推理引擎", "运行中", Success);
                SetLamp(_modelLamp, "翻译模型", "已加载", Success);
                _diagnostics.Text = $"引擎：{_enginePath}\r\n模型：{_modelPath}";
                return;
            }

            if (state is not null)
                SetLamp(_engineLamp, "推理引擎", "运行中", Success);

            await Task.Delay(700, ct);
        }

        SetLamp(_modelLamp, "翻译模型", "加载超时", Danger);
        throw new TimeoutException(
            "模型加载超过 5 分钟。请检查模型文件、内存和 llama.cpp 版本。" +
            (string.IsNullOrWhiteSpace(_lastServerError) ? "" : " 引擎日志：" + _lastServerError));
    }

    private void SetBusy(bool busy)
    {
        _translate.Text = busy ? "取消翻译" : "翻译  (Ctrl+Enter)";
        _copy.Enabled = !busy;
        _clear.Enabled = !busy;
        _target.Enabled = !busy;
        _engineType.Enabled = !busy;
        _bookTranslate.Enabled = true;
        _bookTranslate.Text = busy ? "取消整本翻译" : "打开 TXT 并翻译整本书";
        _source.ReadOnly = busy;

        if (busy)
            _status.Text = "正在启动模型或翻译，请稍候……（Esc 可取消等待）";
    }

    private void StopEngineProcess()
    {
        try
        {
            if (_server is { HasExited: false })
            {
                _server.Kill(entireProcessTree: true);
                _server.WaitForExit(1500);
            }
        }
        catch
        {
        }

        _server?.Dispose();
        _server = null;
    }

    private void StopServer()
    {
        StopEngineProcess();
        _http.Dispose();
    }
}
