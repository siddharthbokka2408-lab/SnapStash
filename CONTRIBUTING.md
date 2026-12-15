# Contributing to SnapStash

Thank you for choosing **SnapStash**! This repository contains both:
- **`snapstash-desktop/` (v2)** — Native Windows Desktop Toolkit (C# / WPF / WinForms)
- **`snapstash-extension/` (v1)** — Manifest V3 Chrome Extension (Vanilla HTML / CSS / ES Modules)

## Ways to Contribute
- **Report bugs** (screen capture scaling issues, shortcut conflicts, markup bugs, or website paste compatibility) using **Issues → Bug report**.
- **Suggest features** using **Issues → Feature request**.
- **Submit Pull Requests** with clean, focused changes.

## Local Development Setup

### SnapStash v2 (Windows Desktop)
1. Fork and clone the repository (`git clone https://github.com/siddharthbokka2408-lab/SnapStash.git`).
2. Make your edits inside `snapstash-desktop/src/`.
3. Build and run all unit tests using Windows' built-in C# compiler (no Visual Studio or extra SDK needed):
   ```bat
   snapstash-desktop\build.bat
   ```
   *(If `SnapStash.exe` is currently running in the System Tray, exit it first so the build can overwrite `dist\SnapStash.exe`.)*
4. Launch `snapstash-desktop\dist\SnapStash.exe` to test interactively.

### SnapStash v1 (Chrome Extension)
1. Open `chrome://extensions` in Chrome, Edge, or Brave.
2. Enable **Developer mode** and click **Load unpacked** → select `snapstash-extension/`.
3. Click the **Reload** icon on the extension card after edits, and run the unit tests:
   ```bash
   node --test snapstash-extension/tests/utils.test.mjs
   ```

## Engineering Guidelines
- **Keep C# 5 compatibility (`snapstash-desktop`):** Because `build.ps1` compiles with the built-in .NET Framework 4.x `csc.exe`, avoid C# 6+ syntax (such as `$""` interpolation, `?.`, or `nameof`) so contributors can build on any Windows 10/11 PC with zero downloads.
- **Keep `snapstash-extension` zero-build:** Vanilla HTML, CSS, and ES modules with minimal Manifest V3 permissions.
- **100% local & privacy-first:** Never add external network calls, analytics, telemetry, or remote code loading.
- **Keep Pull Requests focused:** Update `README.md` or Wiki notes when adding shortcuts or settings.
