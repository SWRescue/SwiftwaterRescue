# Installation auf Windows/IIS

Paket: `swiftwater-iis.zip` (aus dem CI, Artefakt «iis-paket», oder lokal mit `deploy/iis/paket.ps1`).
Es enthält die API und die Weboberfläche (`wwwroot`) in einer Site.

## Voraussetzungen (einmalig)
1. Windows Server 2019 oder neuer bzw. Windows 10/11 mit IIS.
2. Windows-Feature **WebSocket-Protokoll** (Server-Manager: Webserver → Anwendungsentwicklung) und **Anwendungsinitialisierung**.
3. **.NET 10 Hosting Bundle** von Microsoft installieren, danach `iisreset`.
4. SQL Server (ab Etappe 1 nötig) mit einer leeren Datenbank `Swiftwater`.

## Site einrichten
1. Inhalt des Zips in einen Ordner entpacken, z. B. `C:\inetpub\swiftwater`.
2. Im IIS-Manager einen **App-Pool** anlegen:
   - .NET CLR-Version: **Kein verwalteter Code**
   - Startmodus: **AlwaysRunning** (Hintergrunddienste, ADR 0008)
   - Leerlauf-Timeout: **0**
3. Eine **Site** auf den Ordner mit diesem App-Pool anlegen, HTTPS-Bindung mit Zertifikat. Bei der Site **Vorabladen aktiviert = True**.
4. Dem App-Pool-Konto (`IIS AppPool\<Name>`) Leserechte auf den Ordner geben.
5. `appsettings.Production.example.json` nach `appsettings.Production.json` kopieren und die Verbindung zur Datenbank eintragen.

## Prüfen
- `https://<adresse>/api/health` antwortet mit `Healthy`.
- `https://<adresse>/` zeigt die Startseite mit Version und Umgebung.

## Aktualisieren
Während des Kopierens eine Datei `app_offline.htm` in den Ordner legen, dann das neue Paket darüber kopieren und `app_offline.htm` wieder löschen. `appsettings.Production.json` ist nicht im Paket und bleibt erhalten. `wwwroot/config.json` enthält die Adresse der API; unter IIS bleibt sie leer (gleiche Adresse).
