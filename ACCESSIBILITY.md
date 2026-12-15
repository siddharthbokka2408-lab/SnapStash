# Accessibility

SnapStash is committed to making temporary screenshot capture and pasting into AI tools and web apps usable for as many people as possible. We aim to keep the popup, Side Panel, and keyboard workflows clear, predictable, and keyboard-accessible without unnecessary visual clutter.

## Priorities

Our accessibility priorities for SnapStash focus on:

Keyboard-first workflows: Supporting global browser shortcuts (Alt+Shift+S for Area Snip, Alt+Shift+V for Visible Tab, Alt+Shift+X to open the tray), Ctrl+V image import inside the tray, and Esc to cancel snips or close previews.
Readable contrast and clear status: High-contrast dark surface styling, explicit text labels on primary actions (Paste to Page, Copy, Pin, +15m), and clear remaining-time badges.
Semantic native controls: Using standard HTML <button>, <select>, <label>, and <input -type=checkbox> controls in the popup, Side Panel, and Settings views, with aria-label attributes on icon-only buttons and alt text on screenshot previews.

## Contributor expectations

Anyone submitting pull requests or UI updates to SnapStash is expected to:

Use native semantic HTML elements (<button>, <label>, <select>, <input>) instead of clickable <div> or <span> elements.
Provide aria-label and title attributes for any icon-only buttons, and descriptive alt text for images.
Ensure new modals, drawers, or overlays support Esc to close and can be reached via Tab navigation.
Maintain clear visual contrast between text, badges, and backgrounds.

## Reporting accessibility issues

If you run into an accessibility barrier while using SnapStash, please open a Bug report in the repository's Issues tab and include:

Which view or feature was affected (Popup, Side Panel, Settings, Lightbox preview, or Area Snip overlay)
Your browser, OS, and any assistive technology used (keyboard-only navigation, screen reader, zoom/magnification)
Steps to reproduce the issue and what behavior you expected

### Severity

We categorize reported accessibility issues by impact:

Critical / Blocker: Prevents core tasks completely (e.g., unable to trigger capture, paste, or dismiss an overlay via keyboard).
High: Core controls are unlabeled, unreachable by Tab, or unreadable due to poor contrast.
Medium: Inconsistent focus order, missing aria-live status feedback on toasts, or awkward zoom scaling.
Low: Minor layout wrapping or non-blocking tooltip improvements.

### How we respond

Accessibility reports are treated as functional bugs, not low-priority enhancements.
Confirmed Critical and High issues are prioritized for the next patch release.
When a fix cannot be shipped immediately, we document a keyboard or workflow workaround in the issue thread and Wiki.

## Ownership and maintenance

SnapStash is a community-maintained open-source extension. Accessibility maintenance is overseen by the repository maintainers alongside contributor pull requests. No automated accessibility CI checks are currently configured, so community reports and manual testing directly guide improvements.

## Supported environments

SnapStash is built for Chromium-based desktop browsers (Manifest V3):

Browsers: Google Chrome, Microsoft Edge, Brave, Vivaldi, and Arc (desktop)
Operating Systems: Windows, macOS, and Linux desktop environments
Views: Extension toolbar Popup (420×560) and resizable Chrome Side Panel

## Known limitations

We want to be transparent about current gaps in SnapStash:

Area Snip selection requires pointer dragging: Drawing a custom region with capture-overlay.js currently relies on mouse/pointer drag (pointerdown/pointermove/pointerup). As an alternative, keyboard-only users can capture the full viewport with Alt+Shift+V (Visible Tab) or paste images directly into the tray with Ctrl+V.
Screen reader live announcements: Floating toast notifications (#toast and #snapstash-page-toast) do not yet use aria-live regions to announce capture, copy, or paste confirmations automatically.
Formal assistive-tech audit: SnapStash has not yet been formally audited with screen readers such as NVDA, JAWS, or VoiceOver, nor tested with OS high-contrast mode overrides.
Restricted browser pages: Chrome blocks all extensions from injecting overlays or pasting onto internal pages (chrome://, edge://, chrome-extension://, about:, and the Chrome Web Store).

## Feedback and improvements

Accessibility is an ongoing effort. If you have suggestions—such as keyboard-resizable snipping regions, a Light/High-Contrast theme toggle, or aria-live status announcements—please share them via Issues → Feature request or open a pull request.
