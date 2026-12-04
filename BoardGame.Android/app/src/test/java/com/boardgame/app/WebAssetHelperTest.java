package com.boardgame.app;

import java.util.Objects;

public class WebAssetHelperTest {

    private static int passed = 0;

    private static void assertEquals(Object expected, Object actual, String msg) {
        if (!Objects.equals(expected, actual)) {
            throw new AssertionError(msg + " — expected: <" + expected + ">, actual: <" + actual + ">");
        }
        passed++;
    }

    private static void assertTrue(boolean cond, String msg) {
        if (!cond) {
            throw new AssertionError(msg);
        }
        passed++;
    }

    private static void assertFalse(boolean cond, String msg) {
        if (cond) {
            throw new AssertionError(msg);
        }
        passed++;
    }

    private static void assertNull(Object actual, String msg) {
        if (actual != null) {
            throw new AssertionError(msg + " — expected null, actual: <" + actual + ">");
        }
        passed++;
    }

    public static void main(String[] args) {
        // isVirtualHost
        assertTrue(WebAssetHelper.isVirtualHost("appassets.androidplatform.net"), "Exact virtual host should match");
        assertTrue(WebAssetHelper.isVirtualHost("APPASSETS.ANDROIDPLATFORM.NET"), "Virtual host match should be case-insensitive");
        assertFalse(WebAssetHelper.isVirtualHost("example.com"), "External host should not match");
        assertFalse(WebAssetHelper.isVirtualHost(null), "Null host should not match");

        // normalizeAssetPath
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath(null), "Null path maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath(""), "Empty path maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath("/"), "Root slash maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath("///"), "Multiple slashes map to index.html");
        assertEquals("js/app.js", WebAssetHelper.normalizeAssetPath("/js/app.js"), "Leading slash stripped");
        assertEquals("css/style.css", WebAssetHelper.normalizeAssetPath("///css/style.css"), "Multiple leading slashes stripped");
        assertNull(WebAssetHelper.normalizeAssetPath("/../secret.txt"), "Dot-dot traversal rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js/../../etc/passwd"), "Nested dot-dot traversal rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js\\app.js"), "Backslash traversal rejected");

        // resolveMimeType
        assertEquals("text/html", WebAssetHelper.resolveMimeType("index.html"), ".html MIME");
        assertEquals("text/html", WebAssetHelper.resolveMimeType("PAGE.HTM"), ".htm case-insensitive MIME");
        assertEquals("application/javascript", WebAssetHelper.resolveMimeType("js/app.js"), ".js MIME");
        assertEquals("application/javascript", WebAssetHelper.resolveMimeType("js/test.mjs"), ".mjs MIME");
        assertEquals("text/css", WebAssetHelper.resolveMimeType("css/style.css"), ".css MIME");
        assertEquals("application/json", WebAssetHelper.resolveMimeType("manifest.json"), ".json MIME");
        assertEquals("image/svg+xml", WebAssetHelper.resolveMimeType("icon.svg"), ".svg MIME");
        assertEquals("image/png", WebAssetHelper.resolveMimeType("icon.png"), ".png MIME");
        assertEquals("image/jpeg", WebAssetHelper.resolveMimeType("photo.jpg"), ".jpg MIME");
        assertEquals("image/jpeg", WebAssetHelper.resolveMimeType("photo.jpeg"), ".jpeg MIME");
        assertEquals("image/x-icon", WebAssetHelper.resolveMimeType("favicon.ico"), ".ico MIME");
        assertEquals("application/octet-stream", WebAssetHelper.resolveMimeType("data.bin"), "Unknown extension fallback");
        assertEquals("application/octet-stream", WebAssetHelper.resolveMimeType(null), "Null path fallback");

        // clampVibrationMs
        assertEquals(1, WebAssetHelper.clampVibrationMs(-10), "Negative duration clamps to 1ms");
        assertEquals(1, WebAssetHelper.clampVibrationMs(0), "Zero duration clamps to 1ms");
        assertEquals(42, WebAssetHelper.clampVibrationMs(42), "In-range duration preserved");
        assertEquals(500, WebAssetHelper.clampVibrationMs(9999), "Excessive duration clamps to 500ms");

        // sanitizeServerUrl
        assertEquals("", WebAssetHelper.sanitizeServerUrl(null), "Null server URL -> empty");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("   "), "Whitespace server URL -> empty");
        assertEquals("http://192.168.1.10:5000", WebAssetHelper.sanitizeServerUrl("  http://192.168.1.10:5000/// "), "Trims whitespace and trailing slashes");

        System.out.println("WebAssetHelperTest: " + passed + " assertions passed.");
    }
}
