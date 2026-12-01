using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassroomScoreboard.Core;

public sealed record LoadResult(ScoreboardState State, string? Notice = null, bool ReadOnly = false);

public sealed class StateStore(string directory)
{
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    public string DirectoryPath { get; } = Path.GetFullPath(directory);
    private string MainPath => Path.Combine(DirectoryPath, "state.json");
    private string BackupPath => Path.Combine(DirectoryPath, "state.backup.json");

    public LoadResult Load()
    {
        try
        {
            var primary = Read(MainPath);
            if (primary.State is not null)
                return new(primary.State);
            if (primary.Future)
                return Blocked("資料版本較新，請使用支援該版本的程式。");

            var backup = Read(BackupPath);
            if (backup.Future)
                return Blocked("備份資料版本較新，請使用支援該版本的程式。");

            if (backup.State is not null)
            {
                if (primary.Exists)
                {
                    var archive = Path.Combine(DirectoryPath, $"state.corrupt-{Guid.NewGuid():N}.json");
                    File.Move(MainPath, archive);
                }
                return new(backup.State, "已從備份復原計分資料。");
            }

            if (primary.Exists || backup.Exists)
                return Blocked("資料與備份皆無法讀取。請保留原始檔案並檢查資料目錄。");
            return new(ScoreboardState.Create());
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return Blocked($"無法讀取或復原資料：{exception.Message}");
        }
    }

    public DateTimeOffset Save(ScoreboardState state)
    {
        Directory.CreateDirectory(DirectoryPath);
        var timestamp = DateTimeOffset.Now;
        var temp = Path.Combine(DirectoryPath, $"state-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state with { SavedAt = timestamp }, Format);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(MainPath))
                File.Replace(temp, MainPath, BackupPath);
            else
                File.Move(temp, MainPath);
            return timestamp;
        }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception exception) when (IsFileError(exception)) { }
        }
    }

    public void Log(string message)
    {
        try
        {
            var logs = Directory.CreateDirectory(Path.Combine(DirectoryPath, "logs"));
            File.AppendAllText(Path.Combine(logs.FullName, "application.log"),
                $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception exception) when (IsFileError(exception)) { }
    }

    public static bool IsFileError(Exception exception) => exception is IOException or UnauthorizedAccessException;

    private static LoadResult Blocked(string message) => new(ScoreboardState.Create(), message, true);

    private static (ScoreboardState? State, bool Exists, bool Future) Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var json = JsonDocument.Parse(stream);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("schemaVersion", out var schema) ||
                schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version))
                return (null, true, false);
            if (version > ScoreboardState.CurrentSchema)
                return (null, true, true);
            if (version != ScoreboardState.CurrentSchema)
                return (null, true, false);
            var state = json.RootElement.Deserialize<ScoreboardState>(Format);
            return (state is not null && IsValid(state) ? state : null, true, false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return (null, false, false);
        }
        catch (JsonException)
        {
            return (null, true, false);
        }
    }

    private static bool IsValid(ScoreboardState state)
    {
        if (!ValidTeams(state.Teams) || state.Settings is not { IsValid: true } ||
            state.History is null || state.Undo is null)
            return false;

        var operations = new Dictionary<Guid, Operation>();
        long expected = 0;
        foreach (var operation in state.History)
        {
            if (operation is null || operation.Id == Guid.Empty || operation.Sequence != ++expected ||
                operation.Description is null || operation.Changes.IsDefault ||
                operation.Changes.Any(change => change is null || (change.Before is null && change.After is null) ||
                    (change.Before is not null && !ValidTeam(change.Before)) ||
                    (change.After is not null && !ValidTeam(change.After))) ||
                (operation.Undoes is Guid original && !operations.ContainsKey(original)) ||
                !operations.TryAdd(operation.Id, operation))
                return false;
        }

        var reversed = state.History.Where(operation => operation.Undoes.HasValue)
            .Select(operation => operation.Undoes!.Value).ToHashSet();
        long previous = 0;
        foreach (var entry in state.Undo)
        {
            if (entry is null || !ValidTeams(entry.Teams) || !operations.TryGetValue(entry.OperationId, out var original) ||
                original.Sequence <= previous || reversed.Contains(entry.OperationId) || original.Changes.IsEmpty ||
                original.Kind is not (OperationKind.AddPoints or OperationKind.DeductPoints or OperationKind.Rename or
                    OperationKind.AddTeam or OperationKind.RemoveTeam or OperationKind.Reset))
                return false;
            previous = original.Sequence;
        }
        return true;
    }

    private static bool ValidTeams(ImmutableArray<Team> teams) => !teams.IsDefaultOrEmpty &&
        teams.All(ValidTeam) && teams.Select(team => team.Id).Distinct().Count() == teams.Length;

    private static bool ValidTeam(Team? team) => team is not null && team.Id != Guid.Empty &&
        team.Name is { Length: >= 1 and <= 32 } && !string.IsNullOrWhiteSpace(team.Name) && !team.Name.Any(char.IsControl) &&
        team.Color is { Length: 7 } && team.Color[0] == '#' && team.Color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
}
