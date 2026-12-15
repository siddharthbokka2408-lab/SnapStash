# SnapStash — Temporary Screenshot Tray (Chrome Extension)

Take temporary, auto-expiring screenshots across any website and paste them straight into **Gemini**, **ChatGPT**, **Claude**, or any web app — without cluttering your Windows `Pictures/Screenshots` or `Downloads` folder.

## Features

- **Area Snip (`Alt+Shift+S`)**: Drag a selection rectangle on any webpage (like Windows Snipping Tool) with live `W × H` dimensions.
- **Visible Tab Capture (`Alt+Shift+V`)**: Snapshot the current viewport in one click or shortcut.
- **Zero PC Disk Clutter**: Screenshots are stored temporarily inside the browser's private IndexedDB storage (compact WebP by default, ~75% smaller) and never written to your PC folders.
- **Auto-Expire Timers**: Choose `5m`, `15m`, `30m`, `1h` (default), `4h`, `24h`, or `Session only`. A background worker automatically purges expired snips every minute.
- **One-Click Paste to Gemini / LLMs**:
  - **Paste to Page**: Injects the PNG directly into the active prompt box (Gemini, ChatGPT, Claude, etc.) or page file uploader.
  - **Copy**: Copies lossless PNG to clipboard so `Ctrl+V` works anywhere.
  - **Dockable Side Panel**: Keep SnapStash open right beside your LLM chat while snipping across other tabs.
- **Pin, Extend (`+15m`), & `Ctrl+V` Import**: Pin active screenshots to pause their expiry timer, or press `Ctrl+V` / drop an image inside the tray to stash it temporarily.

## How to Load in Chrome (30 seconds)

1. Open `chrome://extensions` in Chrome.
2. Enable **Developer mode** (top-right toggle).
3. Click **Load unpacked** and select this `snapstash-extension` folder.
4. Pin **SnapStash** to your Chrome toolbar for quick access.

## Shortcuts

- `Alt+Shift+S` — Snip selected region on the active tab
- `Alt+Shift+V` — Capture visible tab
- `Alt+Shift+X` — Open SnapStash tray

Customize shortcuts anytime at `chrome://extensions/shortcuts`.
