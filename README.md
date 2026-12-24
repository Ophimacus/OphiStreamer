# OphiStreamer

Low-latency PC-to-Android game streaming with automatic Windows Wi-Fi optimization, one-tap phone pairing, phone-only screen switching, and two-phone co-op — built for **Apollo** on Windows and **[OphiStreamer for Android](https://github.com/Ophimacus/OphiStreamer-Android)**.

> **New here?** Read the step-by-step **[Product Guide (GUIDE.md)](GUIDE.md)** for installation, first-time setup, daily use, co-op, and troubleshooting.

---

## Downloads

| Platform | Download | Notes |
|---|---|---|
| **Windows PC (recommended)** | **[OphiStreamerSetup.exe](https://github.com/Ophimacus/OphiStreamer/releases/download/windows-latest/OphiStreamerSetup.exe)** | One admin prompt installs OphiStreamer, Apollo, ViGEmBus (controller driver), local firewall rules, and Wi-Fi tuning. |
| **Windows PC (portable)** | [OphiStreamer.exe](https://github.com/Ophimacus/OphiStreamer/releases/download/windows-latest/OphiStreamer.exe) | Self-contained `.exe` (no installer / no one-click Repair). |
| **Android Phone** | **[OphiStreamer-arm64.apk](https://github.com/Ophimacus/OphiStreamer-Android/releases/latest)** | Companion Android client (fork of Artemis/Moonlight, GPL-3.0). |

---

## 3-Step Quick Start

1. **Install on Windows:** Run `OphiStreamerSetup.exe` and keep Apollo, ViGEmBus, and Wi-Fi tuning checked.
2. **Save your Apollo login:** Open `https://localhost:47990` once to create an Apollo username/password, then save it in **OphiStreamer → Settings**.
3. **Connect your phone:** Turn on your phone's **5 GHz Personal Hotspot** (or connect both devices to your home **5 GHz Wi-Fi**), connect the PC to it, click **Use current network** in OphiStreamer, then open **OphiStreamer** on Android to pair and play.

Everything else — freezing Windows background Wi-Fi scans, keeping the phone radio awake, reconnecting after drops, and restoring normal Wi-Fi on exit/sleep — happens automatically.

---

## What's in this repository

| Path | Description |
|---|---|
| `GUIDE.md` | Complete user-facing Product Guide (install, setup, daily use, co-op, troubleshooting) |
| `windows/` | **OphiStreamer for Windows** (.NET 10 WPF tray app, Inno Setup installer, policy & optimization checks) |
| `windows/COOP.md` | Technical contract for two-phone co-op permissions and Apollo integration |
| `NEXT-UPDATE.md` | Release notes for two-phone co-op, individual player views, and session learning |
| `PLAN.md` | Original design notes and hardware proof decisions |
| `android/` | Legacy standalone Link Check APK (superseded by [OphiStreamer-Android](https://github.com/Ophimacus/OphiStreamer-Android)) |
| `tests/m0/` | Milestone 0 Windows hardware proof scripts |
