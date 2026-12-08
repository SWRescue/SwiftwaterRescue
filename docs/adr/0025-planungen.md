# ADR 0025: Planungen (Übungen)

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 8b bringt vorbereitete Übungen (UE-01 bis UE-09): Die Verwaltung bereitet eine Übung mit Aufgebotsmeldung, Übungsleitung und Aufgebot vor. Die Übungsleitung startet sie und leitet ohne Teilnahme. Ein Übungsplan zeigt geplante Übungen mit Anmeldung. Die Vorlage nennt vorbereitete Übungen und geplante Einsätze gemeinsam «Planungen» (EI-33); erlaubt sind sie bei Einsatztypen mit «Planungen erlaubt».

## Entscheid
- **Eigenes Modul `Planungen`** (Schema `planungen`) mit Planungen und Anmeldungen. Es spricht mit `Einsaetze`, `Einsatzkonfiguration`, `Organisation` und `Identitaet` nur über deren Contracts.
- **Start über den neuen Vertrag `IPlanungsstart`** des Moduls `Einsaetze`. Er startet einen Einsatz des Typs (aktiv, «Planungen erlaubt»), filtert das Aufgebot auf beim Typ aufbietbare Gruppen und aktive Personen und alarmiert ohne die Übungsleitung. Das Einsatzlog nennt den Titel der Planung. Die Rechte (Person gehört zur Übungsleitung) prüft das Modul `Planungen`.
- **Übungsleitung im Einsatz**: Der Einsatz speichert die Übungsleitung und die Planung (`Uebungsleitung`, `PlanungId`). Die Übungsleitung sieht den Einsatz, hat ohne Teilnahme die Rechte der Einsatzleitung, darf Nachrichten senden und lesen und kann zusätzlich teilnehmen (UE-04).
- **Sperre und Zurücksetzen** (UE-06): Gestartete Planungen lassen sich nicht ändern, nur kopieren. Nach dem Ende lassen sie sich zurücksetzen; dabei werden die Anmeldungen gelöscht, der Einsatz mit Log bleibt. Während der Einsatz läuft, ist Löschen gesperrt.
- **Übungsplan** (UE-07) für alle Mitglieder unter `GET /planungen`, ohne Aufgebotsmeldung. Nie gestartete Einträge verschwinden 12 Stunden nach dem Ende (bzw. Beginn); gestartete bleiben, solange der Einsatz läuft.
- **Anmeldung** (UE-08) nur mit Übungsplan und Beginn, für alle oder Mitglieder gewählter Gruppen, bis zum Anmeldeschluss bzw. Start. Namen der Antworten sehen nur die Übungsleitung und Personen mit «Übungen vorbereiten»; andere sehen die Anzahl.
- **Angemeldete aufbieten** (UE-09): Die Zusagen kommen zum Aufgebot dazu. Mit «alle» heisst das: Alle dürfen sich anmelden, alarmiert werden nur die Angemeldeten.
- **Auswahl im Formular** über `GET /verwaltung/planungen/auswahl`, damit das Recht `ex_plan` ohne Rechte für Gruppen, Mitglieder oder Einsatzkonfiguration genügt.

## Folgen
- Übungselemente (UE-02, UE-03) folgen im nächsten PR auf dieser Grundlage; Aufzeichnung und öffentlicher Link, Kalender, Replay, feste Standorte je Planung (MB-04), gemeinsame Übungen (PO-10) und die native App folgen später. Offen siehe [etappe-8.md](../etappen/etappe-8.md) und [PARITAET.md](../PARITAET.md).

## Verworfene Alternativen
- **Planungen im Modul `Einsaetze`**: Planungen haben einen eigenen Lebenszyklus vor dem Einsatz (Plan, Anmeldung, Kopien); das Einsatzmodul bekommt nur die zwei Felder und den Startvertrag.
- **Übungsleitung als Teilnahme mit Spezialrolle**: widerspricht UE-04 (Rechte ohne Teilnahme, kein Alarm) und würde Teilnehmerlisten verfälschen.
