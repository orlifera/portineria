using Portineria.Core;
using Xunit;

public class PortsTests
{
    const string Home = @"C:\Users\me", Shop = Home + @"\code\shop", Mono = Home + @"\code\mono", Node = @"C:\Program Files\nodejs\node.exe", Cmd = @"C:\Windows\system32\cmd.exe";
    static readonly Places places = new(Home, [@"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData"]);
    static readonly HashSet<string> files = new(StringComparer.OrdinalIgnoreCase) { Shop + @"\package.json", Shop + @"\.git", Mono + @"\.git", Mono + @"\package.json", Mono + @"\apps\web\package.json", @"D:\demo\package.json", Home + @"\.git", Home + @"\package.json", @"C:\Program Files\Thing\package.json", Home + @"\AppData\Roaming\Deck\plugin\package.json", Home + @"\.vscode\extensions\x\package.json", @"\\server\share\site\package.json" };
    static Proc P(int pid, int parent = 1, string program = Node, string folder = Shop, string[]? args = null, double at = 100, bool mine = true, bool windowed = false) => new() { Pid = pid, Parent = parent, Program = program, Folder = folder, Arguments = args ?? ["node", "server.js"], Started = at, Mine = mine, Windowed = windowed };
    static Dictionary<int, Proc> Table(params Proc[] p) => p.ToDictionary(x => x.Pid);
    static List<Entry> Entries(Listener[] l, params Proc[] p) => Ports.Entries(l, Table(p), places, files.Contains);
    static int[] Aim(Proc p, params Proc[] all) => [.. Ports.Aim(p, Table([.. all.Append(p).Distinct()])).Select(x => x.Pid)];

    [Theory]
    [InlineData(Shop, "shop"), InlineData(Shop + @"\src\deep", "shop"), InlineData(Shop + @"\", "shop"), InlineData("d:/DEMO/src", "DEMO")]
    [InlineData(Mono + @"\apps\web", "mono / web"), InlineData(@"D:\demo", "demo"), InlineData(@"D:\demo\", "demo"), InlineData(@"\\server\share\site", "site")]
    [InlineData(Home + @"\notes", "notes")] // a plain folder of yours is fine
    [InlineData(@"C:\"), InlineData(Home), InlineData(Home + @"\"), InlineData(@"C:\Users"), InlineData(""), InlineData(@"D:\other"), InlineData(@"C:\Windows\System32"), InlineData(@"C:\Program Files\Thing"), InlineData(@"\\server\share")]
    [InlineData(Home + @"\AppData"), InlineData(Home + @"\AppData\Roaming\Deck\plugin"), InlineData(Home + @"\.vscode\extensions\x"), InlineData(Home + @"\.cache\x")]
    public void Projects(string folder, string? name = null) => Assert.Equal(name, Ports.ProjectAt(folder, places, files.Contains)?.Name);

    [Fact] public void OnlyDevServersCount()
    {
        Proc[] all = [
            P(10, 9, args: ["node", Shop + @"\node_modules\vite\bin\vite.js"]),
            P(20, program: Home + @"\.local\bin\agent.exe"), P(21, program: Home + @"\AppData\Local\Programs\Editor\Code.exe"), P(22, folder: @"C:\"),
            P(23, program: @"C:\Windows\System32\svchost.exe", folder: "", mine: false), P(24, folder: Home + @"\AppData\Roaming\Deck\plugin"), P(25, program: Shop + @"\target\debug\api.exe", args: ["api"]),
            P(26, program: Shop + @"\dist\Shop.exe", windowed: true), P(27, mine: false), P(28, program: Home + @"\AppData\Local\Temp\go-build12\b001\exe\main.exe", args: ["main"])];
        var e = Entries([.. all.Select((p, i) => new Listener(p.Pid, 3000 + i, false))], all);
        Assert.Equal([10, 25, 28], e.Where(x => x.Project != null).Select(x => x.Pid)); Assert.Equal(all.Length, e.Count);
        Assert.Equal("Vite", e[0].Kind); Assert.Equal("http://localhost:3000", e[0].Address);
    }
    [Theory]
    [InlineData(false, Home + @"\AppData\Roaming\npm\node_modules\@some\agent\cli.js", "vite is broken")]
    [InlineData(false, Home + @"\.vscode\extensions\x\server.js"), InlineData(false, "--no-warnings", Home + @"\AppData\Local\npm-cache\_npx\1\node_modules\agent\cli.js")]
    [InlineData(false, "-r", "dotenv/config", @"C:\tools\agent.js")]
    [InlineData(true, Home + @"\AppData\Roaming\npm\node_modules\http-server\bin\http-server"), InlineData(true, Shop + @"\server.js"), InlineData(true, "server.js"), InlineData(true), InlineData(true, "--inspect")]
    public void ScriptsFromElsewhereAreNoServers(bool yes, params string[] args) => Assert.Equal(yes, Ports.IsServer(P(1, args: ["node", .. args]), new Project("shop", Shop)));
    [Fact] public void OtherRuntimesAreNotJudgedByTheirArguments()
    {
        var shop = new Project("shop", Shop);
        Assert.True(Ports.IsServer(P(1, program: @"C:\jdk\bin\java.exe", args: ["java", "-cp", @"C:\libs\a.jar", "Main"]), shop));
        Assert.True(Ports.IsServer(P(1, program: @"C:\py\python.exe", args: ["python", Home + @"\.vscode\extensions\debug\libs\debugpy", "manage.py"]), shop));
        Assert.False(Ports.IsServer(P(1, program: @"C:\py\python.exe", args: ["python", Home + @"\.vscode\extensions\debug\libs\debugpy\adapter"]), shop));
        Assert.True(Ports.IsServer(P(1, folder: Mono + @"\apps\web", args: ["node", Mono + @"\node_modules\tool\cli.js"]), new Project("web", Mono + @"\apps\web")));
        Assert.True(Ports.IsServer(P(1, folder: Mono, args: ["node", Mono + @"\node_modules\tool\cli.js"]), new Project("mono", Mono)));
    }
    [Fact] public void OnePortIsOneEntry()
    {
        var e = Assert.Single(Entries([new(11, 3000, false), new(10, 3000, true), new(10, 3000, false)], P(10, at: 5), P(11, 10, at: 6)));
        Assert.Equal(10, e.Pid); Assert.True(e.Everywhere);
    }
    [Fact] public void ADevServerIsNotHiddenByAnotherProgramOnThePort()
    {
        var e = Assert.Single(Entries([new(11, 3000, false), new(10, 3000, true)], P(10, program: @"C:\Program Files\WSL\wslrelay.exe", folder: @"C:\Windows", at: 5), P(11, at: 6)));
        Assert.Equal(11, e.Pid); Assert.False(e.Everywhere);
    }
    [Fact] public void Kinds()
    {
        static string? K(params string[] a) => Ports.Kind([P(1, args: a)]);
        Assert.Equal("Next.js", K("next-server (v16.3.8)")); Assert.Equal("Vite", K("node", @"C:\Users\Jo Doe\x\node_modules\vite\bin\vite.js")); Assert.Equal("Vite", K("node", "C:/x/node_modules/vite/bin/vite.js"));
        Assert.Equal("Python", K("python", "-m", "http.server")); Assert.Equal("Django", K("python", "manage.py", "runserver")); Assert.Equal("Uvicorn", K("python", Shop + @"\.venv\Scripts\uvicorn.exe", "main:app"));
        Assert.Equal("webpack", K("node", "webpack-dev-server.js")); Assert.Equal("http-server", K("node", "http-server")); Assert.Equal("Vite", K("", "vite"));
        Assert.Null(K("node", @"C:\next\index.js")); Assert.Null(K());
    }
    [Fact] public void Runtimes()
    {
        foreach (var yes in new[] { "python3.13.exe", "Python.exe", "node.exe", "NODE.EXE", "node22.exe", "php8.4.exe", "bun.exe", "py.exe" }) Assert.True(Ports.IsRuntime(P(1, program: @"C:\x\" + yes)), yes);
        foreach (var no in new[] { "nodemon-app.exe", "claude.exe", "pwsh.exe", "pythonista.exe", "" }) Assert.False(Ports.IsRuntime(P(1, program: @"C:\x\" + no)), no);
    }
    [Fact] public void WhatIsKnownAboutOtherPorts()
    {
        Entry One(int port, Proc p) => Assert.Single(Entries([new(p.Pid, port, true)], p));
        Assert.Equal("Docker", One(8080, P(9, program: @"C:\Program Files\Docker\Docker\resources\com.docker.backend.exe", folder: @"C:\Windows")).Note);
        Assert.Equal("WSL", One(8080, P(9, program: @"C:\Program Files\WSL\wslrelay.exe", folder: "")).Note);
        Assert.Equal("File sharing", One(445, P(4, 0, "System", "", mine: false)).Note); Assert.Equal("Windows web server", One(80, P(4, 0, "System", "", mine: false)).Note); Assert.Equal("Windows", One(5985, P(4, 0, "System", "", mine: false)).Note);
        Assert.Equal("Windows", One(135, P(9, program: @"C:\Windows\System32\svchost.exe", folder: "", mine: false)).Note); Assert.Equal("Windows", One(135, P(9, program: "svchost.exe", folder: "", mine: false)).Note);
        var hidden = One(3000, P(9, program: "node.exe", folder: "", mine: false)); Assert.Equal("No access", hidden.Note); Assert.Equal("node", hidden.Program); Assert.Null(hidden.Project);
        var db = One(5432, P(9, program: @"C:\Program Files\PostgreSQL\bin\postgres.exe", folder: "", mine: false)); Assert.Null(db.Note); Assert.NotNull(db.Hint); Assert.Null(One(5432, P(9, program: @"C:\db\postgres.exe", folder: "")).Hint);
        var ended = Assert.Single(Entries([new(77, 3000, false)])); Assert.Equal("Process 77", ended.Program); Assert.Equal("Ended", ended.Note);
        Assert.True(Ports.IsNoise(One(49664, P(9, program: "lsass.exe", folder: "", mine: false)))); Assert.False(Ports.IsNoise(One(135, P(9, program: "svchost.exe", mine: false)))); Assert.False(Ports.IsNoise(One(50000, P(9, program: @"C:\db\db.exe", folder: ""))));
    }

    static Proc Shell(int pid, int parent, params string[] args) => P(pid, parent, Cmd, args: ["cmd.exe", .. args]);
    static readonly Proc you = P(40, 30, @"C:\Program Files\PowerShell\7\pwsh.exe", args: ["pwsh"]), agent = P(30, 3, args: ["node", Home + @"\AppData\Roaming\npm\node_modules\@some\agent\cli.js", "vite"]);
    static Proc Npm(int parent = 40) => P(50, parent, args: ["node", @"C:\Program Files\nodejs\node_modules\npm\bin\npm-cli.js", "run", "dev"]);
    static Proc Vite(int parent = 51) => P(52, parent, args: ["node", Shop + @"\node_modules\vite\bin\vite.js"]);

    [Fact] public void StopReachesTheWholeCommand()
    {
        var sh = Shell(51, 50, "/d", "/s", "/c", "vite"); var esbuild = P(53, 52, Shop + @"\node_modules\@esbuild\win32-x64\esbuild.exe", args: ["esbuild"]);
        Assert.Equal([50, 51, 52, 53], Aim(Vite(), agent, you, Npm(), sh, esbuild));
        var api = P(60, 50, args: ["node", "api.js"]); Assert.Equal([50, 51, 60, 52], Aim(api, you, Npm(), sh, Vite())); // two servers of one command
    }
    [Fact] public void StopNeverReachesShellsEditorsOrAgents()
    {
        Assert.Equal([60], Aim(P(60, 40), agent, you));
        Assert.Equal([60], Aim(P(60, 30), agent)); // straight below an agent on Node
        Assert.Equal([60], Aim(P(60, 41), agent, Shell(41, 30, "/d", "/s", "/c", "node server.js"))); // or through its shell
        Assert.Equal([50, 51, 52], Aim(Vite(), agent, Shell(41, 30, "/d", "/s", "/c", "npm run dev"), Npm(41), Shell(51, 50, "/d", "/s", "/c", "vite")));
        Assert.Equal([60], Aim(P(60, 41), Shell(41, 1, "/k", "npm", "run", "dev"))); Assert.Equal([60], Aim(P(60, 41), P(41, 30, @"C:\Git\bin\bash.exe", args: ["bash", "-c", "npm run dev"])));
        Assert.Equal([60], Aim(P(60, 41), P(41, 1, Home + @"\AppData\Local\Programs\Editor\Code.exe", windowed: true)));
        Assert.Equal([60], Aim(P(60, 50), Npm() with { Mine = false }));
    }
    [Fact] public void StopLeavesProgramsThatTheServerOpened() =>
        Assert.Equal([52], Aim(Vite(1), P(70, 52, @"C:\Program Files\Browser\browser.exe", windowed: true), P(71, 52, @"C:\Program Files\Git\cmd\git.exe"), P(72, 52, Shop + @"\dist\Shop.exe", windowed: true), agent with { Pid = 73, Parent = 52 }));
    [Fact] public void AReusedNumberIsNoParent()
    {
        var late = Npm() with { Pid = 51, Started = 200 }; Assert.Null(Ports.ParentOf(Vite(), Table(late))); Assert.Equal([52], Aim(Vite(), late));
        Assert.Equal([52], Aim(Vite(4), P(4, 0))); Assert.Equal([52], Aim(Vite(52)));
        Assert.Equal([52], Aim(Vite(), P(60, 52, at: 50))); // older than its "parent"
    }
    [Fact] public void StopReachesTheWholeWorkspace()
    {
        var web = P(52, 50, folder: Mono + @"\apps\web"); Proc Lead(string folder) => Npm() with { Folder = folder };
        Assert.Equal([50, 52], Aim(web, Lead(Mono))); Assert.Equal([50, 52], Aim(web, P(50, 40, Mono + @"\node_modules\turbo-windows-64\bin\turbo.exe", Mono, ["turbo", "dev"])));
        foreach (var other in new[] { @"C:\", Home + @"\code\mono2", Mono + @"\apps\web2" }) Assert.Equal([52], Aim(web, Lead(other)));
    }
    [Fact] public void AReloaderGoesWithItsServer()
    {
        string[] run = ["python", "manage.py", "runserver"]; const string py = @"C:\py\python.exe";
        Assert.Equal([50, 52], Aim(P(52, 50, py, args: run), P(50, 40, Shop + @"\.venv\Scripts\python.exe", args: run), you));
        var go = P(28, 9, Home + @"\AppData\Local\Temp\go-build12\main.exe", args: ["main"]); Assert.Equal([50, 28], Aim(go with { Parent = 50 }, Npm()));
    }
    [Fact] public void TheKindComesFromTheCommandAbove()
    {
        var web = P(52, 51, args: ["node", "worker.js"]);
        Assert.Equal("Vite", Assert.Single(Entries([new(52, 3000, false)], P(50, 40, args: ["node", "vite"]), Shell(51, 50, "/c", "node worker.js"), web)).Kind);
        Assert.Null(Assert.Single(Entries([new(52, 3000, false)], P(51, 1, @"C:\x\claude.exe", args: ["astro"]), web)).Kind);
    }
    [Fact] public void Ages() => Assert.Equal(["just started", "just started", "1 min", "59 min", "1 h", "1 day", "2 days"], new double[] { -5, 30, 60, 3599, 3600, 86400, 200000 }.Select(Ports.Age));
}

public class StoreTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    [Fact] public void KeepsDefaultsForMissingKeys()
    {
        Directory.CreateDirectory(dir); File.WriteAllText(dir + "/state.json", "{}"); Assert.Equal(new AppState(), new Store<AppState>(dir).State);
        new Store<AppState>(dir).Update(s => s with { Others = true }); Assert.Equal(new AppState { Others = true }, new Store<AppState>(dir).State);
    }
    [Fact] public void ADamagedFileIsKept()
    {
        Directory.CreateDirectory(dir); File.WriteAllText(dir + "/state.json", "oops");
        var s = new Store<AppState>(dir); Assert.Equal(new AppState(), s.State); int told = 0; s.Changed += () => told++;
        s.Update(x => x with { Count = false }); s.Update(x => x with { Count = false }); Assert.Equal(1, told); // the same value again is not a change
        Assert.Equal("oops", File.ReadAllText(dir + "/state.json.damaged")); Assert.False(new Store<AppState>(dir).State.Count);
    }
}
