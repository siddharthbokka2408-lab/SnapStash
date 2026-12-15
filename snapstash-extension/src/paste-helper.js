import { isCapturableUrl } from './utils.js';

/**
 * Executed in the target webpage's MAIN world. Must remain completely self-contained.
 */
function injectImageIntoPage(pngDataUrl, filename) {
  function dataUrlToFile(dataUrl, name) {
    const commaIdx = dataUrl.indexOf(',');
    const header = dataUrl.slice(0, commaIdx);
    const base64 = dataUrl.slice(commaIdx + 1);
    const mimeMatch = header.match(/data:([^;]+)/);
    const mime = mimeMatch ? mimeMatch[1] : 'image/png';
    const bin = atob(base64);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) {
      bytes[i] = bin.charCodeAt(i);
    }
    return new File([bytes], name, { type: mime, lastModified: Date.now() });
  }

  function getDeepActiveElement() {
    let el = document.activeElement;
    while (el && el.shadowRoot && el.shadowRoot.activeElement) {
      el = el.shadowRoot.activeElement;
    }
    return el;
  }

  function querySelectorAllDeep(selector) {
    const results = [];
    const seen = new Set();
    function walk(root) {
      if (!root) return;
      try {
        const matches = root.querySelectorAll(selector);
        for (const el of matches) {
          if (!seen.has(el)) {
            seen.add(el);
            results.push(el);
          }
        }
      } catch {
        // Ignore invalid selector in shadow root
      }
      const all = root.querySelectorAll('*');
      for (const node of all) {
        if (node.shadowRoot) {
          walk(node.shadowRoot);
        }
      }
    }
    walk(document);
    return results;
  }

  function isVisible(el) {
    if (!el || !el.isConnected) return false;
    const style = window.getComputedStyle(el);
    if (style.display === 'none' || style.visibility === 'hidden') return false;
    const rect = el.getBoundingClientRect();
    return rect.width > 0 && rect.height > 0;
  }

  function isEditableComposer(el) {
    if (!el || el.nodeType !== 1) return false;
    if (el.isContentEditable) return true;
    const tag = el.tagName;
    if (tag === 'TEXTAREA') return !el.disabled && !el.readOnly;
    if (tag === 'INPUT') {
      const t = (el.type || 'text').toLowerCase();
      return ['text', 'search', 'url', 'email'].includes(t) && !el.disabled && !el.readOnly;
    }
    return el.getAttribute('role') === 'textbox';
  }

  try {
    const file = dataUrlToFile(pngDataUrl, filename);
    const dt = new DataTransfer();
    dt.items.add(file);

    const activeEl = getDeepActiveElement();

    if (activeEl && activeEl.tagName === 'INPUT' && activeEl.type === 'file') {
      activeEl.files = dt.files;
      activeEl.dispatchEvent(new Event('input', { bubbles: true }));
      activeEl.dispatchEvent(new Event('change', { bubbles: true }));
      return { ok: true, method: 'file-input' };
    }

    let composer = null;
    if (isEditableComposer(activeEl) && isVisible(activeEl)) {
      composer = activeEl;
    } else {
      const candidateSelectors = [
        'rich-textarea [contenteditable="true"]',
        '#prompt-textarea',
        '.ProseMirror[contenteditable="true"]',
        '[contenteditable="true"][role="textbox"]',
        '[contenteditable="true"]',
        'textarea',
        '[role="textbox"]'
      ];
      for (const sel of candidateSelectors) {
        const candidates = querySelectorAllDeep(sel).filter(isVisible);
        if (candidates.length > 0) {
          composer = candidates[candidates.length - 1];
          break;
        }
      }
    }

    if (composer) {
      composer.focus({ preventScroll: false });
      const pasteEvent = new ClipboardEvent('paste', {
        bubbles: true,
        cancelable: true,
        clipboardData: dt
      });
      composer.dispatchEvent(pasteEvent);
      return { ok: true, method: 'paste' };
    }

    const fileInputs = querySelectorAllDeep('input[type="file"]');
    const imageInput =
      fileInputs.find((i) => (i.accept || '').toLowerCase().includes('image')) ||
      fileInputs.find((i) => !i.accept) ||
      fileInputs[0];

    if (imageInput) {
      imageInput.files = dt.files;
      imageInput.dispatchEvent(new Event('input', { bubbles: true }));
      imageInput.dispatchEvent(new Event('change', { bubbles: true }));
      return { ok: true, method: 'file-input' };
    }

    return { ok: false, reason: 'NO_TARGET' };
  } catch (err) {
    return { ok: false, reason: err?.message || 'INJECT_ERROR' };
  }
}

export async function pasteSnipIntoActiveTab(pngDataUrl, filename = 'snapstash.png') {
  const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
  if (!tab || !tab.id) {
    return { ok: false, reason: 'NO_ACTIVE_TAB' };
  }
  if (!isCapturableUrl(tab.url)) {
    return { ok: false, reason: 'RESTRICTED_PAGE' };
  }

  const results = await chrome.scripting.executeScript({
    target: { tabId: tab.id },
    world: 'MAIN',
    func: injectImageIntoPage,
    args: [pngDataUrl, filename]
  });

  return results?.[0]?.result || { ok: false, reason: 'UNKNOWN' };
}
