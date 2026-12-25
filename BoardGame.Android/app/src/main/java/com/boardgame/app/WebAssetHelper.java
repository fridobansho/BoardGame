package com.boardgame.app;

import java.net.URI;
import java.net.URISyntaxException;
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

    private static boolean hasControlChar(String value) {
        for (int i = 0; i < value.length(); i++) {
            char ch = value.charAt(i);
            if (ch < 0x20 || ch == 0x7f) {
                return true;
            }
        }
        return false;
    }

    /**
     * Normalizes a request path to a relative path under assets/www/.
     * Returns null if the path is unsafe (e.g., contains traversal segments, backslashes, or control characters).
     */
    public static String normalizeAssetPath(String rawPath) {
        if (rawPath == null || rawPath.isEmpty() || "/".equals(rawPath)) {
            return "index.html";
        }
        if (hasControlChar(rawPath)) {
            return null;
        }
        String path = rawPath;
        int qIdx = path.indexOf('?');
        if (qIdx >= 0) {
            path = path.substring(0, qIdx);
        }
        int fIdx = path.indexOf('#');
        if (fIdx >= 0) {
            path = path.substring(0, fIdx);
        }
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
        if (lower.endsWith(".webmanifest")) return "application/manifest+json";
        if (lower.endsWith(".svg")) return "image/svg+xml";
        if (lower.endsWith(".png")) return "image/png";
        if (lower.endsWith(".jpg") || lower.endsWith(".jpeg")) return "image/jpeg";
        if (lower.endsWith(".webp")) return "image/webp";
        if (lower.endsWith(".gif")) return "image/gif";
        if (lower.endsWith(".ico")) return "image/x-icon";
        if (lower.endsWith(".woff")) return "font/woff";
        if (lower.endsWith(".woff2")) return "font/woff2";
        if (lower.endsWith(".wasm")) return "application/wasm";
        if (lower.endsWith(".mp3")) return "audio/mpeg";
        if (lower.endsWith(".wav")) return "audio/wav";
        if (lower.endsWith(".ogg")) return "audio/ogg";
        if (lower.endsWith(".txt")) return "text/plain";
        if (lower.endsWith(".map")) return "application/json";
        return "application/octet-stream";
    }

    public static boolean isTextMimeType(String mimeType) {
        if (mimeType == null) return false;
        String lower = mimeType.toLowerCase(Locale.ROOT);
        return lower.startsWith("text/")
            || "application/javascript".equals(lower)
            || "application/json".equals(lower)
            || "application/manifest+json".equals(lower)
            || "image/svg+xml".equals(lower);
    }

    public static int clampVibrationMs(int durationMs) {
        return Math.max(MIN_VIBRATION_MS, Math.min(MAX_VIBRATION_MS, durationMs));
    }

    public static String sanitizeServerUrl(String url) {
        if (url == null) return "";
        String clean = url.trim();
        if (clean.isEmpty() || hasControlChar(clean)) {
            return "";
        }
        for (int i = 0; i < clean.length(); i++) {
            if (Character.isWhitespace(clean.charAt(i))) {
                return "";
            }
        }
        try {
            URI parsed = new URI(clean);
            String scheme = parsed.getScheme();
            String host = parsed.getHost();
            if (scheme == null || host == null || host.isEmpty()) {
                return "";
            }
            String lowerScheme = scheme.toLowerCase(Locale.ROOT);
            if (!"http".equals(lowerScheme) && !"https".equals(lowerScheme)) {
                return "";
            }
        } catch (URISyntaxException e) {
            return "";
        }
        while (clean.endsWith("/")) {
            clean = clean.substring(0, clean.length() - 1);
        }
        return clean;
    }
}
