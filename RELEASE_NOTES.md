**Fixes**

- Joining and leaving a game in quick succession no longer leaves the previous presence on screen.
- Thumbnail updates continue after a failed request.
- Cancelling a thumbnail fetch no longer raises an unhandled exception.
- Launcher presence no longer replaces the in-game status when a game starts while the avatar is loading.
- RPC messages from a previous session are ignored while no game is running.
- Discord presence and process priority work with activity tracking disabled.
- Creator icons are retried after a failed request.
- The web bridge releases its port and token source when it could not start.
- An out-of-range priority value no longer breaks the settings dropdown.
- The launcher icon loads from the jsDelivr mirror.
- Watcher saves the current session to history on exit.

**Files**

| File | Runtime | Size | Startup |
|---|---|---|---|
| `Luckstrap-full.exe` | none | 177 MB | 1.3–1.6 s |
| `Luckstrap-lite.exe` | .NET 10 desktop runtime | 13 MB | 1.5–2.0 s |
| `Luckstrap-v*-win-x64-full-compressed.zip` | none | 71 MB | 2.3–3.0 s |
| `Luckstrap-v*-win-x64-lite-compressed.zip` | .NET 10 desktop runtime | 5 MB | 1.2–1.5 s |

The two exes are single files. The zips hold the same two builds: `full-compressed` is self-extracting and adds about a second to startup, `lite-compressed` extracts to an exe and a set of dlls in the same folder.

`Luckstrap.exe` without a suffix is the compressed self-contained build. Older clients use it for auto-update.

`lite` builds require the .NET 10 desktop runtime.
