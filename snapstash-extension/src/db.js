import {
  DEFAULT_SETTINGS,
  computeExpiresAt,
  extractDomain,
  isExpired,
  selectEvictionIds
} from './utils.js';

const DB_NAME = 'snapstash_db';
const DB_VERSION = 1;
const STORE_NAME = 'snips';
const SETTINGS_KEY = 'snapstash_settings';

let dbPromise = null;

function openDb() {
  if (dbPromise) return dbPromise;
  dbPromise = new Promise((resolve, reject) => {
    const req = indexedDB.open(DB_NAME, DB_VERSION);
    req.onupgradeneeded = () => {
      const db = req.result;
      if (!db.objectStoreNames.contains(STORE_NAME)) {
        const store = db.createObjectStore(STORE_NAME, { keyPath: 'id' });
        store.createIndex('createdAt', 'createdAt', { unique: false });
      }
    };
    req.onsuccess = () => {
      const db = req.result;
      db.onversionchange = () => {
        db.close();
        dbPromise = null;
      };
      resolve(db);
    };
    req.onerror = () => {
      dbPromise = null;
      reject(req.error || new Error('Failed to open IndexedDB'));
    };
  });
  return dbPromise;
}

function txPromise(tx) {
  return new Promise((resolve, reject) => {
    tx.oncomplete = () => resolve();
    tx.onerror = () => reject(tx.error || new Error('IndexedDB transaction failed'));
    tx.onabort = () => reject(tx.error || new Error('IndexedDB transaction aborted'));
  });
}

function reqPromise(req) {
  return new Promise((resolve, reject) => {
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error || new Error('IndexedDB request failed'));
  });
}

export function notifySnipsUpdated() {
  try {
    chrome.runtime.sendMessage({ type: 'SNIPS_UPDATED' }).catch(() => {});
  } catch {
    // Ignore when no extension views are listening
  }
  try {
    if (typeof BroadcastChannel !== 'undefined') {
      const ch = new BroadcastChannel('snapstash_sync');
      ch.postMessage({ type: 'SNIPS_UPDATED' });
      ch.close();
    }
  } catch {
    // Ignore BroadcastChannel errors
  }
}

export async function getSettings() {
  const stored = await chrome.storage.local.get(SETTINGS_KEY);
  return { ...DEFAULT_SETTINGS, ...(stored[SETTINGS_KEY] || {}) };
}

export async function saveSettings(partial) {
  const current = await getSettings();
  const next = { ...current, ...partial };
  await chrome.storage.local.set({ [SETTINGS_KEY]: next });
  return next;
}

export async function getAllRawSnips() {
  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readonly');
  const store = tx.objectStore(STORE_NAME);
  const items = await reqPromise(store.getAll());
  await txPromise(tx);
  return items || [];
}

export async function pruneExpired() {
  const now = Date.now();
  const items = await getAllRawSnips();
  const expiredIds = items.filter((item) => isExpired(item, now)).map((item) => item.id);

  if (expiredIds.length > 0) {
    const db = await openDb();
    const tx = db.transaction(STORE_NAME, 'readwrite');
    const store = tx.objectStore(STORE_NAME);
    for (const id of expiredIds) {
      store.delete(id);
    }
    await txPromise(tx);
  }

  return {
    deletedCount: expiredIds.length,
    remainingCount: items.length - expiredIds.length
  };
}

export async function listSnips() {
  await pruneExpired();
  const items = await getAllRawSnips();
  return items.sort((a, b) => (b.createdAt || 0) - (a.createdAt || 0));
}

export async function getSnip(id) {
  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readonly');
  const store = tx.objectStore(STORE_NAME);
  const item = await reqPromise(store.get(id));
  await txPromise(tx);
  return item || null;
}

export async function addSnip({
  blob,
  thumbBlob = null,
  mimeType,
  width,
  height,
  sourceUrl = '',
  sourceTitle = '',
  ttlMinutes = null
}) {
  const settings = await getSettings();
  const createdAt = Date.now();
  const effectiveTtl = ttlMinutes !== null ? ttlMinutes : settings.ttlMinutes;

  const entry = {
    id: crypto.randomUUID(),
    blob,
    thumbBlob: thumbBlob || blob,
    mimeType: mimeType || blob.type || 'image/png',
    width: width || 0,
    height: height || 0,
    sizeBytes: blob.size || 0,
    sourceUrl,
    sourceTitle: sourceTitle || extractDomain(sourceUrl),
    domain: extractDomain(sourceUrl),
    createdAt,
    expiresAt: computeExpiresAt(createdAt, effectiveTtl),
    pinned: false
  };

  await pruneExpired();
  const existing = await getAllRawSnips();
  const projected = [...existing, entry];
  const evictIds = selectEvictionIds(projected, settings.maxItems);

  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  const store = tx.objectStore(STORE_NAME);
  store.put(entry);
  for (const evictId of evictIds) {
    store.delete(evictId);
  }
  await txPromise(tx);

  notifySnipsUpdated();
  return entry;
}

export async function togglePinSnip(id) {
  const item = await getSnip(id);
  if (!item) return null;

  const settings = await getSettings();
  const now = Date.now();
  const nextPinned = !item.pinned;

  let nextExpiresAt = item.expiresAt;
  if (!nextPinned && item.expiresAt !== null && item.expiresAt <= now) {
    nextExpiresAt = computeExpiresAt(now, Math.max(settings.ttlMinutes || 15, 15));
  }

  const updated = {
    ...item,
    pinned: nextPinned,
    expiresAt: nextExpiresAt
  };

  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  tx.objectStore(STORE_NAME).put(updated);
  await txPromise(tx);

  notifySnipsUpdated();
  return updated;
}

export async function extendSnipTtl(id, extraMinutes = 15) {
  const item = await getSnip(id);
  if (!item) return null;

  const now = Date.now();
  const base = item.expiresAt && item.expiresAt > now ? item.expiresAt : now;
  const updated = {
    ...item,
    pinned: false,
    expiresAt: base + extraMinutes * 60_000
  };

  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  tx.objectStore(STORE_NAME).put(updated);
  await txPromise(tx);

  notifySnipsUpdated();
  return updated;
}

export async function applyTtlToUnpinned(ttlMinutes) {
  const items = await getAllRawSnips();
  const now = Date.now();
  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  const store = tx.objectStore(STORE_NAME);

  for (const item of items) {
    if (!item.pinned) {
      store.put({
        ...item,
        expiresAt: computeExpiresAt(now, ttlMinutes)
      });
    }
  }
  await txPromise(tx);
  notifySnipsUpdated();
}

export async function deleteSnip(id) {
  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  tx.objectStore(STORE_NAME).delete(id);
  await txPromise(tx);
  notifySnipsUpdated();
}

export async function clearSnips({ includePinned = true } = {}) {
  const items = await getAllRawSnips();
  const db = await openDb();
  const tx = db.transaction(STORE_NAME, 'readwrite');
  const store = tx.objectStore(STORE_NAME);
  for (const item of items) {
    if (includePinned || !item.pinned) {
      store.delete(item.id);
    }
  }
  await txPromise(tx);
  notifySnipsUpdated();
}
