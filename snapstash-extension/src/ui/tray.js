import {
  addSnip,
  applyTtlToUnpinned,
  clearSnips,
  deleteSnip,
  extendSnipTtl,
  getSettings,
  getSnip,
  listSnips,
  saveSettings,
  togglePinSnip
} from '../db.js';
import { pasteSnipIntoActiveTab } from '../paste-helper.js';
import { TTL_PRESETS, formatBytes, formatTimeLeft } from '../utils.js';

const isPopup = document.body.dataset.mode === 'popup';

const els = {
  app: document.getElementById('app'),
  storageSummary: document.getElementById('storage-summary'),
  btnSidepanel: document.getElementById('btn-sidepanel'),
  btnSettings: document.getElementById('btn-settings'),
  btnClearAll: document.getElementById('btn-clear-all'),
  btnSnipArea: document.getElementById('btn-snip-area'),
  btnSnipVisible: document.getElementById('btn-snip-visible'),
  btnPasteClipboard: document.getElementById('btn-paste-clipboard'),
  ttlPills: document.getElementById('ttl-pills'),
  mainView: document.getElementById('main-view'),
  emptyState: document.getElementById('empty-state'),
  snipList: document.getElementById('snip-list'),
  settingsView: document.getElementById('settings-view'),
  btnCloseSettings: document.getElementById('btn-close-settings'),
  settingTtl: document.getElementById('setting-ttl'),
  settingFormat: document.getElementById('setting-format'),
  settingMaxItems: document.getElementById('setting-max-items'),
  settingAutocopy: document.getElementById('setting-autocopy'),
  settingClearStartup: document.getElementById('setting-clear-startup'),
  btnApplyTtlAll: document.getElementById('btn-apply-ttl-all'),
  btnShortcuts: document.getElementById('btn-shortcuts'),
  lightbox: document.getElementById('lightbox'),
  lightboxMeta: document.getElementById('lightbox-meta'),
  lightboxImg: document.getElementById('lightbox-img'),
  lightboxPaste: document.getElementById('lightbox-paste'),
  lightboxCopy: document.getElementById('lightbox-copy'),
  lightboxDownload: document.getElementById('lightbox-download'),
  btnCloseLightbox: document.getElementById('btn-close-lightbox'),
  toast: document.getElementById('toast')
};

let currentSnips = [];
let currentSettings = null;
let activeObjectUrls = [];
let lightboxUrl = null;
let lightboxSnipId = null;
let clearConfirmTimer = null;
let toastTimer = null;

function showToast(message) {
  clearTimeout(toastTimer);
  els.toast.textContent = message;
  els.toast.hidden = false;
  toastTimer = setTimeout(() => {
    els.toast.hidden = true;
  }, 2400);
}

function revokeThumbUrls() {
  for (const url of activeObjectUrls) {
    URL.revokeObjectURL(url);
  }
  activeObjectUrls = [];
}

function formatRelativeAge(createdAt, now = Date.now()) {
  const diffSec = Math.max(0, Math.floor((now - createdAt) / 1000));
  if (diffSec < 10) return 'just now';
  if (diffSec < 60) return `${diffSec}s ago`;
  const mins = Math.floor(diffSec / 60);
  if (mins < 60) return `${mins}m ago`;
  const hrs = Math.floor(mins / 60);
  if (hrs < 24) return `${hrs}h ago`;
  return `${Math.floor(hrs / 24)}d ago`;
}

async function blobToPngBlob(blob) {
  if (blob.type === 'image/png') return blob;
  const bitmap = await createImageBitmap(blob);
  const canvas = document.createElement('canvas');
  canvas.width = bitmap.width;
  canvas.height = bitmap.height;
  const ctx = canvas.getContext('2d');
  ctx.drawImage(bitmap, 0, 0);
  bitmap.close();
  return new Promise((resolve, reject) => {
    canvas.toBlob((out) => {
      if (out) resolve(out);
      else reject(new Error('Failed to encode PNG'));
    }, 'image/png');
  });
}

function blobToDataUrl(blob) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result);
    reader.onerror = () => reject(reader.error || new Error('FileReader failed'));
    reader.readAsDataURL(blob);
  });
}

async function importImageBlobToTray(rawBlob, sourceLabel = 'clipboard') {
  const settings = currentSettings || (await getSettings());
  const bitmap = await createImageBitmap(rawBlob);
  const w = bitmap.width;
  const h = bitmap.height;

  const canvas = document.createElement('canvas');
  canvas.width = w;
  canvas.height = h;
  canvas.getContext('2d').drawImage(bitmap, 0, 0);

  const scale = w > 360 ? 360 / w : 1;
  const thumbCanvas = document.createElement('canvas');
  thumbCanvas.width = Math.max(1, Math.round(w * scale));
  thumbCanvas.height = Math.max(1, Math.round(h * scale));
  thumbCanvas.getContext('2d').drawImage(bitmap, 0, 0, thumbCanvas.width, thumbCanvas.height);
  bitmap.close();

  const targetMime = settings.imageFormat === 'image/png' ? 'image/png' : 'image/webp';
  const quality = targetMime === 'image/png' ? undefined : settings.imageQuality || 0.92;

  const [storedBlob, thumbBlob] = await Promise.all([
    new Promise((res) => canvas.toBlob(res, targetMime, quality)),
    new Promise((res) => thumbCanvas.toBlob(res, 'image/webp', 0.78))
  ]);

  await addSnip({
    blob: storedBlob || rawBlob,
    thumbBlob: thumbBlob || storedBlob || rawBlob,
    mimeType: targetMime,
    width: w,
    height: h,
    sourceUrl: '',
    sourceTitle: sourceLabel
  });

  chrome.runtime.sendMessage({ type: 'REFRESH_BADGE' }).catch(() => {});
  await refreshSnips();
  showToast(`Added ${w}×${h} image to temporary tray`);
}

async function copySnipToClipboard(snip, triggerBtn = null) {
  try {
    const pngBlob = await blobToPngBlob(snip.blob);
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': pngBlob })]);
    if (triggerBtn) {
      const prev = triggerBtn.textContent;
      triggerBtn.textContent = 'Copied ✓';
      setTimeout(() => {
        triggerBtn.textContent = prev;
      }, 1300);
    }
    showToast('Copied PNG to clipboard — press Ctrl+V to paste');
    return true;
  } catch (err) {
    showToast('Clipboard write failed — try Paste to Page');
    return false;
  }
}

async function handlePasteToPage(snip) {
  try {
    const pngBlob = await blobToPngBlob(snip.blob);
    const pngDataUrl = await blobToDataUrl(pngBlob);
    const filename = `snapstash-${snip.id.slice(0, 8)}.png`;
    const res = await pasteSnipIntoActiveTab(pngDataUrl, filename);

    if (res?.ok) {
      showToast(
        res.method === 'file-input' ? 'Attached image to page uploader' : 'Pasted into active page!'
      );
      return;
    }

    // Fallback: copy to clipboard so user can Ctrl+V manually
    await copySnipToClipboard(snip);
    if (res?.reason === 'RESTRICTED_PAGE') {
      showToast('Browser page restricted — copied PNG instead');
    } else {
      showToast('No input box detected — copied PNG, press Ctrl+V');
    }
  } catch {
    await copySnipToClipboard(snip);
  }
}

function downloadSnipToDisk(snip) {
  const url = URL.createObjectURL(snip.blob);
  const ext = snip.mimeType === 'image/png' ? 'png' : 'webp';
  const a = document.createElement('a');
  a.href = url;
  a.download = `snapstash-${new Date(snip.createdAt).toISOString().replace(/[:.]/g, '-')}.${ext}`;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function openLightbox(snip) {
  if (lightboxUrl) {
    URL.revokeObjectURL(lightboxUrl);
    lightboxUrl = null;
  }
  lightboxSnipId = snip.id;
  lightboxUrl = URL.createObjectURL(snip.blob);
  els.lightboxImg.src = lightboxUrl;
  const expiry = formatTimeLeft(snip);
  els.lightboxMeta.textContent = `${snip.domain} • ${snip.width}×${snip.height} • ${formatBytes(snip.sizeBytes)} • ${expiry.text}`;
  els.lightbox.hidden = false;
}

function closeLightbox() {
  els.lightbox.hidden = true;
  lightboxSnipId = null;
  if (lightboxUrl) {
    URL.revokeObjectURL(lightboxUrl);
    lightboxUrl = null;
  }
  els.lightboxImg.removeAttribute('src');
}

function renderTtlPills() {
  els.ttlPills.innerHTML = '';
  for (const preset of TTL_PRESETS) {
    const btn = document.createElement('button');
    btn.className = 'ttl-pill';
    if (currentSettings && currentSettings.ttlMinutes === preset.minutes) {
      btn.classList.add('active');
    }
    btn.textContent = preset.label;
    btn.title = preset.minutes > 0 ? `Expire new snips after ${preset.label}` : 'Keep until browser restarts';
    btn.addEventListener('click', async () => {
      currentSettings = await saveSettings({ ttlMinutes: preset.minutes });
      els.settingTtl.value = String(preset.minutes);
      renderTtlPills();
      showToast(
        preset.minutes > 0
          ? `New snips will auto-expire in ${preset.label}`
          : 'New snips set to Session only'
      );
    });
    els.ttlPills.appendChild(btn);
  }
}

function renderSnipList() {
  revokeThumbUrls();
  els.snipList.innerHTML = '';

  const totalBytes = currentSnips.reduce((sum, s) => sum + (s.sizeBytes || 0), 0);
  els.storageSummary.textContent = `${currentSnips.length} snip${currentSnips.length === 1 ? '' : 's'} • ${formatBytes(totalBytes)}`;
  els.btnClearAll.hidden = currentSnips.length === 0;

  if (currentSnips.length === 0) {
    els.emptyState.hidden = false;
    return;
  }
  els.emptyState.hidden = true;

  const now = Date.now();
  const fragment = document.createDocumentFragment();

  for (const snip of currentSnips) {
    const card = document.createElement('article');
    card.className = 'snip-card';
    if (snip.pinned) card.classList.add('pinned');
    card.dataset.id = snip.id;

    const previewBtn = document.createElement('button');
    previewBtn.className = 'snip-preview-btn';
    previewBtn.title = 'Click to inspect full screenshot';
    previewBtn.addEventListener('click', () => openLightbox(snip));

    const img = document.createElement('img');
    img.className = 'snip-thumb';
    const thumbUrl = URL.createObjectURL(snip.thumbBlob || snip.blob);
    activeObjectUrls.push(thumbUrl);
    img.src = thumbUrl;
    img.alt = `Screenshot from ${snip.domain}`;
    previewBtn.appendChild(img);

    const expiryPill = document.createElement('span');
    expiryPill.className = 'snip-expiry-pill';
    const timeInfo = formatTimeLeft(snip, now);
    expiryPill.textContent = timeInfo.text;
    if (snip.pinned) expiryPill.classList.add('pinned');
    else if (timeInfo.urgent) expiryPill.classList.add('urgent');
    previewBtn.appendChild(expiryPill);

    const body = document.createElement('div');
    body.className = 'snip-body';

    const metaRow = document.createElement('div');
    metaRow.className = 'snip-meta-row';

    const source = document.createElement('span');
    source.className = 'snip-source';
    source.textContent = `${snip.domain || 'web'} • ${formatRelativeAge(snip.createdAt, now)}`;
    source.title = snip.sourceTitle || snip.sourceUrl || snip.domain;

    const specs = document.createElement('span');
    specs.className = 'snip-specs';
    specs.textContent = `${snip.width}×${snip.height} • ${formatBytes(snip.sizeBytes)}`;

    metaRow.appendChild(source);
    metaRow.appendChild(specs);

    const actions = document.createElement('div');
    actions.className = 'snip-actions';

    const pasteBtn = document.createElement('button');
    pasteBtn.className = 'btn-card-paste';
    pasteBtn.textContent = 'Paste to Page';
    pasteBtn.title = 'Inject directly into Gemini, ChatGPT, Claude, or active page input';
    pasteBtn.addEventListener('click', () => handlePasteToPage(snip));

    const copyBtn = document.createElement('button');
    copyBtn.className = 'btn-card-action';
    copyBtn.textContent = 'Copy';
    copyBtn.title = 'Copy PNG to clipboard';
    copyBtn.addEventListener('click', () => copySnipToClipboard(snip, copyBtn));

    const pinBtn = document.createElement('button');
    pinBtn.className = `btn-card-action${snip.pinned ? ' active' : ''}`;
    pinBtn.textContent = snip.pinned ? 'Pinned' : 'Pin';
    pinBtn.title = snip.pinned ? 'Unpin (resume auto-expiry)' : 'Pin to pause auto-expiry';
    pinBtn.addEventListener('click', async () => {
      await togglePinSnip(snip.id);
      await refreshSnips();
    });

    const extendBtn = document.createElement('button');
    extendBtn.className = 'btn-card-action';
    extendBtn.textContent = '+15m';
    extendBtn.title = 'Extend expiry by 15 minutes';
    extendBtn.addEventListener('click', async () => {
      await extendSnipTtl(snip.id, 15);
      await refreshSnips();
      showToast('Extended by 15 minutes');
    });

    const deleteBtn = document.createElement('button');
    deleteBtn.className = 'btn-card-action danger';
    deleteBtn.textContent = '✕';
    deleteBtn.title = 'Delete immediately';
    deleteBtn.addEventListener('click', async () => {
      await deleteSnip(snip.id);
      chrome.runtime.sendMessage({ type: 'REFRESH_BADGE' }).catch(() => {});
      await refreshSnips();
    });

    actions.appendChild(pasteBtn);
    actions.appendChild(copyBtn);
    actions.appendChild(pinBtn);
    actions.appendChild(extendBtn);
    actions.appendChild(deleteBtn);

    body.appendChild(metaRow);
    body.appendChild(actions);

    card.appendChild(previewBtn);
    card.appendChild(body);
    fragment.appendChild(card);
  }

  els.snipList.appendChild(fragment);
}

async function refreshSnips() {
  currentSnips = await listSnips();
  renderSnipList();
}

function syncSettingsInputs() {
  if (!currentSettings) return;
  els.settingTtl.value = String(currentSettings.ttlMinutes);
  els.settingFormat.value = currentSettings.imageFormat;
  els.settingMaxItems.value = String(currentSettings.maxItems);
  els.settingAutocopy.checked = Boolean(currentSettings.autoCopy);
  els.settingClearStartup.checked = Boolean(currentSettings.clearOnStartup);
}

function toggleSettings(open) {
  const showSettings = typeof open === 'boolean' ? open : els.settingsView.hidden;
  els.settingsView.hidden = !showSettings;
  els.mainView.hidden = showSettings;
  els.btnSettings.classList.toggle('active', showSettings);
}

async function init() {
  currentSettings = await getSettings();
  renderTtlPills();
  syncSettingsInputs();
  await refreshSnips();

  // Snip Area
  els.btnSnipArea.addEventListener('click', async () => {
    const res = await chrome.runtime.sendMessage({ type: 'START_AREA_SNIP' });
    if (res?.ok) {
      if (isPopup) window.close();
    } else {
      showToast(res?.error || 'Could not start snip on this page');
    }
  });

  // Visible Tab
  els.btnSnipVisible.addEventListener('click', async () => {
    const res = await chrome.runtime.sendMessage({
      type: 'CAPTURE_VISIBLE',
      showToast: false
    });
    if (res?.ok) {
      if (res.autoCopy && res.pngDataUrl) {
        try {
          const blob = await (await fetch(res.pngDataUrl)).blob();
          await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
          showToast(`Captured ${res.width}×${res.height} • Copied to clipboard`);
        } catch {
          showToast(`Captured ${res.width}×${res.height}`);
        }
      } else {
        showToast(`Captured ${res.width}×${res.height}`);
      }
      await refreshSnips();
    } else {
      showToast(res?.error || 'Could not capture visible tab');
    }
  });

  // Paste from Clipboard button
  els.btnPasteClipboard.addEventListener('click', async () => {
    try {
      const items = await navigator.clipboard.read();
      for (const item of items) {
        const imgType = item.types.find((t) => t.startsWith('image/'));
        if (imgType) {
          const blob = await item.getType(imgType);
          await importImageBlobToTray(blob, 'clipboard');
          return;
        }
      }
      showToast('No image in clipboard — copy an image or use Snip Area');
    } catch {
      showToast('Press Ctrl+V inside the tray to paste an image');
    }
  });

  // Direct Ctrl+V inside tray
  window.addEventListener('paste', async (e) => {
    const items = e.clipboardData?.items;
    if (!items) return;
    for (const item of items) {
      if (item.type.startsWith('image/')) {
        const file = item.getAsFile();
        if (file) {
          e.preventDefault();
          await importImageBlobToTray(file, 'clipboard');
          return;
        }
      }
    }
  });

  // Drag & drop image files into tray
  els.app.addEventListener('dragover', (e) => {
    if (e.dataTransfer?.types?.includes('Files')) {
      e.preventDefault();
      els.app.classList.add('drag-over');
    }
  });
  els.app.addEventListener('dragleave', (e) => {
    if (!els.app.contains(e.relatedTarget)) {
      els.app.classList.remove('drag-over');
    }
  });
  els.app.addEventListener('drop', async (e) => {
    els.app.classList.remove('drag-over');
    const files = [...(e.dataTransfer?.files || [])].filter((f) => f.type.startsWith('image/'));
    if (files.length > 0) {
      e.preventDefault();
      for (const file of files) {
        await importImageBlobToTray(file, 'dropped-file');
      }
    }
  });

  // Dock Side Panel
  if (els.btnSidepanel) {
    els.btnSidepanel.addEventListener('click', async () => {
      const win = await chrome.windows.getCurrent();
      await chrome.runtime.sendMessage({ type: 'OPEN_SIDEPANEL', windowId: win.id });
      if (isPopup) window.close();
    });
  }

  // Clear All (2-click safety)
  els.btnClearAll.addEventListener('click', async () => {
    if (!els.btnClearAll.classList.contains('confirming')) {
      els.btnClearAll.classList.add('confirming');
      els.btnClearAll.textContent = 'Confirm?';
      clearTimeout(clearConfirmTimer);
      clearConfirmTimer = setTimeout(() => {
        els.btnClearAll.classList.remove('confirming');
        els.btnClearAll.textContent = 'Clear';
      }, 2200);
      return;
    }

    clearTimeout(clearConfirmTimer);
    els.btnClearAll.classList.remove('confirming');
    els.btnClearAll.textContent = 'Clear';
    await clearSnips({ includePinned: true });
    chrome.runtime.sendMessage({ type: 'REFRESH_BADGE' }).catch(() => {});
    await refreshSnips();
    showToast('All temporary screenshots cleared');
  });

  // Settings
  els.btnSettings.addEventListener('click', () => toggleSettings());
  els.btnCloseSettings.addEventListener('click', () => toggleSettings(false));

  els.settingTtl.addEventListener('change', async () => {
    currentSettings = await saveSettings({ ttlMinutes: Number(els.settingTtl.value) });
    renderTtlPills();
  });
  els.settingFormat.addEventListener('change', async () => {
    currentSettings = await saveSettings({ imageFormat: els.settingFormat.value });
  });
  els.settingMaxItems.addEventListener('change', async () => {
    currentSettings = await saveSettings({ maxItems: Number(els.settingMaxItems.value) });
  });
  els.settingAutocopy.addEventListener('change', async () => {
    currentSettings = await saveSettings({ autoCopy: els.settingAutocopy.checked });
  });
  els.settingClearStartup.addEventListener('change', async () => {
    currentSettings = await saveSettings({ clearOnStartup: els.settingClearStartup.checked });
  });

  els.btnApplyTtlAll.addEventListener('click', async () => {
    await applyTtlToUnpinned(currentSettings.ttlMinutes);
    await refreshSnips();
    showToast('Updated timer on active unpinned snips');
  });

  els.btnShortcuts.addEventListener('click', () => {
    chrome.tabs.create({ url: 'chrome://extensions/shortcuts' });
  });

  // Lightbox
  els.btnCloseLightbox.addEventListener('click', closeLightbox);
  els.lightbox.querySelector('.lightbox-backdrop').addEventListener('click', closeLightbox);
  els.lightboxPaste.addEventListener('click', async () => {
    const snip = await getSnip(lightboxSnipId);
    if (snip) await handlePasteToPage(snip);
  });
  els.lightboxCopy.addEventListener('click', async () => {
    const snip = await getSnip(lightboxSnipId);
    if (snip) await copySnipToClipboard(snip, els.lightboxCopy);
  });
  els.lightboxDownload.addEventListener('click', async () => {
    const snip = await getSnip(lightboxSnipId);
    if (snip) downloadSnipToDisk(snip);
  });

  window.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && !els.lightbox.hidden) {
      closeLightbox();
    }
  });

  // Live updates from background or other view
  chrome.runtime.onMessage.addListener((msg) => {
    if (msg?.type === 'SNIPS_UPDATED') {
      refreshSnips();
    }
  });
  if (typeof BroadcastChannel !== 'undefined') {
    const ch = new BroadcastChannel('snapstash_sync');
    ch.onmessage = (event) => {
      if (event.data?.type === 'SNIPS_UPDATED') {
        refreshSnips();
      }
    };
  }

  // Live countdown ticker & automatic expiration sweep while open
  setInterval(async () => {
    if (currentSnips.length === 0) return;
    const now = Date.now();
    let needsReload = false;
    const cards = els.snipList.querySelectorAll('.snip-card');
    for (const card of cards) {
      const snip = currentSnips.find((s) => s.id === card.dataset.id);
      if (!snip) continue;
      const info = formatTimeLeft(snip, now);
      if (info.expired) {
        needsReload = true;
        break;
      }
      const pill = card.querySelector('.snip-expiry-pill');
      if (pill) {
        pill.textContent = info.text;
        pill.classList.toggle('urgent', Boolean(!snip.pinned && info.urgent));
      }
    }
    if (needsReload) {
      chrome.runtime.sendMessage({ type: 'REFRESH_BADGE' }).catch(() => {});
      await refreshSnips();
    }
  }, 5000);
}

init();
