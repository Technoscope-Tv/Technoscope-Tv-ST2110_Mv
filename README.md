# Technoscope ST 2110 Monitor

**ST 2110 görüntü ve ses akışlarını izler · SDP, NMOS, Dante, DeckLink** · *Monitors ST 2110 video and audio streams* · *Überwacht ST-2110-Bild- und Tonstreams*

by **Kamil Özgen · Technoscope**

🇹🇷 [Türkçe](#türkçe) · 🇬🇧 [English](#english) · 🇩🇪 [Deutsch](#deutsch)

<img src="ekran/st2110-tr-acik.png" alt="Technoscope ST 2110 Monitor" width="640">

---

## Türkçe

Ağdaki SMPTE ST 2110-20 görüntü ve ST 2110-30 ses akışlarını SDP dosyasından ya da NMOS IS-04 registry'sinden açar. Dört kanalı aynı anda gösterir, sesi dinletir, bir kanalı ikinci monitöre ya da DeckLink kartına verir. Sahada ve labda hızlı kontrol için yapıldı.

### Özellikler
- **SDP:** dosyadan yükleme, yapıştırma / düzenleme (yazarken özet: çözünürlük, adres, bant genişliği), panoya kopyalama
- **NMOS IS-04:** registry'deki kaynakları listeler, seçilenin SDP'sini alır
- **1, 2 ya da 4 kanal** önizleme; durum satırında akış ve kare hızı, görüntü gelmezse kontrol listesi
- **Ses:** L24 / L16, her kanal sayısı; SDP'deki bütün ses akışları (A1, A2…) seçilebilir; kanal sayısı kadar çubuklu **VU metre**
- **Solo** (1–4 tuşları) ve kanal başına ses çıkışı (Dante Virtual Soundcard dahil); Solo değişince görüntü kesilmez
- **Monitör çıkışı** (tam ekran, F11) ve **DeckLink** çıkışı; güvenli alan işareti
- **Ağ kartı seçimi:** multicast katılımı seçili karttan yapılır
- **PTP durumu:** grandmaster, profil, class, Sync hızı ve uyarılar tek satırda; ayrıntı penceresinde bütün PTP cihazları (sadece dinler, Dante ile birlikte çalışır)
- **Test vericisi:** 720p25 (1 GbE'ye sığar), 1080p50, 2160p50 ve sesler; .bat + .sdp dışa aktarma
- **GStreamer kontrolü** (bileşenler ✓ / ✗), güvenlik duvarı kuralı, profil kaydet / aç (.json)
- **Kullanım kılavuzu** (**?** ya da **F1**, internetsiz) · [Türkçe](kilavuz/tr.md) · [English](kilavuz/en.md) · [Deutsch](kilavuz/de.md)
- **Türkçe, English, Deutsch** · koyu / açık tema

### İndirme ve kullanım
1. Bilgisayarda **GStreamer** yoksa [gstreamer.freedesktop.org](https://gstreamer.freedesktop.org/download/) adresinden **MSVC 64-bit runtime** paketini **Complete** kurulumla kurun.
2. [**Releases**](https://github.com/Technoscope-Tv/Technoscope-Tv-ST2110_Mv/releases/latest) sayfasından son sürümün zip dosyasını indirin, açın, exe'ye çift tıklayın.
3. Ağ kartını seçin, kanalda **SDP ▾** ile SDP yükleyin ya da NMOS'tan seçin.

Kurulum gerekmez. Windows 10 ve 11'de çalışır. Program imzasız olduğu için Windows "bilinmeyen yayıncı" uyarısı verebilir: **Ek bilgi → Yine de çalıştır**.

> **Not:** Bu bir izleme ve teşhis aracıdır, ölçüm cihazı değildir. Önizleme 25 kare/s'dir; paket zamanlaması ve ST 2110-21 uyumluluğu ölçülmez. ST 2110-31 (AM824) desteklenmez. 1080p50 ham video 1 GbE karta sığmaz.

---

## English

Opens SMPTE ST 2110-20 video and ST 2110-30 audio streams on the network from an SDP file or an NMOS IS-04 registry. Shows four channels at once, plays the audio and sends a channel to a second monitor or a DeckLink card. Made for quick checks in the field and in the lab.

### Features
- **SDP:** load from file, paste / edit (live summary: resolution, address, bandwidth), copy to clipboard
- **NMOS IS-04:** lists the registry's senders and gets the chosen one's SDP
- **1, 2 or 4 channel** preview; status line with stream and frame rate, checklist when no video arrives
- **Audio:** L24 / L16, any channel count; all audio streams of the SDP (A1, A2…) selectable; **VU meter** with one bar per channel
- **Solo** (keys 1–4) and per-channel audio output (Dante Virtual Soundcard included); the picture keeps running when Solo changes
- **Monitor output** (full screen, F11) and **DeckLink** output; safe area marker
- **Network card selection:** multicast is joined on the chosen card
- **PTP status:** grandmaster, profile, class, Sync rate and warnings in one line; all PTP devices in the detail window (listens only, works alongside Dante)
- **Test transmitter:** 720p25 (fits 1 GbE), 1080p50, 2160p50 and audio; .bat + .sdp export
- **GStreamer check** (elements ✓ / ✗), firewall rule, save / open profile (.json)
- **User manual** (**?** or **F1**, offline) · [English](kilavuz/en.md)
- **Türkçe, English, Deutsch** · dark / light theme

Install **GStreamer** (MSVC 64-bit runtime, **Complete** setup) from [gstreamer.freedesktop.org](https://gstreamer.freedesktop.org/download/), download the zip from [**Releases**](https://github.com/Technoscope-Tv/Technoscope-Tv-ST2110_Mv/releases/latest), unzip and run the exe. No installation needed. Windows 10/11.

> **Note:** A monitoring and troubleshooting tool, not a measuring instrument: the preview runs at 25 frames/s, packet timing and ST 2110-21 compliance are not measured. ST 2110-31 (AM824) is not supported. 1080p50 raw video does not fit a 1 GbE card.

---

## Deutsch

Öffnet SMPTE-ST-2110-20-Video- und ST-2110-30-Audiostreams im Netz aus einer SDP-Datei oder einer NMOS-IS-04-Registry. Zeigt vier Kanäle gleichzeitig, gibt den Ton wieder und schickt einen Kanal auf einen zweiten Monitor oder eine DeckLink-Karte. Für schnelle Kontrollen vor Ort und im Labor.

### Funktionen
- **SDP:** aus Datei laden, einfügen / bearbeiten (Live-Übersicht: Auflösung, Adresse, Bandbreite), in die Zwischenablage kopieren
- **NMOS IS-04:** listet die Sender der Registry und holt das SDP des gewählten
- **1, 2 oder 4 Kanäle** Vorschau; Statuszeile mit Stream und Bildrate, Checkliste wenn kein Bild kommt
- **Audio:** L24 / L16, beliebige Kanalzahl; alle Audiostreams des SDP (A1, A2…) wählbar; **VU-Meter** mit einem Balken pro Kanal
- **Solo** (Tasten 1–4) und Audioausgang pro Kanal (auch Dante Virtual Soundcard); das Bild läuft beim Solo-Wechsel weiter
- **Monitorausgang** (Vollbild, F11) und **DeckLink**-Ausgang; Markierung für sicheren Bereich
- **Netzwerkkarte wählbar:** Multicast-Join über die gewählte Karte
- **PTP-Status:** Grandmaster, Profil, Class, Sync-Rate und Warnungen in einer Zeile; alle PTP-Geräte im Detailfenster (hört nur mit, läuft neben Dante)
- **Testsender:** 720p25 (passt in 1 GbE), 1080p50, 2160p50 und Audio; Export als .bat + .sdp
- **GStreamer-Prüfung** (Elemente ✓ / ✗), Firewall-Regel, Profil speichern / öffnen (.json)
- **Handbuch** (**?** oder **F1**, offline) · [Deutsch](kilavuz/de.md)
- **Türkçe, English, Deutsch** · dunkles / helles Design

**GStreamer** (MSVC 64-bit runtime, Installation **Complete**) von [gstreamer.freedesktop.org](https://gstreamer.freedesktop.org/download/) installieren, Zip unter [**Releases**](https://github.com/Technoscope-Tv/Technoscope-Tv-ST2110_Mv/releases/latest) herunterladen, entpacken und exe starten. Keine Installation. Windows 10/11.

> **Hinweis:** Ein Überwachungs- und Diagnosewerkzeug, kein Messgerät: Die Vorschau läuft mit 25 Bildern/s, Paket-Timing und ST-2110-21-Konformität werden nicht gemessen. ST 2110-31 (AM824) wird nicht unterstützt. 1080p50-Rohvideo passt nicht in eine 1-GbE-Karte.

---

MIT License · © 2026 Kamil Özgen · Technoscope
