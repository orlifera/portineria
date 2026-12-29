# Portineria: design

**Goal:** end "port 3000 is already in use". Show who holds a port, and free it safely.

**Constraints:** macOS 26 or later, Swift only, no permissions, no helper programs.

**Approaches considered:** running `lsof` and reading its text (slow, and the text varies), a list the user keeps by hand (always out of date), asking macOS directly through `libproc` (chosen).

**Decisions**
- A dev server needs both a known runtime and a project's folder. The folder alone is not enough: editors and coding agents work in the same folders, and must never get a Stop button.
- Stop signals the whole process group if a runtime in the same project leads it, which is what the terminal does with Control-C. If a shell or an agent leads the group, only the server and the runtimes right above it are signalled.
- Before a signal, the port is read again. The process has to be the same one, with the same start time, because macOS reuses numbers.
- The first signal is always the polite one. Force needs a second click.
- Addresses use `localhost` and not `127.0.0.1`, because some servers only listen on IPv6.
- The panel looks every 2 seconds while it is open and every 10 seconds otherwise.
