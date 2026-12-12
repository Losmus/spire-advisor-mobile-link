# Remote Play Guide (Connect to Your Home PC Away from Home via Tailscale)

> **Use Case**: Play *Slay the Spire 2* on your Android phone over 4G/5G or an external Wi-Fi network while connecting **SpireAdvisor Mobile Link** securely to your home PC's inference server.
>
> **Highlights**: **Free** for personal use, **no public IP required**, **no router port forwarding**, and **zero code changes**. Setup takes about 5 minutes.

---

## Prerequisites

- **Home PC (Windows)**: *Slay the Spire 2* (`v0.115.0`), PC `SpireAdvisor`, and `.pt` model weights installed.
- **Android Phone**: `Sts2MobileLauncher` and `SpireAdvisorMobileLink` installed.
- **Account**: One account to sign in to Tailscale on both devices (GitHub, Google, or Microsoft — must be the **same account** on both).

---

## Setup Steps

### Step 1: Install Tailscale on Both Devices
- **Windows PC**: Download from https://tailscale.com/download/windows
- **Android Phone**: Download from Google Play or https://tailscale.com/download/android

### Step 2: Sign In with the Same Account
1. Open Tailscale on both your PC and phone, and sign in using the **same account**.
2. Both devices automatically join your private, end-to-end encrypted Tailnet.
3. In the Tailscale device list, note your PC's assigned **virtual IPv4 address** (looks like `100.x.y.z` — this IP stays fixed).

### Step 3: Start the Inference Server on Your PC
1. Keep your PC powered on and **prevent it from sleeping** (adjust Windows Power & Sleep settings if needed).
2. Double-click **`start_pc_lan_server.bat`** (from `SpireAdvisor-Mobile-Link-PC-Host.zip`).
3. Wait for the green ready message indicating the server is listening on **`0.0.0.0:47811`**.
   - Port **`47811`** is dedicated to Mobile Link and completely isolated from PC `SpireAdvisor`'s default port `47800`.

### Step 4: Connect from Your Phone
1. Confirm **Tailscale is Connected** on your phone.
2. Launch *Slay the Spire 2* and tap **`LAN ○`** on Row 2 of the HUD.
3. Enter your PC's **Tailscale IP (`100.x.y.z`)** and port **`47811`** (or paste `100.x.y.z:47811` directly into the IP box).
4. Tap **Save & Connect** — once **`LAN ●`** turns green, you are ready to play!

---

## FAQ & Tips

1. **Why doesn't "Auto-Find PC" work over Tailscale?**
   - Auto-discovery only scans your phone's local Wi-Fi `/24` subnet, not the Tailscale virtual network.
   - You only need to type your PC's `100.x.y.z` address **once**; it is saved automatically and remains fixed.

2. **Can't connect? Check these 3 things:**
   - **PC sleep mode**: Ensure your PC has not gone to sleep.
   - **Windows Firewall**: Allow inbound TCP port `47811` by running this once in an elevated (Admin) PowerShell:
     ```powershell
     netsh advfirewall firewall add rule name="SpireAdvisor LAN 47811" dir=in action=allow protocol=TCP localport=47811
     ```
   - **Tailscale status**: Verify both your PC and phone show as online in the Tailscale app.

3. **How is the latency?**
   - Tailscale usually establishes a direct encrypted P2P tunnel; even when falling back to Tailscale's free DERP relay (~50–150 ms), a turn-based card game like *Slay the Spire 2* feels completely smooth.

4. **Is it free? Are there alternatives?**
   - Tailscale's **Personal Free** plan covers personal use (up to 3 users and 100 devices, no extra bandwidth fee for normal usage).
   - **ZeroTier** (https://www.zerotier.com/) is a similar free-tier alternative using the same setup concept.
