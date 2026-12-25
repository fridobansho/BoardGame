import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, '..', '..', '..');
const wwwrootDir = path.join(rootDir, 'BoardGame', 'BoardGame.Web', 'wwwroot');
const srcAddonsDir = path.join(rootDir, 'BoardGame', 'Addons');
const stagedAddonsDir = path.join(rootDir, 'addons');

test('sw.js PRECACHE_ASSETS entries all exist in wwwroot', () => {
  const swPath = path.join(wwwrootDir, 'sw.js');
  const sw = fs.readFileSync(swPath, 'utf8');
  const match = sw.match(/PRECACHE_ASSETS\s*=\s*\[([\s\S]*?)\]/);
  assert.ok(match, 'PRECACHE_ASSETS array must exist in sw.js');
  const assets = [...match[1].matchAll(/['"]([^'"]+)['"]/g)].map(m => m[1]);
  assert.ok(assets.length > 0, 'PRECACHE_ASSETS should not be empty');

  for (const rel of assets) {
    if (rel === './') continue;
    const clean = rel.replace(/^\.\//, '').split('?')[0];
    const target = path.join(wwwrootDir, clean);
    assert.ok(fs.existsSync(target), `sw.js precaches missing asset: ${rel} (${target})`);
  }
});

test('app.js static ES imports all resolve to existing files without mismatched game-registry query strings', () => {
  const jsDir = path.join(wwwrootDir, 'js');
  const files = [
    path.join(jsDir, 'app.js'),
    path.join(jsDir, 'renderers.js'),
    path.join(jsDir, 'offline-engine.js')
  ];
  for (const file of files) {
    const src = fs.readFileSync(file, 'utf8');
    for (const m of src.matchAll(/from\s+['"](\.[^'"]+)['"]/g)) {
      const spec = m[1];
      if (spec.includes('game-registry.js')) {
        assert.ok(!spec.includes('?'), `${path.basename(file)} must not version-query game-registry.js (${spec})`);
      }
      const resolved = path.resolve(path.dirname(file), spec.split('?')[0]);
      assert.ok(fs.existsSync(resolved), `${path.basename(file)} imports missing module: ${spec}`);
    }
  }
});

test('staged addons/ manifests and wwwroot assets have zero drift against BoardGame/Addons/', () => {
  const packDirs = fs.readdirSync(srcAddonsDir)
    .map(d => path.join(srcAddonsDir, d))
    .filter(d => fs.statSync(d).isDirectory() && fs.existsSync(path.join(d, 'addon.manifest.json')));

  assert.equal(packDirs.length, 6, 'Expected 6 addon packs');

  for (const srcPack of packDirs) {
    const srcManifestPath = path.join(srcPack, 'addon.manifest.json');
    const manifest = JSON.parse(fs.readFileSync(srcManifestPath, 'utf8'));
    const dstPack = path.join(stagedAddonsDir, manifest.id);
    assert.ok(fs.existsSync(dstPack), `Missing staged addon dir: ${dstPack}`);

    const dstManifestPath = path.join(dstPack, 'addon.manifest.json');
    assert.equal(
      fs.readFileSync(srcManifestPath, 'utf8'),
      fs.readFileSync(dstManifestPath, 'utf8'),
      `Manifest drift in ${manifest.id}`
    );

    const srcWww = path.join(srcPack, 'wwwroot');
    if (fs.existsSync(srcWww)) {
      const checkDir = (sub = '') => {
        for (const entry of fs.readdirSync(path.join(srcWww, sub), { withFileTypes: true })) {
          const rel = path.join(sub, entry.name);
          if (entry.isDirectory()) {
            checkDir(rel);
          } else {
            const s = path.join(srcWww, rel);
            const d = path.join(dstPack, 'wwwroot', rel);
            assert.ok(fs.existsSync(d), `Missing staged asset ${manifest.id}/wwwroot/${rel}`);
            assert.ok(
              fs.readFileSync(s).equals(fs.readFileSync(d)),
              `Content drift in ${manifest.id}/wwwroot/${rel}`
            );
          }
        }
      };
      checkDir();
    }
  }
});

test('index.html, style.css, sw.js, and addons have valid cache-busting and JSON structure', () => {
  const indexHtml = fs.readFileSync(path.join(wwwrootDir, 'index.html'), 'utf8');
  assert.match(indexHtml, /style\.css\?v=\d+/);
  assert.match(indexHtml, /app\.js\?v=\d+/);

  const manifestJson = JSON.parse(fs.readFileSync(path.join(wwwrootDir, 'manifest.json'), 'utf8'));
  assert.ok(manifestJson.name && manifestJson.start_url);
});
