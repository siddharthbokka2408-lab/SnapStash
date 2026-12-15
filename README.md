# SnapStash

Temporary, auto-expiring screenshots without cluttering your Windows `Pictures\Screenshots` or `Downloads` folders.

---

## 1. SnapStash v2 — Windows Desktop Toolkit (Recommended)

Works system-wide across **VS Code, Windows Terminal, CMD, Antigravity, Claude, ChatGPT, Gemini, PDFs, and any desktop app**.

- **Separate shortcut:** Keep `Win + Shift + S` for permanent Windows screenshots and use **`Ctrl + Alt + S`** for temporary SnapStash captures.
- **Name immediately on capture:** Name snips right after cropping (e.g., `agy-1`, `c-1`) with smart auto-increment tags (`agy-2`, `c-2`).
- **Quick markup & secret blur:** Pixelate/blur API keys or tokens, highlight, draw red callout boxes, or sketch with the pen before saving.
- **Instant search & paste (`Ctrl + Alt + X`):** Type a snip name, press `Enter` to copy & jump straight back to your app for `Ctrl + V`—or drag thumbnails directly into any app.
- **Bounded ephemeral storage:** Configurable auto-delete timer (**5 min – 24 hrs**) and snippet cap (**15 – 50**).
- **Start with Windows:** Optional silent launch into the System Tray (`--tray`).

### Install v2 (Windows)
1. Download **`SnapStash-v2.0.0-win-x64.zip`** from [**Releases**](https://github.com/siddharthbokka2408-lab/SnapStash/releases/latest).
2. Extract the zip and double-click **`SnapStash.exe`**.

*(Build from source: run `snapstash-desktop\build.bat` on Windows — requires no extra SDKs.)*

---

## 2. SnapStash v1 — Chrome Extension

Browser-only Manifest V3 extension with region snipping (`Alt + Shift + S`), a dockable **Side Panel** for Gemini/ChatGPT/Claude, and **1-click Paste to Page**.

### Install v1 (Chrome / Edge / Brave)
1. Download **`snapstash-extension.zip`** from the [`v1.0.0` release](https://github.com/siddharthbokka2408-lab/SnapStash/releases/tag/v1.0.0) (or use the `snapstash-extension/` folder).
2. Open `chrome://extensions` and turn on **Developer mode**.
3. Click **Load unpacked** and select the extracted folder.
