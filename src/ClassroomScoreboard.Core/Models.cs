using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace ClassroomScoreboard.Core;

public sealed record Team(Guid Id, string Name, int Score, string Color);

public enum Motion { Subtle, Normal, Lively }

public sealed record WindowPlacement(double X, double Y, double Width, double Height, double? BoardDesignWidth = null);

[Flags]
public enum ScoreShortcut
{
    None = 0,
    PlusOne = 1, PlusFive = 2, PlusTen = 4, CustomPlus = 8,
    MinusOne = 16, MinusFive = 32, MinusTen = 64, CustomMinus = 128
}

public sealed record ScoreShortcuts(ScoreShortcut Visible, int CustomAdd = 3, int CustomDeduct = 3)
{
    public const ScoreShortcut Positive = ScoreShortcut.PlusOne | ScoreShortcut.PlusFive |
        ScoreShortcut.PlusTen | ScoreShortcut.CustomPlus;
    private const ScoreShortcut All = Positive | ScoreShortcut.MinusOne | ScoreShortcut.MinusFive |
        ScoreShortcut.MinusTen | ScoreShortcut.CustomMinus;

    [JsonIgnore]
    public bool IsValid => (Visible & Positive) != 0 && (Visible & ~All) == 0 &&
        IsValidAmount(CustomAdd) && IsValidAmount(CustomDeduct);

    public static bool IsValidAmount(int value) => value is >= 1 and <= 9999;
    public bool Shows(ScoreShortcut shortcut) => (Visible & shortcut) != 0;

    public int Delta(ScoreShortcut shortcut) => shortcut switch
    {
        ScoreShortcut.PlusOne => 1,
        ScoreShortcut.PlusFive => 5,
        ScoreShortcut.PlusTen => 10,
        ScoreShortcut.CustomPlus => CustomAdd,
        ScoreShortcut.MinusOne => -1,
        ScoreShortcut.MinusFive => -5,
        ScoreShortcut.MinusTen => -10,
        ScoreShortcut.CustomMinus => -CustomDeduct,
        _ => throw new ArgumentOutOfRangeException(nameof(shortcut))
    };

    internal static ScoreShortcuts FromLegacy(int addOne, int addTwo, int addThree, int deduct)
    {
        var visible = deduct switch
        {
            1 => ScoreShortcut.MinusOne, 5 => ScoreShortcut.MinusFive, 10 => ScoreShortcut.MinusTen,
            _ => ScoreShortcut.CustomMinus
        };
        int? customAdd = null;
        foreach (var value in new[] { addOne, addTwo, addThree })
        {
            visible |= value switch
            {
                1 => ScoreShortcut.PlusOne, 5 => ScoreShortcut.PlusFive, 10 => ScoreShortcut.PlusTen,
                _ => ScoreShortcut.CustomPlus
            };
            if (value is not (1 or 5 or 10))
                customAdd ??= value;
        }
        return new(visible, customAdd ?? 3, visible.HasFlag(ScoreShortcut.CustomMinus) ? deduct : 3);
    }
}

public sealed record AppSettings
{
    public bool Topmost { get; init; } = true;
    public int Background { get; init; } = 90;
    public WindowPlacement? Placement { get; init; }
    public int AddOne { get; init; } = 1;
    public int AddTwo { get; init; } = 5;
    public int AddThree { get; init; } = 10;
    public int Deduct { get; init; } = 1;
    public ScoreShortcuts? ShortcutPreferences { get; init; }
    public bool Animate { get; init; } = true;
    public Motion Intensity { get; init; } = Motion.Normal;
    public bool Audio { get; init; } = true;
    public int Volume { get; init; } = 70;
    public bool UndoAudio { get; init; } = true;
    public bool ResetAudio { get; init; } = true;

    [JsonIgnore]
    public ScoreShortcuts Shortcuts => ShortcutPreferences ?? ScoreShortcuts.FromLegacy(AddOne, AddTwo, AddThree, Deduct);

    public bool IsValid =>
        Background is >= 40 and <= 100 && Volume is >= 0 and <= 100 &&
        ScoreShortcuts.IsValidAmount(AddOne) && ScoreShortcuts.IsValidAmount(AddTwo) &&
        ScoreShortcuts.IsValidAmount(AddThree) && ScoreShortcuts.IsValidAmount(Deduct) &&
        Shortcuts.IsValid && Enum.IsDefined(Intensity) &&
        (Placement is null || (double.IsFinite(Placement.X) && double.IsFinite(Placement.Y) &&
         double.IsFinite(Placement.Width) && double.IsFinite(Placement.Height) &&
         Placement.Width > 0 && Placement.Height > 0 &&
         (Placement.BoardDesignWidth is not double boardWidth || (double.IsFinite(boardWidth) && boardWidth > 0))));
}

public enum OperationKind { AddPoints, DeductPoints, Rename, AddTeam, RemoveTeam, Reset, Undo, Settings, Window, Startup, Shutdown, Recovery, SaveFailure }

public sealed record TeamChange(Team? Before, Team? After)
{
    public Guid TeamId => (After ?? Before)!.Id;
    public string TeamName => (After ?? Before)!.Name;
    public long? Delta => Before is not null && After is not null ? (long)After.Score - Before.Score : null;
}

public sealed record Operation(Guid Id, long Sequence, DateTimeOffset Time, OperationKind Kind,
    string Description, ImmutableArray<TeamChange> Changes, Guid? Undoes = null,
    AppSettings? PreviousSettings = null, AppSettings? NewSettings = null)
{
    public static string Label(OperationKind kind) => kind switch
    {
        OperationKind.AddPoints => "加分",
        OperationKind.DeductPoints => "扣分",
        OperationKind.Rename => "編輯組名",
        OperationKind.AddTeam => "新增組別",
        OperationKind.RemoveTeam => "減少組別",
        OperationKind.Reset => "重設分數",
        OperationKind.Undo => "還原上一步",
        OperationKind.Settings => "變更設定",
        OperationKind.Window => "視窗位置與大小",
        OperationKind.Startup => "啟動",
        OperationKind.Shutdown => "關閉",
        OperationKind.Recovery => "資料復原",
        OperationKind.SaveFailure => "儲存失敗",
        _ => kind.ToString()
    };
}

public sealed record UndoEntry(Guid OperationId, ImmutableArray<Team> Teams);

public sealed record ScoreboardState(int SchemaVersion, ImmutableArray<Team> Teams, AppSettings Settings,
    ImmutableList<Operation> History, ImmutableList<UndoEntry> Undo, DateTimeOffset? SavedAt)
{
    public const int CurrentSchema = 1;
    private static readonly string[] Colors = ["#61C8FF", "#FF83C9", "#76EDAF", "#F9CD65", "#B9A4FF", "#56E4E8", "#FFA077", "#BDEB76"];

    public static Team NewTeam(int number) =>
        new(Guid.NewGuid(), $"第 {number} 組", 0, Colors[(number - 1) % Colors.Length]);

    public static ScoreboardState Create() =>
        new(CurrentSchema, [.. Enumerable.Range(1, 6).Select(NewTeam)], new(), [], [], null);
}
