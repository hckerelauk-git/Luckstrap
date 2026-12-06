**New**

- Games, servers, accounts and friends open in a separate window. The top four items in the settings sidebar open it.

**Fixes**

- Private servers are labelled private in recently played. The access code is read from any join log line, and older entries that carry an access code are treated as private.
- The friends list stays usable when the presence service fails. The status column shows Unknown.
- Friend list errors report the HTTP status.
- Trailing periods removed from the new settings strings.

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
