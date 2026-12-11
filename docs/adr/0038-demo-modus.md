# ADR 0038: Demo-Modus

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Einsatzkräfte sollen die Einsatz-App ausprobieren können, ohne dass jemand alarmiert wird oder etwas in echten Einsätzen, Logs oder Statistiken erscheint (DM-01 bis DM-08). Im PHP ersetzt `demo.js` die API-Aufrufe der Einsatz-App durch einen Zustand im Browser. Die neue Web-App spricht die API nur über den generierten Client an.

## Entscheid
- **Demo-Server im Browser**: Ein HTTP-Interceptor (`demoInterceptor`, `core/demo`) fängt alle Anfragen an die Organisation `_demo` ab und beantwortet sie aus dem `DemoServer` (`features/demo`). Echte Kennungen beginnen nie mit einem Unterstrich; eine Verwechslung mit einer echten Organisation ist damit ausgeschlossen.
  - Während das Demo läuft, beantwortet er auch `konto/rechte` und, ohne Anmeldung, die Geodaten. Das Gewässernetz kommt dann als «Ausstehend» mit Overpass-Abfrage zurück, und das Gerät fragt Overpass direkt. Angemeldet geht das Gewässernetz wie in der echten App über den Server (DM-03).
  - Unbekannte Routen ergeben 404 mit `demo.nicht_verfuegbar`.
  - Die Einsatz-App (Einsatzliste, Lagekarte) läuft unverändert unter `/demo`; der Rahmen stellt den `OrganisationKontext` mit `_demo` bereit.
- **Stand**: Der ganze Demo-Stand liegt im `sessionStorage` (`sw-demo`). Er bleibt beim Neuladen erhalten und endet mit dem Tab. Die echte Anmeldung bleibt unberührt; angemeldet tritt man mit dem eigenen Namen auf (nur gelesen).
- **Beispiel und Simulation**: Mit Beispieldaten läuft ein Einsatz an der Reuss in Luzern mit PLS, Rettling, Polizei als externer Kraft, Markierung und festen Standorten. Alle drei Sekunden (nur bei sichtbarer Seite) bewegt die Simulation Personen, lässt weitere annehmen, Rollen setzen, Markierungen und Nachrichten schreiben, den Rettling finden und retten. Ein Rettungshelikopter kreist über dem PLS. In einem selbst gestarteten Einsatz nehmen drei Personen an und fahren zum PLS. Auf eigene Nachrichten antwortet eine Person.
- **Rechte**: Der Schalter «Rechte der Einsatzleitung» bestimmt allein, ob man Einsätze starten und Leitungsfunktionen nutzen darf (DM-06). Funktionen im Demo: Suchgebiet, Mittel, Nachrichten, Markierungen, Externe, Rettlinge, feste Standorte, Navigation; Push, Übungspläne, öffentliche Ansicht, Verwaltung und «Meine Einsätze» gibt es im Demo nicht.
- **Kennzeichnung**: Eine «DEMO»-Marke oben rechts klappt die Schalter auf (Simulation, Leitungsrechte, Neustart mit oder ohne Beispiel, Beenden). Meldungen des Geräts beginnen mit «DEMO –», der Alarm des Beispiels hat die Stufe «Hoch» (DM-07).

## Folgen
- Neue Routen der Einsatz-App brauchen eine Antwort im `DemoServer`, sonst zeigt das Demo «Im Demo-Modus nicht verfügbar». Die Spec-Tests decken die wichtigsten Abläufe ab.
- Offen: Vorgaben der Organisation beim Start «ohne Daten» (DM-08), Messstationen und Fahrzeuge im Beispiel (DM-04) sowie das Demo in der nativen App (DM-02).
