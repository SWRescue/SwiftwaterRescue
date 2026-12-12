# Karte und Lage

## Grundkarte und Ebenen {#ebenen}

Im Fenster «Ansicht» wählst du die Grundkarte (Standard: Luftbild swisstopo) und blendest Ebenen ein oder aus: Suchgebiet, Markierungen, Einsatzkräfte, Externe, Fotos, Messstationen, Helikopter, Fahrzeuge, feste Standorte, Partnerorganisationen und Unwetterwarnungen. Gruppen mit Unterpunkten (Partnerorganisationen, Unwetterwarnungen) klappst du mit dem Pfeil rechts auf und zu, ohne das Häkchen zu ändern; das Gerät merkt sich, welche offen sind.

Ebenfalls im Fenster «Ansicht», gespeichert auf diesem Gerät:

- **Namen fester Standorte auf der Karte**: ausgeschaltet erscheint der Name nur beim Darüberfahren und im Popup.
- **Richtungskegel (eigener Standort)**: Ein blauer Kegel am blauen Punkt zeigt, wohin das Gerät zeigt (Kompass, ohne Kompass die Bewegungsrichtung).
- **Koordinaten**: LV95, LV03, WGS84 dezimal, WGS84 Grad/Min/Sek oder ausblenden. «Standard der Verwaltung» übernimmt die Einstellung der Organisation.
- **Navigations-App**: welche App der Knopf 🧭 öffnet.
- **Kamerafokus**: Suchgebiet, Einsatzkräfte oder «Auto-Übersicht», die alle aktiven Positionen im Bild hält, bis du die Karte von Hand verschiebst. Im Fenster «Suchgebiet» gibt es den Fokus zusätzlich je Teilgebiet.

Beim Öffnen eines Einsatzes zeigt die Karte alle aktiven Positionen: Suchgebiet, PLS und Einsatzkräfte.

**Drehen**: mit zwei Fingern, mit Shift + Mausrad oder mit gedrückter rechter Maustaste. Sobald die Karte gedreht ist, erscheint unten rechts ein Kompass; ein Klick darauf richtet die Karte wieder nach Norden aus.

**Koordinaten und Navigation**: Die Auswahl einer Position (Person, Markierung, fester Standort, Objekt, Messstation) zeigt die Koordinaten im gewählten System und den Knopf 🧭, der die Navigations-App mit diesem Ziel öffnet. Feste Standorte mit eigenen Navigationspunkten (z. B. Zufahrt) zeigen diese zusätzlich.

## PLS – Point Last Seen {#pls}

Der PLS ist der Ort, an dem die Person zuletzt gesehen wurde, mit Zeitpunkt. Ihn setzt, wer das Recht hat: Menü → PLS → auf die Karte tippen. Vom PLS aus rechnet die App das Suchgebiet.

## Suchgebiet {#suchgebiet}

Das Suchgebiet folgt dem Fluss abwärts, über alle Arme, und berücksichtigt die Fliessgeschwindigkeit und die Zeit seit dem PLS. Es endet an Posten und Flusssperren. Ohne Gewässernetz zeigt die App einen Kreis um den PLS.

## Fliessgeschwindigkeit {#fliess}

Menü → Fliessgeschwindigkeit: Den Wert eingeben oder mit zwei Punkten und der Zeit dazwischen messen. Die Geschwindigkeit bestimmt, wie weit das Suchgebiet reicht.

Ist beim Einsatztyp «Fliessgeschwindigkeit nach Kennlinie» eingeschaltet, zeigt das Fenster oben einen Vorschlag: Die App nimmt die nächste BAFU-Station am Gewässer des PLS (zuerst unterhalb, dann oberhalb), rechnet aus ihrem Abfluss über die Kennlinie die mittlere Geschwindigkeit und daraus die Driftspanne einer Person. Das Diagramm zeigt die Spanne von 12 Stunden zurück bis 96 Stunden voraus (gestrichelt die Vorhersage des BAFU, rot der eingestellte Wert), die Tabelle die Werte jetzt und in 3, 12, 24 und 48 Stunden. «Vorschlag übernehmen» setzt die Mitte der Spanne. Ein Tippen auf die Station zeigt die Kennlinie mit Querprofil.

Beim ersten Mal rechnet der Server die Kennlinie der Station; das dauert ein bis zwei Minuten. Mit «Meldungen zur Fliessgeschwindigkeit» erhält die Einsatzleitung eine Meldung, wenn die eingestellte Geschwindigkeit im Horizont deutlich vom Vorschlag abweicht, der Abfluss stark ändert, das BAFU eine höhere Gefahrenstufe meldet oder eine neue Vorhersage deutlich mehr Abfluss erwartet. Die Lage vor Ort hat immer Vorrang.

## Markierungen {#markierungen}

Markierungen sind Punkte, Linien oder Flächen mit Symbol, Farbe und Text: Posten, Sperren, Sichtungen, Gefahren. Lange auf die Karte tippen oder Menü → neue Markierung. Posten und Flusssperren begrenzen das Suchgebiet.

Das Seitenfenster «Markierungen» (Menü) listet PLS, die Lage (Punkte, Bereiche, Linien) und die festen Standorte. Mit Suchgebiet stehen die festen Standorte getrennt nach «Im Suchgebiet» (nach Distanz) und «Ausserhalb»; Kategorien, die die Verwaltung als «priorisiert» markiert, stehen zuoberst. Blöcke und Gruppen klappst du auf und zu (das Gerät merkt es sich), mit den Kästchen blendest du einzelne Einträge, Gruppen oder ganze Blöcke auf der Karte aus, «Zeigen» führt die Karte hin.

## Flussdistanz {#distanz}

Menü → Flussdistanz: Zwei Punkte antippen. Die App zeigt die Distanz entlang des Flusses und die Zeit, die das Wasser dafür braucht. Passiert der Weg feste Standorte mit der Wirkung «Warnung» oder «begrenzt Suchgebiet» (z. B. ein Wehr), nennt die App sie mit ⚠️.

## Abgesuchte Strecken {#abgesucht}

Abgesuchte Abschnitte des Flusses markierst du in der Auswahl der Strecke als «abgesucht». Die Karte zeigt sie grün, mit Zeitpunkt.

## Unwetterwarnungen {#unwetter}

Ist die Funktion beim Einsatztyp eingeschaltet, zeigt die Ebene «Unwetterwarnungen» die amtlichen Warnungen von MeteoSchweiz. Die Warngebiete sind nach Gefahrenstufe gefärbt (gelb 2, orange 3, rot 4, dunkelrot 5); Warnungen, die erst später beginnen, sind gestrichelt. Ein Klick auf ⚠ zeigt Ereignis, Gültigkeit, Beschreibung und Verhaltensempfehlung.

Im Fenster «Ansicht» blendest du unter «Unwetterwarnungen» einzelne Gefahrentypen aus. Das gilt nur für dieses Gerät und nur für die Karte.

Betrifft eine Warnung den PLS oder Einsatzkräfte vor Ort, erscheint oben auf der Karte ein Hinweis und im Register «Einsatz» die Karte «Unwetterwarnungen». Eine neue oder höhere Warnung steht im Einsatzlog; ist es in der Verwaltung eingestellt, erhalten alle Teilnehmenden eine Meldung. Ist die Quelle nicht erreichbar, siehst du den letzten bekannten Stand mit Hinweis.

Ohne Einsatz zeigt die Seite «Einsätze» die aktuellen Warnungen, wenn die Verwaltung das eingeschaltet hat.

## Pegel und Abfluss {#pegel}

Messstationen des BAFU zeigen Pegel, Abfluss und Wassertemperatur. Im Fenster «Pegel und Abfluss» siehst du den Verlauf.

Während eines Einsatzes überwacht der Server die Stationen zu Beginn und bis zu zwei Stationen flussaufwärts. Steigt der Abfluss (an Stationen ohne Abfluss der Pegel) im eingestellten Zeitfenster über die Schwelle oder meldet das BAFU eine höhere Gefahrenstufe, steht eine Warnung im Einsatzlog, alle Teilnehmenden erhalten eine Meldung und oben auf der Karte erscheint ein Hinweis mit 🌊. Eine weitere Warnung kommt erst, wenn der Wert nochmals um die Schwelle steigt. Die App gibt dazu bewusst keine Empfehlung zur Fliessgeschwindigkeit.

Feste Standorte mit der Eigenschaft «Schwallbetrieb» (Kraftwerke mit Schwall und Sunk) tragen auf der Karte ein 🌊. Liegen solche im Umkreis um den PLS, stehen sie im Fenster «Pegel und Abfluss», zu Beginn im Einsatzlog und in jeder Warnung: Dort können Pegel und Abfluss plötzlich steigen.

## Anzeigemodi {#anzeige}

- **Nachtmodus (rot)**: schont die Nachtsicht. Fest oder automatisch nach Sonnenstand am Einsatzort (Konto → Profil → Farbschema).
- **Handschuhmodus**: grössere Knöpfe und Felder, im Fenster «Ansicht» oder im Profil.
- **Bildschirm wach halten**: Der Bildschirm dunkelt auf der Lagekarte nicht ab (Konto → Profil).
