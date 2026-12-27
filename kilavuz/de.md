# Technoscope ST 2110 Monitor · Handbuch {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Hauptfenster](../ekran/st2110-de-acik.png)

## Wofür? {#ne}

Das Programm öffnet **SMPTE-ST-2110**-Video- (ST 2110-20) und Audiostreams (ST 2110-30) im Netz. Der Stream kommt aus einer **SDP**-Datei oder aus einer **NMOS-IS-04**-Registry. Es zeigt vier Kanäle gleichzeitig, zeigt die Audiopegel auf VU-Metern und gibt den Ton über die Soundkarte oder die Dante Virtual Soundcard aus. Ein Kanal kann im Vollbild auf einen zweiten Monitor oder auf eine Blackmagic-**DeckLink**-Karte gehen.

Bild und Ton werden mit dem auf dem Computer installierten **GStreamer** empfangen. GStreamer ist nicht im Programm enthalten. Keine Installation nötig: exe doppelklicken.

> Ein Überwachungs- und Diagnosewerkzeug, kein Messgerät. Die Vorschau läuft mit 25 Bildern/s. Paket-Timing, PTP und ST-2110-21-Konformität werden nicht gemessen.

## Schnellstart {#hizli}

1. GStreamer installieren, falls er fehlt (siehe unten). Im Einstellungsbereich steht dann **✓ GStreamer**.
2. Unter **Netzwerkkarte** die Karte im ST-2110-Netz wählen.
3. Am Kanal auf **SDP ▾** klicken: **SDP-Datei laden…**, **SDP einfügen / bearbeiten…** oder **Aus NMOS wählen…**
4. Der Stream startet sofort. Die Statuszeile wird grün, Bild und VU-Meter laufen.
5. Zum Abhören am Kanal **Solo** drücken (oder Tasten **1–4**).

> Zeigt Windows „Unbekannter Herausgeber“: **Weitere Informationen → Trotzdem ausführen**. Fragt die Windows-Firewall nach gst-launch, **Zugriff zulassen** wählen.

## GStreamer installieren {#gstreamer}

1. Unter https://gstreamer.freedesktop.org/download/ das Paket **MSVC 64-bit runtime** für Windows herunterladen.
2. Bei der Installation **Complete** wählen. Bei der typischen Installation können Elemente fehlen.
3. Im Programm auf **GStreamer…** klicken. Das Fenster zeigt Version, Ort und die nötigen Elemente (udpsrc, rtpvrawdepay, rtpL24depay, level, wasapi2sink, decklinkvideosink) als ✓ / ✗.

- Gesucht wird in der Umgebungsvariablen `GSTREAMER_1_0_ROOT_MSVC_X86_64`, in `C:\Program Files\gstreamer\1.0\msvc_x86_64\bin`, `C:\gstreamer\1.0\msvc_x86_64\bin` und im PATH.
- DeckLink braucht GStreamer **1.20 oder neuer** (`mode=auto`).
- **Firewall-Regel hinzufügen** legt eine eingehende UDP-Regel für gst-launch an (fragt nach Administratorrechten).

## Netzwerkkarte und Multicast {#kart}

- **Automatisch:** Multicast über die Standardkarte von Windows. Reicht bei nur einer Karte.
- Bei mehreren Netzen (z. B. Büro + ST 2110) **immer die Karte wählen**. Die gewählte Karte geht als `multicast-iface` für den Multicast-Join (IGMP) an GStreamer.
- Unter der Karte stehen IP, Maske, MAC und der Name für GStreamer (z. B. `ethernet_32769`).
- Beim Kartenwechsel starten laufende Kanäle auf der neuen Karte neu.
- Ein 1080p50-Stream mit 10 Bit hat etwa **2,2 Gbit/s**, mit 8 Bit etwa **1,7 Gbit/s**: **das passt nicht in eine 1-GbE-Karte**. Für Tests mit 1 GbE das Testprofil 720p25 verwenden.

## PTP-Status {#ptp}

Die Zeile **PTP** unter den Einstellungen zeigt laufend das PTP (IEEE 1588, SMPTE ST 2059-2, AES67, Dante) auf der gewählten Netzwerkkarte. ST-2110-Streams hängen an PTP: Bricht das Bild oder knackt der Ton, zuerst hier schauen.

- **Grün ●:** Domain, Profil, Grandmaster-ID und Hersteller, Priority und Class, Sync-Rate und Anzahl Clients. Bei mehreren Domains steht „+1 Domain“ dahinter.
- **Orange ⚠ / rot ✖:** die wichtigste Warnung: keine Announce vom Master, mehr als ein Grandmaster, Holdover / freilaufend, zu seltene Sync, Port nicht verfügbar…
- Wechselt der Grandmaster oder erscheint ein neuer Master, erscheint unten eine Meldung mit **PTP:**.
- Ein Klick auf die Zeile oder **Details…** öffnet das Detailfenster: Grandmaster-Übersicht, alle PTP-Geräte (Master und Clients, Sync- / Announce-Rate, ungefähre Abweichung, Jitter) und ein Ereignisprotokoll.
- Ohne Haken bei **PTP** wird PTP nicht mitgehört.

Hinweise:

- Das Programm **hört nur mit** und sendet keine PTP-Nachrichten. Es öffnet die Ports (UDP 319/320) **geteilt** und läuft neben Dante Controller, Dante Virtual Soundcard und Technoscope PTP Monitor. Im PTP Monitor ebenfalls „Dante Controller … läuft“ ankreuzen.
- Beim ersten Start kann die Windows-Firewall nach diesem Programm fragen: **Zugriff zulassen** wählen oder im Detailfenster **Firewall-Regel** verwenden.
- Für Detailanalyse, Langzeitprotokoll und PTP-Master-Simulator **Technoscope PTP Monitor** verwenden.

## SDP {#sdp}

Das Menü **SDP ▾** am Kanal:

| Befehl | Funktion |
|---|---|
| SDP-Datei laden… | Öffnet eine `.sdp`-Datei und startet den Kanal |
| SDP einfügen / bearbeiten… | SDP-Text einfügen und bearbeiten; die Übersicht darunter (Auflösung, Adresse, Bandbreite, Audiostreams) wird beim Tippen aktualisiert. **Beispiel-SDP** fügt eine Vorlage ein |
| Aus NMOS wählen… | Wählt einen Sender aus einer IS-04-Registry und holt sein SDP (Manifest) |
| SDP kopieren / als Datei speichern | Gibt das SDP des Kanals aus |
| Kanal leeren | Stoppt den Kanal und entfernt das SDP |

- Das Programm liest den ersten Videostream und **alle Audiostreams** aus dem SDP. Bei mehreren Audiostreams erscheint am Kanal die Auswahl **Audiostream** (A1, A2…).
- Unterstütztes Audio: **L24** und **L16** (ST 2110-30), beliebige Kanalzahl. ST 2110-31 (AM824) wird nicht unterstützt.
- Unterstütztes Video: ST 2110-20 Rohvideo (YCbCr 4:2:2, 8 / 10 Bit, jede Auflösung).
- Die SDPs der Kanäle werden gespeichert. Nach dem Neustart öffnet **▶ Start** denselben Stream.

## Kanäle {#kanal}

- **Layout:** 1 Kanal, 2 Kanäle oder 4 Kanäle (2×2).
- Ein Klick wählt den Kanal (blauer Rahmen). **F11** gibt den gewählten Kanal aus.
- **▶ Start / ■ Stopp:** startet oder stoppt den Kanal. Ohne SDP öffnet sich das SDP-Menü.
- **Testsignal:** Farbbalken + 1-kHz-Ton ohne Netz, um Audio- und Monitor- / DeckLink-Weg zu prüfen.
- **Sicherer Bereich:** 90-%- und 80-%-Rahmen und Mittelkreuz.
- Statuszeile: grün **●** Stream kommt an (mit Vorschau-Bildrate), orange **Warte auf Video…** noch nichts angekommen, rot **✗** Fehler. Kommt einige Sekunden kein Bild, erscheint im Bild eine Checkliste.
- Unter dem Bild stehen Auflösung, Bildrate und Multicast-Adressen.
- **Profil speichern / Profil öffnen:** speichert die SDPs, Solo und Audioeinstellungen der vier Kanäle als `.json` und lädt sie wieder.
- **■ Alle stoppen:** stoppt alle Kanäle, Vollbildfenster und den Testsender.

## Audio, VU-Meter und Solo {#ses}

- Das **VU-Meter** zeigt alle Audiokanäle des Streams (L R bei 2 Kanälen, 8 Balken bei 8 Kanälen). Grün bis −18 dBFS, gelb bis −6, darüber rot. Die weiße Linie ist der Spitzenwert. Das VU-Meter läuft auch bei ausgeschaltetem Ton.
- **Hauptaudioausgang:** Kanäle mit **Hauptausgang** spielen hier. Die Liste enthält alle Audioausgänge des Computers (auch Dante Virtual Soundcard).
- **Audio** am Kanal: **Hauptausgang**, **Aus (nur VU)** oder ein bestimmtes Gerät. Ein Kanal mit eigenem Gerät ist von Solo unabhängig, z. B. Kanal 1 auf Lautsprecher und Kanal 2 auf Dante.
- **Solo** (oder Tasten **1–4**): Von den Kanälen auf dem Hauptausgang spielt nur der Solo-Kanal. Erneut drücken schaltet Solo aus, alle spielen.
- Bei Audio mit mehr als 2 Kanälen werden die ersten beiden ausgegeben (1 → links, 2 → rechts).
- Bei Änderung von Solo, Audiogerät oder Audiostream startet nur der Ton neu; das Bild läuft weiter.

## Monitor- und DeckLink-Ausgang {#cikis}

- Die Liste **Video** am Kanal: **Nur hier**, **Monitor 1, 2…** oder **DeckLink**-Ausgänge.
- Mit einem Monitor öffnet sich der Kanal dort im **Vollbild**. **Ausgeben**, **F11** oder Doppelklick aufs Bild tun dasselbe. Ohne gewählten Monitor wird der erste Monitor neben dem Hauptbildschirm verwendet.
- Vollbild schließen: **Esc** oder Doppelklick.
- Bei offenem Vollbild wird die Vorschau dieses Kanals 1280 Pixel breit (sonst 640).
- Mit **DeckLink** geht das Bild aus demselben GStreamer-Prozess auch auf die Karte (Auflösung und Bildrate aus dem Stream, `mode=auto`). Das Testsignal geht als 1080p25 auf DeckLink.

## Testsender {#test}

Das Fenster **Testsender…** sendet von diesem Computer einen ST-2110-Teststream (Farbbalken + 1-kHz- / 440-Hz-Ton) über die gewählte Netzwerkkarte.

| Profil | Bandbreite |
|---|---|
| Nur Audio (A1 + A2) | ≈ 5 Mbit/s |
| Video 720p25 | ≈ 390 Mbit/s (passt in 1 GbE) |
| Video 720p25 + 2 Audio | ≈ 395 Mbit/s |
| Video 1080p50 + 2 Audio | ≈ 1,7 Gbit/s (10 GbE) |
| Video 2160p50 | ≈ 6,9 Gbit/s (25 GbE) |

- **SDP in gewählten Kanal laden** legt das SDP des Profils in den gewählten Kanal und startet ihn. Senden und Empfangen auf demselben Computer funktioniert.
- **Dateien exportieren** speichert für jedes Profil eine `.bat` (findet GStreamer selbst) und eine `.sdp`, um einen anderen Computer als Sender zu nutzen.

> Echter Multicast-Verkehr geht ins Netz. Nicht im Live-Netz verwenden.

## Aktualisierung {#guncelleme}

Beim Start prüft das Programm einmal im Internet, ob es eine neue Version gibt. Ohne Internet wird nichts angezeigt.

- Gibt es eine, ersetzt ein gelber Link „by Kamil Özgen · Technoscope“ im Kopf: **Neue Version vX.Y verfügbar · Aktualisieren**.
- Ein Klick fragt nach Bestätigung. Mit **Ja** lädt das Programm die neue Version in denselben Ordner, startet sie und löscht die alte exe.
- Der Link **Nach Updates suchen** im Kopf, links von **Kontakt**, prüft jederzeit: Gibt es eine neue Version, wird der Download angeboten, sonst meldet das Programm, dass es aktuell ist.
- **Desktop-Verknüpfung** unten im Fenster legt eine Verknüpfung auf den Desktop. Nach einem Update öffnet sie die neue Version.
- Es wird nichts von selbst installiert. Vorher Kanäle und Testsender stoppen.
- Einstellungen und die SDPs der Kanäle bleiben erhalten.

## Neben der Uhr und Autostart {#saat}

Die drei Kästchen unten im Fenster:

- **Schließen: neben der Uhr weiterlaufen:** Schließen blendet das Fenster aus, die Kanäle laufen weiter. Ein Klick auf das Symbol **ST 2110** neben der Uhr holt es zurück; Rechtsklick zeigt **Öffnen** und **Beenden**.
- **Mit Windows starten:** Das Programm startet mit Windows.
- **Beim Windows-Start neben der Uhr starten:** Nur beim Windows-Start bleibt das Fenster ausgeblendet.

Die Desktop-Verknüpfung heißt **ST 2110**.

## Probleme {#sorunlar}

- **Warte auf Video… / Kein Video:** Richtige Netzwerkkarte gewählt? Läuft bei IGMP Snooping am Switch ein **IGMP-Querier**? Sendet die Quelle wirklich an diese Multicast-Adresse und diesen Port (SDP)? Die Windows-Firewall kann gst-launch blockieren: **GStreamer… → Firewall-Regel hinzufügen**.
- **Bild gestört oder friert ein:** Karte evtl. zu langsam (1080p50 passt nicht in 1 GbE). Empfangspuffer (Receive Buffers) der Karte erhöhen, weniger Kanäle gleichzeitig öffnen.
- **Fehler „kein Element“:** GStreamer wurde nicht mit **Complete** installiert. Neu installieren.
- **Kein Ton, aber VU läuft:** Audio des Kanals ist **Aus** oder ein anderer Kanal ist auf Solo. Hauptaudioausgang prüfen.
- **Audioliste leer:** gst-device-monitor hat keine Geräte gefunden; **Aktualisieren** klicken. **Windows-Standard** funktioniert auch mit leerer Liste.
- **AM824 nicht unterstützt:** ST-2110-31-Streams (AES3 transparent) können in dieser Version nicht abgehört werden.
- Für Fragen und Vorschläge den Link **Kontakt** im Programm nutzen.
