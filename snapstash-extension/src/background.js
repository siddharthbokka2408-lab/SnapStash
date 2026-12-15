import {
  addSnip,
  clearSnips,
  deleteSnip,
  getAllRawSnips,
  getSettings,
  listSnips,
  notifySnipsUpdated,
  pruneExpired
} from './db.js';
import { isCapturableUrl } from './utils.js';

const CLEANUP_ALARM = 'snapstash-cleanup';

async function ensureAlarm() {
  const existing = await chrome.alarms.get(CLEANUP_ALARM);
  if (!existing) {
    chrome.alarms.create(CLEANUP_ALARM, { periodInMinutes: 1 });
  }
}

async function updateBadge() {
  try {
    const items = await listSnips();
    const text = items.length > 0 ? String(items.length) : '';
    await chrome.action.setBadgeText({ text });
    await chrome.action.setBadgeBackgroundColor({ color: '#10B981' });
    await chrome.action.setBadgeTextColor({ color: '#09111A' });
  } catch {
    // Ignore badge errors during startup/shutdown
  }
}

async function blobToDataUrl(blob) {
  const buffer = await blob.arrayBuffer();
  const bytes = new Uint8Array(buffer);
  const chunkSize = 0x8000;
  let binary = '';
  for (let i = 0; i < bytes.length; i += chunkSize) {
    binary += String.fromCharCode(...bytes.subarray(i, i + chunkSize));
  }
  return `data:${blob.type || 'image/png'};base64,${btoa(binary)}`;
}

async function createThumbnail(bitmap, maxWidth = 360) {
  const scale = bitmap.width > maxWidth ? maxWidth / bitmap.width : 1;
  const tw = Math.max(1, Math.round(bitmap.width * scale));
  const th = Math.max(1, Math.round(bitmap.height * scale));
  const thumbCanvas = new OffscreenCanvas(tw, th);
  const ctx = thumbCanvas.getContext('2d');
  ctx.drawImage(bitmap, 0, 0, tw, th);
  return thumbCanvas.convertToBlob({ type: 'image/webp', quality: 0.78 });
}

async function processCapture(fullPngDataUrl, rect, tab) {
  const settings = await getSettings();
  const res = await fetch(fullPngDataUrl);
  const fullBlob = await res.blob();
  const fullBitmap = await createImageBitmap(fullBlob);

  let sx = 0;
  let sy = 0;
  let sw = fullBitmap.width;
  let sh = fullBitmap.height;

  if (rect) {
    const dpr = rect.dpr || 1;
    sx = Math.max(0, Math.min(fullBitmap.width - 1, Math.round(rect.x * dpr)));
    sy = Math.max(0, Math.min(fullBitmap.height - 1, Math.round(rect.y * dpr)));
    sw = Math.max(1, Math.min(fullBitmap.width - sx, Math.round(rect.width * dpr)));
    sh = Math.max(1, Math.min(fullBitmap.height - sy, Math.round(rect.height * dpr)));
  }

  const canvas = new OffscreenCanvas(sw, sh);
  const ctx = canvas.getContext('2d');
  ctx.drawImage(fullBitmap, sx, sy, sw, sh, 0, 0, sw, sh);
  fullBitmap.close();

  const croppedBitmap = await createImageBitmap(canvas);
  const thumbBlob = await createThumbnail(croppedBitmap);
  croppedBitmap.close();

  const targetMime = settings.imageFormat === 'image/png' ? 'image/png' : 'image/webp';
  const storedBlob =
    targetMime === 'image/png'
      ? await canvas.convertToBlob({ type: 'image/png' })
      : await canvas.convertToBlob({ type: 'image/webp', quality: settings.imageQuality || 0.92 });

  let pngDataUrl = null;
  if (settings.autoCopy) {
    const pngBlob =
      targetMime === 'image/png'
        ? storedBlob
        : await canvas.convertToBlob({ type: 'image/png' });
    pngDataUrl = await blobToDataUrl(pngBlob);
  }

  const entry = await addSnip({
    blob: storedBlob,
    thumbBlob,
    mimeType: targetMime,
    width: sw,
    height: sh,
    sourceUrl: tab?.url || '',
    sourceTitle: tab?.title || ''
  });

  await updateBadge();

  return {
    ok: true,
    id: entry.id,
    width: sw,
    height: sh,
    autoCopy: Boolean(settings.autoCopy),
    pngDataUrl
  };
}

async function getActiveTab() {
  const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
  return tab || null;
}

async function startAreaSnipOnTab(tab) {
  if (!tab || !tab.id) {
    return { ok: false, error: 'No active tab found.' };
  }
  if (!isCapturableUrl(tab.url)) {
    return { ok: false, error: 'Cannot snip browser internal pages (chrome:// or Web Store).' };
  }

  await chrome.scripting.insertCSS({
    target: { tabId: tab.id },
    files: ['src/capture-overlay.css']
  });
  await chrome.scripting.executeScript({
    target: { tabId: tab.id },
    files: ['src/capture-overlay.js']
  });
  return { ok: true };
}

function showInlinePageToastAndCopy(message, pngDataUrl) {
  (async () => {
    let copied = false;
    if (pngDataUrl && navigator.clipboard?.write && typeof ClipboardItem !== 'undefined') {
      try {
        const res = await fetch(pngDataUrl);
        const blob = await res.blob();
        await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
        copied = true;
      } catch {
        copied = false;
      }
    }

    const existing = document.getElementById('snapstash-page-toast');
    if (existing) existing.remove();

    const toast = document.createElement('div');
    toast.id = 'snapstash-page-toast';
    Object.assign(toast.style, {
      position: 'fixed',
      right: '18px',
      bottom: '18px',
      zIndex: '2147483647',
      display: 'inline-flex',
      alignItems: 'center',
      gap: '8px',
      padding: '10px 14px',
      borderRadius: '10px',
      background: 'rgba(17, 24, 39, 0.95)',
      color: '#f9fafb',
      border: '1px solid rgba(16, 185, 129, 0.45)',
      boxShadow: '0 12px 32px rgba(0, 0, 0, 0.42)',
      fontFamily: '-apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
      fontSize: '12.5px',
      fontWeight: '500',
      pointerEvents: 'none'
    });

    const dot = document.createElement('span');
    Object.assign(dot.style, {
      width: '8px',
      height: '8px',
      borderRadius: '50%',
      background: '#10b981',
      flexShrink: '0'
    });
    const text = document.createElement('span');
    text.textContent = copied ? `${message} • Copied to clipboard` : message;
    toast.appendChild(dot);
    toast.appendChild(text);
    document.documentElement.appendChild(toast);

    setTimeout(() => toast.remove(), 2400);
  })();
}

async function captureVisibleTab(tab, showToast = true) {
  if (!tab || !tab.id) {
    return { ok: false, error: 'No active tab found.' };
  }
  if (!isCapturableUrl(tab.url)) {
    return { ok: false, error: 'Cannot capture browser internal pages.' };
  }

  const dataUrl = await chrome.tabs.captureVisibleTab(tab.windowId, { format: 'png' });
  const result = await processCapture(dataUrl, null, tab);

  if (showToast && isCapturableUrl(tab.url)) {
    try {
      await chrome.scripting.executeScript({
        target: { tabId: tab.id },
        func: showInlinePageToastAndCopy,
        args: [
          `Tab captured (${result.width}×${result.height})`,
          result.autoCopy ? result.pngDataUrl : null
        ]
      });
    } catch {
      // Ignore if tab cannot run inline toast
    }
  }

  return result;
}

chrome.runtime.onInstalled.addListener(async () => {
  await ensureAlarm();
  try {
    await chrome.sidePanel.setPanelBehavior({ openPanelOnActionClick: false });
  } catch {
    // Ignore if unsupported
  }
  await updateBadge();
});

chrome.runtime.onStartup.addListener(async () => {
  await ensureAlarm();
  const settings = await getSettings();
  if (settings.clearOnStartup) {
    await clearSnips({ includePinned: false });
  } else {
    // Clear session-only unpinned snips (expiresAt === null)
    const all = await getAllRawSnips();
    for (const item of all) {
      if (!item.pinned && item.expiresAt === null) {
        await deleteSnip(item.id);
      }
    }
  }
  await pruneExpired();
  await updateBadge();
});

chrome.alarms.onAlarm.addListener(async (alarm) => {
  if (alarm.name === CLEANUP_ALARM) {
    const { deletedCount } = await pruneExpired();
    if (deletedCount > 0) {
      notifySnipsUpdated();
    }
    await updateBadge();
  }
});

chrome.commands.onCommand.addListener(async (command) => {
  const tab = await getActiveTab();
  if (command === 'snip-area') {
    await startAreaSnipOnTab(tab);
  } else if (command === 'snip-visible') {
    await captureVisibleTab(tab, true);
  }
});

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  (async () => {
    try {
      await ensureAlarm();
      switch (message?.type) {
        case 'START_AREA_SNIP': {
          const tab = await getActiveTab();
          const res = await startAreaSnipOnTab(tab);
          sendResponse(res);
          break;
        }
        case 'CAPTURE_VISIBLE': {
          const tab = await getActiveTab();
          const res = await captureVisibleTab(tab, Boolean(message.showToast));
          sendResponse(res);
          break;
        }
        case 'CAPTURE_CROP': {
          const tab = sender.tab || (await getActiveTab());
          if (!tab) {
            sendResponse({ ok: false, error: 'Missing source tab' });
            break;
          }
          const dataUrl = await chrome.tabs.captureVisibleTab(tab.windowId, { format: 'png' });
          const res = await processCapture(dataUrl, message.rect, tab);
          sendResponse(res);
          break;
        }
        case 'REFRESH_BADGE': {
          await pruneExpired();
          await updateBadge();
          sendResponse({ ok: true });
          break;
        }
        case 'OPEN_SIDEPANEL': {
          const winId = message.windowId || (await getActiveTab())?.windowId;
          if (winId) {
            await chrome.sidePanel.open({ windowId: winId });
          }
          sendResponse({ ok: true });
          break;
        }
        default:
          sendResponse({ ok: false, error: 'Unknown message type' });
      }
    } catch (err) {
      sendResponse({ ok: false, error: err?.message || 'Unexpected background error' });
    }
  })();
  return true;
});
