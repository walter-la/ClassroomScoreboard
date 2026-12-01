using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using ClassroomScoreboard.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClassroomScoreboard;

public sealed class TeamRow(Team team, int number) : ObservableObject
{
    private Team team = team;
    public Guid Id => team.Id;
    public int Number { get; } = number;
    public string Name => team.Name;
    public int Score => team.Score;
    public string EditLabel => $"編輯第 {Number} 組名稱";
    public Brush Accent { get; } = BrushFrom(team.Color);

    public void Update(Team updated)
    {
        if (team == updated)
            return;
        var old = team;
        team = updated;
        if (old.Name != team.Name)
            OnPropertyChanged(nameof(Name));
        if (old.Score != team.Score)
            OnPropertyChanged(nameof(Score));
    }

    private static Brush BrushFrom(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}

public sealed record FilterOption<T>(T Value, string Label);

public sealed class ShortcutOption(ScoreShortcut shortcut, ScoreboardViewModel model) : ObservableObject
{
    public ScoreShortcut Shortcut { get; } = shortcut;
    public bool IsDeduction => Delta < 0;
    public int Delta => model.Settings.Shortcuts.Delta(Shortcut);
    public string ButtonLabel => Delta.ToString("+#;−#", CultureInfo.InvariantCulture);
    public string SettingLabel => Shortcut switch
    {
        ScoreShortcut.CustomPlus => "自訂加分",
        ScoreShortcut.CustomMinus => "自訂扣分",
        _ => ButtonLabel
    };

    public bool IsShown
    {
        get => model.Settings.Shortcuts.Shows(Shortcut);
        set => model.SetShortcutVisibility(Shortcut, value);
    }

    public bool CanToggle => IsDeduction || !IsShown ||
        (model.Settings.Shortcuts.Visible & ScoreShortcuts.Positive & ~Shortcut) != 0;

    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsShown));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(ButtonLabel));
    }
}

public sealed class ScoreboardViewModel : ObservableObject
{
    private readonly Scoreboard board;
    private readonly SaveQueue queue;
    private readonly StateStore store;
    private readonly Dispatcher dispatcher;
    private string saveStatus;
    private string inputStatus = "";
    private string search = "";
    private FilterOption<OperationKind?>? kindFilter;
    private FilterOption<Guid?>? teamFilter;
    private DateTimeOffset? lastSaved;
    private bool savingFailed;

    public ScoreboardViewModel(StateStore store, Dispatcher dispatcher)
    {
        this.store = store;
        this.dispatcher = dispatcher;
        var load = store.Load();
        IsWritable = !load.ReadOnly;
        Notice = load.Notice;
        board = new(load.State);
        var shortcuts = Enum.GetValues<ScoreShortcut>().Where(shortcut => shortcut != ScoreShortcut.None)
            .Select(shortcut => new ShortcutOption(shortcut, this)).ToArray();
        ShortcutOptions = shortcuts.ToDictionary(option => option.Shortcut.ToString());
        AddShortcuts = shortcuts.Where(option => !option.IsDeduction).ToArray();
        DeductShortcuts = shortcuts.Where(option => option.IsDeduction).ToArray();
        queue = new(store);
        queue.Completed += result => dispatcher.BeginInvoke(() => ShowSaveResult(result));
        lastSaved = load.State.SavedAt;
        saveStatus = IsWritable ? "正在載入…" : "唯讀 · 資料需要處理";

        UndoCommand = new(() => Perform(board.Undo), () => IsWritable && board.State.Undo.Count > 0);
        AddCommand = new(() => Perform(board.AddTeam), () => IsWritable);
        RemoveCommand = new(() => Perform(board.RemoveTeam), () => IsWritable && Teams.Count > 1);
        ResetCommand = new(() => Perform(board.Reset), () => IsWritable);
        RetryCommand = new(() => _ = Save(), () => IsWritable && savingFailed);
        DisplayDefaultsCommand = new(() => Settings = Settings with { Topmost = true, Background = 90, Placement = null }, () => IsWritable);

        UpdateTeams();
        foreach (var operation in board.State.History.Reverse())
            foreach (var row in HistoryRow.For(operation))
                History.Add(row);
        foreach (var row in History.Reverse())
            TrackTeam(row.Change);
        foreach (var team in Teams)
            TrackTeam(team.Id, team.Name);

        HistoryView = CollectionViewSource.GetDefaultView(History);
        HistoryView.Filter = item => item is HistoryRow row && Matches(row);
        KindFilter = Types[0];
        TeamFilter = FilterTeams[0];

        if (load.ReadOnly)
            return;
        if (load.Notice is not null)
        {
            AddHistory(board.Record(OperationKind.Recovery, load.Notice));
            store.Log(load.Notice);
        }
        AddHistory(board.Record(OperationKind.Startup, "啟動課堂分組記分板"));
        _ = Save();
    }

    public event Action<Operation>? Feedback;
    public bool IsWritable { get; }
    public string? Notice { get; }
    public ObservableCollection<TeamRow> Teams { get; } = [];
    public ObservableCollection<HistoryRow> History { get; } = [];
    public IReadOnlyDictionary<string, ShortcutOption> ShortcutOptions { get; }
    public IReadOnlyList<ShortcutOption> AddShortcuts { get; }
    public IReadOnlyList<ShortcutOption> DeductShortcuts { get; }
    public ICollectionView HistoryView { get; }
    public ObservableCollection<FilterOption<Guid?>> FilterTeams { get; } = [new(null, "全部組別")];
    public IReadOnlyList<FilterOption<OperationKind?>> Types { get; } =
        [new(null, "全部操作"), .. Enum.GetValues<OperationKind>().Select(kind => new FilterOption<OperationKind?>(kind, Operation.Label(kind)))];
    public IReadOnlyList<FilterOption<Motion>> Motions { get; } =
        [new(Motion.Subtle, "輕微"), new(Motion.Normal, "一般"), new(Motion.Lively, "活潑")];
    public RelayCommand UndoCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand RetryCommand { get; }
    public RelayCommand DisplayDefaultsCommand { get; }
    public string DirectoryPath => store.DirectoryPath;
    public string TeamCount => $"{Teams.Count} 組";
    public string LastSaved => lastSaved?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") ?? "—";
    public string SaveStatus { get => saveStatus; private set => SetProperty(ref saveStatus, value); }
    public string InputStatus { get => inputStatus; set => SetProperty(ref inputStatus, value); }

    public string Search
    {
        get => search;
        set { if (SetProperty(ref search, value)) HistoryView.Refresh(); }
    }

    public FilterOption<OperationKind?>? KindFilter
    {
        get => kindFilter;
        set { if (SetProperty(ref kindFilter, value)) HistoryView.Refresh(); }
    }

    public FilterOption<Guid?>? TeamFilter
    {
        get => teamFilter;
        set { if (SetProperty(ref teamFilter, value)) HistoryView.Refresh(); }
    }

    public AppSettings Settings
    {
        get => board.State.Settings;
        private set => UpdateSettings(value, OperationKind.Settings);
    }

    public bool Topmost { get => Settings.Topmost; set => Settings = Settings with { Topmost = value }; }
    public double BackgroundLevel { get => Settings.Background; set => Settings = Settings with { Background = (int)Math.Round(value) }; }
    public bool Animate { get => Settings.Animate; set => Settings = Settings with { Animate = value }; }
    public Motion Intensity { get => Settings.Intensity; set => Settings = Settings with { Intensity = value }; }
    public bool Audio { get => Settings.Audio; set => Settings = Settings with { Audio = value }; }
    public double Volume { get => Settings.Volume; set => Settings = Settings with { Volume = (int)Math.Round(value) }; }
    public bool UndoAudio { get => Settings.UndoAudio; set => Settings = Settings with { UndoAudio = value }; }
    public bool ResetAudio { get => Settings.ResetAudio; set => Settings = Settings with { ResetAudio = value }; }
    public string PinLabel => Topmost ? "置頂中" : "已取消置頂";

    public void Score(Guid id, ScoreShortcut shortcut)
    {
        var shortcuts = Settings.Shortcuts;
        if (shortcuts.Shows(shortcut))
            Perform(() => board.Score(id, shortcuts.Delta(shortcut)));
    }

    public bool Rename(Guid id, string name)
    {
        Perform(() => board.Rename(id, name));
        return string.IsNullOrEmpty(InputStatus);
    }

    public void SetCustomShortcuts(int add, int deduct)
    {
        var current = Settings.Shortcuts;
        if (current.CustomAdd != add || current.CustomDeduct != deduct)
            Settings = Settings with { ShortcutPreferences = current with { CustomAdd = add, CustomDeduct = deduct } };
    }

    internal void SetShortcutVisibility(ScoreShortcut shortcut, bool visible)
    {
        var current = Settings.Shortcuts;
        var selection = visible ? current.Visible | shortcut : current.Visible & ~shortcut;
        if ((selection & ScoreShortcuts.Positive) != 0 && selection != current.Visible)
            Settings = Settings with { ShortcutPreferences = current with { Visible = selection } };
    }

    public void SetPlacement(WindowPlacement placement) => UpdateSettings(Settings with { Placement = placement }, OperationKind.Window);

    public Task<SaveResult> CloseAsync(bool addEvent)
    {
        if (addEvent)
            AddHistory(board.Record(OperationKind.Shutdown, "正常關閉課堂分組記分板"));
        return Save();
    }

    private void Perform(Func<Operation?> action)
    {
        if (!IsWritable)
            return;
        InputStatus = "";
        try
        {
            if (action() is not { } operation)
                return;
            UpdateTeams();
            AddHistory(operation);
            UndoCommand.NotifyCanExecuteChanged();
            _ = Save();
            Feedback?.Invoke(operation);
        }
        catch (OverflowException)
        {
            InputStatus = "分數超出可表示範圍，本次計分未套用。";
        }
        catch (ArgumentException exception)
        {
            InputStatus = exception.Message;
        }
    }

    private void UpdateSettings(AppSettings settings, OperationKind kind)
    {
        var previous = Settings;
        if (!IsWritable || board.ChangeSettings(settings, kind) is not { } operation)
            return;
        AddHistory(operation);
        OnPropertyChanged(nameof(Settings));
        if (kind != OperationKind.Window)
            foreach (var property in new[] { nameof(Topmost), nameof(PinLabel), nameof(BackgroundLevel), nameof(Animate),
                nameof(Intensity), nameof(Audio), nameof(Volume), nameof(UndoAudio), nameof(ResetAudio) })
                OnPropertyChanged(property);
        if (previous.Shortcuts != settings.Shortcuts)
            foreach (var option in ShortcutOptions.Values)
                option.Refresh();
        _ = Save();
    }

    private void UpdateTeams()
    {
        var teams = board.State.Teams;
        while (Teams.Count > teams.Length)
            Teams.RemoveAt(Teams.Count - 1);
        for (var index = 0; index < teams.Length; index++)
        {
            var team = teams[index];
            if (index == Teams.Count)
                Teams.Add(new(team, index + 1));
            else if (Teams[index].Id != team.Id)
                Teams[index] = new(team, index + 1);
            else
                Teams[index].Update(team);
        }
        OnPropertyChanged(nameof(TeamCount));
        RemoveCommand.NotifyCanExecuteChanged();
    }

    private void AddHistory(Operation operation)
    {
        foreach (var row in HistoryRow.For(operation).Reverse())
        {
            History.Insert(0, row);
            TrackTeam(row.Change);
        }
    }

    private void TrackTeam(TeamChange? change)
    {
        if (change is not null)
            TrackTeam(change.TeamId, change.TeamName);
    }

    private void TrackTeam(Guid id, string name)
    {
        for (var index = 1; index < FilterTeams.Count; index++)
        {
            var existing = FilterTeams[index];
            if (existing.Value != id)
                continue;
            if (existing.Label != name)
            {
                var replacement = new FilterOption<Guid?>(id, name);
                var selected = TeamFilter?.Value == id;
                FilterTeams[index] = replacement;
                if (selected)
                    TeamFilter = replacement;
            }
            return;
        }
        FilterTeams.Add(new(id, name));
    }

    private bool Matches(HistoryRow row)
    {
        if (KindFilter?.Value is OperationKind kind && row.Operation.Kind != kind)
            return false;
        if (TeamFilter?.Value is Guid team && row.Change?.TeamId != team)
            return false;
        var query = Search.Trim();
        return query.Length == 0 || new[] { row.Name, row.Type, row.Description, row.Time,
            row.Sequence.ToString(CultureInfo.InvariantCulture), row.Operation.Id.ToString() }
            .Any(text => text.Contains(query, StringComparison.CurrentCultureIgnoreCase));
    }

    private Task<SaveResult> Save()
    {
        SaveStatus = "正在自動儲存…";
        return queue.Submit(board.State);
    }

    private void ShowSaveResult(SaveResult result)
    {
        if (result.Error is { } error)
        {
            if (!savingFailed)
                AddHistory(board.Record(OperationKind.SaveFailure, $"未儲存：{error}"));
            savingFailed = true;
            SaveStatus = "尚未儲存 · " + error;
        }
        else
        {
            lastSaved = result.SavedAt;
            OnPropertyChanged(nameof(LastSaved));
            var latest = board.State.History[^1].Sequence;
            savingFailed = savingFailed && result.Sequence < latest;
            SaveStatus = result.Sequence == latest ? "已自動儲存" :
                savingFailed ? "尚有異動未儲存" : "正在自動儲存…";
        }
        RetryCommand.NotifyCanExecuteChanged();
    }
}
