import * as L from 'leaflet';
import { KarteDto } from '../../core/api/generiert/models/karte-dto';

const GEWAESSER = '#1f6fd1';
const breiteAb = (z: number, ab: number, max: number) =>
  z < ab ? 0 : Math.min(max, ((z - ab + 1) * max) / 6);

/** Erlaubte Farben in Stilen und Markierungen (#rgb bis #rrggbbaa). */
export const farbeOk = (f: string | null | undefined, ersatz = '#ff4d2e') =>
  f && /^#[0-9a-f]{3,8}$/i.test(f) ? f : ersatz;

/** Maskiert Text für HTML in Leaflet-Symbolen (divIcon). */
export const esc = (s: string) =>
  s.replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!,
  );

/**
 * Grundkarte eines Anbieters (KA-13, KA-14): Rasterkacheln, innerhalb der Abdeckung, oder die eigene Vektorkarte (PMTiles)
 * über protomaps-leaflet, Gewässer kräftiger als im Stil «light». Die Bibliothek wird erst beim ersten Gebrauch geladen.
 */
export function grundkarte(k: KarteDto): L.Layer {
  const max = Number(k.maxZoom) || 19;
  const nativ = Math.min(Number(k.nativZoom) || max, max);
  const a = k.abdeckung?.map(Number);
  const grenzen = a && a.length === 4 ? L.latLngBounds([a[0], a[1]], [a[2], a[3]]) : undefined;
  const quelle = esc(k.quellenangabe);
  const attribution =
    k.quellenLink && /^https:/.test(k.quellenLink)
      ? `<a href="${esc(k.quellenLink)}" target="_blank" rel="noopener">${quelle}</a>`
      : quelle;
  if (k.art !== 'vec') {
    return L.tileLayer(k.url, {
      attribution,
      maxZoom: max,
      maxNativeZoom: nativ,
      ...(k.subdomains ? { subdomains: k.subdomains } : {}),
      ...(grenzen ? { bounds: grenzen } : {}),
    });
  }
  const gruppe = L.layerGroup();
  void vektor(k, attribution, max, nativ).then((l) => gruppe.addLayer(l));
  return gruppe;
}

async function vektor(
  k: KarteDto,
  attribution: string,
  max: number,
  nativ: number,
): Promise<L.Layer> {
  // protomaps-leaflet greift auf das globale L zu
  (globalThis as unknown as { L: typeof L }).L = L;
  const pm = await import('protomaps-leaflet');
  const layer = pm.leafletLayer({
    url: new URL(k.url, location.href).href,
    attribution,
    flavor: 'light',
    lang: 'de',
    maxDataZoom: nativ,
  }) as unknown as L.Layer & {
    paintRules: { dataLayer: string; symbolizer: unknown; filter?: unknown }[];
  };
  (layer as unknown as { options: L.GridLayerOptions }).options.maxZoom = max;
  try {
    const regeln = layer.paintRules;
    const i = regeln.findIndex((r) => r.dataLayer === 'water');
    for (const r of regeln) {
      if (r.dataLayer === 'water' && r.symbolizer instanceof pm.PolygonSymbolizer) {
        r.symbolizer = new pm.PolygonSymbolizer({ fill: '#7fb8ea' });
      }
    }
    // direkt nach der Wasserfläche, also unter Strassen und Brücken
    regeln.splice(i + 1, 0, {
      dataLayer: 'water',
      symbolizer: new pm.LineSymbolizer({
        color: GEWAESSER,
        width: (z: number, f?: { props: Record<string, unknown> }) => {
          const art = f?.props['kind'];
          return art === 'stream' || art === 'ditch' ? breiteAb(z, 12, 3) : breiteAb(z, 8, 7);
        },
      }),
      filter: (_z: number, f: { geomType: number; props: Record<string, unknown> }) =>
        f.geomType === 2 && ['river', 'canal', 'stream'].includes(String(f.props['kind'])),
    });
  } catch {
    // Stil unverändert lassen
  }
  return layer;
}
