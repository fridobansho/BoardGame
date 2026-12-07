import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { registerGamePlugin } from '../../BoardGame.Web/wwwroot/js/game-registry.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const rootDir = path.resolve(__dirname, '..', '..', '..');
const addonsDir = path.join(rootDir, 'addons');

export async function loadAllNodeAddons() {
  if (!fs.existsSync(addonsDir)) return 0;
  let loaded = 0;
  for (const entry of fs.readdirSync(addonsDir).sort()) {
    const packDir = path.join(addonsDir, entry);
    const manifestPath = path.join(packDir, 'addon.manifest.json');
    if (!fs.existsSync(manifestPath)) continue;
    const manifest = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
    if (manifest.enabledByDefault === false) continue;

    for (const relScript of (manifest.scripts || [])) {
      const fullPath = path.join(packDir, 'wwwroot', relScript);
      if (!fs.existsSync(fullPath)) continue;
      const mod = await import(pathToFileURL(fullPath).href);
      const plugin = mod?.default;
      if (plugin?.meta?.id) {
        registerGamePlugin(plugin, {
          packId: manifest.id,
          packName: manifest.name,
          isBuiltIn: false
        });
        loaded++;
      }
    }
  }
  return loaded;
}
