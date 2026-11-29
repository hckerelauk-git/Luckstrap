- New "Process priority" setting under Behaviour, applied on the next Roblox launch
- Discord status shows the launcher icon and your avatar while you are not in a game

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

---------------------------------------------------------------------------------------------------

- 设置 → 行为新增「进程优先级」，下次启动 Roblox 时生效
- 没进游戏时 Discord 状态显示启动器图标和当前账号头像

**文件说明**

| 文件 | 运行时 | 大小 | 启动 |
|---|---|---|---|
| `Luckstrap-full.exe` | 不需要 | 177 MB | 1.3–1.6 秒 |
| `Luckstrap-lite.exe` | .NET 10 桌面运行时 | 13 MB | 1.5–2.0 秒 |
| `Luckstrap-v*-win-x64-full-compressed.zip` | 不需要 | 71 MB | 2.3–3.0 秒 |
| `Luckstrap-v*-win-x64-lite-compressed.zip` | .NET 10 桌面运行时 | 5 MB | 1.2–1.5 秒 |

两个 exe 都是单文件。压缩包里是同样的两个版本：`full-compressed` 启动时自解压，启动时间多约一秒；`lite-compressed` 解压后是 exe 和若干 dll，放在同一目录。

不带后缀的 `Luckstrap.exe` 是压缩且自带运行时的版本，供旧版本自动更新使用。

`lite` 版本需要 .NET 10 桌面运行时。
