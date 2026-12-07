# ADR 0016: Umsetzung der Identität (Anmeldung, Sitzungen, Rechte)

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
ADR 0005 legt ein Konto für mehrere Organisationen, kurzlebige Zugriffstoken, Erneuerungstoken je Gerät und Rechte als Policies fest. Etappe 1 setzt das um. Dabei fielen Entscheide an, die von ADR 0005 abweichen oder über ihn hinausgehen. Die fachlichen Entscheide des Auftraggebers vom 07.12.2026:
- Organisationen (Mandanten) legt die **Plattform-Administration** an; das erste Konto kommt aus der Konfiguration.
- Passwörter setzt **jede Person mit dem Recht «Benutzer verwalten»** zurück, dazu gibt es «Passwort vergessen» per E-Mail.
- Anmeldung mit **Anmeldename oder E-Mail-Adresse**.
- Zwei-Faktor-Anmeldung ist **freiwillig, eine Organisation kann sie verlangen**; die Verwaltung kann sie für eine Person zurücksetzen.

## Entscheid
- **Eigene Konten statt ASP.NET Core Identity** (Abweichung von ADR 0005): Konto, Sitzung und Einmaltoken sind eigene Entitäten im Modul `Identitaet` (Schema `identitaet`, Systemdatenbank). Übernommen wird nur der `PasswordHasher` von ASP.NET Core Identity (PBKDF2, Format mit Versionskennung, automatische Aufwertung). `UserManager`, Identity-Tabellen und Cookies fallen weg: Sie bringen viele Tabellen und Abläufe mit, die das Modell (ein Konto, Mitgliedschaften je Mandant, Sitzungen je Gerät) nicht braucht.
- **Token**: Zugriffstoken (JWT, HMAC-SHA256, 15 Minuten, nur Konto und Sitzung, keine Rechte). Erneuerungstoken je Sitzung, auf dem Server nur als SHA-256-Hash; jede Erneuerung ersetzt es (Rotation, 60 Sekunden Gnadenfrist für parallele Anfragen). Eine Sitzung verfällt nach 90 Tagen ohne Nutzung im Browser bzw. 180 Tagen in der App (KO-13).
- **Schlüssel** aus `Identitaet:Token:Schluessel` (mind. 32 Zeichen). Fehlt er, entsteht je Start ein zufälliger Schlüssel; Zugriffstoken werden dann nach einem Neustart ungültig, die Clients holen sich mit dem Erneuerungstoken ein neues. Das geht nur mit einer Instanz.
- **Web**: Erneuerungstoken im `localStorage`, Zugriffstoken nur im Speicher. Mehrere Tabs erneuern nacheinander unter einer Web Lock (`navigator.locks`), damit die Rotation kein Tab abmeldet. Ein Cookie (HttpOnly) wäre gegen XSS robuster, verlangt aber CSRF-Schutz und passt schlecht zur getrennten Adresse von Web und API auf Azure; gegen XSS schützt Angulars Maskierung; eine strenge Content Security Policy folgt mit den Sicherheits-Headern (RB-14, noch offen).
- **Bremsen** (KO-12): 5 Fehlversuche je Konto (gespeichert) und 30 je IP-Adresse (im Speicher) innert 15 Minuten; unbekannte Namen prüfen gegen einen Pseudo-Hash, damit die Antwortzeit nichts verrät. Laufende Zwei-Faktor-Anmeldungen (5 Minuten) liegen ebenfalls im Speicher. Beides gilt je Instanz; bei mehreren Instanzen braucht es Sticky Sessions oder einen verteilten Cache.
- **Plattform-Administration**: Merkmal am Konto (nicht je Mandant). Sie legt Organisationen an, benennt sie um, sperrt sie und ernennt Systemadministratoren. Erste Konten aus `Identitaet:StartKonten`; bestehende Konten bleiben unverändert.
- **Rechte**: Katalog mit den 32 Rechten der PHP-Version, Benutzerrollen je Mandant (Schema `berechtigung`), Systemadministrator mit allen, auch künftigen Rechten (BE-03). Endpunkte prüfen über Policies `Recht:<schlüssel>`; die Rechte werden je Anfrage aus der Mitgliedschaft geladen, Änderungen gelten sofort. Niemand vergibt Rechte über die eigenen hinaus (BE-04).
- **Mandant der Anfrage** über die Middleware `MandantAufloesung` für `/api/t/{mandant}` (statt eines Endpunktfilters, damit die Policies den Mandanten schon kennen).
- **Passwort zurücksetzen** durch die Verwaltung: vorläufiges Passwort, alle Sitzungen enden, beim nächsten Anmelden ist ein Wechsel nötig. «Passwort vergessen» schickt einen Link (1 Stunde gültig, nur als Hash gespeichert, höchstens alle 5 Minuten) und verrät nicht, ob es das Konto gibt.
- **Eigener Passwortwechsel** meldet standardmässig alle anderen Browser und Apps ab, die eigene Sitzung bleibt (abwählbar).
- **Zwei-Faktor-Anmeldung** mit TOTP (RFC 6238, 30 s, ±1 Schritt), Schutz gegen Wiederverwendung eines Codes (`LetzterTotpSchritt`), 10 Wiederherstellungscodes (nur als Hash). Verlangt eine Organisation die Zwei-Faktor-Anmeldung, muss sie jede Person einrichten, bevor sie dort etwas tun kann; wer die Einstellung ändert, braucht sie selbst (Schutz gegen Aussperren). Der geheime Schlüssel liegt **unverschlüsselt** in der Datenbank (`varchar(64)`).

## Folgen
- **Restrisiko «Jeder Admin»**: Eine Person mit «Benutzer verwalten» in Organisation A kann das Passwort eines Kontos zurücksetzen, das in Organisation B Systemadministrator ist, wenn das Konto auch Mitglied von A ist. Abschwächung: Bestehende Konten kommen nur über eine **Einladung** in eine Organisation, die die Person selbst annimmt (vorher kann A nichts zurücksetzen); Konten der Plattform-Administration kann keine Organisation zurücksetzen; BE-04 verlangt, dass die zurücksetzende Person mindestens alle Rechte der Zielperson **in A** hat; der zweite Faktor bleibt beim Zurücksetzen bestehen, wer ihn eingerichtet hat, bleibt geschützt.
- Der TOTP-Schlüssel ist bei einem Abfluss der Datenbank lesbar; Passwörter und Token nicht. Verschlüsselung mit Data Protection (Schlüssel im Key Vault bzw. im Dateisystem) ist möglich, sobald es weitere Geheimnisse in der Datenbank gibt.
- Mehrere Instanzen der API brauchen `Identitaet:Token:Schluessel` und Sticky Sessions oder einen verteilten Cache für Bremse und Zwei-Faktor-Vorgänge.
- Hinter einem Reverse Proxy (Azure App Service) muss die API die Client-Adresse aus `X-Forwarded-For` lesen (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`), sonst teilen sich alle die Bremse je IP-Adresse.

## Verworfene Alternativen
- **ASP.NET Core Identity mit `UserManager`**: viele Tabellen und Abläufe, die nicht passen (Cookies, Claims-Tabellen, Rollen ohne Mandant).
- **Rechte im Token**: Änderungen gälten erst nach Ablauf des Tokens; widerspricht ADR 0005.
- **Erneuerungstoken als Cookie**: siehe oben (CSRF, getrennte Adressen).
- **Nur Plattform-Administration setzt Passwörter zurück**: zu langsam für Einsatzgruppen; entschieden «Jeder Admin und E-Mail».
