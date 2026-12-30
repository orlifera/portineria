namespace Portineria.Core;

/// What the app remembers. A key that is missing from the file keeps its default.
public sealed record AppState
{
    /// Show the number of servers in the icon.
    public bool Count { get; init; } = true;
    /// Show the ports that are not dev servers.
    public bool Others { get; init; }
}
