using ClassroomScoreboard.Core;
using Xunit;

namespace ClassroomScoreboard.Tests;

public sealed class ScoreboardTests
{
    [Fact]
    public void InitialStateHasSixDistinctTeamsAndZeroScores()
    {
        var state = ScoreboardState.Create();
        Assert.Equal(6, state.Teams.Length);
        Assert.Equal(6, state.Teams.Select(team => team.Id).Distinct().Count());
        Assert.Equal(6, state.Teams.Select(team => team.Color).Distinct().Count());
        Assert.All(state.Teams, team => Assert.Equal(0, team.Score));
    }

    [Fact]
    public void EveryCommandHasItsOwnHistoryAndCompleteUndo()
    {
        var initial = ScoreboardState.Create();
        var board = new Scoreboard(initial);
        var first = board.State.Teams[0].Id;
        var second = board.State.Teams[1].Id;
        var actions = new Func<Operation?>[] { () => board.Score(first, 7), () => board.Score(second, -2),
            () => board.Rename(first, "藍鯨隊"), board.AddTeam, board.RemoveTeam, board.Reset };
        var before = actions.Select(action =>
        {
            var snapshot = board.State.Teams;
            Assert.NotNull(action());
            return snapshot;
        }).ToArray();
        board.ChangeSettings(board.State.Settings with { Background = 77 });
        Assert.All(board.State.Teams, team => Assert.Equal(0, team.Score));

        for (var index = actions.Length - 1; index >= 0; index--)
        {
            var undo = board.Undo();
            Assert.NotNull(undo);
            Assert.Equal(board.State.History[index].Id, undo.Undoes);
            Assert.Equal(before[index].ToArray(), board.State.Teams.ToArray());
        }

        Assert.Null(board.Undo());
        Assert.Equal(13, board.State.History.Count);
        Assert.Equal(77, board.State.Settings.Background);
    }

    [Fact]
    public void BoundsAndRapidInputAreEnforced()
    {
        var board = new Scoreboard(ScoreboardState.Create());
        var team = board.State.Teams[0].Id;
        for (var index = 0; index < 100; index++)
            board.Score(team, 1);
        Assert.Equal(100, board.State.Teams[0].Score);
        Assert.Equal(Enumerable.Range(1, 100).Select(value => (long)value), board.State.History.Select(op => op.Sequence));
        board.Score(team, int.MaxValue - 100);
        Assert.Throws<OverflowException>(() => board.Score(team, 1));
        Assert.Throws<ArgumentException>(() => board.Rename(team, " "));
        Assert.Throws<ArgumentException>(() => board.Rename(team, new string('字', 33)));
        Assert.Equal(101, board.State.History.Count);
        board.Reset();
        board.Reset();
        Assert.Equal(102, board.State.Undo.Count);
        for (var index = 0; index < 5; index++)
            Assert.NotNull(board.RemoveTeam());
        Assert.Null(board.RemoveTeam());
        Assert.Single(board.State.Teams);
    }
}
