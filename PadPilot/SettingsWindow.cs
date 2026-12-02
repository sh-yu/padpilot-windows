using FormButton = System.Windows.Forms.Button;

namespace PadPilot;

internal sealed class SettingsWindow : Form
{
    internal static readonly Color Ink = Color.FromArgb(28, 42, 36);
    internal static readonly Color Surface = Color.FromArgb(244, 246, 240);
    internal static readonly Color Accent = Color.FromArgb(31, 96, 68);
    internal static readonly Color Muted = Color.FromArgb(85, 104, 94);
    internal static readonly Color Line = Color.FromArgb(221, 229, 222);
    private static readonly Color Sidebar = Color.FromArgb(21, 39, 32);
    private static readonly Color SidebarMuted = Color.FromArgb(168, 194, 178);
    private readonly Label status = new() { AutoSize = true, ForeColor = Muted, Margin = new Padding(1, 2, 0, 0) };
    private readonly Label profileTitle = new() { Dock = DockStyle.Fill, Height = 42, AutoEllipsis = true };
    private readonly Label saveStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Muted };
    private readonly Bitmap markImage;
    private readonly Font profileFont;
    private readonly FormButton pauseButton;
    private readonly FormButton saveButton;
    private readonly ListBox profileList = new()
    {
        Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None,
        BackColor = Sidebar, ForeColor = Color.White, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 53
    };
    private readonly CheckBox autoSwitch = new() { Text = "앱에 따라 자동 전환", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly CheckBox startup = new() { Text = "Windows 로그인 시 실행", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly ProfileEditor editor = new();
    private readonly List<Profile> profiles;
    private Guid defaultId;
    private Guid? editing;
    private bool loading;
    private bool dirty;

    public SettingsWindow(Settings settings, Icon icon, Action toggle, Action<Settings> save)
    {
        Text = "PadPilot";
        Icon = icon;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1080, 760);
        MinimumSize = new Size(820, 560);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("맑은 고딕", 10F);
        ForeColor = Ink;
        BackColor = Surface;

        profiles = settings.Profiles.ToList();
        defaultId = settings.Choose(null).Id;
        markImage = icon.ToBitmap();
        profileFont = new Font(Font.FontFamily, 10F, FontStyle.Bold);
        profileTitle.Font = new Font(Font.FontFamily, 25F, FontStyle.Bold);

        var root = Grid(2);
        root.AutoSize = false;
        root.ColumnStyles.Add(new(SizeType.Absolute, 238));
        root.ColumnStyles.Add(new(SizeType.Percent, 100));
        Controls.Add(root);

        var sidebar = Grid(1);
        sidebar.AutoSize = false;
        sidebar.BackColor = Sidebar;
        sidebar.ForeColor = Color.White;
        sidebar.Padding = new Padding(18, 21, 18, 19);
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        root.Controls.Add(sidebar, 0, 0);

        var brand = Grid(2);
        brand.Margin = new Padding(1, 0, 0, 27);
        var mark = new PictureBox
        {
            Image = markImage, Size = new Size(32, 32), SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(0, 0, 8, 0)
        };
        brand.Controls.Add(mark, 0, 0);
        var name = Heading("PadPilot", 17F);
        name.ForeColor = Color.White;
        name.Margin = Padding.Empty;
        brand.Controls.Add(name, 1, 0);
        sidebar.Controls.Add(brand, 0, 0);

        var listTitle = Heading("프로필", 10F);
        listTitle.ForeColor = SidebarMuted;
        listTitle.Margin = new Padding(7, 0, 0, 9);
        sidebar.Controls.Add(listTitle, 0, 1);
        profileList.AccessibleName = "프로필 목록";
        profileList.DrawItem += DrawProfile;
        profileList.SelectedIndexChanged += (_, _) =>
        {
            if (loading || profileList.SelectedItem is not ProfileEntry entry)
                return;
            CaptureDraft();
            Open(entry.Id);
        };
        sidebar.Controls.Add(profileList, 0, 2);

        var profileTools = Grid(2);
        profileTools.AutoSize = false;
        profileTools.Height = 114;
        profileTools.Dock = DockStyle.Top;
        for (var row = 0; row < 3; row++)
            profileTools.RowStyles.Add(new(SizeType.Absolute, 38));
        profileTools.Margin = new Padding(0, 10, 0, 17);
        profileTools.ColumnStyles.Add(new(SizeType.Percent, 50));
        profileTools.ColumnStyles.Add(new(SizeType.Percent, 50));
        profileTools.Controls.Add(SideCommand("+  추가", AddProfile), 0, 0);
        profileTools.Controls.Add(SideCommand("복제", Duplicate), 1, 0);
        profileTools.Controls.Add(SideCommand("가져오기", Import), 0, 1);
        profileTools.Controls.Add(SideCommand("내보내기", Export), 1, 1);
        profileTools.Controls.Add(SideCommand("삭제", RemoveProfile), 0, 2);
        sidebar.Controls.Add(profileTools, 0, 3);
        sidebar.Controls.Add(autoSwitch, 0, 4);
        sidebar.Controls.Add(startup, 0, 5);

        var workspace = Grid(1);
        workspace.AutoSize = false;
        workspace.Padding = new Padding(27, 18, 27, 14);
        workspace.RowStyles.Add(new(SizeType.AutoSize));
        workspace.RowStyles.Add(new(SizeType.Percent, 100));
        workspace.RowStyles.Add(new(SizeType.AutoSize));
        root.Controls.Add(workspace, 1, 0);

        var header = Grid(2);
        header.Margin = new Padding(0, 0, 0, 13);
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.Controls.Add(profileTitle, 0, 0);
        header.Controls.Add(status, 0, 1);
        pauseButton = Command("일시정지", toggle);
        pauseButton.Anchor = AnchorStyles.Right;
        header.Controls.Add(pauseButton, 1, 0);
        header.SetRowSpan(pauseButton, 2);
        workspace.Controls.Add(header, 0, 0);
        workspace.Controls.Add(editor, 0, 1);

        var footer = Grid(2);
        footer.Padding = new Padding(0, 11, 0, 0);
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        saveStatus.Text = "L3 + R3  제어 일시정지 / 재개";
        footer.Controls.Add(saveStatus, 0, 0);
        saveButton = Command("변경 저장", () => Save(save), primary: true);
        saveButton.MinimumSize = new Size(115, 38);
        saveButton.Enabled = false;
        footer.Controls.Add(saveButton, 1, 0);
        workspace.Controls.Add(footer, 0, 2);

        autoSwitch.Checked = settings.AutoSwitch;
        startup.Checked = settings.StartWithWindows;
        autoSwitch.CheckedChanged += (_, _) => MarkDirty();
        startup.CheckedChanged += (_, _) => MarkDirty();
        editor.Changed += MarkDirty;
        editor.RestoreRecommended += RestoreRecommendedBindings;
        editor.TestKeyboard += () => TestKeyboard?.Invoke();
        editor.SetDefault += () =>
        {
            CaptureDraft();
            if (editing is Guid id && id != defaultId)
            {
                defaultId = id;
                RefreshProfiles(id);
                MarkDirty();
            }
        };
        RefreshProfiles(settings.Profiles.Any(profile => profile.Id == Profile.WebId) ? Profile.WebId : defaultId);
    }

    public event Action? TestKeyboard;

    public bool IsTesting => Visible && ContainsFocus && editor.IsTesting;

    public void Preview(PadState? pad) => editor.Preview(pad);

    public void DisplayAutoSwitch(string executable, string profile) => editor.DisplayAutoSwitch(executable, profile);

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

    private void CaptureDraft()
    {
        var index = profiles.FindIndex(profile => profile.Id == editing);
        if (index < 0)
            return;
        var profile = editor.Read(profiles[index].Id);
        profiles[index] = profile;

        var row = profileList.Items.Cast<ProfileEntry>().ToList().FindIndex(entry => entry.Id == editing);
        if (row >= 0 && profileList.Items[row] is ProfileEntry current &&
            current != Entry(profile))
        {
            loading = true;
            profileList.Items[row] = Entry(profile);
            loading = false;
        }
    }

    private void Open(Guid id, bool applicationsTab = false)
    {
        editing = id;
        var profile = profiles.First(profile => profile.Id == id);
        profileTitle.Text = Entry(profile).Name;
        editor.LoadProfile(profile, id == defaultId);
        if (applicationsTab)
            editor.OpenApplications();
    }

    private void RefreshProfiles(Guid select, bool applicationsTab = false)
    {
        loading = true;
        profileList.BeginUpdate();
        profileList.Items.Clear();
        profileList.Items.AddRange(profiles.Select(Entry).ToArray());
        profileList.SelectedIndex = profiles.FindIndex(profile => profile.Id == select);
        profileList.EndUpdate();
        loading = false;
        Open(select, applicationsTab);
    }

    private ProfileEntry Entry(Profile profile)
    {
        var name = string.IsNullOrWhiteSpace(profile.Name) ? "(이름 없음)" : profile.Name;
        var detail = profile.Id == defaultId ? "기본 프로필" :
            profile.Applications.Length > 0 ? $"연결된 앱 {profile.Applications.Length}개" : "수동 선택";
        return new(profile.Id, name, detail);
    }

    private void AddProfile()
    {
        CaptureDraft();
        var profile = new Profile { Name = UniqueName("새 프로필") };
        profiles.Add(profile);
        RefreshProfiles(profile.Id, applicationsTab: true);
        MarkDirty();
    }

    private void Duplicate()
    {
        CaptureDraft();
        if (profiles.FirstOrDefault(profile => profile.Id == editing) is not { } source)
            return;
        var profile = source with { Id = Guid.NewGuid(), Name = UniqueName(source.Name + " 복사본"), Applications = [] };
        profiles.Add(profile);
        RefreshProfiles(profile.Id, applicationsTab: true);
        MarkDirty();
    }

    private void RemoveProfile()
    {
        CaptureDraft();
        var index = profiles.FindIndex(profile => profile.Id == editing);
        if (index < 0)
            return;
        if (profiles.Count == 1)
        {
            Inform("기본으로 사용할 프로필 한 개가 필요합니다.");
            return;
        }

        if (MessageBox.Show(this, $"‘{profiles[index].Name}’ 프로필을 삭제하시겠습니까?", "프로필 삭제",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        profiles.RemoveAt(index);
        var next = profiles[Math.Min(index, profiles.Count - 1)].Id;
        if (defaultId == editing)
            defaultId = next;
        RefreshProfiles(next);
        MarkDirty();
    }

    private string UniqueName(string input)
    {
        var basis = string.IsNullOrWhiteSpace(input) ? "프로필" : input.Trim();
        if (basis.Length > 34)
            basis = basis[..34];
        var candidate = basis;
        for (var suffix = 2; profiles.Any(profile => string.Equals(profile.Name.Trim(), candidate, StringComparison.OrdinalIgnoreCase)); suffix++)
            candidate = $"{basis} {suffix}";
        return candidate;
    }

    private void Import()
    {
        using var dialog = new OpenFileDialog { Filter = "PadPilot 프로필 (*.json)|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            CaptureDraft();
            var profile = Preferences.Import(dialog.FileName);
            profile = profile with { Id = Guid.NewGuid(), Name = UniqueName(profile.Name) };
            profiles.Add(profile);
            RefreshProfiles(profile.Id, applicationsTab: true);
            MarkDirty();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Inform($"프로필을 가져올 수 없습니다.\n{error.Message}");
        }
    }

    private void Export()
    {
        CaptureDraft();
        if (profiles.FirstOrDefault(profile => profile.Id == editing) is not { } profile)
            return;
        using var dialog = new SaveFileDialog { Filter = "PadPilot 프로필 (*.json)|*.json", DefaultExt = "json", FileName = "PadPilot-profile.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            Preferences.Export(dialog.FileName, profile.Normalize());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Inform($"프로필을 내보낼 수 없습니다.\n{error.Message}");
        }
    }

    private void Save(Action<Settings> save)
    {
        CaptureDraft();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var applications = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            var name = profile.Name.Trim();
            if (name.Length == 0 || !names.Add(name))
            {
                ShowProblem(profile.Id, "각 프로필에 서로 다른 이름을 입력하세요.");
                return;
            }

            foreach (var application in profile.Applications)
            {
                if (Profile.NormalizeExecutable(application) is not { } exe)
                {
                    ShowProblem(profile.Id, $"‘{application}’ 항목에는 경로 대신 실행 파일 이름을 입력하세요.");
                    return;
                }
                if (applications.TryGetValue(exe, out var other) && other != name)
                {
                    ShowProblem(profile.Id, $"{exe}은(는) 이미 ‘{other}’ 프로필에 연결되어 있습니다.");
                    return;
                }
                applications[exe] = name;
            }
        }

        try
        {
            save(new Settings
            {
                Profiles = profiles.Select(profile => profile.Normalize()).ToArray(),
                DefaultProfileId = defaultId,
                AutoSwitch = autoSwitch.Checked,
                StartWithWindows = startup.Checked
            });
            if (editing is Guid activeId)
                profileTitle.Text = profiles.First(profile => profile.Id == activeId).Name.Trim();
            dirty = false;
            saveButton.Enabled = false;
            saveStatus.Text = "변경 내용을 저장했습니다.";
            Text = "PadPilot";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Inform($"설정을 저장할 수 없습니다.\n{error.Message}");
        }
    }

    private void ShowProblem(Guid id, string message)
    {
        RefreshProfiles(id, applicationsTab: true);
        Inform(message);
    }

    private void Inform(string message) =>
        MessageBox.Show(this, message, "PadPilot", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void MarkDirty()
    {
        if (loading || dirty)
            return;
        dirty = true;
        saveButton.Enabled = true;
        saveStatus.Text = "저장하면 실행 중인 프로필에 변경 내용이 적용됩니다.";
        Text = "PadPilot · 저장되지 않은 변경";
    }

    private void RestoreRecommendedBindings()
    {
        CaptureDraft();
        var index = profiles.FindIndex(profile => profile.Id == editing);
        if (index < 0 || (profiles[index].Id != Profile.WebId && profiles[index].Id != Profile.DesktopId))
            return;
        if (MessageBox.Show(this, "이 프로필의 추천 버튼 배치를 적용할까요? 스틱 설정과 앱 연결은 유지됩니다.",
            "추천 버튼 적용", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        var recommended = profiles[index].Id == Profile.WebId ? Profile.Web() : Profile.Desktop();
        profiles[index] = profiles[index] with { Bindings = recommended.Bindings };
        Open(profiles[index].Id);
        MarkDirty();
    }

    private void DrawProfile(object? sender, DrawItemEventArgs args)
    {
        if (args.Index < 0)
            return;
        var entry = (ProfileEntry)profileList.Items[args.Index];
        var selected = (args.State & DrawItemState.Selected) != 0;
        using var background = new SolidBrush(Sidebar);
        args.Graphics.FillRectangle(background, args.Bounds);
        if (selected)
        {
            var card = Rectangle.Inflate(args.Bounds, -1, -3);
            using var brush = new SolidBrush(Color.FromArgb(41, 70, 59));
            using var shape = new System.Drawing.Drawing2D.GraphicsPath();
            shape.AddRoundedRectangle(card, new Size(8, 8));
            args.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            args.Graphics.FillPath(brush, shape);
            using var accent = new SolidBrush(Color.FromArgb(179, 237, 195));
            args.Graphics.FillRectangle(accent, card.Left + 1, card.Top + 10, 3, card.Height - 20);
        }

        var title = new Rectangle(args.Bounds.Left + 13, args.Bounds.Top + 7, args.Bounds.Width - 21, 22);
        var subtitle = new Rectangle(title.X, title.Bottom, title.Width, 19);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(args.Graphics, entry.Name, profileFont, title,
            selected ? Color.White : Color.FromArgb(230, 241, 233), flags);
        TextRenderer.DrawText(args.Graphics, entry.Detail, Font, subtitle, SidebarMuted, flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            markImage.Dispose();
            profileFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private static FormButton SideCommand(string name, Action action)
    {
        var button = Command(name, action);
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(2);
        button.ForeColor = Color.FromArgb(230, 244, 234);
        button.BackColor = Color.FromArgb(35, 58, 50);
        button.FlatAppearance.BorderColor = Color.FromArgb(60, 84, 75);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(50, 78, 66);
        return button;
    }

    internal static TableLayoutPanel Grid(int columns) => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = columns,
        Dock = DockStyle.Fill, Margin = Padding.Empty
    };

    internal static Label Heading(string text, float size = 12F) => new()
    {
        Text = text, AutoSize = true, Font = new Font("맑은 고딕", size, FontStyle.Bold),
        Margin = new Padding(0, 3, 0, 8)
    };

    internal static FormButton Command(string name, Action action, bool primary = false)
    {
        var button = new FormButton
        {
            Text = name, AutoSize = true, MinimumSize = new Size(82, 34), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink
        };
        button.FlatAppearance.BorderColor = Line;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(23, 78, 55) : Surface;
        if (primary)
        {
            button.FlatAppearance.BorderSize = 0;
            button.EnabledChanged += (_, _) => button.BackColor = button.Enabled ? Accent : Line;
        }
        button.Click += (_, _) => action();
        return button;
    }

    private sealed record ProfileEntry(Guid Id, string Name, string Detail)
    {
        public override string ToString() => Name;
    }
}
