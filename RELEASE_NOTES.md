**v3.6.3**

- Settings search now shows a result list with the actual settings inside pages: typing 更新 / 帧率 / 主题 / 崩溃 lists matching pages and matching setting items (Check for updates, FPS limit, theme, crash reports, ...), each with the page it lives on. Click a result or press Enter to jump there.
- Friends: a request timeout is no longer treated as "page left" — a stalled load now shows the error with a Retry button instead of spinning forever.
- Friends: an account with zero friends now shows the empty state instead of "failed to load".
- Settings: closing the window with the X button no longer drops what you typed in a text box (bindings are committed before the unsaved-changes check).
- Ctrl+S right after changing a setting now saves on the first press instead of waiting for the 800 ms dirty timer.
- FastFlags: turning Reset configuration on and off keeps the backup across the page rebuild, so the previous flags come back.
- Toggling the friends list switch no longer saves unrelated unsaved settings.
- Search no longer reveals hidden pages (FFlag editor warning page) or the friends entry when the friends list is off.

**v3.6.2 fixes**

- Settings search now matches keywords from page content, not just navigation titles. Searching "更新" finds the Luckstrap page with Check for updates, and terms like "崩溃", "帧率", "主题", "账号", "清理" now find their pages too. (The first build read Wpf.Ui's empty PageTag property; the navigation tags live in FrameworkElement.Tag.)

**v3.6.1 fixes**

- Friends list names are back. Roblox now returns only friend ids from `/friends` (name and displayName come back as empty strings), so names are fetched in bulk from `users.roblox.com` right after the list loads.
- Friend presence no longer fails when someone is offline: `placeId`, `rootPlaceId` and `universeId` are nullable now, so the presence request stops throwing on `null` and the in-game / online / offline grouping, status text and Join button work again.
- The `/friends/online` fallback understands the new nested `userPresence` response (with place id and instance id), and `/friends/find` is requested without the unsupported `limit` parameter that returned HTTP 400.

**v3.6.0**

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
- Account and friend avatars fade in when they finish loading, and the friend counter animates from the old value to the new one.
- Translations: ja, ko, ru, de, fr, es-ES, pt-BR and it are completed to 100% coverage (845 strings each), joining zh-CN, zh-TW and zh-HK.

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
- Auto-update downloads are no longer cut off after 15 seconds on slow connections: the timeout only applies until the response headers arrive.
- After an auto-update, a `roblox://` launch link is no longer swallowed by the `-upgrade` flag, so the game is joined instead of opening the home screen.
- Default FastFlags (`FLogNetwork`, fullscreen handling) are written to disk on first run, so activity tracking, Discord status and server history work without saving the settings page first.
- The Roblox channel stored in the registry is no longer ignored or cleared when the launch link has no `channel:` parameter, and the `gameLocale:` rewrite no longer blanks the locale when there is no match.
- Activity tracking no longer stops for the rest of the session when a log line does not match the expected format.
- Removing a file mod restores the original file from the Roblox package again (archive entries use forward slashes, and root-level packages are included).
- Clearing the server history keeps old entries from coming back when a running game ends.
- Favorites, saved accounts and server history are written atomically, and a file that fails to load is kept as `.corrupt` instead of being overwritten with empty data.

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
