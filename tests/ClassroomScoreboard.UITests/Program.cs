using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

if (args.Length != 2)
    throw new ArgumentException("Specify the published EXE and a directory for test evidence.");

var exe = Path.GetFullPath(args[0]);
var evidence = Directory.CreateDirectory(args[1]).FullName;
var scratch = Directory.CreateDirectory(Path.Combine(evidence, $"scratch-{Guid.NewGuid():N}"));
Environment.SetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR", Path.Combine(evidence, "bundle"));
using var backdrop = new NeutralBackdrop();
using var automation = new UIA3Automation();
Process? process = null;
try
{
    process = Start();
    var window = MainWindow(process);
    var boardWidth = window.BoundingRectangle.Width;
    var boardState = WaitState(state => state.GetProperty("history").GetArrayLength() > 0);
    Assert(boardState.GetProperty("teams").GetArrayLength() == 6, "fresh data has six teams");
    Assert(boardState.GetProperty("teams").EnumerateArray().All(team => team.GetProperty("score").GetInt32() == 0), "initial scores are zero");
    Assert(window.Patterns.Window.Pattern.IsTopmost.Value, "default window is topmost");
    Assert(!Element(window, "還原上一步").IsEnabled, "Undo disabled on startup");
    Assert(Names(window, "+1", ControlType.Button).Length == 6, "each initial team has a point button");
    Assert(new[] { "+5", "+10", "−1" }.All(label => Names(window, label, ControlType.Button).Length == 6) &&
        Names(window, "−5", ControlType.Button).Length == 0, "default shortcuts are +1, +5, +10 and −1");
    var dpiScale = DesktopInfo.GetDpiForWindow(process.MainWindowHandle) / 96d;
    Assert(boardWidth / dpiScale < 760, "default four-shortcut window opens at a compact width");
    Console.WriteLine($"Display {Screen.PrimaryScreen!.Bounds.Width}×{Screen.PrimaryScreen.Bounds.Height}, DPI {DesktopInfo.GetDpiForWindow(process.MainWindowHandle)}.");
    Capture(window, "01-scoreboard.png");

    var initialTeams = boardState.GetProperty("teams").GetRawText();
    var removeTeam = Element(window, "減少組別").AsButton();
    var undo = Element(window, "還原上一步").AsButton();
    for (var round = 0; round < 5; round++)
    {
        for (var team = 0; team < 4; team++)
            removeTeam.Invoke();
        WaitState(state => state.GetProperty("teams").GetArrayLength() == 2);
        for (var team = 0; team < 4; team++)
            undo.Invoke();

        var restored = WaitState(state => state.GetProperty("teams").GetArrayLength() == 6);
        if (process.HasExited)
            throw new InvalidOperationException($"Scoreboard exited after Undo ({process.ExitCode:X8}).");
        if (restored.GetProperty("teams").GetRawText() != initialTeams)
            throw new InvalidOperationException("Undo did not restore the original teams.");
    }
    Assert(!undo.IsEnabled && Names(window, "+1", ControlType.Button).Length == 6,
        "20 rapid Undo actions restore teams with animations enabled and leave the window responsive");
    Assert(Names(window, "還原", ControlType.Text).Length > 0, "restored rows still receive Undo feedback");

    var original = window.BoundingRectangle;
    Drag(new Point(original.Left + 270, original.Top + 30), new Point(original.Left + 350, original.Top + 85));
    Until(() => window.BoundingRectangle.Left >= original.Left + 65, "drag move");
    var moved = window.BoundingRectangle;
    Drag(new Point(moved.Right - 3, moved.Top + moved.Height / 2), new Point(moved.Right + 105, moved.Top + moved.Height / 2));
    Until(() => window.BoundingRectangle.Width >= moved.Width + 75, "drag resize");
    Drag(new Point(window.BoundingRectangle.Right - 3, moved.Top + moved.Height / 2),
        new Point(moved.Right - 3, moved.Top + moved.Height / 2));
    Until(() => Math.Abs(window.BoundingRectangle.Width - moved.Width) <= 4, "return to original width");
    boardWidth = window.BoundingRectangle.Width;
    Console.WriteLine("PASS drag and resize by desktop pointer input");

    Invoke(window, "切換永遠置頂");
    Until(() => !window.Patterns.Window.Pattern.IsTopmost.Value, "topmost turns off");
    Invoke(window, "切換永遠置頂");
    Until(() => window.Patterns.Window.Pattern.IsTopmost.Value, "topmost turns on");

    var initialButton = Names(window, "+1", ControlType.Button)[0].BoundingRectangle;
    Invoke(window, "最大化");
    Until(() => window.Patterns.Window.Pattern.WindowVisualState.Value == WindowVisualState.Maximized, "maximize");
    if (window.BoundingRectangle.Width > boardWidth + 40)
    {
        var enlargedButton = Names(window, "+1", ControlType.Button)[0].BoundingRectangle;
        Assert(enlargedButton.Width > initialButton.Width &&
            Math.Abs((double)enlargedButton.Width / enlargedButton.Height - (double)initialButton.Width / initialButton.Height) < 0.09,
            "scoreboard controls scale up proportionally");
    }
    Capture(window, "02-maximized.png");
    Invoke(window, "還原視窗");
    Until(() => window.Patterns.Window.Pattern.WindowVisualState.Value == WindowVisualState.Normal, "restore");
    Assert(Math.Abs(window.BoundingRectangle.Width - boardWidth) <= 2, "restore width");

    var initialScoreLeft = ScoreColumns(window)[0];
    Invoke(window, "編輯第 1 組名稱");
    var longEditor = Element(window, "組別名稱").AsTextBox();
    longEditor.Text = "全班科學探索超長隊伍名稱";
    Keyboard.Type(VirtualKeyShort.RETURN);
    Until(() => ScoreColumns(window) is { Length: 6 } columns &&
        columns[0] >= initialScoreLeft + 40 && columns.All(left => Math.Abs(left - columns[0]) <= 2),
        "scores align to the longest name");
    Console.WriteLine("PASS all six scores shift together when a longer team name is saved");

    Invoke(window, "編輯第 1 組名稱");
    var editor = Element(window, "組別名稱").AsTextBox();
    editor.Text = "藍鯨隊";
    Keyboard.Type(VirtualKeyShort.RETURN);
    WaitState(state => FirstTeam(state).GetProperty("name").GetString() == "藍鯨隊");
    Invoke(window, "編輯第 1 組名稱");
    var cancelledEdit = Element(window, "組別名稱").AsTextBox();
    cancelledEdit.Text = "取消的名稱";
    Keyboard.Type(VirtualKeyShort.ESCAPE);
    Assert(Names(window, "藍鯨隊", ControlType.Text).Length == 1, "Escape cancels rename");

    var first = Names(window, "+1", ControlType.Button)[0].AsButton();
    for (var click = 0; click < 100; click++)
        first.Invoke();
    var rapid = WaitState(state => Score(state) == 100);
    Capture(window, "07-add-feedback.png");
    Assert(rapid.GetProperty("history").EnumerateArray().Count(op => op.GetProperty("kind").GetString() == "AddPoints") == 100,
        "100 UI invocations retained as 100 events");
    Invoke(window, "還原上一步");
    WaitState(state => Score(state) == 99);
    Invoke(window, "重設分數");
    WaitState(state => Score(state) == 0);
    Invoke(window, "還原上一步");
    WaitState(state => Score(state) == 99);

    Names(window, "−1", ControlType.Button)[0].AsButton().Invoke();
    WaitState(state => Score(state) == 98);
    Capture(window, "08-deduct-feedback.png");
    Invoke(window, "還原上一步");
    WaitState(state => Score(state) == 99);

    for (var index = 0; index < 3; index++)
        Invoke(window, "新增組別");
    WaitState(state => state.GetProperty("teams").GetArrayLength() == 9);
    Capture(window, "03-many-teams.png");
    for (var index = 0; index < 8; index++)
        Invoke(window, "減少組別");
    WaitState(state => state.GetProperty("teams").GetArrayLength() == 1);
    Assert(!Element(window, "減少組別").IsEnabled, "cannot remove final team");
    Capture(window, "04-one-team.png");

    SelectTab(window, "操作紀錄");
    Assert(Names(window, "+1", ControlType.Button).Length == 0, "history tab hides scoreboard");
    Capture(window, "05-history.png");
    Element(window, "搜尋操作紀錄").AsTextBox().Text = "藍鯨隊";
    Until(() => Element(window, "操作紀錄表格").AsDataGridView().Rows.Length > 0, "history search returns rows");

    var fourShortcutWidth = window.BoundingRectangle.Width;
    SelectTab(window, "設定");
    Assert(Names(window, "操作紀錄表格", ControlType.DataGrid).Length == 0, "settings tab hides history");
    Option(window, "+5").IsChecked = false;
    Option(window, "+10").IsChecked = false;
    Option(window, "−1").IsChecked = false;
    Assert(!Option(window, "+1").IsEnabled && Option(window, "+1").IsChecked == true,
        "last visible plus button cannot be hidden");
    WaitState(state => state.GetProperty("settings").GetProperty("shortcutPreferences").GetProperty("visible").GetString() == "PlusOne");
    SelectTab(window, "記分板");
    Until(() => window.BoundingRectangle.Width <= fourShortcutWidth - 100 * dpiScale, "window contracts when three shortcuts are hidden");
    var oneShortcutWidth = window.BoundingRectangle.Width;
    Capture(window, "10-single-shortcut.png");
    Until(() => Names(window, "+1", ControlType.Button).Length == 1 &&
        new[] { "+5", "+10", "−1" }.All(label => Names(window, label, ControlType.Button).Length == 0),
        "unchecked shortcuts are hidden on the scoreboard");
    Console.WriteLine("PASS unchecked shortcuts are hidden on the scoreboard");

    SelectTab(window, "設定");
    foreach (var label in new[] { "+5", "+10", "−1", "−5", "−10", "自訂加分", "自訂扣分" })
        Option(window, label).IsChecked = true;
    Names(window, "背景不透明度", ControlType.Slider).Single().Patterns.RangeValue.Pattern.SetValue(78);
    Names(window, "音量", ControlType.Slider).Single().Patterns.RangeValue.Pattern.SetValue(20);
    Element(window, "分數異動動畫").AsCheckBox().IsChecked = false;
    Element(window, "分數異動音效").AsCheckBox().IsChecked = false;
    var shortcut = Names(window, "自訂加分分值", ControlType.Edit).Single().AsTextBox();
    shortcut.Focus();
    shortcut.Text = "4";
    Keyboard.Type(VirtualKeyShort.RETURN);
    var deduct = Names(window, "自訂扣分分值", ControlType.Edit).Single().AsTextBox();
    deduct.Focus();
    deduct.Text = "7";
    Keyboard.Type(VirtualKeyShort.RETURN);
    WaitState(state => state.GetProperty("settings").GetProperty("shortcutPreferences").GetProperty("visible").GetString() ==
            "PlusOne, PlusFive, PlusTen, CustomPlus, MinusOne, MinusFive, MinusTen, CustomMinus" &&
        state.GetProperty("settings").GetProperty("shortcutPreferences").GetProperty("customAdd").GetInt32() == 4 &&
        state.GetProperty("settings").GetProperty("shortcutPreferences").GetProperty("customDeduct").GetInt32() == 7 &&
        state.GetProperty("settings").GetProperty("background").GetInt32() == 78 &&
        state.GetProperty("settings").GetProperty("volume").GetInt32() == 20 &&
        !state.GetProperty("settings").GetProperty("animate").GetBoolean() &&
        !state.GetProperty("settings").GetProperty("audio").GetBoolean());
    Capture(window, "06-settings.png");

    SelectTab(window, "記分板");
    Until(() => window.BoundingRectangle.Width >= oneShortcutWidth + 250 * dpiScale, "window expands when more shortcuts are shown");
    Capture(window, "09-all-shortcuts.png");
    var allShortcuts = new[] { "PlusOne", "PlusFive", "PlusTen", "CustomPlus", "MinusOne", "MinusFive", "MinusTen", "CustomMinus" };
    Until(() => allShortcuts.All(id => Shortcut(window, id) is { BoundingRectangle.Width: > 0 }),
        "all eight shortcuts can be enabled together");
    var firstShortcut = Shortcut(window, "PlusOne")!.BoundingRectangle;
    var lastShortcut = Shortcut(window, "CustomMinus")!.BoundingRectangle;
    var scoreBounds = window.FindFirstDescendant(condition => condition.ByAutomationId("TeamScore"))!.BoundingRectangle;
    Assert(Math.Abs(firstShortcut.Top - lastShortcut.Top) <= 2 && firstShortcut.Left - scoreBounds.Right < 72 * dpiScale,
        "shortcuts stay in one row near the score");
    Shortcut(window, "MinusFive")!.Click();
    WaitState(state => Score(state) == 94);
    Shortcut(window, "MinusTen")!.Click();
    WaitState(state => Score(state) == 84);
    Shortcut(window, "CustomMinus")!.Click();
    WaitState(state => Score(state) == 77);
    for (var move = 0; move < 3; move++)
        Invoke(window, "還原上一步");
    WaitState(state => Score(state) == 99);
    Shortcut(window, "CustomPlus")!.Click();
    WaitState(state => Score(state) == 103);
    var eightShortcutWidth = window.BoundingRectangle.Width;
    Console.WriteLine("PASS eight shortcuts fit the row and all four new shortcuts apply their configured scores");

    Invoke(window, "最小化");
    Until(() => window.Patterns.Window.Pattern.WindowVisualState.Value == WindowVisualState.Minimized, "minimize");
    using (var duplicate = Start())
    {
        Assert(duplicate.WaitForExit(7000) && duplicate.ExitCode == 0, "duplicate exits");
        Until(() => window.Patterns.Window.Pattern.WindowVisualState.Value != WindowVisualState.Minimized, "duplicate restores existing window");
    }

    Invoke(window, "關閉");
    Assert(process.WaitForExit(7000) && process.ExitCode == 0, "normal close saves and exits");
    WaitState(state => state.GetProperty("history").EnumerateArray().Last().GetProperty("kind").GetString() == "Shutdown");
    process.Dispose();
    process = Start();
    window = MainWindow(process);
    Assert(Shortcut(window, "CustomPlus") is { BoundingRectangle.Width: > 0 } &&
        Shortcut(window, "CustomMinus") is { BoundingRectangle.Width: > 0 },
        "one team and both custom shortcuts restored, scoreboard selected");
    Assert(Math.Abs(window.BoundingRectangle.Width - eightShortcutWidth) <= 3, "compact window width is restored");
    Assert(WaitState(state => Score(state) == 103).GetProperty("teams").GetArrayLength() == 1, "persisted score and teams");
    Invoke(window, "還原上一步");
    WaitState(state => Score(state) == 99);
    process.Kill();
    Assert(process.WaitForExit(7000), "force termination");
    process.Dispose();

    process = Start();
    window = MainWindow(process);
    WaitState(state => Score(state) == 99);
    Console.WriteLine("PASS FlaUI Windows 11 single-file smoke, rapid input, settings, undo, close/restart, force exit, and single instance.");
}
finally
{
    if (process is not null)
    {
        if (!process.HasExited)
        {
            process.CloseMainWindow();
            if (!process.WaitForExit(5000))
                process.Kill();
            process.WaitForExit(5000);
        }
        process.Dispose();
    }
    scratch.Delete(recursive: true);
}

Process Start()
{
    var info = new ProcessStartInfo(exe);
    info.ArgumentList.Add("--data-directory");
    info.ArgumentList.Add(scratch.FullName);
    return Process.Start(info) ?? throw new InvalidOperationException("EXE launch failed.");
}

Window MainWindow(Process app)
{
    Until(() =>
    {
        app.Refresh();
        return !app.HasExited && app.MainWindowHandle != IntPtr.Zero;
    }, "published EXE creates a native window");
    return automation.FromHandle(app.MainWindowHandle).AsWindow();
}

JsonElement WaitState(Func<JsonElement, bool> matches)
{
    JsonElement root = default;
    Until(() =>
    {
        try
        {
            using var stream = File.Open(Path.Combine(scratch.FullName, "state.json"), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream);
            if (!matches(document.RootElement))
                return false;
            root = document.RootElement.Clone();
            return true;
        }
        catch (IOException) { return false; }
    }, "expected state was committed");
    return root;
}

void Capture(Window window, string file)
{
    window.SetForeground();
    Thread.Sleep(220);
    window.CaptureToFile(Path.Combine(evidence, file));
}

static void Drag(Point from, Point to)
{
    Mouse.MoveTo(from);
    Mouse.Down(MouseButton.Left);
    try
    {
        for (var step = 1; step <= 8; step++)
        {
            Mouse.MoveTo(new Point(from.X + (to.X - from.X) * step / 8, from.Y + (to.Y - from.Y) * step / 8));
            Thread.Sleep(28);
        }
    }
    finally
    {
        Mouse.Up(MouseButton.Left);
    }
}

static JsonElement FirstTeam(JsonElement state) => state.GetProperty("teams")[0];
static int Score(JsonElement state) => FirstTeam(state).GetProperty("score").GetInt32();

static int[] ScoreColumns(Window window) => window.FindAllDescendants(condition => condition.ByAutomationId("TeamScore"))
    .Select(score => score.BoundingRectangle.Left).ToArray();

static FlaUI.Core.AutomationElements.CheckBox Option(Window window, string label) =>
    Names(window, label, ControlType.CheckBox).Single().AsCheckBox();

static FlaUI.Core.AutomationElements.Button? Shortcut(Window window, string id) =>
    window.FindFirstDescendant(condition => condition.ByAutomationId(id))?.AsButton();

static AutomationElement[] Names(Window window, string name, ControlType type) =>
    window.FindAllDescendants(condition => condition.ByName(name).And(condition.ByControlType(type)));

static AutomationElement Element(Window window, string name) =>
    window.FindFirstDescendant(condition => condition.ByName(name)) ??
    throw new InvalidOperationException($"Control not found: {name}");

static void Invoke(Window window, string name) => Element(window, name).AsButton().Invoke();

static void SelectTab(Window window, string name)
{
    Element(window, name).AsTabItem().Select();
    Thread.Sleep(170);
}

static void Assert(bool passes, string description)
{
    if (!passes)
        throw new InvalidOperationException(description);
    Console.WriteLine($"PASS {description}");
}

static void Until(Func<bool> passes, string description)
{
    var clock = Stopwatch.StartNew();
    while (clock.Elapsed < TimeSpan.FromSeconds(12))
    {
        if (passes())
            return;
        Thread.Sleep(50);
    }
    throw new TimeoutException(description);
}

internal static class DesktopInfo
{
    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr handle);
}
