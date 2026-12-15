# Security Policy

## Supported Versions

Only the latest releases on the `main` branch are actively supported with security updates.

| Version | Component | Supported |
| ------- | --------- | --------- |
| 2.x     | Windows Desktop Toolkit (`snapstash-desktop`) | Yes |
| 1.x     | Chrome Extension (`snapstash-extension`) | Yes |

## Data Handling & Privacy Scope

- **Zero Network Calls:** Neither SnapStash v2 (Desktop) nor SnapStash v1 (Chrome Extension) makes external network requests, collects telemetry, or uploads screenshots to remote servers.
- **SnapStash v2 (Windows Desktop):**
  - Temporary PNG captures, `index.json`, and `settings.json` are stored strictly locally under `%LocalAppData%\SnapStash\`.
  - Unpinned snapshots are automatically deleted from disk when their retention timer expires (`5 min` – `24 hrs`) or when evicted beyond the snippet cap (`15` – `50`).
  - Optional **Start with Windows** uses the current-user Registry key (`HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run\SnapStashV2`) and never requests administrator privileges.
  - The built-in **Blur** tool performs irreversible pixelation on the underlying bitmap before saving or copying to the clipboard.
- **SnapStash v1 (Chrome Extension):**
  - All screenshots and settings are stored strictly locally in browser storage (`IndexedDB` and `chrome.storage.local`) and purged automatically on expiration.

## Threat Model & Local Security Notes

- **Unencrypted local temp cache (v2):** Cached PNGs in `%LocalAppData%\SnapStash\cache\` and images copied to the Windows Clipboard rely on your Windows user-account permissions. Use the **Blur** tool for sensitive tokens/credentials, or delete sensitive snips immediately after pasting.
- **UIPI & Restricted Contexts:** SnapStash v2 runs without administrator elevation and follows standard Windows UIPI boundaries (it cannot capture elevated admin windows or DRM-protected video). SnapStash v1 follows Chrome extension sandboxing and cannot capture `chrome://` or Web Store pages.
- **Binary Integrity & SmartScreen:** Because `SnapStash.exe` is an unsigned open-source build, Windows SmartScreen may warn on first run. Verify downloads against the SHA-256 hash on the GitHub **Releases** page, or compile directly from source using `snapstash-desktop\build.bat`.

## Reporting a Vulnerability

If you discover a security issue (for example, arbitrary code execution, unsafe file/path handling, clipboard/cache leakage, cross-origin leakage, or permission misuse):

1. **Do not** open a public GitHub issue with exploit details.
2. Report it privately via **GitHub Security Advisories** (**Security** tab → **Report a vulnerability**), or contact the repository maintainer directly.
3. Please include:
   - Affected component and version (v2 Desktop or v1 Chrome Extension)
   - A clear description of the vulnerability and potential impact
   - Steps or a minimal proof-of-concept to reproduce it
   - Your OS / browser version

We aim to acknowledge reports within 72 hours and ship a fix as quickly as possible.
