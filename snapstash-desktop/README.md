# SnapStash v2 — Ephemeral Desktop Snapshot Toolkit (Windows)

A lightweight, native Windows desktop toolkit built for developers, students, and daily LLM/agent users who take temporary screenshots across **VS Code, Windows Terminal, CMD, Antigravity, Claude, ChatGPT, Gemini, PDFs, and local files** without permanently cluttering `Pictures\Screenshots`.

## Features
- **Works across every desktop app & monitor** (not limited to browser tabs).
- **Separate shortcut from Windows Snipping Tool (`Win + Shift + S`):**
  - `Win + Shift + S` → Permanent screenshots (Windows Snipping Tool)
  - `Ctrl + Alt + S` → Temporary auto-expiring snapshots (**SnapStash v2**)
- **Name & quick markup right on capture:** After dragging a region, immediately name it (e.g., `agy-1`, `c-1`, `err-api`) with smart auto-increment quick tags (`agy-2`, `c-2`), plus optional **Blur** (irreversible pixelation for API keys/secrets), **Highlight**, **Box**, **Pen**, and **Undo** (`Ctrl + Z`) before pressing `Enter` to save & copy.
- **Instant search & paste:** Press `Ctrl + Alt + X`, type `c-1` or `agy`, hit `Enter` to copy the top match and return straight to your active app for `Ctrl + V` (or drag-and-drop the thumbnail directly into any app/browser).
- **Start with Windows:** Optional quiet background startup into the System Tray (`--tray` flag) via Settings.
- **Bounded ephemeral storage:** Configurable retention timer from **5 min to 24 hrs** and snippet limit from **15 to 50**. Expired and evicted files are deleted automatically from `%LocalAppData%\SnapStash\cache\`.
- **100% local & zero dependencies:** Built natively on Windows `.NET Framework` WPF/WinForms standalone `.exe`, zero background telemetry or network access.

## Build & Run
Run `build.bat` (or `powershell -ExecutionPolicy Bypass -File build.ps1`), then launch:
```text
dist\SnapStash.exe
```
`build.ps1` also outputs a portable GitHub Release archive at `dist\SnapStash-v2.0.0-win-x64.zip`.

## Default Shortcuts
- `Ctrl + Alt + S` — Snip any screen region across any desktop app (customizable in Settings)
- `Ctrl + Alt + X` — Open / focus SnapStash search bar (customizable in Settings)
- `Ctrl + V` (inside SnapStash) — Import image from Windows clipboard
- `Enter` (in search bar) — Copy top matching snip & return to previous app
