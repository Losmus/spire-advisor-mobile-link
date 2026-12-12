# SpireAdvisor Mobile Link（尖塔顾问·手机连线版）

> **核心定位**：电脑端运行 [SpireNet](https://github.com/YuuLuo/spirenet) 强化学习推理服务，安卓手机端（[Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)）运行轻量化 C# 客户端 Mod，通过局域网（LAN）实时获取动作胜率 `P(Win)`、局面估值 `V`、Top-K 高亮框与辅助/自动爬塔能力。
>
> ⚠️ **注意**：本 Mod **不在手机本地运行 AI 模型**，手机端仅负责采集公开游戏状态帧并渲染 UI，推理算力由同一局域网下的 PC 服务端提供。

基于上游开源项目 [YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor)（`v1.9.0` / 适配《杀戮尖塔2》`v0.115.0`，upstream commit `e4e55d5c`）构建。这是一个**非官方移动端局域网连线适配分支（Mod ID: `SpireAdvisorMobileLink`）**，所有移动端功能均已独立放置在 `mod/src/MobileLink/` 下，原版 `SettingsPanel.cs` 保持零改动，方便后续同步上游更新。

---

## 目录结构

```text
spire-advisor-mobile-link/
├── AGENTS.md                       # AI 开发者接手必读：架构边界、红线约束、源码地图与真机调试命令
├── CLAUDE.md                       # Claude Code 等工具自动引导入口（指向 AGENTS.md）
├── docs/
│   ├── ARCHITECTURE_AND_PROTOCOL.md # 双端数据流、TCP 二进制帧协议与 Sts2MobileLauncher 真机环境细节
│   ├── ROADMAP_AND_TASKS.md         # 任务拆解与进度汇总
│   ├── 远程使用教程-Tailscale.md     # 出门在外远程连家里电脑教程（中文，免费 Tailscale 方案）
│   └── REMOTE_PLAY_GUIDE_TAILSCALE.md # Remote play guide via Tailscale (English)
├── mod/                            # C# (.NET 9 / Godot 4) 客户端 Mod 源码（v1.9.0 基线）
│   ├── src/                        # Entry, Config, Advisor, Decisions, Game, Net, Ui
│   ├── HostSrc/                    # 公开状态编码器 ObsEncoder
│   ├── Shim/                       # 编译期访问桥接
│   ├── refs/README.md              # 编译期引用 DLL 说明（GodotSharp / 0Harmony / sts2.publicized）
│   ├── SpireAdvisor.csproj
│   └── SpireAdvisor.json
├── vocab/                          # STS2 v0.115.0 / v0.114.0 词表与本地化数据
├── config/
│   └── SpireAdvisor.config.mobile.example.json  # 手机连线版配置模板（auto_manage_server: false）
└── scripts/
    ├── package_mobile_mod.ps1      # 生成剔除 server/ 的 ~730 KB 手机精简包 dist\SpireAdvisor-Mobile-LAN.zip
    ├── deploy_adb.ps1              # 通过 ADB 一键导入并启用到手机 Sts2MobileLauncher
    └── start_pc_lan_server.ps1     # 电脑端一键启动 0.0.0.0:47811 局域网推理服务并显示本机 IP（与 PC 版 47800 隔离）
```

---

## 快速使用（精简基线版）

### 1. 电脑端启动局域网推理服务

前提：电脑已安装《杀戮尖塔2》（`v0.115.0`）、PC 版 `SpireAdvisor` 及 `.pt` 模型权重。

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\start_pc_lan_server.ps1
```

终端会打印电脑当前的局域网 IP（例如 `192.168.1.3:47811`）并监听 `0.0.0.0:47811`（与电脑版默认端口 `47800` 完全隔离，可双端同时运行）。

### 2. 打包手机端精简 Mod

- **方式 A（直接复用本机 Steam 已安装的 `SpireAdvisor.dll`，无需配置编译环境）**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\package_mobile_mod.ps1 -FromSteamMod -ServerHost 192.168.1.3
  ```
- **方式 B（从 `mod/` 源码重新编译打包，需 `.NET 9 SDK` 并按 `mod/refs/README.md` 放入引用 DLL）**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\package_mobile_mod.ps1 -ServerHost 192.168.1.3
  ```

产物输出至 `dist\SpireAdvisor-Mobile-LAN.zip`（已剔除电脑端 `server/` 目录，内含 `SpireAdvisorMobileLink.dll`、`SpireAdvisorMobileLink.json`、`vocab/` 与预填好局域网 IP 的 `SpireAdvisor.config.json`）。

> **迁移提示**：由于 Mod ID 已从 `SpireAdvisor` 独立为 `SpireAdvisorMobileLink`，若手机里之前装过旧版 `SpireAdvisor`，请在 `Sts2MobileLauncher` 中卸载或关闭旧条目后再启用新条目。

### 3. 安装到手机 `Sts2MobileLauncher`

- **ADB 一键导入并启用**：手机开启 USB 调试连上电脑后执行：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\deploy_adb.ps1
  ```
- **手动导入**：把 `dist\SpireAdvisor-Mobile-LAN.zip` 发到手机，在 `Sts2MobileLauncher` 底部 **「模组 → 导入」** 中选择该压缩包并打开启用开关。

---

## 已完成与后续计划（Roadmap）

- [x] **独立连线设置菜单与热切 IP/端口**：独立 `MobileLinkPanel`（原版 `SettingsPanel.cs` 零改动），支持软键盘输入、`IP:端口` 粘贴拆分、即时重连与主菜单实时状态同步
- [x] **零服务端改动局域网自动发现**：独立 `LanDiscovery.cs` 使用 TCP `/24` 并发 `hello` 握手自动搜索电脑（支持默认端口 `47811` 回退）
- [x] **未连接状态防误会提示**：未连上电脑时明确提示 AI 运行在 PC 端，并提供配置 IP / 自动搜索 / 立即重连快捷按钮
- [x] **固定第二行触控工具栏**：独立 `MobileTouchBar.cs`，在展开与折叠态下均固定于第二行（`LAN ●/○`、`高亮 ●/○`、`自动 ●/○` 严格二态 + 实心 `单步` 主按钮），补齐原生触控拖拽与 `ScanState.Auto` 搜刮界面 `单步` 执行
- [x] **独立 Mod ID 与防火墙提示**：`SpireAdvisorMobileLink` 避免双端同装冲突，`start_pc_lan_server.ps1` 增加端口占用预检与 Windows 防火墙入站提示
- [ ] **远程服务器模式（规划中）**：计划支持连接远程推理服务器，方便脱离局域网使用
- [ ] **词表资源内嵌兜底（按需）**：若未来出现从内存加载 DLL 的安卓加载器，再为 `vocab/*.json` 增加内嵌资源回退

---

## 致谢与开源协议

- 上游核心架构与推理模型来自 [YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor) 与 [YuuLuo/spirenet](https://github.com/YuuLuo/spirenet)（感谢原作者开源）
- 安卓运行环境支持来自 [ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)
- 本项目为非官方移动端局域网连线适配分支，遵循 [MIT License](LICENSE) 开源并完整保留上游版权声明。
