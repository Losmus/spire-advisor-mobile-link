# 远程使用教程（出门在外连家里电脑 · Tailscale 免费方案）

> **适用场景**：人在外面使用 4G/5G 或其他 Wi-Fi 时，让手机端的 **SpireAdvisor Mobile Link（尖塔顾问 · 手机连线版）** 加密直连家里电脑上的推理服务。
>
> **特点**：**完全免费**（个人版）、**无需公网 IP**、**无需路由器端口映射**、**无需修改任何代码**，整个配置大约 5 分钟。

---

## 准备工作

- 家里电脑：Windows，已安装《杀戮尖塔2》（`v0.115.0`）、PC 版 `SpireAdvisor` 及 `.pt` 模型权重。
- 安卓手机：已安装 `Sts2MobileLauncher` 与 `SpireAdvisorMobileLink`。
- 一个用于登录 Tailscale 的账号（GitHub / Google / Microsoft 均可，两端需登录**同一个账号**）。

---

## 配置步骤

### 第 1 步：两端安装 Tailscale
- **电脑端（Windows）**：前往官网下载安装 Tailscale Windows 客户端：https://tailscale.com/download/windows
- **手机端（Android）**：前往 Google Play 或官网下载安装 Android 客户端：https://tailscale.com/download/android

### 第 2 步：登录同一个账号
1. 在电脑和手机上分别打开 Tailscale，登录**同一个账号**。
2. 登录成功后，两端会自动加入同一个加密虚拟私网（Tailnet）。
3. 在电脑或手机的 Tailscale 设备列表中，找到你的电脑，记下它被分配的 **虚拟内网 IP**（形如 `100.x.y.z`，该地址固定不变）。

### 第 3 步：电脑端启动推理服务
1. 保持电脑开机并**不要休眠**（可在 Windows「电源与睡眠」中关闭自动睡眠）。
2. 双击运行 **`start_pc_lan_server.bat`**（来自 `SpireAdvisor-Mobile-Link-PC-Host.zip`）。
3. 等待窗口出现绿色提示：
   ```text
   服务启动成功！请勿关闭本窗口，并保持电脑不休眠；现在可在手机端「LAN -> 自动搜索电脑」连接。
   ```
   - 默认监听独立端口 **`47811`**，与电脑端 `SpireAdvisor` 的 `47800` 完全隔离，互不影响。

### 第 4 步：手机端连接
1. 在手机上确认 **Tailscale 处于已连接（Connected）状态**。
2. 打开《杀戮尖塔2》→ 点击 HUD 第二行的 **`LAN ○`**。
3. 在 IP 输入框填入步骤 2 记下的 **电脑 Tailscale IP（`100.x.y.z`）**，端口填 **`47811`**（也可直接粘贴 `100.x.y.z:47811`）。
4. 点击 **「保存并连接」**，看到 **`LAN ●`** 变绿即连接成功！

---

## 常见问题与小提示

1. **为什么出门时不能点「自动搜索电脑」？**
   - 「自动搜索电脑」只扫描手机当前所在局域网的 `/24` 网段，不会扫描 Tailscale 虚拟网段。
   - **只需要第一次手动输入一次 `100.x.y.z`**，该地址会永久保存且固定不变，以后出门打开 Tailscale 后直接重连即可。

2. **连不上怎么办？排查这 3 项：**
   - **电脑是否休眠了**：休眠会导致服务无法响应。
   - **Windows 防火墙是否放行了 TCP `47811` 入站**：可在管理员 PowerShell 中执行一次：
     ```powershell
     netsh advfirewall firewall add rule name="SpireAdvisor LAN 47811" dir=in action=allow protocol=TCP localport=47811
     ```
   - **手机和电脑的 Tailscale 是否都在线**：打开 Tailscale App 查看对方设备是否显示在线。

3. **延迟和体验如何？**
   - 多数情况下 Tailscale 会建立加密 P2P 直连；即使在严格网络下走官方免费 DERP 中继（延迟约 `50~150ms`），对于回合制的《杀戮尖塔2》依然非常流畅。

4. **是否收费？有流量限制吗？**
   - Tailscale **Personal Free（个人免费版）** 足够个人长期使用（支持最多 3 个用户 / 100 台设备，普通使用无额外流量费）。
   - 如果需要其他备选工具，也可以使用同类的 **ZeroTier**（https://www.zerotier.com/），配置思路完全一致。
