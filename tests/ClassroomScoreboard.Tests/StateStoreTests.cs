using ClassroomScoreboard.Core;
using System.Text.Json.Nodes;
using Xunit;

namespace ClassroomScoreboard.Tests;

public sealed class StateStoreTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"ClassroomScoreboard-test-{Guid.NewGuid():N}");

    [Fact]
    public void LegacySettingsLoadAndNewShortcutPreferencesRoundTrip()
    {
        var store = new StateStore(path);
        var board = new Scoreboard(ScoreboardState.Create());
        var first = board.State.Teams[0].Id;
        board.Score(first, 8);
        board.ChangeSettings(new AppSettings { AddOne = 7, AddThree = 11, Deduct = 9 });
        store.Save(board.State);

        var file = Path.Combine(path, "state.json");
        var legacy = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        legacy["settings"]!.AsObject().Remove("shortcutPreferences");
        File.WriteAllText(file, legacy.ToJsonString());

        var loaded = store.Load();
        Assert.False(loaded.ReadOnly);
        Assert.Equal(8, loaded.State.Teams[0].Score);
        Assert.Equal(new ScoreShortcuts(ScoreShortcut.PlusFive | ScoreShortcut.CustomPlus | ScoreShortcut.CustomMinus, 7, 9),
            loaded.State.Settings.Shortcuts);
        Assert.Equal(11, loaded.State.Settings.AddThree);
        Assert.Single(loaded.State.Undo);

        var edited = new Scoreboard(loaded.State);
        Assert.Throws<ArgumentException>(() => edited.ChangeSettings(loaded.State.Settings with
        {
            ShortcutPreferences = new(ScoreShortcut.MinusOne)
        }));
        var options = new ScoreShortcuts(ScoreShortcut.PlusOne | ScoreShortcut.MinusTen | ScoreShortcut.CustomMinus, 20, 12);
        edited.ChangeSettings(loaded.State.Settings with { ShortcutPreferences = options });
        store.Save(edited.State);
        var saved = store.Load().State;
        Assert.Equal(options, saved.Settings.Shortcuts);
        Assert.Equal(-12, saved.Settings.Shortcuts.Delta(ScoreShortcut.CustomMinus));
        Assert.Equal(8, saved.Teams[0].Score);
        Assert.Single(saved.Undo);
    }

    [Fact]
    public async Task LatestAsyncCommitRetainsEveryEventAndUndo()
    {
        var store = new StateStore(path);
        var board = new Scoreboard(store.Load().State);
        var team = board.State.Teams[0].Id;
        var queue = new SaveQueue(store);
        Task<SaveResult>? last = null;
        for (var index = 0; index < 100; index++)
        {
            board.Score(team, 1);
            last = queue.Submit(board.State);
        }
        Assert.Null((await last!).Error);
        var reopened = new Scoreboard(store.Load().State);
        Assert.Equal(100, reopened.State.History.Count);
        Assert.Equal(100, reopened.State.Teams[0].Score);
        Assert.Equal(board.State.Teams.ToArray(), reopened.State.Teams.ToArray());
        Assert.NotNull(reopened.Undo());
        Assert.Equal(99, reopened.State.Teams[0].Score);
    }

    [Fact]
    public void CorruptionRestoresBackupAndPreservesDamagedPrimary()
    {
        var store = new StateStore(path);
        var board = new Scoreboard(store.Load().State);
        var id = board.State.Teams[0].Id;
        board.Score(id, 4);
        store.Save(board.State);
        board.Score(id, 9);
        store.Save(board.State);
        var primary = Path.Combine(path, "state.json");
        File.WriteAllText(primary, "{ invalid data");
        var recovered = store.Load();
        Assert.False(recovered.ReadOnly);
        Assert.NotNull(recovered.Notice);
        Assert.Equal(4, recovered.State.Teams[0].Score);
        Assert.Single(Directory.GetFiles(path, "state.corrupt-*.json"));
        Assert.False(File.Exists(primary));
        store.Save(recovered.State);
        Assert.Equal(4, store.Load().State.Teams[0].Score);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"schemaVersion\":999}")]
    public void UnrecoverableDataPreservesOriginal(string contents)
    {
        Directory.CreateDirectory(path);
        var primary = Path.Combine(path, "state.json");
        File.WriteAllText(primary, contents);
        var result = new StateStore(path).Load();
        Assert.True(result.ReadOnly);
        Assert.NotNull(result.Notice);
        Assert.Equal(contents, File.ReadAllText(primary));
    }

    [Fact]
    public async Task UnwritableDirectoryReturnsFailure()
    {
        Directory.CreateDirectory(path);
        var file = Path.Combine(path, "file");
        File.WriteAllText(file, "");
        var queue = new SaveQueue(new StateStore(file));
        var result = await queue.Submit(ScoreboardState.Create());
        Assert.NotNull(result.Error);
        Assert.Null(result.SavedAt);
    }

    [Fact]
    public void CsvProtectsTextFormulasAndPreservesSignedNumbers()
    {
        Directory.CreateDirectory(path);
        var board = new Scoreboard(ScoreboardState.Create());
        var id = board.State.Teams[0].Id;
        board.Rename(id, "=1,\"隊\"");
        var operation = board.Score(id, -4);
        var csv = Path.Combine(path, "test.csv");
        HistoryCsv.Write(csv, HistoryRow.For(operation));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, File.ReadAllBytes(csv)[..3]);
        Assert.Contains("\"'=1,\"\"隊\"\"\",-4,0,-4", File.ReadAllText(csv));
    }

    public void Dispose()
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
