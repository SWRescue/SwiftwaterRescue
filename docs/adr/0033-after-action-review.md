# ADR 0033: After Action Review

Status: vorgeschlagen (09.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Nach einem Einsatz erfasst die Organisation ein After Action Review (AAR) mit frei eingerichteten Fragen, Bildern und Angaben aus dem Einsatz. Es wird freigegeben und als Word oder PDF verteilt, auch an Einsatzkräfte unter «Meine Einsätze» (LO-12 bis LO-14). Vor der Anonymisierung ist ein freigegebenes Review als PDF zu sichern (LO-11); danach ist ein nicht freigegebenes Review nicht mehr möglich (LO-15). Im PHP-System erzeugte der Browser die Dokumente (JSZip, jsPDF).

## Entscheid
- **Dokumente auf dem Server** (`IDokumentSchreiber` im SharedKernel, Namensraum `Swiftwater.SharedKernel.Druck`): ein schlichtes Modell aus Überschriften, Absätzen, Tabellen und Bildern; PDF mit PdfPig und der eingebetteten Schrift Liberation Sans, Word als selbst geschriebenes OOXML (ohne zusätzliche Bibliothek). Texte kommen über `ITexte` aus denselben Wörterbüchern wie das Web (`web/public/i18n/*.json`, als Ressource eingebettet), Sprache wählbar (de, en, fr, it). Der Server braucht so dieselben Dokumente für Download, Sicherung und später das Archiv.
- **Einrichtung** je Organisation (`Revieweinrichtung`, Recht `aar_cfg`): Titel, Organisation, Logo (PNG oder JPEG als Data-URL), bis 80 Felder der Arten `head`, `text`, `area`, `date`, `time`, `number`, `select`, `check`, `img`, Abschnitte aus dem Einsatz (`inc`, `people`, `res`, `ext`, `log`) und erlaubte Dokumente je Zustand (`docx`/`pdf` × `wip`/`rel`/`nr`). Feldkennungen `f<n>` werden fortlaufend vergeben und nie wiederverwendet; Werte entfernter Felder bleiben im Review.
- **Review** je beendetem Einsatz: Werte je Feldkennung, geprüft nach Art; Zustand in Arbeit, freigegeben oder nicht relevant. Erfassen mit `aar`, Freigeben und Ändern eines freigegebenen Review mit `aar_rel`. Freigegeben ist abgeschlossen; zurück in Arbeit nur mit `aar_rel`.
- **Bilder** bis 50 je Review und 3 MB je Bild (PNG, JPEG, Kopfdaten geprüft) mit Beschriftung, in Feldern `img` oder im Text eines Feldes `area` als Marke `[Bild <id>]`.
- **Erlaubte Dokumente werden auf dem Server durchgesetzt** (`review.dokument_nicht_erlaubt`), nicht nur im Browser ausgeblendet. Die Verwaltung kann Personen anonym ausgeben.
- **Sicherung** (`Reviewsicherung`): Vor der ersten Stufe der Anonymisierung ausser `aufzeichnung` wird ein freigegebenes Review mit allen Abschnitten und Log als PDF gespeichert, unveränderlich, nicht im Datenexport der Organisation (`INichtExportiert`) und nur mit `aar_arch` abrufbar (Verwaltung und «Meine Einsätze»). Danach liefert das Review nur noch `review.gesichert`. Schlägt die Sicherung fehl, bricht die Anonymisierung mit `anonymisierung.review_sicherung` ab.
- **Sperre** (LO-15): Ist ein Einsatz anonymisiert und das Review nicht freigegeben, ist kein Review mehr möglich (`review.gesperrt`).
- **Statistik**: Die Einsatzliste zeigt den Zustand (`keins`, `wip`, `rel`, `nr`, `gesichert`, `gesperrt`) und ist auch mit `aar` oder `aar_rel` ohne `stats` zugänglich; die Personenstatistik bleibt bei `stats`.
- **«Meine Einsätze»**: nur freigegebene Reviews nach den Knöpfen der Einsicht (`aar`, `aar_word`, `aar_pdf`), anonym wie Log und Replay; das Log steht nur darin, wenn die Einrichtung es zeigt und die Einsicht den Knopf «Log» hat (wie PHP).
- **Routen**: `/verwaltung/review-einrichtung` (`GET`/`PUT`), `/verwaltung/reviews/{id}` (`GET`, `PUT`, `POST /status`, Bilder, `GET /dokument?format&anonym&sprache`, `GET /gesichert`), `/meine/einsaetze/{id}/review` (Ansicht, Bilder, `/dokument`, `/gesichert`).

## Folgen
- Die Abschnitte Wasserzeiten, Statusverlauf, Checklisten und Mängel sowie das Feedback der Einsatzkräfte (PHP `wt`, `st`, `chk`, `fb`) folgen mit dem Einsatzfeedback und dem AAR-Arbeitsplatz (9g).
- Die Dokumente sehen schlichter aus als im PHP-System (keine Farben, eine Schrift); dafür sind sie überall gleich.
- Die Wörterbücher des Web sind Teil des Servers: Ein Build braucht `web/public/i18n`.
