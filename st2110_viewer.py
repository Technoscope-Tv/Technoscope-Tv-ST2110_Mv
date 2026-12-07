import sys
import os
import re
import json
import shlex
import locale
import subprocess
import shutil
import threading
import time
import atexit
import base64
import requests

from PyQt6.QtWidgets import (
    QApplication, QMainWindow, QWidget, QVBoxLayout, QHBoxLayout,
    QGridLayout, QPushButton, QLabel, QComboBox, QFileDialog,
    QLineEdit, QFrame, QProgressBar, QMessageBox, QDialog,
    QListWidget, QListWidgetItem, QStatusBar, QSizePolicy,
    QTextBrowser, QPlainTextEdit
)
from PyQt6.QtCore import Qt, QTimer, pyqtSignal, QUrl, QRectF
from PyQt6.QtGui import (
    QFont, QDesktopServices, QImage, QPixmap, QPainter,
    QColor, QPen, QIcon, QGuiApplication, QShortcut, QKeySequence
)
from PyQt6.QtNetwork import QNetworkInterface, QAbstractSocket

# =====================================================================
# GSTREAMER RUNTIME (CLI MODE)
# The EXE does not bundle GStreamer / PyGObject. It drives the GStreamer
# installed on the PC (gst-launch / gst-device-monitor / gst-inspect) as
# child processes. Children are started WITHOUT a shell, so terminate()
# really stops gst-launch (shell=True only killed cmd.exe before).
# =====================================================================
CREATE_NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
_GST_TOOL_CACHE: dict = {}


def _gst_bin_candidates() -> list[str]:
    dirs = []
    for var in ("GSTREAMER_1_0_ROOT_MSVC_X86_64", "GSTREAMER_1_0_ROOT_X86_64"):
        root = os.environ.get(var)
        if root:
            dirs.append(os.path.join(root, "bin"))
    dirs += [
        r"C:\Program Files\gstreamer\1.0\msvc_x86_64\bin",
        r"C:\gstreamer\1.0\msvc_x86_64\bin",
    ]
    return dirs


def clear_gst_tool_cache():
    _GST_TOOL_CACHE.clear()


def find_gst_tool(name: str) -> str | None:
    """name: 'gst-launch-1.0', 'gst-device-monitor-1.0', 'gst-inspect-1.0'"""
    if name in _GST_TOOL_CACHE:
        return _GST_TOOL_CACHE[name]
    exe = shutil.which(name + ".exe") or shutil.which(name)
    if not exe:
        for d in _gst_bin_candidates():
            p = os.path.join(d, name + ".exe")
            if os.path.isfile(p):
                exe = p
                break
    _GST_TOOL_CACHE[name] = exe
    return exe


def _decode_bytes(raw: bytes) -> str:
    try:
        return raw.decode("utf-8")
    except UnicodeDecodeError:
        return raw.decode(locale.getpreferredencoding(False) or "latin-1", "replace")


def child_env() -> dict:
    """Environment for GStreamer children: never let them see the PyInstaller
    extraction folder (_MEIxxxx) on PATH, otherwise they load DLLs from it and
    keep the temp folder locked after the app exits."""
    env = os.environ.copy()
    parts = [p for p in env.get("PATH", "").split(os.pathsep) if p]
    meipass = getattr(sys, "_MEIPASS", None)
    if meipass:
        mp = os.path.normcase(os.path.abspath(meipass))
        parts = [p for p in parts if not os.path.normcase(os.path.abspath(p)).startswith(mp)]
    gst = find_gst_tool("gst-launch-1.0")
    if gst:
        gst_bin = os.path.dirname(gst)
        if gst_bin not in parts:
            parts.insert(0, gst_bin)
    env["PATH"] = os.pathsep.join(parts)
    for k in ("QT_PLUGIN_PATH", "QML2_IMPORT_PATH", "QT_QPA_PLATFORM_PLUGIN_PATH"):
        env.pop(k, None)
    return env


def popen_gst(argv: list[str], **kw) -> subprocess.Popen:
    return subprocess.Popen(
        argv, env=child_env(), stdin=subprocess.DEVNULL,
        creationflags=CREATE_NO_WINDOW, **kw
    )


def run_gst_tool(argv: list[str], timeout: float = 8.0) -> tuple[int, str]:
    try:
        r = subprocess.run(
            argv, env=child_env(), stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            timeout=timeout, creationflags=CREATE_NO_WINDOW
        )
        return r.returncode, _decode_bytes(r.stdout or b"")
    except Exception:
        return -1, ""


def kill_proc(proc: subprocess.Popen | None):
    if proc is None:
        return
    try:
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=1.0)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait(timeout=1.0)
    except Exception:
        pass


def gst_launch_argv(pipeline: str, flags=("-q",), raw_tokens: dict | None = None) -> list[str] | None:
    """Split a gst-launch pipeline like a shell would (quotes removed) and
    build an argv list. raw_tokens replaces placeholder tokens verbatim
    (used for WASAPI device ids, which must reach GStreamer untouched)."""
    exe = find_gst_tool("gst-launch-1.0")
    if not exe:
        return None
    tokens = shlex.split(pipeline, posix=True)
    if raw_tokens:
        tokens = [raw_tokens.get(t, t) for t in tokens]
    return [exe, *flags, *tokens]


def get_gst_version() -> str | None:
    exe = find_gst_tool("gst-launch-1.0")
    if not exe:
        return None
    _rc, out = run_gst_tool([exe, "--version"], timeout=5.0)
    m = re.search(r"GStreamer\s+(\d+\.\d+\.\d+)", out)
    return m.group(1) if m else "?"

APP_VERSION = "v2.03"
APP_AUTHOR = "Kamil Özgen"
APP_BRAND = "Technoscope"

# =====================================================================
# TECHNOSCOPE SOCIAL & PROJECT LINKS
# =====================================================================
SOCIAL_LINKS = {
    "youtube": "https://www.youtube.com/@Technoscope_Tv",
    "instagram": "https://www.instagram.com/technoscope_tv/",
    "facebook": "https://www.facebook.com/profile.php?id=61595733611951",
    "github": "https://github.com/kamilozgen",
    "contact": "mailto:info@technoscopetv.com"
}

GSTREAMER_DOWNLOAD_URL = "https://gstreamer.freedesktop.org/download/"

EMBEDDED_SDP_FILES = {
    "01_Ses_1_L24_48kHz.sdp": (
        "v=0\n"
        "o=- 1002 1 IN IP4 192.168.10.20\n"
        "s=Technoscope Audio 1 L24 48kHz\n"
        "t=0 0\n"
        "m=audio 5002 RTP/AVP 97\n"
        "c=IN IP4 239.100.2.1/64\n"
        "a=rtpmap:97 L24/48000/2\n"
    ),
    "02_Video_HD_1080p50.sdp": (
        "v=0\n"
        "o=- 1003 1 IN IP4 192.168.10.21\n"
        "s=Technoscope Video HD 1080p50\n"
        "t=0 0\n"
        "m=video 5000 RTP/AVP 96\n"
        "c=IN IP4 239.100.1.1/64\n"
        "a=rtpmap:96 raw/90000\n"
        "a=fmtp:96 sampling=YCbCr-4:2:2; width=1920; height=1080; depth=8; exactframerate=50\n"
    ),
    "03_Video_UHD_2160p50.sdp": (
        "v=0\n"
        "o=- 1005 1 IN IP4 192.168.10.23\n"
        "s=Technoscope Video UHD 2160p50\n"
        "t=0 0\n"
        "m=video 5000 RTP/AVP 96\n"
        "c=IN IP4 239.100.1.1/64\n"
        "a=rtpmap:96 raw/90000\n"
        "a=fmtp:96 sampling=YCbCr-4:2:2; width=3840; height=2160; depth=8; exactframerate=50\n"
    ),
    "04_Ses_2_L24_48kHz.sdp": (
        "v=0\n"
        "o=- 1004 1 IN IP4 192.168.10.22\n"
        "s=Technoscope Audio 2 L24 48kHz\n"
        "t=0 0\n"
        "m=audio 5004 RTP/AVP 98\n"
        "c=IN IP4 239.100.2.2/64\n"
        "a=rtpmap:98 L24/48000/2\n"
    ),
    "05_Birlesik_HD_Video_Ses1_Ses2.sdp": (
        "v=0\n"
        "o=- 1001 1 IN IP4 192.168.10.20\n"
        "s=Technoscope CH1 HD 1080p50 Video+Audio1+Audio2\n"
        "t=0 0\n"
        "m=video 5000 RTP/AVP 96\n"
        "c=IN IP4 239.100.1.1/64\n"
        "a=rtpmap:96 raw/90000\n"
        "a=fmtp:96 sampling=YCbCr-4:2:2; width=1920; height=1080; depth=8; exactframerate=50\n"
        "m=audio 5002 RTP/AVP 97\n"
        "c=IN IP4 239.100.2.1/64\n"
        "a=rtpmap:97 L24/48000/2\n"
        "m=audio 5004 RTP/AVP 98\n"
        "c=IN IP4 239.100.2.2/64\n"
        "a=rtpmap:98 L24/48000/2\n"
    ),
    "06_Birlesik_UHD_Video_Ses1_Ses2.sdp": (
        "v=0\n"
        "o=- 1006 1 IN IP4 192.168.10.24\n"
        "s=Technoscope CH1 UHD 2160p50 Video+Audio1+Audio2\n"
        "t=0 0\n"
        "m=video 5000 RTP/AVP 96\n"
        "c=IN IP4 239.100.1.1/64\n"
        "a=rtpmap:96 raw/90000\n"
        "a=fmtp:96 sampling=YCbCr-4:2:2; width=3840; height=2160; depth=8; exactframerate=50\n"
        "m=audio 5002 RTP/AVP 97\n"
        "c=IN IP4 239.100.2.1/64\n"
        "a=rtpmap:97 L24/48000/2\n"
        "m=audio 5004 RTP/AVP 98\n"
        "c=IN IP4 239.100.2.2/64\n"
        "a=rtpmap:98 L24/48000/2\n"
    ),
    "07_Video_HD_720p25_1GbE.sdp": (
        "v=0\n"
        "o=- 1007 1 IN IP4 192.168.10.25\n"
        "s=Technoscope Video HD 720p25 (1GbE)\n"
        "t=0 0\n"
        "m=video 5010 RTP/AVP 96\n"
        "c=IN IP4 239.100.1.2/64\n"
        "a=rtpmap:96 raw/90000\n"
        "a=fmtp:96 sampling=YCbCr-4:2:2; width=1280; height=720; depth=8; exactframerate=25\n"
    ),
}

EMBEDDED_TEST_PROFILES = [
    {
        "id": "audio_only",
        "bat_name": "01_Baslat_Sadece_Sesler.bat",
        "label_en": "1. Audio Only (Ses 1 + Ses 2)",
        "label_tr": "1. Sadece Sesler (Ses 1 + Ses 2)",
        "label_de": "1. Nur Audio (Ton 1 + Ton 2)",
        "pipeline": (
            "audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=97 ! "
            "udpsink host=239.100.2.1 port=5002 auto-multicast=true "
            "audiotestsrc wave=sine freq=440 volume=0.10 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=98 ! "
            "udpsink host=239.100.2.2 port=5004 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["01_Ses_1_L24_48kHz.sdp"],
    },
    {
        "id": "video_hd",
        "bat_name": "02_Baslat_Sadece_Video_HD.bat",
        "label_en": "2. Video Only — HD (1080p50)",
        "label_tr": "2. Sadece Video — HD (1080p50)",
        "label_de": "2. Nur Video — HD (1080p50)",
        "pipeline": (
            "videotestsrc pattern=smpte is-live=true ! "
            "video/x-raw,format=UYVY,width=1920,height=1080,framerate=50/1 ! "
            "rtpvrawpay pt=96 ! udpsink host=239.100.1.1 port=5000 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["02_Video_HD_1080p50.sdp"],
    },
    {
        "id": "video_uhd",
        "bat_name": "03_Baslat_Sadece_Video_UHD.bat",
        "label_en": "3. Video Only — UHD (2160p50)",
        "label_tr": "3. Sadece Video — UHD (2160p50)",
        "label_de": "3. Nur Video — UHD (2160p50)",
        "pipeline": (
            "videotestsrc pattern=smpte is-live=true ! "
            "video/x-raw,format=UYVY,width=3840,height=2160,framerate=50/1 ! "
            "rtpvrawpay pt=96 ! udpsink host=239.100.1.1 port=5000 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["03_Video_UHD_2160p50.sdp"],
    },
    {
        "id": "av_hd",
        "bat_name": "04_Baslat_Video_Ses_HD.bat",
        "label_en": "4. Video + Audio — HD (1080p50)",
        "label_tr": "4. Video + Sesler — HD (1080p50)",
        "label_de": "4. Video + Audio — HD (1080p50)",
        "pipeline": (
            "audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=97 ! "
            "udpsink host=239.100.2.1 port=5002 auto-multicast=true "
            "videotestsrc pattern=smpte is-live=true ! "
            "video/x-raw,format=UYVY,width=1920,height=1080,framerate=50/1 ! "
            "rtpvrawpay pt=96 ! udpsink host=239.100.1.1 port=5000 auto-multicast=true "
            "audiotestsrc wave=sine freq=440 volume=0.10 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=98 ! "
            "udpsink host=239.100.2.2 port=5004 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["05_Birlesik_HD_Video_Ses1_Ses2.sdp"],
    },
    {
        "id": "av_uhd",
        "bat_name": "05_Baslat_Video_Ses_UHD.bat",
        "label_en": "5. Video + Audio — UHD (2160p50)",
        "label_tr": "5. Video + Sesler — UHD (2160p50)",
        "label_de": "5. Video + Audio — UHD (2160p50)",
        "pipeline": (
            "audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=97 ! "
            "udpsink host=239.100.2.1 port=5002 auto-multicast=true "
            "videotestsrc pattern=smpte is-live=true ! "
            "video/x-raw,format=UYVY,width=3840,height=2160,framerate=50/1 ! "
            "rtpvrawpay pt=96 ! udpsink host=239.100.1.1 port=5000 auto-multicast=true "
            "audiotestsrc wave=sine freq=440 volume=0.10 is-live=true ! "
            "audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=98 ! "
            "udpsink host=239.100.2.2 port=5004 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["06_Birlesik_UHD_Video_Ses1_Ses2.sdp"],
    },
    {
        "id": "video_720p25",
        "bat_name": "06_Baslat_Video_720p25_1GbE.bat",
        "label_en": "6. Video Only — 720p25 (fits 1 GbE, ~370 Mbps)",
        "label_tr": "6. Sadece Video — 720p25 (1 GbE icin, ~370 Mbps)",
        "label_de": "6. Nur Video — 720p25 (passt in 1 GbE, ~370 Mbps)",
        "pipeline": (
            "videotestsrc pattern=smpte is-live=true ! "
            "video/x-raw,format=UYVY,width=1280,height=720,framerate=25/1 ! "
            "rtpvrawpay pt=96 ! udpsink host=239.100.1.2 port=5010 auto-multicast=true"
        ),
        "sdp": EMBEDDED_SDP_FILES["07_Video_HD_720p25_1GbE.sdp"],
    },
]

def build_embedded_bat_content(profile: dict) -> str:
    gst_pf = r"C:\Program Files\gstreamer\1.0\msvc_x86_64\bin\gst-launch-1.0.exe"
    gst_c = r"C:\gstreamer\1.0\msvc_x86_64\bin\gst-launch-1.0.exe"
    lines = [
        "@echo off",
        f"title Technoscope ST 2110 - {profile['label_tr']}",
        'set "GST=gst-launch-1.0.exe"',
        f'if exist "{gst_c}" set "GST={gst_c}"',
        f'if exist "{gst_pf}" set "GST={gst_pf}"',
        r'if defined GSTREAMER_1_0_ROOT_MSVC_X86_64 if exist "%GSTREAMER_1_0_ROOT_MSVC_X86_64%bin\gst-launch-1.0.exe" set "GST=%GSTREAMER_1_0_ROOT_MSVC_X86_64%bin\gst-launch-1.0.exe"',
        f"echo {profile['label_tr']} baslatiliyor...",
        "echo Durdurmak icin Ctrl+C tuslarina basin veya pencereyi kapatin.",
        f'"%GST%" -v {profile["pipeline"]}',
        "pause",
    ]
    return "\r\n".join(lines) + "\r\n"


# =====================================================================
# TECHNOSCOPE CHANNEL LOGO (EMBEDDED ACTUAL KANAL LOGO.PNG)
# =====================================================================
CHANNEL_LOGO_B64 = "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"

def create_technoscope_logo_pixmap(size: int = 58) -> QPixmap:
    raw = base64.b64decode(CHANNEL_LOGO_B64)
    pm = QPixmap()
    pm.loadFromData(raw, "PNG")
    if not pm.isNull():
        return pm.scaled(size, size, Qt.AspectRatioMode.KeepAspectRatio, Qt.TransformationMode.SmoothTransformation)
    return pm

# =====================================================================
# MULTILINGUAL DICTIONARY (ENGLISH / TURKISH / GERMAN)
# =====================================================================
TRANSLATIONS = {
    "en": {
        "app_title": f"ST 2110 MultiViewer — {APP_BRAND} {APP_VERSION}",
        "tool_title": "ST 2110 MultiViewer",
        "tool_sub": "SMPTE ST 2110-20/30, NMOS IS-04, Dante & Multi-Output Monitor",
        "subtitle": "SMPTE ST 2110-20/30, NMOS IS-04, Dante & Multi-Output Monitor",
        "byline": f"by {APP_AUTHOR} · {APP_BRAND} · {APP_VERSION}",
        "contact": "Contact",
        "github": "GitHub",
        "manual_tip": "User Manual (EN / TR / DE)",
        "theme_toggle_tip": "Toggle Dark / Light Mode",
        "sec_io": "1. Network, NMOS & Outputs",
        "nic_label": "NIC:",
        "nic_auto": "Auto (Default Route)",
        "nmos_label": "NMOS Registry:",
        "btn_nmos_scan": "NMOS Scan",
        "audio_out_label": "Audio Out:",
        "audio_auto": "System Default",
        "vid_out_label": "Video / Card Out:",
        "vid_none": "None (Preview Only)",
        "monitor_prefix": "Monitor",
        "sec_grid": "2. MultiViewer Channels & Routing",
        "layout_label": "Grid:",
        "layout_2ch": "2 Channels (1x2)",
        "layout_4ch": "4 Channels (2x2)",
        "btn_save_preset": "Save Profile",
        "btn_load_preset": "Load Profile",
        "btn_stop_all": "Stop All",
        "ch_title": "CH {num}",
        "btn_load_sdp": "Load .SDP",
        "btn_start": "Start",
        "btn_test_gen": "Test Signal",
        "btn_stop": "Stop",
        "btn_copy_sdp": "Copy SDP",
        "btn_edit_sdp": "SDP",
        "btn_solo": "Solo",
        "btn_safe": "Safe",
        "btn_send_out": "Send Out",
                "ch_audio_out": "Audio Out:",
        "ch_astream": "Stream:",
        "ch_vid_out": "Video Out:",
        "btn_test_suite": "Test Suite & SDP",
        "btn_gst_check": "GStreamer Setup",
        "suite_title": "Embedded ST 2110 Test Generator, SDP Exporter & GStreamer Setup",
        "suite_desc": "Run the 6 built-in multicast test transmitters directly without external .bat files, export .BAT + .SDP files to any folder, or verify GStreamer runtime.",
        "btn_run_tx": "Start Stream",
        "btn_stop_tx": "Stop Stream",
        "btn_load_to_ch": "Load Matching SDP to Selected CH",
        "btn_export_pack": "Export All .BAT + .SDP Files...",
        "tx_running": "TRANSMITTING: {name}",
        "tx_stopped": "Test transmitter stopped.",
        "pack_exported": "Exported {bats} .BAT and {sdps} .SDP files to: {folder}",
        "gst_ok_msg": "GStreamer runtime is installed and ready:\n{path}",
        "gst_missing_prompt": "GStreamer runtime was not found on this PC.\n\nWould you like to open the official GStreamer download page to download and install the MSVC 64-bit runtime?",
        "status_idle": "IDLE — No Signal",
        "status_ready_sdp": "SDP READY — {info}",
        "status_playing": "LIVE — {info}",
        "status_test": "TEST GEN — SMPTE + 1 kHz",
        "status_error": "ERROR",
        "sdp_copied": "CH {num}: SDP copied to clipboard.",
        "no_sdp_copy": "CH {num}: No SDP loaded to copy.",
        "no_sdp_warn": "Please load an .SDP file or scan NMOS first.",
        "nmos_dialog_title": "NMOS IS-04 Stream Discovery",
        "nmos_scanning": "Scanning NMOS registry...",
        "nmos_found": "Found {count} active ST 2110 sender(s).",
        "nmos_err": "NMOS Connection Error: {err}",
        "btn_assign_ch": "Assign to Selected Channel",
        "btn_close": "Close",
        "sdp_dialog_title": "Select SMPTE ST 2110 SDP File",
        "sdp_parse_err": "Failed to parse SDP file:\n{err}",
        "sdp_editor_title": "CH {num} — SDP Inspector & Generator",
        "btn_apply_sdp": "Apply & Start",
        "btn_export_sdp": "Export .SDP",
        "btn_gen_template": "2110-20/30 Template",
        "preset_saved": "Profile saved to {path}",
        "preset_loaded": "Profile loaded from {path}",
        "gst_missing_err": "GStreamer error: {err}",
        "link_open_err": "Could not open link:\n{url}",
        "manual_title": f"{APP_BRAND} ST 2110 MultiViewer — User Manual",
        "manual_mode_dark": "Dark Manual",
        "manual_mode_light": "Light Manual",
        "ready_bar": f"Ready | {APP_BRAND} {APP_VERSION} | GStreamer {{ver}} | Shortcuts: 1-4 Solo, F11/DblClick Fullscreen"
    },
    "tr": {
        "app_title": f"ST 2110 MultiViewer — {APP_BRAND} {APP_VERSION}",
        "tool_title": "ST 2110 MultiViewer",
        "tool_sub": "SMPTE ST 2110-20/30, NMOS IS-04, Dante ve Çoklu Çıkış Monitörü",
        "subtitle": "SMPTE ST 2110-20/30, NMOS IS-04, Dante ve Çoklu Çıkış Monitörü",
        "byline": f"by {APP_AUTHOR} · {APP_BRAND} · {APP_VERSION}",
        "contact": "İletişim",
        "github": "GitHub",
        "manual_tip": "Kullanma Kılavuzu (EN / TR / DE)",
        "theme_toggle_tip": "Koyu / Açık Mod Geçişi",
        "sec_io": "1. Ağ Kartı, NMOS ve Ses / Video Çıkışları",
        "nic_label": "Ağ Kartı (NIC):",
        "nic_auto": "Otomatik (Varsayılan)",
        "nmos_label": "NMOS Registry:",
        "btn_nmos_scan": "NMOS Tara",
        "audio_out_label": "Ses Çıkışı:",
        "audio_auto": "Sistem Varsayılanı",
        "vid_out_label": "Video / Kart Çıkışı:",
        "vid_none": "Yok (Yalnızca Önizleme)",
        "monitor_prefix": "Monitör",
        "sec_grid": "2. MultiViewer Kanalları ve Yönlendirme",
        "layout_label": "Izgara:",
        "layout_2ch": "2 Kanal (1x2)",
        "layout_4ch": "4 Kanal (2x2)",
        "btn_save_preset": "Profil Kaydet",
        "btn_load_preset": "Profil Yükle",
        "btn_stop_all": "Tümünü Durdur",
        "ch_title": "KANAL {num}",
        "btn_load_sdp": ".SDP Yükle",
        "btn_start": "Başlat",
        "btn_test_gen": "Test Sinyali",
        "btn_stop": "Durdur",
        "btn_copy_sdp": "SDP Kopyala",
        "btn_edit_sdp": "SDP",
        "btn_solo": "Solo",
        "btn_safe": "Safe",
        "btn_send_out": "Çıkışa Ver",
                "ch_audio_out": "Ses Çıkışı:",
        "ch_astream": "Akış:",
        "ch_vid_out": "Video Out:",
        "btn_test_suite": "Test Paketi & SDP",
        "btn_gst_check": "GStreamer Kurulum",
        "suite_title": "Gömülü ST 2110 Test Üreteci, SDP Kopyalayıcı ve GStreamer Kurulumu",
        "suite_desc": "Harici .bat dosyasına ihtiyaç duymadan 6 gömülü test yayınını doğrudan başlatın, tüm .BAT + .SDP dosyalarını istediğiniz klasöre çıkarın veya GStreamer kurulumunu doğrulayın.",
        "btn_run_tx": "Yayını Başlat",
        "btn_stop_tx": "Yayını Durdur",
        "btn_load_to_ch": "Uyumlu SDP'yi Seçili Kanala Yükle",
        "btn_export_pack": "Tüm .BAT + .SDP Dosyalarını Klasöre Çıkar...",
        "tx_running": "YAYINDA: {name}",
        "tx_stopped": "Test yayını durduruldu.",
        "pack_exported": "{bats} adet .BAT ve {sdps} adet .SDP dosyası kopyalandı: {folder}",
        "gst_ok_msg": "GStreamer kurulu ve kullanıma hazır:\n{path}",
        "gst_missing_prompt": "Bu bilgisayarda GStreamer kurulu bulunamadı.\n\nKurulum dosyasını indirmek için resmi GStreamer indirme sayfasını tarayıcıda açmak ister misiniz?",
        "status_idle": "BOŞTA — Sinyal Yok",
        "status_ready_sdp": "SDP HAZIR — {info}",
        "status_playing": "CANLI — {info}",
        "status_test": "TEST ÜRETECİ — SMPTE + 1 kHz",
        "status_error": "HATA",
        "sdp_copied": "Kanal {num}: SDP içeriği panoya kopyalandı.",
        "no_sdp_copy": "Kanal {num}: Kopyalanacak yüklü SDP yok.",
        "no_sdp_warn": "Önce bir .SDP dosyası yükleyin veya NMOS taraması yapın.",
        "nmos_dialog_title": "NMOS IS-04 Akış Keşfi",
        "nmos_scanning": "NMOS sunucusu taranıyor...",
        "nmos_found": "{count} adet aktif ST 2110 kaynağı bulundu.",
        "nmos_err": "NMOS Bağlantı Hatası: {err}",
        "btn_assign_ch": "Seçili Kanala Ata",
        "btn_close": "Kapat",
        "sdp_dialog_title": "SMPTE ST 2110 SDP Dosyası Seç",
        "sdp_parse_err": "SDP dosyası okunamadı:\n{err}",
        "sdp_editor_title": "Kanal {num} — SDP İnceleyici ve Üretici",
        "btn_apply_sdp": "Uygula ve Başlat",
        "btn_export_sdp": ".SDP Kaydet",
        "btn_gen_template": "2110-20/30 Şablonu",
        "preset_saved": "Profil kaydedildi: {path}",
        "preset_loaded": "Profil yüklendi: {path}",
        "gst_missing_err": "GStreamer hatası: {err}",
        "link_open_err": "Bağlantı açılamadı:\n{url}",
        "manual_title": f"{APP_BRAND} ST 2110 MultiViewer — Kullanma Kılavuzu",
        "manual_mode_dark": "Koyu Kılavuz",
        "manual_mode_light": "Açık Kılavuz",
        "ready_bar": f"Hazır | {APP_BRAND} {APP_VERSION} | GStreamer {{ver}} | Kısayollar: 1-4 Solo, F11/Çift Tık Tam Ekran"
    },
    "de": {
        "app_title": f"ST 2110 MultiViewer — {APP_BRAND} {APP_VERSION}",
        "tool_title": "ST 2110 MultiViewer",
        "tool_sub": "SMPTE ST 2110-20/30, NMOS IS-04, Dante & Multi-Ausgangsmonitor",
        "subtitle": "SMPTE ST 2110-20/30, NMOS IS-04, Dante & Multi-Ausgangsmonitor",
        "byline": f"by {APP_AUTHOR} · {APP_BRAND} · {APP_VERSION}",
        "contact": "Kontakt",
        "github": "GitHub",
        "manual_tip": "Benutzerhandbuch (EN / TR / DE)",
        "theme_toggle_tip": "Dunkel- / Hellmodus umschalten",
        "sec_io": "1. Netzwerk, NMOS & Audio-/Video-Ausgänge",
        "nic_label": "Netzwerkkarte:",
        "nic_auto": "Automatisch (Standard)",
        "nmos_label": "NMOS-Registry:",
        "btn_nmos_scan": "NMOS Scan",
        "audio_out_label": "Audio-Ausgang:",
        "audio_auto": "Systemstandard",
        "vid_out_label": "Video- / Kartenausgang:",
        "vid_none": "Kein (Nur Vorschau)",
        "monitor_prefix": "Monitor",
        "sec_grid": "2. MultiViewer-Kanäle & Routing",
        "layout_label": "Raster:",
        "layout_2ch": "2 Kanäle (1x2)",
        "layout_4ch": "4 Kanäle (2x2)",
        "btn_save_preset": "Profil speichern",
        "btn_load_preset": "Profil laden",
        "btn_stop_all": "Alle stoppen",
        "ch_title": "KANAL {num}",
        "btn_load_sdp": ".SDP Laden",
        "btn_start": "Start",
        "btn_test_gen": "Testsignal",
        "btn_stop": "Stopp",
        "btn_copy_sdp": "SDP kopieren",
        "btn_edit_sdp": "SDP",
        "btn_solo": "Solo",
        "btn_safe": "Safe",
        "btn_send_out": "Ausgeben",
                "ch_audio_out": "Audio-Ausgang:",
        "ch_astream": "Stream:",
        "ch_vid_out": "Video Out:",
        "btn_test_suite": "Test-Suite & SDP",
        "btn_gst_check": "GStreamer-Setup",
        "suite_title": "Integrierter ST 2110 Testgenerator, SDP-Export & GStreamer-Setup",
        "suite_desc": "Starten Sie die 6 integrierten Multicast-Teststreams direkt ohne externe .bat-Dateien, exportieren Sie .BAT + .SDP-Dateien oder prüfen Sie GStreamer.",
        "btn_run_tx": "Stream starten",
        "btn_stop_tx": "Stream stoppen",
        "btn_load_to_ch": "Passendes SDP in gewählten Kanal laden",
        "btn_export_pack": "Alle .BAT + .SDP Dateien exportieren...",
        "tx_running": "SENDET: {name}",
        "tx_stopped": "Test-Sender gestoppt.",
        "pack_exported": "{bats} .BAT- und {sdps} .SDP-Dateien exportiert nach: {folder}",
        "gst_ok_msg": "GStreamer-Runtime ist installiert und bereit:\n{path}",
        "gst_missing_prompt": "GStreamer wurde auf diesem PC nicht gefunden.\n\nMöchten Sie die offizielle GStreamer-Downloadseite im Browser öffnen?",
        "status_idle": "BEREIT — Kein Signal",
        "status_ready_sdp": "SDP BEREIT — {info}",
        "status_playing": "LIVE — {info}",
        "status_test": "TESTGEN — SMPTE + 1 kHz",
        "status_error": "FEHLER",
        "sdp_copied": "Kanal {num}: SDP in die Zwischenablage kopiert.",
        "no_sdp_copy": "Kanal {num}: Kein geladenes SDP zum Kopieren.",
        "no_sdp_warn": "Bitte laden Sie zuerst eine .SDP-Datei oder scannen Sie NMOS.",
        "nmos_dialog_title": "NMOS IS-04 Stream-Erkennung",
        "nmos_scanning": "NMOS-Registry wird durchsucht...",
        "nmos_found": "{count} aktive ST 2110 Sender gefunden.",
        "nmos_err": "NMOS-Verbindungsfehler: {err}",
        "btn_assign_ch": "Ausgewähltem Kanal zuweisen",
        "btn_close": "Schließen",
        "sdp_dialog_title": "SMPTE ST 2110 SDP-Datei auswählen",
        "sdp_parse_err": "SDP-Datei konnte nicht gelesen werden:\n{err}",
        "sdp_editor_title": "Kanal {num} — SDP-Inspektor & Generator",
        "btn_apply_sdp": "Anwenden & Starten",
        "btn_export_sdp": ".SDP speichern",
        "btn_gen_template": "2110-20/30 Vorlage",
        "preset_saved": "Profil gespeichert unter {path}",
        "preset_loaded": "Profil geladen aus {path}",
        "gst_missing_err": "GStreamer-Fehler: {err}",
        "link_open_err": "Link konnte nicht geöffnet werden:\n{url}",
        "manual_title": f"{APP_BRAND} ST 2110 MultiViewer — Benutzerhandbuch",
        "manual_mode_dark": "Dunkles Handbuch",
        "manual_mode_light": "Helles Handbuch",
        "ready_bar": f"Bereit | {APP_BRAND} {APP_VERSION} | GStreamer {{ver}} | Kürzel: 1-4 Solo, F11/Doppelklick Vollbild"
    }
}

# =====================================================================
# 3-LANGUAGE USER MANUAL HTML CONTENT (EN / TR / DE)
# =====================================================================
MANUAL_HTML = {
    "en": """
    <h2>Technoscope ST 2110 MultiViewer (v2.03) — Comprehensive User Manual</h2>
    <h3>1. Network Card (NIC) &amp; Auto NMOS Registry</h3>
    <p>Select the network interface connected to your ST 2110 media network from <b>NIC</b>. Multicast IGMP subscriptions bind directly to the selected interface, and the <b>NMOS Registry</b> address updates automatically to match that subnet (you can also edit it manually and click <b>NMOS Scan</b> to discover IS-04 senders).</p>
    <h3>2. SDP Loading, Playback, Copying &amp; Editor</h3>
    <ul>
      <li><b>Load .SDP:</b> Loads an existing SMPTE ST 2110 <code>.sdp</code> file and starts the stream.</li>
      <li><b>Start:</b> Restarts or replays the currently loaded SDP stream after changing NIC, audio sink, or video output.</li>
      <li><b>Test Signal:</b> Generates a local SMPTE color bar + 1 kHz sine tone to verify video/audio routing without a network feed.</li>
      <li><b>Copy SDP:</b> Copies the full active/loaded SDP text to the Windows clipboard with a status bar confirmation.</li>
      <li><b>SDP (Inspector &amp; Generator):</b> Inspects or edits raw SDP lines (<code>c=</code>, <code>m=video</code>, <code>m=audio</code>, <code>a=fmtp</code>) or generates a ready ST 2110-20/30 template.</li>
      <li><b>Stop / Stop All:</b> Stops the selected channel or all active pipelines and external output windows.</li>
    </ul>
    <h3>3. Audio Output (Including Dante), VU Meters &amp; Channel Solo</h3>
    <p>Select your playback endpoint from <b>Audio Out</b> (including <b>Dante Virtual Soundcard</b> when installed). Use <b>Solo</b> on any channel card—or number keys <b>1–4</b>—to route audio exclusively to that channel while monitoring live L/R levels on the vertical VU meter.</p>
    <h3>4. External Monitor, Video/Card Out &amp; Send Out</h3>
    <p>Choose a physical monitor (<b>Monitor 1 / Monitor 2...</b>) or detected hardware/card output under <b>Video / Card Out</b>. Click <b>Send Out</b>, double-click the video canvas, or press <b>F11</b> to send the channel output (press <b>Esc</b> or double-click to exit fullscreen).</p>
    <h3>5. Profiles (.JSON), Themes &amp; Clean Exit</h3>
    <p>Save and restore full multi-channel SDP and solo configurations via <b>Save Profile</b> and <b>Load Profile</b>. Switch between Dark and Light mode anytime using the theme button; closing the application cleanly releases pipelines and temporary runtime directories.</p>
    """,
    "tr": """
    <h2>Technoscope ST 2110 MultiViewer (v2.03) — Kapsamlı Kullanma Kılavuzu</h2>
    <h3>1. Ağ Kartı (NIC) ve Otomatik NMOS Registry</h3>
    <p>Üst bölümdeki <b>Ağ Kartı (NIC)</b> açılır kutusundan ST 2110 yayın ağınıza bağlı kartı seçin. Multicast IGMP katılımları seçili ağ kartına bağlanır ve <b>NMOS Registry</b> adresi seçilen kartın alt ağına göre otomatik güncellenir (isterseniz adresi elle değiştirip <b>NMOS Tara</b> ile IS-04 kaynaklarını arayabilirsiniz).</p>
    <h3>2. .SDP Yükleme, Başlatma, Panoya Kopyalama ve SDP Düzenleyici</h3>
    <ul>
      <li><b>.SDP Yükle:</b> Bilgisayarınızdaki SMPTE ST 2110 <code>.sdp</code> dosyasını yükler ve yayını başlatır.</li>
      <li><b>Başlat:</b> Ağ kartı, ses çıkışı veya video hedefi değiştirdikten sonra yüklü SDP yayınını yeniden başlatır.</li>
      <li><b>Test Sinyali:</b> Ağ akışı olmadan SMPTE bar + 1 kHz test tonu üreterek görüntü ve ses yolunu doğrular.</li>
      <li><b>SDP Kopyala:</b> Yüklü veya aktif SDP metninin tamamını tek tıkla panoya kopyalar ve alt çubukta bildirir.</li>
      <li><b>SDP (İnceleyici ve Üretici):</b> SDP satırlarını (<code>c=</code>, <code>m=video</code>, <code>m=audio</code>, <code>a=fmtp</code>) incelemenize, düzenlemenize veya hazır ST 2110-20/30 şablonu üretmenize olanak tanır.</li>
      <li><b>Durdur / Tümünü Durdur:</b> Seçili kanalı veya tüm açık akışları ve çıkış pencerelerini güvenli biçimde durdurur.</li>
    </ul>
    <h3>3. Ses Çıkışı (Dante Dahil), VU Metre ve Kanal Solo</h3>
    <p><b>Ses Çıkışı</b> listesinden sistemdeki ses cihazlarını (varsa <b>Dante Virtual Soundcard</b> dahil) seçebilirsiniz. Her kanal kartındaki <b>Solo</b> düğmesi veya klavyedeki <b>1–4</b> tuşları sesi yalnızca seçili kanala verir; sağdaki dikey VU metre L/R seviyelerini gösterir.</p>
    <h3>4. Harici Monitör, Video/Kart Çıkışı ve Çıkışa Ver</h3>
    <p><b>Video / Kart Çıkışı</b> menüsünden bağlı bir monitörü (<b>Monitör 1 / Monitör 2...</b>) veya sistemde algılanan kart çıkışını seçin. <b>Çıkışa Ver</b> düğmesine basın, görüntü alanına çift tıklayın veya <b>F11</b> kullanın (tam ekrandan çıkmak için <b>Esc</b> veya çift tık yapabilirsiniz).</p>
    <h3>5. Profiller (.JSON), Koyu/Açık Tema ve Temiz Kapanış</h3>
    <p>Kanal SDP'lerini ve Solo durumlarını <b>Profil Kaydet</b> ve <b>Profil Yükle</b> ile <code>.json</code> olarak saklayıp geri çağırabilirsiniz. Üstteki tema düğmesiyle Koyu ve Açık mod arasında geçiş yapabilirsiniz; uygulama kapatıldığında akışlar ve geçici çalışma klasörleri temizlenir.</p>
    """,
    "de": """
    <h2>Technoscope ST 2110 MultiViewer (v2.03) — Ausführliches Benutzerhandbuch</h2>
    <h3>1. Netzwerkkarte (NIC) &amp; Automatische NMOS-Registry</h3>
    <p>Wählen Sie unter <b>Netzwerkkarte</b> die Schnittstelle Ihres ST-2110-Netzwerks. Multicast-IGMP nutzt diese Karte, und die <b>NMOS-Registry</b>-Adresse wird automatisch an das Subnetz angepasst (manuelle Anpassung und <b>NMOS Scan</b> für IS-04-Sender sind ebenfalls möglich).</p>
    <h3>2. .SDP Laden, Starten, Kopieren &amp; SDP-Editor</h3>
    <ul>
      <li><b>.SDP Laden:</b> Lädt eine SMPTE ST 2110 <code>.sdp</code>-Datei und startet den Stream.</li>
      <li><b>Start:</b> Startet den geladenen SDP-Stream nach Änderungen an NIC, Audio oder Ausgang neu.</li>
      <li><b>Testsignal:</b> Erzeugt SMPTE-Farbbalken + 1-kHz-Sinuston zum lokalen Testen von Bild und Ton.</li>
      <li><b>SDP kopieren:</b> Kopiert den vollständigen SDP-Inhalt in die Zwischenablage.</li>
      <li><b>SDP (Inspektor &amp; Generator):</b> Zeigt und bearbeitet SDP-Zeilen oder erzeugt eine ST-2110-20/30-Vorlage.</li>
      <li><b>Stopp / Alle stoppen:</b> Stoppt den Kanal bzw. alle aktiven Pipelines und Ausgabefenster.</li>
    </ul>
    <h3>3. Audio-Ausgang (inkl. Dante), VU-Meter &amp; Kanal-Solo</h3>
    <p>Wählen Sie unter <b>Audio-Ausgang</b> ein Audiogerät (einschließlich <b>Dante Virtual Soundcard</b>). Mit <b>Solo</b> oder den Tasten <b>1–4</b> hören Sie gezielt den gewünschten Kanal mit L/R-Pegelanzeige.</p>
    <h3>4. Externer Monitor, Video-/Kartenausgang &amp; Ausgeben</h3>
    <p>Wählen Sie unter <b>Video- / Kartenausgang</b> einen Monitor oder einen erkannten Kartenausgang und klicken Sie auf <b>Ausgeben</b>, doppelklicken Sie auf das Bild oder drücken Sie <b>F11</b> (Beenden mit <b>Esc</b> oder Doppelklick).</p>
    <h3>5. Profile (.JSON), Designs &amp; Sauberes Beenden</h3>
    <p>Speichern und laden Sie Kanal- und Solo-Setups über <b>Profil speichern / Profil laden</b> im <code>.json</code>-Format und wechseln Sie zwischen Dunkel- und Hellmodus.</p>
    """
}

# =====================================================================
# DARK & LIGHT THEME STYLESHEETS (MATCHING TECHNOSCOPE CLUB UI)
# =====================================================================
THEMES = {
    "dark": """
        QMainWindow, QDialog { background-color: #181a1f; color: #e6e8ec; }
        QWidget { color: #e6e8ec; font-family: 'Segoe UI', Arial, sans-serif; font-size: 12px; }
        QFrame#HeaderCard {
            background-color: #1e2128;
            border: 1px solid #2e333d;
            border-radius: 6px;
        }
        QFrame#SectionBox {
            background-color: #1e2128;
            border: 1px solid #2f3540;
            border-radius: 6px;
        }
        QLabel#SectionTitle {
            color: #9aa2b1;
            font-weight: 700;
            font-size: 11px;
        }
        QFrame#ChannelCard {
            background-color: #20242c;
            border: 1px solid #323846;
            border-radius: 6px;
        }
        QFrame#ChannelCard[selected="true"] {
            border: 2px solid #2b82d9;
            background-color: #232934;
        }
        QPushButton {
            background-color: #2a2f3a;
            border: 1px solid #3d4452;
            border-radius: 4px;
            padding: 4px 10px;
            font-weight: 600;
            color: #eef1f5;
        }
        QPushButton:hover { background-color: #343b49; border-color: #4ea1ff; }
        QPushButton:checked { background-color: #1f5fa8; border-color: #5ab2ff; color: #ffffff; }
        QPushButton#PrimaryBtn {
            background-color: #2667b8;
            border: 1px solid #3d82d6;
            color: #ffffff;
        }
        QPushButton#PrimaryBtn:hover { background-color: #2f77cf; }
        QPushButton#StartBtn {
            background-color: #1e7e46;
            border: 1px solid #2ea45f;
            color: #ffffff;
        }
        QPushButton#StartBtn:hover { background-color: #249353; }
        QPushButton#DangerBtn {
            background-color: #8f2626;
            border: 1px solid #b83737;
            color: #ffffff;
        }
        QPushButton#DangerBtn:hover { background-color: #a62d2d; }
        QPushButton#IconMiniBtn {
            background-color: #262b35;
            border: 1px solid #3c4352;
            border-radius: 4px;
            padding: 2px 7px;
            font-weight: 700;
        }
        QPushButton#IconMiniBtn:hover { border-color: #5ab2ff; }
        QPushButton#YtBadge {
            background-color: #cc181e; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QPushButton#IgBadge {
            background-color: #c13584; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QPushButton#FbBadge {
            background-color: #1877f2; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QLineEdit, QComboBox, QListWidget, QPlainTextEdit {
            background-color: #14171d;
            border: 1px solid #363d4b;
            border-radius: 4px;
            padding: 3px 7px;
            color: #f1f3f6;
        }
        QComboBox:hover, QLineEdit:focus { border-color: #3d82d6; }
        QStatusBar {
            background-color: #15181e;
            color: #9ba3b0;
            border-top: 1px solid #2a2f3a;
        }
    """,
    "light": """
        QMainWindow, QDialog { background-color: #eef1f5; color: #1b2028; }
        QWidget { color: #1b2028; font-family: 'Segoe UI', Arial, sans-serif; font-size: 12px; }
        QFrame#HeaderCard {
            background-color: #ffffff;
            border: 1px solid #cfd6e0;
            border-radius: 6px;
        }
        QFrame#SectionBox {
            background-color: #ffffff;
            border: 1px solid #d3dae4;
            border-radius: 6px;
        }
        QLabel#SectionTitle {
            color: #5b6575;
            font-weight: 700;
            font-size: 11px;
        }
        QFrame#ChannelCard {
            background-color: #ffffff;
            border: 1px solid #cbd3de;
            border-radius: 6px;
        }
        QFrame#ChannelCard[selected="true"] {
            border: 2px solid #1d6fd1;
            background-color: #f7faff;
        }
        QPushButton {
            background-color: #e6ebf2;
            border: 1px solid #b5c0cf;
            border-radius: 4px;
            padding: 4px 10px;
            font-weight: 600;
            color: #1b2028;
        }
        QPushButton:hover { background-color: #d9e1ec; border-color: #1d6fd1; }
        QPushButton:checked { background-color: #1d6fd1; border-color: #1558a8; color: #ffffff; }
        QPushButton#PrimaryBtn {
            background-color: #1d6fd1;
            border: 1px solid #1558a8;
            color: #ffffff;
        }
        QPushButton#PrimaryBtn:hover { background-color: #1962ba; }
        QPushButton#StartBtn {
            background-color: #1e874b;
            border: 1px solid #166a3a;
            color: #ffffff;
        }
        QPushButton#StartBtn:hover { background-color: #187440; }
        QPushButton#DangerBtn {
            background-color: #c63636;
            border: 1px solid #9f2727;
            color: #ffffff;
        }
        QPushButton#DangerBtn:hover { background-color: #b12c2c; }
        QPushButton#IconMiniBtn {
            background-color: #eef2f7;
            border: 1px solid #bcc6d4;
            border-radius: 4px;
            padding: 2px 7px;
            font-weight: 700;
            color: #1b2028;
        }
        QPushButton#IconMiniBtn:hover { border-color: #1d6fd1; }
        QPushButton#YtBadge {
            background-color: #cc181e; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QPushButton#IgBadge {
            background-color: #c13584; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QPushButton#FbBadge {
            background-color: #1877f2; border: none; border-radius: 3px;
            color: #ffffff; font-weight: 700; font-size: 10px; padding: 2px 7px;
        }
        QLineEdit, QComboBox, QListWidget, QPlainTextEdit {
            background-color: #f8fafc;
            border: 1px solid #bcc6d4;
            border-radius: 4px;
            padding: 3px 7px;
            color: #1b2028;
        }
        QComboBox:hover, QLineEdit:focus { border-color: #1d6fd1; }
        QStatusBar {
            background-color: #e4e9f0;
            color: #3c4654;
            border-top: 1px solid #c5cedb;
        }
    """
}

# =====================================================================
# NETWORK INTERFACES, AUDIO OUTPUTS & EXTERNAL VIDEO/CARD TARGETS
# =====================================================================
def get_network_interfaces() -> list[dict]:
    results = []
    try:
        for iface in QNetworkInterface.allInterfaces():
            flags = iface.flags()
            if not (flags & QNetworkInterface.InterfaceFlag.IsUp):
                continue
            if flags & QNetworkInterface.InterfaceFlag.IsLoopBack:
                continue
            human_name = iface.humanReadableName() or iface.name()
            for entry in iface.addressEntries():
                ip_obj = entry.ip()
                if ip_obj.protocol() == QAbstractSocket.NetworkLayerProtocol.IPv4Protocol:
                    ip_str = ip_obj.toString()
                    if ip_str and not ip_str.startswith("127."):
                        parts = ip_str.split(".")
                        suggested_nmos = f"http://{parts[0]}.{parts[1]}.{parts[2]}.10:8080" if len(parts) == 4 else "http://192.168.10.10:8080"
                        results.append({
                            "label": f"{human_name} ({ip_str})",
                            "ip": ip_str,
                            "human_name": human_name,
                            "sys_name": iface.name(),
                            "suggested_nmos": suggested_nmos
                        })
    except Exception:
        pass
    return results

_AUDIO_DEV_CACHE: list[dict] | None = None
_VIDEO_CARD_CACHE: list[dict] | None = None
_SINK_PRIORITY = {"wasapi2sink": 0, "wasapisink": 1, "directsoundsink": 2}
_LAUNCH_DEVICE_RE = re.compile(r'!\s*(\w+sink)\b[^\n]*?\bdevice="([^"]+)"')
_NAME_RE = re.compile(r"^\s*name\s*:\s*(.+?)\s*$", re.M)


def _device_monitor_blocks(dev_class: str) -> list[str]:
    exe = find_gst_tool("gst-device-monitor-1.0")
    if not exe:
        return []
    _rc, out = run_gst_tool([exe, dev_class], timeout=12.0)
    return out.split("Device found:")[1:]


def get_windows_audio_outputs(refresh: bool = False) -> list[dict]:
    """Audio endpoints as GStreamer sees them:
    [{'label': 'Speakers (...)', 'element': 'wasapi2sink', 'device': '<id>'}].
    The device id is what wasapi(2)sink expects (not the friendly name)."""
    global _AUDIO_DEV_CACHE
    if _AUDIO_DEV_CACHE is not None and not refresh:
        return _AUDIO_DEV_CACHE
    best: dict[str, dict] = {}
    for block in _device_monitor_blocks("Audio/Sink"):
        m_name = _NAME_RE.search(block)
        m_sink = _LAUNCH_DEVICE_RE.search(block)
        if not m_name or not m_sink:
            continue
        element = m_sink.group(1)
        if element not in _SINK_PRIORITY:
            continue
        label = m_name.group(1)
        entry = {"label": label, "element": element, "device": m_sink.group(2)}
        prev = best.get(label)
        if prev is None or _SINK_PRIORITY[element] < _SINK_PRIORITY[prev["element"]]:
            best[label] = entry
    _AUDIO_DEV_CACHE = sorted(best.values(), key=lambda d: d["label"].lower())
    return _AUDIO_DEV_CACHE


def detect_external_video_cards(refresh: bool = False) -> list[dict]:
    """Only real playout hardware (DeckLink). GPUs are not listed any more:
    'Card Out: <GPU>' only ever opened a fullscreen window."""
    global _VIDEO_CARD_CACHE
    if _VIDEO_CARD_CACHE is not None and not refresh:
        return _VIDEO_CARD_CACHE
    cards: list[dict] = []
    seen: set[int] = set()
    for block in _device_monitor_blocks("Video/Sink"):
        if "decklink" not in block.lower():
            continue
        m_num = re.search(r"device-number=(\d+)", block)
        if not m_num:
            continue
        num = int(m_num.group(1))
        if num in seen:
            continue
        seen.add(num)
        m_name = _NAME_RE.search(block)
        name = m_name.group(1) if m_name else "DeckLink"
        cards.append({"kind": "decklink", "device_number": num, "label": f"DeckLink: {name} (#{num})"})
    if not cards:
        exe = find_gst_tool("gst-inspect-1.0")
        if exe:
            rc, _ = run_gst_tool([exe, "--exists", "decklinkvideosink"], timeout=6.0)
            if rc == 0:
                cards.append({"kind": "decklink", "device_number": 0, "label": "DeckLink Out #0"})
    _VIDEO_CARD_CACHE = cards
    return cards

# =====================================================================
# SDP PARSER & GENERATOR (SMPTE ST 2110-20 / ST 2110-30)
# =====================================================================
def parse_sdp(sdp_text: str) -> dict:
    """Parses session name, the first video and ALL audio streams.
    info['audios'] is a list (ST 2110-30 senders often have 2+ audio m-lines);
    info['audio'] stays as the first one for compatibility."""
    info = {"session_name": "ST 2110 Stream", "video": None, "audio": None, "audios": []}
    current = None
    default_ip = None

    for raw_line in sdp_text.splitlines():
        line = raw_line.strip()
        if line.startswith("s="):
            info["session_name"] = line[2:].strip() or "ST 2110 Stream"
        elif line.startswith("c=IN IP4 "):
            parts_c = line.split()
            if len(parts_c) >= 3:
                ip_part = parts_c[2].split("/")[0]
                if current is None:
                    default_ip = ip_part
                else:
                    current["ip"] = ip_part
        elif line.startswith("m=video "):
            parts = line.split()
            current = {
                "_kind": "video",
                "ip": default_ip,
                "port": int(parts[1]),
                "pt": int(parts[3]) if len(parts) > 3 else 96,
                "width": 1920,
                "height": 1080,
                "fps": "50",
                "sampling": "YCbCr-4:2:2",
                "depth": "10",
            }
            if info["video"] is None:
                info["video"] = current
        elif line.startswith("m=audio "):
            parts = line.split()
            current = {
                "_kind": "audio",
                "ip": default_ip,
                "port": int(parts[1]),
                "pt": int(parts[3]) if len(parts) > 3 else 97,
                "rate": 48000,
                "channels": 2,
                "encoding": "L24",
            }
            info["audios"].append(current)
        elif line.startswith("m="):
            current = {"_kind": "other"}
        elif line.startswith("a=rtpmap:") and current and current.get("_kind") == "audio":
            m = re.search(r"a=rtpmap:\d+\s+(L\d+)/(\d+)(?:/(\d+))?", line)
            if m:
                current["encoding"] = m.group(1)
                current["rate"] = int(m.group(2))
                current["channels"] = int(m.group(3)) if m.group(3) else 2
        elif line.startswith("a=fmtp:") and current and current.get("_kind") == "video":
            w = re.search(r"width=(\d+)", line)
            h = re.search(r"height=(\d+)", line)
            s = re.search(r"sampling=([^;\s]+)", line)
            d = re.search(r"depth=(\d+)", line)
            f = re.search(r"exactframerate=([\d/]+)", line)
            if w:
                current["width"] = int(w.group(1))
            if h:
                current["height"] = int(h.group(1))
            if s:
                current["sampling"] = s.group(1).strip()
            if d:
                current["depth"] = d.group(1).strip()
            if f:
                current["fps"] = f.group(1)

    for med in [info["video"], *info["audios"]]:
        if med and not med.get("ip"):
            med["ip"] = default_ip
    info["audio"] = info["audios"][0] if info["audios"] else None
    return info

def build_sample_sdp(ch_num: int = 1) -> str:
    return (
        f"v=0\n"
        f"o=- {1000 + ch_num} 1 IN IP4 192.168.10.20\n"
        f"s=Technoscope CH{ch_num} 1080p50\n"
        f"t=0 0\n"
        f"m=video {5000 + (ch_num - 1) * 10} RTP/AVP 96\n"
        f"c=IN IP4 239.100.1.{ch_num}/64\n"
        f"a=rtpmap:96 raw/90000\n"
        f"a=fmtp:96 sampling=YCbCr-4:2:2; width=1920; height=1080; depth=10; exactframerate=50\n"
        f"m=audio {5002 + (ch_num - 1) * 10} RTP/AVP 97\n"
        f"c=IN IP4 239.100.2.{ch_num}/64\n"
        f"a=rtpmap:97 L24/48000/2\n"
    )

# =====================================================================
# FIXED-ASPECT / NON-DISTORTING IN-CARD CANVAS + SAFE AREA OVERLAY
# =====================================================================
class VideoCanvas(QWidget):
    double_clicked = pyqtSignal()

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setMinimumHeight(175)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Expanding)
        self._last_pixmap: QPixmap | None = None
        self.show_safe_area = False

    def set_frame_rgb(self, raw_bytes: bytes, width: int, height: int):
        qimg = QImage(raw_bytes, width, height, width * 3, QImage.Format.Format_RGB888).copy()
        self._last_pixmap = QPixmap.fromImage(qimg)
        self.update()

    def clear_frame(self):
        self._last_pixmap = None
        self.update()

    def mouseDoubleClickEvent(self, event):
        self.double_clicked.emit()
        super().mouseDoubleClickEvent(event)

    def paintEvent(self, event):
        p = QPainter(self)
        p.setRenderHint(QPainter.RenderHint.Antialiasing)
        w, h = self.width(), self.height()

        p.fillRect(0, 0, w, h, QColor("#05070a"))
        p.setPen(QPen(QColor("#262d3a"), 1))
        p.drawRoundedRect(QRectF(0.5, 0.5, w - 1, h - 1), 4, 4)

        draw_rect = QRectF(2, 2, max(1, w - 4), max(1, h - 4))
        if self._last_pixmap is not None and not self._last_pixmap.isNull():
            scaled = self._last_pixmap.scaled(
                int(draw_rect.width()),
                int(draw_rect.height()),
                Qt.AspectRatioMode.KeepAspectRatio,
                Qt.TransformationMode.SmoothTransformation
            )
            x = draw_rect.x() + (draw_rect.width() - scaled.width()) / 2.0
            y = draw_rect.y() + (draw_rect.height() - scaled.height()) / 2.0
            p.drawPixmap(int(x), int(y), scaled)
            draw_rect = QRectF(x, y, scaled.width(), scaled.height())

        if self.show_safe_area:
            p.setPen(QPen(QColor(255, 200, 40, 170), 1, Qt.PenStyle.DashLine))
            p.drawRect(draw_rect.adjusted(draw_rect.width() * 0.05, draw_rect.height() * 0.05,
                                         -draw_rect.width() * 0.05, -draw_rect.height() * 0.05))
            cx, cy = draw_rect.center().x(), draw_rect.center().y()
            p.setPen(QPen(QColor(56, 189, 248, 190), 1))
            p.drawLine(int(cx - 12), int(cy), int(cx + 12), int(cy))
            p.drawLine(int(cx), int(cy - 12), int(cx), int(cy + 12))

        p.end()

# =====================================================================
# EXTERNAL MONITOR FULLSCREEN WINDOW
# =====================================================================
class ExternalMonitorWindow(QWidget):
    closed = pyqtSignal()

    def __init__(self, title: str, show_safe: bool = False):
        super().__init__(None, Qt.WindowType.Window)
        self.setWindowTitle(title)
        self.setAttribute(Qt.WidgetAttribute.WA_DeleteOnClose, True)
        self.setStyleSheet("background-color: #000000;")
        self._pixmap: QPixmap | None = None
        self._closed_flag = False
        self.show_safe_area = show_safe
        QShortcut(QKeySequence(Qt.Key.Key_Escape), self, activated=self.close)

    def set_frame_rgb(self, raw_bytes: bytes, width: int, height: int):
        if self._closed_flag or not raw_bytes or width <= 0 or height <= 0:
            return
        if len(raw_bytes) < width * height * 3:
            return
        try:
            qimg = QImage(raw_bytes, width, height, width * 3, QImage.Format.Format_RGB888).copy()
            if not qimg.isNull():
                self._pixmap = QPixmap.fromImage(qimg)
                self.update()
        except Exception:
            pass

    def paintEvent(self, event):
        p = QPainter(self)
        p.fillRect(self.rect(), QColor("#000000"))
        if self._pixmap and not self._pixmap.isNull() and self.width() > 1 and self.height() > 1:
            scaled = self._pixmap.scaled(
                self.size(),
                Qt.AspectRatioMode.KeepAspectRatio,
                Qt.TransformationMode.SmoothTransformation
            )
            x = (self.width() - scaled.width()) // 2
            y = (self.height() - scaled.height()) // 2
            p.drawPixmap(x, y, scaled)
        p.end()

    def mouseDoubleClickEvent(self, event):
        self.close()

    def closeEvent(self, event):
        self._closed_flag = True
        self._pixmap = None
        self.closed.emit()
        event.accept()

# =====================================================================
# AUDIO VU METER WIDGET
# =====================================================================
class VUMeterWidget(QWidget):
    def __init__(self, parent=None):
        super().__init__(parent)
        self.setFixedWidth(24)
        layout = QHBoxLayout(self)
        layout.setContentsMargins(1, 1, 1, 1)
        layout.setSpacing(2)

        self.bar_l = QProgressBar()
        self.bar_r = QProgressBar()
        for bar in (self.bar_l, self.bar_r):
            bar.setOrientation(Qt.Orientation.Vertical)
            bar.setRange(-60, 0)
            bar.setValue(-60)
            bar.setTextVisible(False)
            bar.setStyleSheet("""
                QProgressBar { background-color: #0c0f14; border: 1px solid #353c4a; border-radius: 2px; }
                QProgressBar::chunk { background-color: qlineargradient(x1:0, y1:1, x2:0, y2:0,
                    stop:0 #22c55e, stop:0.75 #eab308, stop:0.95 #ef4444); }
            """)
            layout.addWidget(bar)

    def set_levels(self, left_db: float, right_db: float):
        self.bar_l.setValue(int(max(-60, min(0, left_db))))
        self.bar_r.setValue(int(max(-60, min(0, right_db))))

    def reset(self):
        self.bar_l.setValue(-60)
        self.bar_r.setValue(-60)

# =====================================================================
# SDP INSPECTOR & GENERATOR DIALOG
# =====================================================================
class SDPEditorDialog(QDialog):
    def __init__(self, ch_num: int, initial_sdp: str, main_window, parent=None):
        super().__init__(parent)
        self.ch_num = ch_num
        self.main_window = main_window
        self.setWindowTitle(main_window.tr_text("sdp_editor_title", num=ch_num))
        self.resize(620, 420)

        layout = QVBoxLayout(self)
        self.editor = QPlainTextEdit()
        self.editor.setPlainText(initial_sdp or build_sample_sdp(ch_num))
        layout.addWidget(self.editor)

        btns = QHBoxLayout()
        btn_tpl = QPushButton(main_window.tr_text("btn_gen_template"))
        btn_tpl.clicked.connect(lambda: self.editor.setPlainText(build_sample_sdp(self.ch_num)))

        btn_exp = QPushButton(main_window.tr_text("btn_export_sdp"))
        btn_exp.clicked.connect(self._export_sdp)

        btn_apply = QPushButton(main_window.tr_text("btn_apply_sdp"))
        btn_apply.setObjectName("StartBtn")
        btn_apply.clicked.connect(self.accept)

        btn_close = QPushButton(main_window.tr_text("btn_close"))
        btn_close.clicked.connect(self.reject)

        btns.addWidget(btn_tpl)
        btns.addWidget(btn_exp)
        btns.addStretch()
        btns.addWidget(btn_apply)
        btns.addWidget(btn_close)
        layout.addLayout(btns)

    def _export_sdp(self):
        path, _ = QFileDialog.getSaveFileName(self, "Save .SDP", f"channel_{self.ch_num}_2110.sdp", "SDP Files (*.sdp)")
        if path:
            with open(path, "w", encoding="utf-8") as f:
                f.write(self.get_sdp_text())

    def get_sdp_text(self) -> str:
        return self.editor.toPlainText()

# =====================================================================
# SINGLE MULTIVIEWER CHANNEL CARD
# =====================================================================
class ChannelWidget(QFrame):
    clicked = pyqtSignal(int)
    solo_requested = pyqtSignal(int)
    send_output_requested = pyqtSignal(int)
    frame_ready = pyqtSignal(bytes, int, int)
    proc_failed = pyqtSignal(str, int, str)

    PREVIEW_W = 640
    PREVIEW_H = 360

    def __init__(self, channel_index: int, main_window, parent=None):
        super().__init__(parent)
        self.channel_index = channel_index
        self.main_window = main_window
        self.setObjectName("ChannelCard")
        self.setProperty("selected", False)
        self.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Expanding)

        self.video_proc: subprocess.Popen | None = None
        self.audio_proc: subprocess.Popen | None = None
        self._gen = 0
        self._audio_gen = 0
        self._audio_builder = None
        self._active_decklink = False
        self._last_level_time = 0.0
        self.current_parsed: dict | None = None
        self.audio_stream_index = 0
        self.mode = "idle"
        self.stream_info_text = ""
        self.saved_sdp_content: str | None = None
        self.current_levels = (-60.0, -60.0)
        self._last_error_text = ""
        self.solo_enabled = False
        self.selected_audio_device: str | None = None
        self.selected_video_target: dict | None = None

        self._build_ui()
        self.frame_ready.connect(self._on_frame)
        self.proc_failed.connect(self._on_proc_failed)
        self.video_surface.double_clicked.connect(lambda: self.send_output_requested.emit(self.channel_index))

        self.vu_timer = QTimer(self)
        self.vu_timer.timeout.connect(self._update_vu_ui)
        self.vu_timer.start(50)

    def _tr(self, key: str, **kwargs) -> str:
        return self.main_window.tr_text(key, **kwargs)

    def _forward_to_ext_monitor(self, raw_bytes: bytes, width: int, height: int):
        try:
            ext_win = self.main_window.ext_monitor_windows.get(self.channel_index)
            if ext_win is not None and not getattr(ext_win, "_closed_flag", False) and ext_win.isVisible():
                ext_win.set_frame_rgb(raw_bytes, width, height)
        except RuntimeError:
            self.main_window.ext_monitor_windows.pop(self.channel_index, None)

    def _build_ui(self):
        root = QVBoxLayout(self)
        root.setContentsMargins(8, 7, 8, 8)
        root.setSpacing(5)

        header = QHBoxLayout()
        self.lbl_title = QLabel(self._tr("ch_title", num=self.channel_index + 1))
        self.lbl_title.setFont(QFont("Segoe UI", 10, QFont.Weight.Bold))

        self.lbl_status = QLabel(self._tr("status_idle"))
        self.lbl_status.setStyleSheet("font-size: 11px;")
        self.lbl_status.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Preferred)

        self.btn_solo = QPushButton(self._tr("btn_solo"))
        self.btn_solo.setCheckable(True)
        self.btn_solo.setChecked(self.solo_enabled)
        self.btn_solo.clicked.connect(lambda: self.solo_requested.emit(self.channel_index))

        self.btn_safe = QPushButton(self._tr("btn_safe"))
        self.btn_safe.setCheckable(True)
        self.btn_safe.clicked.connect(self._toggle_safe_area)

        self.btn_send_out = QPushButton(self._tr("btn_send_out"))
        self.btn_send_out.clicked.connect(lambda: self.send_output_requested.emit(self.channel_index))

        header.addWidget(self.lbl_title)
        header.addWidget(self.lbl_status, stretch=1)
        header.addWidget(self.btn_solo)
        header.addWidget(self.btn_safe)
        header.addWidget(self.btn_send_out)
        root.addLayout(header)

        center = QHBoxLayout()
        center.setSpacing(6)

        self.video_surface = VideoCanvas()
        self.vu_meter = VUMeterWidget()

        center.addWidget(self.video_surface, stretch=1)
        center.addWidget(self.vu_meter)
        root.addLayout(center, stretch=1)

        io_row = QHBoxLayout()
        io_row.setSpacing(5)
        self.lbl_ch_audio = QLabel(self._tr("ch_audio_out"))
        self.lbl_ch_audio.setStyleSheet("font-size: 11px; color: #9aa2b1;")
        self.cmb_ch_audio = QComboBox()
        self.cmb_ch_audio.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Fixed)
        self.cmb_ch_audio.currentIndexChanged.connect(self._on_ch_audio_changed)

        self.lbl_ch_vid = QLabel(self._tr("ch_vid_out"))
        self.lbl_ch_vid.setStyleSheet("font-size: 11px; color: #9aa2b1;")
        self.cmb_ch_vid = QComboBox()
        self.cmb_ch_vid.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Fixed)
        self.cmb_ch_vid.currentIndexChanged.connect(self._on_ch_vid_changed)

        self.lbl_ch_astream = QLabel(self._tr("ch_astream"))
        self.lbl_ch_astream.setStyleSheet("font-size: 11px; color: #9aa2b1;")
        self.cmb_ch_astream = QComboBox()
        self.cmb_ch_astream.currentIndexChanged.connect(self._on_astream_changed)
        self.lbl_ch_astream.hide()
        self.cmb_ch_astream.hide()

        io_row.addWidget(self.lbl_ch_astream)
        io_row.addWidget(self.cmb_ch_astream)
        io_row.addWidget(self.lbl_ch_audio)
        io_row.addWidget(self.cmb_ch_audio, stretch=1)
        io_row.addWidget(self.lbl_ch_vid)
        io_row.addWidget(self.cmb_ch_vid, stretch=1)
        root.addLayout(io_row)

        controls = QHBoxLayout()
        controls.setSpacing(5)

        self.btn_sdp = QPushButton(self._tr("btn_load_sdp"))
        self.btn_sdp.setObjectName("PrimaryBtn")
        self.btn_sdp.clicked.connect(self._on_load_sdp)

        self.btn_start = QPushButton(self._tr("btn_start"))
        self.btn_start.setObjectName("StartBtn")
        self.btn_start.clicked.connect(self.start_saved_sdp)

        self.btn_test = QPushButton(self._tr("btn_test_gen"))
        self.btn_test.clicked.connect(self.start_test_signal)

        self.btn_copy_sdp = QPushButton(self._tr("btn_copy_sdp"))
        self.btn_copy_sdp.clicked.connect(self.copy_sdp_to_clipboard)

        self.btn_edit_sdp = QPushButton(self._tr("btn_edit_sdp"))
        self.btn_edit_sdp.clicked.connect(self.open_sdp_editor)

        self.btn_stop = QPushButton(self._tr("btn_stop"))
        self.btn_stop.setObjectName("DangerBtn")
        self.btn_stop.clicked.connect(self.stop_pipeline)

        controls.addWidget(self.btn_sdp)
        controls.addWidget(self.btn_start)
        controls.addWidget(self.btn_test)
        controls.addWidget(self.btn_copy_sdp)
        controls.addWidget(self.btn_edit_sdp)
        controls.addWidget(self.btn_stop)
        root.addLayout(controls)

    def _restart_for_audio_change(self):
        # Only the audio process restarts -> the picture is never interrupted.
        if self.mode in ("playing", "test"):
            self._start_audio_process()

    def _toggle_safe_area(self, checked: bool):
        self.video_surface.show_safe_area = checked
        self.video_surface.update()

    def set_solo(self, enabled: bool):
        self.solo_enabled = enabled
        self.btn_solo.blockSignals(True)
        self.btn_solo.setChecked(enabled)
        self.btn_solo.blockSignals(False)

    def copy_sdp_to_clipboard(self):
        self.clicked.emit(self.channel_index)
        if not self.saved_sdp_content:
            self.main_window.status_bar.showMessage(self._tr("no_sdp_copy", num=self.channel_index + 1), 4000)
            return
        QGuiApplication.clipboard().setText(self.saved_sdp_content)
        self.main_window.status_bar.showMessage(self._tr("sdp_copied", num=self.channel_index + 1), 4000)

    def open_sdp_editor(self):
        self.clicked.emit(self.channel_index)
        dlg = SDPEditorDialog(self.channel_index + 1, self.saved_sdp_content or "", self.main_window, self)
        if dlg.exec() == QDialog.DialogCode.Accepted:
            sdp_txt = dlg.get_sdp_text().strip()
            if sdp_txt:
                self.play_sdp_content(sdp_txt)

    def retranslate_ui(self):
        self.lbl_title.setText(self._tr("ch_title", num=self.channel_index + 1))
        self.btn_sdp.setText(self._tr("btn_load_sdp"))
        self.btn_start.setText(self._tr("btn_start"))
        self.btn_test.setText(self._tr("btn_test_gen"))
        self.btn_copy_sdp.setText(self._tr("btn_copy_sdp"))
        self.btn_edit_sdp.setText(self._tr("btn_edit_sdp"))
        self.btn_solo.setText(self._tr("btn_solo"))
        self.btn_safe.setText(self._tr("btn_safe"))
        self.btn_send_out.setText(self._tr("btn_send_out"))
        if hasattr(self, "lbl_ch_audio"):
            self.lbl_ch_audio.setText(self._tr("ch_audio_out"))
        if hasattr(self, "lbl_ch_astream"):
            self.lbl_ch_astream.setText(self._tr("ch_astream"))
        if hasattr(self, "cmb_ch_audio") and self.cmb_ch_audio.count() > 0:
            self.cmb_ch_audio.setItemText(0, self._tr("audio_auto"))
        if hasattr(self, "lbl_ch_vid"):
            self.lbl_ch_vid.setText(self._tr("ch_vid_out"))
        if hasattr(self, "cmb_ch_vid") and self.cmb_ch_vid.count() > 0:
            self.cmb_ch_vid.setItemText(0, self._tr("vid_none"))
        self._refresh_status_label()

    def _refresh_status_label(self):
        if self.mode == "idle":
            if self.saved_sdp_content and self.stream_info_text:
                self.lbl_status.setText(self._tr("status_ready_sdp", info=self.stream_info_text))
                self.lbl_status.setStyleSheet("color: #eab308; font-size: 11px; font-weight: bold;")
            else:
                self.lbl_status.setText(self._tr("status_idle"))
                self.lbl_status.setStyleSheet("color: #9aa2b1; font-size: 11px;")
        elif self.mode == "playing":
            self.lbl_status.setText(self._tr("status_playing", info=self.stream_info_text))
            self.lbl_status.setStyleSheet("color: #34d399; font-size: 11px; font-weight: bold;")
        elif self.mode == "test":
            self.lbl_status.setText(self._tr("status_test"))
            self.lbl_status.setStyleSheet("color: #5ab2ff; font-size: 11px; font-weight: bold;")
        elif self.mode == "error":
            err_suffix = f" ({self._last_error_text})" if self._last_error_text else ""
            self.lbl_status.setText(self._tr("status_error") + err_suffix)
            self.lbl_status.setStyleSheet("color: #f87171; font-size: 11px; font-weight: bold;")

    def set_selected(self, selected: bool):
        self.setProperty("selected", selected)
        self.style().unpolish(self)
        self.style().polish(self)

    def mousePressEvent(self, event):
        self.clicked.emit(self.channel_index)
        super().mousePressEvent(event)

    def _on_load_sdp(self):
        self.clicked.emit(self.channel_index)
        file_path, _ = QFileDialog.getOpenFileName(
            self, self._tr("sdp_dialog_title"), "", "SDP Files (*.sdp);;All Files (*)"
        )
        if not file_path:
            return
        try:
            with open(file_path, "r", encoding="utf-8", errors="ignore") as f:
                sdp_content = f.read()
            self.play_sdp_content(sdp_content)
        except Exception as e:
            QMessageBox.critical(self, "SDP Error", self._tr("sdp_parse_err", err=str(e)))

    def start_saved_sdp(self):
        self.clicked.emit(self.channel_index)
        if not self.saved_sdp_content:
            QMessageBox.information(self, "SDP", self._tr("no_sdp_warn"))
            return
        self.play_sdp_content(self.saved_sdp_content)

    # -----------------------------------------------------------------
    # GStreamer (CLI) process model
    #   video: gst-launch -q  -> raw RGB preview frames on stdout
    #   audio: gst-launch -m  -> 'level' messages on stdout (real VU meters)
    # Two processes per channel: Solo / audio device changes restart only
    # the audio process, so the video never blinks.
    # -----------------------------------------------------------------
    PREVIEW_MAX_FPS = 25
    VIDEO_SOCKET_BUFFER = 64 * 1024 * 1024
    AUDIO_SOCKET_BUFFER = 2 * 1024 * 1024
    _RMS_RE = re.compile(r"rms=\(\w+\)\s*[<{]\s*([^>}]*)[>}]")
    _ERR_RE = re.compile(r"ERROR: from element \S+: (.*)")

    def _build_udpsrc(self, ip: str, port: int, caps: str, buffer_size: int) -> str:
        nic_info = self.main_window.get_selected_nic()
        iface_prop = ""
        if nic_info:
            # GLib resolves multicast-iface with if_nametoindex(): on Windows that
            # is the system name Qt returns from name() (e.g. 'ethernet_32769'),
            # not the friendly 'Ethernet 2'.
            iface_val = nic_info.get("sys_name") or nic_info.get("human_name")
            if iface_val:
                iface_prop = f' multicast-iface="{iface_val}"'
        return (
            f'udpsrc address={ip} port={port} auto-multicast=true '
            f'buffer-size={buffer_size}{iface_prop} caps="{caps}"'
        )

    # ---------------- output selection ----------------
    def populate_audio_choices(self, devices: list[dict], default_label: str):
        if not hasattr(self, "cmb_ch_audio"):
            return
        prev_label = self.selected_audio_device.get("label") if isinstance(self.selected_audio_device, dict) else None
        self.cmb_ch_audio.blockSignals(True)
        self.cmb_ch_audio.clear()
        self.cmb_ch_audio.addItem(default_label, None)
        found = None
        for dev in devices:
            self.cmb_ch_audio.addItem(dev["label"], dev)
            if prev_label and dev["label"] == prev_label:
                self.cmb_ch_audio.setCurrentIndex(self.cmb_ch_audio.count() - 1)
                found = dev
        self.selected_audio_device = found
        self.cmb_ch_audio.blockSignals(False)

    def select_audio_by_label(self, label) -> bool:
        if isinstance(label, dict):
            label = label.get("label")
        if not label:
            self.cmb_ch_audio.setCurrentIndex(0)
            return False
        for i in range(1, self.cmb_ch_audio.count()):
            d = self.cmb_ch_audio.itemData(i)
            if isinstance(d, dict) and d.get("label") == label:
                self.cmb_ch_audio.setCurrentIndex(i)
                return True
        return False

    def populate_video_choices(self, targets: list[dict], none_label: str):
        if not hasattr(self, "cmb_ch_vid"):
            return
        prev_label = self.selected_video_target.get("label") if isinstance(self.selected_video_target, dict) else None
        self.cmb_ch_vid.blockSignals(True)
        self.cmb_ch_vid.clear()
        self.cmb_ch_vid.addItem(none_label, None)
        found = None
        for t in targets:
            self.cmb_ch_vid.addItem(t["label"], t)
            if prev_label and t["label"] == prev_label:
                self.cmb_ch_vid.setCurrentIndex(self.cmb_ch_vid.count() - 1)
                found = t
        self.selected_video_target = found
        self.cmb_ch_vid.blockSignals(False)

    def _on_ch_vid_changed(self, idx: int):
        prev = self.selected_video_target
        self.selected_video_target = self.cmb_ch_vid.itemData(idx)
        self.clicked.emit(self.channel_index)
        if self.selected_video_target:
            self.send_output_requested.emit(self.channel_index)
        else:
            self.main_window.release_channel_output(self.channel_index)
            if isinstance(prev, dict) and prev.get("kind") == "decklink":
                self.restart_running()

    def _effective_video_target(self) -> dict | None:
        if self.selected_video_target:
            return self.selected_video_target
        return self.main_window.get_selected_video_target()

    def _on_ch_audio_changed(self, idx: int):
        self.selected_audio_device = self.cmb_ch_audio.itemData(idx)
        self.clicked.emit(self.channel_index)
        if self.mode in ("playing", "test"):
            self._start_audio_process()

    def _effective_audio_device(self) -> dict | None:
        if self.selected_audio_device:
            return self.selected_audio_device
        return self.main_window.get_selected_audio_device()

    def _should_play_audio(self) -> bool:
        any_solo = any(ch.solo_enabled for ch in getattr(self.main_window, "channel_widgets", []))
        if any_solo:
            return bool(self.solo_enabled or self.selected_audio_device)
        return True

    def _refresh_astream_choices(self, parsed: dict | None):
        audios = parsed["audios"] if parsed else []
        self.cmb_ch_astream.blockSignals(True)
        self.cmb_ch_astream.clear()
        for i, a in enumerate(audios):
            self.cmb_ch_astream.addItem(f"A{i + 1}  {a.get('ip')}:{a.get('port')}", i)
        if audios:
            self.audio_stream_index = max(0, min(self.audio_stream_index, len(audios) - 1))
            self.cmb_ch_astream.setCurrentIndex(self.audio_stream_index)
        many = len(audios) > 1
        self.lbl_ch_astream.setVisible(many)
        self.cmb_ch_astream.setVisible(many)
        self.cmb_ch_astream.blockSignals(False)

    def _on_astream_changed(self, idx: int):
        if idx < 0:
            return
        self.audio_stream_index = idx
        if self.mode == "playing":
            self._start_audio_process()

    # ---------------- pipeline builders ----------------
    def _audio_sink_chain(self) -> tuple[str, dict]:
        # L24 depay outputs S24BE -> audioconvert MUST come before audioresample.
        # The level element runs even when muted, so every tile shows its meters.
        head = "audioconvert ! audioresample ! level interval=50000000 post-messages=true"
        if not self._should_play_audio():
            return f"{head} ! fakesink sync=false", {}
        dev = self._effective_audio_device()
        if isinstance(dev, dict) and dev.get("element") and dev.get("device"):
            return (f"{head} ! {dev['element']} __AUDIODEV__ sync=false",
                    {"__AUDIODEV__": f'device="{dev["device"]}"'})
        return f"{head} ! autoaudiosink", {}

    def _decklink_branch(self) -> str:
        target = self._effective_video_target()
        if target and target.get("kind") == "decklink":
            dev_num = int(target.get("device_number", 0))
            return (
                f"tee name=vsplit vsplit. ! queue max-size-buffers=4 leaky=downstream ! "
                f"videoconvert ! decklinkvideosink device-number={dev_num} mode=auto sync=false "
                f"vsplit. ! queue max-size-buffers=2 leaky=downstream ! "
            )
        return ""

    def _preview_tail(self) -> str:
        w, h = self.PREVIEW_W, self.PREVIEW_H
        return (
            f"videorate max-rate={self.PREVIEW_MAX_FPS} ! videoconvert ! videoscale ! "
            f"video/x-raw,format=RGB,width={w},height={h},pixel-aspect-ratio=1/1 ! fdsink fd=1 sync=false"
        )

    def _audio_pipeline_for_sdp(self) -> tuple[str, dict] | None:
        parsed = self.current_parsed
        if not parsed or not parsed["audios"]:
            return None
        idx = max(0, min(self.audio_stream_index, len(parsed["audios"]) - 1))
        a = parsed["audios"][idx]
        if not a.get("ip"):
            return None
        depay = {"L24": "rtpL24depay", "L16": "rtpL16depay"}.get(str(a["encoding"]).upper())
        if not depay:
            return None
        caps = (
            f"application/x-rtp,media=(string)audio,clock-rate=(int){a['rate']},"
            f"encoding-name=(string){a['encoding']},channels=(int){a['channels']},"
            f"payload=(int){a['pt']}"
        )
        src = self._build_udpsrc(a["ip"], a["port"], caps, self.AUDIO_SOCKET_BUFFER)
        sink, raw = self._audio_sink_chain()
        return f"{src} ! rtpjitterbuffer latency=20 ! {depay} ! {sink}", raw

    def _test_audio_pipeline(self) -> tuple[str, dict]:
        sink, raw = self._audio_sink_chain()
        return f"audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! {sink}", raw

    # ---------------- start / stop ----------------
    def play_sdp_content(self, sdp_content: str):
        self.saved_sdp_content = sdp_content
        parsed = parse_sdp(sdp_content)
        self.stop_pipeline()
        self.current_parsed = parsed
        self._refresh_astream_choices(parsed)

        w, h = self.PREVIEW_W, self.PREVIEW_H
        info_tokens = [parsed["session_name"]]
        nic_info = self.main_window.get_selected_nic()
        if nic_info:
            info_tokens.append(f"NIC:{nic_info['ip']}")

        branch = self._decklink_branch()
        self._active_decklink = bool(branch)
        if branch:
            info_tokens.append("DeckLink")

        v = parsed["video"]
        if v and v.get("ip"):
            caps = (
                f"application/x-rtp,media=(string)video,clock-rate=(int)90000,"
                f"encoding-name=(string)RAW,sampling=(string){v['sampling']},"
                f"depth=(string){v['depth']},width=(string){v['width']},height=(string){v['height']},"
                f"payload=(int){v['pt']}"
            )
            src = self._build_udpsrc(v["ip"], v["port"], caps, self.VIDEO_SOCKET_BUFFER)
            video = f"{src} ! rtpjitterbuffer latency=20 ! rtpvrawdepay ! {branch}{self._preview_tail()}"
            info_tokens.append(f"{v['width']}x{v['height']} ({v['ip']}:{v['port']})")
        else:
            video = (
                f"videotestsrc pattern=black is-live=true ! "
                f"video/x-raw,width={w},height={h},framerate=5/1 ! {self._preview_tail()}"
            )

        audios = parsed["audios"]
        if audios:
            a0 = audios[0]
            prefix = f"{len(audios)}x " if len(audios) > 1 else ""
            info_tokens.append(f"{prefix}{a0['encoding']}/{a0['rate'] // 1000}kHz")

        self.stream_info_text = " | ".join(info_tokens)
        self._audio_builder = self._audio_pipeline_for_sdp
        self._start_all(video, mode="playing")

    def start_test_signal(self):
        self.clicked.emit(self.channel_index)
        self.stop_pipeline()
        self.current_parsed = None
        self._refresh_astream_choices(None)
        branch = self._decklink_branch()
        self._active_decklink = bool(branch)
        tw, th = (1920, 1080) if branch else (self.PREVIEW_W, self.PREVIEW_H)
        video = (
            f"videotestsrc pattern=smpte is-live=true ! "
            f"video/x-raw,width={tw},height={th},framerate=25/1 ! {branch}{self._preview_tail()}"
        )
        self._audio_builder = self._test_audio_pipeline
        self._start_all(video, mode="test")

    def restart_running(self):
        if self.mode == "test":
            self.start_test_signal()
        elif self.mode in ("playing", "error") and self.saved_sdp_content:
            self.play_sdp_content(self.saved_sdp_content)

    def _start_all(self, video_pipeline: str, mode: str):
        self._last_error_text = ""
        self.lbl_status.setToolTip("")
        self._gen += 1
        if not self._launch_video(video_pipeline):
            return
        self.mode = mode
        self._start_audio_process()
        self._refresh_status_label()

    def _launch_video(self, pipeline: str) -> bool:
        argv = gst_launch_argv(pipeline, ("-q",))
        if not argv:
            self._fail("GStreamer not found", box_err="gst-launch-1.0.exe not found")
            return False
        try:
            proc = popen_gst(argv, stdout=subprocess.PIPE, stderr=subprocess.PIPE, bufsize=1024 * 1024)
        except Exception as e:
            self._fail(str(e), box_err=str(e))
            return False
        proc._last_err = ""
        proc._err_locked = False
        self.video_proc = proc
        gen = self._gen
        threading.Thread(target=self._stderr_reader, args=(proc,), daemon=True).start()
        threading.Thread(target=self._video_reader, args=(proc, gen), daemon=True).start()
        return True

    def _start_audio_process(self):
        self._audio_gen += 1
        old, self.audio_proc = self.audio_proc, None
        kill_proc(old)
        self.current_levels = (-60.0, -60.0)
        self._last_level_time = 0.0
        if self._audio_builder is None:
            return
        built = self._audio_builder()
        if not built:
            return
        pipeline, raw = built
        argv = gst_launch_argv(pipeline, ("-m",), raw)
        if not argv:
            return
        try:
            proc = popen_gst(argv, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        except Exception as e:
            self._fail(f"Audio: {e}")
            return
        proc._last_err = ""
        proc._err_locked = False
        self.audio_proc = proc
        gen = self._audio_gen
        threading.Thread(target=self._audio_reader, args=(proc, gen), daemon=True).start()

    # ---------------- reader threads ----------------
    def _note_error_line(self, proc, line: str):
        if not line or getattr(proc, "_err_locked", False):
            return
        m = self._ERR_RE.search(line)
        if m:
            proc._last_err = m.group(1).strip()
            proc._err_locked = True
        elif line.startswith("ERROR"):
            proc._last_err = line
            proc._err_locked = True
        elif "erroneous pipeline" in line and not proc._last_err:
            proc._last_err = line

    def _stderr_reader(self, proc):
        try:
            for raw in iter(proc.stderr.readline, b""):
                self._note_error_line(proc, _decode_bytes(raw).strip())
        except Exception:
            pass

    def _video_reader(self, proc, gen: int):
        frame_bytes = self.PREVIEW_W * self.PREVIEW_H * 3
        try:
            while gen == self._gen:
                chunk = proc.stdout.read(frame_bytes)
                if not chunk or len(chunk) < frame_bytes:
                    break
                if gen != self._gen:
                    break
                self.frame_ready.emit(chunk, self.PREVIEW_W, self.PREVIEW_H)
        except Exception:
            pass
        self._report_proc_end(proc, gen, "video")

    def _audio_reader(self, proc, gen: int):
        try:
            for raw in iter(proc.stdout.readline, b""):
                if gen != self._audio_gen:
                    break
                line = _decode_bytes(raw)
                if "rms=" in line:
                    m = self._RMS_RE.search(line)
                    if m:
                        vals = []
                        for tok in m.group(1).split(","):
                            tok = tok.strip()
                            if tok:
                                try:
                                    vals.append(float(tok))
                                except ValueError:
                                    pass
                        if vals:
                            left = vals[0]
                            right = vals[1] if len(vals) > 1 else left
                            self.current_levels = (left, right)
                            self._last_level_time = time.monotonic()
                    continue
                self._note_error_line(proc, line.strip())
        except Exception:
            pass
        self._report_proc_end(proc, gen, "audio")

    def _report_proc_end(self, proc, gen: int, kind: str):
        def _current():
            return self._gen if kind == "video" else self._audio_gen
        if gen != _current():
            return
        try:
            proc.wait(timeout=2.0)
        except Exception:
            pass
        time.sleep(0.2)
        if gen != _current():
            return
        msg = getattr(proc, "_last_err", "") or f"gst-launch exited (code {proc.returncode})"
        try:
            self.proc_failed.emit(kind, gen, msg)
        except RuntimeError:
            pass

    def _on_proc_failed(self, kind: str, gen: int, msg: str):
        current = self._gen if kind == "video" else self._audio_gen
        if gen != current or self.mode not in ("playing", "test"):
            return
        full = ("Audio: " if kind == "audio" else "") + msg
        self._last_error_text = full if len(full) <= 90 else full[:87] + "..."
        self.lbl_status.setToolTip(full)
        self.mode = "error"
        self._refresh_status_label()

    def _fail(self, text: str, box_err: str | None = None):
        self.mode = "error"
        self._last_error_text = text
        self._refresh_status_label()
        if box_err:
            QMessageBox.warning(self, "GStreamer", self._tr("gst_missing_err", err=box_err))

    def _on_frame(self, raw_bytes: bytes, width: int, height: int):
        if self.video_proc is None:
            return
        self.video_surface.set_frame_rgb(raw_bytes, width, height)
        self._forward_to_ext_monitor(raw_bytes, width, height)

    def _update_vu_ui(self):
        if self.mode in ("playing", "test") and self.audio_proc is not None \
                and time.monotonic() - self._last_level_time < 0.5:
            self.vu_meter.set_levels(*self.current_levels)
        else:
            self.vu_meter.reset()

    def stop_pipeline(self):
        self._gen += 1
        self._audio_gen += 1
        procs = (self.video_proc, self.audio_proc)
        self.video_proc = None
        self.audio_proc = None
        for p in procs:
            kill_proc(p)
        self._audio_builder = None
        self._active_decklink = False
        self.video_surface.clear_frame()
        self._last_error_text = ""
        self.lbl_status.setToolTip("")
        self.current_levels = (-60.0, -60.0)
        self.vu_meter.reset()
        self.mode = "idle"
        self._refresh_status_label()

# =====================================================================
# DARK / LIGHT USER MANUAL DIALOG (OPENS IN ACTIVE LANGUAGE EN/TR/DE)
# =====================================================================
class UserManualDialog(QDialog):
    def __init__(self, lang: str, dark_mode: bool, parent=None):
        super().__init__(parent)
        self.lang = lang if lang in MANUAL_HTML else "en"
        self.dark_mode = dark_mode
        lang_dict = TRANSLATIONS.get(self.lang, TRANSLATIONS["en"])
        self.setWindowTitle(lang_dict["manual_title"])
        self.resize(700, 500)

        layout = QVBoxLayout(self)
        top_row = QHBoxLayout()
        self.btn_mode = QPushButton()
        self.btn_mode.clicked.connect(self._toggle_mode)
        top_row.addStretch()
        top_row.addWidget(self.btn_mode)
        layout.addLayout(top_row)

        self.browser = QTextBrowser()
        self.browser.setHtml(MANUAL_HTML[self.lang])
        layout.addWidget(self.browser)

        btn_close = QPushButton(lang_dict["btn_close"])
        btn_close.clicked.connect(self.accept)
        bottom_row = QHBoxLayout()
        bottom_row.addStretch()
        bottom_row.addWidget(btn_close)
        layout.addLayout(bottom_row)

        self._apply_manual_theme()

    def _toggle_mode(self):
        self.dark_mode = not self.dark_mode
        self._apply_manual_theme()

    def _apply_manual_theme(self):
        lang_dict = TRANSLATIONS.get(self.lang, TRANSLATIONS["en"])
        if self.dark_mode:
            self.setStyleSheet("QDialog { background-color: #181a1f; color: #e6e8ec; }")
            self.browser.setStyleSheet(
                "QTextBrowser { background-color: #20242c; color: #e6e8ec; "
                "border: 1px solid #353c4a; border-radius: 6px; padding: 14px; }"
            )
            self.btn_mode.setText(lang_dict["manual_mode_light"])
        else:
            self.setStyleSheet("QDialog { background-color: #f0f3f7; color: #1b2028; }")
            self.browser.setStyleSheet(
                "QTextBrowser { background-color: #ffffff; color: #1b2028; "
                "border: 1px solid #c5cedb; border-radius: 6px; padding: 14px; }"
            )
            self.btn_mode.setText(lang_dict["manual_mode_dark"])

# =====================================================================
# NMOS IS-04 DISCOVERY DIALOG
# =====================================================================
class NMOSDiscoveryDialog(QDialog):
    _scan_finished = pyqtSignal(list, str)

    def __init__(self, registry_url: str, main_window, parent=None):
        super().__init__(parent)
        self.registry_url = registry_url.rstrip("/")
        self.main_window = main_window
        self.senders_data = []

        self.setWindowTitle(self.main_window.tr_text("nmos_dialog_title"))
        self.resize(560, 380)

        layout = QVBoxLayout(self)
        self.lbl_info = QLabel(self.main_window.tr_text("nmos_scanning"))
        layout.addWidget(self.lbl_info)

        self.list_widget = QListWidget()
        layout.addWidget(self.list_widget)

        btn_row = QHBoxLayout()
        self.btn_assign = QPushButton(self.main_window.tr_text("btn_assign_ch"))
        self.btn_assign.setObjectName("PrimaryBtn")
        self.btn_assign.clicked.connect(self.accept)

        self.btn_close = QPushButton(self.main_window.tr_text("btn_close"))
        self.btn_close.clicked.connect(self.reject)

        btn_row.addStretch()
        btn_row.addWidget(self.btn_assign)
        btn_row.addWidget(self.btn_close)
        layout.addLayout(btn_row)

        self._scan_finished.connect(self._on_scan_complete)
        threading.Thread(target=self._fetch_senders_worker, daemon=True).start()

    def _safe_emit(self, data: list, err: str):
        try:
            self._scan_finished.emit(data, err)
        except RuntimeError:
            pass

    def _fetch_senders_worker(self):
        endpoints = [
            f"{self.registry_url}/x-nmos/query/v1.3/senders",
            f"{self.registry_url}/x-nmos/query/v1.2/senders",
            f"{self.registry_url}/x-nmos/node/v1.3/senders"
        ]
        last_err = ""
        for url in endpoints:
            try:
                resp = requests.get(url, timeout=2.5)
                if resp.status_code == 200:
                    data = resp.json()
                    if isinstance(data, list):
                        self._safe_emit(data, "")
                        return
            except Exception as e:
                last_err = str(e)
        self._safe_emit([], last_err or "HTTP 404")

    def _on_scan_complete(self, data: list, err: str):
        if err and not data:
            self.lbl_info.setText(self.main_window.tr_text("nmos_err", err=err))
            return

        self.senders_data = data
        self.lbl_info.setText(self.main_window.tr_text("nmos_found", count=len(self.senders_data)))
        self.list_widget.clear()
        for sender in self.senders_data:
            label = sender.get("label") or sender.get("id", "Unknown Sender")
            manifest = sender.get("manifest_href", "")
            transport = sender.get("transport", "")
            item = QListWidgetItem(f"{label}  [{transport}]  —  {manifest}")
            item.setData(Qt.ItemRole.UserRole, sender)
            self.list_widget.addItem(item)

        if self.list_widget.count() > 0:
            self.list_widget.setCurrentRow(0)

    def get_selected_sdp(self) -> str | None:
        item = self.list_widget.currentItem()
        if not item:
            return None
        sender = item.data(Qt.ItemRole.UserRole)
        manifest_url = sender.get("manifest_href")
        if not manifest_url:
            return None
        resp = requests.get(manifest_url, timeout=3.0)
        resp.raise_for_status()
        return resp.text

# =====================================================================
# EMBEDDED 5-PROFILE TEST TRANSMITTER, SDP EXPORTER & GSTREAMER CHECKER
# =====================================================================
class EmbeddedTestSuiteDialog(QDialog):
    def __init__(self, main_window, parent=None):
        super().__init__(parent)
        self.main_window = main_window
        self.setWindowTitle(self.main_window.tr_text("suite_title"))
        self.resize(680, 420)

        layout = QVBoxLayout(self)
        lbl_desc = QLabel(self.main_window.tr_text("suite_desc"))
        lbl_desc.setWordWrap(True)
        lbl_desc.setStyleSheet("color: #9aa2b1;")
        layout.addWidget(lbl_desc)

        self.list_profiles = QListWidget()
        lang = self.main_window.current_lang
        key_map = {"en": "label_en", "tr": "label_tr", "de": "label_de"}
        lbl_key = key_map.get(lang, "label_en")
        for prof in EMBEDDED_TEST_PROFILES:
            item = QListWidgetItem(f"{prof[lbl_key]}   [{prof['bat_name']}]")
            item.setData(Qt.ItemRole.UserRole, prof)
            self.list_profiles.addItem(item)
        self.list_profiles.setCurrentRow(3)
        layout.addWidget(self.list_profiles, stretch=1)

        self.lbl_tx_status = QLabel(self.main_window.tr_text("tx_stopped"))
        self.lbl_tx_status.setStyleSheet("font-weight: bold; color: #5ab2ff;")
        layout.addWidget(self.lbl_tx_status)

        row_tx = QHBoxLayout()
        btn_start_tx = QPushButton(self.main_window.tr_text("btn_run_tx"))
        btn_start_tx.setObjectName("StartBtn")
        btn_start_tx.clicked.connect(self._start_selected_tx)

        btn_stop_tx = QPushButton(self.main_window.tr_text("btn_stop_tx"))
        btn_stop_tx.setObjectName("DangerBtn")
        btn_stop_tx.clicked.connect(self._stop_tx)

        btn_load_sdp = QPushButton(self.main_window.tr_text("btn_load_to_ch"))
        btn_load_sdp.setObjectName("PrimaryBtn")
        btn_load_sdp.clicked.connect(self._load_matching_sdp_to_channel)

        row_tx.addWidget(btn_start_tx)
        row_tx.addWidget(btn_stop_tx)
        row_tx.addWidget(btn_load_sdp)
        layout.addLayout(row_tx)

        row_bottom = QHBoxLayout()
        btn_export = QPushButton(self.main_window.tr_text("btn_export_pack"))
        btn_export.clicked.connect(self._export_all_files)

        btn_gst = QPushButton(self.main_window.tr_text("btn_gst_check"))
        btn_gst.clicked.connect(self.main_window._check_or_download_gstreamer)

        btn_close = QPushButton(self.main_window.tr_text("btn_close"))
        btn_close.clicked.connect(self.accept)

        row_bottom.addWidget(btn_export)
        row_bottom.addWidget(btn_gst)
        row_bottom.addStretch()
        row_bottom.addWidget(btn_close)
        layout.addLayout(row_bottom)

        self._sync_status()

    def _sync_status(self):
        if self.main_window.test_tx_proc is not None and self.main_window.test_tx_proc.poll() is None:
            self.lbl_tx_status.setText(self.main_window.tr_text("tx_running", name=self.main_window.test_tx_name))
            self.lbl_tx_status.setStyleSheet("font-weight: bold; color: #34d399;")
        else:
            self.lbl_tx_status.setText(self.main_window.tr_text("tx_stopped"))
            self.lbl_tx_status.setStyleSheet("font-weight: bold; color: #9aa2b1;")

    def _start_selected_tx(self):
        item = self.list_profiles.currentItem()
        if not item:
            return
        prof = item.data(Qt.ItemRole.UserRole)
        self.main_window.start_embedded_test_tx(prof)
        self._sync_status()

    def _stop_tx(self):
        self.main_window.stop_embedded_test_tx()
        self._sync_status()

    def _load_matching_sdp_to_channel(self):
        item = self.list_profiles.currentItem()
        if not item:
            return
        prof = item.data(Qt.ItemRole.UserRole)
        ch = self.main_window.channel_widgets[self.main_window.selected_channel]
        ch.play_sdp_content(prof["sdp"])

    def _export_all_files(self):
        folder = QFileDialog.getExistingDirectory(self, self.main_window.tr_text("btn_export_pack"))
        if not folder:
            return
        for prof in EMBEDDED_TEST_PROFILES:
            bat_path = os.path.join(folder, prof["bat_name"])
            with open(bat_path, "w", encoding="utf-8", newline="") as f:
                f.write(build_embedded_bat_content(prof))
        for fname, content in EMBEDDED_SDP_FILES.items():
            sdp_path = os.path.join(folder, fname)
            with open(sdp_path, "w", encoding="utf-8", newline="\n") as f:
                f.write(content)
        QMessageBox.information(self, APP_BRAND, self.main_window.tr_text("pack_exported", folder=folder, bats=len(EMBEDDED_TEST_PROFILES), sdps=len(EMBEDDED_SDP_FILES)))


# =====================================================================
# MAIN APPLICATION WINDOW
# =====================================================================
class ST2110MultiViewer(QMainWindow):
    def __init__(self):
        super().__init__()
        self.current_lang = "en"
        self.current_theme = "dark"
        self.selected_channel = 0
        self.channel_widgets: list[ChannelWidget] = []
        self.ext_monitor_windows: dict[int, ExternalMonitorWindow] = {}
        self.test_tx_proc: subprocess.Popen | None = None
        self.test_tx_name: str = ""

        logo_pm = create_technoscope_logo_pixmap(58)
        self.setWindowIcon(QIcon(logo_pm))

        self.resize(1460, 860)
        self._build_ui(logo_pm)
        self._setup_shortcuts()
        self.apply_theme("dark")
        self.select_channel(0)
        self.retranslate_all()

    def tr_text(self, key: str, **kwargs) -> str:
        lang_dict = TRANSLATIONS.get(self.current_lang, TRANSLATIONS["en"])
        template = lang_dict.get(key, TRANSLATIONS["en"].get(key, key))
        return template.format(**kwargs) if kwargs else template

    def _open_external_url(self, url: str):
        if not QDesktopServices.openUrl(QUrl(url)):
            QMessageBox.warning(self, "Browser", self.tr_text("link_open_err", url=url))

    def get_selected_nic(self) -> dict | None:
        return self.cmb_nic.currentData()

    def get_selected_audio_device(self) -> str | None:
        return self.cmb_audio_out.currentData()

    def get_selected_video_target(self) -> dict | None:
        return self.cmb_vid_out.currentData()

    def _populate_nics(self):
        current_ip = None
        cur_data = self.cmb_nic.currentData()
        if isinstance(cur_data, dict):
            current_ip = cur_data.get("ip")

        self.cmb_nic.blockSignals(True)
        self.cmb_nic.clear()
        self.cmb_nic.addItem(self.tr_text("nic_auto"), None)
        for nic in get_network_interfaces():
            self.cmb_nic.addItem(nic["label"], nic)
            if current_ip and nic["ip"] == current_ip:
                self.cmb_nic.setCurrentIndex(self.cmb_nic.count() - 1)
        self.cmb_nic.blockSignals(False)

    def _on_nic_changed(self, idx: int):
        nic = self.cmb_nic.itemData(idx)
        if isinstance(nic, dict) and nic.get("suggested_nmos"):
            self.txt_nmos_url.setText(nic["suggested_nmos"])

    def _populate_audio_devices(self, refresh: bool = False):
        devs = get_windows_audio_outputs(refresh)
        prev = self.cmb_audio_out.currentData() if self.cmb_audio_out.count() else None
        prev_label = prev.get("label") if isinstance(prev, dict) else None
        self.cmb_audio_out.blockSignals(True)
        self.cmb_audio_out.clear()
        self.cmb_audio_out.addItem(self.tr_text("audio_auto"), None)
        for dev in devs:
            self.cmb_audio_out.addItem(dev["label"], dev)
            if prev_label and dev["label"] == prev_label:
                self.cmb_audio_out.setCurrentIndex(self.cmb_audio_out.count() - 1)
        self.cmb_audio_out.blockSignals(False)
        for ch in getattr(self, "channel_widgets", []):
            ch.populate_audio_choices(devs, self.tr_text("audio_auto"))

    def _collect_video_targets(self, refresh: bool = False) -> list[dict]:
        targets: list[dict] = []
        screens = QGuiApplication.screens()
        for i, sc in enumerate(screens):
            geom = sc.geometry()
            label = f"{self.tr_text('monitor_prefix')} {i + 1} ({geom.width()}x{geom.height()})"
            targets.append({"kind": "monitor", "screen_index": i, "label": label})
        for card in detect_external_video_cards(refresh):
            targets.append(card)
        return targets

    def _populate_video_targets(self, refresh: bool = False):
        targets = self._collect_video_targets(refresh)
        prev = self.cmb_vid_out.currentData() if self.cmb_vid_out.count() else None
        prev_label = prev.get("label") if isinstance(prev, dict) else None
        self.cmb_vid_out.blockSignals(True)
        self.cmb_vid_out.clear()
        self.cmb_vid_out.addItem(self.tr_text("vid_none"), None)
        for t in targets:
            self.cmb_vid_out.addItem(t["label"], t)
            if prev_label and t["label"] == prev_label:
                self.cmb_vid_out.setCurrentIndex(self.cmb_vid_out.count() - 1)
        self.cmb_vid_out.blockSignals(False)
        for ch in getattr(self, "channel_widgets", []):
            ch.populate_video_choices(targets, self.tr_text("vid_none"))

    def _build_ui(self, logo_pm: QPixmap):
        central = QWidget()
        self.setCentralWidget(central)
        main_layout = QVBoxLayout(central)
        main_layout.setContentsMargins(10, 8, 10, 8)
        main_layout.setSpacing(8)

        header_card = QFrame()
        header_card.setObjectName("HeaderCard")
        hdr_lay = QHBoxLayout(header_card)
        hdr_lay.setContentsMargins(10, 8, 12, 8)
        hdr_lay.setSpacing(10)

        self.lbl_logo = QLabel()
        self.lbl_logo.setPixmap(logo_pm)
        self.lbl_logo.setFixedSize(58, 58)
        hdr_lay.addWidget(self.lbl_logo)

        info_col = QVBoxLayout()
        info_col.setSpacing(2)

        top_line = QHBoxLayout()
        self.lbl_tool_title = QLabel()
        self.lbl_tool_title.setFont(QFont("Segoe UI", 13, QFont.Weight.Bold))
        self.lbl_byline = QLabel()
        self.lbl_byline.setStyleSheet("color: #8c95a6; font-size: 11px;")
        top_line.addWidget(self.lbl_tool_title)
        top_line.addSpacing(8)
        top_line.addWidget(self.lbl_byline)
        top_line.addStretch()

        self.lbl_sub = QLabel()
        self.lbl_sub.setStyleSheet("color: #9aa2b1; font-size: 11px;")

        social_line = QHBoxLayout()
        social_line.setSpacing(6)

        def _make_social_icon(kind: str) -> QIcon:
            pm = QPixmap(20, 20)
            pm.fill(Qt.GlobalColor.transparent)
            p = QPainter(pm)
            p.setRenderHint(QPainter.RenderHint.Antialiasing)
            if kind == "yt":
                p.setBrush(QColor("#ff0000"))
                p.setPen(Qt.PenStyle.NoPen)
                p.drawRoundedRect(1, 3, 18, 14, 4, 4)
                p.setBrush(QColor("#ffffff"))
                p.drawPolygon([QRectF(8, 6.5, 6, 7).topLeft(),
                               QRectF(8, 6.5, 14, 10).bottomLeft(),
                               QRectF(8, 13.5, 6, 7).topLeft()])
            elif kind == "ig":
                p.setBrush(QColor("#d62976"))
                p.setPen(Qt.PenStyle.NoPen)
                p.drawRoundedRect(2, 2, 16, 16, 5, 5)
                p.setPen(QPen(QColor("#ffffff"), 1.6))
                p.setBrush(Qt.BrushStyle.NoBrush)
                p.drawEllipse(6, 6, 8, 8)
                p.setBrush(QColor("#ffffff"))
                p.setPen(Qt.PenStyle.NoPen)
                p.drawEllipse(QRectF(13.0, 4.0, 2.2, 2.2))
            elif kind == "fb":
                p.setBrush(QColor("#1877f2"))
                p.setPen(Qt.PenStyle.NoPen)
                p.drawRoundedRect(2, 2, 16, 16, 4, 4)
                p.setPen(QPen(QColor("#ffffff"), 2.2))
                p.drawLine(12, 5, 10, 5)
                p.drawLine(10, 5, 10, 17)
                p.drawLine(7, 10, 13, 10)
            p.end()
            return QIcon(pm)

        self.btn_yt = QPushButton()
        self.btn_yt.setIcon(_make_social_icon("yt"))
        self.btn_yt.setFixedSize(26, 24)
        self.btn_yt.setCursor(Qt.CursorShape.PointingHandCursor)
        self.btn_yt.clicked.connect(lambda: self._open_external_url(SOCIAL_LINKS["youtube"]))

        self.btn_ig = QPushButton()
        self.btn_ig.setIcon(_make_social_icon("ig"))
        self.btn_ig.setFixedSize(26, 24)
        self.btn_ig.setCursor(Qt.CursorShape.PointingHandCursor)
        self.btn_ig.clicked.connect(lambda: self._open_external_url(SOCIAL_LINKS["instagram"]))

        self.btn_fb = QPushButton()
        self.btn_fb.setIcon(_make_social_icon("fb"))
        self.btn_fb.setFixedSize(26, 24)
        self.btn_fb.setCursor(Qt.CursorShape.PointingHandCursor)
        self.btn_fb.clicked.connect(lambda: self._open_external_url(SOCIAL_LINKS["facebook"]))

        self.btn_contact = QPushButton()
        self.btn_contact.setObjectName("IconMiniBtn")
        self.btn_contact.clicked.connect(lambda: self._open_external_url(SOCIAL_LINKS["contact"]))

        self.btn_github = QPushButton()
        self.btn_github.setObjectName("IconMiniBtn")
        self.btn_github.clicked.connect(lambda: self._open_external_url(SOCIAL_LINKS["github"]))

        social_line.addWidget(self.btn_yt)
        social_line.addWidget(self.btn_ig)
        social_line.addWidget(self.btn_fb)
        social_line.addSpacing(4)
        social_line.addWidget(self.btn_contact)
        social_line.addWidget(self.btn_github)
        social_line.addStretch()

        info_col.addLayout(top_line)
        info_col.addWidget(self.lbl_sub)
        info_col.addLayout(social_line)
        hdr_lay.addLayout(info_col, stretch=1)

        right_controls = QVBoxLayout()
        right_controls.setSpacing(6)
        top_right = QHBoxLayout()
        top_right.setSpacing(5)

        self.btn_help = QPushButton("?")
        self.btn_help.setObjectName("IconMiniBtn")
        self.btn_help.setFixedWidth(28)
        self.btn_help.clicked.connect(self._open_manual)

        self.btn_theme = QPushButton("☀/☾")
        self.btn_theme.setObjectName("IconMiniBtn")
        self.btn_theme.clicked.connect(self._toggle_theme)

        self.cmb_lang = QComboBox()
        self.cmb_lang.addItem("English", "en")
        self.cmb_lang.addItem("Türkçe", "tr")
        self.cmb_lang.addItem("Deutsch", "de")
        self.cmb_lang.currentIndexChanged.connect(self._on_lang_changed)

        top_right.addWidget(self.btn_help)
        top_right.addWidget(self.btn_theme)
        top_right.addWidget(self.cmb_lang)
        right_controls.addLayout(top_right)
        right_controls.addStretch()
        hdr_lay.addLayout(right_controls)

        main_layout.addWidget(header_card)

        sec1_box = QFrame()
        sec1_box.setObjectName("SectionBox")
        sec1_lay = QVBoxLayout(sec1_box)
        sec1_lay.setContentsMargins(10, 6, 10, 8)
        sec1_lay.setSpacing(6)

        self.lbl_sec1 = QLabel()
        self.lbl_sec1.setObjectName("SectionTitle")
        sec1_lay.addWidget(self.lbl_sec1)

        row1 = QHBoxLayout()
        row1.setSpacing(8)

        self.lbl_nic = QLabel()
        self.cmb_nic = QComboBox()
        self.cmb_nic.setMinimumWidth(210)
        self._populate_nics()
        self.cmb_nic.currentIndexChanged.connect(self._on_nic_changed)

        self.lbl_nmos = QLabel()
        self.txt_nmos_url = QLineEdit("http://192.168.10.10:8080")
        self.txt_nmos_url.setFixedWidth(165)

        self.btn_nmos = QPushButton()
        self.btn_nmos.setObjectName("PrimaryBtn")
        self.btn_nmos.clicked.connect(self._open_nmos_dialog)

        self.lbl_audio = QLabel()
        self.cmb_audio_out = QComboBox()
        self.cmb_audio_out.setMinimumWidth(190)
        self._populate_audio_devices()
        self.cmb_audio_out.currentIndexChanged.connect(lambda _idx: self._refresh_all_audio_sinks())

        self.lbl_vid_out = QLabel()
        self.cmb_vid_out = QComboBox()
        self.cmb_vid_out.setMinimumWidth(190)
        self._populate_video_targets()

        row1.addWidget(self.lbl_nic)
        row1.addWidget(self.cmb_nic)
        row1.addWidget(self.lbl_nmos)
        row1.addWidget(self.txt_nmos_url)
        row1.addWidget(self.btn_nmos)
        row1.addWidget(self.lbl_audio)
        row1.addWidget(self.cmb_audio_out)
        row1.addWidget(self.lbl_vid_out)
        row1.addWidget(self.cmb_vid_out)
        row1.addStretch()
        sec1_lay.addLayout(row1)

        main_layout.addWidget(sec1_box)

        sec2_box = QFrame()
        sec2_box.setObjectName("SectionBox")
        sec2_lay = QVBoxLayout(sec2_box)
        sec2_lay.setContentsMargins(10, 6, 10, 8)
        sec2_lay.setSpacing(6)

        sec2_top = QHBoxLayout()
        self.lbl_sec2 = QLabel()
        self.lbl_sec2.setObjectName("SectionTitle")

        self.lbl_layout = QLabel()
        self.cmb_layout = QComboBox()
        self.cmb_layout.addItem("", 2)
        self.cmb_layout.addItem("", 4)
        self.cmb_layout.setCurrentIndex(1)
        self.cmb_layout.currentIndexChanged.connect(self._on_layout_changed)

        self.btn_test_suite = QPushButton()
        self.btn_test_suite.setObjectName("PrimaryBtn")
        self.btn_test_suite.clicked.connect(self._open_test_suite)

        self.btn_gst_check = QPushButton()
        self.btn_gst_check.clicked.connect(self._check_or_download_gstreamer)

        self.btn_save_preset = QPushButton()
        self.btn_save_preset.clicked.connect(self._save_preset)

        self.btn_load_preset = QPushButton()
        self.btn_load_preset.clicked.connect(self._load_preset)

        self.btn_stop_all = QPushButton()
        self.btn_stop_all.setObjectName("DangerBtn")
        self.btn_stop_all.clicked.connect(self._stop_all_channels)

        sec2_top.addWidget(self.lbl_sec2)
        sec2_top.addStretch()
        sec2_top.addWidget(self.btn_test_suite)
        sec2_top.addWidget(self.btn_gst_check)
        sec2_top.addWidget(self.lbl_layout)
        sec2_top.addWidget(self.cmb_layout)
        sec2_top.addWidget(self.btn_save_preset)
        sec2_top.addWidget(self.btn_load_preset)
        sec2_top.addWidget(self.btn_stop_all)
        sec2_lay.addLayout(sec2_top)

        self.grid_container = QWidget()
        self.grid_container.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Expanding)
        self.grid_layout = QGridLayout(self.grid_container)
        self.grid_layout.setContentsMargins(0, 0, 0, 0)
        self.grid_layout.setSpacing(8)
        sec2_lay.addWidget(self.grid_container, stretch=1)

        devs = get_windows_audio_outputs()
        vid_targets = self._collect_video_targets()
        for i in range(4):
            ch = ChannelWidget(i, self)
            ch.populate_audio_choices(devs, self.tr_text("audio_auto"))
            ch.populate_video_choices(vid_targets, self.tr_text("vid_none"))
            ch.clicked.connect(self.select_channel)
            ch.solo_requested.connect(self.set_solo_channel)
            ch.send_output_requested.connect(self._send_channel_to_output)
            self.channel_widgets.append(ch)

        self._rebuild_grid(4)
        main_layout.addWidget(sec2_box, stretch=1)

        self.status_bar = QStatusBar()
        self.setStatusBar(self.status_bar)

    def _setup_shortcuts(self):
        for idx in range(4):
            sc = QShortcut(QKeySequence(str(idx + 1)), self)
            sc.activated.connect(lambda i=idx: self.set_solo_channel(i))
        sc_f11 = QShortcut(QKeySequence(Qt.Key.Key_F11), self)
        sc_f11.activated.connect(lambda: self._send_channel_to_output(self.selected_channel))

    def _rebuild_grid(self, count: int):
        for i in range(4):
            self.grid_layout.setColumnStretch(i, 0)
            self.grid_layout.setRowStretch(i, 0)

        for i, ch in enumerate(self.channel_widgets):
            self.grid_layout.removeWidget(ch)
            if i >= count:
                ch.stop_pipeline()
                ch.hide()
            else:
                ch.show()

        if count == 2:
            self.grid_layout.addWidget(self.channel_widgets[0], 0, 0)
            self.grid_layout.addWidget(self.channel_widgets[1], 0, 1)
            self.grid_layout.setColumnStretch(0, 1)
            self.grid_layout.setColumnStretch(1, 1)
            self.grid_layout.setRowStretch(0, 1)
        else:
            self.grid_layout.addWidget(self.channel_widgets[0], 0, 0)
            self.grid_layout.addWidget(self.channel_widgets[1], 0, 1)
            self.grid_layout.addWidget(self.channel_widgets[2], 1, 0)
            self.grid_layout.addWidget(self.channel_widgets[3], 1, 1)
            self.grid_layout.setColumnStretch(0, 1)
            self.grid_layout.setColumnStretch(1, 1)
            self.grid_layout.setRowStretch(0, 1)
            self.grid_layout.setRowStretch(1, 1)

    def select_channel(self, index: int):
        self.selected_channel = index
        for i, ch in enumerate(self.channel_widgets):
            ch.set_selected(i == index)

    def set_solo_channel(self, index: int):
        self.select_channel(index)
        target_ch = self.channel_widgets[index]
        new_state = not target_ch.solo_enabled
        for i, ch in enumerate(self.channel_widgets):
            ch.set_solo(i == index and new_state)
        self._refresh_all_audio_sinks()

    def _refresh_all_audio_sinks(self):
        for ch in self.channel_widgets:
            if ch.mode in ("playing", "test"):
                ch._restart_for_audio_change()

    def _send_channel_to_output(self, index: int):
        try:
            self._send_channel_to_output_impl(index)
        except Exception as e:
            self.status_bar.showMessage(f"Send Out error: {e}", 5000)

    def _open_monitor_window_for_screen(self, index: int, title: str, screen):
        old_win = self.ext_monitor_windows.pop(index, None)
        if old_win is not None:
            try:
                old_win._closed_flag = True
                old_win.close()
            except Exception:
                pass

        win = ExternalMonitorWindow(title)
        if screen is not None:
            geom = screen.geometry()
            win.move(geom.topLeft())
            win.resize(geom.size())
        win.show()
        win.showFullScreen()
        self.ext_monitor_windows[index] = win

    def release_channel_output(self, index: int):
        win = self.ext_monitor_windows.pop(index, None)
        if win is not None:
            try:
                win._closed_flag = True
                win.close()
            except Exception:
                pass

    def _send_channel_to_output_impl(self, index: int):
        ch = self.channel_widgets[index]
        target = ch._effective_video_target()
        if not target:
            self._populate_video_targets()
            target = ch._effective_video_target()
        if not target:
            return

        kind = target.get("kind")
        if kind == "monitor":
            sc_idx = target.get("screen_index", 0)
            screens = QGuiApplication.screens()
            screen = screens[sc_idx] if 0 <= sc_idx < len(screens) else QGuiApplication.primaryScreen()
            self._open_monitor_window_for_screen(index, f"Technoscope CH{index + 1}", screen)
            if ch._active_decklink:
                ch.restart_running()
        elif kind == "decklink":
            # DeckLink is fed from the channel's own GStreamer process (tee branch).
            self.release_channel_output(index)
            ch.restart_running()
            self.status_bar.showMessage(f"CH{index + 1} -> {target.get('label', 'DeckLink')}", 5000)

    def _check_or_download_gstreamer(self):
        clear_gst_tool_cache()
        gst_path = find_gst_tool("gst-launch-1.0")
        if gst_path:
            self._gst_version_text = get_gst_version() or "?"
            self._populate_audio_devices(refresh=True)
            self._populate_video_targets(refresh=True)
            QMessageBox.information(
                self, "GStreamer",
                self.tr_text("gst_ok_msg", path=f"{gst_path}\nGStreamer {self._gst_version_text}")
            )
            self.status_bar.showMessage(self.tr_text("ready_bar", ver=self._gst_version_text))
            return
        reply = QMessageBox.question(
            self,
            "GStreamer",
            self.tr_text("gst_missing_prompt"),
            QMessageBox.StandardButton.Yes | QMessageBox.StandardButton.No,
            QMessageBox.StandardButton.Yes
        )
        if reply == QMessageBox.StandardButton.Yes:
            self._open_external_url(GSTREAMER_DOWNLOAD_URL)

    def start_embedded_test_tx(self, profile: dict):
        self.stop_embedded_test_tx()
        argv = gst_launch_argv(profile["pipeline"], ("-q",))
        if not argv:
            self._check_or_download_gstreamer()
            return
        try:
            self.test_tx_proc = popen_gst(argv, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            key = {"en": "label_en", "tr": "label_tr", "de": "label_de"}.get(self.current_lang, "label_en")
            self.test_tx_name = profile.get(key, profile["id"])
            self.status_bar.showMessage(self.tr_text("tx_running", name=self.test_tx_name), 5000)
        except Exception as e:
            QMessageBox.warning(self, "GStreamer TX", str(e))

    def stop_embedded_test_tx(self):
        kill_proc(self.test_tx_proc)
        self.test_tx_proc = None
        self.test_tx_name = ""

    def _open_test_suite(self):
        dlg = EmbeddedTestSuiteDialog(self, self)
        dlg.exec()

    def _stop_all_channels(self):
        self.stop_embedded_test_tx()
        for ch in self.channel_widgets:
            ch.stop_pipeline()
        for win in list(self.ext_monitor_windows.values()):
            win.close()
        self.ext_monitor_windows.clear()

    def _save_preset(self):
        path, _ = QFileDialog.getSaveFileName(self, "Save Profile", "technoscope_2110_profile.json", "JSON Files (*.json)")
        if not path:
            return
        data = {
            "app_version": APP_VERSION,
            "lang": self.current_lang,
            "theme": self.current_theme,
            "nmos_url": self.txt_nmos_url.text().strip(),
            "grid_count": self.cmb_layout.currentData(),
            "channels": [
                {
                    "sdp": ch.saved_sdp_content,
                    "solo": ch.solo_enabled,
                    "audio_out": ch.selected_audio_device.get("label") if isinstance(ch.selected_audio_device, dict) else None,
                    "audio_stream": ch.audio_stream_index,
                }
                for ch in self.channel_widgets
            ]
        }
        try:
            with open(path, "w", encoding="utf-8") as f:
                json.dump(data, f, indent=2, ensure_ascii=False)
        except Exception as e:
            QMessageBox.critical(self, "Profile", str(e))
            return
        self.status_bar.showMessage(self.tr_text("preset_saved", path=path), 4000)

    def _load_preset(self):
        path, _ = QFileDialog.getOpenFileName(self, "Load Profile", "", "JSON Files (*.json);;All Files (*)")
        if not path:
            return
        try:
            with open(path, "r", encoding="utf-8") as f:
                data = json.load(f)
        except Exception as e:
            QMessageBox.critical(self, "Profile", str(e))
            return

        idx_lang = self.cmb_lang.findData(data.get("lang"))
        if idx_lang >= 0:
            self.cmb_lang.setCurrentIndex(idx_lang)
        if data.get("theme") in ("dark", "light"):
            self.apply_theme(data["theme"])
        idx_grid = self.cmb_layout.findData(data.get("grid_count"))
        if idx_grid >= 0:
            self.cmb_layout.setCurrentIndex(idx_grid)
        if data.get("nmos_url"):
            self.txt_nmos_url.setText(data["nmos_url"])

        for i, ch_cfg in enumerate(data.get("channels", [])):
            if i >= len(self.channel_widgets):
                break
            ch = self.channel_widgets[i]
            ch.set_solo(bool(ch_cfg.get("solo", False)))
            ch.select_audio_by_label(ch_cfg.get("audio_out"))
            try:
                ch.audio_stream_index = int(ch_cfg.get("audio_stream", 0) or 0)
            except (TypeError, ValueError):
                ch.audio_stream_index = 0
            if ch_cfg.get("sdp"):
                ch.play_sdp_content(ch_cfg["sdp"])
        self.status_bar.showMessage(self.tr_text("preset_loaded", path=path), 4000)

    def _on_layout_changed(self, idx: int):
        count = self.cmb_layout.itemData(idx)
        if count in (2, 4):
            self._rebuild_grid(count)

    def _toggle_theme(self):
        next_theme = "light" if self.current_theme == "dark" else "dark"
        self.apply_theme(next_theme)

    def apply_theme(self, theme_key: str):
        self.current_theme = theme_key if theme_key in ("dark", "light") else "dark"
        self.setStyleSheet(THEMES[self.current_theme])

    def _on_lang_changed(self, idx: int):
        self.current_lang = self.cmb_lang.itemData(idx)
        self.retranslate_all()

    def _open_manual(self):
        dlg = UserManualDialog(self.current_lang, self.current_theme == "dark", self)
        dlg.exec()

    def _open_nmos_dialog(self):
        url = self.txt_nmos_url.text().strip()
        if not url:
            return
        dlg = NMOSDiscoveryDialog(url, self, self)
        if dlg.exec() == QDialog.DialogCode.Accepted:
            try:
                sdp_content = dlg.get_selected_sdp()
                if sdp_content:
                    self.channel_widgets[self.selected_channel].play_sdp_content(sdp_content)
            except Exception as e:
                QMessageBox.critical(self, "NMOS SDP Error", self.tr_text("sdp_parse_err", err=str(e)))

    def retranslate_all(self):
        self.setWindowTitle(self.tr_text("app_title"))
        self.lbl_tool_title.setText(self.tr_text("tool_title"))
        self.lbl_byline.setText(self.tr_text("byline"))
        self.lbl_sub.setText(self.tr_text("subtitle"))
        self.btn_contact.setText(self.tr_text("contact"))
        self.btn_github.setText(self.tr_text("github"))
        self.btn_help.setToolTip(self.tr_text("manual_tip"))
        self.btn_theme.setToolTip(self.tr_text("theme_toggle_tip"))

        self.lbl_sec1.setText(self.tr_text("sec_io"))
        self.lbl_nic.setText(self.tr_text("nic_label"))
        if self.cmb_nic.count() > 0:
            self.cmb_nic.setItemText(0, self.tr_text("nic_auto"))
        self.lbl_nmos.setText(self.tr_text("nmos_label"))
        self.btn_nmos.setText(self.tr_text("btn_nmos_scan"))
        self.lbl_audio.setText(self.tr_text("audio_out_label"))
        if self.cmb_audio_out.count() > 0:
            self.cmb_audio_out.setItemText(0, self.tr_text("audio_auto"))
        self.lbl_vid_out.setText(self.tr_text("vid_out_label"))
        if self.cmb_vid_out.count() > 0:
            self.cmb_vid_out.setItemText(0, self.tr_text("vid_none"))

        self.lbl_sec2.setText(self.tr_text("sec_grid"))
        self.lbl_layout.setText(self.tr_text("layout_label"))
        self.cmb_layout.setItemText(0, self.tr_text("layout_2ch"))
        self.cmb_layout.setItemText(1, self.tr_text("layout_4ch"))
        self.btn_test_suite.setText(self.tr_text("btn_test_suite"))
        self.btn_gst_check.setText(self.tr_text("btn_gst_check"))
        self.btn_save_preset.setText(self.tr_text("btn_save_preset"))
        self.btn_load_preset.setText(self.tr_text("btn_load_preset"))
        self.btn_stop_all.setText(self.tr_text("btn_stop_all"))

        for ch in self.channel_widgets:
            ch.retranslate_ui()

        if not hasattr(self, "_gst_version_text"):
            self._gst_version_text = get_gst_version() or "NOT FOUND"
        self.status_bar.showMessage(self.tr_text("ready_bar", ver=self._gst_version_text))

    def cleanup_all(self):
        if getattr(self, "_cleaned_up", False):
            return
        self._cleaned_up = True
        self.stop_embedded_test_tx()
        for ch in self.channel_widgets:
            try:
                ch.vu_timer.stop()
            except Exception:
                pass
        for win in list(self.ext_monitor_windows.values()):
            try:
                win._closed_flag = True
                win.close()
            except Exception:
                pass
        self.ext_monitor_windows.clear()
        for ch in self.channel_widgets:
            try:
                ch.stop_pipeline()
            except Exception:
                pass

    def closeEvent(self, event):
        self.cleanup_all()
        event.accept()


_ACTIVE_WINDOW: ST2110MultiViewer | None = None


def _atexit_cleanup():
    if _ACTIVE_WINDOW is not None:
        try:
            _ACTIVE_WINDOW.cleanup_all()
        except Exception:
            pass

atexit.register(_atexit_cleanup)


if __name__ == "__main__":
    app = QApplication(sys.argv)
    app.setQuitOnLastWindowClosed(True)
    window = ST2110MultiViewer()
    _ACTIVE_WINDOW = window
    window.show()
    rc = 0
    try:
        rc = app.exec()
    finally:
        window.cleanup_all()
    # All gst-launch children are already terminated above; exit hard so that
    # blocked pipe-reader threads can never keep the process alive.
    os._exit(rc)
