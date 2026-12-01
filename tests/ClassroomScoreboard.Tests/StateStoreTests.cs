using ClassroomScoreboard.Core;
using Xunit;

namespace ClassroomScoreboard.Tests;

public sealed class StateStoreTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"ClassroomScoreboard-test-{Guid.NewGuid():N}");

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
