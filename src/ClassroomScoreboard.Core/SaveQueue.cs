namespace ClassroomScoreboard.Core;

public sealed record SaveResult(long Sequence, DateTimeOffset? SavedAt, string? Error);

public sealed class SaveQueue(StateStore store)
{
    private readonly object gate = new();
    private ScoreboardState? pending;
    private Task<SaveResult>? drain;

    public event Action<SaveResult>? Completed;

    // Only the latest pending snapshot is needed because it includes all earlier events.
    public Task<SaveResult> Submit(ScoreboardState snapshot)
    {
        lock (gate)
        {
            pending = snapshot;
            return drain ??= Task.Run(Drain);
        }
    }

    private SaveResult Drain()
    {
        SaveResult result;
        while (true)
        {
            ScoreboardState snapshot;
            lock (gate)
            {
                snapshot = pending!;
                pending = null;
            }

            var sequence = snapshot.History.Count == 0 ? 0 : snapshot.History[^1].Sequence;
            try
            {
                result = new(sequence, store.Save(snapshot), null);
            }
            catch (Exception exception) when (StateStore.IsFileError(exception))
            {
                store.Log($"保存失敗（事件 {sequence}）：{exception.Message}");
                result = new(sequence, null, exception.Message);
            }

            Completed?.Invoke(result);
            lock (gate)
            {
                if (pending is not null)
                    continue;
                drain = null;
                return result;
            }
        }
    }
}
