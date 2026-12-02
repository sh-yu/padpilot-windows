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
            openSettings.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        using var app = new PadPilotContext(openSettings, args.Contains("--tray", StringComparer.OrdinalIgnoreCase));
        Application.Run(app);
    }
}

internal sealed class PadPilotContext : ApplicationContext
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly InputEngine engine = new(new WindowsInput());
    private readonly EventWaitHandle openSettings;
    private readonly SettingsWindow window;
    private readonly Icon icon;
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem pauseItem;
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
        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
        window = new(settings, icon, Toggle, Save);
        _ = window.Handle;

        menu.Items.Add("설정 열기", null, (_, _) => ShowWindow());
        pauseItem = new ToolStripMenuItem("일시정지", null, (_, _) => Toggle());
        menu.Items.Add(pauseItem);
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

        if (now >= fullscreenAfter)
        {
            fullscreenAfter = now + Stopwatch.Frequency / 5;
            fullscreenPause = settings.PauseInFullscreen && !sessionPause && ForegroundWindow.IsFullscreen();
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

        if (slot >= 0 && !sessionPause && engine.ToggleRequested(pad))
            Toggle();

        if (slot < 0 || manualPause || fullscreenPause || sessionPause)
            engine.Suspend();
        else
            engine.Update(pad, settings, elapsed);
        UpdateStatus();
    }

    private void ShowWindow()
    {
        window.Show();
        if (window.WindowState == FormWindowState.Minimized)
            window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    private void Toggle()
    {
        manualPause = !manualPause;
        engine.Suspend();
        UpdateStatus();
    }

    private void Save(Settings updated)
    {
        Preferences.Save(updated, updated.StartWithWindows || settings.StartWithWindows);
        settings = updated;
        fullscreenAfter = 0;
        engine.Suspend();
    }

    private void UpdateStatus()
    {
        var state = (sessionPause, manualPause, fullscreenPause, slot) switch
        {
            (true, _, _, _) => "Windows 세션 잠김",
            (_, true, _, _) => "제어 일시정지",
            (_, _, true, _) => "전체 화면 · 자동 일시정지",
            (_, _, _, < 0) => "XInput 게임패드 연결 대기 중",
            _ => $"게임패드 {slot + 1} 연결됨 · 제어 켜짐"
        };
        if (state == status)
            return;
        status = state;
        tray.Text = $"PadPilot · {state}";
        pauseItem.Text = manualPause ? "제어 켜기" : "일시정지";
        window.DisplayStatus(state, manualPause);
    }

    private void SessionSwitched(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is not (SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock))
            return;

        window.BeginInvoke(() =>
        {
            sessionPause = e.Reason == SessionSwitchReason.SessionLock;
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
            window.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
