import { StatusImEinsatzDto } from '../../core/api/generiert/models/status-im-einsatz-dto';
import { FesteStandorteDto } from '../../core/api/generiert/models/feste-standorte-dto';
import { KarteDto } from '../../core/api/generiert/models/karte-dto';
import { OptionImEinsatzDto } from '../../core/api/generiert/models/option-im-einsatz-dto';
import { RolleImEinsatzDto } from '../../core/api/generiert/models/rolle-im-einsatz-dto';
import { LL } from '../lage/geo';

/** Funktionen der Einsatz-App, die das Demo nachbildet (DM-06: ohne öffentliche Ansicht, Funk, Fotos usw.). */
export const DEMO_FUNKTIONEN = ['area', 'res', 'msg', 'poi', 'ext', 'rd', 'place', 'nav', 'status'];

/** Statusliste der Demo (Vorgabe des Servers, ST-01). */
export const DEMO_STATUS: StatusImEinsatzDto[] = [
  { code: 'travel', name: 'Unterwegs', farbe: '#1d7fd1', verfuegbar: false, system: true },
  { code: 'base', name: 'Am Stützpunkt', farbe: '#6c757d', verfuegbar: false, system: true },
  { code: 'site', name: 'Vor Ort', farbe: '#2a9d5c', verfuegbar: true, system: true },
  { code: 'task', name: 'Im Auftrag', farbe: '#e6a100', verfuegbar: false, system: true },
  { code: 'water', name: 'Im Wasser', farbe: '#0077b6', verfuegbar: false, system: true },
  { code: 'pause', name: 'Pause', farbe: '#9c6644', verfuegbar: false, system: true },
  { code: 'relieved', name: 'Abgelöst', farbe: '#495057', verfuegbar: false, system: true },
  { code: 'nopos', name: 'Kein Standort', farbe: '#adb5bd', verfuegbar: false, system: true },
];

export const TYP_ID = 'demo-typ-wasser';
export const TYP_UEBUNG_ID = 'demo-typ-uebung';

export const OPTIONEN: OptionImEinsatzDto[] = [
  {
    id: 'demo-opt-ort',
    name: 'Direkt zum Einsatzort',
    aktiv: true,
    leitungsrechte: false,
    standortTeilen: true,
    zaehlt: true,
  },
  {
    id: 'demo-opt-depot',
    name: 'Ins Depot',
    aktiv: true,
    leitungsrechte: false,
    standortTeilen: true,
    zaehlt: true,
  },
  {
    id: 'demo-opt-leitung',
    name: 'Koordination',
    aktiv: true,
    leitungsrechte: true,
    standortTeilen: false,
    zaehlt: true,
  },
];

export const ROLLEN: RolleImEinsatzDto[] = [
  {
    id: 'demo-rolle-el',
    name: 'Einsatzleitung',
    farbe: '#c0392b',
    aktiv: true,
    leitung: true,
    posten: false,
  },
  {
    id: 'demo-rolle-posten',
    name: 'Posten',
    farbe: '#e1a500',
    aktiv: true,
    leitung: false,
    posten: true,
  },
  {
    id: 'demo-rolle-wasser',
    name: 'Retter Wasser',
    farbe: '#1f6fd1',
    aktiv: true,
    leitung: false,
    posten: false,
  },
  {
    id: 'demo-rolle-san',
    name: 'Sanität',
    farbe: '#1e9e4a',
    aktiv: true,
    leitung: false,
    posten: false,
  },
];

/** Simulierte Einsatzkräfte (fiktiv). */
export const PERSONEN = [
  { id: 'demo-p-1', name: 'Beat Keller' },
  { id: 'demo-p-2', name: 'Carla Rossi' },
  { id: 'demo-p-3', name: 'David Frei' },
  { id: 'demo-p-4', name: 'Eva Brunner' },
  { id: 'demo-p-5', name: 'Fabio Meier' },
];

/** Beispieleinsatz an der Reuss in Luzern (DM-04). */
export const BEISPIEL = {
  meldung: 'Person in der Reuss, Höhe Spreuerbrücke',
  pls: { lat: 47.0527, lon: 8.3049 } as LL,
  depot: { lat: 47.0447, lon: 8.3129 } as LL,
  fundort: { lat: 47.0573, lon: 8.2957 } as LL,
  posten: { lat: 47.0602, lon: 8.2913 } as LL,
  ufer: { lat: 47.0546, lon: 8.3003 } as LL,
  fliess: 1.6,
};

export const KARTEN: KarteDto[] = [
  {
    schluessel: 'swisstopo_sat',
    name: 'swisstopo Luftbild',
    art: 'sat',
    url: 'https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.swissimage/default/current/3857/{z}/{x}/{y}.jpeg',
    subdomains: null,
    maxZoom: 20,
    nativZoom: 19,
    abdeckung: null,
    quellenangabe: '© swisstopo',
    quellenLink: 'https://www.swisstopo.admin.ch',
  },
  {
    schluessel: 'swisstopo_lk',
    name: 'swisstopo Landeskarte',
    art: 'topo',
    url: 'https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.pixelkarte-farbe/default/current/3857/{z}/{x}/{y}.jpeg',
    subdomains: null,
    maxZoom: 19,
    nativZoom: 18,
    abdeckung: null,
    quellenangabe: '© swisstopo',
    quellenLink: 'https://www.swisstopo.admin.ch',
  },
];

export function standorte(beispiel: boolean): FesteStandorteDto {
  if (!beispiel) {
    return { kategorien: [], eigenschaften: [], standorte: [] };
  }
  const punkt = (
    id: string,
    name: string,
    kuerzel: string,
    p: LL,
    kategorieId: string,
    farbe: string,
  ) => ({
    id,
    name,
    kuerzel,
    beschreibung: null,
    aktiv: true,
    breite: p.lat,
    laenge: p.lon,
    form: 'Punkt' as const,
    punkte: [[p.lat, p.lon]],
    farbe,
    kategorieId,
    eigenschaften: [],
    navigation: [],
    quelle: null,
    sortierung: null,
  });
  return {
    kategorien: [
      { id: 'demo-kat-depot', name: 'Depots', eingeblendet: true, sortierung: 1 },
      { id: 'demo-kat-wasser', name: 'Einwasserstellen', eingeblendet: true, sortierung: 2 },
    ],
    eigenschaften: [],
    standorte: [
      punkt(
        'demo-st-depot',
        'Depot Wasserrettung (Demo)',
        'DEP',
        BEISPIEL.depot,
        'demo-kat-depot',
        '#1f6fd1',
      ),
      punkt(
        'demo-st-ein1',
        'Einwasserstelle Geissmatt',
        'EW1',
        { lat: 47.0569, lon: 8.2972 },
        'demo-kat-wasser',
        '#16a085',
      ),
      punkt(
        'demo-st-ein2',
        'Einwasserstelle Reusszopf',
        'EW2',
        { lat: 47.0651, lon: 8.2841 },
        'demo-kat-wasser',
        '#16a085',
      ),
    ],
  };
}
