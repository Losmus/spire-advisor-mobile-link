# SpireAdvisor Mobile Link v1.9.0（尖塔顾问 · 手机连线版）

> **重要说明**：本 Mod **不在手机本地运行 AI 模型**。手机端仅负责采集公开游戏状态帧并渲染 UI，推理算力由同一局域网下的电脑端 `SpireAdvisor` Python 服务提供。
>
> 本项目为基于 [YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor)（`v1.9.0` / MIT）与 [YuuLuo/spirenet](https://github.com/YuuLuo/spirenet) 的**非官方移动端局域网适配分支**，完整保留原版 MIT 版权声明。

---

## 主要特性
- **独立 Mod ID (`SpireAdvisorMobileLink`)**：不与原版 PC `SpireAdvisor` 冲突，手机端精简包约 **745 KB**（已剔除 PC `server/` 目录）。
- **独立连线设置面板 (`LAN ●/○`)**：保留原版 `SettingsPanel` 菜单零改动；点击第二行 `LAN` 按钮可查看实时连接状态、修改电脑 IP/端口（支持直接粘贴 `IP:端口`）、一键重连。
- **零服务端改动局域网自动发现**：点击「**自动搜索电脑**」即可并发扫描本地 `/24` 网段（支持默认端口 `47811` 自动回退），无需修改 PC 端 `advisor_server.py`。
- **固定第二行触控工具栏**：无论是展开还是收起（迷你条）状态，`LAN ●/○` | `高亮 ●/○` | `自动 ●/○` | **`单步`** 均固定在第二行，不随决策行增减跳动；三个开关采用严格二态显示，消除安卓触屏悬停残留高亮。
- **开箱即用移动端默认值**：
  - 新装默认界面缩放 **`150%`**（`hud_scale: 1.5`）
  - 「节奏预设」新增内置 **`零延迟`** 预设（位于「极速」左侧，所有延迟与扫描参数均为允许最小值）
  - 支持原生 `InputEventScreenTouch` / `InputEventScreenDrag` 面板拖拽

---

## 安装与使用步骤

### 1. 电脑端（同一 Wi-Fi）
1. 确保电脑已安装《杀戮尖塔2》（`v0.115.0`）、PC 版 `SpireAdvisor` 及对应 `.pt` 模型权重。
2. 双击运行 **`start_pc_lan_server.bat`**（来自 `SpireAdvisor-Mobile-Link-PC-Host.zip`），终端会监听 **`0.0.0.0:47811`** 并打印电脑的局域网 IP。
   - 默认使用独立端口 **`47811`**，与电脑端 `SpireAdvisor` 的 `47800` 完全隔离，不会互相冲突（若 `47811` 已被占用会直接提示并暂停窗口）。
   - 若手机连不上，请按终端提示在管理员 PowerShell 中放行 Windows 防火墙 TCP `47811` 入站端口。

### 2. 手机端（`Sts2MobileLauncher`）
1. 下载附件 **`SpireAdvisor-Mobile-LAN.zip`** 到手机。
2. 打开 `Sts2MobileLauncher` → 底部 **「模组 → 导入」** 选择该 ZIP 并启用 **`SpireAdvisorMobileLink`**。
   - *从旧版迁移*：若此前导入过旧 ID `SpireAdvisor`，请先在模组列表中关闭或卸载旧条目后再启用 `SpireAdvisorMobileLink`。
3. 进入游戏后点击 HUD 第二行的 **`LAN ○`** → 点击「**自动搜索电脑**」（或手动填入电脑 IP 与端口）即可秒连！

---

## 致谢与协议
- 上游核心架构与模型：[YuuLuo/spire-advisor](https://github.com/YuuLuo/spire-advisor) & [YuuLuo/spirenet](https://github.com/YuuLuo/spirenet)
- 安卓运行环境：[ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)
- 开源协议：[MIT License](LICENSE)
