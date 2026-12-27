// Technoscope ST 2110 Monitor
// by Kamil Özgen · Technoscope — MIT License
// SMPTE ST 2110-20/30 akışlarını izler: SDP / NMOS, 4 kanal önizleme, VU metre, ses çıkışı, harici monitör ve DeckLink (Windows, .NET Framework 4.x)
// Görüntü ve ses, bilgisayarda kurulu GStreamer'ın gst-launch-1.0 aracıyla alınır.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Technoscope ST 2110 Monitor")]
[assembly: AssemblyProduct("Technoscope ST 2110 Monitor")]
[assembly: AssemblyCompany("Kamil Özgen · Technoscope")]
[assembly: AssemblyCopyright("© 2026 Kamil Özgen · Technoscope")]
[assembly: AssemblyDescription("SMPTE ST 2110-20/30 görüntü ve ses izleme aracı")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace Technoscope
{
    static class Dil
    {
        public static int K;
        public static readonly string[] Kodlar = { "tr", "en", "de" };
        public static readonly string[] Adlar = { "Türkçe", "English", "Deutsch" };
        public static string T(string tr, string en, string de) { return K == 1 ? en : K == 2 ? de : tr; }
        public static System.Globalization.CultureInfo Kultur { get { return new System.Globalization.CultureInfo(K == 1 ? "en-US" : K == 2 ? "de-DE" : "tr-TR"); } }

        // Kayıtlı dil; yoksa Windows'un dili
        public static void Yukle(string dosya)
        {
            string w = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            K = w == "tr" ? 0 : w == "de" ? 2 : 1;
            try
            {
                if (File.Exists(dosya))
                    foreach (var s in File.ReadAllLines(dosya, Encoding.UTF8))
                        if (s.StartsWith("AYAR|dil|")) { int i = Array.IndexOf(Kodlar, s.Substring(9)); if (i >= 0) K = i; }
            }
            catch { }
        }
    }


    // Koyu / açık tema. İlk açılışta Windows'un temasına uyar, sonra seçim hatırlanır.
    static class Tema
    {
        public static bool Koyu;

        public static Color Zemin { get { return Koyu ? Color.FromArgb(28, 30, 34) : Color.FromArgb(244, 247, 251); } }
        public static Color Yuzey { get { return Koyu ? Color.FromArgb(38, 41, 46) : Color.White; } }
        public static Color Giris { get { return Koyu ? Color.FromArgb(22, 24, 28) : Color.White; } }
        public static Color Dugme { get { return Koyu ? Color.FromArgb(54, 58, 66) : SystemColors.Control; } }
        public static Color Kenar { get { return Koyu ? Color.FromArgb(78, 84, 94) : Color.FromArgb(200, 205, 212); } }
        public static Color Metin { get { return Koyu ? Color.FromArgb(228, 232, 238) : Color.FromArgb(40, 50, 65); } }
        public static Color Ikincil { get { return Koyu ? Color.FromArgb(160, 170, 185) : Color.FromArgb(60, 70, 85); } }
        public static Color Yesil { get { return Koyu ? Color.FromArgb(95, 210, 135) : Color.FromArgb(20, 130, 70); } }
        public static Color Kirmizi { get { return Koyu ? Color.FromArgb(255, 120, 120) : Color.FromArgb(200, 40, 40); } }
        public static Color SatirDolu { get { return Koyu ? Color.FromArgb(82, 40, 42) : Color.FromArgb(253, 228, 225); } }
        public static Color SatirBos { get { return Koyu ? Color.FromArgb(30, 66, 46) : Color.FromArgb(226, 245, 233); } }
        public static readonly Color Mavi = Color.FromArgb(30, 144, 255);
        public static readonly Color Baslik = Color.FromArgb(8, 16, 32);
        public static Color Turuncu { get { return Koyu ? Color.FromArgb(255, 190, 90) : Color.FromArgb(190, 110, 0); } }

        // Açılır menüleri temaya boya
        public static void MenuBoya(ToolStrip m)
        {
            m.BackColor = Yuzey; m.ForeColor = Metin;
            if (Koyu) m.Renderer = new ToolStripProfessionalRenderer(new KoyuMenuRenkleri());
            foreach (ToolStripItem i in m.Items) { i.BackColor = Yuzey; i.ForeColor = i.Enabled ? Metin : Ikincil; }
        }

        class KoyuMenuRenkleri : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Dugme; } }
            public override Color MenuItemBorder { get { return Kenar; } }
            public override Color MenuBorder { get { return Kenar; } }
            public override Color ToolStripDropDownBackground { get { return Yuzey; } }
            public override Color ImageMarginGradientBegin { get { return Yuzey; } }
            public override Color ImageMarginGradientMiddle { get { return Yuzey; } }
            public override Color ImageMarginGradientEnd { get { return Yuzey; } }
            public override Color SeparatorDark { get { return Kenar; } }
            public override Color SeparatorLight { get { return Yuzey; } }
        }

        // Kayıtlı tema; yoksa Windows'un "uygulama modu"
        public static void Yukle(string dosya)
        {
            Koyu = false;
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    if (v is int) Koyu = (int)v == 0;
                }
            }
            catch { }
            try
            {
                if (File.Exists(dosya))
                    foreach (var s in File.ReadAllLines(dosya, Encoding.UTF8))
                        if (s.StartsWith("AYAR|tema|")) Koyu = s.Substring(10) == "koyu";
            }
            catch { }
        }

        public static string AyarSatiri() { return "AYAR|tema|" + (Koyu ? "koyu" : "acik"); }

        // Başlıktaki ☾ / ☀ düğmesi
        public static Button Dugmesi(Point konum, Action degisti)
        {
            var b = new Button
            {
                Text = Koyu ? "☀" : "☾", Location = konum, Size = new Size(30, 24), Tag = "sabit",
                FlatStyle = FlatStyle.Flat, BackColor = Baslik, ForeColor = Color.White, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Symbol", 10f), TabStop = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 120);
            new ToolTip().SetToolTip(b, Koyu ? Dil.T("Açık tema", "Light theme", "Helles Design") : Dil.T("Koyu tema", "Dark theme", "Dunkles Design"));
            b.Click += (o, e) => { Koyu = !Koyu; degisti(); };
            return b;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        static void TutamactaCalistir(Control c, Action<Control> is_)
        {
            if (c.IsHandleCreated) { try { is_(c); } catch { } }
            else c.HandleCreated += (o, e) => { try { is_(c); } catch { } };
        }

        // Pencereyi ve içindeki her şeyi seçili temaya boya
        public static void Uygula(Form f)
        {
            f.BackColor = Zemin; f.ForeColor = Metin;
            if (Koyu)
                TutamactaCalistir(f, c =>
                {
                    int v = 1;
                    if (DwmSetWindowAttribute(c.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(c.Handle, 19, ref v, 4);
                });
            foreach (Control c in f.Controls) Boya(c);
        }

        static void KoyuKaydirma(Control c)
        {
            if (Koyu) TutamactaCalistir(c, k => SetWindowTheme(k.Handle, "DarkMode_Explorer", null));
        }

        static void Boya(Control c)
        {
            if ("baslik".Equals(c.Tag) || "sabit".Equals(c.Tag)) return;
            if (c is Button)
            {
                var b = (Button)c;
                if (Koyu) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Dugme; b.ForeColor = Metin; b.FlatAppearance.BorderColor = Kenar; }
            }
            else if (c is TextBox)
            {
                c.BackColor = Giris; c.ForeColor = Metin;
                if (Koyu) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
                KoyuKaydirma(c);
            }
            else if (c is ComboBox)
            {
                c.BackColor = Giris; c.ForeColor = Metin;
                if (Koyu) ((ComboBox)c).FlatStyle = FlatStyle.Flat;
            }
            else if (c is ListBox) { c.BackColor = Giris; c.ForeColor = Metin; if (Koyu) ((ListBox)c).BorderStyle = BorderStyle.FixedSingle; KoyuKaydirma(c); }
            else if (c is ListView) { c.BackColor = Giris; c.ForeColor = Metin; ListeBasligi((ListView)c); KoyuKaydirma(c); }
            else if (c is GroupBox) { c.ForeColor = Metin; if (Koyu) ((GroupBox)c).FlatStyle = FlatStyle.Flat; }
            else if (c is CheckBox || c is RadioButton) c.ForeColor = Metin;
            else if (c is LinkLabel) { }
            else if (c is Label) c.ForeColor = c.ForeColor.ToArgb() == Color.FromArgb(60, 70, 85).ToArgb() ? Ikincil : Metin;
            else if (c is NumericUpDown) { c.BackColor = Giris; c.ForeColor = Metin; if (Koyu) ((NumericUpDown)c).BorderStyle = BorderStyle.FixedSingle; }
            else if (c is UserControl || c is Panel) c.BackColor = Yuzey;
            foreach (Control k in c.Controls) Boya(k);
        }

        // Koyu temada liste başlıklarını da koyu çiz
        static void ListeBasligi(ListView lv)
        {
            if (!Koyu) return;
            lv.OwnerDraw = true;
            lv.DrawColumnHeader += (o, e) =>
            {
                using (var b = new SolidBrush(Dugme)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(Kenar)) e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, lv.Font, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), Metin,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (o, e) => e.DrawDefault = true;
            lv.DrawSubItem += (o, e) => e.DrawDefault = true;
        }
    }


    // ================= GStreamer araçları =================
    // Program GStreamer'ı içinde taşımaz: bilgisayarda kurulu gst-launch-1.0, gst-device-monitor-1.0
    // ve gst-inspect-1.0'ı kabuk kullanmadan alt süreç olarak çalıştırır.
    static class Gst
    {
        static readonly Dictionary<string, string> onbellek = new Dictionary<string, string>();
        static readonly object kilit = new object();

        static bool Windows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        static IEnumerable<string> Klasorler()
        {
            foreach (var d in new[] { "GSTREAMER_1_0_ROOT_MSVC_X86_64", "GSTREAMER_1_0_ROOT_X86_64" })
            {
                var k = Environment.GetEnvironmentVariable(d);
                if (!string.IsNullOrEmpty(k)) yield return Path.Combine(k, "bin");
                // Program GStreamer kurulmadan önce açıldıysa değişken süreçte yoktur: makine ayarından oku
                string m = null;
                try { m = Environment.GetEnvironmentVariable(d, EnvironmentVariableTarget.Machine); } catch { }
                if (!string.IsNullOrEmpty(m) && m != k) yield return Path.Combine(m, "bin");
            }
            yield return @"C:\Program Files\gstreamer\1.0\msvc_x86_64\bin";
            yield return @"C:\gstreamer\1.0\msvc_x86_64\bin";
            yield return @"D:\gstreamer\1.0\msvc_x86_64\bin";
            yield return @"C:\Program Files\gstreamer\1.0\mingw_x86_64\bin";
            yield return @"C:\gstreamer\1.0\mingw_x86_64\bin";
            foreach (var p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (p.Trim() != "") yield return p.Trim().Trim('"');
        }

        public static void Unut() { lock (kilit) onbellek.Clear(); }

        // ad: gst-launch-1.0, gst-device-monitor-1.0, gst-inspect-1.0
        public static string Bul(string ad)
        {
            lock (kilit)
            {
                string v;
                if (onbellek.TryGetValue(ad, out v)) return v;
                v = null;
                foreach (var k in Klasorler())
                {
                    try
                    {
                        foreach (var dosya in Windows ? new[] { ad + ".exe" } : new[] { ad, ad + ".exe" })
                        {
                            var y = Path.Combine(k, dosya);
                            if (File.Exists(y)) { v = y; break; }
                        }
                    }
                    catch { }
                    if (v != null) break;
                }
                onbellek[ad] = v;
                return v;
            }
        }

        public static string Launch { get { return Bul("gst-launch-1.0"); } }

        // Windows komut satırı kuralına göre tırnakla (CommandLineToArgvW / MSVCRT ile aynı)
        public static string Tirnakla(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"', '\n' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int ters = 0;
            foreach (char c in a)
            {
                if (c == '\\') { ters++; continue; }
                if (c == '"') { sb.Append('\\', ters * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', ters); sb.Append(c); }
                ters = 0;
            }
            sb.Append('\\', ters * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string Satir(IEnumerable<string> argumanlar) { return string.Join(" ", argumanlar.Select(Tirnakla)); }

        static ProcessStartInfo Bilgi(string exe, IEnumerable<string> argumanlar)
        {
            var psi = new ProcessStartInfo(exe, Satir(argumanlar))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = false,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            try
            {
                string bin = Path.GetDirectoryName(exe);
                string yol = psi.EnvironmentVariables["PATH"] ?? "";
                if (!yol.Split(Path.PathSeparator).Any(p => string.Equals(p.Trim(), bin, StringComparison.OrdinalIgnoreCase)))
                    psi.EnvironmentVariables["PATH"] = bin + Path.PathSeparator + yol;
            }
            catch { }
            return psi;
        }

        // gst-launch'ı başlat. stdout ikili okunacaksa çıktı yönlendirilir.
        public static Process Baslat(List<string> boru, string bayrak, bool cikti, bool hata)
        {
            string exe = Launch;
            if (exe == null) throw new FileNotFoundException("gst-launch-1.0");
            var a = new List<string>();
            if (!string.IsNullOrEmpty(bayrak)) a.Add(bayrak);
            a.AddRange(boru);
            var psi = Bilgi(exe, a);
            psi.RedirectStandardOutput = cikti;
            psi.RedirectStandardError = hata;
            var p = Process.Start(psi);
            Is.Ekle(p);
            return p;
        }

        // Kısa süren araç: çıktıyı (stdout + stderr) döndürür
        public static int Calistir(string ad, string[] argumanlar, int sureMs, out string cikti)
        {
            cikti = "";
            string exe = Bul(ad);
            if (exe == null) return -2;
            try
            {
                var psi = Bilgi(exe, argumanlar);
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    Is.Ekle(p);
                    var ms = new MemoryStream();
                    var t1 = Task.Run(() => p.StandardOutput.BaseStream.CopyTo(ms));
                    string hataYazi = "";
                    var t2 = Task.Run(() => { hataYazi = p.StandardError.ReadToEnd(); });
                    if (!p.WaitForExit(sureMs)) { try { p.Kill(); } catch { } }
                    Task.WaitAll(new[] { t1, t2 }, 3000);
                    cikti = Coz(ms.ToArray()) + hataYazi;
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch (Exception ex) { cikti = ex.Message; return -1; }
        }

        // GStreamer çıktısı genelde UTF-8; değilse Windows'un ANSI kod sayfası
        public static string Coz(byte[] b)
        {
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch { return Encoding.Default.GetString(b); }
        }

        public static string Surum()
        {
            string o;
            if (Calistir("gst-launch-1.0", new[] { "--version" }, 6000, out o) != 0) return null;
            var m = Regex.Match(o, @"GStreamer\s+(\d+\.\d+\.\d+)");
            return m.Success ? m.Groups[1].Value : "?";
        }

        public static bool ElemanVar(string eleman)
        {
            string o;
            return Calistir("gst-inspect-1.0", new[] { "--exists", eleman }, 8000, out o) == 0;
        }

        public static void Durdur(Process p)
        {
            if (p == null) return;
            try { if (!p.HasExited) { p.Kill(); p.WaitForExit(1500); } } catch { }
            try { p.Dispose(); } catch { }
        }
    }

    // Program kapanınca (çökse bile) bütün gst-launch süreçleri de kapanır: Windows iş nesnesi
    static class Is
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string ad);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int tur, IntPtr bilgi, uint boy);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr surec);

        [StructLayout(LayoutKind.Sequential)]
        struct Temel { public long a, b; public uint Bayrak; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; }
        [StructLayout(LayoutKind.Sequential)]
        struct Sayac { public ulong a, b, c, d, e, f; }
        [StructLayout(LayoutKind.Sequential)]
        struct Genis { public Temel T; public Sayac S; public UIntPtr i, j, k, l; }

        static IntPtr job = IntPtr.Zero;
        static bool denendi;

        public static void Ekle(Process p)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || p == null) return;
            try
            {
                if (!denendi)
                {
                    denendi = true;
                    var h = CreateJobObject(IntPtr.Zero, null);
                    var g = new Genis();
                    g.T.Bayrak = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    int boy = Marshal.SizeOf(typeof(Genis));
                    IntPtr m = Marshal.AllocHGlobal(boy);
                    Marshal.StructureToPtr(g, m, false);
                    if (SetInformationJobObject(h, 9, m, (uint)boy)) job = h;
                    Marshal.FreeHGlobal(m);
                }
                if (job != IntPtr.Zero) AssignProcessToJobObject(job, p.Handle);
            }
            catch { }
        }
    }

    // ================= SDP =================
    class SdpAkis
    {
        public bool Video;
        public string Ip;
        public int Port, Pt;
        public int Genislik = 1920, Yukseklik = 1080;
        public string Fps = "50", Ornekleme = "YCbCr-4:2:2", Derinlik = "10";
        public string Kodlama = "L24";
        public int Hiz = 48000, Kanal = 2;
        public string Kaynak; // a=source-filter (SSM)

        public string Adres { get { return Ip + ":" + Port; } }
        public double FpsSayi
        {
            get
            {
                var p = Fps.Split('/');
                double a, b = 1;
                if (!double.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)) return 0;
                if (p.Length > 1) double.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b);
                return b == 0 ? 0 : a / b;
            }
        }
        public string FpsYazi { get { double f = FpsSayi; return f == 0 ? Fps : Math.Abs(f - Math.Round(f)) < 0.01 ? Math.Round(f).ToString() : f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); } }
        public bool Bit10 { get { return Derinlik == "10"; } }
        // Ham video bant genişliği (Mbit/s), yaklaşık
        public double Mbps
        {
            get
            {
                if (!Video) return Hiz * Kanal * (Kodlama == "L16" ? 16 : 24) / 1e6;
                double bit = Ornekleme.Contains("4:4:4") || Ornekleme.StartsWith("RGB") ? 3 : Ornekleme.Contains("4:2:0") ? 1.5 : 2;
                int d; if (!int.TryParse(Derinlik, out d)) d = 10;
                return Genislik * Yukseklik * bit * d * FpsSayi / 1e6 * 1.05;
            }
        }
    }

    class SdpBilgi
    {
        public string Oturum = "ST 2110";
        public SdpAkis Video;
        public List<SdpAkis> Sesler = new List<SdpAkis>();
    }

    static class Sdp
    {
        public static SdpBilgi Coz(string metin)
        {
            var b = new SdpBilgi();
            SdpAkis su = null; bool digerMedya = false;
            string varsayilanIp = null, varsayilanKaynak = null;
            foreach (var ham in (metin ?? "").Replace("\r", "").Split('\n'))
            {
                string s = ham.Trim();
                if (s.StartsWith("s=")) { var o = s.Substring(2).Trim(); if (o != "" && o != "-") b.Oturum = o; }
                else if (s.StartsWith("c=IN IP4 "))
                {
                    var p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 3)
                    {
                        string ip = p[2].Split('/')[0];
                        if (su == null && !digerMedya) varsayilanIp = ip; else if (su != null) su.Ip = ip;
                    }
                }
                else if (s.StartsWith("m="))
                {
                    var p = s.Substring(2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    su = null; digerMedya = true;
                    int port, pt;
                    if (p.Length < 3 || !int.TryParse(p[1].Split('/')[0], out port)) continue;
                    if (p.Length < 4 || !int.TryParse(p[3], out pt)) pt = p[0] == "video" ? 96 : 97;
                    if (p[0] == "video")
                    {
                        su = new SdpAkis { Video = true, Ip = varsayilanIp, Port = port, Pt = pt, Kaynak = varsayilanKaynak };
                        if (b.Video == null) b.Video = su; else su = null;
                    }
                    else if (p[0] == "audio")
                    {
                        su = new SdpAkis { Video = false, Ip = varsayilanIp, Port = port, Pt = pt, Kaynak = varsayilanKaynak };
                        b.Sesler.Add(su);
                    }
                }
                else if (s.StartsWith("a=source-filter:"))
                {
                    var p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 6) { if (su != null) su.Kaynak = p[5]; else if (!digerMedya) varsayilanKaynak = p[5]; }
                }
                else if (su != null && s.StartsWith("a=rtpmap:") && !su.Video)
                {
                    var m = Regex.Match(s, @"a=rtpmap:\d+\s+(L\d+|AM824)/(\d+)(?:/(\d+))?", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        su.Kodlama = m.Groups[1].Value.ToUpperInvariant();
                        su.Hiz = int.Parse(m.Groups[2].Value);
                        su.Kanal = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 1;
                    }
                }
                else if (su != null && s.StartsWith("a=fmtp:") && su.Video)
                {
                    Func<string, string> al = k => { var m = Regex.Match(s, @"(?:^|[\s;])" + k + @"=([^;\s]+)"); return m.Success ? m.Groups[1].Value : null; };
                    int v;
                    if (int.TryParse(al("width") ?? "", out v)) su.Genislik = v;
                    if (int.TryParse(al("height") ?? "", out v)) su.Yukseklik = v;
                    su.Ornekleme = al("sampling") ?? su.Ornekleme;
                    su.Derinlik = al("depth") ?? su.Derinlik;
                    su.Fps = al("exactframerate") ?? su.Fps;
                }
            }
            foreach (var a in new[] { b.Video }.Concat(b.Sesler))
                if (a != null && string.IsNullOrEmpty(a.Ip)) a.Ip = varsayilanIp;
            return b;
        }

        public static string Ornek(int kanal)
        {
            return "v=0\n" +
                   "o=- " + (1000 + kanal) + " 1 IN IP4 192.168.10.20\n" +
                   "s=Technoscope CH" + kanal + " 1080p50\n" +
                   "t=0 0\n" +
                   "m=video " + (5000 + (kanal - 1) * 10) + " RTP/AVP 96\n" +
                   "c=IN IP4 239.100.1." + kanal + "/64\n" +
                   "a=rtpmap:96 raw/90000\n" +
                   "a=fmtp:96 sampling=YCbCr-4:2:2; width=1920; height=1080; depth=10; exactframerate=50; colorimetry=BT709; PM=2110GPM; TP=2110TPN; SSN=ST2110-20:2017\n" +
                   "m=audio " + (5002 + (kanal - 1) * 10) + " RTP/AVP 97\n" +
                   "c=IN IP4 239.100.2." + kanal + "/64\n" +
                   "a=rtpmap:97 L24/48000/2\n" +
                   "a=ptime:1\n";
        }

        public static string Ozet(SdpBilgi b)
        {
            var sb = new StringBuilder();
            if (b.Video != null)
                sb.AppendLine(Dil.T("Görüntü: ", "Video: ", "Video: ") + b.Video.Genislik + "x" + b.Video.Yukseklik + " @" + b.Video.FpsYazi + " · " + b.Video.Ornekleme + " " + b.Video.Derinlik + " bit · " + b.Video.Adres +
                              " · ≈" + (b.Video.Mbps >= 1000 ? (b.Video.Mbps / 1000).ToString("0.00") + " Gbit/s" : Math.Round(b.Video.Mbps) + " Mbit/s"));
            for (int i = 0; i < b.Sesler.Count; i++)
            {
                var a = b.Sesler[i];
                sb.AppendLine(Dil.T("Ses A", "Audio A", "Audio A") + (i + 1) + ": " + a.Kodlama + " · " + (a.Hiz / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " kHz · " + a.Kanal + Dil.T(" kanal · ", " ch · ", " Kanäle · ") + a.Adres);
            }
            if (b.Video == null && b.Sesler.Count == 0) sb.AppendLine(Dil.T("SDP'de görüntü ya da ses akışı bulunamadı.", "No video or audio stream found in the SDP.", "Kein Video- oder Audiostream im SDP gefunden."));
            return sb.ToString().TrimEnd();
        }
    }

    // ================= Boru hatları (gst-launch argümanları) =================
    static class Boru
    {
        public const int OnizlemeFps = 25;
        public const int VideoTampon = 64 * 1024 * 1024;
        public const int SesTampon = 4 * 1024 * 1024;

        public static void Ekle(List<string> t, string s) { t.AddRange(s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }

        // Önizleme boyutu: genişlik sabit, yükseklik kaynağın en-boy oranından (çift sayı)
        public static Size OnizlemeBoyutu(int kaynakG, int kaynakY, int hedefG)
        {
            if (kaynakG <= 0 || kaynakY <= 0) { kaynakG = 16; kaynakY = 9; }
            int g = Math.Min(hedefG, Math.Max(64, kaynakG));
            g -= g % 4;
            int y = (int)Math.Round(g * (double)kaynakY / kaynakG);
            y -= y % 2;
            return new Size(g, Math.Max(2, y));
        }

        public static List<string> UdpSrc(SdpAkis a, string caps, int tampon, string arayuz)
        {
            var t = new List<string> { "udpsrc", "address=" + a.Ip, "port=" + a.Port, "auto-multicast=true", "buffer-size=" + tampon };
            if (!string.IsNullOrEmpty(arayuz)) t.Add("multicast-iface=" + arayuz);
            t.Add("caps=" + caps);
            return t;
        }

        public static string VideoCaps(SdpAkis v)
        {
            return "application/x-rtp,media=(string)video,clock-rate=(int)90000,encoding-name=(string)RAW,sampling=(string)" + v.Ornekleme +
                   ",depth=(string)" + v.Derinlik + ",width=(string)" + v.Genislik + ",height=(string)" + v.Yukseklik + ",payload=(int)" + v.Pt;
        }

        public static string SesCaps(SdpAkis a)
        {
            return "application/x-rtp,media=(string)audio,clock-rate=(int)" + a.Hiz + ",encoding-name=(string)" + a.Kodlama +
                   ",channels=(int)" + a.Kanal + ",payload=(int)" + a.Pt;
        }

        // DeckLink: video tee ile ikiye ayrılır; bir kol karta, bir kol önizlemeye
        static void Onizleme(List<string> t, Size boy, int deckLink)
        {
            if (deckLink >= 0)
            {
                Ekle(t, "tee name=ayir ayir. ! queue max-size-buffers=4 leaky=downstream ! videoconvert ! decklinkvideosink device-number=" + deckLink + " mode=auto sync=false ayir. ! queue max-size-buffers=2 leaky=downstream !");
            }
            Ekle(t, "videorate max-rate=" + OnizlemeFps + " ! videoconvert ! videoscale ! video/x-raw,format=BGR,width=" + boy.Width + ",height=" + boy.Height + ",pixel-aspect-ratio=1/1 ! fdsink fd=1 sync=false");
        }

        public static List<string> Video(SdpAkis v, string arayuz, Size boy, int deckLink)
        {
            var t = UdpSrc(v, VideoCaps(v), VideoTampon, arayuz);
            Ekle(t, "! rtpjitterbuffer latency=40 ! rtpvrawdepay !");
            Onizleme(t, boy, deckLink);
            return t;
        }

        public static List<string> SiyahVideo(Size boy)
        {
            var t = new List<string>();
            Ekle(t, "videotestsrc pattern=black is-live=true ! video/x-raw,width=" + boy.Width + ",height=" + boy.Height + ",framerate=5/1 !");
            Onizleme(t, boy, -1);
            return t;
        }

        public static List<string> TestVideo(Size boy, int deckLink)
        {
            var t = new List<string>();
            int g = deckLink >= 0 ? 1920 : boy.Width, y = deckLink >= 0 ? 1080 : boy.Height;
            Ekle(t, "videotestsrc pattern=smpte is-live=true ! video/x-raw,width=" + g + ",height=" + y + ",framerate=25/1 !");
            Onizleme(t, boy, deckLink);
            return t;
        }

        // Ses zinciri: L24 depay S24BE verir; audioconvert şart. level her durumda çalışır (VU metre).
        // cihaz == null: Windows varsayılanı; eleman == "": sessiz (sadece VU)
        static void SesSonu(List<string> t, string eleman, string cihaz)
        {
            Ekle(t, "audioconvert ! level interval=50000000 post-messages=true ! audioconvert ! audioresample !");
            if (eleman == "") Ekle(t, "fakesink sync=false");
            else if (!string.IsNullOrEmpty(eleman) && !string.IsNullOrEmpty(cihaz)) { t.Add(eleman); t.Add("device=\"" + cihaz + "\""); t.Add("sync=false"); }
            else Ekle(t, "autoaudiosink sync=false");
        }

        public static List<string> Ses(SdpAkis a, string arayuz, string eleman, string cihaz)
        {
            var t = UdpSrc(a, SesCaps(a), SesTampon, arayuz);
            Ekle(t, "! rtpjitterbuffer latency=20 ! " + (a.Kodlama == "L16" ? "rtpL16depay" : "rtpL24depay") + " !");
            SesSonu(t, eleman, cihaz);
            return t;
        }

        public static List<string> TestSes(string eleman, string cihaz)
        {
            var t = new List<string>();
            Ekle(t, "audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! audio/x-raw,rate=48000,channels=2 !");
            SesSonu(t, eleman, cihaz);
            return t;
        }

        public static bool SesDesteklenir(SdpAkis a) { return a.Kodlama == "L24" || a.Kodlama == "L16"; }

        // "level" mesajındaki rms değerleri (dB)
        static readonly Regex rms = new Regex(@"rms=\(\w+\)\s*[<{]\s*([^>}]*)[>}]");
        public static double[] Seviyeler(string satir)
        {
            if (satir == null || satir.IndexOf("rms=", StringComparison.Ordinal) < 0) return null;
            var m = rms.Match(satir);
            if (!m.Success) return null;
            var l = new List<double>();
            foreach (var p in m.Groups[1].Value.Split(','))
            {
                double d;
                if (double.TryParse(p.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
                    l.Add(double.IsNegativeInfinity(d) || double.IsNaN(d) ? -120 : d);
                else if (p.Trim().StartsWith("-inf")) l.Add(-120);
            }
            return l.Count > 0 ? l.ToArray() : null;
        }

        static readonly Regex hataSatiri = new Regex(@"ERROR: from element \S+?: (.*)");
        public static string Hata(string satir)
        {
            if (string.IsNullOrEmpty(satir)) return null;
            var m = hataSatiri.Match(satir);
            if (m.Success) return (satir.IndexOf("GstDecklink", StringComparison.OrdinalIgnoreCase) >= 0 ? "DeckLink: " : "") + m.Groups[1].Value.Trim();
            if (satir.StartsWith("ERROR") || satir.Contains("erroneous pipeline")) return satir.Trim();
            return null;
        }

        // Hata mesajını kullanıcıya anlaşılır hale getir
        public static string Acikla(string hata)
        {
            if (hata == null) return null;
            var m = Regex.Match(hata, "no element \"([^\"]+)\"");
            if (m.Success) return string.Format(Dil.T("GStreamer'da \"{0}\" bileşeni yok. GStreamer'ı \"Complete\" (tam) kurulumla yeniden kurun.", "GStreamer has no \"{0}\" element. Reinstall GStreamer with the \"Complete\" setup.", "GStreamer hat kein Element \"{0}\". GStreamer mit der Installation \"Complete\" neu installieren."), m.Groups[1].Value);
            if (hata.Contains("no property \"mode\"") || (hata.Contains("mode") && hata.Contains("decklink")))
                return Dil.T("DeckLink 'mode=auto' bu GStreamer sürümünde yok (1.20 ve üstü gerekir).", "DeckLink 'mode=auto' is not available in this GStreamer version (1.20 or later required).", "DeckLink 'mode=auto' gibt es in dieser GStreamer-Version nicht (1.20 oder neuer nötig).");
            if (hata.StartsWith("DeckLink: ")) return Dil.T("DeckLink kartı açılamadı: kart başka programda kullanımda, Desktop Video sürücüsü yok ya da akışın biçimini kart desteklemiyor.", "Could not open the DeckLink card: it is used by another program, the Desktop Video driver is missing or the card does not support the stream format.", "DeckLink-Karte nicht geöffnet: von anderem Programm belegt, Desktop-Video-Treiber fehlt oder die Karte unterstützt das Format nicht.");
            if (hata.Contains("Could not get/set settings from/on resource") || hata.Contains("Could not open resource"))
                return Dil.T("Ağ kaynağı açılamadı (port kullanımda ya da ağ kartı adı hatalı olabilir): ", "Could not open the network resource (port in use or wrong network card name): ", "Netzwerkressource nicht geöffnet (Port belegt oder falscher Kartenname): ") + hata;
            if (hata.Contains("not-negotiated")) return Dil.T("Biçim uyuşmadı (SDP ile gelen akış farklı olabilir): ", "Format negotiation failed (stream may not match the SDP): ", "Formatverhandlung fehlgeschlagen (Stream passt evtl. nicht zum SDP): ") + hata;
            return hata;
        }
    }

    // ================= Ses ve video çıkışları =================
    class SesCihazi
    {
        public string Ad, Eleman, Kimlik;
        public override string ToString() { return Ad; }
    }

    class DeckLinkCikisi
    {
        public int No; public string Ad;
    }

    static class Cihazlar
    {
        static readonly Dictionary<string, int> oncelik = new Dictionary<string, int> { { "wasapi2sink", 0 }, { "wasapisink", 1 }, { "directsoundsink", 2 } };
        static readonly Regex adRx = new Regex(@"^\s*name\s*:\s*(.+?)\s*$", RegexOptions.Multiline);
        static readonly Regex launchRx = new Regex("!\\s*(\\w+sink)\\b[^\\n]*?\\bdevice=\"([^\"]+)\"");

        static IEnumerable<string> Bloklar(string cikti)
        {
            return (cikti ?? "").Replace("\r", "").Split(new[] { "Device found:" }, StringSplitOptions.None).Skip(1);
        }

        public static List<SesCihazi> SesCoz(string cikti)
        {
            var en = new Dictionary<string, SesCihazi>();
            foreach (var b in Bloklar(cikti))
            {
                var a = adRx.Match(b); var l = launchRx.Match(b);
                if (!a.Success || !l.Success || !oncelik.ContainsKey(l.Groups[1].Value)) continue;
                var c = new SesCihazi { Ad = a.Groups[1].Value, Eleman = l.Groups[1].Value, Kimlik = l.Groups[2].Value };
                SesCihazi o;
                if (!en.TryGetValue(c.Ad, out o) || oncelik[c.Eleman] < oncelik[o.Eleman]) en[c.Ad] = c;
            }
            return en.Values.OrderBy(x => x.Ad, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static List<DeckLinkCikisi> DeckLinkCoz(string cikti)
        {
            var l = new List<DeckLinkCikisi>();
            foreach (var b in Bloklar(cikti))
            {
                if (b.IndexOf("decklink", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var n = Regex.Match(b, @"device-number=(\d+)");
                if (!n.Success) continue;
                int no = int.Parse(n.Groups[1].Value);
                if (l.Any(x => x.No == no)) continue;
                var a = adRx.Match(b);
                l.Add(new DeckLinkCikisi { No = no, Ad = a.Success ? a.Groups[1].Value : "DeckLink" });
            }
            return l;
        }

        public static List<SesCihazi> Sesler()
        {
            string o;
            if (Gst.Calistir("gst-device-monitor-1.0", new[] { "Audio/Sink" }, 15000, out o) == -2) return new List<SesCihazi>();
            return SesCoz(o);
        }

        public static List<DeckLinkCikisi> DeckLinkler()
        {
            string o;
            Gst.Calistir("gst-device-monitor-1.0", new[] { "Video/Sink" }, 15000, out o);
            var l = DeckLinkCoz(o);
            if (l.Count == 0 && Gst.ElemanVar("decklinkvideosink")) l.Add(new DeckLinkCikisi { No = 0, Ad = "DeckLink" });
            return l;
        }
    }

    // ================= Ağ kartı =================
    static class AgKarti
    {
        [DllImport("iphlpapi.dll", CharSet = CharSet.Ansi)] static extern IntPtr if_indextoname(uint index, StringBuilder ad);
        [DllImport("iphlpapi.dll", CharSet = CharSet.Ansi)] public static extern uint if_nametoindex(string ad);

        public static int Indeks(NetworkInterface n)
        {
            try { var p = n.GetIPProperties().GetIPv4Properties(); return p == null ? -1 : p.Index; } catch { return -1; }
        }

        // GStreamer'ın multicast-iface için beklediği ad. Windows'ta if_indextoname (ör. ethernet_32769):
        // GLib bunu if_nametoindex ile çözer; eski ve yeni GLib sürümlerinin hepsi kabul eder.
        public static string GstAdi(NetworkInterface n)
        {
            if (n == null) return null;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return n.Name;
            try
            {
                int i = Indeks(n);
                if (i <= 0) return null;
                var sb = new StringBuilder(260);
                if (if_indextoname((uint)i, sb) == IntPtr.Zero) return null;
                return sb.ToString();
            }
            catch { return null; }
        }

        public static string Ipv4(NetworkInterface n)
        {
            try { var a = n.GetIPProperties().UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork); return a == null ? null : a.Address.ToString(); }
            catch { return null; }
        }
    }

    // ================= Gömülü test vericileri =================
    class TestProfili
    {
        public string Bat, Tr, En, De, SdpAdi, Sdp, Boru;
        public string Ad { get { return Dil.T(Tr, En, De); } }
    }

    static class TestVerici
    {
        static string SesSdp(int no, int port, string ip, int pt)
        {
            return "m=audio " + port + " RTP/AVP " + pt + "\nc=IN IP4 " + ip + "/64\na=rtpmap:" + pt + " L24/48000/2\na=ptime:1\n";
        }
        static string VideoSdp(int g, int y, int fps, int port, string ip)
        {
            return "m=video " + port + " RTP/AVP 96\nc=IN IP4 " + ip + "/64\na=rtpmap:96 raw/90000\na=fmtp:96 sampling=YCbCr-4:2:2; width=" + g + "; height=" + y + "; depth=8; exactframerate=" + fps + "\n";
        }
        static string Bas(int no, string ad) { return "v=0\no=- " + (1000 + no) + " 1 IN IP4 192.168.10.20\ns=" + ad + "\nt=0 0\n"; }

        const string Ses1 = "audiotestsrc wave=sine freq=1000 volume=0.12 is-live=true ! audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=97 min-ptime=1000000 max-ptime=1000000 ! udpsink host=239.100.2.1 port=5002 auto-multicast=true";
        const string Ses2 = "audiotestsrc wave=sine freq=440 volume=0.10 is-live=true ! audio/x-raw,format=S24BE,rate=48000,channels=2 ! rtpL24pay pt=98 min-ptime=1000000 max-ptime=1000000 ! udpsink host=239.100.2.2 port=5004 auto-multicast=true";
        static string Vid(int g, int y, int fps, string ip, int port)
        {
            return "videotestsrc pattern=smpte is-live=true ! video/x-raw,format=UYVY,width=" + g + ",height=" + y + ",framerate=" + fps + "/1 ! rtpvrawpay pt=96 mtu=1400 ! udpsink host=" + ip + " port=" + port + " auto-multicast=true";
        }

        public static readonly TestProfili[] Profiller =
        {
            new TestProfili { Bat = "01_Sesler.bat", SdpAdi = "01_Sesler_A1_A2.sdp",
                Tr = "Sadece sesler (A1 1 kHz + A2 440 Hz)", En = "Audio only (A1 1 kHz + A2 440 Hz)", De = "Nur Audio (A1 1 kHz + A2 440 Hz)",
                Sdp = Bas(1, "Technoscope Test Audio A1+A2") + SesSdp(1, 5002, "239.100.2.1", 97) + SesSdp(2, 5004, "239.100.2.2", 98), Boru = Ses1 + " " + Ses2 },
            new TestProfili { Bat = "02_Video_720p25_1GbE.bat", SdpAdi = "02_Video_720p25_1GbE.sdp",
                Tr = "Video 720p25 (1 GbE'ye sığar, ≈390 Mbit/s)", En = "Video 720p25 (fits 1 GbE, ≈390 Mbit/s)", De = "Video 720p25 (passt in 1 GbE, ≈390 Mbit/s)",
                Sdp = Bas(2, "Technoscope Test 720p25") + VideoSdp(1280, 720, 25, 5010, "239.100.1.2"), Boru = Vid(1280, 720, 25, "239.100.1.2", 5010) },
            new TestProfili { Bat = "03_Video_Ses_720p25_1GbE.bat", SdpAdi = "03_Video_Ses_720p25_1GbE.sdp",
                Tr = "Video 720p25 + 2 ses (1 GbE)", En = "Video 720p25 + 2 audio (1 GbE)", De = "Video 720p25 + 2 Audio (1 GbE)",
                Sdp = Bas(3, "Technoscope Test 720p25 + A1 + A2") + VideoSdp(1280, 720, 25, 5010, "239.100.1.2") + SesSdp(1, 5002, "239.100.2.1", 97) + SesSdp(2, 5004, "239.100.2.2", 98),
                Boru = Vid(1280, 720, 25, "239.100.1.2", 5010) + " " + Ses1 + " " + Ses2 },
            new TestProfili { Bat = "04_Video_Ses_1080p50_10GbE.bat", SdpAdi = "04_Video_Ses_1080p50_10GbE.sdp",
                Tr = "Video 1080p50 + 2 ses (10 GbE, ≈1,7 Gbit/s)", En = "Video 1080p50 + 2 audio (10 GbE, ≈1.7 Gbit/s)", De = "Video 1080p50 + 2 Audio (10 GbE, ≈1,7 Gbit/s)",
                Sdp = Bas(4, "Technoscope Test 1080p50 + A1 + A2") + VideoSdp(1920, 1080, 50, 5000, "239.100.1.1") + SesSdp(1, 5002, "239.100.2.1", 97) + SesSdp(2, 5004, "239.100.2.2", 98),
                Boru = Vid(1920, 1080, 50, "239.100.1.1", 5000) + " " + Ses1 + " " + Ses2 },
            new TestProfili { Bat = "05_Video_2160p50_25GbE.bat", SdpAdi = "05_Video_2160p50_25GbE.sdp",
                Tr = "Video 2160p50 (25 GbE, ≈6,9 Gbit/s)", En = "Video 2160p50 (25 GbE, ≈6.9 Gbit/s)", De = "Video 2160p50 (25 GbE, ≈6,9 Gbit/s)",
                Sdp = Bas(5, "Technoscope Test 2160p50") + VideoSdp(3840, 2160, 50, 5000, "239.100.1.1"), Boru = Vid(3840, 2160, 50, "239.100.1.1", 5000) },
        };

        // Profilin argümanları; ağ kartı seçiliyse udpsink'ler o karttan gönderir
        public static List<string> Argumanlar(TestProfili p, string arayuz)
        {
            var t = new List<string>();
            foreach (var s in p.Boru.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                t.Add(s);
                if (s == "auto-multicast=true" && !string.IsNullOrEmpty(arayuz)) t.Add("multicast-iface=" + arayuz);
            }
            return t;
        }

        // Dışa aktarılan .bat: GStreamer'ı kendisi bulur
        public static string Bat(TestProfili p)
        {
            var l = new List<string>
            {
                "@echo off",
                "chcp 65001 >nul",
                "title Technoscope ST 2110 Monitor - " + p.Ad,
                "set \"GST=gst-launch-1.0.exe\"",
                "if exist \"C:\\gstreamer\\1.0\\msvc_x86_64\\bin\\gst-launch-1.0.exe\" set \"GST=C:\\gstreamer\\1.0\\msvc_x86_64\\bin\\gst-launch-1.0.exe\"",
                "if exist \"C:\\Program Files\\gstreamer\\1.0\\msvc_x86_64\\bin\\gst-launch-1.0.exe\" set \"GST=C:\\Program Files\\gstreamer\\1.0\\msvc_x86_64\\bin\\gst-launch-1.0.exe\"",
                "if defined GSTREAMER_1_0_ROOT_MSVC_X86_64 if exist \"%GSTREAMER_1_0_ROOT_MSVC_X86_64%bin\\gst-launch-1.0.exe\" set \"GST=%GSTREAMER_1_0_ROOT_MSVC_X86_64%bin\\gst-launch-1.0.exe\"",
                "echo " + p.Ad,
                "echo " + Dil.T("Durdurmak icin Ctrl+C ya da pencereyi kapatin.", "Press Ctrl+C or close the window to stop.", "Zum Beenden Strg+C druecken oder Fenster schliessen."),
                "\"%GST%\" -q " + p.Boru,
                "pause"
            };
            return string.Join("\r\n", l) + "\r\n";
        }
    }

    // ================= Hassas saat =================
    static class Zaman
    {
        [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long ft);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        static int durum; // 0 bilinmiyor, 1 var, 2 yok
        public static DateTime Simdi()
        {
            if (durum != 2)
            {
                try { long f; GetSystemTimePreciseAsFileTime(out f); durum = 1; return DateTime.FromFileTimeUtc(f); }
                catch { durum = 2; }
            }
            return DateTime.UtcNow;
        }
        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static double Unix(DateTime t) { return (t - Epoch).Ticks / 1e7; }
        public static void Hassas(bool ac) { try { if (ac) timeBeginPeriod(1); else timeEndPeriod(1); } catch { } }
    }

    // ================= PTP mesajı =================
    class PtpMesaj
    {
        public int Surum;              // 1 (IEEE 1588-2002) veya 2 (IEEE 1588-2008)
        public int Tur;                // v2 messageType; v1 control alanı v2 karşılığına çevrilir
        public int Domain = -1;        // v2 domainNumber (v1: -1)
        public string Altalan = "";    // v1 subdomain (ör. _DFLT)
        public int SdoId;              // transportSpecific / majorSdoId
        public bool IkiAdim;
        public string ClockId = "";
        public int Port;
        public int Sira;
        public int LogAralik;
        public bool GmVar;
        public string GmId = "";
        public int Oncelik1 = -1, Oncelik2 = -1, Sinif = -1, Dogruluk = -1, Varyans = -1, Adim = -1, ZamanKaynagi = -1, UtcFark = int.MinValue;
        public int V1Stratum = -1;
        public string V1Kimlik = "";
        public bool V1Tercih;
        public long Saniye = -1;
        public long Nano;
        public string IstekKimlik = "";   // Delay_Req / Delay_Resp için
        public int IstekPort;
    }

    static class Ptp
    {
        public const int Sync = 0, DelayReq = 1, PdelayReq = 2, PdelayResp = 3, FollowUp = 8, DelayResp = 9, PdelayRespFU = 10, Announce = 11, Signaling = 12, Management = 13;
        public const int OlayPort = 319, GenelPort = 320;
        public static readonly string[] Gruplar = { "224.0.1.129", "224.0.1.130", "224.0.1.131", "224.0.1.132", "224.0.0.107" };

        static long U48(byte[] b, int i) { long v = 0; for (int k = 0; k < 6; k++) v = (v << 8) | b[i + k]; return v; }
        static long U32(byte[] b, int i) { return ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3]; }
        static int U16(byte[] b, int i) { return (b[i] << 8) | b[i + 1]; }

        public static string Id(byte[] b, int i, int n)
        {
            var sb = new StringBuilder();
            for (int k = 0; k < n; k++) { if (k > 0) sb.Append(':'); sb.Append(b[i + k].ToString("X2")); }
            return sb.ToString();
        }

        public static string TurAdi(int t)
        {
            switch (t)
            {
                case Sync: return "Sync"; case DelayReq: return "Delay_Req"; case PdelayReq: return "Pdelay_Req"; case PdelayResp: return "Pdelay_Resp";
                case FollowUp: return "Follow_Up"; case DelayResp: return "Delay_Resp"; case PdelayRespFU: return "Pdelay_Resp_FU"; case Announce: return "Announce";
                case Signaling: return "Signaling"; case Management: return "Management"; default: return "0x" + t.ToString("X");
            }
        }

        // Ham UDP yükünü çözer. PTP değilse null.
        public static PtpMesaj Coz(byte[] b, int n)
        {
            if (b == null || n < 34) return null;
            if ((b[1] & 0x0F) == 2)
            {
                var m = new PtpMesaj { Surum = 2, Tur = b[0] & 0x0F, SdoId = b[0] >> 4, Domain = b[4], IkiAdim = (b[6] & 0x02) != 0 };
                m.ClockId = Id(b, 20, 8); m.Port = U16(b, 28); m.Sira = U16(b, 30); m.LogAralik = (sbyte)b[33];
                if ((m.Tur == Sync || m.Tur == FollowUp || m.Tur == DelayResp) && n >= 44) { m.Saniye = U48(b, 34); m.Nano = U32(b, 40); }
                if (m.Tur == DelayResp && n >= 54) { m.IstekKimlik = Id(b, 44, 8); m.IstekPort = U16(b, 52); }
                if (m.Tur == Announce)
                {
                    if (n < 64) return null;
                    m.UtcFark = (short)U16(b, 44); m.Oncelik1 = b[47]; m.Sinif = b[48]; m.Dogruluk = b[49]; m.Varyans = U16(b, 50);
                    m.Oncelik2 = b[52]; m.GmId = Id(b, 53, 8); m.Adim = U16(b, 61); m.ZamanKaynagi = b[63]; m.GmVar = true;
                }
                return m;
            }
            if (b[0] == 0 && b[1] == 1 && n >= 40)
            {
                var m = new PtpMesaj { Surum = 1 };
                m.Altalan = Encoding.ASCII.GetString(b, 4, 16).TrimEnd('\0', ' ');
                int ctrl = b[32];
                m.Tur = ctrl == 0 ? Sync : ctrl == 1 ? DelayReq : ctrl == 2 ? FollowUp : ctrl == 3 ? DelayResp : Management;
                m.ClockId = Id(b, 22, 6); m.Port = U16(b, 28); m.Sira = U16(b, 30);
                m.IkiAdim = true; // v1 her zaman iki adımlıdır (Follow_Up)
                if ((ctrl == 0 || ctrl == 1) && n >= 84)
                {
                    m.Saniye = U32(b, 40); m.Nano = U32(b, 44);
                    m.UtcFark = (short)U16(b, 50);
                    m.GmId = Id(b, 54, 6);
                    m.V1Stratum = b[67];
                    m.V1Kimlik = Encoding.ASCII.GetString(b, 68, 4).TrimEnd('\0', ' ');
                    m.V1Tercih = b[77] != 0;
                    m.LogAralik = (sbyte)b[83];
                    m.GmVar = ctrl == 0;
                }
                if (ctrl == 2 && n >= 52) { m.Saniye = U32(b, 44); m.Nano = U32(b, 48); }
                return m;
            }
            return null;
        }

        // ---- Mesaj üretimi (master modu ve testler için) ----
        static void Yaz16(byte[] b, int i, int v) { b[i] = (byte)(v >> 8); b[i + 1] = (byte)v; }
        static void ZamanYaz(byte[] b, int i, long sn, long ns)
        {
            for (int k = 5; k >= 0; k--) { b[i + k] = (byte)sn; sn >>= 8; }
            b[i + 6] = (byte)(ns >> 24); b[i + 7] = (byte)(ns >> 16); b[i + 8] = (byte)(ns >> 8); b[i + 9] = (byte)ns;
        }

        public static byte[] Baslik(int tur, int uzunluk, int domain, bool ikiAdim, byte[] clockId, int port, int sira, int log, int bayrak2)
        {
            var b = new byte[uzunluk];
            b[0] = (byte)(tur & 0x0F); b[1] = 2; Yaz16(b, 2, uzunluk); b[4] = (byte)domain;
            b[6] = (byte)(ikiAdim ? 0x02 : 0); b[7] = (byte)bayrak2;
            Array.Copy(clockId, 0, b, 20, 8); Yaz16(b, 28, port); Yaz16(b, 30, sira);
            b[32] = (byte)(tur == Sync ? 0 : tur == DelayReq ? 1 : tur == FollowUp ? 2 : tur == DelayResp ? 3 : 5);
            b[33] = (byte)(sbyte)log;
            return b;
        }

        public static byte[] AnnounceYap(int domain, byte[] clockId, int sira, int log, int p1, int sinif, int dogruluk, int varyans, int p2, int utcFark, int kaynak)
        {
            var b = Baslik(Announce, 64, domain, false, clockId, 1, sira, log, 0x0C); // ptpTimescale + currentUtcOffsetValid
            Yaz16(b, 44, utcFark); b[47] = (byte)p1; b[48] = (byte)sinif; b[49] = (byte)dogruluk; Yaz16(b, 50, varyans);
            b[52] = (byte)p2; Array.Copy(clockId, 0, b, 53, 8); Yaz16(b, 61, 0); b[63] = (byte)kaynak;
            return b;
        }

        public static byte[] SyncYap(int domain, byte[] clockId, int sira, int log) { return Baslik(Sync, 44, domain, true, clockId, 1, sira, log, 0x08); }

        public static byte[] FollowUpYap(int domain, byte[] clockId, int sira, int log, long sn, long ns)
        {
            var b = Baslik(FollowUp, 44, domain, false, clockId, 1, sira, log, 0x08);
            ZamanYaz(b, 34, sn, ns); return b;
        }

        public static byte[] DelayRespYap(int domain, byte[] clockId, int sira, int log, long sn, long ns, byte[] istekId, int istekPort)
        {
            var b = Baslik(DelayResp, 54, domain, false, clockId, 1, sira, log, 0x08);
            ZamanYaz(b, 34, sn, ns); Array.Copy(istekId, 0, b, 44, 8); Yaz16(b, 52, istekPort); return b;
        }

        public static byte[] IdBayt(string id)
        {
            var p = id.Split(':');
            var b = new byte[p.Length];
            for (int i = 0; i < p.Length; i++) b[i] = Convert.ToByte(p[i], 16);
            return b;
        }

        // MAC → EUI-64 Clock ID (ortasına FF:FE)
        public static byte[] ClockIdMac(byte[] mac)
        {
            if (mac == null || mac.Length < 6) mac = new byte[] { 0x02, 0x00, 0x00, 0x00, 0x00, 0x01 };
            return new[] { mac[0], mac[1], mac[2], (byte)0xFF, (byte)0xFE, mac[3], mac[4], mac[5] };
        }

        // Clock ID içinden MAC (EUI-64 ise ortadaki FF:FE çıkarılır)
        public static string Mac(string clockId)
        {
            var p = clockId.Split(':');
            if (p.Length == 8 && p[3] == "FF" && p[4] == "FE") return string.Join(":", p[0], p[1], p[2], p[5], p[6], p[7]);
            if (p.Length == 6) return clockId;
            return string.Join(":", p.Take(Math.Min(6, p.Length)));
        }

        public static string DogrulukYazi(int a)
        {
            if (a < 0) return "—";
            string[] t = { "25 ns", "100 ns", "250 ns", "1 µs", "2.5 µs", "10 µs", "25 µs", "100 µs", "250 µs", "1 ms", "2.5 ms", "10 ms", "25 ms", "100 ms", "250 ms", "1 s", "10 s", "> 10 s" };
            if (a >= 0x20 && a <= 0x31) return t[a - 0x20];
            if (a >= 0x17 && a < 0x20) { string[] y = { "1 ps", "2.5 ps", "10 ps", "25 ps", "100 ps", "250 ps", "1 ns", "2.5 ns", "10 ns" }; return y[a - 0x17]; }
            if (a == 0xFE) return Dil.T("bilinmiyor", "unknown", "unbekannt");
            return "0x" + a.ToString("X2");
        }

        public static string SinifYazi(int c)
        {
            if (c < 0) return "—";
            switch (c)
            {
                case 6: return "6 · " + Dil.T("referansa kilitli", "locked to reference", "an Referenz gekoppelt");
                case 7: return "7 · " + Dil.T("holdover", "holdover", "Holdover");
                case 13: return "13 · " + Dil.T("uygulama referansı", "application reference", "Anwendungsreferenz");
                case 14: return "14 · " + Dil.T("uygulama, holdover", "application, holdover", "Anwendung, Holdover");
                case 52: case 58: case 187: case 193: return c + " · " + Dil.T("referans kaybı", "degraded", "degradiert");
                case 248: return "248 · " + Dil.T("serbest (referanssız)", "free-running (default)", "freilaufend (Standard)");
                case 255: return "255 · " + Dil.T("sadece slave", "slave-only", "nur Slave");
                default: return c.ToString();
            }
        }

        public static string KaynakYazi(int k)
        {
            switch (k)
            {
                case 0x10: return Dil.T("Atom saati", "Atomic clock", "Atomuhr");
                case 0x20: return "GNSS / GPS";
                case 0x30: return Dil.T("Radyo (DCF77 vb.)", "Terrestrial radio", "Funk (DCF77 usw.)");
                case 0x39: return Dil.T("Seri zaman kodu", "Serial time code", "Serieller Zeitcode");
                case 0x40: return "PTP";
                case 0x50: return "NTP";
                case 0x60: return Dil.T("Elle ayarlı", "Hand set", "Manuell");
                case 0x90: return Dil.T("Diğer", "Other", "Andere");
                case 0xA0: return Dil.T("Dahili osilatör", "Internal oscillator", "Interner Oszillator");
                default: return k < 0 ? "—" : "0x" + k.ToString("X2");
            }
        }

        // BMCA veri seti karşılaştırması (aynı domain): negatif = a daha iyi
        public static int Karsilastir(PtpMesaj a, PtpMesaj b)
        {
            if (a.Surum == 1 || b.Surum == 1)
            {
                // v1: tercih edilen > düşük stratum > clock id
                int t = (b.V1Tercih ? 1 : 0) - (a.V1Tercih ? 1 : 0); if (t != 0) return t;
                t = a.V1Stratum.CompareTo(b.V1Stratum); if (t != 0) return t;
                return string.CompareOrdinal(a.GmId, b.GmId);
            }
            int r = a.Oncelik1.CompareTo(b.Oncelik1); if (r != 0) return r;
            r = a.Sinif.CompareTo(b.Sinif); if (r != 0) return r;
            r = a.Dogruluk.CompareTo(b.Dogruluk); if (r != 0) return r;
            r = a.Varyans.CompareTo(b.Varyans); if (r != 0) return r;
            r = a.Oncelik2.CompareTo(b.Oncelik2); if (r != 0) return r;
            r = string.CompareOrdinal(a.GmId, b.GmId); if (r != 0) return r;
            return a.Adim.CompareTo(b.Adim);
        }
    }

    // ================= Görülen PTP saati / cihazı =================
    class PtpSaat
    {
        public string Anahtar, ClockId, Ip = "";
        public int Surum, Port, Domain = -1, SdoId;
        public string Altalan = "";
        public bool BuPc;                       // master modundaki bu bilgisayar
        public long AnnounceSay, SyncSay, FollowSay, DelayReqSay, DelayRespSay, PdelaySay, DigerSay;
        public PtpMesaj SonAnnounce;
        public DateTime IlkGorulme, SonGorulme, SonAnnounceZamani;
        public int SyncLog = int.MinValue, AnnounceLog = int.MinValue;
        public bool IkiAdim;
        public double SyncHiz, DelayHiz, AnnounceHiz;
        long oncSync, oncDelay, oncAnn;
        public double? PtpFarkSn;               // PTP (UTC'ye çevrilmiş) − PC saati, yaklaşık
        public DateTime? PtpZaman;
        public double JitterMs = -1;            // Sync varış aralıklarının sapması (yaklaşık)
        DateTime sonSyncVaris;
        double jOrt, jKare; int jSay;

        public string AlanKisa { get { return Surum == 1 ? "v1 · " + (Altalan == "" ? "?" : Altalan) : "v2 · d" + Domain; } }
        public string Alan { get { return Surum == 1 ? "PTPv1 · " + (Altalan == "" ? "?" : Altalan) : "PTPv2 · domain " + Domain; } }
        public bool Master { get { return AnnounceSay > 0 || (Surum == 1 && SonAnnounce != null) || BuPc; } }
        public bool Istemci { get { return !Master && (DelayReqSay > 0 || PdelaySay > 0); } }

        public void SyncVaris(DateTime t)
        {
            if (sonSyncVaris != default(DateTime))
            {
                double ms = (t - sonSyncVaris).Ticks / 1e4;
                if (ms > 0 && ms < 5000)
                {
                    jSay++; double d = ms - jOrt; jOrt += d / jSay; jKare += d * (ms - jOrt);
                    if (jSay >= 5) JitterMs = Math.Sqrt(jKare / (jSay - 1));
                    if (jSay > 200) { jSay = 0; jOrt = 0; jKare = 0; }
                }
            }
            sonSyncVaris = t;
        }

        public void Hizlar(double sn)
        {
            if (sn <= 0) return;
            Func<double, double, double> yumusak = (eski, yeni) => eski <= 0 ? yeni : eski * 0.6 + yeni * 0.4;
            SyncHiz = yumusak(SyncHiz, (SyncSay - oncSync) / sn); oncSync = SyncSay;
            DelayHiz = yumusak(DelayHiz, (DelayReqSay + PdelaySay - oncDelay) / sn); oncDelay = DelayReqSay + PdelaySay;
            AnnounceHiz = yumusak(AnnounceHiz, (AnnounceSay - oncAnn) / sn); oncAnn = AnnounceSay;
        }

        // Duyuru zaman aşımı: 3 duyuru aralığı (en az 3 s; v1 için en az 6 s)
        public double ZamanAsimiSn
        {
            get
            {
                int log = Surum == 1 ? (SyncLog == int.MinValue ? 1 : SyncLog) : (AnnounceLog == int.MinValue ? 1 : AnnounceLog);
                return Math.Max(Surum == 1 ? 6 : 3, 3 * Math.Pow(2, Math.Max(-7, Math.Min(6, log))));
            }
        }

        public bool AktifMaster(DateTime simdi) { return SonAnnounce != null && (BuPc || (simdi - SonAnnounceZamani).TotalSeconds <= ZamanAsimiSn); }
    }

    // ================= Dinleyici =================
    class Izleyici
    {
        public int OlayPortu = Ptp.OlayPort, GenelPortu = Ptp.GenelPort;
        public IPAddress Kart;      // seçili kartın IPv4 adresi (null: varsayılan)
        public bool Paylas;         // Dante Controller / DVS açıkken portu paylaş
        public bool Coklu = true;   // multicast gruplarına katıl
        public readonly object Kilit = new object();
        public readonly Dictionary<string, PtpSaat> Saatler = new Dictionary<string, PtpSaat>();
        public readonly ConcurrentQueue<string> Olaylar = new ConcurrentQueue<string>();
        public long Toplam, PtpDisi;
        public Action<PtpMesaj, IPEndPoint, DateTime> DelayReqGeldi;   // master modu bağlar
        public Socket OlaySoketi { get { return s1; } }
        public Socket GenelSoketi { get { return s2; } }
        Socket s1, s2;
        volatile bool calis;

        public void Baslat()
        {
            calis = true;
            try { s1 = Ac(OlayPortu); s2 = Ac(GenelPortu); }
            catch { Durdur(); throw; }
            foreach (var s in new[] { s1, s2 })
            {
                var sk = s;
                new Thread(() => Dinle(sk)) { IsBackground = true, Name = "PTP dinle" }.Start();
            }
        }

        public void Durdur()
        {
            calis = false;
            foreach (var s in new[] { s1, s2 }) if (s != null) try { s.Close(); } catch { }
            s1 = s2 = null;
        }

        Socket Ac(int port)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                if (Paylas)
                {
                    s.ExclusiveAddressUse = false;
                    s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                }
                else
                {
                    try { s.ExclusiveAddressUse = true; } catch { }
                }
                s.Bind(new IPEndPoint(IPAddress.Any, port));
                if (Coklu)
                {
                    foreach (var g in Ptp.Gruplar)
                    {
                        try
                        {
                            var mo = Kart != null ? new MulticastOption(IPAddress.Parse(g), Kart) : new MulticastOption(IPAddress.Parse(g));
                            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, mo);
                        }
                        catch { }
                    }
                    try
                    {
                        if (Kart != null) s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, Kart.GetAddressBytes());
                        s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
                        s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, false);
                    }
                    catch { }
                }
                return s;
            }
            catch { s.Close(); throw; }
        }

        void Dinle(Socket s)
        {
            var buf = new byte[2048];
            while (calis)
            {
                EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try { n = s.ReceiveFrom(buf, ref ep); }
                catch (ObjectDisposedException) { break; }
                catch (SocketException) { if (!calis) break; continue; }
                catch { if (!calis) break; continue; }
                var t = Zaman.Simdi();
                try { Isle(buf, n, (IPEndPoint)ep, t); } catch { }
            }
        }

        void Olay(string s) { Olaylar.Enqueue(s); }

        public void Isle(byte[] b, int n, IPEndPoint kaynak, DateTime t)
        {
            var m = Ptp.Coz(b, n);
            Action<PtpMesaj, IPEndPoint, DateTime> dr = null;
            lock (Kilit)
            {
                Toplam++;
                if (m == null) { PtpDisi++; return; }
                string key = m.Surum + "|" + m.ClockId + "|" + m.Port + "|" + (m.Surum == 2 ? m.Domain.ToString() : m.Altalan);
                PtpSaat s;
                if (!Saatler.TryGetValue(key, out s))
                {
                    s = new PtpSaat { Anahtar = key, ClockId = m.ClockId, Port = m.Port, Surum = m.Surum, Domain = m.Domain, Altalan = m.Altalan, IlkGorulme = t };
                    Saatler[key] = s;
                }
                s.Ip = kaynak.Address.ToString(); s.SonGorulme = t; s.SdoId = m.SdoId;
                switch (m.Tur)
                {
                    case Ptp.Announce:
                        s.AnnounceSay++;
                        if (s.SonAnnounce == null)
                            Olay(Dil.T("Yeni master: ", "New master: ", "Neuer Master: ") + s.ClockId + " (" + s.Ip + ") · " + s.Alan + " · GM " + m.GmId + " · P1 " + m.Oncelik1 + " · class " + m.Sinif);
                        else if (s.SonAnnounce.GmId != m.GmId)
                            Olay(Dil.T("Grandmaster değişti: ", "Grandmaster changed: ", "Grandmaster gewechselt: ") + s.SonAnnounce.GmId + " → " + m.GmId + " · " + s.Alan);
                        else if (s.SonAnnounce.Sinif != m.Sinif)
                            Olay("Clock class " + s.SonAnnounce.Sinif + " → " + m.Sinif + " · " + m.GmId);
                        else if ((t - s.SonAnnounceZamani).TotalSeconds > s.ZamanAsimiSn)
                            Olay(Dil.T("Master yeniden duyuru yapıyor: ", "Master announcing again: ", "Master meldet sich wieder: ") + s.ClockId + " · " + s.Alan);
                        s.SonAnnounce = m; s.SonAnnounceZamani = t; s.AnnounceLog = m.LogAralik;
                        break;
                    case Ptp.Sync:
                        s.SyncSay++; s.SyncVaris(t);
                        if (m.Surum == 2) { s.SyncLog = m.LogAralik; s.IkiAdim = m.IkiAdim; }
                        if (m.Surum == 1 && m.GmVar)
                        {
                            s.SyncLog = m.LogAralik; s.IkiAdim = true;
                            if (s.SonAnnounce == null)
                                Olay(Dil.T("Yeni master: ", "New master: ", "Neuer Master: ") + s.ClockId + " (" + s.Ip + ") · " + s.Alan + " · GM " + m.GmId + " · stratum " + m.V1Stratum);
                            else if (s.SonAnnounce.GmId != m.GmId)
                                Olay(Dil.T("Grandmaster değişti: ", "Grandmaster changed: ", "Grandmaster gewechselt: ") + s.SonAnnounce.GmId + " → " + m.GmId + " · " + s.Alan);
                            s.SonAnnounce = m; s.SonAnnounceZamani = t;
                        }
                        if (m.Surum == 2 && !m.IkiAdim && m.Saniye >= 0) ZamanHesapla(s, m, t);
                        break;
                    case Ptp.FollowUp:
                        s.FollowSay++;
                        if (m.Saniye >= 0) ZamanHesapla(s, m, t);
                        break;
                    case Ptp.DelayReq:
                        s.DelayReqSay++;
                        dr = DelayReqGeldi;
                        break;
                    case Ptp.DelayResp: s.DelayRespSay++; break;
                    case Ptp.PdelayReq: case Ptp.PdelayResp: case Ptp.PdelayRespFU: s.PdelaySay++; break;
                    default: s.DigerSay++; break;
                }
            }
            if (dr != null) dr(m, kaynak, t);
        }

        static void ZamanHesapla(PtpSaat s, PtpMesaj m, DateTime t)
        {
            double utcFark = 0;
            if (s.Surum == 2) utcFark = (s.SonAnnounce != null && s.SonAnnounce.UtcFark != int.MinValue) ? s.SonAnnounce.UtcFark : 37;
            double ptpUtc = m.Saniye + m.Nano / 1e9 - utcFark;
            s.PtpFarkSn = ptpUtc - Zaman.Unix(t);
            try { s.PtpZaman = Zaman.Epoch.AddSeconds(Math.Max(0, Math.Min(ptpUtc, 253402300799))); } catch { s.PtpZaman = null; }
        }

        public void Hizlar(double sn) { lock (Kilit) foreach (var s in Saatler.Values) s.Hizlar(sn); }

        public void Temizle() { lock (Kilit) { Saatler.Clear(); Toplam = 0; PtpDisi = 0; } }

        public List<PtpSaat> Kopya() { lock (Kilit) return Saatler.Values.ToList(); }
    }

    // ================= Değerlendirme ve uyarılar =================
    class Uyari { public int Seviye; public string Metin; }   // 0 bilgi, 1 dikkat, 2 sorun

    class AlanOzet
    {
        public string Alan;
        public PtpSaat EnIyi;
        public List<PtpSaat> Masterlar = new List<PtpSaat>();
        public int Istemci;
        public string Profil = "";
    }

    static class Degerlendirme
    {
        public static string Profil(PtpSaat s)
        {
            if (s == null) return "";
            if (s.Surum == 1) return Dil.T("PTPv1 (Dante varsayılanı)", "PTPv1 (Dante default)", "PTPv1 (Dante-Standard)");
            if (s.SdoId == 1) return "IEEE 802.1AS (gPTP)";
            if (s.Domain == 127 && s.AnnounceLog == -2) return "SMPTE ST 2059-2";
            if (s.Domain == 127) return "SMPTE ST 2059-2 (domain 127)";
            if (s.Domain == 0 && s.SyncLog != int.MinValue && s.SyncLog <= -3) return "AES67 / Dante PTPv2";
            if (s.Domain == 0) return Dil.T("IEEE 1588 varsayılan / AES67", "IEEE 1588 default / AES67", "IEEE 1588 Standard / AES67");
            return "IEEE 1588 (domain " + s.Domain + ")";
        }

        public static List<AlanOzet> Ozetler(List<PtpSaat> liste, DateTime simdi)
        {
            var r = new List<AlanOzet>();
            foreach (var g in liste.GroupBy(x => x.Alan).OrderBy(x => x.Key))
            {
                var o = new AlanOzet { Alan = g.Key };
                o.Masterlar = g.Where(x => x.AktifMaster(simdi)).ToList();
                o.Istemci = g.Count(x => x.Istemci && (simdi - x.SonGorulme).TotalSeconds < 30);
                if (o.Masterlar.Count > 0)
                {
                    var sirali = o.Masterlar.ToList();
                    sirali.Sort((a, b) => Ptp.Karsilastir(a.SonAnnounce, b.SonAnnounce));
                    o.EnIyi = sirali[0];
                }
                else o.EnIyi = g.Where(x => x.SonAnnounce != null).OrderByDescending(x => x.SonAnnounceZamani).FirstOrDefault();
                o.Profil = Profil(o.EnIyi ?? g.First());
                if (o.EnIyi != null || o.Istemci > 0) r.Add(o);
            }
            return r;
        }

        public static List<Uyari> Uyarilar(List<PtpSaat> liste, DateTime simdi, long toplam, double dinlemeSn)
        {
            var u = new List<Uyari>();
            Action<int, string> ekle = (sv, m) => u.Add(new Uyari { Seviye = sv, Metin = m });
            if (dinlemeSn >= 8 && toplam == 0)
                ekle(2, Dil.T("Hiç PTP mesajı gelmedi. Doğru ağ kartı mı seçili? Switch'te IGMP snooping varsa querier açık mı, VLAN doğru mu, güvenlik duvarı izin veriyor mu?",
                              "No PTP messages received. Is the right network card selected? If the switch uses IGMP snooping, is a querier active? Is the VLAN right, does the firewall allow it?",
                              "Keine PTP-Nachrichten empfangen. Richtige Netzwerkkarte gewählt? Bei IGMP-Snooping: ist ein Querier aktiv? Stimmt das VLAN, lässt die Firewall es zu?"));
            var ozet = Ozetler(liste, simdi);
            foreach (var o in ozet)
            {
                var gm = o.Masterlar.Select(x => x.SonAnnounce.GmId).Distinct().ToList();
                if (o.Masterlar.Count == 0 && o.EnIyi != null)
                    ekle(2, o.Alan + ": " + Dil.T("master'dan duyuru gelmiyor (son: ", "no announce from the master (last: ", "keine Announce-Nachrichten vom Master (zuletzt: ") + o.EnIyi.SonAnnounceZamani.ToLocalTime().ToString("HH:mm:ss") + ").");
                if (gm.Count > 1)
                    ekle(2, o.Alan + ": " + Dil.T("birden fazla grandmaster duyuru yapıyor: ", "more than one grandmaster is announcing: ", "mehr als ein Grandmaster meldet sich: ") + string.Join(", ", gm) +
                        Dil.T(". BMCA'ya göre kazanması gereken: ", ". According to BMCA the winner should be: ", ". Laut BMCA sollte gewinnen: ") + o.EnIyi.SonAnnounce.GmId +
                        Dil.T(". Diğeri neden pasife geçmiyor? Domain/profil ayarlarını kontrol edin.", ". Why doesn't the other go passive? Check domain/profile settings.", ". Warum wird der andere nicht passiv? Domain-/Profileinstellungen prüfen."));
                if (o.Masterlar.Count == 0 || o.EnIyi == null || o.EnIyi.SonAnnounce == null) continue;
                var a = o.EnIyi.SonAnnounce;
                if (o.EnIyi.BuPc)
                    ekle(1, o.Alan + ": " + Dil.T("Bu bilgisayar şu an grandmaster (simülatör). Canlı yayında kullanmayın.", "This computer is currently the grandmaster (simulator). Do not use in live production.", "Dieser Computer ist gerade Grandmaster (Simulator). Nicht im Live-Betrieb verwenden."));
                if (a.Surum == 2)
                {
                    if (a.Sinif == 248)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster serbest çalışıyor (class 248, referans yok). Senkron olur ama gerçek zamana bağlı değildir.", "grandmaster is free-running (class 248, no reference). Devices sync, but not to real time.", "Grandmaster läuft frei (Class 248, keine Referenz). Synchron, aber nicht an Echtzeit gebunden."));
                    else if (a.Sinif == 7 || a.Sinif == 14)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster holdover'da (referansını kaybetmiş).", "grandmaster is in holdover (lost its reference).", "Grandmaster im Holdover (Referenz verloren)."));
                    else if (a.Sinif == 52 || a.Sinif == 58 || a.Sinif == 187 || a.Sinif == 193)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster referans kaybı bildiriyor (class ", "grandmaster reports a degraded reference (class ", "Grandmaster meldet degradierte Referenz (Class ") + a.Sinif + ").");
                }
                var gmS = o.EnIyi;
                if (gmS.SyncLog != int.MinValue && gmS.SyncHiz > 0 && !gmS.BuPc)
                {
                    double beklenen = Math.Pow(2, -gmS.SyncLog);
                    if (gmS.SyncHiz < beklenen * 0.5 && (simdi - gmS.IlkGorulme).TotalSeconds > 6)
                        ekle(1, o.Alan + ": " + Dil.T("Sync mesajları beklenenden seyrek (", "Sync messages are sparser than expected (", "Sync-Nachrichten seltener als erwartet (") +
                            gmS.SyncHiz.ToString("0.#") + "/s, " + Dil.T("beklenen ", "expected ", "erwartet ") + beklenen.ToString("0.#") + "/s). " +
                            Dil.T("Paket kaybı veya IGMP sorunu olabilir.", "Possible packet loss or IGMP issue.", "Möglicher Paketverlust oder IGMP-Problem."));
                }
                if (gmS.PtpZaman.HasValue && gmS.PtpZaman.Value.Year < 2000)
                    ekle(0, o.Alan + ": " + Dil.T("PTP zamanı 1970'ten sayıyor; grandmaster gerçek saate ayarlı değil. Senkron için sorun değil, zaman damgaları için GM'i GPS/NTP'ye bağlayın.",
                                                  "PTP time counts from 1970; the grandmaster is not set to real time. Fine for sync, but connect the GM to GPS/NTP for timestamps.",
                                                  "PTP-Zeit zählt ab 1970; der Grandmaster ist nicht auf Echtzeit gestellt. Für Sync ok, für Zeitstempel GM an GPS/NTP anbinden."));
                else if (gmS.PtpFarkSn.HasValue && Math.Abs(gmS.PtpFarkSn.Value) > 1 && !gmS.BuPc)
                    ekle(0, o.Alan + ": " + Dil.T("PTP saati ile bu bilgisayarın saati arasında ", "PTP time and this computer's clock differ by ", "PTP-Zeit und Uhr dieses Computers weichen um ") +
                        FarkYazi(gmS.PtpFarkSn.Value) + Dil.T(" fark var; hangisinin yanlış olduğunu kontrol edin.", "; check which one is wrong.", " ab; prüfen, welche falsch ist."));
            }
            var domainler = liste.Where(x => x.Surum == 2 && x.Master).Select(x => x.Domain).Distinct().OrderBy(x => x).ToList();
            if (domainler.Count > 1)
                ekle(0, Dil.T("Ağda birden fazla PTPv2 domain'i var: ", "More than one PTPv2 domain on the network: ", "Mehrere PTPv2-Domains im Netz: ") + string.Join(", ", domainler) +
                    Dil.T(". Cihazların domain ayarlarını kontrol edin.", ". Check the domain settings of the devices.", ". Domain-Einstellungen der Geräte prüfen."));
            if (liste.Any(x => x.Surum == 1) && liste.Any(x => x.Surum == 2))
                ekle(0, Dil.T("Hem PTPv1 hem PTPv2 var. Dante cihazlarında AES67 modu açıksa bu normaldir.", "Both PTPv1 and PTPv2 present. Normal if AES67 mode is enabled on Dante devices.", "PTPv1 und PTPv2 vorhanden. Normal, wenn bei Dante-Geräten der AES67-Modus aktiv ist."));
            return u.OrderByDescending(x => x.Seviye).ToList();
        }

        public static string FarkYazi(double sn)
        {
            double a = Math.Abs(sn); string isaret = sn < 0 ? "−" : "+";
            if (a >= 86400) return isaret + (a / 86400).ToString("0.#") + Dil.T(" gün", " days", " Tage");
            if (a >= 60) return isaret + (a / 60).ToString("0.#") + Dil.T(" dk", " min", " min");
            if (a >= 1) return isaret + a.ToString("0.000") + " s";
            return isaret + (a * 1000).ToString("0.0") + " ms";
        }
    }

    // ================= Port sahibi (netstat) =================
    static class PortBilgi
    {
        // "UDP    0.0.0.0:319    *:*    4321" satırlarından PID'leri çıkarır
        public static List<int> PidBul(string netstat, int port)
        {
            var r = new List<int>();
            foreach (var ham in (netstat ?? "").Replace("\r", "").Split('\n'))
            {
                var p = ham.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4 || !p[0].Equals("UDP", StringComparison.OrdinalIgnoreCase)) continue;
                int i = p[1].LastIndexOf(':');
                int pt, pid;
                if (i > 0 && int.TryParse(p[1].Substring(i + 1), out pt) && pt == port && int.TryParse(p[p.Length - 1], out pid) && !r.Contains(pid)) r.Add(pid);
            }
            return r;
        }

        public static string Sahipler(int port)
        {
            try
            {
                var sb = new StringBuilder();
                Ag.Calistir("netstat", "-ano -p UDP", sb);
                var adlar = new List<string>();
                foreach (var pid in PidBul(sb.ToString(), port))
                {
                    if (pid == Process.GetCurrentProcess().Id) continue;
                    try { adlar.Add(Process.GetProcessById(pid).ProcessName + " (PID " + pid + ")"); } catch { adlar.Add("PID " + pid); }
                }
                return string.Join(", ", adlar);
            }
            catch { return ""; }
        }
    }

    static class CihazBilgi
    {
        static Dictionary<string, string> oui;
        static readonly object kilit = new object();

        public static string Uretici(string mac)
        {
            if (string.IsNullOrEmpty(mac) || mac.Length < 8) return "";
            lock (kilit)
            {
                if (oui == null)
                {
                    oui = new Dictionary<string, string>();
                    try
                    {
                        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("oui.gz"))
                        using (var g = new GZipStream(s, CompressionMode.Decompress))
                        using (var r = new StreamReader(g, Encoding.UTF8))
                        {
                            string l;
                            while ((l = r.ReadLine()) != null)
                            {
                                int i = l.IndexOf('\t');
                                if (i == 6) oui[l.Substring(0, 6)] = l.Substring(7);
                            }
                        }
                    }
                    catch { }
                }
            }
            string k = mac.Replace(":", "").Replace("-", "").ToUpperInvariant();
            if (k.Length < 6) return "";
            string v;
            return oui.TryGetValue(k.Substring(0, 6), out v) ? v : "";
        }
    }

    static class Ag
    {
        public static int Calistir(string exe, string args, StringBuilder sb)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);
                    if (sb != null) sb.AppendLine(o.Trim());
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { if (sb != null) sb.AppendLine(ex.Message); return -1; }
        }
    }



    // ================= PTP durum şeridi: yazı ve ayrıntı penceresi =================
    static class PtpSerit
    {
        static string Hiz(double h) { return h <= 0 ? "—" : h < 10 ? h.ToString("0.0") : h.ToString("0"); }

        // Bir alanın tek satırlık özeti
        public static string AlanYazi(AlanOzet o, bool kisa)
        {
            var e = o.EnIyi;
            if (e == null || e.SonAnnounce == null) return o.Alan + " · " + o.Istemci + Dil.T(" istemci, master yok", " clients, no master", " Clients, kein Master");
            var a = e.SonAnnounce;
            string uretici = CihazBilgi.Uretici(Ptp.Mac(a.GmId));
            var l = new List<string> { kisa ? e.AlanKisa : o.Alan, o.Profil, "GM " + a.GmId + (uretici != "" ? " (" + (kisa && uretici.Length > 22 ? uretici.Substring(0, 22).TrimEnd() + "…" : uretici) + ")" : "") };
            if (a.Surum == 2) l.Add("P1 " + a.Oncelik1 + " · class " + a.Sinif);
            else l.Add("stratum " + a.V1Stratum);
            l.Add("Sync " + Hiz(e.SyncHiz) + "/s");
            l.Add(o.Istemci + Dil.T(" istemci", " clients", " Clients"));
            return string.Join("  ·  ", l);
        }

        // Şeridin yazısı; seviye: -1 veri yok, 0 iyi, 1 dikkat, 2 sorun
        public static string Yazi(List<AlanOzet> ozet, List<Uyari> uyarilar, out int seviye)
        {
            seviye = -1;
            var u = uyarilar.Where(x => x.Seviye > 0).ToList();
            var asil = ozet.Where(x => x.Masterlar.Count > 0).Concat(ozet.Where(x => x.Masterlar.Count == 0)).FirstOrDefault();
            string s = "";
            if (asil != null)
            {
                seviye = 0;
                s = "● " + AlanYazi(asil, true);
                if (ozet.Count > 1) s += "  ·  +" + (ozet.Count - 1) + Dil.T(" alan", " domain", " Domain") + (ozet.Count > 2 && Dil.K == 1 ? "s" : "");
            }
            if (u.Count > 0)
            {
                int sv = u.Max(x => x.Seviye);
                seviye = sv;
                var en = u.First(x => x.Seviye == sv);
                s = (seviye == 2 ? "✖ " : "⚠ ") + en.Metin + (s != "" ? "     " + s : "");
            }
            return s;
        }
    }

    class PtpForm : KucukForm
    {
        readonly AnaForm ana;
        readonly Label lblOzet, lblUyari;
        readonly ListView lv;
        readonly TextBox txtOlay;
        readonly System.Windows.Forms.Timer z;
        int olaySayisi;
        const string KuralAdi = "Technoscope ST 2110 Monitor (PTP)";

        public PtpForm(AnaForm a) : base("PTP", new Size(940, 600))
        {
            ana = a;
            FormBorderStyle = FormBorderStyle.Sizable; MinimizeBox = true; ShowInTaskbar = true;
            MinimumSize = new Size(760, 480);
            lblOzet = new Label { Location = new Point(12, 10), Size = new Size(916, 76), BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(6, 3, 6, 3), Font = new Font("Segoe UI", 9f), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            lblUyari = new Label { Location = new Point(12, 90), Size = new Size(916, 48), Font = new Font("Segoe UI", 9f), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            lv = new ListView { View = View.Details, FullRowSelect = true, Location = new Point(12, 142), Size = new Size(916, 250), HideSelection = false, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            foreach (var k in new[] { new { A = Dil.T("Rol", "Role", "Rolle"), G = 64 }, new { A = Dil.T("Alan", "Domain", "Domain"), G = 80 }, new { A = "IP", G = 104 }, new { A = "Clock ID", G = 156 },
                                      new { A = Dil.T("Üretici", "Manufacturer", "Hersteller"), G = 130 }, new { A = "P1/P2", G = 64 }, new { A = "Class", G = 48 }, new { A = "Sync/s", G = 56 }, new { A = "Ann./s", G = 54 },
                                      new { A = Dil.T("Yakl. fark", "≈ Offset", "Ca. Abw."), G = 78 }, new { A = "Jitter", G = 66 } })
                lv.Columns.Add(k.A, k.G);
            txtOlay = new TextBox { Location = new Point(12, 400), Size = new Size(916, 140), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var not = new Label
            {
                Location = new Point(12, 552), Size = new Size(440, 36), ForeColor = Color.FromArgb(60, 70, 85), Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Text = Dil.T("Sadece dinler. Ayrıntılı analiz, uzun kayıt ve master simülatörü için Technoscope PTP Monitor.", "Listens only. For detailed analysis, long-term logging and a master simulator use Technoscope PTP Monitor.", "Hört nur mit. Für Detailanalyse, Langzeitprotokoll und Master-Simulator: Technoscope PTP Monitor.")
            };
            var btnDuvar = new Button { Text = Dil.T("Güvenlik duvarı izni", "Firewall rule", "Firewall-Regel"), Location = new Point(468, 554), Size = new Size(170, 32), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var btnTemizle = new Button { Text = Dil.T("Listeyi temizle", "Clear list", "Liste leeren"), Location = new Point(646, 554), Size = new Size(140, 32), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var btnKapat = new Button { Text = Dil.T("Kapat", "Close", "Schließen"), Location = new Point(794, 554), Size = new Size(134, 32), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            Controls.AddRange(new Control[] { lblOzet, lblUyari, lv, txtOlay, not, btnDuvar, btnTemizle, btnKapat });
            btnKapat.Click += (o, e) => Close();
            btnTemizle.Click += (o, e) => { ana.PtpTemizle(); lv.Items.Clear(); Yenile(); };
            btnDuvar.Click += (o, e) => DuvarKurali();
            ana.Ipucu.SetToolTip(btnDuvar, Dil.T("Bu programa UDP 319/320 için gelen trafik izni (yönetici izni ister)", "Allow inbound UDP 319/320 for this program (asks for administrator rights)", "Eingehendes UDP 319/320 für dieses Programm erlauben (fragt nach Administratorrechten)"));
            z = new System.Windows.Forms.Timer { Interval = 1000 };
            z.Tick += (o, e) => Yenile();
            Shown += (o, e) => { Yenile(); z.Start(); };
            FormClosed += (o, e) => z.Dispose();
        }

        void Yenile()
        {
            var iz = ana.PtpIzleyici;
            var simdi = Zaman.Simdi();
            var liste = iz != null ? iz.Kopya() : new List<PtpSaat>();
            var ozet = Degerlendirme.Ozetler(liste, simdi);
            var uyari = iz != null ? Degerlendirme.Uyarilar(liste, simdi, iz.Toplam, ana.PtpSure) : new List<Uyari>();
            if (iz == null) { lblOzet.Text = ana.PtpDurumYazi; lblOzet.ForeColor = Tema.Ikincil; }
            else if (ozet.Count == 0) { lblOzet.Text = Dil.T("PTP dinleniyor; henüz grandmaster görünmedi. ", "Listening for PTP; no grandmaster seen yet. ", "PTP wird mitgehört; noch kein Grandmaster. ") + iz.Toplam + Dil.T(" mesaj", " messages", " Nachrichten"); lblOzet.ForeColor = Tema.Ikincil; }
            else
            {
                lblOzet.Text = string.Join("\n", ozet.Take(3).Select(o => PtpSerit.AlanYazi(o, false) + (o.EnIyi != null && o.EnIyi.SonAnnounce != null && o.EnIyi.SonAnnounce.Surum == 2 ? "  ·  " + Dil.T("Doğruluk ", "Accuracy ", "Genauigkeit ") + Ptp.DogrulukYazi(o.EnIyi.SonAnnounce.Dogruluk) + "  ·  " + Ptp.KaynakYazi(o.EnIyi.SonAnnounce.ZamanKaynagi) : "") + "  ·  " + o.EnIyi.Ip));
                lblOzet.ForeColor = Tema.Metin;
            }
            var u = uyari.Take(2).ToList();
            lblUyari.Text = u.Count == 0 ? (ozet.Any(x => x.Masterlar.Count > 0) ? Dil.T("✓ Sorun görünmüyor.", "✓ No problems detected.", "✓ Keine Probleme erkannt.") : "") : string.Join("\n", u.Select(x => (x.Seviye == 2 ? "✖ " : x.Seviye == 1 ? "⚠ " : "ℹ ") + x.Metin));
            lblUyari.ForeColor = u.Count == 0 ? Tema.Yesil : u[0].Seviye == 2 ? Tema.Kirmizi : u[0].Seviye == 1 ? Tema.Turuncu : Tema.Metin;

            var enIyi = new HashSet<string>(ozet.Where(x => x.EnIyi != null && x.Masterlar.Count > 0).Select(x => x.EnIyi.Anahtar));
            var sirali = liste.OrderBy(x => x.Master ? 0 : x.Istemci ? 1 : 2).ThenBy(x => x.Alan).ThenBy(x => x.Ip).ToList();
            lv.BeginUpdate();
            while (lv.Items.Count > sirali.Count) lv.Items.RemoveAt(lv.Items.Count - 1);
            for (int i = 0; i < sirali.Count; i++)
            {
                var s = sirali[i]; var a = s.SonAnnounce;
                bool aktif = s.AktifMaster(simdi);
                var satir = new[]
                {
                    s.Master ? (aktif ? "Master" : "Master ✖") : s.Istemci ? Dil.T("İstemci", "Client", "Client") : "?", s.AlanKisa, s.Ip, s.ClockId, CihazBilgi.Uretici(Ptp.Mac(s.ClockId)),
                    a != null && a.Surum == 2 ? a.Oncelik1 + "/" + a.Oncelik2 : a != null ? "st " + a.V1Stratum : "", a != null && a.Surum == 2 ? a.Sinif.ToString() : "",
                    s.Master ? (s.SyncHiz > 0 ? s.SyncHiz.ToString("0.0") : "—") : (s.DelayHiz > 0 ? s.DelayHiz.ToString("0.0") : "—"),
                    s.Master && s.Surum == 2 && s.AnnounceHiz > 0 ? s.AnnounceHiz.ToString("0.0") : "",
                    s.Master && s.PtpFarkSn.HasValue ? (s.PtpZaman.HasValue && s.PtpZaman.Value.Year < 2000 ? "1970" : Degerlendirme.FarkYazi(s.PtpFarkSn.Value)) : "",
                    s.Master && s.JitterMs >= 0 ? s.JitterMs.ToString("0.00") + " ms" : ""
                };
                ListViewItem it;
                if (i < lv.Items.Count) { it = lv.Items[i]; for (int c = 0; c < satir.Length; c++) if (it.SubItems[c].Text != satir[c]) it.SubItems[c].Text = satir[c]; }
                else { it = new ListViewItem(satir); lv.Items.Add(it); }
                var arka = s.Master && !aktif ? Tema.SatirDolu : enIyi.Contains(s.Anahtar) ? Tema.SatirBos : Tema.Giris;
                if (it.BackColor != arka) it.BackColor = arka;
                if (it.ForeColor != Tema.Metin) it.ForeColor = Tema.Metin;
            }
            lv.EndUpdate();
            var ol = ana.PtpOlaylari;
            if (ol.Count != olaySayisi) { olaySayisi = ol.Count; txtOlay.Text = string.Join("\r\n", ol); txtOlay.SelectionStart = txtOlay.TextLength; txtOlay.ScrollToCaret(); }
        }

        void DuvarKurali()
        {
            string exe = Application.ExecutablePath;
            string arg = "/c netsh advfirewall firewall delete rule name=\"" + KuralAdi + "\" >nul & netsh advfirewall firewall add rule name=\"" + KuralAdi + "\" dir=in action=allow protocol=UDP localport=319,320 program=\"" + exe + "\" enable=yes profile=any";
            try
            {
                var p = Process.Start(new ProcessStartInfo("cmd.exe", arg) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                p.WaitForExit(15000);
                MessageBox.Show(this, p.ExitCode == 0 ? Dil.T("Güvenlik duvarı kuralı eklendi.", "Firewall rule added.", "Firewall-Regel hinzugefügt.") : Dil.T("Kural eklenemedi.", "The rule could not be added.", "Regel konnte nicht hinzugefügt werden."), Text);
            }
            catch { }
        }
    }

    // ================= Görüntü alanı =================
    class VideoYuzey : Control
    {
        public Bitmap Kare;              // UI iş parçacığına ait; sadece orada değişir
        public bool GuvenliAlan;
        public string Bilgi = "", Uyari = "";
        public bool Secili;

        public VideoYuzey()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(5, 7, 10);
        }

        public static Rectangle Sigdir(Size kaynak, Rectangle alan)
        {
            if (kaynak.Width <= 0 || kaynak.Height <= 0 || alan.Width <= 0 || alan.Height <= 0) return alan;
            double o = Math.Min(alan.Width / (double)kaynak.Width, alan.Height / (double)kaynak.Height);
            int g = (int)Math.Round(kaynak.Width * o), y = (int)Math.Round(kaynak.Height * o);
            return new Rectangle(alan.X + (alan.Width - g) / 2, alan.Y + (alan.Height - y) / 2, g, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.FromArgb(5, 7, 10));
            var alan = new Rectangle(1, 1, Width - 2, Height - 2);
            var r = alan;
            if (Kare != null)
            {
                r = Sigdir(Kare.Size, alan);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(Kare, r);
            }
            if (GuvenliAlan && Kare != null)
            {
                using (var p = new Pen(Color.FromArgb(200, 255, 200, 40), 1) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    g.DrawRectangle(p, r.X + r.Width * 0.05f, r.Y + r.Height * 0.05f, r.Width * 0.9f, r.Height * 0.9f);
                    g.DrawRectangle(p, r.X + r.Width * 0.1f, r.Y + r.Height * 0.1f, r.Width * 0.8f, r.Height * 0.8f);
                }
                using (var p = new Pen(Color.FromArgb(210, 56, 189, 248), 1))
                {
                    float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                    g.DrawLine(p, cx - 12, cy, cx + 12, cy); g.DrawLine(p, cx, cy - 12, cx, cy + 12);
                }
            }
            using (var f = new Font("Segoe UI", 8.5f))
            {
                if (!string.IsNullOrEmpty(Bilgi))
                {
                    var b = TextRenderer.MeasureText(Bilgi, f);
                    var k = new Rectangle(6, Height - b.Height - 8, Math.Min(Width - 12, b.Width + 8), b.Height + 2);
                    using (var s = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(s, k);
                    TextRenderer.DrawText(g, Bilgi, f, k, Color.FromArgb(225, 230, 238), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
                }
                if (!string.IsNullOrEmpty(Uyari))
                    TextRenderer.DrawText(g, Uyari, new Font("Segoe UI Semibold", 10f), new Rectangle(12, 12, Width - 24, Height - 40), Color.FromArgb(255, 200, 90),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
            }
            using (var p = new Pen(Secili ? Tema.Mavi : Color.FromArgb(38, 45, 58), Secili ? 2 : 1))
                g.DrawRectangle(p, Secili ? 1 : 0, Secili ? 1 : 0, Width - (Secili ? 2 : 1), Height - (Secili ? 2 : 1));
        }
    }

    // ================= VU metre (kanal sayısı kadar çubuk) =================
    class VuMetre : Control
    {
        double[] seviye = new double[0], tepe = new double[0];
        DateTime[] tepeZamani = new DateTime[0];
        public VuMetre()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void Ayarla(double[] db)
        {
            var simdi = DateTime.UtcNow;
            if (db == null) db = new double[0];
            if (db.Length != seviye.Length) { seviye = new double[db.Length]; tepe = new double[db.Length]; tepeZamani = new DateTime[db.Length]; for (int i = 0; i < db.Length; i++) { seviye[i] = -60; tepe[i] = -60; } }
            for (int i = 0; i < db.Length; i++)
            {
                double d = Math.Max(-60, Math.Min(0, db[i]));
                seviye[i] = d > seviye[i] ? d : Math.Max(d, seviye[i] - 1.5); // yavaş düşüş
                if (d >= tepe[i] || (simdi - tepeZamani[i]).TotalSeconds > 1.5) { tepe[i] = d; tepeZamani[i] = simdi; }
            }
            Invalidate();
        }

        public void Sifirla() { if (seviye.Length == 0) return; seviye = new double[0]; tepe = new double[0]; tepeZamani = new DateTime[0]; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Tema.Koyu ? Color.FromArgb(14, 16, 20) : Color.FromArgb(30, 34, 40));
            int n = Math.Max(2, seviye.Length);
            int bosluk = n > 4 ? 1 : 2;
            int ust = 4, alt = Height - 14;
            int h = alt - ust;
            float w = (Width - 4 - bosluk * (n - 1)) / (float)n;
            if (h < 10 || w < 1) return;
            Func<double, int> yy = db => alt - (int)Math.Round((db + 60) / 60.0 * h);
            for (int i = 0; i < n; i++)
            {
                float x = 2 + i * (w + bosluk);
                using (var b = new SolidBrush(Color.FromArgb(24, 28, 34))) g.FillRectangle(b, x, ust, w, h);
                if (i >= seviye.Length) continue;
                int y = yy(seviye[i]);
                foreach (var dilim in new[] { new { A = -60.0, B = -18.0, C = Color.FromArgb(34, 197, 94) }, new { A = -18.0, B = -6.0, C = Color.FromArgb(234, 179, 8) }, new { A = -6.0, B = 0.0, C = Color.FromArgb(239, 68, 68) } })
                {
                    int y1 = Math.Max(y, yy(dilim.B)), y2 = yy(dilim.A);
                    if (y2 > y1) using (var b = new SolidBrush(dilim.C)) g.FillRectangle(b, x, y1, w, y2 - y1);
                }
                int ty = yy(tepe[i]);
                using (var p = new Pen(Color.White)) g.DrawLine(p, x, ty, x + w - 1, ty);
            }
            using (var p = new Pen(Color.FromArgb(120, 255, 255, 255)))
                foreach (var d in new[] { -18, -6 }) { int y = yy(d); g.DrawLine(p, 0, y, 2, y); g.DrawLine(p, Width - 3, y, Width, y); }
            using (var f = new Font("Segoe UI", 6.5f))
                TextRenderer.DrawText(g, seviye.Length > 2 ? seviye.Length.ToString() : "L R", f, new Rectangle(0, alt, Width, 14), Color.FromArgb(150, 160, 175), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // ================= Harici monitör (tam ekran) =================
    class HariciEkran : Form
    {
        readonly KanalKart kanal;
        public HariciEkran(KanalKart k, Screen ekran)
        {
            kanal = k;
            Text = "Technoscope · " + Dil.T("Kanal ", "Channel ", "Kanal ") + (k.No + 1);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = ekran.Bounds;
            BackColor = Color.Black;
            ShowInTaskbar = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            KeyDown += (o, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            DoubleClick += (o, e) => Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Black);
            var b = kanal.Yuzey.Kare;
            if (b == null) return;
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            e.Graphics.DrawImage(b, VideoYuzey.Sigdir(b.Size, ClientRectangle));
        }
    }

    // ================= Video çıkış hedefi =================
    class Hedef
    {
        public int Ekran = -1, DeckLink = -1;
        public string Ad;
        public override string ToString() { return Ad; }
        public string Anahtar { get { return Ekran >= 0 ? "m" + Ekran : "d" + DeckLink; } }
    }

    // ================= Kanal kartı =================
    // Her kanalda iki gst-launch süreci: görüntü (önizleme kareleri stdout'tan) ve ses (level mesajları).
    // Solo, ses cihazı ya da ses akışı değişince sadece ses süreci yeniden başlar; görüntü kesilmez.
    class KanalKart : Panel
    {
        public readonly int No;
        readonly AnaForm ana;
        public readonly VideoYuzey Yuzey;
        public readonly VuMetre Vu;
        Label lblBaslik, lblDurum, lblAkis, lblSes, lblGoruntu;
        public ComboBox cmbAkis, cmbSes, cmbGoruntu;
        Button btnSolo, btnGuvenli, btnCikis, btnSdp, btnBaslat, btnTest;
        ContextMenuStrip sdpMenu;

        public enum Mod { Bos, Oynuyor, Test, Hata }
        public Mod Durum = Mod.Bos;
        public string SdpMetni;
        public SdpBilgi Bilgi;
        public int AkisNo;
        public bool Solo;
        public HariciEkran Harici;

        Process video, ses;
        int nesil, sesNesil;
        Size boy;
        byte[] yazilan, hazir;
        bool yeniKare, gonderildi;
        readonly object kareKilit = new object();
        double[] seviyeler;
        DateTime sonSeviye, sonKare, baslangic;
        int kareSayac; DateTime fpsZamani; double fps;
        string hataYazi;
        bool deckLinkAktif;

        public KanalKart(int no, AnaForm a)
        {
            No = no; ana = a;
            BorderStyle = BorderStyle.FixedSingle;
            Font = new Font("Segoe UI", 9f);
            lblBaslik = new Label { Text = Dil.T("Kanal ", "Channel ", "Kanal ") + (no + 1), AutoSize = true, Font = new Font("Segoe UI Semibold", 10.5f) };
            lblDurum = new Label { AutoEllipsis = true, ForeColor = Color.FromArgb(60, 70, 85), TextAlign = ContentAlignment.MiddleLeft };
            btnSolo = Dugme(Dil.T("Solo", "Solo", "Solo"), Dil.T("Sadece bu kanalın sesini dinle (klavye: " + (no + 1) + ")", "Listen to this channel only (key: " + (no + 1) + ")", "Nur diesen Kanal hören (Taste: " + (no + 1) + ")"));
            btnGuvenli = Dugme(Dil.T("Güvenli alan", "Safe area", "Sicherer Bereich"), Dil.T("%90 / %80 güvenli alan ve merkez işareti", "90% / 80% safe area and centre cross", "90 % / 80 % sicherer Bereich und Mittelkreuz"));
            btnCikis = Dugme(Dil.T("Çıkışa ver", "Send out", "Ausgeben"), Dil.T("Seçili monitörde tam ekran (F11, görüntüye çift tık). Kapatmak: Esc", "Full screen on the chosen monitor (F11, double-click the picture). Close: Esc", "Vollbild auf dem gewählten Monitor (F11, Doppelklick aufs Bild). Schließen: Esc"));
            Yuzey = new VideoYuzey();
            Vu = new VuMetre();
            lblAkis = new Label { Text = Dil.T("Ses akışı", "Audio stream", "Audiostream"), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85), Visible = false };
            cmbAkis = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
            lblSes = new Label { Text = Dil.T("Ses", "Audio", "Audio"), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            cmbSes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            lblGoruntu = new Label { Text = Dil.T("Görüntü", "Video", "Video"), AutoSize = true, ForeColor = Color.FromArgb(60, 70, 85) };
            cmbGoruntu = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            btnSdp = Dugme("SDP ▾", Dil.T("SDP yükle, yapıştır, NMOS'tan seç, kopyala", "Load, paste, pick from NMOS, copy SDP", "SDP laden, einfügen, aus NMOS wählen, kopieren"));
            btnBaslat = new Button { Text = Dil.T("▶ Başlat", "▶ Start", "▶ Start"), FlatStyle = FlatStyle.Flat, BackColor = Tema.Mavi, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.5f), Tag = "sabit", Cursor = Cursors.Hand };
            btnBaslat.FlatAppearance.BorderSize = 0;
            btnTest = Dugme(Dil.T("Test sinyali", "Test signal", "Testsignal"), Dil.T("Ağsız yerel renk barı + 1 kHz ton", "Local colour bars + 1 kHz tone, no network", "Lokale Farbbalken + 1-kHz-Ton, ohne Netz"));
            foreach (Control c in new Control[] { lblBaslik, lblDurum, btnSolo, btnGuvenli, btnCikis, Yuzey, Vu, lblAkis, cmbAkis, lblSes, cmbSes, lblGoruntu, cmbGoruntu, btnSdp, btnBaslat, btnTest })
                Controls.Add(c);

            sdpMenu = new ContextMenuStrip { ShowImageMargin = false, Font = new Font("Segoe UI", 9.5f) };
            sdpMenu.Items.Add(Dil.T("SDP dosyası yükle…", "Load SDP file…", "SDP-Datei laden…"), null, (o, e) => SdpDosyasi());
            sdpMenu.Items.Add(Dil.T("SDP yapıştır / düzenle…", "Paste / edit SDP…", "SDP einfügen / bearbeiten…"), null, (o, e) => SdpDuzenle());
            sdpMenu.Items.Add(Dil.T("NMOS'tan seç…", "Pick from NMOS…", "Aus NMOS wählen…"), null, (o, e) => ana.NmosAc(this));
            sdpMenu.Items.Add(new ToolStripSeparator());
            sdpMenu.Items.Add(Dil.T("SDP'yi panoya kopyala", "Copy SDP to clipboard", "SDP in Zwischenablage kopieren"), null, (o, e) => SdpKopyala());
            sdpMenu.Items.Add(Dil.T("SDP'yi dosyaya kaydet…", "Save SDP to file…", "SDP als Datei speichern…"), null, (o, e) => SdpKaydet());
            sdpMenu.Items.Add(new ToolStripSeparator());
            sdpMenu.Items.Add(Dil.T("Kanalı temizle", "Clear channel", "Kanal leeren"), null, (o, e) => { Durdur(); SdpMetni = null; Bilgi = null; AkislariDoldur(); DurumYaz(); ana.AyarlariKaydet(); });
            sdpMenu.Opening += (o, e) =>
            {
                for (int i = 4; i < sdpMenu.Items.Count; i++) if (!(sdpMenu.Items[i] is ToolStripSeparator)) sdpMenu.Items[i].Enabled = SdpMetni != null;
                Tema.MenuBoya(sdpMenu);
            };

            btnSolo.Click += (o, e) => ana.SoloYap(No);
            btnGuvenli.Click += (o, e) => { Yuzey.GuvenliAlan = !Yuzey.GuvenliAlan; DugmeDurumlari(); Yuzey.Invalidate(); };
            btnCikis.Click += (o, e) => { ana.Sec(No); CikisaVer(true); };
            btnSdp.Click += (o, e) => { ana.Sec(No); sdpMenu.Show(btnSdp, new Point(0, btnSdp.Height)); };
            btnBaslat.Click += (o, e) =>
            {
                ana.Sec(No);
                if (Durum == Mod.Oynuyor || Durum == Mod.Test) { Durdur(); return; }
                if (SdpMetni == null) { sdpMenu.Show(btnBaslat, new Point(0, btnBaslat.Height)); return; }
                Oynat(SdpMetni);
            };
            btnTest.Click += (o, e) => { ana.Sec(No); TestBaslat(); };
            Yuzey.MouseDown += (o, e) => ana.Sec(No);
            Yuzey.DoubleClick += (o, e) => { if (Harici != null && !Harici.IsDisposed) Harici.Close(); else CikisaVer(true); };
            MouseDown += (o, e) => ana.Sec(No);
            cmbAkis.SelectedIndexChanged += (o, e) => { if (cmbAkis.SelectedIndex >= 0 && cmbAkis.SelectedIndex != AkisNo) { AkisNo = cmbAkis.SelectedIndex; if (Durum == Mod.Oynuyor) SesBaslat(); ana.AyarlariKaydet(); } };
            cmbSes.SelectedIndexChanged += (o, e) => { if (doldurma) return; if (Durum == Mod.Oynuyor || Durum == Mod.Test) SesBaslat(); ana.AyarlariKaydet(); };
            cmbGoruntu.SelectedIndexChanged += (o, e) => { if (doldurma) return; GoruntuDegisti(); };
            Layout += (o, e) => Yerlestir();
            DugmeDurumlari();
            DurumYaz();
        }

        Button Dugme(string yazi, string ipucu)
        {
            var b = new Button { Text = yazi, FlatStyle = FlatStyle.System, Cursor = Cursors.Hand, UseVisualStyleBackColor = true };
            if (ipucu != null) ana.Ipucu.SetToolTip(b, ipucu);
            return b;
        }

        int Gen(Button b, int min) { return Math.Max(min, TextRenderer.MeasureText(b.Text, b.Font).Width + 20); }

        void Yerlestir()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W < 50 || H < 50) return;
            int x = W - 6;
            foreach (var b in new[] { btnCikis, btnGuvenli, btnSolo })
            {
                b.Size = new Size(Gen(b, 56), 26); x -= b.Width; b.Location = new Point(x, 5); x -= 4;
            }
            lblBaslik.Location = new Point(6, 8);
            lblDurum.Location = new Point(lblBaslik.Right + 6, 7);
            lblDurum.Size = new Size(Math.Max(10, x - lblDurum.Left - 4), 22);

            int alt2 = H - 34, alt1 = H - 64;
            int vuG = Vu.Tag is int ? (int)Vu.Tag : 26;
            Yuzey.Location = new Point(6, 36);
            Yuzey.Size = new Size(W - 12 - vuG - 4, Math.Max(20, alt1 - 40));
            Vu.Location = new Point(W - 6 - vuG, 36);
            Vu.Size = new Size(vuG, Yuzey.Height);

            x = 6;
            if (cmbAkis.Visible)
            {
                lblAkis.Location = new Point(x, alt1 + 5); x = lblAkis.Right + 4;
                cmbAkis.Location = new Point(x, alt1 + 1); cmbAkis.Width = 150; x = cmbAkis.Right + 10;
            }
            int kalan = W - 6 - x - lblSes.PreferredWidth - lblGoruntu.PreferredWidth - 22;
            int cg = Math.Max(80, kalan / 2);
            lblSes.Location = new Point(x, alt1 + 5); x += lblSes.PreferredWidth + 4;
            cmbSes.Location = new Point(x, alt1 + 1); cmbSes.Width = cg; x = cmbSes.Right + 10;
            lblGoruntu.Location = new Point(x, alt1 + 5); x += lblGoruntu.PreferredWidth + 4;
            cmbGoruntu.Location = new Point(x, alt1 + 1); cmbGoruntu.Width = Math.Max(80, W - 6 - x);

            x = 6;
            btnSdp.Size = new Size(Gen(btnSdp, 70), 28); btnSdp.Location = new Point(x, alt2); x = btnSdp.Right + 6;
            btnBaslat.Size = new Size(Math.Max(110, Gen(btnBaslat, 100)), 28); btnBaslat.Location = new Point(x, alt2); x = btnBaslat.Right + 6;
            btnTest.Size = new Size(Gen(btnTest, 90), 28); btnTest.Location = new Point(x, alt2);
        }

        public void Secili(bool s) { Yuzey.Secili = s; Yuzey.Invalidate(); }

        void DugmeDurumlari()
        {
            bool calisiyor = Durum == Mod.Oynuyor || Durum == Mod.Test;
            btnBaslat.Text = calisiyor ? Dil.T("■ Durdur", "■ Stop", "■ Stopp") : Dil.T("▶ Başlat", "▶ Start", "▶ Start");
            btnBaslat.BackColor = calisiyor ? Tema.Kirmizi : Tema.Mavi;
            Action<Button, bool> isik = (b, acik) =>
            {
                b.FlatStyle = acik ? FlatStyle.Flat : (Tema.Koyu ? FlatStyle.Flat : FlatStyle.System);
                b.BackColor = acik ? Color.FromArgb(255, 190, 60) : (Tema.Koyu ? Tema.Dugme : SystemColors.Control);
                b.ForeColor = acik ? Color.Black : Tema.Metin;
                if (acik || Tema.Koyu) b.FlatAppearance.BorderColor = acik ? Color.FromArgb(200, 140, 20) : Tema.Kenar;
                b.Tag = acik ? "sabit" : null;
            };
            isik(btnSolo, Solo);
            isik(btnGuvenli, Yuzey.GuvenliAlan);
        }

        // ---- Çıkış seçimleri ----
        bool doldurma;
        public void SesleriDoldur(List<SesCihazi> l)
        {
            doldurma = true;
            string onceki = cmbSes.SelectedItem is SesCihazi ? ((SesCihazi)cmbSes.SelectedItem).Ad : cmbSes.SelectedItem as string;
            int oncekiIndeks = cmbSes.SelectedIndex;
            cmbSes.Items.Clear();
            cmbSes.Items.Add(Dil.T("Genel çıkış", "Main output", "Hauptausgang"));
            cmbSes.Items.Add(Dil.T("Kapalı (sadece VU)", "Off (VU only)", "Aus (nur VU)"));
            foreach (var c in l) cmbSes.Items.Add(c);
            int s = oncekiIndeks == 1 ? 1 : 0;
            for (int i = 2; i < cmbSes.Items.Count; i++) if (((SesCihazi)cmbSes.Items[i]).Ad == onceki) s = i;
            cmbSes.SelectedIndex = s;
            doldurma = false;
        }

        public string SesSecimi
        {
            get { return cmbSes.SelectedIndex == 1 ? "*kapali" : cmbSes.SelectedItem is SesCihazi ? ((SesCihazi)cmbSes.SelectedItem).Ad : ""; }
            set
            {
                doldurma = true;
                if (value == "*kapali" && cmbSes.Items.Count > 1) cmbSes.SelectedIndex = 1;
                else
                {
                    int s = 0;
                    for (int i = 2; i < cmbSes.Items.Count; i++) if (((SesCihazi)cmbSes.Items[i]).Ad == value) s = i;
                    if (cmbSes.Items.Count > 0) cmbSes.SelectedIndex = s;
                }
                doldurma = false;
            }
        }

        public void HedefleriDoldur(List<Hedef> l)
        {
            doldurma = true;
            string onceki = cmbGoruntu.SelectedItem is Hedef ? ((Hedef)cmbGoruntu.SelectedItem).Anahtar : null;
            cmbGoruntu.Items.Clear();
            cmbGoruntu.Items.Add(Dil.T("Sadece burada", "Here only", "Nur hier"));
            int s = 0;
            foreach (var h in l) { cmbGoruntu.Items.Add(h); if (h.Anahtar == onceki) s = cmbGoruntu.Items.Count - 1; }
            cmbGoruntu.SelectedIndex = s;
            doldurma = false;
        }

        public Hedef SeciliHedef { get { return cmbGoruntu.SelectedItem as Hedef; } }
        int DeckLinkNo { get { var h = SeciliHedef; return h != null && h.DeckLink >= 0 ? h.DeckLink : -1; } }

        void GoruntuDegisti()
        {
            if (AnaForm.Demo) return;
            ana.Sec(No);
            var h = SeciliHedef;
            if (h == null || h.DeckLink >= 0) { if (Harici != null && !Harici.IsDisposed) Harici.Close(); }
            bool deckLinkGerekli = DeckLinkNo >= 0;
            if (deckLinkGerekli != deckLinkAktif && (Durum == Mod.Oynuyor || Durum == Mod.Test || Durum == Mod.Hata)) YenidenBaslat();
            if (h != null && h.Ekran >= 0) CikisaVer(false);
        }

        // Tam ekran çıkış. Hedef seçilmemişse birincil olmayan ilk monitör kullanılır.
        public void CikisaVer(bool kullanici)
        {
            var h = SeciliHedef;
            if (h != null && h.DeckLink >= 0)
            {
                if (Durum != Mod.Oynuyor && Durum != Mod.Test) ana.AltDurum(Dil.T("DeckLink çıkışı kanal başlayınca verilir.", "The DeckLink output starts with the channel.", "Der DeckLink-Ausgang startet mit dem Kanal."));
                else ana.AltDurum(string.Format(Dil.T("Kanal {0} → {1}", "Channel {0} → {1}", "Kanal {0} → {1}"), No + 1, h.Ad));
                return;
            }
            var ekranlar = Screen.AllScreens;
            Screen ekran = null;
            if (h != null && h.Ekran >= 0 && h.Ekran < ekranlar.Length) ekran = ekranlar[h.Ekran];
            if (ekran == null) ekran = ekranlar.FirstOrDefault(s => !s.Primary);
            if (ekran == null)
            {
                if (kullanici) ana.AltDurum(Dil.T("İkinci monitör bulunamadı; görüntü bu ekranda tam ekran açıldı (Esc ile kapanır).", "No second monitor found; the picture opened full screen on this screen (Esc closes it).", "Kein zweiter Monitor; das Bild wurde hier im Vollbild geöffnet (Esc schließt)."));
                ekran = Screen.PrimaryScreen;
            }
            var eski = Harici; Harici = null;
            if (eski != null && !eski.IsDisposed) eski.Close();
            Harici = new HariciEkran(this, ekran);
            Harici.FormClosed += (o, e) => { if (ReferenceEquals(o, Harici)) { Harici = null; if (Durum == Mod.Oynuyor || Durum == Mod.Test) YenidenBaslat(); } };
            Harici.Show();
            if (Durum == Mod.Oynuyor || Durum == Mod.Test) YenidenBaslat(); // büyük önizleme
        }

        // ---- SDP işlemleri ----
        void SdpDosyasi()
        {
            using (var d = new OpenFileDialog { Filter = "SDP (*.sdp)|*.sdp|" + Dil.T("Tüm dosyalar", "All files", "Alle Dateien") + " (*.*)|*.*", Title = Dil.T("SDP dosyası", "SDP file", "SDP-Datei") })
            {
                if (d.ShowDialog(ana) != DialogResult.OK) return;
                try { Oynat(File.ReadAllText(d.FileName)); }
                catch (Exception ex) { MessageBox.Show(ana, ex.Message, AnaForm.Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void SdpDuzenle()
        {
            using (var f = new SdpForm(No + 1, SdpMetni))
                if (f.ShowDialog(ana) == DialogResult.OK) Oynat(f.Metin);
        }

        void SdpKopyala()
        {
            if (SdpMetni == null) return;
            try { Clipboard.SetText(SdpMetni.Replace("\r", "").Replace("\n", "\r\n")); ana.AltDurum(string.Format(Dil.T("Kanal {0} SDP'si panoya kopyalandı.", "Channel {0} SDP copied to the clipboard.", "SDP von Kanal {0} in die Zwischenablage kopiert."), No + 1)); } catch { }
        }

        void SdpKaydet()
        {
            if (SdpMetni == null) return;
            using (var d = new SaveFileDialog { Filter = "SDP (*.sdp)|*.sdp", FileName = Regex.Replace(Bilgi != null ? Bilgi.Oturum : "kanal" + (No + 1), @"[^\w\-]+", "_") + ".sdp" })
            {
                if (d.ShowDialog(ana) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, SdpMetni.Replace("\r", "").Replace("\n", "\r\n"), new UTF8Encoding(false)); } catch (Exception ex) { MessageBox.Show(ana, ex.Message, AnaForm.Baslik); }
            }
        }

        public void SdpYukle(string metin, bool baslat)
        {
            Durdur();
            SdpMetni = metin;
            Bilgi = Sdp.Coz(metin);
            AkislariDoldur();
            if (baslat) Oynat(metin); else DurumYaz();
        }

        void AkislariDoldur()
        {
            cmbAkis.Items.Clear();
            if (Bilgi != null) for (int i = 0; i < Bilgi.Sesler.Count; i++) cmbAkis.Items.Add("A" + (i + 1) + "  " + Bilgi.Sesler[i].Adres);
            bool cok = cmbAkis.Items.Count > 1;
            if (cmbAkis.Items.Count > 0) { AkisNo = Math.Max(0, Math.Min(AkisNo, cmbAkis.Items.Count - 1)); cmbAkis.SelectedIndex = AkisNo; }
            cmbAkis.Visible = lblAkis.Visible = cok;
            Yerlestir();
        }

        // ---- Başlat / durdur ----
        public void Oynat(string metin)
        {
            if (metin != SdpMetni || Bilgi == null) { SdpMetni = metin; Bilgi = Sdp.Coz(metin); AkislariDoldur(); }
            ana.AyarlariKaydet();
            if (Bilgi.Video == null && Bilgi.Sesler.Count == 0) { Hata(Dil.T("SDP'de akış yok", "No stream in SDP", "Kein Stream im SDP")); return; }
            if (Bilgi.Video != null && string.IsNullOrEmpty(Bilgi.Video.Ip)) { Hata(Dil.T("SDP'de video adresi (c=) yok", "No video address (c=) in SDP", "Keine Videoadresse (c=) im SDP")); return; }
            BaslatTumu(false);
        }

        public void TestBaslat() { BaslatTumu(true); }

        public void YenidenBaslat()
        {
            if (Durum == Mod.Test) BaslatTumu(true);
            else if (SdpMetni != null && (Durum == Mod.Oynuyor || Durum == Mod.Hata)) BaslatTumu(false);
        }

        int OnizlemeGenisligi { get { return Harici != null && !Harici.IsDisposed ? 1280 : 640; } }

        void BaslatTumu(bool test)
        {
            if (AnaForm.Demo) return;
            SureciKapat();
            if (Gst.Launch == null) { Hata(Dil.T("GStreamer bulunamadı", "GStreamer not found", "GStreamer nicht gefunden")); ana.GstYok(); return; }
            hataYazi = null;
            nesil++; sesNesil++;
            int dl = DeckLinkNo;
            deckLinkAktif = dl >= 0;
            string arayuz = ana.ArayuzAdi;
            List<string> boru;
            if (test) { boy = Boru.OnizlemeBoyutu(16, 9, OnizlemeGenisligi); boru = Boru.TestVideo(boy, dl); }
            else if (Bilgi.Video != null) { boy = Boru.OnizlemeBoyutu(Bilgi.Video.Genislik, Bilgi.Video.Yukseklik, OnizlemeGenisligi); boru = Boru.Video(Bilgi.Video, arayuz, boy, dl); }
            else { boy = Boru.OnizlemeBoyutu(16, 9, 320); boru = Boru.SiyahVideo(boy); }
            Durum = test ? Mod.Test : Mod.Oynuyor;
            Yuzey.Kare = new Bitmap(boy.Width, boy.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(Yuzey.Kare)) g.Clear(Color.Black);
            yazilan = new byte[boy.Width * boy.Height * 3]; hazir = new byte[yazilan.Length];
            baslangic = DateTime.UtcNow; sonKare = DateTime.MinValue; kareSayac = 0; fps = 0; fpsZamani = baslangic;
            try { video = Gst.Baslat(boru, "-q", true, true); }
            catch (Exception ex) { Hata(ex.Message); return; }
            int n = nesil; var p = video; var b = boy;
            new Thread(() => VideoOku(p, n, b)) { IsBackground = true, Name = "video" + No }.Start();
            new Thread(() => HataOku(p, n, false)) { IsBackground = true }.Start();
            SesBaslat();
            DugmeDurumlari();
            DurumYaz();
        }

        // Sadece ses süreci (görüntü kesilmez)
        public void SesBaslat()
        {
            if (AnaForm.Demo) return;
            sesNesil++;
            var eski = ses; ses = null;
            Gst.Durdur(eski);
            seviyeler = null; sonSeviye = DateTime.MinValue;
            Vu.Sifirla();
            if (Durum != Mod.Oynuyor && Durum != Mod.Test) return;
            string eleman, cihaz;
            ana.SesHedefi(this, out eleman, out cihaz);
            List<string> boru;
            if (Durum == Mod.Test) boru = Boru.TestSes(eleman, cihaz);
            else
            {
                if (Bilgi == null || Bilgi.Sesler.Count == 0) return;
                var a = Bilgi.Sesler[Math.Max(0, Math.Min(AkisNo, Bilgi.Sesler.Count - 1))];
                if (string.IsNullOrEmpty(a.Ip)) return;
                if (!Boru.SesDesteklenir(a)) { hataYazi = a.Kodlama + Dil.T(" ses biçimi desteklenmiyor (L24 / L16)", " audio is not supported (L24 / L16)", " Audio wird nicht unterstützt (L24 / L16)"); DurumYaz(); return; }
                boru = Boru.Ses(a, ana.ArayuzAdi, eleman, cihaz);
            }
            Vu.Tag = Durum == Mod.Test ? 26 : Math.Max(26, Math.Min(64, 6 * (Bilgi.Sesler.Count > 0 ? Bilgi.Sesler[Math.Max(0, Math.Min(AkisNo, Bilgi.Sesler.Count - 1))].Kanal : 2)));
            Yerlestir();
            try { ses = Gst.Baslat(boru, "-m", true, true); }
            catch (Exception ex) { hataYazi = Dil.T("Ses: ", "Audio: ", "Audio: ") + ex.Message; DurumYaz(); return; }
            int n = sesNesil; var p = ses;
            new Thread(() => SesOku(p, n)) { IsBackground = true, Name = "ses" + No }.Start();
            new Thread(() => HataOku(p, n, true)) { IsBackground = true }.Start();
        }

        void SureciKapat()
        {
            nesil++; sesNesil++;
            var v = video; var s = ses; video = null; ses = null;
            Gst.Durdur(v); Gst.Durdur(s);
        }

        public void Durdur()
        {
            SureciKapat();
            Durum = Mod.Bos;
            hataYazi = null;
            deckLinkAktif = false;
            seviyeler = null; Vu.Sifirla();
            var k = Yuzey.Kare; Yuzey.Kare = null; if (k != null) k.Dispose();
            Yuzey.Uyari = ""; Yuzey.Bilgi = "";
            Yuzey.Invalidate();
            if (Harici != null && !Harici.IsDisposed) Harici.Invalidate();
            DugmeDurumlari();
            DurumYaz();
        }

        void Hata(string yazi)
        {
            hataYazi = yazi;
            Durum = Mod.Hata;
            DugmeDurumlari();
            DurumYaz();
        }

        // ---- Okuyucu iş parçacıkları ----
        void VideoOku(Process p, int n, Size b)
        {
            int boyut = b.Width * b.Height * 3;
            try
            {
                var s = p.StandardOutput.BaseStream;
                while (n == nesil)
                {
                    int dolu = 0;
                    var hedef = yazilan;
                    if (hedef == null || hedef.Length != boyut) break;
                    while (dolu < boyut)
                    {
                        int r = s.Read(hedef, dolu, boyut - dolu);
                        if (r <= 0) break;
                        dolu += r;
                    }
                    if (dolu < boyut || n != nesil) break;
                    bool gonder;
                    lock (kareKilit)
                    {
                        if (n != nesil) break;
                        var t = hazir; hazir = yazilan; yazilan = t;
                        yeniKare = true;
                        gonder = !gonderildi; gonderildi = true;
                    }
                    if (gonder) try { BeginInvoke((Action)KareyiUygula); } catch { break; }
                }
            }
            catch { }
            Bitti(p, n, false);
        }

        void KareyiUygula()
        {
            lock (kareKilit)
            {
                gonderildi = false;
                if (!yeniKare || Yuzey.Kare == null || hazir == null || hazir.Length != Yuzey.Kare.Width * Yuzey.Kare.Height * 3) return;
                yeniKare = false;
                var bmp = Yuzey.Kare;
                var v = bmp.LockBits(new Rectangle(Point.Empty, bmp.Size), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
                try
                {
                    int satir = bmp.Width * 3;
                    if (v.Stride == satir) Marshal.Copy(hazir, 0, v.Scan0, hazir.Length);
                    else for (int y = 0; y < bmp.Height; y++) Marshal.Copy(hazir, y * satir, v.Scan0 + y * v.Stride, satir);
                }
                finally { bmp.UnlockBits(v); }
            }
            sonKare = DateTime.UtcNow;
            kareSayac++;
            Yuzey.Invalidate();
            if (Harici != null && !Harici.IsDisposed) Harici.Invalidate();
        }

        void SesOku(Process p, int n)
        {
            try
            {
                string satir;
                while (n == sesNesil && (satir = p.StandardOutput.ReadLine()) != null)
                {
                    var d = Boru.Seviyeler(satir);
                    if (d != null) { seviyeler = d; sonSeviye = DateTime.UtcNow; continue; }
                    var h = Boru.Hata(satir);
                    if (h != null && hataYazi == null && n == sesNesil) hataYazi = Dil.T("Ses: ", "Audio: ", "Audio: ") + Boru.Acikla(h);
                }
            }
            catch { }
            Bitti(p, n, true);
        }

        void HataOku(Process p, int n, bool sesMi)
        {
            try
            {
                string satir;
                while ((satir = p.StandardError.ReadLine()) != null)
                {
                    var h = Boru.Hata(satir);
                    if (h != null && hataYazi == null && n == (sesMi ? sesNesil : nesil)) hataYazi = (sesMi ? Dil.T("Ses: ", "Audio: ", "Audio: ") : "") + Boru.Acikla(h);
                }
            }
            catch { }
        }

        void Bitti(Process p, int n, bool sesMi)
        {
            try { p.WaitForExit(2000); } catch { }
            Thread.Sleep(200);
            if (n != (sesMi ? sesNesil : nesil)) return;
            int kod = -1; try { kod = p.ExitCode; } catch { }
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (n != (sesMi ? sesNesil : nesil)) return;
                    if (hataYazi == null) hataYazi = (sesMi ? Dil.T("Ses: ", "Audio: ", "Audio: ") : "") + string.Format(Dil.T("gst-launch kapandı (kod {0})", "gst-launch exited (code {0})", "gst-launch beendet (Code {0})"), kod);
                    if (!sesMi) { Durum = Mod.Hata; SureciKapat(); DugmeDurumlari(); }
                    DurumYaz();
                }));
            }
            catch { }
        }

        // Ana formun 100 ms zamanlayıcısı çağırır
        public void Tik()
        {
            if (AnaForm.Demo) return;
            var simdi = DateTime.UtcNow;
            bool calisiyor = Durum == Mod.Oynuyor || Durum == Mod.Test;
            if (calisiyor && ses != null && (simdi - sonSeviye).TotalMilliseconds < 600) Vu.Ayarla(seviyeler);
            else Vu.Sifirla();
            if ((simdi - fpsZamani).TotalSeconds >= 1)
            {
                fps = kareSayac / (simdi - fpsZamani).TotalSeconds; kareSayac = 0; fpsZamani = simdi;
                DurumYaz();
            }
        }

        public bool SesVar { get { return ses != null && (DateTime.UtcNow - sonSeviye).TotalMilliseconds < 600; } }
        public bool GoruntuVar { get { return (DateTime.UtcNow - sonKare).TotalMilliseconds < 1500; } }

        public void DurumYaz()
        {
            string d; Color r;
            var simdi = DateTime.UtcNow;
            string uyari = "";
            if (Durum == Mod.Hata) { d = "✗ " + (hataYazi ?? Dil.T("Hata", "Error", "Fehler")); r = Tema.Kirmizi; }
            else if (Durum == Mod.Bos)
            {
                d = SdpMetni == null ? Dil.T("Boş · SDP yükleyin", "Empty · load an SDP", "Leer · SDP laden") : Dil.T("Durdu · ", "Stopped · ", "Gestoppt · ") + Bilgi.Oturum;
                r = Tema.Ikincil;
            }
            else
            {
                bool bekliyor = Durum == Mod.Oynuyor && Bilgi != null && Bilgi.Video != null && !GoruntuVar;
                if (hataYazi != null) { d = "⚠ " + hataYazi; r = Tema.Turuncu; }
                else if (bekliyor)
                {
                    d = Dil.T("Görüntü bekleniyor… ", "Waiting for video… ", "Warte auf Video… ") + Bilgi.Video.Adres; r = Tema.Turuncu;
                    if ((simdi - baslangic).TotalSeconds > 4)
                        uyari = Dil.T("Görüntü gelmiyor.\nAğ kartı, multicast (IGMP), güvenlik duvarı ve SDP adresini kontrol edin.", "No video arriving.\nCheck the network card, multicast (IGMP), firewall and the SDP address.", "Kein Video.\nNetzwerkkarte, Multicast (IGMP), Firewall und SDP-Adresse prüfen.");
                }
                else
                {
                    d = "● " + (Durum == Mod.Test ? Dil.T("Test sinyali", "Test signal", "Testsignal") : Bilgi.Oturum) + (fps > 0 ? "  ·  " + Math.Round(fps) + " fps" : "");
                    r = Tema.Yesil;
                }
            }
            lblDurum.Text = d; lblDurum.ForeColor = r;
            ana.Ipucu.SetToolTip(lblDurum, d);
            Yuzey.Uyari = uyari;
            string bilgi = "";
            if (Durum == Mod.Test) bilgi = "SMPTE · 1 kHz" + (deckLinkAktif ? " · DeckLink" : "");
            else if (Bilgi != null && Durum != Mod.Bos)
            {
                var l = new List<string>();
                if (Bilgi.Video != null) l.Add(Bilgi.Video.Genislik + "x" + Bilgi.Video.Yukseklik + " @" + Bilgi.Video.FpsYazi + "  " + Bilgi.Video.Adres);
                if (Bilgi.Sesler.Count > 0) { var a = Bilgi.Sesler[Math.Max(0, Math.Min(AkisNo, Bilgi.Sesler.Count - 1))]; l.Add((Bilgi.Sesler.Count > 1 ? "A" + (AkisNo + 1) + " " : "") + a.Kodlama + " " + a.Kanal + "ch  " + a.Adres); }
                if (deckLinkAktif) l.Add("DeckLink");
                bilgi = string.Join("  ·  ", l);
            }
            if (Yuzey.Bilgi != bilgi || Yuzey.Uyari != uyari) { Yuzey.Bilgi = bilgi; }
            Yuzey.Invalidate();
        }

        public void SoloAyarla(bool s) { Solo = s; DugmeDurumlari(); }

        // ---- Ekran görüntüsü için örnek ----
        public void Demo(Bitmap kare, string oturum, string sdp, double[] vu, bool solo, double ornekFps)
        {
            SdpMetni = sdp; Bilgi = Sdp.Coz(sdp); AkislariDoldur();
            Durum = Mod.Oynuyor; Yuzey.Kare = kare; sonKare = DateTime.UtcNow.AddHours(1); fps = ornekFps;
            Solo = solo; DugmeDurumlari();
            Vu.Tag = Math.Max(26, Math.Min(64, 6 * vu.Length)); Yerlestir();
            Vu.Ayarla(vu);
            DurumYaz();
        }
    }

    // ================= Ortak küçük pencere =================
    class KucukForm : Form
    {
        public KucukForm(string baslik, Size boyut)
        {
            Text = baslik + " · " + AnaForm.Baslik;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            ClientSize = boyut;
            MinimizeBox = false; ShowInTaskbar = false;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }
        protected override void OnLoad(EventArgs e) { Tema.Uygula(this); base.OnLoad(e); }

        public static Button AnaDugme(string yazi)
        {
            var b = new Button { Text = yazi, FlatStyle = FlatStyle.Flat, BackColor = Tema.Mavi, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.5f), Tag = "sabit", Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }

    // ================= SDP düzenleyici =================
    class SdpForm : KucukForm
    {
        readonly TextBox txt;
        readonly Label lblOzet;
        public string Metin { get { return txt.Text.Replace("\r", ""); } }

        public SdpForm(int kanal, string metin) : base(Dil.T("SDP · Kanal ", "SDP · Channel ", "SDP · Kanal ") + kanal, new Size(720, 520))
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(560, 420);
            var lbl = new Label { Text = Dil.T("SDP metnini yapıştırın ya da düzenleyin. Alttaki özet yazarken güncellenir.", "Paste or edit the SDP text. The summary below updates as you type.", "SDP-Text einfügen oder bearbeiten. Die Übersicht unten wird beim Tippen aktualisiert."), Location = new Point(12, 10), Size = new Size(696, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = Color.FromArgb(60, 70, 85) };
            txt = new TextBox { Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10f), Location = new Point(12, 34), Size = new Size(696, 340), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, AcceptsReturn = true };
            txt.Text = (metin ?? "").Replace("\r", "").Replace("\n", "\r\n");
            lblOzet = new Label { Location = new Point(12, 380), Size = new Size(696, 84), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(6, 4, 6, 4), Font = new Font("Segoe UI", 9f) };
            txt.TextChanged += (o, e) => lblOzet.Text = Sdp.Ozet(Sdp.Coz(Metin));
            var btnOrnek = new Button { Text = Dil.T("Örnek SDP", "Sample SDP", "Beispiel-SDP"), Location = new Point(12, 476), Size = new Size(110, 30), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.System };
            btnOrnek.Click += (o, e) => txt.Text = Sdp.Ornek(kanal).Replace("\n", "\r\n");
            var btnAc = new Button { Text = Dil.T("Dosyadan aç…", "Open file…", "Datei öffnen…"), Location = new Point(128, 476), Size = new Size(110, 30), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.System };
            btnAc.Click += (o, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "SDP (*.sdp)|*.sdp|" + Dil.T("Tüm dosyalar", "All files", "Alle Dateien") + " (*.*)|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) try { txt.Text = File.ReadAllText(d.FileName).Replace("\r", "").Replace("\n", "\r\n"); } catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            };
            var btnTamam = AnaDugme(Dil.T("▶ Uygula ve başlat", "▶ Apply and start", "▶ Übernehmen und starten"));
            btnTamam.Location = new Point(468, 476); btnTamam.Size = new Size(150, 30); btnTamam.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnTamam.Click += (o, e) =>
            {
                var b = Sdp.Coz(Metin);
                if (b.Video == null && b.Sesler.Count == 0) { MessageBox.Show(this, Sdp.Ozet(b), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                DialogResult = DialogResult.OK;
            };
            var btnIptal = new Button { Text = Dil.T("İptal", "Cancel", "Abbrechen"), Location = new Point(624, 476), Size = new Size(84, 30), Anchor = AnchorStyles.Bottom | AnchorStyles.Right, FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lbl, txt, lblOzet, btnOrnek, btnAc, btnTamam, btnIptal });
            CancelButton = btnIptal;
            lblOzet.Text = Sdp.Ozet(Sdp.Coz(Metin));
        }
    }

    // ================= NMOS (IS-04) =================
    class NmosForm : KucukForm
    {
        readonly TextBox txtAdres;
        readonly ListView lv;
        readonly Label lblDurum;
        readonly Button btnTara, btnYukle;
        public string Sdp, Adres;

        public NmosForm(string adres, int kanal) : base("NMOS IS-04", new Size(760, 470))
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(600, 360);
            Controls.Add(new Label { Text = Dil.T("Registry adresi", "Registry address", "Registry-Adresse"), Location = new Point(12, 16), AutoSize = true });
            txtAdres = new TextBox { Text = adres, Location = new Point(130, 12), Size = new Size(470, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            btnTara = KucukForm.AnaDugme(Dil.T("Tara", "Scan", "Suchen"));
            btnTara.Location = new Point(610, 10); btnTara.Size = new Size(138, 30); btnTara.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblDurum = new Label { Location = new Point(12, 46), Size = new Size(736, 22), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = Color.FromArgb(60, 70, 85),
                Text = Dil.T("Query API (v1.3 / v1.2) ya da doğrudan bir cihazın Node API adresi. Örn. http://192.168.10.10:8080", "Query API (v1.3 / v1.2) or a device's Node API address directly. E.g. http://192.168.10.10:8080", "Query API (v1.3 / v1.2) oder direkt die Node-API eines Geräts. Z. B. http://192.168.10.10:8080") };
            lv = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, Location = new Point(12, 72), Size = new Size(736, 340), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            lv.Columns.Add(Dil.T("Kaynak (sender)", "Sender", "Sender"), 260);
            lv.Columns.Add(Dil.T("Tür", "Format", "Format"), 110);
            lv.Columns.Add("Transport", 140);
            lv.Columns.Add("Manifest", 210);
            btnYukle = KucukForm.AnaDugme(string.Format(Dil.T("▶ Kanal {0}'e yükle", "▶ Load to channel {0}", "▶ In Kanal {0} laden"), kanal));
            btnYukle.Location = new Point(548, 424); btnYukle.Size = new Size(200, 32); btnYukle.Anchor = AnchorStyles.Bottom | AnchorStyles.Right; btnYukle.Enabled = false;
            var btnKapat = new Button { Text = Dil.T("Kapat", "Close", "Schließen"), Location = new Point(12, 424), Size = new Size(100, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { txtAdres, btnTara, lblDurum, lv, btnYukle, btnKapat });
            CancelButton = btnKapat; AcceptButton = btnTara;
            btnTara.Click += (o, e) => Tara();
            lv.SelectedIndexChanged += (o, e) => btnYukle.Enabled = lv.SelectedItems.Count > 0;
            lv.DoubleClick += (o, e) => Yukle();
            btnYukle.Click += (o, e) => Yukle();
            Shown += (o, e) => { if (txtAdres.Text.Trim() != "") Tara(); };
        }

        static string Getir(string adres, int sure)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var r = (HttpWebRequest)WebRequest.Create(adres);
            r.Timeout = sure; r.ReadWriteTimeout = sure; r.UserAgent = "Technoscope-ST2110-Monitor"; r.Proxy = null;
            using (var y = r.GetResponse())
            using (var s = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
        }

        void Tara()
        {
            string kok = txtAdres.Text.Trim().TrimEnd('/');
            if (kok == "") return;
            if (!kok.StartsWith("http")) kok = "http://" + kok;
            txtAdres.Text = kok; Adres = kok;
            lv.Items.Clear(); btnTara.Enabled = false;
            lblDurum.ForeColor = Tema.Ikincil; lblDurum.Text = Dil.T("Taranıyor…", "Scanning…", "Suche…");
            new Thread(() =>
            {
                object[] liste = null; string hata = null, kullanilan = null;
                foreach (var yol in new[] { "/x-nmos/query/v1.3/senders?paging.limit=1000", "/x-nmos/query/v1.2/senders?paging.limit=1000", "/x-nmos/node/v1.3/senders", "/x-nmos/node/v1.2/senders" })
                {
                    try
                    {
                        var j = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(Getir(kok + yol, 3000)) as object[];
                        if (j != null) { liste = j; kullanilan = yol; break; }
                    }
                    catch (Exception ex) { hata = ex.Message; }
                }
                try { BeginInvoke((Action)(() => Listele(liste, hata, kullanilan))); } catch { }
            }) { IsBackground = true }.Start();
        }

        static string Al(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }

        void Listele(object[] liste, string hata, string yol)
        {
            btnTara.Enabled = true;
            if (liste == null) { lblDurum.ForeColor = Tema.Kirmizi; lblDurum.Text = Dil.T("Registry'ye ulaşılamadı: ", "Could not reach the registry: ", "Registry nicht erreichbar: ") + hata; return; }
            foreach (var o in liste)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                string ad = Al(d, "label"); if (ad == "") ad = Al(d, "id");
                string tur = Al(d, "format").Replace("urn:x-nmos:format:", "");
                var it = new ListViewItem(new[] { ad, tur, Al(d, "transport").Replace("urn:x-nmos:transport:", "").Replace("urn:ietf:rfc:", "RFC "), Al(d, "manifest_href") }) { Tag = Al(d, "manifest_href") };
                lv.Items.Add(it);
            }
            lblDurum.ForeColor = liste.Length > 0 ? Tema.Yesil : Tema.Turuncu;
            lblDurum.Text = string.Format(Dil.T("{0} kaynak bulundu · {1}", "{0} senders found · {1}", "{0} Sender gefunden · {1}"), liste.Length, yol.Split('?')[0]);
            if (lv.Items.Count > 0) lv.Items[0].Selected = true;
        }

        void Yukle()
        {
            if (lv.SelectedItems.Count == 0) return;
            string m = lv.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(m)) { MessageBox.Show(this, Dil.T("Bu kaynağın SDP (manifest) adresi yok.", "This sender has no SDP (manifest) address.", "Dieser Sender hat keine SDP-(Manifest-)Adresse."), Text); return; }
            try { Sdp = Getir(m, 4000); DialogResult = DialogResult.OK; }
            catch (Exception ex) { MessageBox.Show(this, Dil.T("SDP alınamadı:\n", "Could not get the SDP:\n", "SDP konnte nicht geladen werden:\n") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    // ================= Test vericisi =================
    class TestForm : KucukForm
    {
        readonly AnaForm ana;
        readonly ListBox lst;
        readonly Label lblDurum;

        public TestForm(AnaForm a) : base(Dil.T("Test vericisi", "Test transmitter", "Testsender"), new Size(640, 420))
        {
            ana = a;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
            Controls.Add(new Label
            {
                Location = new Point(12, 10), Size = new Size(616, 58), ForeColor = Color.FromArgb(60, 70, 85),
                Text = Dil.T("Bu bilgisayardan ST 2110-20/30 test akışı (renk barı + ton) gönderir; seçili ağ kartı kullanılır. Ağa gerçek multicast trafiği çıkar: canlı yayın ağında kullanmayın. Yüksek çözünürlükler için ağ kartı hızına dikkat edin.",
                             "Sends an ST 2110-20/30 test stream (colour bars + tone) from this computer on the selected network card. Real multicast traffic goes onto the network: do not use it on a live production network. Mind the card speed for high resolutions.",
                             "Sendet einen ST-2110-20/30-Teststream (Farbbalken + Ton) von diesem Computer über die gewählte Netzwerkkarte. Echter Multicast-Verkehr geht ins Netz: nicht im Live-Netz verwenden. Bei hohen Auflösungen auf die Kartengeschwindigkeit achten.")
            });
            lst = new ListBox { Location = new Point(12, 72), Size = new Size(616, 150), IntegralHeight = false, Font = new Font("Segoe UI", 10f) };
            foreach (var p in TestVerici.Profiller) lst.Items.Add(p.Ad);
            lst.SelectedIndex = 2;
            Controls.Add(lst);
            lblDurum = new Label { Location = new Point(12, 230), Size = new Size(616, 40), Font = new Font("Segoe UI Semibold", 9.5f) };
            Controls.Add(lblDurum);
            var btnBaslat = KucukForm.AnaDugme(Dil.T("▶ Göndermeyi başlat", "▶ Start sending", "▶ Senden starten"));
            btnBaslat.Location = new Point(12, 278); btnBaslat.Size = new Size(190, 32);
            var btnDurdur = new Button { Text = Dil.T("■ Durdur", "■ Stop", "■ Stopp"), Location = new Point(210, 278), Size = new Size(110, 32), FlatStyle = FlatStyle.System };
            var btnKanal = new Button { Text = Dil.T("SDP'yi seçili kanala yükle", "Load SDP to selected channel", "SDP in gewählten Kanal laden"), Location = new Point(328, 278), Size = new Size(300, 32), FlatStyle = FlatStyle.System };
            var btnDisa = new Button { Text = Dil.T("Dosyaları dışa aktar (.bat + .sdp)…", "Export files (.bat + .sdp)…", "Dateien exportieren (.bat + .sdp)…"), Location = new Point(12, 372), Size = new Size(280, 32), FlatStyle = FlatStyle.System };
            var btnKapat = new Button { Text = Dil.T("Kapat", "Close", "Schließen"), Location = new Point(528, 372), Size = new Size(100, 32), FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { btnBaslat, btnDurdur, btnKanal, btnDisa, btnKapat });
            CancelButton = btnKapat;
            btnBaslat.Click += (o, e) => { if (lst.SelectedIndex >= 0) ana.TestGonder(TestVerici.Profiller[lst.SelectedIndex]); DurumYaz(); };
            btnDurdur.Click += (o, e) => { ana.TestDurdur(); DurumYaz(); };
            btnKanal.Click += (o, e) => { if (lst.SelectedIndex >= 0) ana.SeciliKanal.SdpYukle(TestVerici.Profiller[lst.SelectedIndex].Sdp, true); };
            btnDisa.Click += (o, e) => DisaAktar();
            var z = new System.Windows.Forms.Timer { Interval = 700 };
            z.Tick += (o, e) => DurumYaz();
            z.Start();
            FormClosed += (o, e) => z.Dispose();
            DurumYaz();
        }

        void DurumYaz()
        {
            if (ana.TestCalisiyor) { lblDurum.ForeColor = Tema.Yesil; lblDurum.Text = "● " + Dil.T("Gönderiliyor: ", "Sending: ", "Sendet: ") + ana.TestAdi; }
            else { lblDurum.ForeColor = Tema.Ikincil; lblDurum.Text = Dil.T("Gönderilmiyor.", "Not sending.", "Sendet nicht.") + (ana.TestHata != null ? "  " + ana.TestHata : ""); }
        }

        void DisaAktar()
        {
            using (var d = new FolderBrowserDialog { Description = Dil.T("Test dosyalarının kaydedileceği klasör", "Folder for the test files", "Ordner für die Testdateien") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    foreach (var p in TestVerici.Profiller)
                    {
                        File.WriteAllText(Path.Combine(d.SelectedPath, p.Bat), TestVerici.Bat(p), new UTF8Encoding(false));
                        File.WriteAllText(Path.Combine(d.SelectedPath, p.SdpAdi), p.Sdp.Replace("\n", "\r\n"), new UTF8Encoding(false));
                    }
                    MessageBox.Show(this, string.Format(Dil.T("{0} .bat ve {0} .sdp dosyası kaydedildi:\n{1}", "{0} .bat and {0} .sdp files saved:\n{1}", "{0} .bat- und {0} .sdp-Dateien gespeichert:\n{1}"), TestVerici.Profiller.Length, d.SelectedPath), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }
    }

    // ================= GStreamer kontrolü =================
    class GstForm : KucukForm
    {
        const string IndirmeAdresi = "https://gstreamer.freedesktop.org/download/";
        const string KuralAdi = "Technoscope ST 2110 Monitor (GStreamer)";
        readonly ListView lv;
        readonly Label lblYol;
        readonly AnaForm ana;

        public GstForm(AnaForm a) : base("GStreamer", new Size(620, 470))
        {
            ana = a;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
            lblYol = new Label { Location = new Point(12, 10), Size = new Size(596, 44) };
            lv = new ListView { View = View.Details, Location = new Point(12, 58), Size = new Size(596, 300), FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            lv.Columns.Add(Dil.T("Bileşen", "Element", "Element"), 170);
            lv.Columns.Add(Dil.T("Durum", "Status", "Status"), 70);
            lv.Columns.Add(Dil.T("Ne için", "Used for", "Wofür"), 330);
            var not = new Label
            {
                Location = new Point(12, 364), Size = new Size(596, 54), ForeColor = Color.FromArgb(60, 70, 85),
                Text = Dil.T("Windows için \"MSVC 64-bit runtime\" paketini \"Complete\" (tam) kurulumla kurun. Windows güvenlik duvarı gst-launch için izin isterse \"Erişime izin ver\" deyin ya da aşağıdaki düğmeyle kural ekleyin.",
                             "Install the \"MSVC 64-bit runtime\" package for Windows with the \"Complete\" setup. If Windows Firewall asks about gst-launch, click \"Allow access\" or add a rule with the button below.",
                             "Für Windows das Paket \"MSVC 64-bit runtime\" mit der Installation \"Complete\" installieren. Fragt die Windows-Firewall nach gst-launch, \"Zugriff zulassen\" wählen oder unten eine Regel hinzufügen.")
            };
            var btnIndir = new Button { Text = Dil.T("İndirme sayfası", "Download page", "Download-Seite"), Location = new Point(12, 426), Size = new Size(140, 32), FlatStyle = FlatStyle.System };
            var btnDuvar = new Button { Text = Dil.T("Güvenlik duvarı izni ekle", "Add firewall rule", "Firewall-Regel hinzufügen"), Location = new Point(160, 426), Size = new Size(200, 32), FlatStyle = FlatStyle.System };
            var btnYenile = new Button { Text = Dil.T("Yeniden kontrol et", "Check again", "Erneut prüfen"), Location = new Point(368, 426), Size = new Size(140, 32), FlatStyle = FlatStyle.System };
            var btnKapat = new Button { Text = Dil.T("Kapat", "Close", "Schließen"), Location = new Point(516, 426), Size = new Size(92, 32), FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { lblYol, lv, not, btnIndir, btnDuvar, btnYenile, btnKapat });
            CancelButton = btnKapat;
            btnIndir.Click += (o, e) => AnaForm.Ac(IndirmeAdresi);
            btnDuvar.Click += (o, e) => DuvarKurali();
            btnYenile.Click += (o, e) => { Gst.Unut(); ana.CihazlariYenile(); Kontrol(); };
            Shown += (o, e) => Kontrol();
        }

        static readonly string[][] Bilesenler =
        {
            new[] { "udpsrc", "Ağdan RTP alma", "Receive RTP from the network", "RTP aus dem Netz empfangen" },
            new[] { "rtpjitterbuffer", "Paket sıralama", "Packet reordering", "Paketsortierung" },
            new[] { "rtpvrawdepay", "ST 2110-20 görüntü", "ST 2110-20 video", "ST-2110-20-Video" },
            new[] { "rtpL24depay", "ST 2110-30 ses (L24)", "ST 2110-30 audio (L24)", "ST-2110-30-Audio (L24)" },
            new[] { "level", "VU metre", "VU meter", "VU-Meter" },
            new[] { "videoconvert", "Görüntü dönüştürme", "Video conversion", "Videokonvertierung" },
            new[] { "wasapi2sink", "Ses çıkışı (WASAPI2)", "Audio output (WASAPI2)", "Audioausgang (WASAPI2)" },
            new[] { "wasapisink", "Ses çıkışı (WASAPI)", "Audio output (WASAPI)", "Audioausgang (WASAPI)" },
            new[] { "decklinkvideosink", "DeckLink çıkışı (isteğe bağlı)", "DeckLink output (optional)", "DeckLink-Ausgang (optional)" },
            new[] { "rtpvrawpay", "Test vericisi", "Test transmitter", "Testsender" },
        };

        void Kontrol()
        {
            lv.Items.Clear();
            string yol = Gst.Launch;
            if (yol == null)
            {
                lblYol.ForeColor = Tema.Kirmizi;
                lblYol.Text = Dil.T("GStreamer bulunamadı. Kurduktan sonra \"Yeniden kontrol et\"e basın.", "GStreamer not found. After installing it, click \"Check again\".", "GStreamer nicht gefunden. Nach der Installation \"Erneut prüfen\" klicken.");
                return;
            }
            lblYol.ForeColor = Tema.Yesil;
            lblYol.Text = "GStreamer " + (Gst.Surum() ?? "?") + "\n" + yol;
            Cursor = Cursors.WaitCursor;
            foreach (var b in Bilesenler)
            {
                bool var_ = Gst.ElemanVar(b[0]);
                var it = new ListViewItem(new[] { b[0], var_ ? "✓" : "✗", Dil.T(b[1], b[2], b[3]) }) { ForeColor = var_ ? Tema.Yesil : (b[0].StartsWith("decklink") || b[0] == "wasapisink" ? Tema.Ikincil : Tema.Kirmizi) };
                lv.Items.Add(it);
                Application.DoEvents();
            }
            Cursor = Cursors.Default;
        }

        void DuvarKurali()
        {
            string yol = Gst.Launch;
            if (yol == null) return;
            string arg = "/c netsh advfirewall firewall delete rule name=\"" + KuralAdi + "\" >nul & netsh advfirewall firewall add rule name=\"" + KuralAdi + "\" dir=in action=allow program=\"" + yol + "\" enable=yes profile=any protocol=UDP";
            try
            {
                var p = Process.Start(new ProcessStartInfo("cmd.exe", arg) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                p.WaitForExit(15000);
                MessageBox.Show(this, p.ExitCode == 0 ? Dil.T("Güvenlik duvarı kuralı eklendi.", "Firewall rule added.", "Firewall-Regel hinzugefügt.") : Dil.T("Kural eklenemedi.", "The rule could not be added.", "Regel konnte nicht hinzugefügt werden."), Text);
            }
            catch { }
        }
    }

    static class Kilavuz
    {
        public static string Md(string kod)
        {
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("kilavuz-" + kod + ".md");
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
            catch { return null; }
        }

        static string Esc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

        static string Satir(string s)
        {
            s = Esc(s);
            s = Regex.Replace(s, @"`([^`]+)`", "<code>$1</code>");
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
            s = Regex.Replace(s, @"\[([^\]]+)\]\(([^)\s]+)\)", "<a href=\"$2\">$1</a>");
            return s;
        }

        // Kılavuzda kullanılan kadar Markdown: başlık {#id}, paragraf, liste, tablo, kod, alıntı. Resimler programda gösterilmez.
        public static string Html(string md)
        {
            var sb = new StringBuilder();
            var para = new List<string>(); string liste = null; List<string[]> tablo = null; bool kod = false;
            Action kapat = () =>
            {
                if (para.Count > 0) { sb.Append("<p>").Append(string.Join(" ", para)).Append("</p>\n"); para.Clear(); }
                if (liste != null) { sb.Append("</").Append(liste).Append(">\n"); liste = null; }
                if (tablo != null)
                {
                    sb.Append("<table>");
                    for (int i = 0; i < tablo.Count; i++)
                    {
                        sb.Append("<tr>");
                        foreach (var c in tablo[i]) sb.Append(i == 0 ? "<th>" : "<td>").Append(Satir(c)).Append(i == 0 ? "</th>" : "</td>");
                        sb.Append("</tr>");
                    }
                    sb.Append("</table>\n"); tablo = null;
                }
            };
            foreach (var ham in (md ?? "").Replace("\r", "").Split('\n'))
            {
                if (kod) { if (ham.StartsWith("```")) { sb.Append("</pre>\n"); kod = false; } else sb.Append(Esc(ham)).Append("\n"); continue; }
                if (ham.StartsWith("```")) { kapat(); sb.Append("<pre>"); kod = true; continue; }
                string t = ham.Trim();
                if (t == "") { kapat(); continue; }
                var m = Regex.Match(t, @"^(#{1,3})\s+(.*?)(?:\s+\{#([\w-]+)\})?$");
                if (m.Success)
                {
                    kapat(); int n = m.Groups[1].Length;
                    sb.Append("<h").Append(n).Append(m.Groups[3].Success ? " id=\"" + m.Groups[3].Value + "\"" : "").Append(">").Append(Satir(m.Groups[2].Value)).Append("</h").Append(n).Append(">\n");
                    continue;
                }
                if (t.StartsWith("|"))
                {
                    if (tablo == null) { kapat(); tablo = new List<string[]>(); }
                    var h = t.Trim('|').Split('|').Select(x => x.Trim()).ToArray();
                    if (!h.All(x => Regex.IsMatch(x, @"^:?-+:?$"))) tablo.Add(h);
                    continue;
                }
                if (Regex.IsMatch(t, @"^!\[[^\]]*\]\([^)]+\)$")) { kapat(); continue; }
                m = Regex.Match(t, @"^([-*]|\d+\.)\s+(.*)$");
                if (m.Success)
                {
                    string tur = char.IsDigit(m.Groups[1].Value[0]) ? "ol" : "ul";
                    if (liste != tur) { kapat(); sb.Append("<").Append(tur).Append(">\n"); liste = tur; }
                    sb.Append("<li>").Append(Satir(m.Groups[2].Value)).Append("</li>\n");
                    continue;
                }
                if (t.StartsWith(">")) { kapat(); sb.Append("<blockquote>").Append(Satir(t.TrimStart('>').Trim())).Append("</blockquote>\n"); continue; }
                if (liste != null || tablo != null) kapat();
                para.Add(Satir(t));
            }
            kapat();
            if (kod) sb.Append("</pre>\n");
            return sb.ToString();
        }

        public static string Sayfa(string md, bool koyu)
        {
            string z = koyu ? "#1c1e22" : "#f4f7fb", y = koyu ? "#26292e" : "#ffffff", m = koyu ? "#e4e8ee" : "#283241", k = koyu ? "#4e545e" : "#c8cdd4", a = koyu ? "#9fd0ff" : "#1565c0", kz = koyu ? "#16181c" : "#eef2f7";
            return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\"><style>" +
                "body{margin:0;background:" + z + ";color:" + m + ";font:15px/1.55 'Segoe UI',sans-serif}" +
                ".s{max-width:760px;margin:0 auto;padding:18px 26px 40px;background:" + y + ";min-height:100%}" +
                "h1{font:600 24px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:6px 0 4px;color:#1e90ff}" +
                "h2{font:600 19px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:28px 0 8px;padding-top:12px;border-top:1px solid " + k + "}" +
                "h3{font:600 16px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:18px 0 6px}" +
                "a{color:" + a + "}code{font:13px Consolas,monospace;background:" + kz + ";padding:1px 4px;border-radius:3px}" +
                "pre{font:13px/1.45 Consolas,monospace;background:" + kz + ";border:1px solid " + k + ";padding:10px 12px;overflow:auto}" +
                "table{border-collapse:collapse;width:100%;margin:8px 0}th,td{border:1px solid " + k + ";padding:6px 8px;text-align:left;vertical-align:top}th{background:" + kz + "}" +
                "blockquote{margin:12px 0;padding:8px 12px;border-left:4px solid #1e90ff;background:" + kz + "}li{margin:3px 0}" +
                "</style></head><body><div class=\"s\">" + Html(md) + "</div></body></html>";
        }
    }

    class KilavuzForm : Form
    {
        static KilavuzForm acik;
        readonly WebBrowser wb;
        string bekleyen;

        public static void Goster(string bolum)
        {
            if (acik == null || acik.IsDisposed) { acik = new KilavuzForm(); acik.Show(); }
            else { if (acik.WindowState == FormWindowState.Minimized) acik.WindowState = FormWindowState.Normal; acik.Activate(); }
            acik.Git(bolum);
        }

        KilavuzForm()
        {
            Text = Dil.T("Kılavuz", "Manual", "Handbuch") + " · " + AnaForm.Baslik;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(860, Math.Min(820, Screen.PrimaryScreen.WorkingArea.Height - 40));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            wb = new WebBrowser { Dock = DockStyle.Fill, IsWebBrowserContextMenuEnabled = false, AllowWebBrowserDrop = false, ScriptErrorsSuppressed = true };
            wb.Navigating += (o, e) =>
            {
                string u = e.Url.ToString();
                if (u.StartsWith("http") || u.StartsWith("mailto:")) { e.Cancel = true; AnaForm.Ac(u); }
            };
            wb.DocumentCompleted += (o, e) => { if (bekleyen != null) { Kaydir(bekleyen); bekleyen = null; } };
            Controls.Add(wb);
            Tema.Uygula(this);
            string md = Kilavuz.Md(Dil.Kodlar[Dil.K]) ?? Kilavuz.Md("tr") ?? "# " + AnaForm.Baslik;
            wb.DocumentText = Kilavuz.Sayfa(md, Tema.Koyu);
        }

        void Git(string b)
        {
            if (string.IsNullOrEmpty(b)) return;
            if (wb.ReadyState == WebBrowserReadyState.Complete && wb.Document != null) Kaydir(b); else bekleyen = b;
        }

        void Kaydir(string b) { try { var el = wb.Document.GetElementById(b); if (el != null) el.ScrollIntoView(true); } catch { } }
    }


    // ================= Masaüstü kısayolu =================
    static class Kisayol
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dosya, int uzunluk, IntPtr bilgi, uint bayrak);
            void GetIDList(out IntPtr liste);
            void SetIDList(IntPtr liste);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder ad, int uzunluk);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string ad);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder klasor, int uzunluk);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string klasor);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arg, int uzunluk);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arg);
            void GetHotkey(out short tus);
            void SetHotkey(short tus);
            void GetShowCmd(out int goster);
            void SetShowCmd(int goster);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder yol, int uzunluk, out int sira);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string yol, int sira);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string yol, uint ayrilmis);
            void Resolve(IntPtr pencere, uint bayrak);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string dosya);
        }

        static string Masaustu { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static string Yol { get { return Path.Combine(Masaustu, AnaForm.Baslik + ".lnk"); } }
        // Önceki sürümlerin kısayol adları
        static readonly string[] EskiAdlar = { "ST 2110 Monitor.lnk", "Technoscope ST 2110 Monitor.lnk" };
        public static void EskileriYenile(string exe) { foreach (var ad in EskiAdlar) AdiniYenile(Path.Combine(Masaustu, ad), Yol, exe); }

        public static void Yaz(string lnk, string exe)
        {
            var o = new ShellLink();
            try
            {
                var k = (IShellLinkW)o;
                k.SetPath(exe);
                k.SetWorkingDirectory(Path.GetDirectoryName(exe));
                k.SetIconLocation(exe, 0);
                k.SetDescription(AnaForm.Baslik);
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Save(lnk, true);
            }
            finally { Marshal.ReleaseComObject(o); }
        }

        public static string Hedef(string lnk)
        {
            var o = new ShellLink();
            try
            {
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Load(lnk, 0);
                var sb = new StringBuilder(1024);
                ((IShellLinkW)o).GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                return sb.ToString();
            }
            finally { Marshal.ReleaseComObject(o); }
        }

        // Güncellemede exe'nin adı değişir: kısayol eski exe'yi gösteriyorsa yenisine çevrilir
        public static void Tasi(string lnk, string eskiExe, string yeniExe)
        {
            try
            {
                if (File.Exists(lnk) && string.Equals(Hedef(lnk), Path.GetFullPath(eskiExe), StringComparison.OrdinalIgnoreCase)) Yaz(lnk, yeniExe);
            }
            catch { }
        }

        // Eski adlı kısayol bu programınsa yerine yeni adlısını koyar
        public static void AdiniYenile(string eskiLnk, string yeniLnk, string exe)
        {
            try
            {
                if (!File.Exists(eskiLnk) || !Path.GetFileName(Hedef(eskiLnk)).StartsWith("Technoscope_ST2110_Monitor", StringComparison.OrdinalIgnoreCase)) return;
                Yaz(yeniLnk, exe);
                File.Delete(eskiLnk);
            }
            catch { }
        }

        public static void Olustur(AnaForm f)
        {
            try
            {
                Yaz(Yol, Application.ExecutablePath);
                EskileriYenile(Application.ExecutablePath);
                f.AltDurum(Dil.T("Masaüstüne \"ST 2110\" kısayolu kondu.", "\"ST 2110\" shortcut placed on the desktop.", "Verknüpfung \"ST 2110\" auf dem Desktop angelegt."));
            }
            catch (Exception ex)
            {
                MessageBox.Show(f, Dil.T("Kısayol oluşturulamadı:\n", "The shortcut could not be created:\n", "Die Verknüpfung konnte nicht erstellt werden:\n") + ex.Message, AnaForm.Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // ================= Windows ile başlat (Technoscope Deck'teki gibi) =================
    static class WindowsBaslat
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Onayli = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        internal static string Ad = "Technoscope ST 2110 Monitor";
        public const string Arg = "--acilis";   // programı Windows'un açtığını belli eder
        static string Kayitli() { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run)) return k == null ? null : k.GetValue(Ad) as string; }
        public static bool Acik { get { try { return Kayitli() != null; } catch { return false; } } }
        static string ExeYolu(string v) { v = v.Trim(); int i = v.StartsWith("\"") ? v.IndexOf('"', 1) : -1; return i > 0 ? v.Substring(1, i - 1) : v; }
        public static void Ayarla(bool ac)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Run))
                if (ac) k.SetValue(Ad, "\"" + Application.ExecutablePath + "\" " + Arg); else k.DeleteValue(Ad, false);
            // Görev Yöneticisi'nden kapatılmışsa işaret yeniden açar
            if (ac) using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Onayli, true)) if (k != null) k.DeleteValue(Ad, false);
        }
        // Güncelleme exe'nin adını değiştirir: kayıt eski ya da artık olmayan dosyayı gösteriyorsa bu exe'ye çevrilir
        public static void Duzelt(string eski)
        {
            try
            {
                var v = Kayitli(); if (v == null) return;
                var yol = ExeYolu(v);
                if (!File.Exists(yol) || string.Equals(yol, eski, StringComparison.OrdinalIgnoreCase)) Ayarla(true);
            }
            catch { }
        }
    }

    // ================= Güncelleme (soran) =================
    // Açılışta GitHub'daki son sürüme bir kez bakar. Yeni sürüm varsa başlıkta sarı bir bağlantı gösterir.
    // "Güncellemeleri denetle" bağlantısı aynı denetimi elle yapar ve sonucu söyler.
    // Asla kendiliğinden kurmaz: kullanıcı "Güncelle"ye basıp onaylarsa zip'i indirir, yeni exe'yi aynı klasöre koyar,
    // yeni programı açar ve eski exe'yi sildirir. Ayarlar (%APPDATA%) olduğu gibi kalır.
    static class Guncelleme
    {
        const string Repo = "Technoscope-Tv/Technoscope-Tv-ST2110_Mv";
        static readonly object kilit = new object();
        static bool soruldu, indiriliyor;
        static string yeniSurum, zipAdres, sayfaAdres;
        static Action bulundu;
        static Action guncelle; // açık pencerenin güncelleme onayını gösterir

        static bool TestModu()
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "--selftest" || a == "--ekran" || a == "--gsttest") return true;
            return false;
        }

        // Yeni sürüm açılınca eskisini siler (eski program kapanana kadar birkaç saniye dener)
        public static void EskiyiSil()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--eskisini-sil");
            if (i < 0 || i + 1 >= args.Length) return;
            string eski = args[i + 1];
            if (string.Equals(Path.GetFullPath(eski), Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase)) return;
            Kisayol.Tasi(Kisayol.Yol, eski, Application.ExecutablePath);
            Kisayol.EskileriYenile(Application.ExecutablePath);
            WindowsBaslat.Duzelt(eski);
            new Thread(() =>
            {
                for (int k = 0; k < 60; k++)
                {
                    try { if (!File.Exists(eski)) return; File.Delete(eski); return; }
                    catch { Thread.Sleep(500); }
                }
            }) { IsBackground = true }.Start();
        }

        // Başlıktaki "by Kamil Özgen · Technoscope" yazısının yerine bağlantıyı koyar
        public static void Bagla(Form f, Label by, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            if (TestModu() || by.Parent == null) return;
            var lnk = new LinkLabel
            {
                AutoSize = true, Location = by.Location, BackColor = by.BackColor, Font = new Font(by.Font, FontStyle.Bold),
                LinkColor = Color.FromArgb(255, 204, 51), ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Visible = false
            };
            by.Parent.Controls.Add(lnk);
            lnk.BringToFront();
            Action goster = () =>
            {
                if (lnk.IsDisposed || yeniSurum == null) return;
                lnk.Text = string.Format(Dil.T("Yeni sürüm v{0} hazır · Güncelle", "New version v{0} available · Update", "Neue Version v{0} verfügbar · Aktualisieren"), yeniSurum);
                lnk.Visible = true;
                by.Visible = false;
            };
            lnk.LinkClicked += (o, e) => Tikla(f, lnk, mesgul, baslik, mesgulYazi);
            guncelle = () => { goster(); Tikla(f, lnk, mesgul, baslik, mesgulYazi); };
            if (yeniSurum != null) { goster(); return; }
            Action bul = () =>
            {
                try
                {
                    if (f.IsDisposed) return;
                    if (f.IsHandleCreated) f.BeginInvoke(goster);
                    else f.HandleCreated += (o, e) => f.BeginInvoke(goster);
                }
                catch { }
            };
            lock (kilit) bulundu += bul;
            f.FormClosed += (o, e) => { lock (kilit) bulundu -= bul; };
            if (soruldu) return;
            soruldu = true;
            new Thread(Sor) { IsBackground = true }.Start();
        }

        static HttpWebRequest Istek(string adres, int sure)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var r = (HttpWebRequest)WebRequest.Create(adres);
            r.UserAgent = "Technoscope-Tools";
            r.Timeout = sure;
            r.ReadWriteTimeout = sure;
            return r;
        }

        static void Sor()
        {
            try { YeniVarMi(); }
            catch { } // İnternet yoksa sessizce geç
        }

        // GitHub'daki son sürüme bakar; bu sürümden yeniyse true. Bağlanamazsa hata fırlatır.
        static bool YeniVarMi()
        {
            var r = Istek("https://api.github.com/repos/" + Repo + "/releases/latest", 8000);
            r.Accept = "application/vnd.github+json";
            string j;
            using (var y = r.GetResponse())
            using (var s = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) j = s.ReadToEnd();
            var m = Regex.Match(j, "\"tag_name\"\\s*:\\s*\"v?(\\d+)\\.(\\d+)");
            if (!m.Success) throw new Exception(Dil.T("Sürüm bilgisi okunamadı.", "The version information could not be read.", "Die Versionsangabe konnte nicht gelesen werden."));
            int maj = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
            var bu = Assembly.GetExecutingAssembly().GetName().Version;
            if (maj < bu.Major || (maj == bu.Major && min <= bu.Minor)) return false;
            var z = Regex.Match(j, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"");
            var h = Regex.Match(j, "\"html_url\"\\s*:\\s*\"([^\"]+/releases/tag/[^\"]+)\"");
            zipAdres = z.Success ? z.Groups[1].Value : null;
            sayfaAdres = h.Success ? h.Groups[1].Value : "https://github.com/" + Repo + "/releases/latest";
            yeniSurum = maj + "." + min;
            Action a;
            lock (kilit) a = bulundu;
            if (a != null) a();
            return true;
        }

        // Başlıktaki "Güncellemeleri denetle" bağlantısı
        public static void Denetle(Form f, Control dugme, string baslik)
        {
            if (indiriliyor) return;
            string yazi = dugme.Text;
            dugme.Enabled = false;
            dugme.Text = Dil.T("Denetleniyor…", "Checking…", "Wird geprüft…");
            new Thread(() =>
            {
                bool yeni = false; string hata = null;
                try { yeni = YeniVarMi(); } catch (Exception ex) { hata = ex.Message; }
                try
                {
                    f.BeginInvoke((Action)(() =>
                    {
                        dugme.Text = yazi;
                        dugme.Enabled = true;
                        if (yeni) { if (guncelle != null) guncelle(); return; }
                        if (hata == null)
                            MessageBox.Show(f, string.Format(Dil.T("Program güncel. Son sürümü kullanıyorsunuz: v{0}", "The program is up to date. You have the latest version: v{0}", "Das Programm ist aktuell. Sie verwenden die neueste Version: v{0}"),
                                Assembly.GetExecutingAssembly().GetName().Version.ToString(2)), baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else if (MessageBox.Show(f, Dil.T("Güncellemeler denetlenemedi:\n", "Could not check for updates:\n", "Updates konnten nicht geprüft werden:\n") + hata +
                                Dil.T("\n\nSürüm sayfası tarayıcıda açılsın mı?", "\n\nOpen the release page in the browser?", "\n\nRelease-Seite im Browser öffnen?"),
                                baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) SayfayiAc();
                    }));
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        static void SayfayiAc()
        {
            try { Process.Start(new ProcessStartInfo(sayfaAdres ?? "https://github.com/" + Repo + "/releases/latest") { UseShellExecute = true }); } catch { }
        }

        static bool Yazilabilir(string klasor)
        {
            try
            {
                string t = Path.Combine(klasor, ".technoscope-yazma-testi");
                File.WriteAllText(t, "x");
                File.Delete(t);
                return true;
            }
            catch { return false; }
        }

        static void Tikla(Form f, LinkLabel lnk, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            if (indiriliyor) return;
            if (mesgul != null && mesgul()) { MessageBox.Show(f, mesgulYazi, baslik, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string exe = Application.ExecutablePath, klasor = Path.GetDirectoryName(exe);
            if (zipAdres == null || !Yazilabilir(klasor))
            {
                MessageBox.Show(f, Dil.T("Program bu klasöre yeni sürümü yazamıyor. Sürüm sayfası tarayıcıda açılacak; yeni zip dosyasını oradan indirin.",
                                         "The program cannot write the new version to this folder. The release page will open in your browser; download the new zip there.",
                                         "Das Programm kann die neue Version nicht in diesen Ordner schreiben. Die Release-Seite wird im Browser geöffnet; dort die neue Zip-Datei herunterladen."),
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                SayfayiAc();
                return;
            }
            if (MessageBox.Show(f, string.Format(Dil.T("{0} v{1} indirilip bu klasöre konsun mu?\n\nProgram kapanır, yeni sürüm açılır ve eski exe silinir. Ayarlarınız korunur.",
                                                       "Download {0} v{1} into this folder?\n\nThe program closes, the new version opens and the old exe is deleted. Your settings are kept.",
                                                       "{0} v{1} herunterladen und in diesen Ordner legen?\n\nDas Programm schließt sich, die neue Version startet und die alte exe wird gelöscht. Ihre Einstellungen bleiben erhalten."), baslik, yeniSurum),
                    baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            indiriliyor = true;
            string eskiYazi = lnk.Text;
            lnk.Text = Dil.T("Yeni sürüm indiriliyor…", "Downloading new version…", "Neue Version wird geladen…");
            lnk.Enabled = false;
            new Thread(() =>
            {
                string yeniExe = null, hata = null;
                try
                {
                    var ms = new MemoryStream();
                    using (var y = Istek(zipAdres, 30000).GetResponse())
                    using (var s = y.GetResponseStream()) s.CopyTo(ms);
                    ms.Position = 0;
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
                    {
                        var g = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                        if (g == null) throw new Exception(Dil.T("Zip dosyasında program bulunamadı.", "No program found in the zip file.", "Kein Programm in der Zip-Datei gefunden."));
                        string hedef = Path.Combine(klasor, g.Name);
                        if (string.Equals(hedef, exe, StringComparison.OrdinalIgnoreCase))
                            hedef = Path.Combine(klasor, Path.GetFileNameWithoutExtension(g.Name) + "_yeni.exe");
                        string gecici = hedef + ".indiriliyor";
                        using (var es = g.Open())
                        using (var fs = File.Create(gecici)) es.CopyTo(fs);
                        if (File.Exists(hedef)) File.Delete(hedef);
                        File.Move(gecici, hedef);
                        yeniExe = hedef;
                    }
                }
                catch (Exception ex) { hata = ex.Message; }
                try { f.BeginInvoke((Action)(() => Bitti(f, lnk, eskiYazi, yeniExe, hata, exe, mesgul, baslik, mesgulYazi))); } catch { }
            }) { IsBackground = true }.Start();
        }

        static void Bitti(Form f, LinkLabel lnk, string eskiYazi, string yeniExe, string hata, string exe, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            indiriliyor = false;
            if (!lnk.IsDisposed) { lnk.Text = eskiYazi; lnk.Enabled = true; }
            if (yeniExe == null)
            {
                if (MessageBox.Show(f, Dil.T("Yeni sürüm indirilemedi:\n", "The new version could not be downloaded:\n", "Die neue Version konnte nicht geladen werden:\n") + hata +
                        Dil.T("\n\nSürüm sayfası tarayıcıda açılsın mı?", "\n\nOpen the release page in the browser?", "\n\nRelease-Seite im Browser öffnen?"),
                        baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) SayfayiAc();
                return;
            }
            if (mesgul != null && mesgul())
            {
                MessageBox.Show(f, mesgulYazi + "\n\n" + Dil.T("Yeni sürüm indirildi: ", "The new version was downloaded: ", "Die neue Version wurde geladen: ") + yeniExe,
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Process.Start(new ProcessStartInfo(yeniExe, "--eskisini-sil \"" + exe + "\"") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(yeniExe) }); }
            catch (Exception ex)
            {
                MessageBox.Show(f, Dil.T("Yeni sürüm açılamadı:\n", "The new version could not be started:\n", "Die neue Version konnte nicht gestartet werden:\n") + ex.Message + "\n\n" + yeniExe,
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Application.Exit();
        }
    }


    // ================= Tek kopya: ikinci kez açılırsa açık olan pencere gelir =================
    static class TekKopya
    {
        static Mutex kilit;
        public static EventWaitHandle Goster;
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int surec);

        // true: tek kopya biziz. false: açık olana "öne gel" dendi (goster) ve bu kopya kapanmalı.
        public static bool Al(string ad, int bekle, bool goster)
        {
            var olay = new EventWaitHandle(false, EventResetMode.AutoReset, ad + ".Goster");
            var m = new Mutex(false, ad + ".Tek");
            bool sahip;
            try { sahip = m.WaitOne(bekle); }
            catch (AbandonedMutexException) { sahip = true; }
            if (sahip) { kilit = m; Goster = olay; return true; }
            if (goster)
            {
                try { AllowSetForegroundWindow(-1); } catch { }
                olay.Set();
            }
            olay.Close(); m.Close();
            return false;
        }

        public static void Birak()
        {
            if (kilit == null) return;
            kilit.ReleaseMutex(); kilit.Close(); kilit = null;
            Goster.Close(); Goster = null;
        }
    }


    static class Program
    {
        public static bool Yeniden;
        public static bool Acilista; // Windows açılışında başlatıldı
        public static Rectangle? SonKonum;
        public static bool SonBuyuk;
        public static Dictionary<int, bool> Calisanlar; // dil/tema değişince yeniden başlatılacak kanallar (true: test)
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return Testler.KendiniSina(args.Length > 1 ? args[1] : "selftest.txt");
            if (args.Length > 0 && args[0] == "--gsttest") return Testler.GstTesti(args.Length > 1 ? args[1] : "gsttest.txt");
            if (args.Length > 0 && args[0] == "--ekran") return Testler.EkranGoruntusu(args);
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Dil.Yukle(AnaForm.AyarDosyasi);
            Tema.Yukle(AnaForm.AyarDosyasi);
            Acilista = args.Contains(WindowsBaslat.Arg);
            // Güncellemede yeni sürüm, eskisi kapanana kadar bekler. Windows açılışında açık pencere öne getirilmez.
            if (!TekKopya.Al("TechnoscopeSt2110Monitor", args.Contains("--eskisini-sil") ? 20000 : 0, !Acilista)) return 0;
            Guncelleme.EskiyiSil();
            do { Yeniden = false; Application.Run(new AnaForm()); } while (Yeniden);
            return 0;
        }
    }

    // ================= Ana pencere =================
    class AnaForm : Form
    {
        static readonly Color Koyu = Tema.Baslik;
        static readonly Color AcikMavi = Color.FromArgb(150, 200, 255);

        public static bool Demo; // ekran görüntüsü için örnek veri
        internal static readonly string AyarDosyasi = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Technoscope", "St2110Monitor.txt");
        public static string Baslik { get { return "ST 2110"; } }   // kısa ad: pencere, görev çubuğu, simge, kısayol

        const string YouTubeAdres = "https://www.youtube.com/@Technoscope_Tv";
        const string InstagramAdres = "https://www.instagram.com/technoscope_tv/";
        const string FacebookAdres = "https://www.facebook.com/profile.php?id=61595733611951";
        const string GitHubAdres = "https://github.com/Technoscope-Tv/Technoscope-Tv-ST2110_Mv";
        const string MailAdres = "info@technoscopetv.com";

        public readonly ToolTip Ipucu = new ToolTip();
        Panel header, ayar, izgara;
        Label lblAciklama, lblKart, lblGst, lblAltDurum;
        LinkLabel lnkGst;
        ComboBox cmbKart, cmbSes, cmbDuzen;
        Button btnYenile, btnTest, btnGst, btnProfilKaydet, btnProfilAc, btnHepsi;
        readonly List<KanalKart> kanallar = new List<KanalKart>();
        int secili;
        System.Windows.Forms.Timer zamanlayici;
        List<SesCihazi> sesler = new List<SesCihazi>();
        List<DeckLinkCikisi> deckLinkler = new List<DeckLinkCikisi>();
        string nmosAdres = "";
        Process testSureci;
        public string TestAdi, TestHata;
        CheckBox chkPtp;
        Label lblPtp;
        LinkLabel lnkPtp;
        Izleyici ptpIz;
        DateTime ptpBasladi, ptpSonTik;
        string ptpHata;
        int ptpSayac;
        readonly List<string> ptpOlaylar = new List<string>();
        PtpForm ptpForm;

        protected override void OnLoad(EventArgs e)
        {
            Tema.Uygula(this);
            base.OnLoad(e);
            if (Demo) DemoDoldur();
        }

        public AnaForm()
        {
            Text = Baslik;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Tema.Zemin;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            ClientSize = new Size(1280, 820);
            MinimumSize = new Size(1000, 680);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            int W = ClientSize.Width;

            // ---- Başlık ----
            header = new Panel { Location = new Point(0, 0), Size = new Size(W, 118), BackColor = Koyu, Tag = "baslik", Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(header);
            var pic = new PictureBox { Location = new Point(16, 11), Size = new Size(96, 96), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Koyu };
            try { var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"); if (s != null) pic.Image = Image.FromStream(s); } catch { }
            header.Controls.Add(pic);
            var cmbDil = new ComboBox { Location = new Point(W - 116, 12), Size = new Size(102, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cmbDil.Items.AddRange(Dil.Adlar);
            cmbDil.SelectedIndex = Dil.K;
            cmbDil.SelectedIndexChanged += (o, e) =>
            {
                if (cmbDil.SelectedIndex == Dil.K) return;
                Dil.K = cmbDil.SelectedIndex;
                YenidenAc();
            };
            header.Controls.Add(cmbDil);
            var btnTema = Tema.Dugmesi(new Point(W - 152, 12), () => YenidenAc());
            btnTema.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            header.Controls.Add(btnTema);
            var btnYardim = new Button
            {
                Text = "?", Location = new Point(W - 188, 12), Size = new Size(30, 24), Tag = "sabit", FlatStyle = FlatStyle.Flat, BackColor = Tema.Baslik, ForeColor = Color.White,
                Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), TabStop = false, Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnYardim.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 120);
            Ipucu.SetToolTip(btnYardim, Dil.T("Kılavuz (F1)", "Manual (F1)", "Handbuch (F1)"));
            btnYardim.Click += (o, e) => KilavuzForm.Goster(null);
            header.Controls.Add(btnYardim);
            KeyPreview = true;
            SosyalEkle(header, W - 110);
            header.Controls.Add(new Label { Text = "ST 2110 Monitor", Location = new Point(126, 22), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 20f), BackColor = Koyu });
            header.Controls.Add(new Label { Text = Dil.T("ST 2110-20/30 görüntü ve ses izleme · SDP, NMOS, Dante, DeckLink", "ST 2110-20/30 video and audio monitoring · SDP, NMOS, Dante, DeckLink", "ST-2110-20/30-Bild- und Tonüberwachung · SDP, NMOS, Dante, DeckLink"), Location = new Point(129, 64), AutoSize = true, ForeColor = AcikMavi, Font = new Font("Segoe UI", 10.5f), BackColor = Koyu });
            var lblBy = new Label { Text = "by Kamil Özgen  ·  Technoscope  ·  v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(2), Location = new Point(129, 86), AutoSize = true, ForeColor = Color.FromArgb(120, 140, 170), Font = new Font("Segoe UI", 9f), BackColor = Koyu };
            header.Controls.Add(lblBy);
            Guncelleme.Bagla(this, lblBy, () => kanallar.Any(k => k.Durum == KanalKart.Mod.Oynuyor || k.Durum == KanalKart.Mod.Test) || TestCalisiyor, Baslik,
                Dil.T("Güncellemeden önce kanalları ve test vericisini durdurun.", "Stop the channels and the test transmitter before updating.", "Vor dem Aktualisieren Kanäle und Testsender stoppen."));

            // ---- Açıklama ----
            lblAciklama = new Label
            {
                Text = Dil.T("ST 2110 görüntü ve ses akışlarını SDP ya da NMOS üzerinden açar, dört kanalı aynı anda gösterir, sesi dinletir ve monitöre ya da DeckLink'e verir. Bilgisayarda GStreamer kurulu olmalı.",
                             "Opens ST 2110 video and audio streams from an SDP or NMOS, shows four channels at once, plays the audio and sends a channel to a monitor or DeckLink. GStreamer must be installed on the computer.",
                             "Öffnet ST-2110-Bild- und Tonstreams per SDP oder NMOS, zeigt vier Kanäle gleichzeitig, gibt den Ton wieder und schickt einen Kanal auf einen Monitor oder DeckLink. GStreamer muss installiert sein."),
                Location = new Point(16, 126), Size = new Size(W - 32, 22), ForeColor = Color.FromArgb(60, 70, 85), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(lblAciklama);

            // ---- Ayarlar ----
            ayar = new Panel { Location = new Point(12, 152), Size = new Size(W - 24, 136), BorderStyle = BorderStyle.FixedSingle, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(ayar);
            int aw = ayar.Width;
            ayar.Controls.Add(new Label { Text = Dil.T("Ağ kartı", "Network card", "Netzwerkkarte"), Location = new Point(12, 13), AutoSize = true });
            cmbKart = new ComboBox { Location = new Point(130, 9), Size = new Size(430, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbKart.SelectedIndexChanged += (o, e) => { KartBilgisi(); if (!yukleniyor) KartDegisti(); };
            ayar.Controls.Add(cmbKart);
            btnYenile = new Button { Text = Dil.T("Yenile", "Refresh", "Aktualisieren"), Location = new Point(566, 8), Size = new Size(100, 28), FlatStyle = FlatStyle.System };
            Ipucu.SetToolTip(btnYenile, Dil.T("Ağ kartlarını, ses cihazlarını, monitörleri ve DeckLink'i yeniden ara", "Search network cards, audio devices, monitors and DeckLink again", "Netzwerkkarten, Audiogeräte, Monitore und DeckLink neu suchen"));
            btnYenile.Click += (o, e) => { KartlariYukle(SeciliKartId()); CihazlariYenile(); };
            ayar.Controls.Add(btnYenile);
            var lblSesG = new Label { Text = Dil.T("Genel ses çıkışı", "Main audio output", "Hauptaudioausgang"), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            ayar.Controls.Add(lblSesG);
            cmbSes = new ComboBox { Size = new Size(300, 26), DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(aw - 312, 9) };
            lblSesG.Location = new Point(cmbSes.Left - TextRenderer.MeasureText(lblSesG.Text, Font).Width - 8, 13);
            Ipucu.SetToolTip(cmbSes, Dil.T("Kanallarda \"Genel çıkış\" seçiliyse ses buraya gider (Dante Virtual Soundcard dahil).", "Channels set to \"Main output\" play here (Dante Virtual Soundcard included).", "Kanäle mit \"Hauptausgang\" spielen hier (auch Dante Virtual Soundcard)."));
            cmbSes.SelectedIndexChanged += (o, e) => { if (yukleniyor) return; foreach (var k in kanallar) if (k.cmbSes.SelectedIndex == 0 && (k.Durum == KanalKart.Mod.Oynuyor || k.Durum == KanalKart.Mod.Test)) k.SesBaslat(); AyarlariKaydet(); };
            ayar.Controls.Add(cmbSes);

            lblKart = new Label { Location = new Point(130, 40), Size = new Size(aw - 130 - 290, 22), ForeColor = Color.FromArgb(60, 70, 85), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            ayar.Controls.Add(lblKart);
            cmbDuzen = new ComboBox { Size = new Size(150, 26), DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(aw - 162, 38) };
            cmbDuzen.Items.AddRange(new object[] { Dil.T("1 kanal", "1 channel", "1 Kanal"), Dil.T("2 kanal", "2 channels", "2 Kanäle"), Dil.T("4 kanal (2×2)", "4 channels (2×2)", "4 Kanäle (2×2)") });
            cmbDuzen.SelectedIndex = 2;
            cmbDuzen.SelectedIndexChanged += (o, e) => { Duzenle(); if (!yukleniyor) AyarlariKaydet(); };
            var lblDuzen = new Label { Text = Dil.T("Düzen", "Layout", "Layout"), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            lblDuzen.Location = new Point(cmbDuzen.Left - TextRenderer.MeasureText(lblDuzen.Text, Font).Width - 8, 42);
            ayar.Controls.Add(lblDuzen); ayar.Controls.Add(cmbDuzen);

            lblGst = new Label { Location = new Point(12, 72), AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5f) };
            ayar.Controls.Add(lblGst);
            lnkGst = new LinkLabel { Text = Dil.T("İndir / kontrol et", "Download / check", "Herunterladen / prüfen"), AutoSize = true, Visible = false, LinkColor = Tema.Mavi };
            lnkGst.LinkClicked += (o, e) => GstAc();
            ayar.Controls.Add(lnkGst);
            int x = aw - 12;
            btnHepsi = new Button { Text = Dil.T("■ Tümünü durdur", "■ Stop all", "■ Alle stoppen"), FlatStyle = FlatStyle.System };
            btnProfilAc = new Button { Text = Dil.T("Profil aç…", "Open profile…", "Profil öffnen…"), FlatStyle = FlatStyle.System };
            btnProfilKaydet = new Button { Text = Dil.T("Profil kaydet…", "Save profile…", "Profil speichern…"), FlatStyle = FlatStyle.System };
            btnGst = new Button { Text = "GStreamer…", FlatStyle = FlatStyle.System };
            btnTest = new Button { Text = Dil.T("Test vericisi…", "Test transmitter…", "Testsender…"), FlatStyle = FlatStyle.System };
            foreach (var b in new[] { btnHepsi, btnProfilAc, btnProfilKaydet, btnGst, btnTest })
            {
                b.Size = new Size(Math.Max(100, TextRenderer.MeasureText(b.Text, Font).Width + 24), 30);
                x -= b.Width; b.Location = new Point(x, 66); x -= 6;
                b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                ayar.Controls.Add(b);
            }
            Ipucu.SetToolTip(btnProfilKaydet, Dil.T("Kanalların SDP'lerini ve ses ayarlarını .json dosyasına kaydet", "Save the channels' SDPs and audio settings to a .json file", "SDPs und Audioeinstellungen der Kanäle als .json speichern"));
            btnHepsi.Click += (o, e) => HepsiniDurdur();
            btnTest.Click += (o, e) => { using (var f = new TestForm(this)) f.ShowDialog(this); };
            btnGst.Click += (o, e) => GstAc();
            btnProfilKaydet.Click += (o, e) => ProfilKaydet();
            btnProfilAc.Click += (o, e) => ProfilAc();

            // ---- PTP durum şeridi ----
            chkPtp = new CheckBox { Text = "PTP", Location = new Point(12, 106), AutoSize = true, Checked = true, Font = new Font("Segoe UI Semibold", 9.5f) };
            Ipucu.SetToolTip(chkPtp, Dil.T("Seçili ağ kartında PTP'yi dinle (UDP 319/320, paylaşımlı; Dante ve PTP Monitor ile birlikte çalışır)", "Listen for PTP on the selected network card (UDP 319/320, shared; works alongside Dante and PTP Monitor)", "PTP auf der gewählten Netzwerkkarte mithören (UDP 319/320, geteilt; läuft neben Dante und PTP Monitor)"));
            chkPtp.CheckedChanged += (o, e) => { if (yukleniyor || Demo) return; if (chkPtp.Checked) PtpBaslat(); else PtpDurdur(); AyarlariKaydet(); };
            ayar.Controls.Add(chkPtp);
            lnkPtp = new LinkLabel { Text = Dil.T("Ayrıntı…", "Details…", "Details…"), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, LinkColor = Tema.Mavi };
            lnkPtp.Location = new Point(aw - 12 - TextRenderer.MeasureText(lnkPtp.Text, Font).Width - 4, 108);
            lnkPtp.LinkClicked += (o, e) => PtpAyrinti();
            ayar.Controls.Add(lnkPtp);
            lblPtp = new Label { Location = new Point(74, 106), Size = new Size(lnkPtp.Left - 84, 22), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = Color.FromArgb(60, 70, 85), Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft };
            lblPtp.Click += (o, e) => PtpAyrinti();
            ayar.Controls.Add(lblPtp);

            // ---- Kanallar ----
            izgara = new Panel { Location = new Point(12, 296), Size = new Size(W - 24, ClientSize.Height - 296 - 68), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(izgara);
            for (int i = 0; i < 4; i++)
            {
                var k = new KanalKart(i, this);
                kanallar.Add(k);
                izgara.Controls.Add(k);
            }
            izgara.Resize += (o, e) => Duzenle();

            // Diğer programlardaki gibi: kısayol düğmesi pencerenin altında
            var btnKisayol = new Button { Text = Dil.T("Masaüstüne kısayol oluştur", "Create desktop shortcut", "Desktop-Verknüpfung"), Location = new Point(12, ClientSize.Height - 60), Size = new Size(200, 28), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            Ipucu.SetToolTip(btnKisayol, Dil.T("Güncellemeden sonra kısayol kendiliğinden yeni sürümü açar.", "After an update the shortcut opens the new version by itself.", "Nach einem Update öffnet die Verknüpfung von selbst die neue Version."));
            btnKisayol.Click += (o, e) => Kisayol.Olustur(this);
            Controls.Add(btnKisayol);

            int kx = 14;
            Func<string, CheckBox> kutu = yazi =>
            {
                var c = new CheckBox { Text = yazi, AutoSize = true, Location = new Point(kx, ClientSize.Height - 26), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
                Controls.Add(c);
                kx += c.PreferredSize.Width + 24;
                return c;
            };
            chkTepsi = kutu(Dil.T("Çarpıya basınca kapanmasın, saatin yanında çalışsın", "Close button keeps it running next to the clock", "Schließen: neben der Uhr weiterlaufen"));
            chkBaslat = kutu(Dil.T("Windows ile başlat", "Start with Windows", "Mit Windows starten"));
            chkSaat = kutu(Dil.T("Windows açılışında saatin yanında başlasın", "At Windows start, stay next to the clock", "Beim Windows-Start neben der Uhr starten"));

            lblAltDurum = new Label { Location = new Point(224, ClientSize.Height - 55), Size = new Size(W - 240, 20), ForeColor = Color.FromArgb(60, 70, 85), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, AutoEllipsis = true };
            Controls.Add(lblAltDurum);

            zamanlayici = new System.Windows.Forms.Timer { Interval = 100 };
            zamanlayici.Tick += (o, e) => { foreach (var k in kanallar) if (k.Visible) k.Tik(); if (++ptpSayac >= 10) { ptpSayac = 0; PtpTik(); } };
            zamanlayici.Start();

            if (!Demo)
            {
                AyarlariYukle();
                GstDurumu();
                CihazlariYenile();
                if (chkPtp.Checked) PtpBaslat(); else PtpTik();
                if (Program.Calisanlar != null)
                {
                    var c = Program.Calisanlar; Program.Calisanlar = null;
                    Shown += (o, e) => { foreach (var kv in c) if (kv.Key < kanallar.Count) { if (kv.Value) kanallar[kv.Key].TestBaslat(); else if (kanallar[kv.Key].SdpMetni != null) kanallar[kv.Key].Oynat(kanallar[kv.Key].SdpMetni); } };
                }
                AltDurum(Dil.T("Kanal seçmek için tıklayın · 1–4: Solo · F11: çıkışa ver · Esc: tam ekranı kapat · F1: kılavuz", "Click a channel to select it · 1–4: Solo · F11: send out · Esc: close full screen · F1: manual", "Kanal anklicken zum Auswählen · 1–4: Solo · F11: ausgeben · Esc: Vollbild schließen · F1: Handbuch"));
            }
            Sec(0);
            Duzenle();
            FormClosing += Kapaniyor;
            FormClosed += (o, e) => TepsiKaldir();
            var gosterSaat = new System.Windows.Forms.Timer { Interval = 300 };
            gosterSaat.Tick += (o, e) => { if (TekKopya.Goster != null && TekKopya.Goster.WaitOne(0)) AnaGoster(); };
            gosterSaat.Start();
            FormClosed += (o, e) => gosterSaat.Dispose();
            // Kayıtlı ayarlar yüklendikten sonra bağlanır
            chkBaslat.Checked = !Demo && WindowsBaslat.Acik;
            chkTepsi.CheckedChanged += (o, e) => AyarlariKaydet();
            chkSaat.CheckedChanged += (o, e) => AyarlariKaydet();
            chkBaslat.CheckedChanged += (o, e) =>
            {
                try { WindowsBaslat.Ayarla(chkBaslat.Checked); }
                catch (Exception ex) { AltDurum(Dil.T("Ayarlanamadı: ", "Could not set: ", "Konnte nicht eingestellt werden: ") + ex.Message); }
            };
            if (Program.Acilista && !Demo)
            {
                Program.Acilista = false;
                if (chkSaat.Checked)
                {
                    Opacity = 0; // pencere görünüp kaybolmasın
                    Shown += (o, e) => BeginInvoke((Action)(() => { TepsiyeKucult(); Opacity = 1; }));
                }
            }
        }

        // ---- Klavye ----
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F1) { KilavuzForm.Goster(null); return true; }
            if (keyData == Keys.F11) { kanallar[secili].CikisaVer(true); return true; }
            if (keyData == Keys.Escape) { foreach (var k in kanallar) if (k.Harici != null && !k.Harici.IsDisposed) k.Harici.Close(); return true; }
            if (!(ActiveControl is TextBox) && keyData >= Keys.D1 && keyData <= Keys.D4) { SoloYap(keyData - Keys.D1); return true; }
            if (!(ActiveControl is TextBox) && keyData >= Keys.NumPad1 && keyData <= Keys.NumPad4) { SoloYap(keyData - Keys.NumPad1); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Ekran görüntüsünde pencere ekrandan büyük olabilsin
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (Demo && m.Msg == 0x24) // WM_GETMINMAXINFO
            {
                var mm = (int[])Array.CreateInstance(typeof(int), 10);
                Marshal.Copy(m.LParam, mm, 0, 10);
                mm[2] = mm[8] = 4000; mm[3] = mm[9] = 3000; // ptMaxSize, ptMaxTrackSize
                Marshal.Copy(mm, 0, m.LParam, 10);
            }
        }

        // ---- Düzen ----
        void Duzenle()
        {
            if (izgara == null || kanallar.Count < 4) return;
            int n = cmbDuzen.SelectedIndex == 0 ? 1 : cmbDuzen.SelectedIndex == 1 ? 2 : 4;
            int W = izgara.ClientSize.Width, H = izgara.ClientSize.Height, b = 8;
            for (int i = 0; i < 4; i++)
            {
                var k = kanallar[i];
                if (i >= n) { if (k.Visible) { if (k.Durum != KanalKart.Mod.Bos) k.Durdur(); k.Visible = false; } continue; }
                Rectangle r;
                if (n == 1) r = new Rectangle(0, 0, W, H);
                else if (n == 2) r = new Rectangle(i * (W + b) / 2, 0, (W - b) / 2, H);
                else r = new Rectangle((i % 2) * (W + b) / 2, (i / 2) * (H + b) / 2, (W - b) / 2, (H - b) / 2);
                k.Bounds = r;
                k.Visible = true;
            }
            if (secili >= n) Sec(0);
        }

        public void Sec(int no)
        {
            secili = no;
            for (int i = 0; i < kanallar.Count; i++) kanallar[i].Secili(i == no);
        }

        public KanalKart SeciliKanal { get { return kanallar[secili]; } }

        public void SoloYap(int no)
        {
            if (no < 0 || no >= kanallar.Count || !kanallar[no].Visible) return;
            Sec(no);
            bool yeni = !kanallar[no].Solo;
            for (int i = 0; i < kanallar.Count; i++) kanallar[i].SoloAyarla(i == no && yeni);
            foreach (var k in kanallar) if (k.Durum == KanalKart.Mod.Oynuyor || k.Durum == KanalKart.Mod.Test) k.SesBaslat();
            AltDurum(yeni ? string.Format(Dil.T("Solo: kanal {0}", "Solo: channel {0}", "Solo: Kanal {0}"), no + 1) : Dil.T("Solo kapalı: bütün kanallar çalıyor", "Solo off: all channels play", "Solo aus: alle Kanäle spielen"));
        }

        // Kanalın sesi nereye gidecek? eleman "" = sessiz, null = Windows varsayılanı
        public void SesHedefi(KanalKart k, out string eleman, out string cihaz)
        {
            eleman = null; cihaz = null;
            if (k.cmbSes.SelectedIndex == 1) { eleman = ""; return; }
            var ozel = k.cmbSes.SelectedItem as SesCihazi;
            if (ozel != null) { eleman = ozel.Eleman; cihaz = ozel.Kimlik; return; }
            if (kanallar.Any(x => x.Solo) && !k.Solo) { eleman = ""; return; }
            var g = cmbSes.SelectedItem as SesCihazi;
            if (g != null) { eleman = g.Eleman; cihaz = g.Kimlik; }
        }

        // ---- Ağ kartları ----
        class KartOge
        {
            public NetworkInterface Nic;
            public override string ToString()
            {
                if (Nic == null) return Dil.T("Otomatik (Windows seçer)", "Automatic (Windows decides)", "Automatisch (Windows wählt)");
                string durum = Nic.OperationalStatus == OperationalStatus.Up ? Dil.T("bağlı", "connected", "verbunden") : Dil.T("bağlı değil", "not connected", "nicht verbunden");
                string tur = Nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : Dil.T("Kablolu", "Wired", "Kabel");
                string ip = AgKarti.Ipv4(Nic);
                string hiz = "";
                try { if (Nic.OperationalStatus == OperationalStatus.Up && Nic.Speed > 0) hiz = ", " + (Nic.Speed >= 1000000000 ? (Nic.Speed / 1000000000) + " Gbit/s" : (Nic.Speed / 1000000) + " Mbit/s"); } catch { }
                return Nic.Name + "   (" + tur + ", " + durum + hiz + ")" + (ip != null ? "  ·  " + ip : "");
            }
        }

        bool yukleniyor;
        string SeciliKartId() { var k = cmbKart.SelectedItem as KartOge; return k != null && k.Nic != null ? k.Nic.Id : ""; }
        NetworkInterface SeciliKart() { var k = cmbKart.SelectedItem as KartOge; return k == null ? null : k.Nic; }

        void KartlariYukle(string secId)
        {
            yukleniyor = true;
            cmbKart.Items.Clear();
            cmbKart.Items.Add(new KartOge());
            int sec = 0;
            try
            {
                var kartlar = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel && n.Supports(NetworkInterfaceComponent.IPv4))
                    .OrderBy(n => n.OperationalStatus == OperationalStatus.Up ? 0 : 1).ThenBy(n => n.Name).ToList();
                foreach (var n in kartlar) { cmbKart.Items.Add(new KartOge { Nic = n }); if (n.Id == secId) sec = cmbKart.Items.Count - 1; }
            }
            catch { }
            cmbKart.SelectedIndex = sec;
            yukleniyor = false;
            KartBilgisi();
        }

        public string ArayuzAdi { get { return AgKarti.GstAdi(SeciliKart()); } }

        void KartBilgisi()
        {
            if (Demo) return;
            var n = SeciliKart();
            if (n == null) { lblKart.Text = Dil.T("Multicast'e Windows'un varsayılan kartından katılınır. Birden fazla ağ varsa kartı seçin.", "Multicast is joined on Windows' default card. Choose the card if there are several networks.", "Multicast über die Standardkarte von Windows. Bei mehreren Netzen die Karte wählen."); return; }
            string ip = "", mac = "";
            try
            {
                var a = n.GetIPProperties().UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork);
                ip = a == null ? Dil.T("adres yok", "no address", "keine Adresse") : a.Address + (a.IPv4Mask != null ? " / " + a.IPv4Mask : "");
                var b = n.GetPhysicalAddress().GetAddressBytes(); if (b.Length == 6) mac = string.Join(":", b.Select(x => x.ToString("X2")));
            }
            catch { }
            string ad = AgKarti.GstAdi(n);
            lblKart.Text = "IP: " + ip + (mac != "" ? "   ·   MAC: " + mac : "") + "   ·   multicast-iface: " + (ad ?? "?") +
                (n.OperationalStatus == OperationalStatus.Up ? "" : Dil.T("   ·   kablo takılı değil", "   ·   cable not connected", "   ·   Kabel nicht eingesteckt"));
        }

        void KartDegisti()
        {
            AyarlariKaydet();
            if (ptpIz != null || ptpHata != null) { PtpDurdur(); if (chkPtp.Checked) PtpBaslat(); }
            foreach (var k in kanallar) if (k.Durum == KanalKart.Mod.Oynuyor) k.YenidenBaslat();
        }

        // ---- GStreamer ve cihazlar ----
        void GstDurumu()
        {
            string yol = Gst.Launch;
            if (yol == null)
            {
                lblGst.ForeColor = Tema.Kirmizi;
                lblGst.Text = "✗ " + Dil.T("GStreamer bulunamadı", "GStreamer not found", "GStreamer nicht gefunden");
            }
            else
            {
                lblGst.ForeColor = Tema.Yesil;
                lblGst.Text = "✓ GStreamer";
                Ipucu.SetToolTip(lblGst, yol);
                new Thread(() => { var s = Gst.Surum(); try { BeginInvoke((Action)(() => { lblGst.Text = "✓ GStreamer " + s; lnkGst.Left = lblGst.Right + 6; })); } catch { } }) { IsBackground = true }.Start();
            }
            lnkGst.Visible = yol == null;
            lnkGst.Location = new Point(lblGst.Right + 6, 73);
        }

        public void GstYok() { GstDurumu(); }

        void GstAc()
        {
            using (var f = new GstForm(this)) f.ShowDialog(this);
            GstDurumu();
        }

        bool araniyor;
        public void CihazlariYenile()
        {
            HedefleriDoldur();
            if (araniyor || Gst.Bul("gst-device-monitor-1.0") == null) { SesleriDoldur(); return; }
            araniyor = true;
            AltDurum(Dil.T("Ses cihazları ve DeckLink aranıyor…", "Searching audio devices and DeckLink…", "Suche Audiogeräte und DeckLink…"));
            new Thread(() =>
            {
                var s = Cihazlar.Sesler();
                var d = Cihazlar.DeckLinkler();
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        araniyor = false; sesler = s; deckLinkler = d;
                        SesleriDoldur(); HedefleriDoldur();
                        AltDurum(string.Format(Dil.T("{0} ses cihazı, {1} DeckLink çıkışı, {2} monitör bulundu.", "{0} audio devices, {1} DeckLink outputs, {2} monitors found.", "{0} Audiogeräte, {1} DeckLink-Ausgänge, {2} Monitore gefunden."), s.Count, d.Count, Screen.AllScreens.Length));
                    }));
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        string bekleyenSes;
        Dictionary<int, string> bekleyenKanalSes = new Dictionary<int, string>();

        void SesleriDoldur()
        {
            yukleniyor = true;
            string onceki = cmbSes.SelectedItem is SesCihazi ? ((SesCihazi)cmbSes.SelectedItem).Ad : bekleyenSes;
            cmbSes.Items.Clear();
            cmbSes.Items.Add(Dil.T("Windows varsayılanı", "Windows default", "Windows-Standard"));
            int sec = 0;
            foreach (var c in sesler) { cmbSes.Items.Add(c); if (c.Ad == onceki) sec = cmbSes.Items.Count - 1; }
            cmbSes.SelectedIndex = sec;
            foreach (var k in kanallar)
            {
                k.SesleriDoldur(sesler);
                string b;
                if (bekleyenKanalSes.TryGetValue(k.No, out b) && (b == "*kapali" || sesler.Any(x => x.Ad == b))) k.SesSecimi = b;
            }
            yukleniyor = false;
        }

        void HedefleriDoldur()
        {
            var l = new List<Hedef>();
            var ekranlar = Screen.AllScreens;
            for (int i = 0; i < ekranlar.Length; i++)
                l.Add(new Hedef { Ekran = i, Ad = Dil.T("Monitör ", "Monitor ", "Monitor ") + (i + 1) + " (" + ekranlar[i].Bounds.Width + "×" + ekranlar[i].Bounds.Height + (ekranlar[i].Primary ? Dil.T(", ana", ", main", ", Haupt") : "") + ")" });
            foreach (var d in deckLinkler) l.Add(new Hedef { DeckLink = d.No, Ad = "DeckLink: " + d.Ad + " (#" + d.No + ")" });
            foreach (var k in kanallar) k.HedefleriDoldur(l);
        }

        // ---- Test vericisi ----
        public bool TestCalisiyor { get { try { return testSureci != null && !testSureci.HasExited; } catch { return false; } } }

        public void TestGonder(TestProfili p)
        {
            TestDurdur();
            TestHata = null;
            if (Gst.Launch == null) { GstAc(); return; }
            try
            {
                testSureci = Gst.Baslat(TestVerici.Argumanlar(p, ArayuzAdi), "-q", false, true);
                TestAdi = p.Ad;
                var s = testSureci;
                new Thread(() =>
                {
                    try { string l; while ((l = s.StandardError.ReadLine()) != null) { var h = Boru.Hata(l); if (h != null && TestHata == null) TestHata = Boru.Acikla(h); } } catch { }
                }) { IsBackground = true }.Start();
                AltDurum(Dil.T("Test vericisi gönderiyor: ", "Test transmitter sending: ", "Testsender sendet: ") + p.Ad);
            }
            catch (Exception ex) { TestHata = ex.Message; }
        }

        public void TestDurdur() { var p = testSureci; testSureci = null; Gst.Durdur(p); }

        // ---- NMOS ----
        public void NmosAc(KanalKart k)
        {
            string adres = nmosAdres;
            if (string.IsNullOrEmpty(adres))
            {
                var ip = AgKarti.Ipv4(SeciliKart());
                var p = (ip ?? "192.168.10.1").Split('.');
                adres = "http://" + p[0] + "." + p[1] + "." + p[2] + ".10:8080";
            }
            using (var f = new NmosForm(adres, k.No + 1))
            {
                var r = f.ShowDialog(this);
                if (!string.IsNullOrEmpty(f.Adres)) { nmosAdres = f.Adres; AyarlariKaydet(); }
                if (r == DialogResult.OK && f.Sdp != null) k.SdpYukle(f.Sdp, true);
            }
        }

        // ---- Hepsi ----
        void HepsiniDurdur()
        {
            TestDurdur();
            foreach (var k in kanallar)
            {
                if (k.Harici != null && !k.Harici.IsDisposed) k.Harici.Close();
                k.Durdur();
            }
            AltDurum(Dil.T("Bütün kanallar durduruldu.", "All channels stopped.", "Alle Kanäle gestoppt."));
        }

        void YenidenAc()
        {
            var c = new Dictionary<int, bool>();
            foreach (var k in kanallar) if (k.Durum == KanalKart.Mod.Oynuyor || k.Durum == KanalKart.Mod.Test) c[k.No] = k.Durum == KanalKart.Mod.Test;
            Program.Calisanlar = c.Count > 0 ? c : null;
            AyarlariKaydet();
            Program.Yeniden = true;
            Program.SonBuyuk = WindowState == FormWindowState.Maximized;
            Program.SonKonum = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            BeginInvoke((Action)Close);
        }

        // ---- Saatin yanı ----
        CheckBox chkTepsi, chkBaslat, chkSaat;
        NotifyIcon tepsi;
        bool cikiliyor;

        // Yalnız kullanıcının çarpısı küçültür: güncelleme, Windows'un kapanması ve dil / tema yenilemesi kapatır
        internal static bool TepsiyeGider(CloseReason neden, bool secili, bool yeniliyor, bool cikis) { return secili && neden == CloseReason.UserClosing && !yeniliyor && !cikis; }

        void TepsiyeKucult()
        {
            Hide();
            if (tepsi != null) return;
            var menu = new ContextMenuStrip();
            menu.Items.Add(Dil.T("Programı aç", "Open", "Öffnen"), null, (o, e) => AnaGoster());
            menu.Items.Add(Dil.T("Çıkış", "Exit", "Beenden"), null, (o, e) => { cikiliyor = true; Close(); });
            tepsi = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = Baslik, ContextMenuStrip = menu, Visible = true };
            tepsi.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) AnaGoster(); };
        }

        void TepsiKaldir()
        {
            if (tepsi == null) return;
            tepsi.Visible = false; tepsi.Dispose(); tepsi = null;
        }

        void AnaGoster()
        {
            Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate(); TepsiKaldir();
        }

        void Kapaniyor(object sender, FormClosingEventArgs e)
        {
            if (Demo) return;
            AyarlariKaydet();
            if (TepsiyeGider(e.CloseReason, chkTepsi.Checked, Program.Yeniden, cikiliyor)) { e.Cancel = true; TepsiyeKucult(); return; }
            TepsiKaldir();
            TestDurdur();
            PtpDurdur();
            foreach (var k in kanallar) { if (k.Harici != null && !k.Harici.IsDisposed) k.Harici.Close(); k.Durdur(); }
            zamanlayici.Stop();
        }

        public void AltDurum(string s) { if (lblAltDurum != null) lblAltDurum.Text = s; }

        // ---- Ayar dosyası ----
        void AyarlariYukle()
        {
            var a = new Dictionary<string, string>();
            try
            {
                if (File.Exists(AyarDosyasi))
                    foreach (var s in File.ReadAllLines(AyarDosyasi, Encoding.UTF8))
                    {
                        var p = s.Split(new[] { '|' }, 3);
                        if (p.Length == 3 && p[0] == "N") a[p[1]] = p[2];
                    }
            }
            catch { }
            Func<string, string, string> al = (k, d) => { string v; return a.TryGetValue(k, out v) ? v : d; };
            yukleniyor = true;
            KartlariYukle(al("kart", ""));
            int dz; if (int.TryParse(al("duzen", "2"), out dz) && dz >= 0 && dz <= 2) cmbDuzen.SelectedIndex = dz;
            bekleyenSes = al("ses", "");
            nmosAdres = al("nmos", "");
            chkPtp.Checked = al("ptp", "1") == "1";
            chkTepsi.Checked = al("tepsi", "0") == "1";
            chkSaat.Checked = al("acilis", "0") == "1";
            foreach (var k in kanallar)
            {
                string sdp = al("sdp" + k.No, "");
                if (sdp != "") try { k.SdpYukle(Encoding.UTF8.GetString(Convert.FromBase64String(sdp)), false); } catch { }
                int ak; if (int.TryParse(al("akis" + k.No, "0"), out ak)) { k.AkisNo = ak; if (ak < k.cmbAkis.Items.Count) k.cmbAkis.SelectedIndex = ak; }
                bekleyenKanalSes[k.No] = al("kses" + k.No, "");
            }
            if (Program.SonKonum.HasValue) { StartPosition = FormStartPosition.Manual; Bounds = Program.SonKonum.Value; }
            else
            {
                var p = al("pencere", "").Split(',');
                int x, y, w, h;
                if (p.Length == 4 && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) && int.TryParse(p[2], out w) && int.TryParse(p[3], out h) && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(x, y, w, h))))
                { StartPosition = FormStartPosition.Manual; Bounds = new Rectangle(x, y, Math.Max(w, MinimumSize.Width), Math.Max(h, MinimumSize.Height)); }
            }
            if (Program.SonBuyuk || al("buyuk", "0") == "1") WindowState = FormWindowState.Maximized;
            Program.SonKonum = null; Program.SonBuyuk = false;
            yukleniyor = false;
        }

        public void AyarlariKaydet()
        {
            if (Demo || yukleniyor || kanallar.Count < 4) return;
            try
            {
                var l = new List<string>
                {
                    "AYAR|dil|" + Dil.Kodlar[Dil.K], Tema.AyarSatiri(),
                    "N|kart|" + SeciliKartId(),
                    "N|ses|" + (cmbSes.SelectedItem is SesCihazi ? ((SesCihazi)cmbSes.SelectedItem).Ad : (bekleyenSes ?? "")),
                    "N|duzen|" + cmbDuzen.SelectedIndex, "N|tepsi|" + (chkTepsi.Checked ? "1" : "0"), "N|acilis|" + (chkSaat.Checked ? "1" : "0"), "N|nmos|" + nmosAdres, "N|ptp|" + (chkPtp.Checked ? "1" : "0")
                };
                var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                l.Add("N|pencere|" + r.X + "," + r.Y + "," + r.Width + "," + r.Height);
                l.Add("N|buyuk|" + (WindowState == FormWindowState.Maximized ? "1" : "0"));
                foreach (var k in kanallar)
                {
                    if (k.SdpMetni != null) l.Add("N|sdp" + k.No + "|" + Convert.ToBase64String(Encoding.UTF8.GetBytes(k.SdpMetni)));
                    l.Add("N|akis" + k.No + "|" + k.AkisNo);
                    string ks = k.cmbSes.Items.Count > 0 ? k.SesSecimi : null;
                    string b; if (ks == null || (ks == "" && bekleyenKanalSes.TryGetValue(k.No, out b) && b != "" && sesler.Count == 0)) bekleyenKanalSes.TryGetValue(k.No, out ks);
                    l.Add("N|kses" + k.No + "|" + (ks ?? ""));
                }
                Directory.CreateDirectory(Path.GetDirectoryName(AyarDosyasi));
                File.WriteAllLines(AyarDosyasi, l, Encoding.UTF8);
            }
            catch { }
        }

        // ---- Profil (.json) ----
        void ProfilKaydet()
        {
            using (var d = new SaveFileDialog { Filter = Dil.T("Profil", "Profile", "Profil") + " (*.json)|*.json", FileName = "st2110_monitor_profil.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var veri = new Dictionary<string, object>
                {
                    { "program", "Technoscope ST 2110 Monitor" }, { "surum", Assembly.GetExecutingAssembly().GetName().Version.ToString(2) },
                    { "duzen", cmbDuzen.SelectedIndex }, { "nmos", nmosAdres },
                    { "kanallar", kanallar.Select(k => new Dictionary<string, object> { { "sdp", k.SdpMetni }, { "solo", k.Solo }, { "ses", k.SesSecimi }, { "akis", k.AkisNo } }).ToArray() }
                };
                try
                {
                    File.WriteAllText(d.FileName, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(veri), new UTF8Encoding(false));
                    AltDurum(Dil.T("Profil kaydedildi: ", "Profile saved: ", "Profil gespeichert: ") + d.FileName);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void ProfilAc()
        {
            using (var d = new OpenFileDialog { Filter = Dil.T("Profil", "Profile", "Profil") + " (*.json)|*.json|" + Dil.T("Tüm dosyalar", "All files", "Alle Dateien") + " (*.*)|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var v = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(d.FileName)) as Dictionary<string, object>;
                    if (v == null) throw new Exception(Dil.T("Geçersiz profil dosyası.", "Invalid profile file.", "Ungültige Profildatei."));
                    object o;
                    if (v.TryGetValue("duzen", out o) && o is int && (int)o >= 0 && (int)o <= 2) cmbDuzen.SelectedIndex = (int)o;
                    if (v.TryGetValue("nmos", out o) && o is string) nmosAdres = (string)o;
                    var l = v.TryGetValue("kanallar", out o) ? o as object[] : null;
                    HepsiniDurdur();
                    for (int i = 0; l != null && i < l.Length && i < kanallar.Count; i++)
                    {
                        var kd = l[i] as Dictionary<string, object>;
                        if (kd == null) continue;
                        var k = kanallar[i];
                        k.SoloAyarla(kd.TryGetValue("solo", out o) && o is bool && (bool)o);
                        if (kd.TryGetValue("ses", out o) && o is string) k.SesSecimi = (string)o;
                        if (kd.TryGetValue("akis", out o) && o is int) k.AkisNo = (int)o;
                        if (kd.TryGetValue("sdp", out o) && o is string && (string)o != "") k.SdpYukle((string)o, k.Visible);
                    }
                    AyarlariKaydet();
                    AltDurum(Dil.T("Profil açıldı: ", "Profile opened: ", "Profil geöffnet: ") + d.FileName);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        // ---- Ekran görüntüsü için örnek veri ----
        void DemoDoldur()
        {
            cmbKart.Items.Clear(); cmbKart.Items.Add("Ethernet 2   (" + Dil.T("Kablolu, bağlı, 10 Gbit/s", "Wired, connected, 10 Gbit/s", "Kabel, verbunden, 10 Gbit/s") + ")  ·  192.168.10.50"); cmbKart.SelectedIndex = 0;
            lblKart.Text = "IP: 192.168.10.50 / 255.255.255.0   ·   MAC: 00:1B:21:3A:4C:5D   ·   multicast-iface: ethernet_32769";
            cmbSes.Items.Clear(); cmbSes.Items.Add("Dante Virtual Soundcard (DVS)"); cmbSes.SelectedIndex = 0;
            lblGst.ForeColor = Tema.Yesil; lblGst.Text = "✓ GStreamer 1.24.12";
            var ses = new List<SesCihazi> { new SesCihazi { Ad = Dil.T("Hoparlör (Realtek Audio)", "Speakers (Realtek Audio)", "Lautsprecher (Realtek Audio)") }, new SesCihazi { Ad = "Dante Virtual Soundcard (DVS)" } };
            var hedef = new List<Hedef> { new Hedef { Ekran = 0, Ad = Dil.T("Monitör 1 (1920×1080, ana)", "Monitor 1 (1920×1080, main)", "Monitor 1 (1920×1080, Haupt)") }, new Hedef { Ekran = 1, Ad = Dil.T("Monitör 2 (3840×2160)", "Monitor 2 (3840×2160)", "Monitor 2 (3840×2160)") }, new Hedef { DeckLink = 0, Ad = "DeckLink: DeckLink Mini Monitor 4K (#0)" } };
            string[] oturum = { "CAM 1 · Studio A", "CAM 2 · Studio A", "GFX · Graphics", "PGM · Program" };
            for (int i = 0; i < 4; i++)
            {
                var k = kanallar[i];
                k.SesleriDoldur(ses); k.HedefleriDoldur(hedef);
                string sdp = "v=0\ns=" + oturum[i] + "\nt=0 0\nm=video " + (5000 + i * 10) + " RTP/AVP 96\nc=IN IP4 239.10." + (i + 1) + ".1/32\na=fmtp:96 sampling=YCbCr-4:2:2; width=1920; height=1080; depth=10; exactframerate=" + (i == 2 ? "25" : "50") + "\n" +
                             "m=audio " + (5002 + i * 10) + " RTP/AVP 97\nc=IN IP4 239.20." + (i + 1) + ".1/32\na=rtpmap:97 L24/48000/" + (i == 3 ? 8 : 2) + "\n" +
                             (i == 3 ? "m=audio 5034 RTP/AVP 98\nc=IN IP4 239.20.4.2/32\na=rtpmap:98 L24/48000/2\n" : "");
                double[] vu = i == 3 ? new[] { -12.0, -14, -20, -22, -30, -31, -60, -60 } : i == 2 ? new[] { -24.0, -26 } : new[] { -16.0 - i * 3, -18.0 - i * 2 };
                k.Demo(Testler.OrnekKare(i, 640, 360), oturum[i], sdp, vu, i == 3, i == 2 ? 25 : 25);
            }
            kanallar[3].cmbSes.SelectedIndex = 0;
            kanallar[1].cmbGoruntu.SelectedIndex = 2;
            kanallar[3].cmbGoruntu.SelectedIndex = 3;
            Sec(3);
            PtpDemo();
            AltDurum(Dil.T("Solo: kanal 4", "Solo: channel 4", "Solo: Kanal 4"));
        }

        // ---- PTP ----
        public Izleyici PtpIzleyici { get { return ptpIz; } }
        public double PtpSure { get { return (DateTime.UtcNow - ptpBasladi).TotalSeconds; } }
        public List<string> PtpOlaylari { get { return ptpOlaylar; } }
        public string PtpDurumYazi { get { return lblPtp.Text; } }
        public void PtpTemizle() { if (ptpIz != null) ptpIz.Temizle(); ptpOlaylar.Clear(); ptpBasladi = DateTime.UtcNow; PtpTik(); }

        void PtpOlay(string s)
        {
            ptpOlaylar.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + s);
            if (ptpOlaylar.Count > 500) ptpOlaylar.RemoveRange(0, ptpOlaylar.Count - 500);
        }

        void PtpBaslat()
        {
            PtpDurdur();
            ptpHata = null;
            var n = SeciliKart();
            IPAddress kart = null;
            var ip = AgKarti.Ipv4(n);
            if (n != null && ip != null) kart = IPAddress.Parse(ip);
            var iz = new Izleyici { Kart = kart, Paylas = true };
            try { iz.Baslat(); }
            catch (Exception ex)
            {
                ptpHata = Dil.T("PTP portu (UDP 319/320) açılamadı", "Could not open the PTP ports (UDP 319/320)", "PTP-Ports (UDP 319/320) nicht verfügbar") + " (" + ex.Message + ")";
                PtpOlay(ptpHata);
                new Thread(() =>
                {
                    string sahip = PortBilgi.Sahipler(319);
                    if (sahip == "") return;
                    try { BeginInvoke((Action)(() => { if (ptpHata != null) { ptpHata += " · " + Dil.T("kullanan: ", "used by: ", "belegt von: ") + sahip; PtpTik(); } })); } catch { }
                }) { IsBackground = true }.Start();
                PtpTik();
                return;
            }
            ptpIz = iz;
            ptpBasladi = ptpSonTik = DateTime.UtcNow;
            PtpOlay(Dil.T("PTP dinleniyor: ", "Listening for PTP: ", "PTP wird mitgehört: ") + (ip ?? Dil.T("varsayılan kart", "default card", "Standardkarte")) + " · 224.0.1.129 · UDP 319/320");
            PtpTik();
        }

        void PtpDurdur()
        {
            var iz = ptpIz; ptpIz = null;
            if (iz != null) { iz.Durdur(); PtpOlay(Dil.T("PTP dinleme durdu.", "PTP listening stopped.", "PTP-Mithören gestoppt.")); }
            ptpHata = null;
            if (lblPtp != null && !chkPtp.Checked) PtpTik();
        }

        void PtpTik()
        {
            if (Demo) return;
            if (!chkPtp.Checked) { PtpGoster(Dil.T("PTP izlenmiyor.", "PTP is not monitored.", "PTP wird nicht überwacht."), -1); return; }
            if (ptpHata != null) { PtpGoster("✖ " + ptpHata, 2); return; }
            var iz = ptpIz;
            if (iz == null) return;
            var simdi = DateTime.UtcNow;
            iz.Hizlar((simdi - ptpSonTik).TotalSeconds);
            ptpSonTik = simdi;
            string o;
            while (iz.Olaylar.TryDequeue(out o)) { PtpOlay(o); AltDurum("PTP: " + o); }
            PtpGuncelle(iz, Zaman.Simdi(), PtpSure);
        }

        void PtpGuncelle(Izleyici iz, DateTime zs, double sure)
        {
            var liste = iz.Kopya();
            int sv;
            string y = PtpSerit.Yazi(Degerlendirme.Ozetler(liste, zs), Degerlendirme.Uyarilar(liste, zs, iz.Toplam, sure), out sv);
            if (y == "") y = sure < 8 ? Dil.T("PTP dinleniyor…", "Listening for PTP…", "PTP wird mitgehört…") : Dil.T("PTP: sadece istemciler var, master görünmüyor.", "PTP: only clients, no master visible.", "PTP: nur Clients, kein Master sichtbar.");
            PtpGoster(y, sv);
        }

        void PtpGoster(string yazi, int seviye)
        {
            lblPtp.Text = yazi;
            lblPtp.ForeColor = seviye == 2 ? Tema.Kirmizi : seviye == 1 ? Tema.Turuncu : seviye == 0 ? Tema.Yesil : Tema.Ikincil;
            Ipucu.SetToolTip(lblPtp, yazi + "\n" + Dil.T("Ayrıntı için tıklayın.", "Click for details.", "Für Details klicken."));
        }

        void PtpAyrinti()
        {
            if (ptpForm != null && !ptpForm.IsDisposed) { if (ptpForm.WindowState == FormWindowState.Minimized) ptpForm.WindowState = FormWindowState.Normal; ptpForm.Activate(); return; }
            ptpForm = new PtpForm(this) { StartPosition = FormStartPosition.CenterScreen };
            ptpForm.Show(this);
        }

        // Ekran görüntüsü için örnek PTP verisi (ST 2059-2, Meinberg grandmaster, 5 istemci)
        void PtpDemo()
        {
            var t = Zaman.Simdi();
            var iz = new Izleyici();
            Func<string, byte[]> hex = s => Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(i * 2, 2), 16)).ToArray();
            Action<byte[], string, double> ver = (b, ip, ms) => iz.Isle(b, b.Length, new IPEndPoint(IPAddress.Parse(ip), 320), t.AddMilliseconds(ms));
            var gm = hex("EC4670FFFE0A1B2C");
            for (int k = 0; k < 8; k++) { ver(Ptp.AnnounceYap(127, gm, k, -2, 100, 6, 0x21, 0x4E5D, 128, 37, 0x20), "192.168.10.2", k * 250); ver(Ptp.SyncYap(127, gm, k, -3), "192.168.10.2", k * 125); }
            foreach (var c in new[] { "0090F9FFFE2201AA", "0090F9FFFE2201AB", "001DC1FFFE5A6B7C", "70B3D5FFFE0C0C01", "001B21FFFE3A4C5E" })
                ver(Ptp.Baslik(Ptp.DelayReq, 44, 127, false, hex(c), 1, 1, 0x7F, 0), "192.168.10." + (40 + c[15] % 10), 500);
            foreach (var s in iz.Kopya()) { if (s.Master) { s.SyncHiz = 8; s.AnnounceHiz = 4; s.JitterMs = 0.21; } else s.DelayHiz = 8; }
            PtpGuncelle(iz, t.AddSeconds(2), 60);
        }

        public void CizimeHazirla() { ActiveControl = cmbDuzen; Refresh(); Application.DoEvents(); }

        // ================= Sosyal medya ve iletişim =================
        internal static void Ac(string adres)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + adres + "\"") { UseShellExecute = true }); }
            catch
            {
                try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); } catch { }
            }
        }

        static Bitmap Simge(int tur)
        {
            int s = 26;
            var b = new Bitmap(s, s);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                if (tur == 0)
                {
                    using (var yol = Yuvarlak(new Rectangle(1, 5, s - 2, s - 10), 6)) g.FillPath(new SolidBrush(Color.FromArgb(255, 0, 0)), yol);
                    g.FillPolygon(Brushes.White, new[] { new PointF(10.5f, 9), new PointF(10.5f, 17), new PointF(17.5f, 13) });
                }
                else if (tur == 1)
                {
                    using (var yol = Yuvarlak(new Rectangle(1, 1, s - 2, s - 2), 7))
                    using (var fr = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, s), new Point(s, 0), Color.FromArgb(254, 218, 117), Color.FromArgb(150, 47, 191)))
                    {
                        fr.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(254, 218, 117), Color.FromArgb(250, 126, 30), Color.FromArgb(214, 41, 118), Color.FromArgb(150, 47, 191) },
                            Positions = new[] { 0f, 0.3f, 0.6f, 1f }
                        };
                        g.FillPath(fr, yol);
                    }
                    using (var pen = new Pen(Color.White, 2f))
                    {
                        using (var yol = Yuvarlak(new Rectangle(6, 6, 14, 14), 4)) g.DrawPath(pen, yol);
                        g.DrawEllipse(pen, 9.5f, 9.5f, 7, 7);
                    }
                    g.FillEllipse(Brushes.White, 16.5f, 7.5f, 2.2f, 2.2f);
                }
                else
                {
                    g.FillEllipse(new SolidBrush(Color.FromArgb(24, 119, 242)), 1, 1, s - 2, s - 2);
                    using (var f = new Font("Arial", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.DrawString("f", f, Brushes.White, new RectangleF(1, 3, s, s), sf);
                    }
                }
            }
            return b;
        }

        static System.Drawing.Drawing2D.GraphicsPath Yuvarlak(Rectangle r, int y)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            int d = y * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }


        void SosyalEkle(Panel header, int x0)
        {
            var ipucu = new ToolTip();
            var liste = new[]
            {
                new { Tur = 0, Adres = YouTubeAdres, Yazi = Dil.T("YouTube'da abone ol", "Subscribe on YouTube", "Auf YouTube abonnieren") },
                new { Tur = 1, Adres = InstagramAdres, Yazi = Dil.T("Instagram'da takip et", "Follow on Instagram", "Auf Instagram folgen") },
                new { Tur = 2, Adres = FacebookAdres, Yazi = Dil.T("Facebook'ta takip et", "Follow on Facebook", "Auf Facebook folgen") },
            };
            int x = x0;
            foreach (var s in liste)
            {
                var pb = new PictureBox { Image = Simge(s.Tur), Location = new Point(x, 44), Size = new Size(26, 26), Cursor = Cursors.Hand, BackColor = Koyu };
                string adres = s.Adres;
                pb.Click += (o, e) => Ac(adres);
                ipucu.SetToolTip(pb, s.Yazi);
                pb.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                header.Controls.Add(pb);
                x += 34;
            }
            var lnkMail = new LinkLabel { Text = Dil.T("İletişim", "Contact", "Kontakt"), AutoSize = true, Location = new Point(x0, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkMail.LinkClicked += (o, e) => MailAc();
            ipucu.SetToolTip(lnkMail, MailAdres);
            header.Controls.Add(lnkMail);
            var lnkGit = new LinkLabel { Text = "GitHub", AutoSize = true, Location = new Point(x0 + 54, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkGit.LinkClicked += (o, e) => Ac(GitHubAdres);
            ipucu.SetToolTip(lnkGit, Dil.T("Yeni sürümler", "New versions", "Neue Versionen"));
            header.Controls.Add(lnkGit);
            lnkGit.Left = lnkMail.Right + 4;
            lnkMail.Anchor = lnkGit.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            // Diğer programlardaki gibi: İletişim'in solunda aynı biçimde bağlantı
            var lnkGuncelle = new LinkLabel { Text = Dil.T("Güncellemeleri denetle", "Check for updates", "Nach Updates suchen"), AutoSize = true, Location = new Point(x0, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkGuncelle.LinkClicked += (o, e) => Guncelleme.Denetle(this, lnkGuncelle, Baslik);
            header.Controls.Add(lnkGuncelle);
            lnkGuncelle.Left = x0 - lnkGuncelle.PreferredWidth - 14;
            lnkGuncelle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }

        void MailAc()
        {
            string surum = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            string konu = Dil.T("Technoscope ST 2110 Monitor – Soru / Öneri", "Technoscope ST 2110 Monitor – Question / Feedback", "Technoscope ST 2110 Monitor – Frage / Feedback");
            string govde = Dil.T("Merhaba,\n\n\n\n", "Hello,\n\n\n\n", "Hallo,\n\n\n\n") +
                           "---\n" + Dil.T("Program sürümü: ", "Program version: ", "Programmversion: ") + surum +
                           "\nWindows: " + Environment.OSVersion.Version;
            try { Clipboard.SetText(MailAdres); } catch { }
            Ac("mailto:" + MailAdres + "?subject=" + Uri.EscapeDataString(konu) + "&body=" + Uri.EscapeDataString(govde.Replace("\n", "\r\n")));
            lblAltDurum.Text = Dil.T("Mail adresi kopyalandı: ", "Email address copied: ", "E-Mail-Adresse kopiert: ") + MailAdres;
        }
    }

    // ================= Testler ve ekran görüntüleri =================
    static class Testler
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string satir, out int sayi);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        static string[] Bol(string satir)
        {
            int n;
            var p = CommandLineToArgvW("x.exe " + satir, out n);
            var l = new string[n - 1];
            for (int i = 1; i < n; i++) l[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, i * IntPtr.Size));
            LocalFree(p);
            return l;
        }

        static bool Windows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        // Derleme sırasında çalışan otomatik test (GStreamer gerekmez)
        public static int KendiniSina(string dosya)
        {
            var sb = new StringBuilder(); bool ok = true;
            Action<bool, string> kontrol = (sart, ad) => { sb.AppendLine((sart ? "OK   " : "HATA ") + ad); if (!sart) ok = false; };
            try
            {
                // Masaüstü kısayolu
                if (Windows)
                {
                    string kl = Path.Combine(Path.GetTempPath(), "kısayol-ş-" + Guid.NewGuid().ToString("N")), lnk = Path.Combine(kl, "deneme.lnk");
                    Directory.CreateDirectory(kl);
                    try
                    {
                        string e1 = Path.Combine(kl, "program_v1.exe"), e2 = Path.Combine(kl, "program_v2.exe"), e3 = Path.Combine(kl, "baska.exe");
                        foreach (var x in new[] { e1, e2, e3 }) File.WriteAllText(x, "x");
                        Func<string, string> ad = l => Path.GetFileName(Kisayol.Hedef(l));
                        Kisayol.Yaz(lnk, e1);
                        kontrol(File.Exists(lnk) && ad(lnk) == "program_v1.exe", "Kısayol: oluşturma");
                        Kisayol.Tasi(lnk, Kisayol.Hedef(lnk), e2);
                        kontrol(ad(lnk) == "program_v2.exe", "Kısayol: güncellemeden sonra yeni exe");
                        Kisayol.Tasi(lnk, e1, e3);
                        kontrol(ad(lnk) == "program_v2.exe", "Kısayol: başka programı gösterene dokunulmaz");
                        string yeniLnk = Path.Combine(kl, "yeni.lnk"), st = Path.Combine(kl, "Technoscope_ST2110_Monitor_v1.2.exe");
                        File.WriteAllText(st, "x");
                        Kisayol.AdiniYenile(lnk, yeniLnk, e1);
                        kontrol(File.Exists(lnk) && !File.Exists(yeniLnk), "Kısayol: başka programın kısayolu silinmez");
                        Kisayol.Yaz(lnk, st);
                        Kisayol.AdiniYenile(lnk, yeniLnk, e1);
                        kontrol(!File.Exists(lnk) && ad(yeniLnk) == "program_v1.exe", "Kısayol: eski adlının yerine yenisi");
                    }
                    finally { try { Directory.Delete(kl, true); } catch { } }
                }
                // Tek kopya (kilit iş parçacığına aittir: ikinci kopya başka iş parçacığında denenir)
                if (Windows)
                {
                    string ad = "TechnoscopeSt2110Monitor.deneme";
                    Func<bool, bool> ikinci = goster => { bool aldi = true; var t = new Thread(() => aldi = TekKopya.Al(ad, 0, goster)); t.Start(); t.Join(); return aldi; };
                    bool ilk = TekKopya.Al(ad, 0, true);
                    bool sessiz = !ikinci(false) && !TekKopya.Goster.WaitOne(0);
                    bool cagirdi = !ikinci(true) && TekKopya.Goster.WaitOne(1000);
                    TekKopya.Birak();
                    kontrol(ilk && cagirdi, "Tek kopya: ikinci açılış açık pencereyi çağırır");
                    kontrol(sessiz, "Tek kopya: Windows açılışında pencere öne getirilmez");
                }
                // Saatin yanı ve kısa ad
                kontrol(AnaForm.Baslik == "ST 2110" && Path.GetFileName(Kisayol.Yol) == "ST 2110.lnk", "Kısa ad: ST 2110");
                kontrol(AnaForm.TepsiyeGider(CloseReason.UserClosing, true, false, false) && !AnaForm.TepsiyeGider(CloseReason.UserClosing, false, false, false)
                    && !AnaForm.TepsiyeGider(CloseReason.ApplicationExitCall, true, false, false) && !AnaForm.TepsiyeGider(CloseReason.WindowsShutDown, true, false, false)
                    && !AnaForm.TepsiyeGider(CloseReason.UserClosing, true, true, false) && !AnaForm.TepsiyeGider(CloseReason.UserClosing, true, false, true), "Saatin yanı: yalnız çarpı küçültür");
                if (Windows)
                {
                    string eskiAd = WindowsBaslat.Ad;
                    WindowsBaslat.Ad = "Technoscope ST 2110 Monitor deneme";
                    try
                    {
                        WindowsBaslat.Ayarla(true); bool acik = WindowsBaslat.Acik; WindowsBaslat.Ayarla(false);
                        kontrol(acik && !WindowsBaslat.Acik, "Windows ile başlat açılıp kapanır");
                    }
                    finally { WindowsBaslat.Ad = eskiAd; }
                }
                // SDP
                var b = Sdp.Coz(TestVerici.Profiller[3].Sdp);
                kontrol(b.Video != null && b.Video.Genislik == 1920 && b.Video.Yukseklik == 1080 && b.Video.Fps == "50" && b.Video.Ip == "239.100.1.1" && b.Video.Port == 5000 && b.Video.Pt == 96 && b.Video.Derinlik == "8", "SDP: video 1080p50");
                kontrol(b.Sesler.Count == 2 && b.Sesler[0].Ip == "239.100.2.1" && b.Sesler[0].Port == 5002 && b.Sesler[0].Pt == 97 && b.Sesler[1].Ip == "239.100.2.2" && b.Sesler[1].Port == 5004 && b.Sesler[1].Pt == 98, "SDP: iki ses akışı ayrı ayrı");
                kontrol(b.Sesler[0].Kodlama == "L24" && b.Sesler[0].Hiz == 48000 && b.Sesler[0].Kanal == 2, "SDP: L24/48000/2");
                var b2 = Sdp.Coz("v=0\r\ns=Oturum\r\nc=IN IP4 239.1.1.1/32\r\nt=0 0\r\nm=video 6000 RTP/AVP 112\r\na=fmtp:112 sampling=YCbCr-4:2:2; width=1280; height=720; depth=10; exactframerate=60000/1001\r\nm=audio 6002 RTP/AVP 100\r\na=rtpmap:100 L24/48000/8\r\nm=audio 6004 RTP/AVP 101\r\nc=IN IP4 239.1.1.9/32\r\na=rtpmap:101 L16/48000\r\n");
                kontrol(b2.Video != null && b2.Video.Ip == "239.1.1.1" && b2.Video.Pt == 112 && b2.Video.Genislik == 1280 && b2.Video.Bit10 && Math.Abs(b2.Video.FpsSayi - 59.94) < 0.01 && b2.Video.FpsYazi == "59.94", "SDP: oturum düzeyi c=, 59.94, CRLF");
                kontrol(b2.Sesler.Count == 2 && b2.Sesler[0].Ip == "239.1.1.1" && b2.Sesler[0].Kanal == 8 && b2.Sesler[1].Ip == "239.1.1.9" && b2.Sesler[1].Kodlama == "L16" && b2.Sesler[1].Kanal == 1, "SDP: 8 kanal, L16, akış düzeyi c=");
                kontrol(b2.Oturum == "Oturum", "SDP: oturum adı");
                var b3 = Sdp.Coz("v=0\nm=audio 5000 RTP/AVP 97\nc=IN IP4 239.0.0.1/32\na=rtpmap:97 AM824/48000/2\n");
                kontrol(b3.Sesler.Count == 1 && !Boru.SesDesteklenir(b3.Sesler[0]), "SDP: AM824 desteklenmiyor olarak işaretlenir");
                kontrol(Sdp.Coz(Sdp.Ornek(3)).Video.Ip == "239.100.1.3", "Örnek SDP çözülür");
                kontrol(Math.Abs(Sdp.Coz(TestVerici.Profiller[1].Sdp).Video.Mbps - 387) < 10, "Bant genişliği: 720p25 8 bit ≈ 387 Mbit/s");

                // Boru hatları
                var v = Boru.Video(b.Video, "ethernet_32769", new Size(640, 360), -1);
                string vs = string.Join(" ", v);
                kontrol(vs.StartsWith("udpsrc address=239.100.1.1 port=5000 auto-multicast=true") && v.Contains("multicast-iface=ethernet_32769"), "Video: udpsrc ve multicast-iface");
                kontrol(v.Contains("caps=application/x-rtp,media=(string)video,clock-rate=(int)90000,encoding-name=(string)RAW,sampling=(string)YCbCr-4:2:2,depth=(string)8,width=(string)1920,height=(string)1080,payload=(int)96"), "Video: RTP caps");
                kontrol(vs.Contains("rtpvrawdepay") && vs.Contains("video/x-raw,format=BGR,width=640,height=360") && vs.EndsWith("fdsink fd=1 sync=false") && !vs.Contains("decklink"), "Video: önizleme kolu");
                kontrol(!Boru.Video(b.Video, null, new Size(640, 360), -1).Any(x => x.StartsWith("multicast-iface")), "Video: kart seçilmezse multicast-iface yok");
                var vd = string.Join(" ", Boru.Video(b.Video, null, new Size(640, 360), 1));
                kontrol(vd.Contains("tee name=ayir") && vd.Contains("decklinkvideosink device-number=1 mode=auto") && vd.IndexOf("decklink") < vd.IndexOf("fdsink"), "Video: DeckLink tee kolu");
                kontrol(Boru.OnizlemeBoyutu(1920, 1080, 640) == new Size(640, 360) && Boru.OnizlemeBoyutu(720, 576, 640) == new Size(640, 512) && Boru.OnizlemeBoyutu(3840, 2160, 1280) == new Size(1280, 720), "Önizleme boyutu en-boy oranını korur");
                var a = string.Join(" ", Boru.Ses(b.Sesler[1], null, null, null));
                kontrol(a.Contains("port=5004") && a.Contains("rtpL24depay ! audioconvert ! level") && a.Contains("audioresample ! autoaudiosink"), "Ses: L24 → audioconvert → level → varsayılan çıkış");
                var a2 = Boru.Ses(b.Sesler[0], null, "wasapi2sink", "{0.0.0.00000000}.{a1b2}");
                kontrol(a2.Contains("wasapi2sink") && a2.Contains("device=\"{0.0.0.00000000}.{a1b2}\""), "Ses: cihaz kimliği ile wasapi2sink");
                kontrol(string.Join(" ", Boru.Ses(b.Sesler[0], null, "", null)).EndsWith("fakesink sync=false"), "Ses: kapalıyken sadece VU (fakesink)");
                kontrol(string.Join(" ", Boru.Ses(b2.Sesler[1], null, null, null)).Contains("rtpL16depay"), "Ses: L16");
                kontrol(string.Join(" ", TestVerici.Argumanlar(TestVerici.Profiller[2], "eth9")).Split(new[] { "multicast-iface=eth9" }, StringSplitOptions.None).Length == 4, "Test vericisi: her udpsink'e multicast-iface");

                // Seviye ve hata satırları
                var s1 = Boru.Seviyeler("Got message #12 from element \"level0\" (element): level, endtime=(guint64)50000000, timestamp=(guint64)0, stream-time=(guint64)0, running-time=(guint64)0, duration=(guint64)50000000, rms=(double)< -20.5, -18.25 >, peak=(double)< -12, -10 >, decay=(double)< -12, -10 >;");
                kontrol(s1 != null && s1.Length == 2 && Math.Abs(s1[0] + 20.5) < 0.001 && Math.Abs(s1[1] + 18.25) < 0.001, "level: rms < >");
                var s2 = Boru.Seviyeler("level, rms=(double){ -1, -2, -3, -4, -5, -6, -7, -inf };");
                kontrol(s2 != null && s2.Length == 8 && s2[7] == -120, "level: rms { } ve -inf, 8 kanal");
                kontrol(Boru.Hata("ERROR: from element /GstPipeline:pipeline0/GstUDPSrc:udpsrc0: Could not get/set settings from/on resource.") == "Could not get/set settings from/on resource.", "Hata satırı ayrıştırma");
                kontrol(Boru.Acikla("WARNING: erroneous pipeline: no element \"rtpvrawdepay\"").Contains("rtpvrawdepay"), "Eksik bileşen açıklaması");

                // gst-device-monitor çıktısı
                string dm = "Probing devices...\n\nDevice found:\n\n\tname  : Hoparlör (Realtek(R) Audio)\n\tclass : Audio/Sink\n\tcaps  : audio/x-raw\n\tproperties:\n\t\tdevice.api = wasapi\n\tgst-launch-1.0 ... ! wasapisink device=\"\\{0.0.0.00000000\\}.\\{aaaa\\}\"\n\n" +
                            "Device found:\n\n\tname  : Hoparlör (Realtek(R) Audio)\n\tclass : Audio/Sink\n\tgst-launch-1.0 ... ! wasapi2sink device=\"\\\\\\?\\\\SWD\\#MMDEVAPI\\#\\{0.0.0.00000000\\}.\\{aaaa\\}\"\n\n" +
                            "Device found:\n\n\tname  : Dante Virtual Soundcard (DVS)\n\tclass : Audio/Sink\n\tgst-launch-1.0 ... ! wasapi2sink device=\"\\{0.0.0.00000000\\}.\\{bbbb\\}\"\n\n" +
                            "Device found:\n\n\tname  : Primary Sound Driver\n\tclass : Audio/Sink\n\tgst-launch-1.0 ... ! directsoundsink device=\"\\{cccc\\}\"\n";
                var sl = Cihazlar.SesCoz(dm.Replace("\n", "\r\n"));
                kontrol(sl.Count == 3 && sl.Any(x => x.Ad == "Dante Virtual Soundcard (DVS)" && x.Eleman == "wasapi2sink"), "Ses cihazları: liste, Türkçe ad, CRLF");
                kontrol(sl.First(x => x.Ad.StartsWith("Hoparl")).Eleman == "wasapi2sink", "Ses cihazları: wasapi2sink önceliği");
                var dl = Cihazlar.DeckLinkCoz("Device found:\n\n\tname  : DeckLink Mini Monitor 4K\n\tclass : Video/Sink\n\tgst-launch-1.0 ... ! decklinkvideosink device-number=0\n\nDevice found:\n\n\tname  : DeckLink Duo 2\n\tclass : Video/Sink\n\tproperties:\n\t\tdevice-number = 2\n\tgst-launch-1.0 ... ! decklinkvideosink device-number=2\n");
                kontrol(dl.Count == 2 && dl[0].No == 0 && dl[1].No == 2 && dl[1].Ad == "DeckLink Duo 2", "DeckLink listesi");

                // .bat dosyası
                var bat = TestVerici.Bat(TestVerici.Profiller[1]);
                kontrol(bat.Contains("C:\\Program Files\\gstreamer\\1.0\\msvc_x86_64\\bin\\gst-launch-1.0.exe") && bat.Contains("%GSTREAMER_1_0_ROOT_MSVC_X86_64%bin\\gst-launch-1.0.exe") && bat.Contains("\r\n") && !bat.Contains("\b"), ".bat: GStreamer yolları bozulmadan");
                kontrol(TestVerici.Profiller.All(p => Sdp.Coz(p.Sdp).Video != null || Sdp.Coz(p.Sdp).Sesler.Count > 0), "Test profillerinin SDP'leri geçerli");

                // Komut satırı: gst-launch argümanları Windows'ta bozulmadan gider
                var arg = new List<string> { "udpsrc", "caps=application/x-rtp,media=(string)video", "device=\"\\\\?\\SWD#MMDEVAPI#{0.0.0.00000000}.{a b}\"", "ad=\"bir iki\"", "son\\", "" };
                if (Windows)
                {
                    var geri = Bol(Gst.Satir(arg));
                    kontrol(geri.SequenceEqual(arg), "Komut satırı tırnaklama (CommandLineToArgvW)");
                }
                kontrol(Gst.Tirnakla("a b") == "\"a b\"" && Gst.Tirnakla("x=\"y\"") == "\"x=\\\"y\\\"\"" && Gst.Tirnakla("") == "\"\"", "Tırnaklama kuralları");

                // Ağ kartı adları: if_indextoname → if_nametoindex aynı kartı verir
                if (Windows)
                {
                    int sayi = 0; bool hepsi = true;
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || !n.Supports(NetworkInterfaceComponent.IPv4)) continue;
                        int i = AgKarti.Indeks(n); if (i <= 0) continue;
                        string ad = AgKarti.GstAdi(n);
                        bool d = ad != null && AgKarti.if_nametoindex(ad) == (uint)i;
                        sb.AppendLine("     " + n.Name + " → " + (ad ?? "?") + " (index " + i + ")");
                        sayi++; if (!d) hepsi = false;
                    }
                    kontrol(sayi > 0 && hepsi, "Ağ kartı adı (multicast-iface) geri çözülür");
                }

                // PTP durum şeridi
                Func<string, byte[]> hx = h => Enumerable.Range(0, h.Length / 2).Select(i => Convert.ToByte(h.Substring(i * 2, 2), 16)).ToArray();
                var gm1 = hx("001DC1FFFE123456");
                var ann = Ptp.AnnounceYap(127, gm1, 7, -2, 128, 6, 0x21, 0x4E5D, 127, 37, 0x20);
                var pm = Ptp.Coz(ann, ann.Length);
                kontrol(pm != null && pm.Tur == Ptp.Announce && pm.Domain == 127 && pm.GmId == "00:1D:C1:FF:FE:12:34:56" && pm.Sinif == 6, "PTP: Announce çözülür");
                var piz = new Izleyici();
                var ep1 = new IPEndPoint(IPAddress.Parse("10.0.0.1"), 320);
                var pt0 = Zaman.Simdi();
                piz.Isle(ann, ann.Length, ep1, pt0);
                var ps = Ptp.SyncYap(127, gm1, 1, -3); piz.Isle(ps, ps.Length, ep1, pt0);
                var pr = Ptp.Baslik(Ptp.DelayReq, 44, 127, false, hx("AABBCCFFFEDDEEFF"), 1, 1, 0x7F, 0); piz.Isle(pr, pr.Length, new IPEndPoint(IPAddress.Parse("10.0.0.50"), 319), pt0);
                int sv;
                string py = PtpSerit.Yazi(Degerlendirme.Ozetler(piz.Kopya(), pt0), Degerlendirme.Uyarilar(piz.Kopya(), pt0, piz.Toplam, 10), out sv);
                kontrol(sv == 0 && py.StartsWith("● ") && py.Contains("GM 00:1D:C1:FF:FE:12:34:56") && py.Contains("SMPTE ST 2059-2") && py.Contains("1 istemci"), "PTP şeridi: tek grandmaster, yeşil");
                var ann2 = Ptp.AnnounceYap(127, hx("0050C2FFFE000001"), 1, -2, 100, 6, 0x21, 100, 128, 37, 0x20);
                piz.Isle(ann2, ann2.Length, new IPEndPoint(IPAddress.Parse("10.0.0.2"), 320), pt0);
                py = PtpSerit.Yazi(Degerlendirme.Ozetler(piz.Kopya(), pt0), Degerlendirme.Uyarilar(piz.Kopya(), pt0, piz.Toplam, 10), out sv);
                kontrol(sv == 2 && py.StartsWith("✖ ") && py.Contains("0050C2FFFE000001".Length > 0 ? "00:50:C2:FF:FE:00:00:01" : ""), "PTP şeridi: iki grandmaster, kırmızı");
                py = PtpSerit.Yazi(Degerlendirme.Ozetler(piz.Kopya(), pt0.AddSeconds(30)), Degerlendirme.Uyarilar(piz.Kopya(), pt0.AddSeconds(30), piz.Toplam, 40), out sv);
                kontrol(sv == 2, "PTP şeridi: duyuru kesilince sorun");
                var bos = PtpSerit.Yazi(new List<AlanOzet>(), new List<Uyari>(), out sv);
                kontrol(bos == "" && sv == -1, "PTP şeridi: veri yokken boş");
                var p1 = new Izleyici { OlayPortu = 42319, GenelPortu = 42320, Coklu = false, Paylas = true };
                var p2 = new Izleyici { OlayPortu = 42319, GenelPortu = 42320, Coklu = false, Paylas = true };
                bool paylas = true;
                try { p1.Baslat(); p2.Baslat(); } catch { paylas = false; }
                kontrol(paylas, "PTP: port paylaşımlı açılır (Dante / PTP Monitor ile birlikte)");
                using (var u = new UdpClient()) u.Send(ann, ann.Length, new IPEndPoint(IPAddress.Loopback, 42320));
                for (int i = 0; i < 40 && p1.Kopya().Count == 0; i++) Thread.Sleep(50);
                kontrol(p1.Kopya().Count == 1, "PTP: UDP üzerinden Announce alındı");
                p1.Durdur(); p2.Durdur();
                kontrol(CihazBilgi.Uretici("EC:46:70:0A:1B:2C") != "", "PTP: üretici listesi (oui.gz) gömülü");

                // Kılavuz
                foreach (var kod in Dil.Kodlar)
                {
                    var kmd = Kilavuz.Md(kod);
                    var html = kmd == null ? "" : Kilavuz.Html(kmd);
                    var eksik = new[] { "hizli", "gstreamer", "kart", "ptp", "sdp", "kanal", "ses", "cikis", "test", "sorunlar" }.Where(x => !html.Contains("id=\"" + x + "\"")).ToList();
                    kontrol(kmd != null && eksik.Count == 0, "Kılavuz gömülü (" + kod + ")" + (eksik.Count > 0 ? " eksik: " + string.Join(",", eksik) : ""));
                }
            }
            catch (Exception ex) { kontrol(false, "İstisna: " + ex); }
            sb.AppendLine(ok ? "SONUC: BASARILI" : "SONUC: BASARISIZ");
            try { File.WriteAllText(dosya, sb.ToString(), Encoding.UTF8); } catch { }
            Console.Write(sb.ToString());
            return ok ? 0 : 1;
        }

        // Kurulu GStreamer ile uçtan uca test: test vericisi → alıcı (görüntü kareleri ve ses seviyeleri)
        public static int GstTesti(string dosya)
        {
            var sb = new StringBuilder(); bool ok = true;
            Action<bool, string> kontrol = (sart, ad) => { lock (sb) sb.AppendLine((sart ? "OK   " : "HATA ") + ad); if (!sart) ok = false; };
            Dil.K = 0;
            var surecler = new List<Process>();
            Func<List<string>, string, Process> baslat = (t, bayrak) => { var p = Gst.Baslat(t, bayrak, true, true); surecler.Add(p); return p; };
            Func<Process, string> hata = p => { try { if (!p.HasExited) return ""; return p.StandardError.ReadToEnd().Trim(); } catch { return ""; } };
            try
            {
                kontrol(Gst.Launch != null, "gst-launch bulundu: " + Gst.Launch);
                if (Gst.Launch == null) throw new Exception("GStreamer yok");
                sb.AppendLine("     GStreamer " + Gst.Surum());
                foreach (var e in new[] { "udpsrc", "rtpvrawdepay", "rtpvrawpay", "rtpL24depay", "level", "wasapi2sink", "decklinkvideosink" })
                    sb.AppendLine("     " + e + ": " + (Gst.ElemanVar(e) ? "var" : "yok"));

                NetworkInterface kart = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && AgKarti.Ipv4(n) != null && n.SupportsMulticast);
                string arayuz = AgKarti.GstAdi(kart);
                sb.AppendLine("     Kart: " + (kart == null ? "-" : kart.Name + " · " + AgKarti.Ipv4(kart)) + " · multicast-iface=" + (arayuz ?? "-"));

                foreach (var iface in new[] { null, arayuz }.Distinct())
                {
                    string etiket = iface == null ? "kartsız" : "multicast-iface=" + iface;
                    var prof = TestVerici.Profiller[2]; // 720p25 + 2 ses
                    var tx = baslat(TestVerici.Argumanlar(prof, iface), "-q");
                    var bilgi = Sdp.Coz(prof.Sdp);
                    var boy = Boru.OnizlemeBoyutu(bilgi.Video.Genislik, bilgi.Video.Yukseklik, 640);
                    var rx = baslat(Boru.Video(bilgi.Video, iface, boy, -1), "-q");
                    int kare = 0; var tampon = new byte[boy.Width * boy.Height * 3]; long toplam = 0;
                    var t = new Thread(() =>
                    {
                        try
                        {
                            var s = rx.StandardOutput.BaseStream;
                            while (true) { int d = 0; while (d < tampon.Length) { int r = s.Read(tampon, d, tampon.Length - d); if (r <= 0) return; d += r; } kare++; for (int i = 0; i < tampon.Length; i += 997) toplam += tampon[i]; }
                        }
                        catch { }
                    }) { IsBackground = true };
                    t.Start();
                    var basla = DateTime.UtcNow;
                    while (kare < 10 && (DateTime.UtcNow - basla).TotalSeconds < 20 && !rx.HasExited) Thread.Sleep(100);
                    kontrol(kare >= 10 && toplam > 0, "Görüntü alındı (" + etiket + "): " + kare + " kare, " + (DateTime.UtcNow - basla).TotalSeconds.ToString("0.0") + " sn " + hata(rx) + " " + hata(tx));

                    var arx = baslat(Boru.Ses(bilgi.Sesler[1], iface, "", null), "-m");
                    int seviye = 0; double[] son = null;
                    var t2 = new Thread(() => { try { string l; while ((l = arx.StandardOutput.ReadLine()) != null) { var d = Boru.Seviyeler(l); if (d != null) { seviye++; son = d; } } } catch { } }) { IsBackground = true };
                    t2.Start();
                    basla = DateTime.UtcNow;
                    while (seviye < 10 && (DateTime.UtcNow - basla).TotalSeconds < 15 && !arx.HasExited) Thread.Sleep(100);
                    kontrol(seviye >= 10 && son != null && son.Length == 2 && son[0] > -40, "Ses A2 seviyeleri (" + etiket + "): " + seviye + " mesaj, " + (son == null ? "-" : string.Join(" / ", son.Select(x => x.ToString("0.0")))) + " dB " + hata(arx));
                    foreach (var p in new[] { arx, rx, tx }) Gst.Durdur(p);
                }

                // 8 kanallı L24 (ST 2110-30 seviye B gibi)
                var tx8 = new List<string>(); Boru.Ekle(tx8, "audiotestsrc wave=sine freq=500 volume=0.2 is-live=true ! audio/x-raw,format=S24BE,rate=48000,channels=8 ! rtpL24pay pt=97 ! udpsink host=239.100.2.9 port=5020 auto-multicast=true");
                var p8 = baslat(tx8, "-q");
                var a8 = new SdpAkis { Ip = "239.100.2.9", Port = 5020, Pt = 97, Kodlama = "L24", Hiz = 48000, Kanal = 8 };
                var r8 = baslat(Boru.Ses(a8, null, "", null), "-m");
                double[] s8 = null;
                var t8 = new Thread(() => { try { string l; while ((l = r8.StandardOutput.ReadLine()) != null) { var d = Boru.Seviyeler(l); if (d != null) s8 = d; } } catch { } }) { IsBackground = true };
                t8.Start();
                var b8 = DateTime.UtcNow;
                while (s8 == null && (DateTime.UtcNow - b8).TotalSeconds < 15 && !r8.HasExited) Thread.Sleep(100);
                kontrol(s8 != null && s8.Length == 8, "8 kanal L24: " + (s8 == null ? "seviye yok " + hata(r8) : s8.Length + " kanal"));
                Gst.Durdur(r8); Gst.Durdur(p8);

                // Test sinyali (önizleme) ve DeckLink'siz test
                var ts = baslat(Boru.TestVideo(new Size(640, 360), -1), "-q");
                var tb = new byte[640 * 360 * 3];
                int okunan = 0;
                var t3 = new Thread(() => { try { var s = ts.StandardOutput.BaseStream; while (okunan < tb.Length) { int r = s.Read(tb, okunan, tb.Length - okunan); if (r <= 0) break; okunan += r; } } catch { } }) { IsBackground = true };
                t3.Start(); t3.Join(10000);
                kontrol(okunan == tb.Length && tb[0] > 150 && tb[2] > 150, "Test sinyali karesi (BGR, ilk piksel beyaz/gri bar)");
                Gst.Durdur(ts);

                string o;
                Gst.Calistir("gst-device-monitor-1.0", new[] { "Audio/Sink" }, 15000, out o);
                var sl = Cihazlar.SesCoz(o);
                sb.AppendLine("     gst-device-monitor: " + sl.Count + " ses cihazı" + string.Concat(sl.Select(x => "\n       " + x.Ad + " · " + x.Eleman + " · " + x.Kimlik)));
                if (sl.Count > 0)
                {
                    var c = sl[0];
                    var tc = new List<string>(); Boru.Ekle(tc, "audiotestsrc num-buffers=20 ! audioconvert ! audioresample !"); tc.Add(c.Eleman); tc.Add("device=\"" + c.Kimlik + "\"");
                    string co; int kod = Gst.Calistir("gst-launch-1.0", tc.ToArray(), 15000, out co);
                    kontrol(kod == 0, "Cihaz kimliği ile ses çıkışı (" + c.Ad + "): kod " + kod + " " + co.Trim());
                }
            }
            catch (Exception ex) { kontrol(false, "İstisna: " + ex.Message); }
            foreach (var p in surecler) Gst.Durdur(p);
            sb.AppendLine(ok ? "SONUC: BASARILI" : "SONUC: BASARISIZ");
            try { File.WriteAllText(dosya, sb.ToString(), Encoding.UTF8); } catch { }
            Console.Write(sb.ToString());
            return ok ? 0 : 1;
        }

        // Web sitesi için örnek verili ekran görüntüsü:  --ekran dosya.png tr|en|de acik|koyu
        public static int EkranGoruntusu(string[] a)
        {
            try
            {
                Dil.K = Math.Max(0, Array.IndexOf(Dil.Kodlar, a.Length > 2 ? a[2] : "tr"));
                Tema.Koyu = a.Length > 3 && a[3] == "koyu";
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AnaForm.Demo = true;
                using (var f = new AnaForm { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), ShowInTaskbar = false })
                {
                    f.Show();
                    f.ClientSize = new Size(1280, 820);
                    for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(20); }
                    f.CizimeHazirla();
                    if (!Windows)
                    {
                        // Mono'da DrawToBitmap alt denetimleri çizmez: ekrandan al
                        using (var e = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
                        {
                            using (var g = Graphics.FromImage(e)) g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, f.ClientSize);
                            e.Save(a[1], System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    else using (var tum = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(tum, new Rectangle(Point.Empty, f.Size));
                        var ic = f.PointToScreen(Point.Empty);
                        var kayma = new Point(ic.X - f.Left, ic.Y - f.Top);
                        using (var b = tum.Clone(new Rectangle(kayma, f.ClientSize), tum.PixelFormat))
                            b.Save(a[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                return 0;
            }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }

        // Ekran görüntüsü için örnek kareler
        public static Bitmap OrnekKare(int tur, int g, int y)
        {
            var b = new Bitmap(g, y, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var gr = Graphics.FromImage(b))
            {
                gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                if (tur == 0)
                {
                    // SMPTE renk barı
                    Color[] ust = { Color.FromArgb(192, 192, 192), Color.FromArgb(192, 192, 0), Color.FromArgb(0, 192, 192), Color.FromArgb(0, 192, 0), Color.FromArgb(192, 0, 192), Color.FromArgb(192, 0, 0), Color.FromArgb(0, 0, 192) };
                    Color[] orta = { Color.FromArgb(0, 0, 192), Color.FromArgb(19, 19, 19), Color.FromArgb(192, 0, 192), Color.FromArgb(19, 19, 19), Color.FromArgb(0, 192, 192), Color.FromArgb(19, 19, 19), Color.FromArgb(192, 192, 192) };
                    float w = g / 7f;
                    for (int i = 0; i < 7; i++)
                    {
                        using (var br = new SolidBrush(ust[i])) gr.FillRectangle(br, i * w, 0, w + 1, y * 0.67f);
                        using (var br = new SolidBrush(orta[i])) gr.FillRectangle(br, i * w, y * 0.67f, w + 1, y * 0.08f);
                    }
                    Color[] alt = { Color.FromArgb(0, 33, 76), Color.White, Color.FromArgb(50, 0, 106), Color.FromArgb(19, 19, 19), Color.FromArgb(9, 9, 9), Color.FromArgb(19, 19, 19), Color.FromArgb(29, 29, 29), Color.FromArgb(19, 19, 19) };
                    float[] gen = { 1.25f, 1.25f, 1.25f, 1.25f / 3 * 4, 1f / 3, 1f / 3, 1f / 3, 1 };
                    float x = 0;
                    for (int i = 0; i < alt.Length; i++) { float ww = gen[i] * w; using (var br = new SolidBrush(alt[i])) gr.FillRectangle(br, x, y * 0.75f, ww + 1, y * 0.25f); x += ww; }
                }
                else if (tur == 1)
                {
                    // Stüdyo: gökyüzü, ufuk, sahne
                    using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(0, y), Color.FromArgb(18, 40, 86), Color.FromArgb(220, 120, 60))) gr.FillRectangle(br, 0, 0, g, y);
                    using (var br = new SolidBrush(Color.FromArgb(255, 220, 150))) gr.FillEllipse(br, g * 0.62f, y * 0.42f, y * 0.22f, y * 0.22f);
                    var dag = new[] { new PointF(0, y * 0.72f), new PointF(g * 0.18f, y * 0.5f), new PointF(g * 0.34f, y * 0.66f), new PointF(g * 0.52f, y * 0.46f), new PointF(g * 0.78f, y * 0.7f), new PointF(g, y * 0.56f), new PointF(g, y), new PointF(0, y) };
                    using (var br = new SolidBrush(Color.FromArgb(28, 34, 52))) gr.FillPolygon(br, dag);
                    using (var br = new SolidBrush(Color.FromArgb(14, 18, 28))) gr.FillRectangle(br, 0, y * 0.84f, g, y * 0.16f);
                }
                else if (tur == 2)
                {
                    // Grafik: koyu zemin, alt yazı bandı, gri skala
                    using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(g, y), Color.FromArgb(10, 20, 40), Color.FromArgb(30, 60, 110))) gr.FillRectangle(br, 0, 0, g, y);
                    for (int i = 0; i < 11; i++) using (var br = new SolidBrush(Color.FromArgb(i * 25, i * 25, i * 25))) gr.FillRectangle(br, g * 0.1f + i * g * 0.8f / 11, y * 0.12f, g * 0.8f / 11 + 1, y * 0.12f);
                    using (var pen = new Pen(Color.FromArgb(120, 180, 255), 3)) { gr.DrawEllipse(pen, g / 2f - y * 0.22f, y * 0.3f, y * 0.44f, y * 0.44f); gr.DrawLine(pen, g / 2f, y * 0.3f, g / 2f, y * 0.74f); gr.DrawLine(pen, g / 2f - y * 0.22f, y * 0.52f, g / 2f + y * 0.22f, y * 0.52f); }
                    using (var br = new SolidBrush(Color.FromArgb(230, 30, 144, 255))) gr.FillRectangle(br, g * 0.06f, y * 0.8f, g * 0.6f, y * 0.1f);
                    using (var f = new Font("Segoe UI Semibold", y * 0.045f, GraphicsUnit.Pixel)) gr.DrawString("TECHNOSCOPE · ST 2110", f, Brushes.White, g * 0.08f, y * 0.82f);
                }
                else
                {
                    // Program: logo
                    using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(0, y), Color.FromArgb(8, 16, 32), Color.FromArgb(22, 44, 80))) gr.FillRectangle(br, 0, 0, g, y);
                    try
                    {
                        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png");
                        if (s != null) using (var logo = Image.FromStream(s)) { int l = (int)(y * 0.55); gr.DrawImage(logo, (g - l) / 2, (y - l) / 2 - y * 0.04f, l, l); }
                    }
                    catch { }
                    using (var f = new Font("Segoe UI", y * 0.05f, GraphicsUnit.Pixel)) { var sf = new StringFormat { Alignment = StringAlignment.Center }; gr.DrawString("technoscopetv.com", f, new SolidBrush(Color.FromArgb(150, 200, 255)), new RectangleF(0, y * 0.84f, g, y * 0.1f), sf); }
                }
            }
            return b;
        }
    }
}
