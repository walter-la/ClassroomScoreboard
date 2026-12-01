using System.Collections.Immutable;

namespace ClassroomScoreboard.Core;

public sealed class Scoreboard(ScoreboardState state)
{
    public ScoreboardState State { get; private set; } = state;

    private sealed record Command(OperationKind Kind, string Description,
        Func<ImmutableArray<Team>, ImmutableArray<Team>> Apply);

    public Operation Score(Guid id, int difference)
    {
        if (difference == 0)
            throw new ArgumentException("計分變動須為非零整數。", nameof(difference));

        var index = IndexOf(id);
        var kind = difference > 0 ? OperationKind.AddPoints : OperationKind.DeductPoints;
        return Execute(new(kind, Operation.Label(kind), teams =>
            teams.SetItem(index, teams[index] with { Score = checked(teams[index].Score + difference) })));
    }

    public Operation? Rename(Guid id, string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 32 || name.Any(char.IsControl))
            throw new ArgumentException("組名須為 1 至 32 字且不可包含控制字元。", nameof(name));

        var index = IndexOf(id);
        if (State.Teams[index].Name == name)
            return null;
        return Execute(new(OperationKind.Rename, $"「{State.Teams[index].Name}」改為「{name}」",
            teams => teams.SetItem(index, teams[index] with { Name = name })));
    }

    public Operation AddTeam() => Execute(new(OperationKind.AddTeam, "在最後新增組別",
        teams => teams.Add(ScoreboardState.NewTeam(teams.Length + 1))));

    public Operation? RemoveTeam() => State.Teams.Length == 1 ? null :
        Execute(new(OperationKind.RemoveTeam, "移除最後一組", teams => teams.RemoveAt(teams.Length - 1)));

    public Operation Reset() => Execute(new(OperationKind.Reset, "所有組別分數歸零",
        teams => [.. teams.Select(team => team with { Score = 0 })]));

    public Operation? Undo()
    {
        if (State.Undo.Count == 0)
            return null;

        var entry = State.Undo[^1];
        var undone = State.History.First(op => op.Id == entry.OperationId);
        var history = NewOperation(OperationKind.Undo, $"撤銷「{Operation.Label(undone.Kind)}」",
            Changes(State.Teams, entry.Teams), entry.OperationId);
        State = State with { Teams = entry.Teams, Undo = State.Undo.RemoveAt(State.Undo.Count - 1),
            History = State.History.Add(history) };
        return history;
    }

    public Operation? ChangeSettings(AppSettings settings, OperationKind kind = OperationKind.Settings)
    {
        if (!settings.IsValid)
            throw new ArgumentException("設定值超出允許範圍。", nameof(settings));
        if (State.Settings == settings)
            return null;

        var operation = NewOperation(kind, Operation.Label(kind), [],
            previousSettings: State.Settings, newSettings: settings);
        State = State with { Settings = settings, History = State.History.Add(operation) };
        return operation;
    }

    public Operation Record(OperationKind kind, string description)
    {
        var operation = NewOperation(kind, description, []);
        State = State with { History = State.History.Add(operation) };
        return operation;
    }

    private Operation Execute(Command command)
    {
        var before = State.Teams;
        var after = command.Apply(before);
        var changes = Changes(before, after);
        var operation = NewOperation(command.Kind, command.Description, changes);
        var undo = changes.IsEmpty ? State.Undo : State.Undo.Add(new(operation.Id, before));
        State = State with { Teams = after, History = State.History.Add(operation), Undo = undo };
        return operation;
    }

    private int IndexOf(Guid id)
    {
        for (var index = 0; index < State.Teams.Length; index++)
            if (State.Teams[index].Id == id)
                return index;
        throw new ArgumentException("找不到組別。", nameof(id));
    }

    private Operation NewOperation(OperationKind kind, string description, ImmutableArray<TeamChange> changes,
        Guid? undoes = null, AppSettings? previousSettings = null, AppSettings? newSettings = null) =>
        new(Guid.NewGuid(), State.History.Count == 0 ? 1 : checked(State.History[^1].Sequence + 1),
            DateTimeOffset.Now, kind, description, changes, undoes, previousSettings, newSettings);

    private static ImmutableArray<TeamChange> Changes(ImmutableArray<Team> before, ImmutableArray<Team> after)
    {
        var oldTeams = before.ToDictionary(team => team.Id);
        var newTeams = after.ToDictionary(team => team.Id);
        return [.. oldTeams.Keys.Union(newTeams.Keys)
            .Select(id => new TeamChange(oldTeams.GetValueOrDefault(id), newTeams.GetValueOrDefault(id)))
            .Where(change => change.Before != change.After)];
    }
}
