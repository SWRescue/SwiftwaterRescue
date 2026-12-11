/** Kapitel und Anker der Anleitung passend zur aktuellen Adresse (kontextbezogene Links, BA-03). */
export function hilfeZiel(url: string): { kapitel: string; anker?: string } {
  const pfad = url.split(/[?#]/)[0];
  if (/^\/(o\/[^/]+|demo)\/einsaetze\/[^/]+/.test(pfad)) {
    return { kapitel: 'einsatz' };
  }
  if (/^\/(o\/[^/]+|demo)\/einsaetze\/?$/.test(pfad)) {
    return { kapitel: 'alarm' };
  }
  const bereich = /^\/o\/[^/]+\/([^/]+)/.exec(pfad)?.[1];
  if (bereich === 'meine-einsaetze' || bereich === 'statistik') {
    return { kapitel: 'auswertung', anker: bereich };
  }
  if (bereich === 'dokumente' || bereich === 'kalender') {
    return { kapitel: 'start', anker: bereich };
  }
  if (bereich) {
    return { kapitel: 'verwaltung', anker: bereich };
  }
  if (/^\/o\/[^/]+\/?$/.test(pfad)) {
    return { kapitel: 'start', anker: 'uebersicht' };
  }
  if (pfad.startsWith('/konto')) {
    return { kapitel: 'profil' };
  }
  return { kapitel: 'start' };
}
