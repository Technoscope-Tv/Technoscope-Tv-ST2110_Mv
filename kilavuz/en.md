# Technoscope ST 2110 Monitor · User manual {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Main window](../ekran/st2110-en-acik.png)

## What does it do? {#ne}

This program opens **SMPTE ST 2110** video (ST 2110-20) and audio (ST 2110-30) streams on the network. It takes the stream from an **SDP** file or from an **NMOS IS-04** registry. It shows four channels at once, shows audio levels on VU meters and plays the audio on the computer's sound card or on Dante Virtual Soundcard. A channel can be sent full screen to a second monitor or to a Blackmagic **DeckLink** card.

Video and audio are received with **GStreamer** installed on the computer. The program does not bundle GStreamer. No installation is needed: double-click the exe.

> This is a monitoring and troubleshooting tool, not a measuring instrument. The preview is reduced to 25 frames/s. Packet timing, PTP and ST 2110-21 compliance are not measured.

## Quick start {#hizli}

1. Install GStreamer if it is missing (see below). The settings area should show **✓ GStreamer**.
2. Choose the card connected to the ST 2110 network under **Network card**.
3. On a channel, click **SDP ▾**: **Load SDP file…**, **Paste / edit SDP…** or **Pick from NMOS…**
4. The stream starts right away. The status line turns green, the picture and the VU meter run.
5. To listen, click **Solo** on the channel (or press **1–4**).

> If Windows shows an "unknown publisher" warning: **More info → Run anyway**. If Windows Firewall asks about gst-launch, click **Allow access**.

## Installing GStreamer {#gstreamer}

1. Download the **MSVC 64-bit runtime** package for Windows from https://gstreamer.freedesktop.org/download/.
2. Choose **Complete** during setup. A typical setup may leave out some elements.
3. Click **GStreamer…** in the program. The window shows the GStreamer version, its location and the required elements (udpsrc, rtpvrawdepay, rtpL24depay, level, wasapi2sink, decklinkvideosink) as ✓ / ✗.

- The program looks for GStreamer in the `GSTREAMER_1_0_ROOT_MSVC_X86_64` environment variable, `C:\Program Files\gstreamer\1.0\msvc_x86_64\bin`, `C:\gstreamer\1.0\msvc_x86_64\bin` and PATH.
- DeckLink needs GStreamer **1.20 or later** (`mode=auto`).
- **Add firewall rule** adds an inbound UDP rule for gst-launch (asks for administrator rights).

## Network card and multicast {#kart}

- **Automatic:** multicast is joined on Windows' default card. Enough when there is only one card.
- With several networks (e.g. office + ST 2110), **always choose the card**. The chosen card is passed to GStreamer as `multicast-iface` for the multicast join (IGMP).
- Below the card you see IP, mask, MAC and the name passed to GStreamer (e.g. `ethernet_32769`).
- Changing the card restarts the running channels on the new card.
- A 1080p50 10-bit stream is about **2.2 Gbit/s**, 8-bit about **1.7 Gbit/s**: it **does not fit a 1 GbE card**. For tests on 1 GbE use the 720p25 test profile.

## PTP status {#ptp}

The **PTP** line under the settings shows the PTP (IEEE 1588, SMPTE ST 2059-2, AES67, Dante) on the selected network card all the time. ST 2110 streams depend on PTP: if the picture breaks or the audio clicks, look here first.

- **Green ●:** domain, profile, grandmaster ID and manufacturer, priority and class, Sync rate and number of clients. With several domains "+1 domain" is added.
- **Orange ⚠ / red ✖:** the most important warning: no announce from the master, more than one grandmaster, holdover / free-running, sparse Sync, port could not be opened…
- When the grandmaster changes or a new master appears, a message starting with **PTP:** shows in the bottom line.
- Click the line or **Details…** to open the detail window: grandmaster summary, all PTP devices (masters and clients, Sync / Announce rate, approximate offset, jitter) and an event log.
- Untick **PTP** to stop listening for PTP.

Notes:

- The program **only listens**; it sends no PTP messages. It opens the ports (UDP 319/320) **shared**, so it runs alongside Dante Controller, Dante Virtual Soundcard and Technoscope PTP Monitor. In PTP Monitor tick "Dante Controller … running" as well.
- On first use Windows Firewall may ask about this program: click **Allow access** or use **Firewall rule** in the detail window.
- For detailed analysis, long-term logging and a PTP master simulator use **Technoscope PTP Monitor**.

## SDP {#sdp}

The channel's **SDP ▾** menu:

| Command | What it does |
|---|---|
| Load SDP file… | Opens an `.sdp` file and starts the channel |
| Paste / edit SDP… | Paste and edit the SDP text; the summary below (resolution, address, bandwidth, audio streams) updates as you type. **Sample SDP** inserts a template |
| Pick from NMOS… | Picks a sender from an IS-04 registry and gets its SDP (manifest) |
| Copy SDP to clipboard / Save SDP to file | Exports the channel's SDP |
| Clear channel | Stops the channel and removes the SDP |

- The program reads the first video stream and **all audio streams** from the SDP. With several audio streams, an **Audio stream** selector (A1, A2…) appears on the channel.
- Supported audio: **L24** and **L16** (ST 2110-30), any channel count. ST 2110-31 (AM824) is not supported.
- Supported video: ST 2110-20 raw video (YCbCr 4:2:2, 8 / 10 bit, any resolution).
- The channels' SDPs are remembered. After restarting the program, **▶ Start** opens the same stream.

## Channels {#kanal}

- **Layout:** 1 channel, 2 channels or 4 channels (2×2).
- Click a channel to select it (blue frame). **F11** sends the selected channel out.
- **▶ Start / ■ Stop:** starts or stops the channel. Without an SDP the SDP menu opens.
- **Test signal:** colour bars + 1 kHz tone without a network, to check the audio and monitor / DeckLink path.
- **Safe area:** 90 % and 80 % safe area frames and a centre cross.
- Status line: green **●** stream arriving (with preview frame rate), orange **Waiting for video…** nothing arriving yet, red **✗** error. If no video arrives for a few seconds, a checklist appears in the picture.
- Resolution, frame rate and multicast addresses are shown under the picture.
- **Save profile / Open profile:** saves and restores the four channels' SDPs, Solo and audio settings as a `.json` file.
- **■ Stop all:** stops all channels, full-screen windows and the test transmitter.

## Audio, VU meter and Solo {#ses}

- The **VU meter** shows all audio channels of the stream (L R for 2 channels, 8 bars for 8 channels). Green up to −18 dBFS, yellow up to −6, red above. The white line is the peak. The VU meter also runs when the audio is off.
- **Main audio output:** channels set to **Main output** play here. The list has all audio outputs of the computer (Dante Virtual Soundcard included).
- The channel's **Audio** choice: **Main output**, **Off (VU only)** or a specific device. A channel with a specific device is not affected by Solo, so e.g. channel 1 can go to the speakers and channel 2 to Dante.
- **Solo** (or keys **1–4**): of the channels on the main output, only the solo channel plays. Press again to turn solo off and all channels play.
- For audio with more than 2 channels, the first two are played (1 → left, 2 → right).
- Changing Solo, the audio device or the audio stream restarts only the audio; the picture is not interrupted.

## Monitor and DeckLink output {#cikis}

- The channel's **Video** list: **Here only**, **Monitor 1, 2…** or **DeckLink** outputs.
- Choosing a monitor opens the channel **full screen** on that monitor. **Send out**, **F11** or a double-click on the picture do the same. Without a chosen monitor, the first monitor other than the main screen is used.
- To close full screen: **Esc** or double-click.
- While full screen is open, that channel's preview goes up to 1280 pixels wide (640 otherwise).
- With **DeckLink**, the picture also goes to the card from the same GStreamer process (resolution and frame rate from the stream, `mode=auto`). The test signal goes to DeckLink as 1080p25.

## Test transmitter {#test}

The **Test transmitter…** window sends an ST 2110 test stream from this computer (colour bars + 1 kHz / 440 Hz tone) on the selected network card.

| Profile | Bandwidth |
|---|---|
| Audio only (A1 + A2) | ≈ 5 Mbit/s |
| Video 720p25 | ≈ 390 Mbit/s (fits 1 GbE) |
| Video 720p25 + 2 audio | ≈ 395 Mbit/s |
| Video 1080p50 + 2 audio | ≈ 1.7 Gbit/s (10 GbE) |
| Video 2160p50 | ≈ 6.9 Gbit/s (25 GbE) |

- **Load SDP to selected channel** puts the profile's SDP on the selected channel and starts it. Sending and receiving on the same computer works.
- **Export files** saves a `.bat` (finds GStreamer by itself) and an `.sdp` file for each profile, to use another computer as the transmitter.

> Real multicast traffic goes onto the network. Do not use it on a live production network.

## Updates {#guncelleme}

At start the program checks once on the internet whether a new version exists. Without internet nothing is shown.

- If there is one, a yellow link replaces "by Kamil Özgen · Technoscope" in the header: **New version vX.Y available · Update**.
- Clicking it asks for confirmation. With **Yes** the program downloads the new version into the same folder, opens it and deletes the old exe.
- The **Check for updates** link in the header, left of **Contact**, runs the same check at any time: it offers the download if there is a new version, otherwise it says the program is up to date.
- **Create desktop shortcut** at the bottom of the window puts a shortcut to the program on the desktop. After an update the shortcut opens the new version.
- Nothing is installed on its own. Stop the channels and the test transmitter first.
- Your settings and the channels' SDPs are kept.

## Next to the clock and startup {#saat}

The three boxes at the bottom of the window:

- **Close button keeps it running next to the clock:** closing hides the window, the channels keep running. Click the **ST 2110** icon next to the clock to bring it back; right-click shows **Open** and **Exit**.
- **Start with Windows:** the program starts by itself when Windows starts.
- **At Windows start, stay next to the clock:** only at Windows start the window stays hidden.

The desktop shortcut is named **ST 2110**.

## Problems {#sorunlar}

- **Waiting for video… / No video arriving:** Is the right network card chosen? With IGMP snooping on the switch, is an **IGMP querier** running? Does the source really send to this multicast address and port (SDP)? Windows Firewall may block gst-launch: **GStreamer… → Add firewall rule**.
- **Broken or freezing picture:** the card may be too slow (1080p50 does not fit 1 GbE). Increase the card's Receive Buffers and open fewer channels at once.
- **"no element" error:** GStreamer was not installed with **Complete**. Reinstall it.
- **No sound but the VU runs:** the channel's audio is **Off** or another channel is on Solo. Check the main audio output.
- **Empty audio list:** gst-device-monitor found no devices; click **Refresh**. **Windows default** works even with an empty list.
- **AM824 not supported:** ST 2110-31 (AES3 transparent) streams cannot be played in this version.
- For questions and suggestions use the **Contact** link in the program.
