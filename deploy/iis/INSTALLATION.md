# Installation auf Windows/IIS

Paket: `swiftwater-iis.zip` (aus dem CI, Artefakt «iis-paket», oder lokal mit `deploy/iis/paket.ps1`).
Es enthält die API und die Weboberfläche (`wwwroot`) in einer Site.

## Voraussetzungen (einmalig)
1. Windows Server 2019 oder neuer bzw. Windows 10/11 mit IIS.
2. Windows-Feature **WebSocket-Protokoll** (Server-Manager: Webserver → Anwendungsentwicklung) und **Anwendungsinitialisierung**.
3. **.NET 10 Hosting Bundle** von Microsoft installieren, danach `iisreset`.
4. SQL Server mit einer leeren Datenbank `Swiftwater`. Das Konto des App-Pools (`IIS AppPool\<Name>`) braucht dort eine Anmeldung und die Rolle `db_owner` (die Anwendung legt beim Start Schemas und Tabellen an):
   ```sql
   CREATE LOGIN [IIS AppPool\Swiftwater] FROM WINDOWS;
   USE Swiftwater;
   CREATE USER [IIS AppPool\Swiftwater] FOR LOGIN [IIS AppPool\Swiftwater];
   ALTER ROLE db_owner ADD MEMBER [IIS AppPool\Swiftwater];
   ```

## Site einrichten
1. Inhalt des Zips in einen Ordner entpacken, z. B. `C:\inetpub\swiftwater`.
2. Im IIS-Manager einen **App-Pool** anlegen:
   - .NET CLR-Version: **Kein verwalteter Code**
   - Startmodus: **AlwaysRunning** (Hintergrunddienste, ADR 0008)
   - Leerlauf-Timeout: **0**
3. Eine **Site** auf den Ordner mit diesem App-Pool anlegen, HTTPS-Bindung mit Zertifikat. Bei der Site **Vorabladen aktiviert = True**.
4. Dem App-Pool-Konto (`IIS AppPool\<Name>`) Leserechte auf den Ordner geben.
5. `appsettings.Production.example.json` nach `appsettings.Production.json` kopieren und ausfüllen (Bedeutung der Einstellungen in `docs/BETRIEB.md`, Abschnitt «Konten und Anmeldung»):
   - `ConnectionStrings:System`: Verbindung zur Datenbank.
   - `Identitaet:Token:Schluessel`: eigener zufälliger Schlüssel, mind. 32 Zeichen (PowerShell: `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`). Leer gelassen entsteht bei jedem Start ein neuer.
   - `Identitaet:WebAdresse`: öffentliche Adresse der Site (für «Passwort vergessen»).
   - `Identitaet:StartKonten`: erstes Konto der Plattform-Administration mit vorläufigem Passwort (ohne Passwort wird es nicht angelegt).
   - `Mail:Smtp`: Mailserver für «Passwort vergessen» (optional).
6. Die Datei enthält Geheimnisse: Leserechte nur für Administratoren und das App-Pool-Konto.

## Erste Anmeldung
1. Mit dem Konto aus `Identitaet:StartKonten` anmelden und ein eigenes Passwort setzen.
2. Auf der Seite «Plattform» die eigene Organisation anlegen (Kennung: Kleinbuchstaben, Ziffern, Bindestrich) und sich bzw. eine andere Person als Systemadministration ernennen.
3. Den Eintrag `Identitaet:StartKonten` aus `appsettings.Production.json` entfernen (er legt nur fehlende Konten an, ändert aber nichts).

## Prüfen
- `https://<adresse>/api/health/bereit` antwortet mit `Healthy` (Prozess und Datenbank).
- `https://<adresse>/api/t/<kennung>/info` zeigt den Namen der Organisation.
- `https://<adresse>/` zeigt die Startseite mit Version und Umgebung.

## Aktualisieren
Während des Kopierens eine Datei `app_offline.htm` in den Ordner legen, dann das neue Paket darüber kopieren und `app_offline.htm` wieder löschen. `appsettings.Production.json` ist nicht im Paket und bleibt erhalten. `wwwroot/config.json` enthält die Adresse der API (unter IIS leer, gleiche Adresse) und das System für die App-Symbole (`-System prod|test|dev` beim Paketieren, RB-11).
