using FormButton = System.Windows.Forms.Button;

namespace PadPilot;

internal sealed class SettingsWindow : Form
{
    private static readonly Color Ink = Color.FromArgb(18, 36, 53);
    private static readonly Color Muted = Color.FromArgb(66, 85, 101);
    private static readonly Color Surface = Color.FromArgb(240, 245, 249);
    private static readonly Color Accent = Color.FromArgb(13, 92, 105);
    private readonly Label status = new() { AutoSize = true, ForeColor = Color.White };
    private readonly FormButton pauseButton;
    private readonly NumericUpDown pointer = Number(300, 3000, 50);
    private readonly NumericUpDown scroll = Number(3, 32, 1);
    private readonly NumericUpDown deadzone = Number(10, 45, 1);
    private readonly CheckBox fullscreen = new() { Text = "전체 화면에서 자동 일시정지", AutoSize = true };
    private readonly CheckBox startup = new() { Text = "Windows 로그인 시 실행", AutoSize = true };
    private readonly Dictionary<PadPilot.Button, ComboBox> bindings = [];
    private bool dirty;
    private bool loading;

    public SettingsWindow(Settings settings, Icon icon, Action toggle, Action<Settings> save)
    {
        Text = "PadPilot";
        Icon = icon;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 666);
        MinimumSize = new Size(570, 500);
        Font = new Font("맑은 고딕", 10F);
        ForeColor = Ink;
        BackColor = Surface;
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = Grid(1);
        root.Dock = DockStyle.Fill;
        root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(root);

        var header = Grid(2);
        header.BackColor = Ink;
        header.Padding = new Padding(22, 11, 22, 12);
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        var title = Heading("PadPilot", 24);
        title.ForeColor = Color.White;
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(status, 0, 1);
        pauseButton = Command("일시정지", toggle, primary: true);
        pauseButton.Anchor = AnchorStyles.Right;
        header.Controls.Add(pauseButton, 1, 0);
        header.SetRowSpan(pauseButton, 2);
        root.Controls.Add(header, 0, 0);

        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        root.Controls.Add(viewport, 0, 1);
        var content = Grid(1);
        content.Dock = DockStyle.Top;
        content.Padding = new Padding(22, 12, 22, 12);
        viewport.Controls.Add(content);

        content.Controls.Add(Heading("스틱 동작"));
        var tuning = Grid(4);
        tuning.ColumnStyles.Add(new(SizeType.Percent, 50));
        tuning.ColumnStyles.Add(new(SizeType.AutoSize));
        tuning.ColumnStyles.Add(new(SizeType.Percent, 50));
        tuning.ColumnStyles.Add(new(SizeType.AutoSize));
        tuning.Controls.Add(Field("왼쪽 스틱 · 커서 속도 (px/s)"), 0, 0);
        tuning.Controls.Add(pointer, 1, 0);
        tuning.Controls.Add(Field("오른쪽 스틱 · 스크롤 속도"), 2, 0);
        tuning.Controls.Add(scroll, 3, 0);
        tuning.Controls.Add(Field("스틱 데드존 (%)"), 0, 1);
        tuning.Controls.Add(deadzone, 1, 1);
        content.Controls.Add(tuning);

        content.Controls.Add(Heading("버튼 할당"));
        var mapping = Grid(4);
        mapping.ColumnStyles.Add(new(SizeType.AutoSize));
        mapping.ColumnStyles.Add(new(SizeType.Percent, 50));
        mapping.ColumnStyles.Add(new(SizeType.AutoSize));
        mapping.ColumnStyles.Add(new(SizeType.Percent, 50));
        for (var index = 0; index < Settings.Mappings.Length; index++)
        {
            var entry = Settings.Mappings[index];
            var combo = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = $"{entry.Label} 동작",
                Margin = new Padding(3, 3, 12, 3)
            };
            combo.Items.AddRange(Enum.GetValues<ActionKey>().Select(action => new ActionOption(action, ActionName(action))).ToArray());
            bindings.Add(entry.Button, combo);
            var column = index % 2 * 2;
            mapping.Controls.Add(Field(entry.Label), column, index / 2);
            mapping.Controls.Add(combo, column + 1, index / 2);
            combo.SelectedIndexChanged += (_, _) => MarkDirty();
        }
        content.Controls.Add(mapping);

        var options = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 8, 0, 0) };
        options.Controls.AddRange([fullscreen, startup]);
        content.Controls.Add(options);
        var hint = Field("두 스틱을 동시에 눌러 제어를 일시정지하거나 다시 시작할 수 있습니다.");
        hint.ForeColor = Muted;
        content.Controls.Add(hint);

        var footer = Grid(2);
        footer.BackColor = Color.White;
        footer.Padding = new Padding(22, 7, 22, 7);
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        var reset = Command("기본값", () => { Fill(new Settings()); MarkDirty(); });
        reset.Anchor = AnchorStyles.Left;
        footer.Controls.Add(reset, 0, 0);
        var apply = Command("저장", () =>
        {
            if (!dirty)
                return;
            try
            {
                save(Read());
                dirty = false;
                Text = "PadPilot";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                MessageBox.Show(this, $"설정을 저장할 수 없습니다.\n{error.Message}", "PadPilot", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }, primary: true);
        footer.Controls.Add(apply, 1, 0);
        root.Controls.Add(footer, 0, 2);

        pointer.AccessibleName = "커서 속도";
        scroll.AccessibleName = "스크롤 속도";
        deadzone.AccessibleName = "데드존";
        foreach (var number in new[] { pointer, scroll, deadzone })
            number.ValueChanged += (_, _) => MarkDirty();
        fullscreen.CheckedChanged += (_, _) => MarkDirty();
        startup.CheckedChanged += (_, _) => MarkDirty();
        Fill(settings);
    }

    public void DisplayStatus(string message, bool paused)
    {
        status.Text = message;
        pauseButton.Text = paused ? "제어 켜기" : "일시정지";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    private Settings Read() => new()
    {
        PointerSpeed = (int)pointer.Value,
        ScrollSpeed = (int)scroll.Value,
        Deadzone = (int)deadzone.Value,
        PauseInFullscreen = fullscreen.Checked,
        StartWithWindows = startup.Checked,
        Bindings = bindings.ToDictionary(pair => pair.Key, pair => ((ActionOption)pair.Value.SelectedItem!).Action)
    };

    private void Fill(Settings settings)
    {
        loading = true;
        pointer.Value = settings.PointerSpeed;
        scroll.Value = settings.ScrollSpeed;
        deadzone.Value = settings.Deadzone;
        fullscreen.Checked = settings.PauseInFullscreen;
        startup.Checked = settings.StartWithWindows;
        foreach (var mapping in Settings.Mappings)
            bindings[mapping.Button].SelectedIndex = (int)settings.Binding(mapping);
        loading = false;
    }

    private void MarkDirty()
    {
        if (loading)
            return;
        dirty = true;
        Text = "PadPilot · 저장되지 않은 변경";
    }

    private static TableLayoutPanel Grid(int columns) => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = columns,
        Dock = DockStyle.Fill, Margin = Padding.Empty
    };

    private static Label Field(string text) => new()
    {
        Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 6, 5)
    };

    private static Label Heading(string text, float size = 12F) => new()
    {
        Text = text, AutoSize = true, Font = new Font("맑은 고딕", size, FontStyle.Bold),
        Margin = new Padding(0, 5, 0, 6)
    };

    private static NumericUpDown Number(int minimum, int maximum, int increment) => new()
    {
        Minimum = minimum, Maximum = maximum, Increment = increment, Width = 74, TextAlign = HorizontalAlignment.Right
    };

    private static FormButton Command(string name, Action action, bool primary = false)
    {
        var button = new FormButton { Text = name, AutoSize = true, MinimumSize = new Size(100, 36) };
        if (primary)
        {
            button.BackColor = Accent;
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
        }
        button.Click += (_, _) => action();
        return button;
    }

    private static string ActionName(ActionKey action) => action switch
    {
        ActionKey.None => "사용 안 함",
        ActionKey.LeftClick => "왼쪽 클릭",
        ActionKey.RightClick => "오른쪽 클릭",
        ActionKey.MiddleClick => "휠 클릭",
        ActionKey.Up => "방향키 ↑",
        ActionKey.Down => "방향키 ↓",
        ActionKey.Left => "방향키 ←",
        ActionKey.Right => "방향키 →",
        ActionKey.VolumeUp => "볼륨 높이기",
        ActionKey.VolumeDown => "볼륨 낮추기",
        ActionKey.Mute => "음소거",
        ActionKey.PlayPause => "재생 / 일시정지",
        ActionKey.PreviousTrack => "이전 트랙",
        ActionKey.NextTrack => "다음 트랙",
        ActionKey.OnScreenKeyboard => "화상 키보드 열기",
        _ => action.ToString()
    };

    private sealed record ActionOption(ActionKey Action, string Label)
    {
        public override string ToString() => Label;
    }
}
