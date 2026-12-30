# Portineria for Windows

The Windows version, in beta. It needs Windows 11.

**What has been tested:** GitHub's Windows machine (Windows Server 2025, one display at 100%) builds it on every change and starts real servers in sample projects: Node, Python, `npm run dev` in a command prompt, and programs built inside a project, 64-bit and 32-bit. It checks the list, clicks *Open*, *Stop* and *Force stop* with the mouse, also right after the server above has ended, and checks that the shell, a second server in the same console, a script installed elsewhere and a Notepad that a server had opened all go on.

**What hasn't:** nobody has used it on a real PC. Docker Desktop and WSL, servers that run as administrator, Windows Terminal and the terminals inside editors, several displays, scaling above 100%, and the glass of the panel are untested. The Arm build has never been run.

## Install

1. Download [x64 or Arm64](https://github.com/orlifera/portineria/releases), from the newest release named *Portineria for Windows*, and unzip it where you want to keep it.
2. Open `Portineria.exe`. It isn't signed, so Windows may warn: **More info**, then **Run anyway**.
3. The door is next to the clock, perhaps behind the **^**. Drag it out to keep it in sight.

To remove it, switch off *Open when I sign in*, quit it, and delete its folder and `%APPDATA%\Portineria`.

## How stopping differs

On the Mac, *Stop* always asks the server politely, as Control-C does. Windows can send Ctrl+C only to everything in a console at once, so that would also hit your shell and whatever else runs there.

- **The server has a console to itself**, together with the commands that started it: *Stop* sends Ctrl+C. If the server ignores that for 6 seconds, the button turns into *Force stop*.
- **It shares its console**, which is the usual case when you typed `npm run dev` in a terminal, **or it has none:** *Stop* ends it at once, like *End task* in Task Manager. The server can't save or clean up anything first.

Either way your shell stays open. Stop also ends the command that started the server, such as npm, and what that command started: runtimes, npm's own shells, and console programs inside the project. Portineria doesn't end a browser or an editor that the server opened. Node may, because it can take the programs it started down with it.

Before stopping, Portineria looks again whether it still is the same process.

While the pointer is over the panel, the list keeps still, so that a click can't land on another server. One that ended stays as *Stopped*, and new ones go to the end. When the pointer leaves, the list tidies itself.

## Other differences

| Mac | Windows |
|---|---|
| The number of servers stands next to the icon | It is part of the icon |
| Only your own programs are listed | *Other ports in use* also names Windows itself, services and other users' programs. High ports (49152 and up) that belong to Windows are left out |
| AirPlay Receiver is named | File sharing, Docker and WSL are named. For Docker and WSL Windows only shows a helper program, so Portineria can't tell which container or Linux program it is, and can't stop it |
| A runtime in a project's folder is a dev server | The same, unless its script is installed somewhere else and is no known server. On Windows many coding agents and editor tools run on Node or Python themselves |
| `~/Library` is never a project | Nor are `AppData`, folders such as `.vscode` in your own folder, Program Files and Windows |

A server that runs as administrator is listed under *Other ports in use*, with *No access*: Windows doesn't show its folder to other programs, and Portineria never asks for administrator rights.

## In scripts

Add the `cli` folder next to `Portineria.exe` to your `PATH`. Then, in any terminal:

    portineria list              # add --json for scripts
    portineria stop 3000

## Privacy

No network, no account. Portineria asks Windows for the ports in use, and for the folders and commands of your own processes. None of it is saved or sent. Settings are in `%APPDATA%\Portineria\state.json`, and problems are written to `log.txt` next to it.

## Build it

Needs the .NET 10 SDK, on Windows, macOS or Linux.

    dotnet test windows/tests/Core.Tests
    scripts/build-windows.sh            # or: scripts/build-windows.sh win-arm64

`windows/src/Core/Ports.cs` decides what a dev server is and what *Stop* reaches. `windows/src/App/Probe.cs` talks to Windows. `windows/src/Kit` is shared with my other apps for Windows. `windows/tests/live/live.ps1` is the test on a real desktop. A tag like `windows-v0.1.0` makes a pre-release.
