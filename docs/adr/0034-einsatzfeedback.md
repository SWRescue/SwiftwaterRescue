# ADR 0034: Einsatzfeedback und AAR-Arbeitsplatz

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Wer ein After Action Review erstellt, soll die Teilnehmenden eines beendeten Einsatzes um eine Rückmeldung bitten können: mit Frist, Erinnerung und eigenen Fragen. Die Antworten fliessen ins Review und ins Dokument (LO-17, LO-18). Erfasst wird das Review auf einem Arbeitsplatz mit Formular, Einsatzdaten, Feedback und Log (LO-19). Die Anonymisierung muss die Antworten erfassen (LO-20). Im PHP-System lag das in `aar.php` und `anon.php`.

## Entscheid
- **Einrichtung beim Review** (`Revieweinrichtung`, Recht `aar_cfg`): ein/aus (Vorgabe ein), Einleitung bis 1000 Zeichen, Frist 1–90 Tage (Vorgabe 7), Antworten ohne Namen, Einsatztypen mit automatischer Anforderung beim Einsatzende, bis 40 Fragen der Review-Arten ohne `img`. Fragekennungen `q<n>` werden wie die Feldkennungen fortlaufend vergeben. Vorgabe sind vier Fragen wie im PHP-System. Der Abschnitt `fb` im Dokument ist wie die anderen Abschnitte abschaltbar.
- **Anfrage je Einsatz** (`Feedbackanfrage`, eindeutig je Einsatz): Frist, Mitteilung bis 500 Zeichen, Gefragte (Konten der Teilnahmen) und Zustand. Ein erneutes Anfordern ist eine Erinnerung: Die Gefragten werden um neue Teilnehmende ergänzt, die Frist wird neu gesetzt und eine geschlossene Anfrage öffnet sich wieder. Benachrichtigt werden nur Gefragte ohne Antwort, nicht die anfordernde Person (Meldung `feedback`, mit Push). Anfordern und Abschliessen erfordern `aar`.
- **Antwort je Person** (`Feedbackantwort`): Werte je Frage, geprüft wie im Review. Unbekannte Fragen werden verworfen, eine leere Antwort ist ein Fehler (`feedback.leer`). Bis zur Frist ist die Antwort änderbar.
- **Antworten möglich**, solange die Anfrage offen und nicht abgelaufen ist, das Review nicht freigegeben, gesichert oder gesperrt ist und keine Anonymisierung die Einsatzkräfte verbirgt. «Meine Einsätze» zeigt offene Anfragen auch bei ausgeschalteter Einsicht; die Meldung des Einsatzes ist dann anonym, ausser die Einsicht ist vollständig.
- **Anonym**: Mit «Antworten ohne Namen» erscheinen die Antworten als «Rückmeldung n» nach Eingang, ausstehende Personen werden nicht genannt. Beim anonymen Dokument stehen Pseudonyme.
- **Anonymisierung**: «Freitexte entfernen» löscht die Antworten und die Mitteilung, «Teilnahmen lösen» löst Antworten und Anfrage vom Konto.
- **AAR-Arbeitsplatz** im Web: Formular links, rechts ein Seitenfenster mit den Reitern Feedback (Stand, Anfordern/Erinnern mit Frist und Mitteilung, Abschliessen, Auszählung der Auswahl- und Ja/Nein-Fragen, alle Antworten) und Einsatzlog mit Suche (`GET /verwaltung/reviews/{id}/log`). Auf schmalen Bildschirmen steht das Fenster unter dem Formular. Speichern lässt die Seite offen.
- **Routen**: `GET/POST /verwaltung/reviews/{id}/feedback`, `POST …/feedback/schliessen`, `GET …/log`, `GET /meine/einsaetze/feedback`, `PUT /meine/einsaetze/{id}/feedback`.

## Folgen
- Die AAR-Abschnitte Wasserzeiten, Checklisten und Mängel sowie Statusverlauf (PHP `wt`, `chk`, `st`) fehlen weiterhin. Sie brauchen Daten anderer Module über Contracts bzw. den Status der Einsatzkräfte (Etappe 5) und folgen mit dem Einsatzarchiv.
- Der Hinweis auf offene Anfragen in der Einsatz-App folgt mit der nativen Einsatzoberfläche; im Web erscheinen sie unter «Meine Einsätze» und als Benachrichtigung.
- Bestehende Einrichtungen erhalten bei der Migration keine Fragen; die Verwaltung ergänzt sie.
