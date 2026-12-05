// ============================================================================
// Pure Client Routing, Offline Detection & API Response Helpers
// ============================================================================

export function isEmbeddedOfflineHost(loc = (typeof window !== 'undefined' ? window.location : null)) {
  if (!loc) return false;
  return loc.protocol === 'file:' || loc.hostname === 'appassets.androidplatform.net';
}

export function normalizeServerBase(serverUrl) {
  return (serverUrl || '').trim().replace(/\/+$/, '');
}

export function shouldForceOffline(connMode, serverUrl, loc = (typeof window !== 'undefined' ? window.location : null)) {
  if (connMode === 'offline') return true;
  if (isEmbeddedOfflineHost(loc) && !normalizeServerBase(serverUrl)) return true;
  return false;
}

export function isOfflineSession(s) {
  return Boolean(s && (s.isOffline || (s.id && String(s.id).startsWith('offline-'))));
}

export function buildApiUrl(path, serverUrl) {
  const base = normalizeServerBase(serverUrl);
  return base ? `${base}${path}` : path;
}

export function isAndroidBrowser(
  nav = (typeof navigator !== 'undefined' ? navigator : null),
  win = (typeof window !== 'undefined' ? window : null)
) {
  if (win && win.AndroidBridge && typeof win.AndroidBridge.isNativeAndroid === 'function') {
    try {
      if (win.AndroidBridge.isNativeAndroid()) return false;
    } catch (_) { }
  }
  if (!nav) return false;
  if (nav.userAgentData && typeof nav.userAgentData.platform === 'string') {
    if (nav.userAgentData.platform.toLowerCase() === 'android') return true;
  }
  return /Android/i.test(nav.userAgent || '');
}

export function formatBytes(bytes) {
  const n = Number(bytes);
  if (!Number.isFinite(n) || n < 0) return '';
  if (n < 1024) return `${n} B`;
  if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
  return `${(n / (1024 * 1024)).toFixed(1)} MB`;
}

export async function readJsonResponse(res) {
  const ct = (res.headers && res.headers.get && res.headers.get('content-type')) || '';
  const text = await res.text();
  if (!ct.includes('application/json') && text.trim().startsWith('<')) {
    throw new Error('Static host or non-API response');
  }
  try {
    return text ? JSON.parse(text) : null;
  } catch (_) {
    throw new Error('Invalid JSON response from server');
  }
}
