<p align="center">
    <img src="Images/Luckstrap.png" width="128">
</p>

<h1 align="center">Luckstrap</h1>

<p align="center">
  <a href="https://www.bilibili.com/video/BV1aqS7zyEwD/"><b>▶ 实机演示视频（B站，46 秒）</b></a>
</p>

----

[English](README.md)

基于 [Bloxstrap](https://github.com/bloxstraplabs/bloxstrap) 修改的多功能 Roblox 启动器。

## 功能

- **多账号**：保存多个账号的登录态，切换不用重新输密码
- **好友**：好友列表显示在线状态，可直接加入
- **收藏**：保存 Place ID、游戏链接和私服访问码
- **快速启动**：从收藏或最近玩过启动游戏
- **区服选择**：按地区筛选服务器，也可列出全部
- **最近玩过**：保留最近 50 个服务器记录
- **网络诊断**：检测启动链路上各域名的连通性
- **Discord 状态**：显示当前游戏与服务器，支持 BloxstrapRPC
- **FastFlags**：编辑器、预设、方案、旧版客户端
- **模组**：死亡音效、鼠标指针、字体、表情
- **进程优先级**：设置 Roblox 进程的优先级
- **崩溃报告**：异常现场保存在本地并自动脱敏，可一键带报告去 GitHub 开 issue
- **界面**：多种启动器风格，设置页可搜索，跟随系统语言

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

启动时检查更新，通过 GitHub 镜像下载并按 release 里的校验和核对 SHA-256。设置 → Luckstrap → 检查更新 可以手动查一次。

## 编译

需要 .NET 10 SDK。

```
dotnet build Bloxstrap.sln -c Release
dotnet test Bloxstrap.Tests/Bloxstrap.Tests.csproj -c Release
dotnet publish Bloxstrap/Bloxstrap.csproj -c Release -r win-x64 --self-contained true -o publish
```

## 许可

MIT
