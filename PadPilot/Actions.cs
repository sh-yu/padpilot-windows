namespace PadPilot;

internal enum ActionKey
{
    None, LeftClick, RightClick, MiddleClick, Enter, Escape, Tab, Space, Backspace,
    Up, Down, Left, Right, PageUp, PageDown, Home, End, Shift, Ctrl, Alt, Windows,
    VolumeUp, VolumeDown, Mute, PlayPause, PreviousTrack, NextTrack, OnScreenKeyboard,
    WebBack, WebForward, AddressBar, PreviousTab, NextTab, NewTab, CloseTab, ReopenTab,
    FindOnPage, Reload, ZoomIn, ZoomOut, ZoomReset, Bookmark, Downloads, History,
    PageTop, PageBottom, Copy, Paste, SelectAll, AddressAndKeyboard, ScrollUp, ScrollDown,
    PadKeyboard, AddressAndPadKeyboard
}

internal static class Actions
{
    public static bool PressOnly(ActionKey action) => action >= ActionKey.VolumeUp;

    public static bool CanRepeat(ActionKey action) => action is not (
        ActionKey.None or ActionKey.Shift or ActionKey.Ctrl or ActionKey.Alt or ActionKey.Windows or
        ActionKey.OnScreenKeyboard or ActionKey.AddressAndKeyboard or ActionKey.PadKeyboard or ActionKey.AddressAndPadKeyboard);

    // Keep the old serialized values readable, but expose only the current actions.
    public static ActionKey Current(ActionKey action) => action switch
    {
        ActionKey.OnScreenKeyboard => ActionKey.PadKeyboard,
        ActionKey.AddressAndKeyboard => ActionKey.AddressAndPadKeyboard,
        _ => action
    };

    public static string Name(ActionKey action) => Current(action) switch
    {
        ActionKey.None => "사용 안 함",
        ActionKey.LeftClick => "왼쪽 클릭",
        ActionKey.RightClick => "오른쪽 클릭",
        ActionKey.MiddleClick => "휠 클릭 / 링크 새 탭",
        ActionKey.Up => "방향키 ↑",
        ActionKey.Down => "방향키 ↓",
        ActionKey.Left => "방향키 ←",
        ActionKey.Right => "방향키 →",
        ActionKey.PageUp => "한 페이지 위로",
        ActionKey.PageDown => "한 페이지 아래로",
        ActionKey.VolumeUp => "볼륨 높이기",
        ActionKey.VolumeDown => "볼륨 낮추기",
        ActionKey.Mute => "음소거",
        ActionKey.PlayPause => "재생 / 일시정지",
        ActionKey.PreviousTrack => "이전 트랙",
        ActionKey.NextTrack => "다음 트랙",
        ActionKey.WebBack => "뒤로 가기",
        ActionKey.WebForward => "앞으로 가기",
        ActionKey.AddressBar => "주소창 포커스",
        ActionKey.PreviousTab => "이전 탭",
        ActionKey.NextTab => "다음 탭",
        ActionKey.NewTab => "새 탭",
        ActionKey.CloseTab => "탭 닫기",
        ActionKey.ReopenTab => "닫은 탭 다시 열기",
        ActionKey.FindOnPage => "페이지에서 찾기",
        ActionKey.Reload => "새로고침",
        ActionKey.ZoomIn => "페이지 확대",
        ActionKey.ZoomOut => "페이지 축소",
        ActionKey.ZoomReset => "확대율 초기화",
        ActionKey.Bookmark => "북마크 추가",
        ActionKey.Downloads => "다운로드 열기",
        ActionKey.History => "방문 기록 열기",
        ActionKey.PageTop => "페이지 맨 위",
        ActionKey.PageBottom => "페이지 맨 아래",
        ActionKey.Copy => "복사",
        ActionKey.Paste => "붙여넣기",
        ActionKey.SelectAll => "모두 선택",
        ActionKey.PadKeyboard => "PadPilot 키보드",
        ActionKey.AddressAndPadKeyboard => "주소창 + PadPilot 키보드",
        ActionKey.ScrollUp => "위로 스크롤",
        ActionKey.ScrollDown => "아래로 스크롤",
        _ => action.ToString()
    };
}
