**New**

- Friends page in the sidebar. Lists the friends of the signed-in account with avatar, online state and the game they are in. The join button starts that game through Luckstrap.

**Fixes**

- The client's cached account is updated when an account is switched, so launching no longer fails with a username validation error.
- Switching to a saved account whose login cannot be decrypted is refused.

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
