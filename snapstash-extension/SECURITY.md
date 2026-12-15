# Security Policy

## Supported Versions

Only the latest release of **SnapStash** on the `main` branch is actively supported with security updates.

| Version | Supported |
| ------- | --------- |
| 1.x     | Yes       |

## Data Handling & Privacy Scope
- All screenshots and settings are stored strictly **locally** in the user's browser (`IndexedDB` and `chrome.storage.local`).
- SnapStash makes **zero** network requests and never uploads screenshots to external servers.
- Unpinned screenshots are automatically deleted when their expiration timer runs out.

## Reporting a Vulnerability

If you discover a security issue (for example, cross-origin leakage, unsafe DOM injection, or permission misuse):

1. **Do not** open a public GitHub issue with exploit details.
2. Instead, report it privately via **GitHub Security Advisories** (**Security** tab → **Report a vulnerability**), or contact the repository maintainer directly.
3. Please include:
   - A clear description of the vulnerability and potential impact
   - Steps or a minimal proof-of-concept to reproduce it
   - Your browser version and extension version

We aim to acknowledge reports within 72 hours and ship a fix as quickly as possible.
