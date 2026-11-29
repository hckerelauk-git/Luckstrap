- Discord status: the small image is your own avatar when "Show Roblox account" is on, the game creator's avatar when off
- Join button shows for private servers as well, not only public ones
- Discord options apply on save, no restart
- Buttons with no link are skipped
- README is bilingual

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

- Discord 状态：开「显示 Roblox 账户」时小图是自己的头像，关掉时是游戏作者的头像
- 私服也会显示加入按钮，不再只有公开服务器才有
- Discord 开关保存后立即生效，不用重启
- 缺少链接的按钮会被跳过
- README 改成中英双语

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
