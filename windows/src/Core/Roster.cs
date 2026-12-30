namespace Portineria.Core;

/// A line of the list. Gone: the server has ended, and its line only keeps the others in their place.
public sealed record Row(Entry Entry, bool Gone = false);

public static class Roster
{
    /// The same lines in the same order while somebody is about to click, so that no other server slides under the pointer. New servers go to the end.
    /// A server that was started again, in the same project on the same port, takes its old line.
    public static List<Row> Keep(IReadOnlyList<Row> before, IReadOnlyList<Entry> servers)
    {
        var rows = before.Select(r => servers.FirstOrDefault(s => s.Port == r.Entry.Port && s.Project?.Path == r.Entry.Project?.Path) is { } s ? new Row(s) : r with { Gone = true }).ToList();
        rows.AddRange(servers.Where(s => !rows.Exists(r => r.Entry == s)).Select(s => new Row(s))); return rows;
    }
}
