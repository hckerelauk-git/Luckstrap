<p align="center">
    <img src="Images/Luckstrap.png" width="128">
</p>

<h1 align="center">Luckstrap</h1>

<p align="center">
  <a href="https://www.bilibili.com/video/BV1aqS7zyEwD/"><b>▶ Demo video (Bilibili, 46s, Chinese UI)</b></a>
</p>

----

A multi-purpose Roblox launcher based on [Bloxstrap](https://github.com/bloxstraplabs/bloxstrap).

[中文文档](README.zh-CN.md)

## Features

- **Multiple accounts**: saved login states, switch without re-entering a password
- **Friends**: friend list with online state and a join button
- **Favourites**: store Place IDs, game links and private server codes
- **Quick launch**: start from favourites or recently played
- **Region filter**: filter servers by region, or list all of them
- **Recently played**: keeps the last 50 servers
- **Network diagnostics**: tests each domain on the launch path
- **Discord status**: shows the current game and server, supports BloxstrapRPC
- **FastFlags**: editor, presets, profiles, old client versions
- **Mods**: death sound, mouse cursor, fonts, emoji
- **Process priority**: sets the priority of the Roblox process
- **Crash reports**: exceptions are saved locally with secrets removed, and can be sent as a pre-filled GitHub issue
- **Interface**: several launcher styles, searchable settings, follows the system language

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

Checked at launch, downloaded through GitHub mirrors and verified against the release checksums. Settings → Luckstrap → Check for updates runs the check on demand.

## Building

Requires the .NET 10 SDK.

```
dotnet build Bloxstrap.sln -c Release
dotnet test Bloxstrap.Tests/Bloxstrap.Tests.csproj -c Release
dotnet publish Bloxstrap/Bloxstrap.csproj -c Release -r win-x64 --self-contained true -o publish
```

## License

MIT
