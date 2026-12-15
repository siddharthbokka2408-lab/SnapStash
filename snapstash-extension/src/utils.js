export const DEFAULT_SETTINGS = Object.freeze({
  ttlMinutes: 60,
  maxItems: 25,
  imageFormat: 'image/webp',
  imageQuality: 0.92,
  autoCopy: true,
  clearOnStartup: false
});

export const TTL_PRESETS = Object.freeze([
  { label: '5m', minutes: 5 },
  { label: '15m', minutes: 15 },
  { label: '30m', minutes: 30 },
  { label: '1h', minutes: 60 },
  { label: '4h', minutes: 240 },
  { label: '24h', minutes: 1440 },
  { label: 'Session', minutes: 0 }
]);

/**
 * Compute expiration epoch ms from creation timestamp and TTL in minutes.
 * Returns null for session-only items (ttlMinutes <= 0).
 */
export function computeExpiresAt(createdAt, ttlMinutes) {
  if (!Number.isFinite(ttlMinutes) || ttlMinutes <= 0) {
    return null;
  }
  return createdAt + Math.round(ttlMinutes * 60_000);
}

/**
 * Determine whether a stored screenshot entry is expired at `now`.
 * Pinned items never auto-expire by timer.
 */
export function isExpired(item, now = Date.now()) {
  if (!item || item.pinned) {
    return false;
  }
  if (item.expiresAt === null || item.expiresAt === undefined) {
    return false;
  }
  return now >= item.expiresAt;
}

/**
 * Return IDs of oldest unpinned items to evict when total count exceeds `maxItems`.
 */
export function selectEvictionIds(items, maxItems) {
  if (!Array.isArray(items) || maxItems <= 0 || items.length <= maxItems) {
    return [];
  }
  const excess = items.length - maxItems;
  const unpinnedOldestFirst = items
    .filter((item) => !item.pinned)
    .sort((a, b) => (a.createdAt || 0) - (b.createdAt || 0));

  return unpinnedOldestFirst.slice(0, excess).map((item) => item.id);
}

export function formatBytes(bytes) {
  if (!Number.isFinite(bytes) || bytes <= 0) return '0 B';
  if (bytes < 1024) return `${Math.round(bytes)} B`;
  const kb = bytes / 1024;
  if (kb < 1024) return `${Math.round(kb)} KB`;
  const mb = kb / 1024;
  return `${mb.toFixed(1)} MB`;
}

export function formatTimeLeft(item, now = Date.now()) {
  if (item.pinned) {
    return { text: 'Pinned', urgent: false, expired: false };
  }
  if (item.expiresAt === null || item.expiresAt === undefined) {
    return { text: 'Session', urgent: false, expired: false };
  }
  const diffMs = item.expiresAt - now;
  if (diffMs <= 0) {
    return { text: 'Expired', urgent: true, expired: true };
  }
  const totalSec = Math.ceil(diffMs / 1000);
  if (totalSec < 60) {
    return { text: `${totalSec}s left`, urgent: true, expired: false };
  }
  const totalMin = Math.ceil(diffMs / 60_000);
  if (totalMin < 60) {
    return { text: `${totalMin}m left`, urgent: totalMin <= 5, expired: false };
  }
  const hours = Math.floor(totalMin / 60);
  const remMin = totalMin % 60;
  if (hours < 24) {
    return {
      text: remMin > 0 ? `${hours}h ${remMin}m` : `${hours}h left`,
      urgent: false,
      expired: false
    };
  }
  const days = Math.floor(hours / 24);
  return { text: `${days}d left`, urgent: false, expired: false };
}

export function isCapturableUrl(url) {
  if (!url || typeof url !== 'string') return false;
  const blockedPrefixes = [
    'chrome://',
    'chrome-extension://',
    'edge://',
    'about:',
    'devtools://',
    'view-source:',
    'https://chrome.google.com/webstore',
    'https://chromewebstore.google.com'
  ];
  const lower = url.toLowerCase();
  return !blockedPrefixes.some((prefix) => lower.startsWith(prefix));
}

export function extractDomain(url) {
  if (!url) return 'clipboard';
  try {
    const parsed = new URL(url);
    if (parsed.protocol === 'file:') return 'local-file';
    return parsed.hostname.replace(/^www\./, '') || 'web';
  } catch {
    return 'web';
  }
}
