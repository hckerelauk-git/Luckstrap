<p align="center">
    <img src="Images/Luckstrap.png" width="128">
</p>

<h1 align="center">Luckstrap</h1>

----

A multi-purpose Roblox launcher based on [Bloxstrap](https://github.com/bloxstraplabs/bloxstrap).

## Features

- **Multiple accounts**: saved login states, switch without re-entering a password
- **Favourites**: store Place IDs, game links and private server codes
- **Quick launch**: start from favourites or recently played
- **Region filter**: filter servers by region, or list all of them
- **Recently played**: keeps the last 50 servers
- **Network diagnostics**: tests each domain on the launch path
- **Discord status**: shows the current game and server, supports BloxstrapRPC
- **FastFlags**: editor, presets, profiles, old client versions
- **Mods**: death sound, mouse cursor, fonts, emoji
- **Process priority**: sets the priority of the Roblox process
- **Interface**: several launcher styles, follows the system language

## Install

Download a build from [Releases](https://github.com/hckerelauk-git/Luckstrap/releases).

`Luckstrap-full.exe` is a single file and needs no runtime. `Luckstrap-lite.exe` needs the .NET 10 desktop runtime.

## Migrating from Bloxstrap

Install over the existing one. Config lives in `%LOCALAPPDATA%\Luckstrap`, separate from Bloxstrap.

## Documentation

The `?` next to each setting links to its page.

- [FastFlags presets](https://github.com/hckerelauk-git/Luckstrap/wiki/FastFlags)
- [Game tracking and Discord status](https://github.com/hckerelauk-git/Luckstrap/wiki/Activity-Tracking)
- [Mods](https://github.com/hckerelauk-git/Luckstrap/wiki/Mods)
- [Shortcut icons](https://github.com/hckerelauk-git/Luckstrap/wiki/Shortcut-Icons)
- [Game language](https://github.com/hckerelauk-git/Luckstrap/wiki/Localisation)
- [Roblox download fails](https://github.com/hckerelauk-git/Luckstrap/wiki/Unable-to-download-Roblox)
- [Roblox crashes or does not launch](https://github.com/hckerelauk-git/Luckstrap/wiki/Roblox-crashes-or-does-not-launch)

## FAQ

**Will this get me banned**

No. The game process is not modified, and game memory is not read or written.

**Missing DLL**

`Luckstrap-lite.exe` needs the .NET 10 desktop runtime. `Luckstrap-full.exe` does not.

**SSL errors**

Run the network diagnostics in settings.

**Antivirus flags it**

Unsigned binaries get false positives. The source is in this repository.

**Updates**

Checked at launch, downloaded through GitHub mirrors.

## Building

Requires the .NET 10 SDK.

```
dotnet publish Bloxstrap/Bloxstrap.csproj -c Release -r win-x64 --self-contained true -o publish
```

## License

MIT

---------------------------------------------------------------------------------------------------

基于 [Bloxstrap](https://github.com/bloxstraplabs/bloxstrap) 修改的多功能 Roblox 启动器

## 功能

- **多账号**：保存多个账号的登录态，一键切换
- **收藏**：保存常用游戏，支持 Place ID、游戏链接、私服访问码
- **快速启动**：从收藏或最近玩过启动游戏
- **区服选择**：按地区筛选服务器，也可查看全部服务器
- **最近玩过**：保留最近 50 个服务器记录
- **网络诊断**：检测启动链路上各域名的连通性
- **Discord 状态**：显示当前游戏与服务器，支持 BloxstrapRPC
- **FastFlags**：编辑器、预设、方案管理、旧版客户端
- **模组**：死亡音效、鼠标指针、字体、表情
- **进程优先级**：设置 Roblox 进程的优先级
- **界面**：多种启动器风格，跟随系统语言

## 安装

从 [Releases](https://github.com/hckerelauk-git/Luckstrap/releases) 下载。

`Luckstrap-full.exe` 是单文件，不需要运行时。`Luckstrap-lite.exe` 需要 .NET 10 桌面运行时。

## 从 Bloxstrap 迁移

覆盖安装即可。配置目录为 `%LOCALAPPDATA%\Luckstrap`，与 Bloxstrap 分开。

## 文档

设置里每个选项右边的 `?` 都指向对应的说明页。

- [FastFlags 预设](https://github.com/hckerelauk-git/Luckstrap/wiki/FastFlags)
- [游戏跟踪与 Discord 状态](https://github.com/hckerelauk-git/Luckstrap/wiki/Activity-Tracking)
- [模组](https://github.com/hckerelauk-git/Luckstrap/wiki/Mods)
- [快捷方式图标](https://github.com/hckerelauk-git/Luckstrap/wiki/Shortcut-Icons)
- [游戏语言](https://github.com/hckerelauk-git/Luckstrap/wiki/Localisation)
- [下载 Roblox 失败](https://github.com/hckerelauk-git/Luckstrap/wiki/Unable-to-download-Roblox)
- [Roblox 崩溃或无法启动](https://github.com/hckerelauk-git/Luckstrap/wiki/Roblox-crashes-or-does-not-launch)

## 常见问题

**会被封号吗**

不会。不修改游戏进程，不读写游戏内存。

**提示缺少 DLL**

`Luckstrap-lite.exe` 需要 .NET 10 桌面运行时，`Luckstrap-full.exe` 不需要。

**SSL 错误**

在设置中运行「网络诊断」。

**杀毒软件报毒**

未签名的程序可能被误报。源码在本仓库，可自行编译。

**自动更新**

启动时检查更新，通过 GitHub 镜像下载。

## 编译

需要 .NET 10 SDK。

```
dotnet publish Bloxstrap/Bloxstrap.csproj -c Release -r win-x64 --self-contained true -o publish
```

## 许可

MIT
