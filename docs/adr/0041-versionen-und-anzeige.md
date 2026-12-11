# ADR 0041: Versionen, Release und Anzeigemodi

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die PHP-Version hatte eine gemeinsame Versionsnummer, einen Release-Workflow, «Was ist neu», den Hinweis auf eine neuere Fassung und je Gerät einen Nachtmodus, einen Handschuhmodus und das Wachhalten des Bildschirms (VS-01 bis VS-11, FS-04 bis FS-10). Etappe 11a überträgt das auf ASP.NET Core, Angular und Flutter.

## Entscheid
- **Eine Versionsnummer**: Die Datei `VERSION` im Wurzelordner ist die einzige Quelle. `Directory.Build.props` liest sie für alle .NET-Projekte, `mobile.yml` setzt sie als `--build-name`, das IIS-Paket und das CI-Paket übernehmen sie. Die Build-Nummer der App ist `github.run_number` und ist für Android und iOS gleich (VS-10).
- **Release** nur über den Workflow «Release» (`release.yml`, nur auf `main`): `tools/release/release.py` erhöht die Nummer (Patch, Minor oder Major) und stellt die Betreffzeilen der Commits seit dem letzten Tag als Eintrag zuoberst in `web/public/aenderungen.json`. Danach folgen Commit, Tag `vX.Y.Z`, GitHub-Release mit diesen Punkten und der Start der App-Pipeline auf dem Tag (VS-02).
- **Stand zwischen Releases** (VS-03): Das Deployment setzt `SourceRevisionId` auf `<Commits seit dem letzten Tag>.<Commit>`, also `1.2.3+4.abcdef0`. Die Systeminfo gibt den Stand (`Build · Umgebung`) nur angemeldet und nur ausserhalb der Produktion zurück.
- **Öffentliche Systeminfo** (VS-04, VS-11): Ohne Anmeldung kommen nur die Version ohne Zusatz und eine `Kennung`. Die Kennung sind die ersten 8 Bytes des SHA-256 über Build und Zeitpunkt der ausgelieferten Assembly. Sie wechselt mit jedem Deployment und lässt keinen Schluss auf den Commit zu. Die frühere Angabe `Umgebung` entfällt in der öffentlichen Antwort.
- **Neue Version im Browser** (VS-06): `VersionService` fragt die Systeminfo alle 5 Minuten und beim Zurückkehren auf die Seite ab. Weicht die Kennung von der beim Laden ab, erscheint «Neue Version verfügbar» mit «Neu laden».
- **Was ist neu** (VS-05): Die Web-App liest `aenderungen.json`. Sie zeigt die Einträge, die neuer sind als die zuletzt gesehene Version (localStorage `sw.version.gesehen`), einmal an. Beim ersten Besuch erscheint nichts. Über die Versionszeile lassen sich alle Einträge anzeigen.
- **Versionswechsel im Log** (VS-09): Der Mandant speichert `LetzteVersion`. Die Fälligkeit `Versionswechsel` vergleicht sie je Mandant mit der laufenden Version und schreibt bei einem Wechsel «Version a → b» ins Applikationslog. Beim ersten Lauf wird nur gespeichert.
- **Versionen der Geräte** (VS-07): `GET /api/t/{mandant}/versionen` (Recht `versions`) listet die offenen Sitzungen der Personen mit Art, Gerät und gemeldeter App-Version. Die Verwaltung zeigt die Anzahl Geräte je Version.
- **Anzeigemodi je Gerät** (FS-06 bis FS-08), im localStorage und nicht im Konto, weil sie vom Gerät und der Umgebung abhängen:
  - **Nacht (rot)**: `data-theme="night"`. Ein Pseudo-Element über der ganzen Seite entsättigt alles (`backdrop-filter: grayscale`) und färbt es mit `mix-blend-mode: multiply` rot, auch die Karte. Die Kacheln der Karte werden zusätzlich gedimmt.
  - **Nacht automatisch**: Nacht, solange die Sonne am Ort des Einsatzes (PLS, sonst Standort des Geräts) unter dem Horizont steht. Gerechnet wird mit der NOAA-Formel, minütlich geprüft.
  - **Handschuhmodus**: `data-glove` vergrössert Knöpfe, Felder, Kontrollkästchen und Kartenknöpfe (Mindesthöhe 3,2 rem, grössere Schrift).
  - **Wachhalten**: Screen Wake Lock auf der Lagekarte, solange die Seite sichtbar und die Einstellung an ist; ohne Unterstützung zeigt das Profil einen Hinweis.
- **Bedienungsanleitung** (BA-01 bis BA-04, ML-07, ab 11b): Die Kapitel liegen als Markdown unter `hilfe/<sprache>/` im Webroot. Ein eigener, kleiner Renderer (`shared/markdown`) ersetzt eine Bibliothek: Er maskiert zuerst alles und erlaubt danach nur einen festen Umfang. Links gehen nur auf `https:` oder Anker, Bilder nur auf relative Dateien ohne `..`. Eingeschleustes HTML ist so ausgeschlossen, ohne Sanitizer. Die Seite ist ohne Anmeldung erreichbar. IIS und Static Web Apps liefern `.md` als `text/markdown` aus. Bildschirmfotos entstehen mit Playwright aus dem Demo-Modus (`tools/hilfe/aufnahmen.mjs`) und brauchen keinen Server.

## Folgen
- Die native App übernimmt Nachtmodus, Handschuhmodus, Wachhalten, «Was ist neu» und die Mindestversion mit dem Teil «Native App» von Etappe 11 (FS-09, VS-05, VS-08).
- Grosse Kacheln für SOS, Wasserzeit und Nachricht im Handschuhmodus bleiben wie in der PHP-Version offen (FS-10).
