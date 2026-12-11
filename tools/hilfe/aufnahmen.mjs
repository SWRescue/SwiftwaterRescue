// Bildschirmfotos der Bedienungsanleitung aus dem Demo-Modus (BA-02).
// Aufruf: zuerst `npm run build` in web/, dann `node tools/hilfe/aufnahmen.mjs` (braucht Playwright mit Chromium).
// Ein kleiner Server liefert web/dist aus; die API ist nicht nötig, weil das Demo im Browser läuft.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const wurzel = fileURLToPath(new URL('../../web/dist/swiftwater-web/browser/', import.meta.url));
const ziel = fileURLToPath(new URL('../../web/public/hilfe/img/', import.meta.url));
const typen = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.md': 'text/markdown' };

const server = createServer(async (anfrage, antwort) => {
  const pfad = normalize(decodeURIComponent(new URL(anfrage.url, 'http://x').pathname)).replace(/^([/\\])+/, '');
  if (pfad.startsWith('api')) {
    antwort.writeHead(503).end();
    return;
  }
  try {
    const inhalt = await readFile(join(wurzel, pfad));
    antwort.writeHead(200, { 'content-type': typen[extname(pfad)] ?? 'application/octet-stream' }).end(inhalt);
  } catch {
    antwort.writeHead(200, { 'content-type': 'text/html' }).end(await readFile(join(wurzel, 'index.html')));
  }
});
await new Promise((ok) => server.listen(4310, ok));
const basis = 'http://localhost:4310';

const browser = await chromium.launch();
const seite = await browser.newPage({ viewport: { width: 1200, height: 800 }, deviceScaleFactor: 1, locale: 'de-CH' });
const foto = async (name) => {
  await seite.waitForTimeout(1500);
  await seite.screenshot({ path: join(ziel, name) });
  console.log('✓', name);
};

try {
  await seite.goto(`${basis}/anmelden`);
  await seite.waitForSelector('form');
  await foto('anmelden.png');

  await seite.goto(`${basis}/demo`);
  await seite.waitForURL(/demo\/einsaetze/);
  await seite.waitForSelector('[data-test=einsaetze] a');
  const schliessen = seite.locator('sw-alarm button', { hasText: 'Schliessen' });
  if (await schliessen.count()) {
    await foto('alarm.png');
    await schliessen.first().click();
  }
  await foto('einsaetze.png');

  const oeffnen = seite.locator('[data-test=einsaetze] a').first();
  if (await oeffnen.count()) {
    await oeffnen.click();
    await seite.waitForSelector('.leaflet-container');
    await seite.waitForTimeout(3000);
    await foto('lagekarte.png');
    await seite.getByRole('button', { name: /Menü/ }).first().click();
    await foto('menue.png');
  }
} finally {
  await browser.close();
  server.close();
}
