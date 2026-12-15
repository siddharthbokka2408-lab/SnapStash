# Contributing to SnapStash

Thank you for your interest in improving **SnapStash**! Contributions—from bug reports and website paste-compatibility fixes to new capture or timer features—are always welcome.

## Ways to Contribute
- **Report bugs** (especially websites where `Paste to Page` or `Snip Area` behaves unexpectedly) using the Bug Report issue template.
- **Suggest improvements** using the Feature Request issue template.
- **Submit Pull Requests** with clean, focused changes.

## Local Development Setup
1. Fork and clone the repository.
2. Open `chrome://extensions` in Chrome (or Edge/Brave).
3. Enable **Developer mode** (top right).
4. Click **Load unpacked** and select the root extension folder (the folder containing `manifest.json`).
5. After making code edits, click the **Reload** icon on the extension card in `chrome://extensions` to test your changes.

## Running Checks
Before opening a pull request, verify syntax and unit tests with Node.js:
```bash
node --test tests/utils.test.mjs
```

## Guidelines
- Keep **SnapStash** 100% local and zero-build (vanilla HTML/CSS/ES modules, no external CDN scripts or telemetry).
- Respect Manifest V3 restrictions (no remote code execution, minimal permissions).
- Document any new shortcuts or settings in `README.md`.
- Keep pull requests small and focused on one fix or feature.
