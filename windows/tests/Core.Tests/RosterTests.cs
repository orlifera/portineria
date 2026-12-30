using Portineria.Core;
using Xunit;

public class RosterTests
{
    static Entry E(int port, int pid = 0, string? project = null) => new(port, pid == 0 ? port : pid, 100, false, "node", new Project("p", @"C:\code\" + (project ?? $"{port}")));
    static string Show(IEnumerable<Row> rows) => string.Join(' ', rows.Select(r => $"{r.Entry.Port}/{r.Entry.Pid}{(r.Gone ? "x" : "")}"));
    static readonly List<Row> three = [new(E(1)), new(E(2)), new(E(3))];

    [Fact] public void AServerThatEndsKeepsItsLine()
    {
        var rows = Roster.Keep(three, [E(2), E(3)]); Assert.Equal("1/1x 2/2 3/3", Show(rows));
        Assert.Equal("1/1x 2/2 3/3x", Show(Roster.Keep(rows, [E(2)]))); Assert.Equal("1/1 2/2 3/3", Show(Roster.Keep(rows, [E(1), E(2), E(3)])));
    }
    [Fact] public void NewServersGoToTheEnd()
    {
        var rows = Roster.Keep(three, [E(0, 9), E(1), E(2), E(3)]); Assert.Equal("1/1 2/2 3/3 0/9", Show(rows));
        Assert.Equal("1/1 2/2 3/3 0/9x 4/4", Show(Roster.Keep(rows, [E(1), E(2), E(3), E(4)]))); Assert.Equal("1/1", Show(Roster.Keep([], [E(1)])));
    }
    [Fact] public void OnlyTheSameProjectGetsAnOldLine()
    {
        Assert.Equal("1/1 2/8 3/3", Show(Roster.Keep(three, [E(1), E(2, 8), E(3)])));
        Assert.Equal("1/1 2/2x 3/3 2/8", Show(Roster.Keep(three, [E(1), E(2, 8, "other"), E(3)])));
    }
    [Fact] public void AnotherProcessIsAnotherServer() { Assert.NotEqual(E(1).Id, E(1, 8).Id); Assert.NotEqual(E(1).Id, (E(1) with { Started = 101 }).Id); Assert.Equal(E(1).Id, (E(1) with { Everywhere = true }).Id); }
}
