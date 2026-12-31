<div align="center">

<img src="docs/images/icon.png" width="112" alt="">

# Portineria

[![Tests](https://raw.githubusercontent.com/orlifera/portineria/badges/tests.svg)](https://github.com/orlifera/portineria/actions/workflows/tests.yml) [![Core coverage](https://raw.githubusercontent.com/orlifera/portineria/badges/coverage.svg)](#tests) [![Version](https://raw.githubusercontent.com/orlifera/portineria/badges/version.svg)](https://github.com/orlifera/portineria/releases/latest)

**Who's on port 3000? See every dev server on your Mac, and stop it with a click.**

Native Swift, for macOS 26 and later on Apple silicon. No permissions needed. There is a [version for Windows 11](docs/windows.md) too, in beta.

<img src="docs/images/panel.webp" width="390" alt="The panel: four dev servers with project, port, tool and age, each with Open and Stop, and the other ports in use below">

</div>

*Portineria* is Italian for the *porter's desk* at the entrance of a building. It lives in the menu bar and knows who is in.

- **Project, port and age.** So you find the server you started on Thursday.
- **Open** shows it in your browser. Right-click for its address or its folder.
- **Stop** does what <kbd>⌃</kbd><kbd>C</kbd> does in the terminal. If the server ignores that, the button turns into *Force stop*.
- **The list keeps still** while you point at it, so a server that ends doesn't put another one under your click. It stays as *Stopped* until you move away.
- **Other ports in use** names the programs that hold the rest, such as the AirPlay Receiver on 5000. Portineria can't stop those.
- **The Wi-Fi sign** means a server listens on your network, not only on this Mac.

## What counts as a dev server

Node, Bun, Deno, Python, Ruby, PHP, Java and a few others, when they were started in a project's folder, and programs built inside one. Editors, coding agents and apps never count, even when they work in the same folder.

If one command started several servers, *Stop* stops them all, as in the terminal.

## Install

    brew install xcodegen
    ./scripts/install.sh         # build, sign with your own certificate if you have one, install

For Windows, see [Portineria for Windows](docs/windows.md).

## In scripts

    alias portineria=/Applications/Portineria.app/Contents/MacOS/Portineria
    portineria list              # add --json for scripts
    portineria stop 3000

## Privacy

No network, no account. Portineria asks macOS for your own processes: their ports, folders and commands. None of it is saved or sent. Its settings are in `~/Library/Application Support/Portineria`.

## Work on it

    ./scripts/test.sh
    xcodegen && open Portineria.xcodeproj

Set `PORTINERIA_DATA=/some/folder` to run with other settings than your own.

`Sources/Core/Ports.swift` decides what a dev server is and what *Stop* reaches, and is covered by `Tests`. `Sources/Services/Probe.swift` talks to macOS. The reasons behind it all are in [docs/design.md](docs/design.md).

Push a tag like `v1.0.0` and GitHub builds a release. `scripts/deploy-site.sh` then publishes `site/` with it. A build from `install.sh` contains the name on your certificate, so don't share it.

## Tests

GitHub runs the tests on every push. Core coverage is the share of lines in `Sources/Core`, the app's logic, that they run. Windows and calls to macOS are left out of that number. The run fails if it drops below 100%.

GitHub also draws the main screens with invented data and compares them, pixel by pixel, with the pictures in `Tests/Screens`. After a change you want, let GitHub draw the new ones, take them with `swift -O scripts/screens.swift accept`, look at them and commit them.

## License

[MIT](LICENSE).
