**New**

- Settings → Luckstrap is split into sections: Updates, Crash reports, Behaviour and Diagnostics.
- Check for updates now: a button in Settings → Luckstrap reports whether a newer release exists without starting Roblox.
- Crash reports: when Luckstrap hits an exception it writes a report to `%LOCALAPPDATA%\Luckstrap\Logs\Crashes`. The crash dialog can copy it or open a pre-filled GitHub issue. Nothing is uploaded on its own. Turn it off at Settings → Luckstrap → Save crash reports.
- Settings search: the box above the sidebar filters pages. Ctrl+F focuses it, Ctrl+S saves.
- Update downloads are verified with SHA-256 against `SHA256SUMS.txt` from the release when the file is present.
- Automated tests: `Bloxstrap.Tests` covers version parsing, the update service, crash report redaction and localisation resources. CI runs them before every build.
- Settings → Appearance shows the theme presets as colour swatches (background, sidebar, accent and text preview) instead of a plain drop-down.
- The friends list shows a spinner on first load and its cards fade in. Check for updates shows a spinner while checking.
- Hovering a settings card fades the highlight in and out instead of switching instantly.

**Changes**

- The Save button stays disabled until something actually changes, and closing with unsaved changes warns for every setting, not only FastFlags.
- The settings window remembers its position on monitors placed left of or above the main screen.
- The issue templates and crash help links point at the Luckstrap wiki instead of the upstream Bloxstrap pages.
- Page transitions in the settings window are a little snappier (220 ms).
- Dependency bumps: Microsoft.Windows.CsWin32 0.3.382, System.Security.Cryptography.ProtectedData 11.0.1.

**Fixes**

- Picking "System default" after another language no longer keeps the previous language.
- Comparing a three-part version with a four-part one (3.5.0 against 3.5.0.0) no longer reports a newer version.
- Exporting diagnostic data over an existing file no longer leaves a corrupt archive behind.
- Exporting a custom theme over an existing file no longer leaves a corrupt archive behind.
- Renaming the selected custom theme now updates the saved selection, so editing, exporting or deleting it no longer looks in the old folder.
- The accounts page clears the previous account's avatar when switching accounts and ignores late avatar downloads for the old account.
- Refreshing the friends list while a load is already running is queued instead of being dropped.
- The logs page clears the old log when the list is refreshed, and typing in the search box no longer wipes the "no log files" message.
- Opening the mods folder creates it first if it does not exist yet.
- The settings window position is no longer saved when closing is cancelled.
- A cached update file that fails verification is downloaded again instead of being reused forever.
- Partial update downloads and stale packages are cleaned up once an update is in place.
- Exceptions on the UI thread are reported once instead of being swallowed silently.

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

`SHA256SUMS.txt` lists the SHA-256 of every file above. Auto-update checks the downloaded package against it.
