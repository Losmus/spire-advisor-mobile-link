# SpireAdvisor Mobile Link（尖塔顾问·手机连线版）

> **核心定位**：电脑端运行 [SpireNet](https://github.com/YuuLuo/spirenet) 强化学习推理服务，安卓手机端（[Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)）运行轻量化 C# 客户端 Mod，通过局域网（LAN）实时获取动作胜率 `P(Win)`、局面估值 `V`、Top-K 高亮框与辅助/自动爬塔能力。
>
> ⚠️ **注意**：本 Mod **不在手机本地运行 AI 模型**，手机端仅负责采集公开游戏状态帧并渲染 UI，推理算力由同一局域网下的 PC 服务端提供。

基于上游开源项目 [YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor)（`v1.9.0` / 适配《杀戮尖塔2》`v0.115.0`，upstream commit `e4e55d5c`）构建。当前仓库保存已真机验证跑通的**精简基线版客户端源码与自动化打包/ADB 部署工具链**。

---

## 目录结构

```text
spire-advisor-mobile-link/
├── AGENTS.md                       # AI 开发者接手必读：架构边界、红线约束、源码地图与真机调试命令
├── CLAUDE.md                       # Claude Code 等工具自动引导入口（指向 AGENTS.md）
├── docs/
│   ├── ARCHITECTURE_AND_PROTOCOL.md # 双端数据流、TCP 二进制帧协议与 Sts2MobileLauncher 真机环境细节
│   └── ROADMAP_AND_TASKS.md        # P0/P1/P2 任务拆解书（精确到待修改类/方法的设计蓝图与验收标准）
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
    └── start_pc_lan_server.ps1     # 电脑端一键启动 0.0.0.0:47800 局域网推理服务并显示本机 IP
```

---

## 快速使用（精简基线版）

### 1. 电脑端启动局域网推理服务

前提：电脑已安装《杀戮尖塔2》（`v0.115.0`）、PC 版 `SpireAdvisor` 及 `.pt` 模型权重。

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\start_pc_lan_server.ps1
```

终端会打印电脑当前的局域网 IP（例如 `192.168.1.3:47800`）并监听 `0.0.0.0:47800`。

### 2. 打包手机端精简 Mod

- **方式 A（直接复用本机 Steam 已安装的 `SpireAdvisor.dll`，无需配置编译环境）**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\package_mobile_mod.ps1 -FromSteamMod -ServerHost 192.168.1.3
  ```
- **方式 B（从 `mod/` 源码重新编译打包，需 `.NET 9 SDK` 并按 `mod/refs/README.md` 放入引用 DLL）**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\package_mobile_mod.ps1 -ServerHost 192.168.1.3
  ```

产物输出至 `dist\SpireAdvisor-Mobile-LAN.zip`（已剔除电脑端 `server/` 目录，仅保留 `SpireAdvisor.dll`、`SpireAdvisor.json`、`vocab/` 与预填好局域网 IP 的 `SpireAdvisor.config.json`）。

### 3. 安装到手机 `Sts2MobileLauncher`

- **ADB 一键导入并启用**：手机开启 USB 调试连上电脑后执行：
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\deploy_adb.ps1
  ```
- **手动导入**：把 `dist\SpireAdvisor-Mobile-LAN.zip` 发到手机，在 `Sts2MobileLauncher` 底部 **「模组 → 导入」** 中选择该压缩包并打开启用开关。

---

## 后续移动端改造计划（Roadmap）

- [ ] **游戏内直改电脑 IP 与局域网自动发现**：在 `⚙ 设置` 面板中增加 `server_host:server_port` 软键盘输入框与 UDP 局域网一键搜电脑，告别路由器换 IP 后手改配置文件
- [ ] **未连接状态防误会提示**：未连上电脑时在 HUD 明确提示「未连接电脑算力端：请在电脑启动服务端并在 `⚙` 中填写电脑 IP」
- [ ] **原生触控快捷栏**：在 HUD / 迷你悬浮条上直接提供 `✨ 高亮(F6)`、`👆 单步辅助(F9)`、`🤖 自动爬塔(F10)` 触控按钮，并补齐 `InputEventScreenTouch` / `InputEventScreenDrag` 兼容与小屏热区放大
- [ ] **词表资源内嵌兜底**：支持将 `vocab/*.json` 内嵌或兼容更多安卓加载器路径，独立Mod ID（`SpireAdvisorMobileLink`）避免双端同装冲突

---

## 致谢与开源协议

- 上游核心架构与推理模型来自 [YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor) 与 [YuuLuo/spirenet](https://github.com/YuuLuo/spirenet)
- 安卓运行环境支持来自 [ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)
- 本项目遵循 [MIT License](LICENSE) 开源。
