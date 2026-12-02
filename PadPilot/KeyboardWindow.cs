using FormButton = System.Windows.Forms.Button;

namespace PadPilot;

internal sealed class KeyboardWindow : Form
{
    private const int Columns = 10;
    private const int Rows = 4;
    private const int LayoutCount = 3;
    private static readonly string[] English = ["1234567890", "qwertyuiop", "asdfghjkl-", "zxcvbnm./@"];
    private static readonly string[] EnglishShift = ["!@#$%^&*()", "QWERTYUIOP", "ASDFGHJKL_", "ZXCVBNM>?:"];
    private static readonly string[] Korean = ["1234567890", "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ", "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ-", "ㅋㅌㅊㅍㅠㅜㅡ./@"];
    private static readonly string[] KoreanShift = ["!@#$%^&*()", "ㅃㅉㄸㄲㅆㅛㅕㅑㅒㅖ", "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ_", "ㅋㅌㅊㅍㅠㅜㅡ>?:"];
    private static readonly string[] Symbols = ["1234567890", "!@#$%^&*()", "-_=+[]{}:;", "'\",./?\\|<>"];
    private static readonly Color PanelColor = Color.FromArgb(12, 24, 16);
    private static readonly Color KeyColor = Color.FromArgb(28, 55, 36);
    private static readonly Color SelectedColor = Color.FromArgb(200, 246, 116);
    private static readonly Color MutedColor = Color.FromArgb(173, 199, 167);
    private readonly Label preview = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Label heading = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = MutedColor };
    private readonly FormButton[] keys = new FormButton[Rows * Columns];
    private readonly FormButton layoutButton;
    private readonly FormButton shiftButton;
    private readonly KeyboardText text = new();
    private readonly Func<nint, string, bool, TextDelivery> deliver;
    private readonly Action<bool> closed;
    private KeyboardLayout layout;
    private nint target;
    private bool shift;
    private bool armed;
    private Button previous;
    private (int X, int Y) direction;
    private double repeatAfter;
    private int selected;

    public KeyboardWindow(Func<nint, string, bool, TextDelivery> deliver, Action<bool> closed)
    {
        this.deliver = deliver;
        this.closed = closed;
        Text = "PadPilot 가상 키보드";
        AccessibleName = Text;
        Font = new Font("맑은 고딕", 10F);
        BackColor = PanelColor;
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        Padding = new Padding(12, 8, 12, 9);

        var body = SettingsWindow.Grid(1);
        body.AutoSize = false;
        body.RowStyles.Add(new(SizeType.Absolute, 26));
        body.RowStyles.Add(new(SizeType.Absolute, 38));
        body.RowStyles.Add(new(SizeType.Percent, 100));
        body.RowStyles.Add(new(SizeType.Absolute, 34));
        body.RowStyles.Add(new(SizeType.Absolute, 25));
        Controls.Add(body);

        heading.Font = new Font(Font.FontFamily, 13F, FontStyle.Bold);
        heading.Text = "PadPilot 키보드";
        body.Controls.Add(heading, 0, 0);
        preview.BackColor = Color.FromArgb(19, 39, 26);
        preview.Padding = new Padding(12, 0, 9, 0);
        preview.Margin = new Padding(2, 2, 2, 5);
        preview.Font = new Font(Font.FontFamily, 14F);
        preview.AccessibleName = "입력할 텍스트";
        body.Controls.Add(preview, 0, 1);

        var grid = SettingsWindow.Grid(Columns);
        grid.AutoSize = false;
        for (var column = 0; column < Columns; column++)
            grid.ColumnStyles.Add(new(SizeType.Percent, 100f / Columns));
        for (var row = 0; row < Rows; row++)
            grid.RowStyles.Add(new(SizeType.Percent, 100f / Rows));
        for (var index = 0; index < keys.Length; index++)
        {
            var position = index;
            var key = Key("", () => Insert(KeyAt(position)));
            key.Font = new Font("Cascadia Mono", 13F, FontStyle.Bold);
            keys[index] = key;
            grid.Controls.Add(key, index % Columns, index / Columns);
        }
        body.Controls.Add(grid, 0, 2);

        var tools = SettingsWindow.Grid(7);
        tools.AutoSize = false;
        for (var column = 0; column < 7; column++)
            tools.ColumnStyles.Add(new(SizeType.Percent, 100f / 7));
        layoutButton = Key("", CycleLayout);
        shiftButton = Key("", ToggleShift);
        tools.Controls.Add(layoutButton, 0, 0);
        tools.Controls.Add(shiftButton, 1, 0);
        tools.Controls.Add(Key("LB  공백", () => Insert(' ')), 2, 0);
        tools.Controls.Add(Key("X  지우기", Backspace), 3, 0);
        tools.Controls.Add(Key("보기  입력", () => Commit(false)), 4, 0);
        tools.Controls.Add(Key("메뉴  입력 ↵", () => Commit(true)), 5, 0);
        tools.Controls.Add(Key("B  닫기", Cancel), 6, 0);
        body.Controls.Add(tools, 0, 3);
        body.Controls.Add(message, 0, 4);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            // Set the styles at creation so raising the keyboard never activates it.
            parameters.ExStyle |= 0x08000000 | 0x00000008; // WS_EX_NOACTIVATE | WS_EX_TOPMOST
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0021) // WM_MOUSEACTIVATE
        {
            message.Result = 3; // MA_NOACTIVATE, process mouse input without taking focus.
            return;
        }
        base.WndProc(ref message);
    }

    public void Open(nint window)
    {
        if (Visible)
            return;
        target = window;
        armed = shift = false;
        previous = 0;
        direction = default;
        repeatAfter = 0;
        selected = Columns + 4;
        text.Clear();

        var area = Screen.FromHandle(window).WorkingArea;
        Size = new Size(Math.Min(area.Width - 16, Math.Clamp(area.Width / 3, 600, 720)),
            Math.Min(294, area.Height - 16));
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - 12);
        RenderKeys();
        RenderText();
        Show();
    }

    public void Poll(PadState pad, double seconds)
    {
        if (!Visible)
            return;
        if (ForegroundWindow.Get().Window != target)
        {
            Cancel();
            return;
        }

        var current = pad.Buttons;
        var nextDirection = (
            ((current & Button.Right) != 0 || pad.LX > 19000 ? 1 : 0) -
            ((current & Button.Left) != 0 || pad.LX < -19000 ? 1 : 0),
            ((current & Button.Down) != 0 || pad.LY < -19000 ? 1 : 0) -
            ((current & Button.Up) != 0 || pad.LY > 19000 ? 1 : 0));
        if (!armed)
        {
            armed = current == 0 && nextDirection == (0, 0) && pad.LT < 30 && pad.RT < 30;
            return;
        }

        var pressed = current & ~previous;
        previous = current;
        if ((pressed & Button.B) != 0)
        {
            Cancel();
            return;
        }
        if ((pressed & (Button.Menu | Button.View)) != 0)
        {
            Commit((pressed & Button.Menu) != 0);
            return;
        }
        RepeatNavigation(nextDirection, seconds);
        if ((pressed & Button.Y) != 0)
            CycleLayout();
        if ((pressed & Button.RB) != 0)
            ToggleShift();
        if ((pressed & Button.X) != 0)
            Backspace();
        if ((pressed & Button.LB) != 0)
            Insert(' ');
        if ((pressed & Button.A) != 0)
            Insert(KeyAt(selected));
    }

    public void Cancel() => Dismiss(false);

    private void RepeatNavigation((int X, int Y) next, double seconds)
    {
        var changed = direction != next;
        direction = next;
        if (next == (0, 0))
            return;

        repeatAfter -= seconds;
        if (!changed && repeatAfter > 0)
            return;
        repeatAfter = changed ? 0.30 : 0.105;
        var column = (selected % Columns + next.X + Columns) % Columns;
        var row = (selected / Columns + next.Y + Rows) % Rows;
        PaintKey(selected, false);
        selected = row * Columns + column;
        PaintKey(selected, true);
    }

    private void CycleLayout()
    {
        layout = (KeyboardLayout)(((int)layout + 1) % LayoutCount);
        shift = false;
        RenderKeys();
    }

    private void ToggleShift()
    {
        if (layout == KeyboardLayout.Symbols)
            return;
        shift = !shift;
        RenderKeys();
    }

    private char KeyAt(int index)
    {
        var rows = layout switch
        {
            KeyboardLayout.Korean => shift ? KoreanShift : Korean,
            KeyboardLayout.Symbols => Symbols,
            _ => shift ? EnglishShift : English
        };
        return rows[index / Columns][index % Columns];
    }

    private void RenderKeys()
    {
        for (var index = 0; index < keys.Length; index++)
        {
            keys[index].Text = KeyAt(index).ToString();
            PaintKey(index, index == selected);
        }
        layoutButton.Text = layout switch
        {
            KeyboardLayout.Korean => "Y  한글",
            KeyboardLayout.Symbols => "Y  기호",
            _ => "Y  영문"
        };
        shiftButton.Enabled = layout != KeyboardLayout.Symbols;
        shiftButton.Text = shift ? "RB  Shift 켬" : "RB  Shift";
    }

    private void PaintKey(int index, bool highlight)
    {
        var tile = keys[index];
        tile.BackColor = highlight ? SelectedColor : KeyColor;
        tile.ForeColor = highlight ? PanelColor : Color.White;
        tile.FlatAppearance.BorderColor = highlight ? SelectedColor : Color.FromArgb(55, 91, 60);
        tile.FlatAppearance.MouseOverBackColor = highlight ? SelectedColor : Color.FromArgb(44, 78, 48);
    }

    private void Insert(char value)
    {
        if (!text.Append(value))
        {
            message.Text = "한 번에 최대 240개 키를 입력할 수 있습니다.";
            return;
        }
        RenderText();
    }

    private void Backspace()
    {
        text.Backspace();
        RenderText();
    }

    private void RenderText()
    {
        var value = text.ToString();
        preview.ForeColor = value.Length == 0 ? MutedColor : Color.White;
        preview.Text = value.Length == 0 ? "짧은 문구 입력" : VisibleText(value);
        preview.AccessibleDescription = value;
        message.Text = "방향 패드 / 왼쪽 스틱  이동     A  선택";
    }

    private string VisibleText(string value)
    {
        var width = preview.ClientSize.Width - preview.Padding.Horizontal;
        if (width <= 0 || TextRenderer.MeasureText(value, preview.Font).Width <= width)
            return value;

        for (var start = 1; start < value.Length; start++)
        {
            var tail = "\u2026" + value[start..];
            if (TextRenderer.MeasureText(tail, preview.Font).Width <= width)
                return tail;
        }
        return value;
    }

    private void Commit(bool enter)
    {
        var value = text.ToString();
        if (value.Length == 0 && !enter)
            return;

        var result = deliver(target, value, enter);
        switch (result)
        {
            case TextDelivery.Complete:
                Dismiss(false);
                break;
            case TextDelivery.Partial:
                Dismiss(true);
                break;
            case TextDelivery.TargetChanged:
                Cancel();
                break;
            default:
                message.Text = "입력을 보낼 수 없습니다. 대상 창의 권한과 입력란을 확인하세요.";
                break;
        }
    }

    private void Dismiss(bool partial)
    {
        if (!Visible)
            return;
        Hide();
        target = 0;
        text.Clear();
        preview.Text = "";
        preview.AccessibleDescription = null;
        closed(partial);
    }

    private static FormButton Key(string label, Action action)
    {
        var button = new FormButton
        {
            Text = label, Dock = DockStyle.Fill, BackColor = KeyColor, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Margin = new Padding(2), TabStop = false
        };
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Color.FromArgb(55, 91, 60);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(44, 78, 48);
        button.Click += (_, _) => action();
        return button;
    }
}
