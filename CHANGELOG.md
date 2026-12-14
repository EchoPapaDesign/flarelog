# Änderungen

## 0.9.0-beta.15 – 3D-Ansicht, Anflug im Logbuch, Bild teilen

- **3D-Ansicht im Logbuch:** Mit „3D“ oben rechts auf der Karte schwebt der Flugweg in seiner Höhe über dem Boden – mit
  dünnen Linien zum Boden, so dass Steig-, Reise- und Sinkflug auf einen Blick zu sehen sind. Rechte Maustaste: drehen
  und kippen, Mausrad: zoomen. **Satellit** (standardmäßig an) legt ein Satellitenbild unter den Flug (EOxCloudless,
  Sentinel-2), **Gelände** zeigt Berge und Täler plastisch (Höhendaten: AWS Open Data). Die Höhe lässt sich überhöhen
  (×1, ×3, ×10) – Flarelog wählt die Stufe passend zur Strecke, denn maßstabsgetreu wirkt ein langer Flug fast flach.
  Funktioniert mit allen Flügen, auch älteren. Braucht eine Internetverbindung.
- **Anflug im Logbuch:** Die Seitenansicht des Endanflugs (grüne Spur gegen den 3°-Pfad) wird beim Landen gespeichert
  und erscheint im Logbuch und in der Landungsanzeige über der Bahnskizze – so lassen sich Anflüge vergleichen. Gilt
  für Flüge ab dieser Version.
- **Bild teilen:** Im Logbuch erzeugt „Bild teilen“ eine Grafik des Flugs – Strecke, Landerate, Bewertung, Zeiten,
  Flugbetrieb, Anflug und Bahnskizze – und speichert sie in `Dokumente/Flarelog/Images` (wenn möglich auch in der
  Zwischenablage, zum direkten Einfügen ins Forum).

## 0.9.0-beta.14 – Gleitpfad im Anflug

- **Gleitpfad-Anzeige:** Ab 5 NM vor der Bahn erscheint oben rechts auf der Karte eine Seitenansicht des Anflugs:
  Bahn, 3°-Gleitpfad (grau gestrichelt, mit Toleranzband), die bisher geflogene Spur in Grün und das eigene
  Flugzeug als weißes Dreieck, geneigt wie der aktuelle Sinkwinkel. Oben rechts steht „auf dem Pfad“ bzw. wie viele
  Fuß zu hoch oder zu tief (grün, gelb, rot wie beim ILS), darunter Soll- und Ist-Höhe sowie die Sinkrate, die bei der
  aktuellen Groundspeed den Pfad hält. Funktioniert an jeder Bahn mit Koordinaten – auch ohne ILS, ideal für VFR.
  Die Bahn erkennt Flarelog selbst (ungefähr auf der verlängerten Mittellinie und in Landerichtung). Höhen beziehen
  sich auf die Schwellenhöhe aus OurAirports.
- **„Ansage stoppen“ funktioniert jetzt unter Windows:** Bisher musste der Stopp warten, bis die laufende Ansage
  zu Ende war – auch ein anderer Ansage-Knopf kam erst danach an, und beim Schließen während einer Ansage konnte das
  Fenster kurz „Keine Rückmeldung“ zeigen. Jetzt bricht „Ansage stoppen“ sofort ab, und ein anderer Knopf startet
  sofort die neue Ansage.

## 0.9.0-beta.13 – Flugbetriebs-Auswertung, Landung auf der Bahn, Ansagen auf Knopfdruck

> **Wichtig – Kabinenansagen kommen jetzt nicht mehr automatisch.** Ab dieser Version spielt Flarelog keine Ansage
> mehr von selbst ab. Wie am PA-Panel im Cockpit wählst du die Ansage selbst: Knopf **„Ansagen“ unten links auf der
> Karte** → gewünschte Ansage anklicken (dort auch „Ansage stoppen“). Wer die Ansagen wie bisher automatisch möchte:
> **Einstellungen → Kabinenansagen** → bei jeder Ansage „Automatisch“ wählen. Dort lässt sich jede der sieben Ansagen
> auch einzeln auf „Aus“ stellen – z. B. für Ju 52 oder Cessna.

- **Flugbetriebs-Auswertung:** Nach der Landung prüft Flarelog den Flug wie die Flugdatenauswertung echter Airlines
  und zeigt eine Bewertung in Worten („sauber“, „kleinere Abweichungen“, „deutliche Abweichungen“) mit den einzelnen
  Punkten: Querneigung über 30° bzw. 45°, Sinkrate über 1.000 ft/min unter 1.000 ft, Anflug unter 500 ft nicht
  stabilisiert (Querneigung über 15° oder neben dem Bahnkurs), harte Landung, Bounce, lange bzw. zu kurze Landung,
  Aufsetzen neben der Mittellinie und Rollen über 30 kt. Eine Abweichung zählt erst, wenn sie einige Sekunden anhält –
  einzelne Ausreißer nicht. Geprüft wird nur, was Aerofly wirklich sendet; Fahrtgrenzen (z. B. 250 kt unter FL100)
  fehlen bewusst, weil Aerofly nur die Groundspeed liefert.
- **Landung auf der Bahn:** Eine Skizze der Landebahn zeigt Anflug, Aufsetzpunkt und Ausrollen. Dazu: Aufsetzpunkt in
  Metern hinter der Schwelle (versetzte Schwellen berücksichtigt), Abstand zur Mittellinie, Überflughöhe der Schwelle
  und Restbahn ab 30 kt. Bahndaten von OurAirports; mit echten Aerofly-Flügen gegengeprüft (Abweichung zur
  Mittellinie meist 1–3 m).
- Beides erscheint in der Landungsanzeige, im Logbuch und im Textbericht. Ältere Berichte bleiben unverändert.
- **Rundflüge in geringer Höhe:** Das Flight Log sprang bei leichtem Auf und Ab ständig zwischen „Endanflug begonnen“
  und „Steigflug ab …“ hin und her. Jetzt wird erst nach mindestens 300 ft Höhenänderung gewechselt; Uhrzeit und Höhe
  im Log zählen ab dem Höchst- bzw. Tiefpunkt.
- **Windows: Vollbild.** Das Fenster lässt sich wieder ganz maximieren (die Obergrenze 1600 × 1000 ist weg) und startet
  immer im normalen Fenster.

## 0.9.0-beta.12 – Ein Sound-Ordner, flüssigere Karte

- **Ein Ordner für die Ansagen:** Abgespielt wird nur noch aus `Dokumente/Flarelog/Sounds`. Wer eine
  Kabinenbesatzung wählt, bekommt deren sieben Ansagen dorthin kopiert (sie ersetzen die Dateien im Ordner, auch
  eigene). `Sounds/Packs` ist nur noch das Archiv der heruntergeladenen Besatzungen. „Standard“ bzw. „Standard
  wiederherstellen“ kopiert die mitgelieferten Ansagen zurück. Eine bereits gewählte Besatzung wird beim ersten Start
  einmalig übernommen. Vorschlag von AeRodri – ein Lese- und ein Schreibort, weniger Ärger mit iCloud.
- **Flüssigere Karte:** Statt jede Sekunde die ganze Spur zu schicken, kommen nur noch die neuen Punkte; die volle
  Spur gibt es alle 30 s (am Boden alle 5 s) und nach einem Sprung. Das Flugzeug-Symbol wird nur noch gedreht statt
  neu gebaut, die Karte folgt ruhiger, und Abfragen überholen sich nicht mehr gegenseitig. Auf langen Flügen bleibt
  die Karte so flüssig.

## 0.9.0-beta.11 – Stufenflüge, magnetischer Kurs, Spur nach Zeitsprung, Mac-Fenster

- **Stufensinkflug statt Sinkflug:** Im Reiseflug löste schon eine kleine Abweichung nach unten „Sinkflug begonnen“
  samt Kabinenansage aus – auf Langstrecken mitten über dem Ozean. Jetzt gilt erst deutliches Sinken (bis zu 4.000 ft
  unter der Reiseflughöhe) oder die Nähe zum Ziel als Sinkflug; kleinere Wechsel stehen als „Stufensinkflug von FL370
  auf FL350“ im Flight Log. Der Sinkflug beginnt im Log dort, wo das Sinken wirklich anfing.
- **Magnetischer Kurs:** Anzeige und Flight Log („Startlauf auf Kurs …“) zeigen den missweisenden Kurs wie im
  Cockpit. Die Missweisung kommt aus der Funkfeuer-Liste von OurAirports; fern von Funkfeuern bleibt der rechtweisende
  Kurs, dann steht „Kurs (rw)“ dran.
- **Spur nach Zeitsprung:** Springt das Flugzeug (Time skip, Slew), beginnt die grüne Linie neu – keine Verbindungs-
  linien mehr quer über die Karte. Auch im Logbuch.
- **Mac: feste Fenstergröße** (1200 × 750, nicht mehr veränderbar) und **dunkle Titelleiste** passend zur Oberfläche
- **Flugzeug-Symbol** auf der Karte mit runder Nase und Triebwerken

## 0.9.0-beta.10 – Einrichtungs-Check und Support-Paket

- **Einrichtungs-Check:** Kommen nach dem Start keine Daten von Aerofly an, zeigt Flarelog Schritt für Schritt, wo man
  in Aerofly „Sende Fluginformation an IP-Adresse“ einschaltet – mit Anzeige, ob Aerofly läuft und ob Daten ankommen.
  Schließt sich von selbst, sobald alles passt; später unter Einstellungen → „Einrichtung prüfen“.
- **Berichtsname:** Ein Flug, dessen Ziel beim Losrollen noch unbekannt war, hieß dauerhaft „EDHL-XXXX“. Jetzt bekommt
  er den richtigen Namen (EDHL-EDDW), sobald das Ziel feststeht.
- **Support-Paket:** Einstellungen → „Support-Paket speichern“ packt Protokoll, Einstellungen (ohne API-Schlüssel) und
  die letzten drei Flugberichte in eine ZIP-Datei unter Dokumente/Flarelog/Support – zum Anhängen bei Fragen.

## 0.9.0-beta.9 – Fehlerbehebungen aus dem beta.8-Testbericht

- **Nach der Landung keine erfundenen Phasen mehr:** Langsames Abrollen mit schwankender Geschwindigkeit
  (48 → 43 → 42 kt) galt als „Neuer Startlauf“ und danach als „Startabbruch“ – die Phase blieb TAXI OUT, Block on,
  Ansage nach der Landung und automatisches Beenden kamen nie. Ein neuer Start zählt jetzt erst bei deutlichem
  Beschleunigen (mindestens 15 kt schneller als nach dem Ausrollen).
- **Kein Datenverlust beim Start per Knopf:** Nach „Start“ gilt der Flug sofort als laufend – auch am Gate, auch
  nach „Neuer Flug“ und nach einem Neustart von Flarelog. Beim Schließen wird gefragt, der Bericht wird gespeichert,
  und „Beenden“ steht im Flight Log bereit.
- **Mac: Fenstergröße fest begrenzt** auf 1150 × 700 bis 1440 × 900 Punkte, Start mit 1200 × 750. Der grüne Knopf
  schaltet nicht mehr in den Vollbildmodus (dort galten die Grenzen nicht), sondern vergrößert nur bis zum Höchstmaß.
- **Abheben richtig erkannt:** Auf ansteigenden Bahnen (LPPR 17) galt der Startlauf als Abheben. Jetzt zählt
  Abheben erst mit deutlichem Steigen; Geschwindigkeit und Pitch stammen aus dem Moment des Abhebens.
- **Groundspeed beim Aufsetzen** aus dem Moment des Kontakts, nicht aus dem schon abgebremsten Messpunkt danach
- **Endanflug** mit Höhe über dem Platz („3.000 ft über Platz“) statt über dem Meer
- **Zeitraffer:** keine falsche Meldung „1,5ד mehr bei normaler Zeit (über 10 s gemittelt, erst ab knapp 2×)
- **Pause** wird schneller erkannt (2 statt 3 s); die Uhrzeit im Flight Log war schon vorher die der Pause
- **Kabinenansagen:** Lautstärkeregler; „Ansage testen“ spielt die kurze Pushback-Ansage; die Auswahl einer
  Kabinenbesatzung spielt nichts mehr ab, sondern bestätigt nur; erklärt, woher die Ansagen gelesen werden
- **Logbuch-Suche** reagiert zuverlässig und zeigt „x von y Flügen“
- Einstellungen: „Flugaufzeichnung“ steht jetzt nach der Landeansage

## 0.9.0-beta.8 – Logbuch, AeRodris offene Punkte, Berichtsordner, Fensterposition

- **16 neue Kabinenbesatzungen von AeRodri (RealFlightOps):** Australia, Canada, Hong Kong, India, Ireland, Japan,
  Kenya, New Zealand, Nigeria, Philippines, Singapore, South Africa, Spain, Tanzania, United Kingdom und USA – alle von
  AeRodri selbst aufgenommen und bearbeitet. Einstellungen → Kabinenansagen → Kabinenbesatzung; Flarelog lädt die
  gewählte Besatzung einmal herunter (je rund 30 MB). Vielen Dank, AeRodri!
- **Landeansage mit Vorzeichen:** „Touchdown with minus 356 feet per minute“
- **Landerate genauer:** Gezählt wird das Sinken in der letzten Sekunde vor dem Aufsetzen. Bisher galt der ungünstigste
  von mehreren Messwerten, darunter ein 2-s-Mittelwert mit dem Sinken vor dem Abfangen – Landungen wirkten zu hart.
- **Flug per Knopf starten:** Einstellungen → Flugaufzeichnung → „Aufzeichnung erst mit Start beginnen“. Dann beginnt
  die Aufzeichnung – und die Begrüßung – erst mit „Start“ im Flight Log.
- **Flug von Hand beenden:** „Flug bei Block on automatisch beenden“ abschalten – der Flug bleibt offen, die Rollspur
  wird weiter gezeichnet, bis du auf „Beenden“ klickst. Automatisch bleibt der Standard.
- **Anflug unterteilt:** „Initial approach“ beim Durchsinken von FL100, „Approach“ bei 5.000 ft über Platz,
  „Final approach“ ab 3.000 ft
- **Fenstergröße begrenzt** auf höchstens 1600 × 1000, damit die Anordnung erhalten bleibt

- **Logbuch:** Neues Symbol in der linken Leiste. Zeigt alle bisherigen Flüge aus dem Berichtsordner mit Datum,
  Strecke, Flugzeug, Flugzeit, Distanz und Landerate – dazu Summen (Flüge, Flug- und Blockzeit, Distanz,
  Flughäfen, Ø Landerate) und eine Suche. Ein Klick öffnet den Flug mit Spur auf der Karte, allen Daten und dem
  Ablauf. Ganz ohne Airline oder Konto. Testflüge lassen sich direkt im Logbuch löschen. Idee von AeRodri.
- **Berichtsordner frei wählbar:** Einstellungen → Flugberichte: Pfad eintragen, „Übernehmen“ – vorhandene Berichte
  ziehen auf Wunsch mit um. „Standard“ führt zurück zu `Dokumente/Flarelog/Flights`. Wunsch von ApfelFlieger.
- **Fensterposition:** Flarelog öffnet dort, wo es zuletzt war (Windows und Mac). Liegt die Stelle auf keinem
  Bildschirm mehr, öffnet es mittig. Wunsch von ApfelFlieger.
- **Mac-Menü aufgeräumt:** Kopieren und Einfügen stehen im Menü „Bearbeiten“, „Flarelog beenden“ als letzte Zeile im
  Programm-Menü – wie bei anderen Mac-Programmen. Wunsch von ApfelFlieger.
- **Eigene Rückfragen:** Fragen wie „Flug löschen?“ oder „Aufzeichnung beenden?“ erscheinen jetzt im Flarelog-Design
  mit klaren Knöpfen (z. B. „Löschen“/„Abbrechen“) statt im Windows-Fenster mit „localhost:8080 enthält“

## 0.9.0-beta.7 – Sicherer beenden, automatische Sicherung, aufgeräumte Einstellungen

- **Neues Soundpack 1.1 von AeRodri:** sauberere Aufnahmen, ausgeglichene Lautstärke, Soundeffekte und
  Boarding-Atmosphäre bei der Begrüßung. Unveränderte alte Ansagen im Sound-Ordner werden automatisch ersetzt,
  eigene Dateien bleiben.
- **Mac: „Nein“ beim Beenden bricht jetzt wirklich ab.** Bisher beendete sich Flarelog trotzdem und der Flug war
  verloren. Gefragt wird beim roten Knopf und bei Cmd+Q; „Ja“ speichert den bisherigen Flug als Teilbericht.
- **Automatische Sicherung:** Ein laufender Flug wird jede Minute gespeichert – bei Absturz oder Stromausfall fehlt
  höchstens die letzte Minute. Der fertige Bericht ersetzt den Zwischenstand.
- **Berichtsordner heißt jetzt „Flights“** (vorher „Fluege“); vorhandene Berichte ziehen automatisch um
- **Sound-Ordner sichtbar:** Die Ansagen liegen in `Dokumente/Flarelog/Sounds` und lassen sich dort durch eigene
  ersetzen; „Standard wiederherstellen“ holt die Originale zurück
- **SimBrief-Plan verwerfen** per Knopf; ohne „Beim Start automatisch laden“ startet Flarelog ohne Plan
- **Einstellungen neu geordnet:** Sprache, SimBrief, Zeit und Wetter, Kabinenansagen, Landeansage, Flugberichte,
  Aerofly und Über
- Linke Leiste aufgeräumt: kein Logo und kein Ordner-Symbol mehr (Berichtsordner in den Einstellungen), Auswahl sofort markiert
- Wegpunkt-Kärtchen erscheint über dem Wegpunkt, nicht mehr unter dem Mauszeiger
- Aufzeichnung im Flug begonnen: Air Time und Distanz ab Beginn der Aufzeichnung; keine leeren Teilberichte mehr
- Mac: Fenster startet in einer Größe, die auf jedes MacBook passt; Versionsnummer vollständig (mit „beta“)
- **Mac (Apple Silicon):** Der erste Start nach einer längeren Pause konnte mit „unerwartet beendet“ scheitern.
  Die Fenster-Bibliothek liegt jetzt fest und signiert in Flarelog.app, statt bei jedem Start entpackt zu werden.

## 0.9.0-beta.6 – Mac-App mit eigenem Fenster, Kabinenansagen, Feedback aus dem Mac-Test

- **Eigenständige Mac-App:** Flarelog öffnet auf dem Mac ein eigenes Programmfenster mit Symbol im Dock – kein
  Browser mehr nötig. Funktionen, Erkennung, Berichte und Einstellungen bleiben unverändert.
- Fenster schließen während eines Flugs fragt nach und speichert den bisherigen Flug als Teilbericht
- Externe Links (Update, PIREP auf der VA-Seite, Kartenquellen) öffnen im normalen Browser
- Lässt sich das Fenster nicht öffnen, startet Flarelog wie bisher im Browser (Hinweis in `~/Library/Logs/Flarelog/Flarelog.log`)
- **Kabinenansagen:** Begrüßung am Gate, Pushback und Sicherheitseinweisung, Steigflug (ab FL100), Reiseflughöhe, Sinkflug und
  nach der Landung – automatisch passend zur Flugphase, jede Ansage einmal pro Flug. Soundpack von AeRodri.
- Einstellungen → Kabinenansagen: an/aus, „Ansage testen“, „Eigene Ansagen …“ (gleichnamige WAV-Dateien in
  `Dokumente/Flarelog/Sounds` ersetzen die mitgelieferten)
- **Was ist neu:** Nach einem Update zeigt Flarelog einmal die Änderungen an; später über Einstellungen → Über →
  „Was ist neu?“
- **Landung sofort erkannt, auch auf unebenen Bahnen:** Fiel die Bahn hinter dem Aufsetzpunkt ab (z. B. LEAS 29),
  hielt Flarelog das für Ausschweben und erkannte die Landung erst beim Ausrollen – mit falscher Landerate,
  Groundspeed und Ausrollstrecke und einer Ansage 10–15 s zu spät. Jetzt zählt das Aufsetzen, die Ansage kommt
  nach wenigen Sekunden.
- **Stehen auf der Bahn ist kein Block on mehr:** Die Aufzeichnung läuft weiter, bis an der Parkposition gehalten wird
- **Ruhigere Rollspur:** Aerofly meldet die Position nur auf etwa 10 m genau; am Boden wird die Linie jetzt geglättet
- **Übersichtlichere Oberfläche:** Jedes Symbol links öffnet eine eigene Ansicht statt eines Fensters über der
  Karte; das Flight Log bleibt sichtbar. Beim Verkleinern des Fensters überdeckt nichts mehr das Flight Log.
- **Einstellungen an einem Ort:** Uhrzeit und Wetter für Aerofly stehen jetzt in den Einstellungen
- **Update-Hinweis dezent:** Roter Punkt am Zahnrad und kurzer Hinweis statt eines festen Knopfs oben
- **Flight Log in Vergangenheitsform mit Höhe:** z. B. „Sinkflug ab FL150 begonnen“, „Stufensteigflug ab FL350“
- **Wegpunkte auf der Karte:** Name beim Drüberfahren als gut lesbares helles Kärtchen

## 0.9.0-beta.4 – Feedback der ersten Mac-Tests

- **Landerate mit Vorzeichen:** Hinweis nach der Landung und Landekarte zeigen die Landerate jetzt wie der Flugbericht
  mit Minus (z. B. −77 fpm) statt als positiven Wert
- **Besser sichtbare SimBrief-Route:** Abflug- und Zielflughafen rot, Wegpunkte und Routenlinie orange
- **Englische Anleitung:** `README.en.md` und `docs/PILOTS.md`
- **Flughafennamen im Bericht:** Code und Name passen immer zusammen (vorher konnte z. B. „EDDL“ mit dem Namen des
  tatsächlichen Abflugplatzes erscheinen)
- **In die Luft versetzt:** Wird das Flugzeug vom Boden in die Luft versetzt (z. B. in den Anflug), gilt das nicht mehr
  als Start, sondern als „Aufzeichnung im Flug begonnen“

## 0.9.0-beta.3 – English

- **Englische Oberfläche:** Flarelog spricht Deutsch oder Englisch – automatisch nach der Systemsprache oder
  umschaltbar unter Einstellungen → Sprache. Gilt auch für Flight Log, Meldungen und Flugberichte.

## 0.9.0-beta.2 – Mac-Version

- **Mac-Version:** Flarelog.app für macOS 12+ (Apple Silicon und Intel). Läuft im Hintergrund, die Oberfläche
  öffnet sich im Browser; API-Schlüssel im Schlüsselbund, Landeansage mit der Mac-Stimme

## 0.9.0-beta.1 – erste öffentliche Beta

- Live-Tracking über den UDP-Broadcast von Aerofly FS 4, Flugphasen und Pausen-Erkennung
- Landerate mit Sprachansage, Bounces, Stabilität im Endanflug, Rollout, Start- und Landebahn
  (Bahnneigung wird berücksichtigt, Ausschweben erkannt)
- Zeitraffer- und Slew-Erkennung, Abgleich des in Aerofly gewählten Flugzeugs mit der Buchung
- SimBrief: Plan laden, Route auf der Karte, Routenübersicht (SID, Strecke, STAR), Soll-Ist-Vergleich
- Virtuelle Airlines mit phpVMS 7: Buchungen laden, PIREP einreichen (auch freie Flüge),
  Airline-Edition über `airline.json`
- Live-Tracking: Flug ab dem Losrollen auf der Live-Karte der Airline
- „Daten kopieren“ für manuelle PIREP-Formulare
- Wetter-Fenster mit METAR und TAF; auf Wunsch echte Zeit und Abflug-Wetter beim Start von Aerofly
- Flugberichte als Text und JSON
- Steile Bahnen wie Courchevel: Start bergab und Landung bergauf werden erkannt, Landerate gegenüber der Bahnneigung
- Bounces: Gewertet wird der erste Bodenkontakt; Abfangen im Flare zählt nicht als Bounce
- Verstellter Höhenmesser (Aerofly sendet die angezeigte Höhe) wird ausgeglichen
- Platzrunden und Stop-and-go: kein falsches Durchstarten, erneuter Start wird erkannt
