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
        assertFalse(WebAssetHelper.isVirtualHost("appassets.androidplatform.net.evil.com"), "Spoofed suffix host rejected");
        assertFalse(WebAssetHelper.isVirtualHost("evil.appassets.androidplatform.net"), "Spoofed subdomain rejected");
        assertFalse(WebAssetHelper.isVirtualHost("example.com"), "External host should not match");
        assertFalse(WebAssetHelper.isVirtualHost(null), "Null host should not match");

        // normalizeAssetPath
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath(null), "Null path maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath(""), "Empty path maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath("/"), "Root slash maps to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath("///"), "Multiple slashes map to index.html");
        assertEquals("index.html", WebAssetHelper.normalizeAssetPath("/?v=123"), "Root with query string maps to index.html");
        assertEquals("js/app.js", WebAssetHelper.normalizeAssetPath("/js/app.js"), "Leading slash stripped");
        assertEquals("js/app.js", WebAssetHelper.normalizeAssetPath("/js/app.js?v=45#top"), "Query and fragment stripped");
        assertEquals("css/style.css", WebAssetHelper.normalizeAssetPath("///css/style.css"), "Multiple leading slashes stripped");
        assertNull(WebAssetHelper.normalizeAssetPath("/../secret.txt"), "Dot-dot traversal rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js/../../etc/passwd"), "Nested dot-dot traversal rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js\\app.js"), "Backslash traversal rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js/app.js\0.png"), "Null byte rejected");
        assertNull(WebAssetHelper.normalizeAssetPath("/js/app\n.js"), "Control char newline rejected");

        // resolveMimeType & isTextMimeType
        assertEquals("text/html", WebAssetHelper.resolveMimeType("index.html"), ".html MIME");
        assertEquals("text/html", WebAssetHelper.resolveMimeType("PAGE.HTM"), ".htm case-insensitive MIME");
        assertEquals("application/javascript", WebAssetHelper.resolveMimeType("js/app.js"), ".js MIME");
        assertEquals("application/javascript", WebAssetHelper.resolveMimeType("js/test.mjs"), ".mjs MIME");
        assertEquals("text/css", WebAssetHelper.resolveMimeType("css/style.css"), ".css MIME");
        assertEquals("application/json", WebAssetHelper.resolveMimeType("manifest.json"), ".json MIME");
        assertEquals("application/manifest+json", WebAssetHelper.resolveMimeType("app.webmanifest"), ".webmanifest MIME");
        assertEquals("image/svg+xml", WebAssetHelper.resolveMimeType("icon.svg"), ".svg MIME");
        assertEquals("image/png", WebAssetHelper.resolveMimeType("icon.png"), ".png MIME");
        assertEquals("image/jpeg", WebAssetHelper.resolveMimeType("photo.jpg"), ".jpg MIME");
        assertEquals("image/jpeg", WebAssetHelper.resolveMimeType("photo.jpeg"), ".jpeg MIME");
        assertEquals("image/webp", WebAssetHelper.resolveMimeType("photo.webp"), ".webp MIME");
        assertEquals("image/gif", WebAssetHelper.resolveMimeType("anim.gif"), ".gif MIME");
        assertEquals("image/x-icon", WebAssetHelper.resolveMimeType("favicon.ico"), ".ico MIME");
        assertEquals("font/woff", WebAssetHelper.resolveMimeType("font.woff"), ".woff MIME");
        assertEquals("font/woff2", WebAssetHelper.resolveMimeType("font.woff2"), ".woff2 MIME");
        assertEquals("application/wasm", WebAssetHelper.resolveMimeType("mod.wasm"), ".wasm MIME");
        assertEquals("audio/mpeg", WebAssetHelper.resolveMimeType("sfx.mp3"), ".mp3 MIME");
        assertEquals("audio/wav", WebAssetHelper.resolveMimeType("sfx.wav"), ".wav MIME");
        assertEquals("audio/ogg", WebAssetHelper.resolveMimeType("sfx.ogg"), ".ogg MIME");
        assertEquals("text/plain", WebAssetHelper.resolveMimeType("robots.txt"), ".txt MIME");
        assertEquals("application/json", WebAssetHelper.resolveMimeType("app.js.map"), ".map MIME");
        assertEquals("application/octet-stream", WebAssetHelper.resolveMimeType("data.bin"), "Unknown extension fallback");
        assertEquals("application/octet-stream", WebAssetHelper.resolveMimeType(null), "Null path fallback");
        assertTrue(WebAssetHelper.isTextMimeType("text/html"), "text/html is text");
        assertTrue(WebAssetHelper.isTextMimeType("application/javascript"), "application/javascript is text");
        assertTrue(WebAssetHelper.isTextMimeType("application/json"), "application/json is text");
        assertTrue(WebAssetHelper.isTextMimeType("application/manifest+json"), "webmanifest is text");
        assertTrue(WebAssetHelper.isTextMimeType("image/svg+xml"), "svg is text");
        assertFalse(WebAssetHelper.isTextMimeType("image/png"), "png is binary");
        assertFalse(WebAssetHelper.isTextMimeType("application/wasm"), "wasm is binary");
        assertFalse(WebAssetHelper.isTextMimeType("font/woff2"), "woff2 is binary");
        assertFalse(WebAssetHelper.isTextMimeType(null), "null mime is binary");

        // clampVibrationMs
        assertEquals(1, WebAssetHelper.clampVibrationMs(Integer.MIN_VALUE), "MIN_VALUE clamps to 1ms");
        assertEquals(1, WebAssetHelper.clampVibrationMs(-10), "Negative duration clamps to 1ms");
        assertEquals(1, WebAssetHelper.clampVibrationMs(0), "Zero duration clamps to 1ms");
        assertEquals(1, WebAssetHelper.clampVibrationMs(1), "Lower boundary 1ms preserved");
        assertEquals(42, WebAssetHelper.clampVibrationMs(42), "In-range duration preserved");
        assertEquals(500, WebAssetHelper.clampVibrationMs(500), "Upper boundary 500ms preserved");
        assertEquals(500, WebAssetHelper.clampVibrationMs(9999), "Excessive duration clamps to 500ms");
        assertEquals(500, WebAssetHelper.clampVibrationMs(Integer.MAX_VALUE), "MAX_VALUE clamps to 500ms");

        // sanitizeServerUrl
        assertEquals("", WebAssetHelper.sanitizeServerUrl(null), "Null server URL -> empty");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("   "), "Whitespace server URL -> empty");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("javascript:alert(1)"), "javascript: scheme rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("file:///etc/passwd"), "file: scheme rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("data:text/html,hi"), "data: scheme rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("ftp://192.168.1.10"), "ftp: scheme rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("http://"), "Empty host http:// rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("https:///"), "Empty host https:/// rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("http://bad host:5000"), "Internal whitespace rejected");
        assertEquals("", WebAssetHelper.sanitizeServerUrl("http://192.168.1.10:5000\r\nX-Inject: 1"), "CRLF rejected");
        assertEquals("http://192.168.1.10:5000", WebAssetHelper.sanitizeServerUrl("  http://192.168.1.10:5000/// "), "Trims whitespace and trailing slashes");
        assertEquals("https://boardgame.example.com:8443", WebAssetHelper.sanitizeServerUrl("https://boardgame.example.com:8443/"), "Valid https URL preserved");
        assertEquals("http://[::1]:5000", WebAssetHelper.sanitizeServerUrl("http://[::1]:5000/"), "Valid IPv6 URL preserved");

        System.out.println("WebAssetHelperTest: " + passed + " assertions passed.");
    }
}
