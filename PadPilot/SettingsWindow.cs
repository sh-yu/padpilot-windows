using FormButton = System.Windows.Forms.Button;

namespace PadPilot;

internal sealed class SettingsWindow : Form
{
    internal static readonly Color Ink = Color.FromArgb(18, 36, 53);
    internal static readonly Color Surface = Color.FromArgb(241, 246, 250);
    internal static readonly Color Accent = Color.FromArgb(13, 92, 105);
    private readonly Label status = new() { AutoSize = true, ForeColor = Color.FromArgb(218, 235, 240) };
    private readonly Label saveStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly FormButton pauseButton;
    private readonly FormButton saveButton;
    private readonly ListBox profileList = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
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
        ClientSize = new Size(990, 746);
        MinimumSize = new Size(760, 535);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("맑은 고딕", 10F);
        ForeColor = Ink;
        BackColor = Surface;

        profiles = settings.Profiles.ToList();
        defaultId = settings.Choose(null).Id;

        var root = Grid(1);
        root.AutoSize = false;
        root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(root);

        var header = Grid(2);
        header.BackColor = Ink;
        header.Padding = new Padding(22, 12, 22, 12);
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        var title = Heading("PadPilot", 23);
        title.ForeColor = Color.White;
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(status, 0, 1);
        pauseButton = Command("일시정지", toggle, primary: true);
        pauseButton.Anchor = AnchorStyles.Right;
        header.Controls.Add(pauseButton, 1, 0);
        header.SetRowSpan(pauseButton, 2);
        root.Controls.Add(header, 0, 0);

        var body = Grid(2);
        body.AutoSize = false;
        body.Padding = new Padding(16, 14, 16, 12);
        body.ColumnStyles.Add(new(SizeType.Absolute, 205));
        body.ColumnStyles.Add(new(SizeType.Percent, 100));
        root.Controls.Add(body, 0, 1);

        var sidebar = Grid(1);
        sidebar.AutoSize = false;
        sidebar.Margin = new Padding(0, 0, 12, 0);
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.RowStyles.Add(new(SizeType.AutoSize));
        sidebar.Controls.Add(Heading("프로필"), 0, 0);
        profileList.AccessibleName = "프로필 목록";
        profileList.SelectedIndexChanged += (_, _) =>
        {
            if (loading || profileList.SelectedItem is not ProfileEntry entry)
                return;
            CaptureDraft();
            Open(entry.Id);
        };
        sidebar.Controls.Add(profileList, 0, 1);

        var profileTools = Grid(2);
        profileTools.ColumnStyles.Add(new(SizeType.Percent, 50));
        profileTools.ColumnStyles.Add(new(SizeType.Percent, 50));
        profileTools.Controls.Add(Command("추가", AddProfile), 0, 0);
        profileTools.Controls.Add(Command("복제", Duplicate), 1, 0);
        profileTools.Controls.Add(Command("가져오기", Import), 0, 1);
        profileTools.Controls.Add(Command("내보내기", Export), 1, 1);
        profileTools.Controls.Add(Command("삭제", RemoveProfile), 0, 2);
        sidebar.Controls.Add(profileTools, 0, 2);
        sidebar.Controls.Add(autoSwitch, 0, 3);
        sidebar.Controls.Add(startup, 0, 4);
        body.Controls.Add(sidebar, 0, 0);
        body.Controls.Add(editor, 1, 0);

        var footer = Grid(2);
        footer.BackColor = Color.White;
        footer.Padding = new Padding(22, 8, 22, 8);
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        saveStatus.Text = "두 스틱을 동시에 눌러 제어를 일시정지하거나 다시 시작합니다.";
        footer.Controls.Add(saveStatus, 0, 0);
        saveButton = Command("변경 저장", () => Save(save), primary: true);
        saveButton.MinimumSize = new Size(112, 38);
        saveButton.Enabled = false;
        footer.Controls.Add(saveButton, 1, 0);
        root.Controls.Add(footer, 0, 2);

        autoSwitch.Checked = settings.AutoSwitch;
        startup.Checked = settings.StartWithWindows;
        autoSwitch.CheckedChanged += (_, _) => MarkDirty();
        startup.CheckedChanged += (_, _) => MarkDirty();
        editor.Changed += MarkDirty;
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
        editor.LoadProfile(profiles.First(profile => profile.Id == id), id == defaultId);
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

    private ProfileEntry Entry(Profile profile) => new(profile.Id,
        (string.IsNullOrWhiteSpace(profile.Name) ? "(이름 없음)" : profile.Name) + (profile.Id == defaultId ? "  · 기본" : ""));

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
        var button = new FormButton { Text = name, AutoSize = true, MinimumSize = new Size(78, 34) };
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

    private sealed record ProfileEntry(Guid Id, string Label)
    {
        public override string ToString() => Label;
    }
}
