# ADR 0029: Impressum, Lizenzen und Datenschutz

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die App braucht eine Seite «Impressum, Lizenzen & Datenschutz», die ohne Anmeldung erreichbar ist (RC-01 bis RC-06). Sie zeigt die Angaben der Organisation, die Verwendungseinschränkungen, die Lizenzen der Bibliotheken und die gerade eingeschalteten Daten und Dienste Dritter. Die Dienste hängen von Einstellungen in mehreren Modulen ab: Kartenanbieter (Lage), Gewässernetz-Quellen (Geodaten), Helikopter (Mittel) und Messwerte (Umwelt). In der PHP-Version las eine Route alle Einstellungen direkt.

## Entscheid
- **Angaben im Modul `Organisation`**: Die Tabelle `Rechtliches` hält eine Zeile je Organisation. Felder: Name, Adresse, Kontakt, Verantwortlich, Datenschutzkontakt, Hosting, Zusätze zu Impressum und Datenschutz, Logo und Änderungszeit. Leere Werte werden als `null` gespeichert, Längen und das Logo prüft die Domäne.
- **Datenquellen über den SharedKernel-Contract `IDatenquellen`**: Jedes Modul meldet seine eingeschalteten Quellen mit Bereich, Name, Quellenangabe, Link und Lizenz. `Organisation` sammelt alle Registrierungen über `IEnumerable<IDatenquellen>`. So entsteht keine Abhängigkeit von `Organisation` zu den Fachmodulen.
- **Logo als data-URL** (PNG, JPEG oder WebP, höchstens 400 000 Zeichen) bei den rechtlichen Angaben. Es erscheint in der Kopfzeile der Verwaltung und auf der Seite. Der Browser prüft vor dem Hochladen 300 KB.
- **Routen**:
  - `GET`/`PUT /api/t/{mandant}/verwaltung/rechtliches` mit dem Recht `legal`.
  - `GET /api/t/{mandant}/rechtliches` ohne Anmeldung.
  - Speichern schreibt ins Applikationslog, ohne die Inhalte.
- **Seite im Web**:
  - `/rechtliches` ohne Organisation zeigt nur die allgemeinen Teile: Einschränkungen, Bibliotheken und den Text zum Datenschutz. Die Anmeldung kennt die Organisation noch nicht.
  - `/rechtliches/{mandant}` zeigt zusätzlich die Angaben, das Logo und die Datenquellen.
  - Verlinkt ist die Seite bei der Anmeldung, im Konto und in der Fusszeile der Verwaltung.
- **Text der Datenschutzerklärung als Übersetzung**: Die Abschnitte stehen in den Wörterbüchern. Die Angaben und Zusätze der Organisation werden eingefügt.

## Folgen
- Neue Module mit Diensten Dritter registrieren eine eigene `IDatenquellen`-Implementierung.
- Links werden nur mit `http(s)` angezeigt, das Logo nur als `data:image/png|jpeg|webp`.
- Die Aufbewahrungsfristen der Anonymisierung (RC-04) werden nachgetragen, sobald die Anonymisierung umgesetzt ist (LO-07).
- Die native App und die öffentliche Ansicht zeigen Logo und Link, sobald ihre Oberflächen im neuen System stehen (RC-06).
- LiveKit und die Push-Dienste erscheinen noch nicht als Datenquellen.

## Verworfene Alternativen
- **Eine Route liest die Einstellungen aller Module**: Das verletzt die Modulgrenzen. Jede neue Quelle müsste zudem in `Organisation` nachgetragen werden.
- **Statische Seite ohne Server**: Sie kann die eingeschalteten Dienste und die Angaben der Organisation nicht zeigen.
- **Logo als Datei im Dateispeicher**: Für ein kleines Bild ist das aufwändiger als eine data-URL. Die Anmeldeseite müsste dafür zudem eine weitere anonyme Route haben.
