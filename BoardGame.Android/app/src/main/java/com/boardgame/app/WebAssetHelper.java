package com.boardgame.app;

import java.util.Locale;

/**
 * Pure JVM-testable helpers for Android WebView asset resolution, security checks, and bridge sanitization.
 */
public final class WebAssetHelper {

    public static final String VIRTUAL_HOST = "appassets.androidplatform.net";
    public static final int MIN_VIBRATION_MS = 1;
    public static final int MAX_VIBRATION_MS = 500;

    private WebAssetHelper() {}

    public static boolean isVirtualHost(String host) {
        return host != null && VIRTUAL_HOST.equalsIgnoreCase(host);
    }

    /**
     * Normalizes a request path to a relative path under assets/www/.
     * Returns null if the path is unsafe (e.g., contains traversal segments or backslashes).
     */
    public static String normalizeAssetPath(String rawPath) {
        if (rawPath == null || rawPath.isEmpty() || "/".equals(rawPath)) {
            return "index.html";
        }
        String path = rawPath;
        while (path.startsWith("/")) {
            path = path.substring(1);
        }
        if (path.isEmpty()) {
            return "index.html";
        }
        if (path.contains("..") || path.contains("\\")) {
            return null;
        }
        return path;
    }

    public static String resolveMimeType(String path) {
        if (path == null) return "application/octet-stream";
        String lower = path.toLowerCase(Locale.ROOT);
        if (lower.endsWith(".html") || lower.endsWith(".htm")) return "text/html";
        if (lower.endsWith(".js") || lower.endsWith(".mjs")) return "application/javascript";
        if (lower.endsWith(".css")) return "text/css";
        if (lower.endsWith(".json")) return "application/json";
        if (lower.endsWith(".svg")) return "image/svg+xml";
        if (lower.endsWith(".png")) return "image/png";
        if (lower.endsWith(".jpg") || lower.endsWith(".jpeg")) return "image/jpeg";
        if (lower.endsWith(".ico")) return "image/x-icon";
        return "application/octet-stream";
    }

    public static int clampVibrationMs(int durationMs) {
        return Math.max(MIN_VIBRATION_MS, Math.min(MAX_VIBRATION_MS, durationMs));
    }

    public static String sanitizeServerUrl(String url) {
        if (url == null) return "";
        String clean = url.trim();
        while (clean.endsWith("/")) {
            clean = clean.substring(0, clean.length() - 1);
        }
        return clean;
    }
}
