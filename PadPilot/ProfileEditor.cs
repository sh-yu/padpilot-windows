using FormButton = System.Windows.Forms.Button;
using static PadPilot.SettingsWindow;

namespace PadPilot;

internal sealed class ProfileEditor : TabControl
{
    private const int ActionColumn = 1;
    private const int ModeColumn = 2;
    private const int LongColumn = 3;
    private readonly DataGridView mapping = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.CellSelect, BorderStyle = BorderStyle.None,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, EnableHeadersVisualStyles = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
        EditMode = DataGridViewEditMode.EditOnEnter
    };
    private readonly NumericUpDown longPress = Number("길게 누르기 기준", 180, 1200, 10);
    private readonly NumericUpDown repeatDelay = Number("반복 시작 지연", 100, 1500, 10);
    private readonly NumericUpDown repeatInterval = Number("반복 간격", 70, 1000, 10);
    private readonly NumericUpDown pointerSpeed = Number("커서 속도", 300, 3600, 50);
    private readonly NumericUpDown scrollSpeed = Number("스크롤 속도", 2, 40, 1);
    private readonly NumericUpDown pointerDeadzone = Number("왼쪽 스틱 데드존", 5, 55, 1);
    private readonly NumericUpDown scrollDeadzone = Number("오른쪽 스틱 데드존", 5, 55, 1);
    private readonly NumericUpDown precision = Number("정밀 이동 속도", 10, 100, 5);
    private readonly NumericUpDown trigger = Number("트리거 작동점", 10, 240, 5);
    private readonly ComboBox pointerCurve = CurvePicker("커서 반응 곡선");
    private readonly ComboBox scrollCurve = CurvePicker("스크롤 반응 곡선");
    private readonly CheckBox invertPointer = Flag("위아래 방향 반전");
    private readonly CheckBox invertScroll = Flag("위아래 스크롤 반전");
    private readonly CheckBox horizontal = Flag("좌우 스크롤 사용");
    private readonly CheckBox fine = Flag("작은 단위로 부드럽게 스크롤");
    private readonly CheckBox fullscreen = Flag("전체 화면에서 제어 일시정지");
    private readonly CheckBox outputs = Flag("이 프로필에서 Windows 제어");
    private readonly TextBox profileName = new() { MaxLength = 40, Dock = DockStyle.Top, AccessibleName = "프로필 이름" };
    private readonly TextBox applications = new()
    {
        Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Height = 108, Dock = DockStyle.Top,
        AccessibleName = "자동으로 전환할 실행 파일 이름"
    };
    private readonly FormButton makeDefault;
    private readonly FormButton restoreRecommended;
    private readonly Label lastAutoSwitch = Note("아직 자동 전환한 앱이 없습니다.");
    private readonly TabPage appTab = Page("앱 연결");
    private readonly TabPage testTab = Page("입력 테스트");
    private readonly Label rawButtons = Note("게임패드 연결을 기다리는 중입니다.");
    private readonly ProgressBar[] meters = Enumerable.Range(0, 6)
        .Select(_ => new ProgressBar { Dock = DockStyle.Fill, Maximum = 100, Height = 16 }).ToArray();
    private readonly Label[] values = Enumerable.Range(0, 6).Select(_ => Note("0")).ToArray();
    private bool loading;

    public event Action? Changed;
    public event Action? SetDefault;
    public event Action? RestoreRecommended;
    public event Action? TestKeyboard;

    public ProfileEditor()
    {
        Dock = DockStyle.Fill;
        Margin = System.Windows.Forms.Padding.Empty;
        AccessibleName = "프로필 편집";
        DrawMode = TabDrawMode.OwnerDrawFixed;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(126, 37);
        DrawItem += DrawTab;
        restoreRecommended = Command("추천 버튼 적용", () => RestoreRecommended?.Invoke());
        restoreRecommended.Anchor = AnchorStyles.Right;
        makeDefault = Command("기본 프로필로 지정", () => SetDefault?.Invoke());
        makeDefault.Margin = new Padding(0, 12, 0, 7);
        makeDefault.Anchor = AnchorStyles.Left;

        var buttonsTab = Page("버튼");
        var stickTab = Page("스틱 · 트리거");
        TabPages.AddRange([buttonsTab, stickTab, appTab, testTab]);
        BuildButtons(buttonsTab);
        BuildStick(stickTab);
        BuildApplications();
        BuildTest();

        foreach (var number in new[] { longPress, repeatDelay, repeatInterval, pointerSpeed, scrollSpeed,
                     pointerDeadzone, scrollDeadzone, precision, trigger })
            number.ValueChanged += (_, _) => NotifyChanged();
        foreach (var flag in new[] { invertPointer, invertScroll, horizontal, fine, fullscreen, outputs })
            flag.CheckedChanged += (_, _) => NotifyChanged();
        foreach (var curve in new[] { pointerCurve, scrollCurve })
            curve.SelectedIndexChanged += (_, _) => NotifyChanged();
        profileName.TextChanged += (_, _) => NotifyChanged();
        applications.TextChanged += (_, _) => NotifyChanged();
    }

    public bool IsTesting => SelectedTab == testTab;

    public void OpenApplications() => SelectedTab = appTab;

    public void DisplayAutoSwitch(string executable, string profile) =>
        lastAutoSwitch.Text = $"최근 자동 전환   {executable} → {profile}";

    public void LoadProfile(Profile profile, bool isDefault)
    {
        loading = true;
        restoreRecommended.Visible = profile.Id == Profile.WebId || profile.Id == Profile.DesktopId;
        mapping.CancelEdit();
        for (var index = 0; index < Profile.Mappings.Length; index++)
        {
            var binding = profile.BindingFor(Profile.Mappings[index]);
            var row = mapping.Rows[index];
            row.Cells[ActionColumn].Value = binding.Action;
            row.Cells[ModeColumn].Value = binding.Mode;
            row.Cells[LongColumn].Value = binding.LongAction;
            UpdateMode(row);
        }

        profileName.Text = profile.Name;
        applications.Lines = profile.Applications;
        makeDefault.Enabled = !isDefault;
        makeDefault.Text = isDefault ? "현재 기본 프로필" : "기본 프로필로 지정";
        outputs.Checked = profile.OutputsEnabled;
        fullscreen.Checked = profile.PauseInFullscreen;
        longPress.Value = profile.LongPressMs;
        repeatDelay.Value = profile.RepeatDelayMs;
        repeatInterval.Value = profile.RepeatIntervalMs;
        pointerSpeed.Value = profile.PointerSpeed;
        scrollSpeed.Value = profile.ScrollSpeed;
        pointerDeadzone.Value = profile.PointerDeadzone;
        scrollDeadzone.Value = profile.ScrollDeadzone;
        precision.Value = profile.PrecisionPercent;
        trigger.Value = profile.TriggerThreshold;
        pointerCurve.SelectedIndex = (int)profile.PointerCurve;
        scrollCurve.SelectedIndex = (int)profile.ScrollCurve;
        invertPointer.Checked = profile.InvertPointerY;
        invertScroll.Checked = profile.InvertScrollY;
        horizontal.Checked = profile.HorizontalScroll;
        fine.Checked = profile.FineScroll;
        loading = false;
    }

    public Profile Read(Guid id)
    {
        mapping.EndEdit();
        var bindings = new Dictionary<Button, Binding>();
        for (var index = 0; index < Profile.Mappings.Length; index++)
        {
            var row = mapping.Rows[index];
            var action = (ActionKey)row.Cells[ActionColumn].Value!;
            var mode = (ButtonMode)row.Cells[ModeColumn].Value!;
            var longAction = (ActionKey)row.Cells[LongColumn].Value!;
            bindings.Add(Profile.Mappings[index].Button, new(action, mode, longAction));
        }

        return new Profile
        {
            Id = id,
            Name = profileName.Text,
            Applications = applications.Lines.Select(line => line.Trim()).Where(line => line.Length != 0).ToArray(),
            OutputsEnabled = outputs.Checked,
            PauseInFullscreen = fullscreen.Checked,
            LongPressMs = (int)longPress.Value,
            RepeatDelayMs = (int)repeatDelay.Value,
            RepeatIntervalMs = (int)repeatInterval.Value,
            PointerSpeed = (int)pointerSpeed.Value,
            ScrollSpeed = (int)scrollSpeed.Value,
            PointerDeadzone = (int)pointerDeadzone.Value,
            ScrollDeadzone = (int)scrollDeadzone.Value,
            PrecisionPercent = (int)precision.Value,
            TriggerThreshold = (int)trigger.Value,
            PointerCurve = (Curve)pointerCurve.SelectedIndex,
            ScrollCurve = (Curve)scrollCurve.SelectedIndex,
            InvertPointerY = invertPointer.Checked,
            InvertScrollY = invertScroll.Checked,
            HorizontalScroll = horizontal.Checked,
            FineScroll = fine.Checked,
            Bindings = bindings
        };
    }

    public void Preview(PadState? pad)
    {
        var state = pad.GetValueOrDefault();
        var buttons = state.DigitalButtons((int)trigger.Value);
        var message = pad is null ? "게임패드 연결을 기다리는 중입니다." : buttons == 0 ? "누른 버튼 없음" : $"입력  {buttons}";
        if (rawButtons.Text != message)
            rawButtons.Text = message;
        Span<int> raw = [state.LX, state.LY, state.RX, state.RY, state.LT, state.RT];
        for (var index = 0; index < raw.Length; index++)
        {
            var percent = index < 4 ? (raw[index] + 32768) * 100 / 65535 : raw[index] * 100 / 255;
            if (meters[index].Value != percent)
                meters[index].Value = percent;
            var number = raw[index].ToString();
            if (values[index].Text != number)
                values[index].Text = number;
        }
    }

    private void BuildButtons(TabPage page)
    {
        var layout = Grid(1);
        layout.AutoSize = false;
        layout.Padding = new Padding(12);
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        var toolbar = Grid(2);
        toolbar.Margin = new Padding(0, 0, 0, 9);
        toolbar.ColumnStyles.Add(new(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new(SizeType.AutoSize));
        var hint = Note("길게 누르기 동작이 있으면 짧은 동작은 버튼을 떼는 순간 실행됩니다.");
        hint.Dock = DockStyle.Fill;
        hint.AutoEllipsis = true;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        toolbar.Controls.Add(hint, 0, 0);
        toolbar.Controls.Add(restoreRecommended, 1, 0);
        layout.Controls.Add(toolbar, 0, 0);
        page.Controls.Add(layout);

        mapping.AccessibleName = "게임패드 버튼 할당 표";
        mapping.GridColor = Line;
        mapping.DefaultCellStyle.ForeColor = Ink;
        mapping.DefaultCellStyle.Padding = new Padding(7, 0, 4, 0);
        mapping.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 241, 230);
        mapping.DefaultCellStyle.SelectionForeColor = Ink;
        mapping.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 247);
        mapping.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(232, 239, 232);
        mapping.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
        mapping.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        mapping.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);
        mapping.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        mapping.ColumnHeadersHeight = 33;
        mapping.RowTemplate.Height = 28;
        mapping.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PadButton", HeaderText = "버튼", ReadOnly = true, FillWeight = 65,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        var actions = Enum.GetValues<ActionKey>().Where(action => Actions.Current(action) == action).Select(action => new Option<ActionKey>(action, Actions.Name(action))).ToArray();
        mapping.Columns.Add(Dropdown("Action", "기본 동작", actions, 143));
        mapping.Columns.Add(Dropdown("Mode", "실행 방식",
            new Option<ButtonMode>[] { new(ButtonMode.Hold, "누르는 동안"), new(ButtonMode.Press, "한 번"), new(ButtonMode.Repeat, "반복") }, 91));
        mapping.Columns.Add(Dropdown("LongAction", "길게 누르기", actions, 143));
        foreach (var item in Profile.Mappings)
            mapping.Rows.Add(item.Label, item.Default, ButtonMode.Hold, ActionKey.None);
        mapping.EditingControlShowing += (_, args) =>
        {
            if (args.Control is ComboBox combo)
            {
                combo.MaxDropDownItems = 18;
                combo.DropDownWidth = Math.Max(combo.Width, 205);
            }
        };
        mapping.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (mapping.IsCurrentCellDirty)
                mapping.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        mapping.CellValueChanged += (_, args) =>
        {
            if (loading || args.RowIndex < 0)
                return;
            loading = true;
            UpdateMode(mapping.Rows[args.RowIndex]);
            loading = false;
            NotifyChanged();
        };
        layout.Controls.Add(mapping, 0, 1);

        var timing = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 8, 0, 0) };
        foreach (var (label, number) in new[]
        {
            ("길게 누르기 (ms)", longPress), ("반복 지연 (ms)", repeatDelay), ("반복 간격 (ms)", repeatInterval)
        })
        {
            var group = Grid(2);
            group.Controls.Add(Field(label), 0, 0);
            group.Controls.Add(number, 1, 0);
            timing.Controls.Add(group);
        }
        layout.Controls.Add(timing, 0, 2);
    }

    private static DataGridViewComboBoxColumn Dropdown<T>(string name, string header, Option<T>[] options, float width)
        where T : struct, Enum => new()
        {
            Name = name, HeaderText = header, DataSource = options, ValueType = typeof(T),
            ValueMember = nameof(Option<T>.Value), DisplayMember = nameof(Option<T>.Label),
            FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = width
        };

    private static void UpdateMode(DataGridViewRow row)
    {
        var cell = row.Cells[ModeColumn];
        var action = (ActionKey)row.Cells[ActionColumn].Value!;
        var longAction = (ActionKey)row.Cells[LongColumn].Value!;
        var mode = (ButtonMode)cell.Value!;
        if (longAction != ActionKey.None || action == ActionKey.None ||
            (mode == ButtonMode.Hold && Actions.PressOnly(action)) ||
            (mode == ButtonMode.Repeat && !Actions.CanRepeat(action)))
            cell.Value = ButtonMode.Press;

        cell.ReadOnly = longAction != ActionKey.None || action == ActionKey.None;
        ((DataGridViewComboBoxCell)cell).DisplayStyle = cell.ReadOnly
            ? DataGridViewComboBoxDisplayStyle.Nothing : DataGridViewComboBoxDisplayStyle.DropDownButton;
        cell.Style.ForeColor = cell.ReadOnly ? Color.DimGray : Ink;
        cell.ToolTipText = longAction != ActionKey.None ? "길게 누르기 동작과 짧게 누르기 동작은 한 번씩 실행됩니다." : "";
    }

    private void BuildStick(TabPage page)
    {
        var columns = Grid(2);
        columns.Dock = DockStyle.Top;
        columns.Padding = new Padding(14, 12, 14, 8);
        columns.ColumnStyles.Add(new(SizeType.Percent, 50));
        columns.ColumnStyles.Add(new(SizeType.Percent, 50));
        page.Controls.Add(columns);
        page.AutoScroll = true;

        var left = Grid(2);
        left.Margin = new Padding(0, 0, 12, 12);
        AddHeading(left, "왼쪽 스틱 · 커서", 0);
        AddField(left, "속도 (px/s)", pointerSpeed, 1);
        AddField(left, "데드존 (%)", pointerDeadzone, 2);
        AddField(left, "반응 곡선", pointerCurve, 3);
        AddField(left, "L3 정밀 이동 속도 (%)", precision, 4);
        left.Controls.Add(invertPointer, 0, 5);
        left.SetColumnSpan(invertPointer, 2);
        columns.Controls.Add(left, 0, 0);

        var right = Grid(2);
        right.Margin = new Padding(0, 0, 0, 12);
        AddHeading(right, "오른쪽 스틱 · 스크롤", 0);
        AddField(right, "속도 (휠 단위/s)", scrollSpeed, 1);
        AddField(right, "데드존 (%)", scrollDeadzone, 2);
        AddField(right, "반응 곡선", scrollCurve, 3);
        right.Controls.Add(horizontal, 0, 4);
        right.Controls.Add(invertScroll, 0, 5);
        right.Controls.Add(fine, 0, 6);
        foreach (var flag in new[] { horizontal, invertScroll, fine })
            right.SetColumnSpan(flag, 2);
        columns.Controls.Add(right, 1, 0);

        var bottom = Grid(2);
        AddHeading(bottom, "트리거", 0);
        AddField(bottom, "LT / RT 작동점 (0–255)", trigger, 1);
        var note = Note("정밀 이동은 왼쪽 스틱을 누른 채 움직일 때 적용됩니다.");
        bottom.Controls.Add(note, 0, 2);
        bottom.SetColumnSpan(note, 2);
        columns.Controls.Add(bottom, 0, 1);
        columns.SetColumnSpan(bottom, 2);
    }

    private void BuildApplications()
    {
        var content = Column(appTab);
        content.Controls.Add(Heading("프로필 이름"));
        content.Controls.Add(profileName);
        content.Controls.Add(makeDefault);
        content.Controls.Add(Heading("자동 전환할 앱"));
        content.Controls.Add(Note("창이 앞으로 오면 해당 프로필이 적용됩니다. 실행 파일 이름을 한 줄에 하나씩 입력하세요."));
        content.Controls.Add(applications);
        content.Controls.Add(Note("예  chrome.exe, msedge.exe, firefox.exe"));
        content.Controls.Add(lastAutoSwitch);
        content.Controls.Add(Heading("제어 옵션"));
        content.Controls.Add(outputs);
        content.Controls.Add(fullscreen);
    }

    private void BuildTest()
    {
        var content = Column(testTab);
        content.Controls.Add(Heading("게임패드 입력 확인"));
        content.Controls.Add(Note("이 탭이 앞에 있는 동안 게임패드 입력을 Windows에 보내지 않습니다."));
        content.Controls.Add(rawButtons);
        var labels = new[] { "왼쪽 스틱 X", "왼쪽 스틱 Y", "오른쪽 스틱 X", "오른쪽 스틱 Y", "LT", "RT" };
        var bars = Grid(3);
        bars.ColumnStyles.Add(new(SizeType.Absolute, 110));
        bars.ColumnStyles.Add(new(SizeType.Percent, 100));
        bars.ColumnStyles.Add(new(SizeType.Absolute, 66));
        for (var index = 0; index < labels.Length; index++)
        {
            bars.Controls.Add(Field(labels[index]), 0, index);
            meters[index].AccessibleName = labels[index];
            bars.Controls.Add(meters[index], 1, index);
            bars.Controls.Add(values[index], 2, index);
        }
        content.Controls.Add(bars);
        var practice = Heading("PadPilot 키보드");
        practice.Margin = new Padding(0, 16, 0, 8);
        content.Controls.Add(practice);
        var sample = new TextBox
        {
            Dock = DockStyle.Top, AccessibleName = "키보드 연습 입력란",
            PlaceholderText = "키보드에서 보낸 글이 여기에 표시됩니다."
        };
        content.Controls.Add(sample);
        var open = Command("키보드 열기", () =>
        {
            sample.Focus();
            TestKeyboard?.Invoke();
        });
        open.Anchor = AnchorStyles.Left;
        content.Controls.Add(open);
    }

    private void NotifyChanged()
    {
        if (!loading)
            Changed?.Invoke();
    }

    private void DrawTab(object? sender, DrawItemEventArgs args)
    {
        if (args.Index < 0)
            return;
        var selected = SelectedIndex == args.Index;
        using var background = new SolidBrush(selected ? Color.White : Surface);
        args.Graphics.FillRectangle(background, args.Bounds);
        if (selected)
        {
            using var underline = new SolidBrush(Accent);
            args.Graphics.FillRectangle(underline, args.Bounds.Left + 8, args.Bounds.Bottom - 4, args.Bounds.Width - 16, 3);
        }
        TextRenderer.DrawText(args.Graphics, TabPages[args.Index].Text, Font, args.Bounds, selected ? Accent : Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private static TabPage Page(string title) => new(title) { BackColor = Color.White, UseVisualStyleBackColor = false };

    private static TableLayoutPanel Column(TabPage page)
    {
        page.AutoScroll = true;
        var column = Grid(1);
        column.Dock = DockStyle.Top;
        column.Padding = new Padding(14, 12, 14, 8);
        page.Controls.Add(column);
        return column;
    }

    private static void AddHeading(TableLayoutPanel table, string label, int row)
    {
        var heading = Heading(label);
        table.Controls.Add(heading, 0, row);
        table.SetColumnSpan(heading, 2);
    }

    private static void AddField(TableLayoutPanel table, string name, Control control, int row)
    {
        table.Controls.Add(Field(name), 0, row);
        table.Controls.Add(control, 1, row);
    }

    private static Label Field(string text) => new()
    {
        Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 5)
    };

    private static Label Note(string text) => new()
    {
        Text = text, ForeColor = Muted, AutoSize = true,
        Margin = new Padding(0, 3, 0, 8)
    };

    private static NumericUpDown Number(string label, int min, int max, int step) => new()
    {
        AccessibleName = label, Minimum = min, Maximum = max, Increment = step,
        Width = 76, TextAlign = HorizontalAlignment.Right
    };

    private static CheckBox Flag(string label) => new() { Text = label, AutoSize = true, Margin = new Padding(0, 5, 0, 4) };

    private static ComboBox CurvePicker(string label)
    {
        var combo = new ComboBox { AccessibleName = label, DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        combo.Items.AddRange(["선형", "균형", "정밀"]);
        return combo;
    }

    private sealed record Option<T>(T Value, string Label) where T : struct, Enum;
}
