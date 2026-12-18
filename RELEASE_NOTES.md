**New**

- The friends list is enabled by default. A new install shows the Friends entry in the sidebar.

**Changes**

- The friends list toggle is on the Luckstrap settings page, alongside Auto update and Process priority.
- The Experimental settings page and its sidebar entry are removed.
- Upgrades keep the saved friends list choice.
- Friends page polling backs off on repeated failures: 60 seconds, then 120 seconds, then 300 seconds. Manual refresh or a successful refresh returns to 60 seconds.

**Fixes**

- None.

**Files**

| File | Runtime | Size | Startup |
|---|---|---|---|
| `Luckstrap-full.exe` | none | 177 MB | 1.3–1.6 s |
| `Luckstrap-lite.exe` | .NET 10 desktop runtime | 13 MB | 1.5–2.0 s |
| `Luckstrap.exe` | none | 79 MB | 2.3–3.0 s |
| `Luckstrap-v*-win-x64-full-compressed.zip` | none | 71 MB | 2.3–3.0 s |
| `Luckstrap-v*-win-x64-lite-compressed.zip` | .NET 10 desktop runtime | 5 MB | 1.2–1.5 s |

Each exe is a single file. The zips hold the same two builds: `full-compressed` is self-extracting and adds about a second to startup, `lite-compressed` extracts to an exe and a set of dlls in the same folder.

`Luckstrap.exe` is the compressed self-contained build. Older clients use it for auto-update.

`lite` builds require the .NET 10 desktop runtime.
