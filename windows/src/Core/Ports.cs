namespace Portineria.Core;

/// A process, as far as this app cares. What Windows keeps to itself is empty.
public sealed record Proc
{
    public int Pid { get; init; }
    public int Parent { get; init; }
    /// Seconds since 1970. With the pid, this tells a process from a later one that got the same number.
    public double Started { get; init; }
    /// The full path of the program, or only its name.
    public string Program { get; init; } = "";
    public string Folder { get; init; } = "";
    public string[] Arguments { get; init; } = [];
    /// It runs as you. Services and other people's programs don't.
    public bool Mine { get; init; }
    /// A program with windows, not a console program.
    public bool Windowed { get; init; }
    public string Name => Ports.Plain(Ports.Last(Program));
}
/// One socket that waits for connections.
public sealed record Listener(int Pid, int Port, bool Everywhere);
public sealed record Project(string Name, string Path);

/// A port that is taken. Project is null if this is no dev server; then Note and Hint say what can be known about it.
public sealed record Entry(int Port, int Pid, double Started, bool Everywhere, string Program, Project? Project = null, string? Kind = null, string? Note = null, string? Hint = null)
{
    /// Tells this server from a later one on the same port.
    public (int Port, int Pid, double Started) Id => (Port, Pid, Started);
    public string Address => $"http://localhost:{Port}"; // by name, because some servers only listen on IPv6
}
/// Your own folder, and those that never hold a project of yours: Windows first, then Program Files and the like.
public sealed record Places(string Home, IReadOnlyList<string> System);

public static class Ports
{
    static readonly HashSet<string> runtimes = ["node", "bun", "deno", "python", "pythonw", "py", "ruby", "php", "php-cgi", "java", "javaw", "erl", "beam.smp", "workerd", "hugo", "caddy", "air"];
    static readonly HashSet<string> shells = ["cmd", "sh", "bash", "dash", "zsh"];
    static readonly string[] markers = ["package.json", "deno.json", "pyproject.toml", "requirements.txt", "manage.py", "Cargo.toml", "go.mod", "Gemfile", "composer.json", "pom.xml", "build.gradle", "mix.exs", ".git"];
    /// Commands that start other commands and belong to the server they started.
    static readonly HashSet<string> runners = ["npm", "npm-cli", "npx", "npx-cli", "pnpm", "yarn", "corepack", "bun", "bunx", "concurrently", "npm-run-all", "run-p", "run-s", "turbo", "nx", "lerna", "wireit", "nodemon", "tsx", "ts-node", "ts-node-dev"];

    // Windows paths, also when the tests run on a Mac.
    static string Slashes(string p) => p.Replace('/', '\\');
    public static string Last(string path) { var p = Slashes(path).TrimEnd('\\'); return p[(p.LastIndexOf('\\') + 1)..]; }
    static string Up(string path) => path[..Math.Max(0, path.LastIndexOf('\\'))];
    public static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static bool Under(string path, string folder) => folder.Length > 0 && path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    public static string Plain(string program) => program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? program[..^4] : program;
    static bool Absolute(string p) => p.Length > 2 && p[1] == ':' || p.StartsWith('\\');

    /// "Python.exe" and "python3.13.exe" are both python.
    public static bool IsRuntime(Proc p)
    {
        var n = p.Name.ToLowerInvariant();
        return runtimes.Contains(n) || new[] { "python", "ruby", "php", "node" }.Any(r => n.StartsWith(r) && n[r.Length..].All(c => char.IsAsciiDigit(c) || c == '.'));
    }
    /// The nearest folder upwards that looks like a project. Your own folder and everything above it never do.
    public static Project? ProjectAt(string folder, Places places, Func<string, bool> exists)
    {
        folder = Slashes(folder).TrimEnd('\\'); var home = places.Home.TrimEnd('\\');
        if (places.System.Any(s => Same(folder, s.TrimEnd('\\')) || Under(folder, s))) return null;
        bool own = Under(folder, home);
        // AppData and .cache are full of programs that bring their own Node.
        if (own && (folder[(home.Length + 1)..].StartsWith('.') || Same(folder, home + @"\AppData") || Under(folder, home + @"\AppData"))) return null;
        string? found = null, repo = null;
        for (var at = folder; at.LastIndexOf('\\') > 1 && !Same(at, home) && !Under(home, at); at = Up(at))
        {
            if (found == null && markers.Any(m => exists(at + "\\" + m))) found = at;
            if (exists(at + @"\.git")) { repo = at; break; }
        }
        if ((found ?? (own ? folder : null)) is not { } path) return null;
        return new Project(repo == null || Same(repo, path) ? Last(path) : $"{Last(repo)} / {Last(path)}", path);
    }
    /// What a runtime was told to run: the first argument that is no option, such as a file or the module after -m.
    static string? Script(Proc p)
    {
        for (int i = 1; i < p.Arguments.Length; i++)
        {
            if (p.Arguments[i] is "-r" or "--require" or "--import" or "--loader" or "-X" or "-W") { i++; continue; } // these come with a value
            if (p.Arguments[i] is { Length: > 0 } a && a[0] != '-') return Slashes(a);
        }
        return null;
    }
    /// On Windows many editors' helpers and coding agents run on Node or Python themselves, with your project as their folder.
    /// What gives them away: their script is installed somewhere else, and is no known server.
    static bool FromElsewhere(Proc p)
    {
        // Other runtimes name libraries and settings here, so nothing can be said about them.
        if (!new[] { "node", "bun", "deno", "py" }.Any(p.Name.ToLowerInvariant().StartsWith) || Script(p) is not { } s || !Absolute(s)) return false;
        // VS Code debugs your Python program through its own copy of debugpy.
        if (Under(s, p.Folder) || KindOf([Word(s)]) != null || s.EndsWith(@"\debugpy")) return false;
        int modules = s.IndexOf(@"\node_modules\", StringComparison.OrdinalIgnoreCase); // a workspace keeps its packages further up
        return modules < 0 || !Same(p.Folder, s[..modules]) && !Under(p.Folder, s[..modules]);
    }
    /// A dev server is a known runtime, or a console program built inside the project, that was started from a project's folder.
    /// Editors and agents that merely work in a project are neither.
    public static bool IsServer(Proc p, Project project) => p.Mine && (IsRuntime(p) ? !FromElsewhere(p) : !p.Windowed && (Under(p.Program, project.Path) || p.Program.Contains(@"\go-build")));

    static readonly (string Word, string Name)[] kinds = [("next", "Next.js"), ("nuxt", "Nuxt"), ("nuxi", "Nuxt"), ("astro", "Astro"), ("expo", "Expo"), ("metro", "Metro"), ("storybook", "Storybook"), ("remix", "Remix"), ("react-router", "React Router"), ("svelte", "SvelteKit"), ("vite", "Vite"), ("webpack", "webpack"), ("webpack-dev-server", "webpack"), ("wrangler", "Wrangler"), ("firebase", "Firebase"), ("netlify", "Netlify"), ("rails", "Rails"), ("manage.py", "Django"), ("uvicorn", "Uvicorn"), ("flask", "Flask"), ("http.server", "Python"), ("serve", "serve"), ("http-server", "http-server"), ("live-server", "live-server"), ("json-server", "json-server")];
    static string Word(string argument)
    {
        var w = Last(argument).Split(' ')[0];
        foreach (var end in new[] { ".js", ".mjs", ".cjs", ".ts", ".cmd", ".exe" }) if (w.EndsWith(end, StringComparison.OrdinalIgnoreCase)) return w[..^end.Length].ToLowerInvariant();
        return w.ToLowerInvariant();
    }
    /// Looks for a whole word in the last part of each argument, so a folder called "next-trip" does not count.
    static string? KindOf(HashSet<string> words) => kinds.FirstOrDefault(k => words.Contains(k.Word) || words.Contains(k.Word + "-server")).Name;
    public static string? Kind(IEnumerable<Proc> chain) => chain.Select(p => KindOf([.. p.Arguments.Take(5).Where(a => !a.StartsWith("--")).Select(Word)])).FirstOrDefault(k => k != null);

    /// Windows keeps the number of a parent that has ended, and may give it to a new process. That one is younger than its "child".
    public static Proc? ParentOf(Proc p, IReadOnlyDictionary<int, Proc> all) => p.Parent > 4 && p.Parent != p.Pid && all.GetValueOrDefault(p.Parent) is { } up && up.Started <= p.Started ? up : null;
    static bool IsShell(Proc p) => shells.Contains(p.Name.ToLowerInvariant());
    /// A shell that runs one command and ends, as npm uses it. Never one that you type in.
    public static bool IsCarrier(Proc p) => p.Name.ToLowerInvariant() switch
    {
        "cmd" => p.Arguments.Skip(1).TakeWhile(a => a.StartsWith('/')).Any(a => a.StartsWith("/c", StringComparison.OrdinalIgnoreCase)),
        _ => IsShell(p) && p.Arguments.Skip(1).FirstOrDefault() == "-c",
    };
    static IEnumerable<Proc> Parents(Proc p, IReadOnlyDictionary<int, Proc> all)
    {
        var at = p;
        for (int i = 0; i < 4 && ParentOf(at, all) is { } up && (IsRuntime(up) || IsShell(up)); i++) { yield return up; at = up; }
    }

    /// One entry per port, dev servers first.
    public static List<Entry> Entries(IEnumerable<Listener> listeners, IReadOnlyDictionary<int, Proc> all, Places places, Func<string, bool> exists) =>
        [.. listeners.GroupBy(l => l.Port).Select(g =>
        {
            // Several processes can share a port, one per address. A dev server goes first, then the one that started first: it is the parent of the others.
            var (p, project) = g.Select(l => all.GetValueOrDefault(l.Pid) ?? new Proc { Pid = l.Pid }).Distinct()
                .Select(p => (p, project: p.Mine && p.Folder != "" && ProjectAt(p.Folder, places, exists) is { } at && IsServer(p, at) ? at : null))
                .OrderBy(x => x.project == null).ThenBy(x => x.p.Started).ThenBy(x => x.p.Pid).First();
            bool everywhere = g.Any(l => l.Everywhere && (project == null || l.Pid == p.Pid));
            if (project != null) return new Entry(g.Key, p.Pid, p.Started, everywhere, p.Name, project, Kind(Parents(p, all).Prepend(p)));
            var (note, hint) = About(g.Key, p, places);
            return new Entry(g.Key, p.Pid, p.Started, everywhere, p.Program == "" ? $"Process {p.Pid}" : p.Name, Note: note, Hint: hint);
        }).OrderBy(e => e.Project == null).ThenBy(e => e.Port)];

    static readonly HashSet<string> services = ["svchost", "lsass", "wininit", "services", "spoolsv"];
    /// What can be known about a port that Portineria can't free.
    static (string?, string?) About(int port, Proc p, Places places)
    {
        switch (p.Name.ToLowerInvariant())
        {
            case "com.docker.backend" or "vpnkit": return ("Docker", "Docker Desktop holds this port for a container. Stop the container in Docker.");
            case "wslrelay": return ("WSL", "WSL holds this port for a program inside Linux. Stop that program there.");
        }
        if (p.Program == "") return ("Ended", "This program has ended, but one that it started may still hold the port.");
        if (p.Pid is 0 or 4) return port switch
        {
            139 or 445 => ("File sharing", "Windows itself."),
            80 or 443 => ("Windows web server", "Windows itself, perhaps for IIS."),
            _ => ("Windows", "Windows itself."),
        };
        if (!p.Mine && (Absolute(p.Program) ? places.System.Take(1).Any(w => Under(p.Program, w)) : services.Contains(p.Name.ToLowerInvariant()))) return ("Windows", "A part of Windows.");
        return p.Mine ? (null, null) : (IsRuntime(p) ? "No access" : null, "It runs as administrator, as another user or as a service, so Portineria can’t stop it.");
    }
    /// Windows holds a handful of high ports on every PC. They say nothing and are never in the way.
    public static bool IsNoise(Entry e) => e.Project == null && e.Port >= 49152 && e.Note == "Windows";

    /// What to end so that the server stops and nothing starts it again, from the top down: the command that started it,
    /// and what that command started. Windows has no process groups, so this follows the parents. Never a shell that you type in, an editor or an agent.
    public static List<Proc> Aim(Proc server, IReadOnlyDictionary<int, Proc> all)
    {
        bool Related(Proc up) => up.Mine && up.Folder.TrimEnd('\\').LastIndexOf('\\') > 1 && (Same(up.Folder, server.Folder) || Under(server.Folder, up.Folder));
        // Only a command known to run others, a known server, or a script of the project itself. An agent on Node is none of these.
        bool Command(Proc up) => Related(up) && (runners.Contains(up.Name.ToLowerInvariant()) || IsRuntime(up) && Script(up) is { } s && (runners.Contains(Word(s)) || KindOf([Word(s)]) != null
            || !Absolute(s) || Under(s, up.Folder) && !s.Contains(@"\node_modules\", StringComparison.OrdinalIgnoreCase)));
        var top = server;
        while (ParentOf(top, all) is { } up)
        {
            if (Command(up)) { top = up; continue; }
            // npm runs a script through "cmd /c". Only pass through such a shell, to the npm above it.
            if (!IsCarrier(up) || !up.Mine || ParentOf(up, all) is not { } above || !Command(above)) break;
            top = above;
        }
        var children = all.Values.Where(p => p.Mine).ToLookup(p => ParentOf(p, all)?.Pid);
        List<Proc> aim = [top];
        // Programs from elsewhere stay, such as a browser or an editor that the server opened.
        for (int i = 0; i < aim.Count; i++)
            aim.AddRange(children[aim[i].Pid].Where(c => !aim.Contains(c) && (IsRuntime(c) && !FromElsewhere(c) || IsCarrier(c) || !c.Windowed && Under(c.Program, top.Folder))).OrderBy(c => c.Pid));
        if (!aim.Contains(server)) aim.Add(server);
        return aim;
    }
    public static string Age(double seconds)
    {
        int m = (int)(Math.Max(0, seconds) / 60);
        return m < 1 ? "just started" : m < 60 ? $"{m} min" : m < 1440 ? $"{m / 60} h" : m < 2880 ? "1 day" : $"{m / 1440} days";
    }
}
