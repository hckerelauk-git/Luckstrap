**New**

- Five more themes: Midnight, Forest, Violet, Sunset and Sakura. Each one sets an accent colour on top of light or dark.
- An Experimental page in settings. Turning on the friends list adds a sidebar entry for it.
- The friends list shows friends as cards, several per row.
- Friends are grouped by status: in game, online, offline.
- The friends list sorts by status or by name.
- Empty and failed states have a retry button. A failed load shows the reason.

**Changes**

- The sidebar has separate entries for games, servers and accounts.
- The friends list is off by default and lives behind the Experimental page.
- The default settings page opens after the window is drawn.

**Fixes**

- The games window opens on the games page.
- The accounts page shows the current account.
- Online status falls back to the online friends list when the presence service fails.
- The friends list loads. It calls the friends endpoint Roblox currently uses and falls back to the older one.
- Requests that need a login now send the account cookie.
- Private servers are labelled private in recently played, including when the access code is logged after the join line.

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
