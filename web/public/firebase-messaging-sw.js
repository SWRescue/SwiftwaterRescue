/* Service Worker für Web-Push über Firebase Cloud Messaging (ADR 0019). Die öffentliche Firebase-Konfiguration
   kommt als Parameter «config» aus der Registrierung; Geheimnisse gibt es hier keine. */
importScripts('https://www.gstatic.com/firebasejs/13.4.0/firebase-app-compat.js');
importScripts('https://www.gstatic.com/firebasejs/13.4.0/firebase-messaging-compat.js');

const konfiguration = JSON.parse(new URL(self.location.href).searchParams.get('config') || '{}');
firebase.initializeApp(konfiguration);
const messaging = firebase.messaging();

// Mit «notification» im Inhalt zeigt Firebase die Meldung selbst; ein Klick öffnet den Einsatz.
self.addEventListener('notificationclick', (ereignis) => {
  const daten = ereignis.notification.data?.FCM_MSG?.data || {};
  ereignis.notification.close();
  const ziel =
    daten.mandant && daten.einsatzId
      ? `/o/${encodeURIComponent(daten.mandant)}/einsaetze/${encodeURIComponent(daten.einsatzId)}`
      : '/';
  ereignis.waitUntil(self.clients.openWindow(ziel));
});

void messaging;
