# Accessibility.

**SnapStash** aims to make temporary screenshot capture, quick naming/markup, and pasting into AI tools and desktop apps usable for as many people as possible across both **SnapStash v2 (Windows Desktop)** and **SnapStash v1 (Chrome Extension)**.

---

## Priorities.

- **Keyboard-first workflows:**
  - **v2 Desktop:** Global hotkeys (`Ctrl+Alt+S` to snip, `Ctrl+Alt+X` to open search), auto-focused search and naming inputs, `Enter` to save/copy or copy the top search match and restore focus, `Ctrl+V` clipboard import, `Ctrl+Z` markup undo, and `Esc` to cancel, discard, or hide.
  - **v1 Chrome Extension:** Global shortcuts (`Alt+Shift+S` Area Snip, `Alt+Shift+V` Visible Tab, `Alt+Shift+X` Open Tray), `Ctrl+V` image import, and `Esc` to cancel snips or close the preview lightbox.
- **High-contrast visual clarity:** Dark surface themes with clear action labels (`Copy`, `Rename`, `Pin`, `+15m`, `Paste to Page`), dimension readouts, and explicit expiration badges.
- **Native UI controls:** Standard WPF controls (`Button`, `TextBox`, `Slider`, `ComboBox`, `CheckBox`) in v2 and semantic HTML controls (`<button>`, `<label>`, `<select>`, `<input>`) with `aria-label` and `alt` attributes in v1.

---

## Contributor expectations.

Anyone submitting UI changes to SnapStash is expected to:
- Use native semantic controls (avoid clickable `<div>`/`<span>` or unlabeled icons).
- Preserve keyboard focus flow (especially auto-focus on search and naming inputs) and support `Esc` to dismiss dialogs/overlays.
- Provide `ToolTip` / `aria-label` descriptions for icon-only or compact buttons and descriptive `alt` text for previews.
- Maintain clear contrast between text, status badges, and backgrounds.

---

## Reporting accessibility issues

If you encounter an accessibility barrier, please open **Issues → Bug report** and include:
- Which component and view were affected (`v2 Desktop` Main Window / Name & Markup Prompt / Settings / Capture Overlay, or `v1 Extension` Popup / Side Panel)
- Your OS, browser (if v1), and any assistive technology used (keyboard-only navigation, Windows Narrator, NVDA, JAWS, screen magnification)
- Steps to reproduce and expected behavior

---

## Severity

- **Critical / Blocker:** Prevents core tasks (capturing, naming, searching, copying, or dismissing overlays via keyboard).
- **High:** Core controls are unlabeled, unreachable via `Tab`, or unreadable due to low contrast.
- **Medium:** Inconsistent focus order, missing status announcements, or awkward layout under display scaling.
- **Low:** Minor spacing, tooltip, or wording improvements.

---

## How we respond

- Accessibility reports are prioritized alongside functional bugs rather than deferred as minor enhancements.
- **Critical** and **High** issues are targeted for the next patch release, with keyboard workarounds documented in the issue thread whenever needed.

---

## Ownership and maintenance

SnapStash is a community-maintained open-source project overseen by the repository maintainers. Automated accessibility linters are not yet configured in CI, so contributor reviews and user reports directly guide improvements.

---

## Supported environments

- **SnapStash v2 (Desktop):** Windows 10 and Windows 11 desktop (`PerMonitorV2` DPI-aware WPF + WinForms)
- **SnapStash v1 (Chrome Extension):** Desktop Chromium browsers supporting Manifest V3 (Google Chrome, Microsoft Edge, Brave, Vivaldi, Arc) across Windows, macOS, and Linux

---

## Known limitations

- **Region snipping and markup require pointer dragging:** Both v2's fullscreen capture overlay and v1's area-snip overlay—as well as v2's `Blur`, `Highlight`, `Box`, and `Pen` markup tools—currently rely on mouse/pointer dragging. As keyboard-only alternatives, v2 supports `Ctrl+V` clipboard import (and `Enter` to save without markup), and v1 supports `Alt+Shift+V` (`Visible Tab`) and `Ctrl+V` import.
- **Screen reader live announcements:** Status bar updates (v2) and floating toast notifications (v1) do not yet emit dedicated `LiveSetting` / `aria-live` announcements automatically.
- **Formal assistive-tech & high-contrast audit:** Neither v2 nor v1 has yet been formally audited with NVDA, JAWS, Windows Narrator, or Windows High Contrast themes.
- **OS & browser restrictions:** Windows UIPI prevents non-elevated v2 from capturing elevated Administrator windows or DRM-protected video; Chrome blocks v1 from capturing `chrome://`, `edge://`, `about:`, or Chrome Web Store pages.

---

## Feedback and improvements

Suggestions—such as keyboard-resizable snip boxes, Windows High Contrast theme support, or screen-reader live status announcements—are always welcome via **Issues → Feature request** or pull requests.
