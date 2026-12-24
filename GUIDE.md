# OphiStreamer Product Guide

OphiStreamer turns your Windows PC and Android phone into a low-latency handheld setup using **Apollo** (PC streaming host) and **OphiStreamer for Android** (phone client) over a **5 GHz phone hotspot** or **home 5 GHz Wi-Fi**.

This guide covers installation, first-time setup, daily play, optional features, and troubleshooting.

---

## 1. What you need

- **PC:** Windows 10 (2004+) or Windows 11 (64-bit) with a 5 GHz Wi-Fi card (802.11ac or 802.11ax recommended).
- **Phone:** Android 7+ phone with 5 GHz Wi-Fi (USB-C controller like GameSir, Bluetooth controller, or touch controls).
- **Downloads:**
  - **Windows installer:** [OphiStreamerSetup.exe](https://github.com/Ophimacus/OphiStreamer/releases/download/windows-latest/OphiStreamerSetup.exe)
  - **Android app:** [OphiStreamer-arm64.apk](https://github.com/Ophimacus/OphiStreamer-Android/releases/latest)

---

## 2. First-time setup (about 5 minutes)

### Step 1 — Install OphiStreamer on Windows
1. Download and run **`OphiStreamerSetup.exe`**.
2. Leave all three checkboxes ticked:
   - **Apollo** — the streaming host (creates a virtual display sized to your phone). If Sunshine was previously installed, the installer disables `SunshineService` automatically so the two hosts never clash.
   - **ViGEmBus** — virtual Xbox controller driver so PC games see your phone/USB-C controller.
   - **Wi-Fi tuning** — enables 802.11ax/ac (never downgrades Wi-Fi 6), sets lowest roaming aggressiveness, turns off adapter power saving, prefers 5 GHz, and sets AC Wi-Fi power policy to **Maximum Performance**.
3. Approve the **one** Windows administrator prompt. After install, OphiStreamer runs as a normal user in the system tray.

> **Note:** If Windows Defender SmartScreen warns on a fresh release, click **More info → Run anyway**. If `winget` is unavailable on your PC, the installer automatically falls back to downloading official Apollo and ViGEmBus releases from GitHub and reports any issues on the finish screen.

### Step 2 — Create and save your Apollo login
1. In OphiStreamer's **Get started** card, click **Open Apollo** (or go to `https://localhost:47990` in your browser and accept the local self-signed certificate).
2. Create a username and password in Apollo's web panel.
3. In OphiStreamer, click **Settings**, enter that same Apollo username and password, and click **Save and test login**.
   - Your password is stored encrypted for your Windows account (DPAPI).
   - This enables **PIN-free pairing**, **one-tap Repair**, **active-client detection**, and **two-phone co-op**.

### Step 3 — Choose your network (Phone Hotspot or Home Wi-Fi)

#### Option A — Phone 5 GHz Hotspot (recommended for direct / anywhere play)
1. On your Android phone: open **Settings → Mobile network / Hotspot → Personal hotspot**.
2. Set **AP band** to **5 GHz** (turn the hotspot off first if the band option is greyed out).
3. Turn off any **"Turn off hotspot automatically when idle"** option.
4. *(Tip)* You can leave mobile data off — OphiStreamer streams completely locally with zero internet needed.
5. Connect your Windows laptop to the phone's hotspot.
6. In OphiStreamer, click **Use current network** (and approve the one-time admin prompt). This pins the network so Windows auto-joins it, never hops back to home Wi-Fi mid-game, and marks it metered so Windows Update stays off it.

#### Option B — Home 5 GHz Wi-Fi (or PC on Ethernet + Phone on 5 GHz Wi-Fi)
1. Connect your PC and phone to the same home router (make sure the phone is on the **5 GHz** SSID, not 2.4 GHz).
2. You can either click **Use current network** if you want Gaming Mode to activate automatically on that Wi-Fi, or toggle **Start Gaming Mode** manually whenever you play.

### Step 4 — Install OphiStreamer on Android and pair
1. On your phone, download **`OphiStreamer-arm64.apk`** from [OphiStreamer-Android Releases](https://github.com/Ophimacus/OphiStreamer-Android/releases/latest) (or click **Get phone app** in the Windows app).
2. Allow **Install unknown apps** for your browser and install the APK.
3. Open **OphiStreamer** on your phone while connected to the same hotspot/Wi-Fi.
4. Tap your PC to pair. Because you saved your Apollo login in Step 2, OphiStreamer submits the pairing PIN automatically — no typing into the web panel.
   - If the PC isn't auto-discovered, copy the IP shown under **Add this PC in OphiStreamer / Artemis** on Windows and add it manually in the phone app.

Once Steps 1–3 are green on Windows, the **Get started** card hides itself automatically so your Stream screen stays clean.

---

## 3. Daily use

- **Automatic mode (default):** Turn on your phone's 5 GHz hotspot → your laptop auto-joins → OphiStreamer turns **Gaming mode** on automatically (tray icon turns **green**) → open OphiStreamer on your phone and tap **Play**.
- **Manual toggle:** Click **Start / Stop Gaming Mode** in the window or right-click the tray icon.
- **Automatic cleanup:** Normal Windows Wi-Fi scanning, sleep settings, and your laptop display are restored automatically when you stop Gaming Mode, leave the hotspot for 2 minutes, put the laptop to sleep, or exit OphiStreamer.

### What Gaming Mode actually optimizes
- **Freezes Windows background Wi-Fi scans & enables media streaming mode** (`wlanapi.dll`, zero admin needed, automatically undone by Windows even if the app crashes).
- **Keeps the phone hotspot radio awake** with a lightweight keep-alive and live latency/spike monitor.
- **Fast reconnect watchdog** (`WlanConnect`) if the link blips.
- **Keeps the laptop awake** while Gaming Mode is on (screen can still turn off).
- **Low-overhead tray mode:** Uses native Windows Wi-Fi APIs (no periodic `netsh.exe` process spawns) and pauses UI redraws while hidden in the tray.

---

## 4. Built-in features

### Show the game only on your phone (laptop screen off)
- Enable in **Windows → Settings → Show the game only on my phone**, then click **Save**.
- When Apollo's virtual display starts streaming, Windows switches to the virtual display only (like `Win+P → Second screen only`), reducing laptop heat and glare.
- Your laptop screen automatically returns when the last phone disconnects, when you turn the setting off, or when OphiStreamer exits.
- *Tip:* If you want to close the laptop lid while playing, set **"When I close the lid"** to **Do nothing** (on plugged in) in Windows Power Options.

### Two-phone couch co-op (and individual player views)
1. Keep the laptop and both phones on the first phone's 5 GHz hotspot (or same 5 GHz router).
2. Pair the second phone manually in Apollo, then disconnect both streams.
3. In **Windows → Settings**, click **Refresh paired phones**, select phone 2 as the guest, check **Allow two phones (co-op)**, and click **Apply co-op**.
   - The guest gets view + controller permissions only (cannot launch or close games) and shares the host's capture.
   - Uncheck and click **Apply co-op** anytime (while guest is disconnected) to restore its exact original Apollo record.
4. On phone 2's Android app, open **Quick menu → App** and enable **This phone joins another player**.
5. Start the game on phone 1 first; once video appears, tap **Join game** on phone 2.
6. For split-screen games, open **Quick menu → Display → Player view** on each phone to crop to **Player 1** / **Player 2** (Left/Right or Top/Bottom), with one-tap **Show full picture for menus**.

### Bed mode & Session learning (Android)
- **Bed mode** (Android Quick menu): dims screen below normal minimum, locks landscape orientation so rolling over doesn't flip the image, mutes rumble/vibration, and offers a sleep timer.
- **Session learning** (Android **Quick menu → App → Session learning**, opt-in): watches frame loss and decode delay across sessions and suggests safer bitrate/FPS steps without overwriting your manual preferences.

---

## 5. Troubleshooting

| Problem | Quick fix |
|---|---|
| **Any red/yellow PC check (Apollo, ViGEmBus, Firewall, Wi-Fi)** | Click **Repair setup** at the bottom of the Stream page (one admin prompt re-runs `setup.ps1`). If using portable `OphiStreamer.exe`, install with `OphiStreamerSetup.exe` first. |
| **Window says "Allow location access to see the Wi-Fi name"** | Windows 11 24H2+ requires Location permission for apps to read Wi-Fi SSIDs. Go to **Windows Settings → Privacy & security → Location** and enable **Location services** + **Let desktop apps access your location**. |
| **Phone can't find PC or connection times out** | 1) Confirm both devices are on the same network. 2) Click **Repair setup** to refresh local firewall rules (ports `47900` and `47984–48010`). 3) Type the PC IP shown in OphiStreamer directly in the Android app. |
| **"Conflict: Apollo and Sunshine both running"** | Click **Repair setup** — it disables `SunshineService` and restarts `ApolloService`. Never run both at once. |
| **Stutters or high latency on 2.4 GHz or DFS channel** | Switch your phone hotspot / router to **5 GHz** (non-DFS channels `36–48` or `149–165` are most stable). Plug the laptop into its charger so Windows doesn't throttle Wi-Fi/GPU. |
| **Wi-Fi stuck at 54 Mbps (`802.11a/g only`)** | Click **Repair setup** to re-enable 802.11ax/ac in the Wi-Fi adapter properties (or check **Device Manager → Network adapters → Wi-Fi → Advanced**). |
| **Controller buttons don't work in games** | Verify **Controller driver (ViGEmBus)** is green on Windows (click **Repair setup** if missing). On Android (especially Honor/MagicOS), ensure **OTG** is enabled for USB-C controllers. |
| **Phone drops Wi-Fi or lags after a few minutes** | On Android, set OphiStreamer battery usage to **Unrestricted / No restrictions**, allow background running, and turn off smart Wi-Fi switching (**Wi-Fi+** on Honor/Huawei). |
| **Laptop screen stayed off after closing Apollo** | Press **`Win + P`** → **PC screen only** (or restart OphiStreamer, which automatically detects and restores a leftover switched screen). |
| **Persistent micro-stutter on a specific GPU driver** | Keep your game FPS capped to match the stream (60 or 120 FPS). If driver-level capture stutter still occurs, try toggling **Hardware-Accelerated GPU Scheduling (HAGS)** in Windows Graphics Settings (reboot required). OphiStreamer never changes global GPU/DWM registry settings automatically. |
| **Installer had warnings** | Inspect `%ProgramData%\OphiStreamer\setup.log` or click **Repair setup** inside OphiStreamer. |
