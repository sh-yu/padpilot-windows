using System.Diagnostics;
using Microsoft.Win32;

namespace PadPilot;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PadPilot.Settings.1");
        using var instance = new Mutex(true, @"Local\PadPilot.Instance.1", out var first);
        if (!first)
        {
            if (OlderBuildIsRunning())
            {
                MessageBox.Show(
                    "이전 버전이 트레이에서 실행 중입니다.\n트레이 메뉴에서 이전 버전을 종료한 후 새 버전을 실행하세요.",
                    "PadPilot 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                openSettings.Set();
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        using var app = new PadPilotContext(openSettings, args.Contains("--tray", StringComparer.OrdinalIgnoreCase));
        Application.Run(app);
    }

    private static bool OlderBuildIsRunning()
    {
        var currentVersion = typeof(Program).Assembly.GetName().Version!;
        using var currentProcess = Process.GetCurrentProcess();
        var session = currentProcess.SessionId;
        var processes = Process.GetProcessesByName("PadPilot");
        try
        {
            foreach (var process in processes)
            {
                try
                {
                    if (process.Id == currentProcess.Id || process.SessionId != session)
                        continue;

                    var other = process.MainModule?.FileVersionInfo;
                    if (other is not null && new Version(other.FileMajorPart, other.FileMinorPart,
                        other.FileBuildPart, other.FilePrivatePart) < currentVersion)
                        return true;
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // The process can exit between enumeration and inspection.
                }
            }
            return false;
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }
}

internal sealed class PadPilotContext : ApplicationContext
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly WindowsInput desktop;
    private readonly InputEngine engine;
    private readonly KeyboardWindow keyboard;
    private (nint Window, bool Address) keyboardRequest;
    private bool keyboardPreview;
    private readonly EventWaitHandle openSettings;
    private readonly SettingsWindow window;
    private readonly Icon icon;
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem pauseItem;
    private readonly ToolStripMenuItem profilesItem;
    private Profile? activeProfile;
    private Guid? manualProfile;
    private nint foregroundWindow;
    private uint foregroundProcess;
    private string? foregroundExecutable;
    private long previewAfter;
    private Settings settings = Preferences.Load();
    private long previousTick = Stopwatch.GetTimestamp();
    private long scanAfter;
    private long fullscreenAfter;
    private int slot = -1;
    private bool manualPause;
    private bool fullscreenPause;
    private bool sessionPause;
    private string status = "";

    public PadPilotContext(EventWaitHandle openSettings, bool startInTray)
    {
        this.openSettings = openSettings;
        desktop = new(address => keyboardRequest = (ForegroundWindow.Get().Window, address));
        engine = new(desktop);
        keyboard = new(desktop.SendText, partial =>
        {
            keyboardPreview = false;
            engine.Suspend();
            if (partial)
                tray?.ShowBalloonTip(2500, "PadPilot", "텍스트 일부만 전달됐습니다.", ToolTipIcon.Warning);
        });
        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
        window = new(settings, icon, Toggle, Save);
        window.TestKeyboard += OpenPadKeyboardPreview;
        _ = window.Handle;

        menu.Items.Add("설정 열기", null, (_, _) => ShowWindow());
        pauseItem = new ToolStripMenuItem("일시정지", null, (_, _) => Toggle());
        menu.Items.Add(pauseItem);
        profilesItem = new ToolStripMenuItem("프로필");
        profilesItem.DropDownOpening += (_, _) => PopulateProfiles();
        menu.Items.Add(profilesItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => ExitThread());
        tray = new NotifyIcon { Icon = icon, Text = "PadPilot", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => ShowWindow();

        SystemEvents.SessionSwitch += SessionSwitched;
        SystemEvents.SessionEnding += SessionEnding;
        timer.Tick += (_, _) => Poll();
        UpdateStatus();
        if (!startInTray)
            ShowWindow();
        timer.Start();
    }

    private void Poll()
    {
        if (openSettings.WaitOne(0))
            ShowWindow();

        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(previousTick, now).TotalSeconds;
        previousTick = now;

        var foreground = ForegroundWindow.Get();
        if (foreground.ProcessId != foregroundProcess)
        {
            foregroundProcess = foreground.ProcessId;
            foregroundExecutable = ForegroundWindow.Executable(foregroundProcess);
            activeProfile = ChangeProfile(settings.Choose(foregroundExecutable, manualProfile));
            if (manualProfile is null && settings.AutoSwitch && foregroundExecutable is not null &&
                activeProfile.Applications.Contains(foregroundExecutable, StringComparer.OrdinalIgnoreCase))
                window.DisplayAutoSwitch(foregroundExecutable, activeProfile.Name);
        }
        activeProfile ??= settings.Choose(foregroundExecutable, manualProfile);
        if (now >= fullscreenAfter || foregroundWindow != foreground.Window)
        {
            foregroundWindow = foreground.Window;
            fullscreenAfter = now + Stopwatch.Frequency / 5;
            fullscreenPause = activeProfile.PauseInFullscreen && !sessionPause && ForegroundWindow.IsFullscreen(foregroundWindow);
        }

        var pad = default(PadState);
        if (slot >= 0 && !Gamepad.Read(slot, out pad))
        {
            engine.ResetController();
            slot = -1;
            scanAfter = now + Stopwatch.Frequency / 4;
        }
        if (slot < 0 && now >= scanAfter)
        {
            scanAfter = now + Stopwatch.Frequency / 4;
            for (var candidate = 0; candidate < 4; candidate++)
            {
                if (!Gamepad.Read(candidate, out pad))
                    continue;
                slot = candidate;
                break;
            }
        }

        var preview = window.IsTesting;
        if (slot >= 0 && !sessionPause && engine.ToggleRequested(pad) && !preview && !keyboard.Visible)
            Toggle();

        if (preview && now >= previewAfter)
        {
            previewAfter = now + Stopwatch.Frequency / 12;
            window.Preview(slot >= 0 ? pad : (PadState?)null);
        }

        var paused = slot < 0 || manualPause || fullscreenPause || sessionPause || preview || !activeProfile.OutputsEnabled;
        if (keyboard.Visible)
        {
            if ((paused && !keyboardPreview) || sessionPause)
                keyboard.Cancel();
            else
                keyboard.Poll(pad, elapsed);
        }
        else if (paused)
        {
            engine.Suspend();
        }
        else
        {
            engine.Update(pad, activeProfile, elapsed);
            if (keyboardRequest.Window != 0)
                OpenPadKeyboard();
        }
        UpdateStatus();
    }

    private void OpenPadKeyboard()
    {
        var request = keyboardRequest;
        keyboardRequest = default;
        engine.Suspend();
        if (ForegroundWindow.Get().Window != request.Window)
            return;
        if (request.Address && !desktop.TryFocusAddress(request.Window))
            return;
        keyboard.Open(request.Window);
    }

    private void OpenPadKeyboardPreview()
    {
        var target = ForegroundWindow.Get().Window;
        if (target != window.Handle || keyboard.Visible)
            return;
        engine.Suspend();
        keyboardPreview = true;
        keyboard.Open(target);
    }

    private void ShowWindow()
    {
        keyboard.Cancel();
        window.Show();
        if (window.WindowState == FormWindowState.Minimized)
            window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    private void Toggle()
    {
        manualPause = !manualPause;
        keyboard.Cancel();
        engine.Suspend();
        UpdateStatus();
    }

    private void Save(Settings updated)
    {
        Preferences.Save(updated, updated.StartWithWindows || settings.StartWithWindows);
        settings = updated;
        if (!settings.Profiles.Any(profile => profile.Id == manualProfile))
            manualProfile = null;
        activeProfile = ChangeProfile(settings.Choose(foregroundExecutable, manualProfile));
    }

    private Profile ChangeProfile(Profile profile)
    {
        if (!ReferenceEquals(activeProfile, profile))
        {
            fullscreenAfter = 0;
            engine.Suspend();
        }
        return profile;
    }

    private void PopulateProfiles()
    {
        foreach (var old in profilesItem.DropDownItems.Cast<ToolStripItem>().ToArray())
            old.Dispose();
        profilesItem.DropDownItems.Add(new ToolStripMenuItem("자동 / 기본 프로필", null, (_, _) => SetManualProfile(null))
        {
            Checked = manualProfile is null
        });
        profilesItem.DropDownItems.Add(new ToolStripSeparator());
        foreach (var profile in settings.Profiles)
        {
            profilesItem.DropDownItems.Add(new ToolStripMenuItem(profile.Name, null, (_, _) => SetManualProfile(profile.Id))
            {
                Checked = manualProfile == profile.Id
            });
        }
    }

    private void SetManualProfile(Guid? profileId)
    {
        manualProfile = profileId;
        activeProfile = ChangeProfile(settings.Choose(foregroundExecutable, manualProfile));
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var state = (sessionPause, manualPause, fullscreenPause, slot) switch
        {
            (true, _, _, _) => "Windows 세션 잠김",
            (_, true, _, _) => "제어 일시정지",
            (_, _, true, _) => "전체 화면 · 자동 일시정지",
            _ when keyboard.Visible => "PadPilot 키보드 사용 중",
            (_, _, _, < 0) => "XInput 게임패드 연결 대기 중",
            _ when window.IsTesting => "입력 테스트 중 · 출력 정지",
            _ when activeProfile?.OutputsEnabled == false => "이 프로필은 입력을 보내지 않음",
            _ => $"게임패드 {slot + 1} 연결됨"
        };
        var name = activeProfile?.Name ?? settings.Choose(null).Name;
        var text = $"{state}  |  {(manualProfile is null ? "" : "수동 ")}{name}";
        if (text == status)
            return;
        status = text;
        tray.Text = $"PadPilot · {text}";
        pauseItem.Text = manualPause ? "제어 켜기" : "일시정지";
        window.DisplayStatus(text, manualPause);
    }

    private void SessionSwitched(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is not (SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock))
            return;

        window.BeginInvoke(() =>
        {
            sessionPause = e.Reason == SessionSwitchReason.SessionLock;
            keyboard.Cancel();
            engine.ResetController();
        });
    }

    private void SessionEnding(object sender, SessionEndingEventArgs e)
    {
        if (!window.IsDisposed)
            window.BeginInvoke(() => engine.Suspend());
    }

    protected override void ExitThreadCore()
    {
        timer.Stop();
        keyboard.Cancel();
        engine.Suspend();
        tray.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.SessionSwitch -= SessionSwitched;
            SystemEvents.SessionEnding -= SessionEnding;
            timer.Dispose();
            engine.Suspend();
            tray.Dispose();
            menu.Dispose();
            keyboard.Dispose();
            window.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
