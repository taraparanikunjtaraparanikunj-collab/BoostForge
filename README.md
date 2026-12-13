# BoostForge

A Windows 10/11 desktop app that makes real, reversible changes to raise gaming performance,
measures the network, and restarts a game after a crash.

C# / .NET 8, WPF. Fully offline. No telemetry, no backend, no account.

## Features

**Boost and Restore (one click)**
- Power plan: Ultimate Performance when Windows offers it, otherwise High Performance.
- Game DVR background recording off, Game Bar background capture policy off.
- Windows animations and transparency effects off.
- The chosen game EXE gets a High performance GPU preference (per-executable registry value)
  and High process priority while it runs.
- Stops only the background apps you tick from a list of running user apps.
  Windows services are never stopped, protected system apps are never listed.
- Optional DNS change to Cloudflare, Google or Quad9 (IPv4).

**Every change is saved before it is made**
- Old value, new value and time go to `%ProgramData%\BoostForge\state.json`.
- A System Restore point is requested first when Windows allows it.
- Restore writes every old value back exactly, or deletes the value again if it did not exist.
  Restore reads state.json from disk, so it works after a reboot.
- A step that needs administrator rights and does not have them is shown as **skipped**, not failed.

**Network monitor**
- Ping, jitter and packet loss to hosts you choose (default 1.1.1.1 and 8.8.8.8, plus your own).
- Live chart of the last 10 minutes.
- Warning when jitter stays above your limit (default 30 ms) for 3 samples.
- Shows the current DNS and can change it with a one-click revert.

**Crash guard**
- Pick a game EXE; BoostForge starts it and watches it.
- A crash exit (non-zero code) saves the exit code and the related Windows Application event log
  lines to `%ProgramData%\BoostForge\crashes\`.
- Optional auto-restart: stops after 3 restarts in 10 minutes. A normal exit (0) is not restarted.

**System panel**
- Live CPU, RAM (free and total), GPU load from Windows GPU Engine counters.
- Top 5 processes by CPU and by RAM.
- Temperatures are **not** shown: reading them needs a kernel driver, and BoostForge installs no drivers.

**Game profiles**
- Scans Steam libraries (`libraryfolders.vdf`, `appmanifest_*.acf`) and the Epic launcher list.
- Manual add by EXE path.
- Per game: boost on launch, background app list, priority, auto-restart after crash.

## What is measured, and what is not

Shown only when measured: RAM free, process count, power plan, CPU/GPU load, ping, jitter,
packet loss, DNS. There is no FPS counter and no FPS number anywhere. BoostForge cannot
promise an FPS gain; it removes known background work.

## Limits (read this)

- BoostForge does not install drivers, does not touch Windows Defender, does not stop Windows
  services, and does not change GPU clocks.
- Process priority ends when the game closes. It is not a saved registry value.
- System Restore points are limited by Windows to about one per 24 hours. If Windows refuses,
  the boost continues and every old value is still in state.json.
- DNS changes are IPv4 only and use `netsh`.
- Game detection only reads files already on the PC. Launchers must be installed normally.
- GPU load depends on Windows GPU Engine performance counters. On some PCs these are missing,
  and the app says so instead of guessing.
- One game is watched at a time.
- The app requires administrator rights (manifest `requireAdministrator`), because the power plan,
  HKLM policy value and DNS need it.

## Install (from the GitHub release)

1. Open the latest release on GitHub.
2. Download `BoostForge-Setup-0.1.0.exe`.
3. Run it. Windows asks for administrator rights.
4. Start BoostForge from the Start menu.

The installer is self-contained: no .NET runtime install is needed.

## Build and test

```powershell
dotnet test tests/BoostForge.Core.Tests/BoostForge.Core.Tests.csproj -c Release
dotnet publish src/BoostForge.App/BoostForge.App.csproj -c Release -r win-x64 --self-contained true -o publish
```

Unit tests run on any OS: they cover the registry save/restore model, boost and restore
orchestration, jitter and packet-loss math, crash report format, profile JSON round-trip and
state.json persistence.

The GitHub Actions workflow on `windows-latest` runs the tests, publishes the app, builds the
Inno Setup installer and attaches it to a release.

## Manual restore

Use the **Restore** button first. If the app is gone, you can undo the changes by hand:

- **Power plan**: Settings → System → Power → choose Balanced. Or run
  `powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e`.
- **Registry values**: open `%ProgramData%\BoostForge\state.json`. Each record has `Target`
  (`reg:HKCU\Key|ValueName`), `OldExisted`, `OldValue` and `OldKind`. Set the value back, or delete
  it when `OldExisted` is false. The targets are the standard Windows ones:
  - `HKCU\System\GameConfigStore` → `GameDVR_Enabled`, `GameDVR_FSEBehaviorMode`
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR` → `AppCaptureEnabled`
  - `HKLM\SOFTWARE\Microsoft\PolicyManager\default\ApplicationManagement\AllowGameDVR` → `value`
  - `HKCU\Control Panel\Desktop\WindowMetrics` → `MinAnimate`
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects` → `VisualFXSetting`
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` → `EnableTransparency`
  - `HKCU\Software\Microsoft\DirectX\UserGpuPreferences` → value name is the game EXE path
- **DNS**: `netsh interface ipv4 set dnsservers name="<adapter>" source=dhcp`, or set the servers
  saved in `OldValue`.
- **System Restore**: search for "System Restore" in Windows and pick the point named
  "BoostForge: before boost".
- **Stopped apps**: start them again yourself; `state.json` lists them under `PausedApps`.

## Safety rules in the code

- No registry, plan or DNS change without a saved old value and a visible Restore path.
- Windows Defender is never touched; its processes are in the protected list.
- Windows services are never stopped.
- No driver installs.
- No invented numbers. The UI shows measured values only.
- Works offline: the only network traffic is the ping you asked for.
