/* Service Worker der Web-App (PW-01 bis PW-06, ADR 0019).
   - Eigene Dateien und Seiten zuerst übers Netz, ohne Verbindung aus dem Zwischenspeicher (PW-04, PW-05).
   - Lesende API-Abfragen ebenso; eine Antwort aus dem Zwischenspeicher trägt den Kopf «X-Sw-Offline» mit der
     Zeit der letzten Verbindung, damit die App den Hinweis zeigt. Beim Abmelden löscht die App diesen Speicher.
   - Web-Push über Firebase Cloud Messaging, sobald die Registrierung die öffentliche Konfiguration als Parameter
     «config» trägt; Geheimnisse gibt es hier keine. Ist die App sichtbar, zeigt Firebase keine Meldung, sondern
     reicht sie an die App weiter (keine doppelten Meldungen, PW-03). */
const DATEIEN = 'sw-dateien-v1';
const API = 'sw-api-v1';

const konfiguration = JSON.parse(new URL(self.location.href).searchParams.get('config') || 'null');
if (konfiguration) {
  importScripts('https://www.gstatic.com/firebasejs/13.4.0/firebase-app-compat.js');
  importScripts('https://www.gstatic.com/firebasejs/13.4.0/firebase-messaging-compat.js');
  firebase.initializeApp(konfiguration);
  firebase.messaging();
}

self.addEventListener('install', (ereignis) => {
  ereignis.waitUntil(
    caches
      .open(DATEIEN)
      .then((speicher) => speicher.addAll(['index.html', 'config.json']).catch(() => undefined))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (ereignis) => {
  ereignis.waitUntil(
    caches
      .keys()
      .then((namen) =>
        Promise.all(namen.filter((n) => n !== DATEIEN && n !== API).map((n) => caches.delete(n))),
      )
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('message', (ereignis) => {
  if (ereignis.data === 'abmelden') {
    ereignis.waitUntil(caches.delete(API));
  }
});

self.addEventListener('fetch', (ereignis) => {
  const anfrage = ereignis.request;
  if (anfrage.method !== 'GET') {
    return;
  }
  const adresse = new URL(anfrage.url);
  if (adresse.pathname.startsWith('/api/')) {
    // Echtzeit, Dateien und Ausgaben nicht zwischenspeichern
    if (/\/(echtzeit|datei|dateien|inhalt|pdf|export|ics|kacheln|demo)\b/.test(adresse.pathname)) {
      return;
    }
    ereignis.respondWith(netzZuerst(anfrage, API, true));
    return;
  }
  if (adresse.origin !== self.location.origin) {
    return;
  }
  if (anfrage.mode === 'navigate') {
    ereignis.respondWith(
      fetch(anfrage)
        .then((antwort) => {
          if (antwort.ok) {
            const kopie = antwort.clone();
            void caches.open(DATEIEN).then((s) => s.put('index.html', kopie));
          }
          return antwort;
        })
        .catch(() => caches.match('index.html').then((a) => a || Response.error())),
    );
    return;
  }
  ereignis.respondWith(netzZuerst(anfrage, DATEIEN, false));
});

async function netzZuerst(anfrage, name, api) {
  try {
    const antwort = await fetch(anfrage);
    if (antwort.ok && antwort.type !== 'opaque') {
      const kopie = antwort.clone();
      const speicher = await caches.open(name);
      if (api) {
        const kopf = new Headers(kopie.headers);
        kopf.set('X-Sw-Zeit', new Date().toISOString());
        const inhalt = await kopie.blob();
        await speicher.put(anfrage, new Response(inhalt, { status: kopie.status, headers: kopf }));
      } else {
        await speicher.put(anfrage, kopie);
      }
    }
    return antwort;
  } catch (fehler) {
    const gespeichert = await caches.match(anfrage, { cacheName: name });
    if (!gespeichert) {
      throw fehler;
    }
    if (!api) {
      return gespeichert;
    }
    const kopf = new Headers(gespeichert.headers);
    kopf.set('X-Sw-Offline', kopf.get('X-Sw-Zeit') || '');
    return new Response(await gespeichert.blob(), { status: gespeichert.status, headers: kopf });
  }
}

// Ein Klick auf eine Meldung öffnet den Einsatz (oder holt ein offenes Fenster nach vorne).
self.addEventListener('notificationclick', (ereignis) => {
  const daten = ereignis.notification.data?.FCM_MSG?.data || ereignis.notification.data || {};
  ereignis.notification.close();
  const ziel =
    daten.mandant && daten.einsatzId
      ? `/o/${encodeURIComponent(daten.mandant)}/einsaetze/${encodeURIComponent(daten.einsatzId)}`
      : '/';
  ereignis.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((fenster) => {
      const offen = fenster.find((f) => new URL(f.url).origin === self.location.origin);
      if (offen) {
        return offen.focus().then((f) => f.navigate(ziel));
      }
      return self.clients.openWindow(ziel);
    }),
  );
});
