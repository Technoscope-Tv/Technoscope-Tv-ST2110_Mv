# Technoscope ST 2110 Monitor · Kullanım kılavuzu {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Ana ekran](../ekran/st2110-tr-acik.png)

## Ne işe yarar? {#ne}

Bu program ağdaki **SMPTE ST 2110** görüntü (ST 2110-20) ve ses (ST 2110-30) akışlarını açar. Akışı bir **SDP** dosyasından ya da **NMOS IS-04** registry'sinden alır. Dört kanalı aynı anda gösterir, VU metre ile ses seviyesini gösterir, sesi bilgisayarın ses kartına ya da Dante Virtual Soundcard'a verir. Bir kanalı ikinci monitöre tam ekran ya da Blackmagic **DeckLink** kartına verebilir.

Görüntü ve ses, bilgisayarda kurulu **GStreamer** ile alınır. Program GStreamer'ı içinde taşımaz. Kurulum gerekmez, exe'ye çift tıklamak yeter.

> Bu bir izleme ve teşhis aracıdır, ölçüm cihazı değildir. Önizleme 25 kare/s'ye düşürülür. Paket zamanlaması, PTP ya da ST 2110-21 uyumluluğu ölçülmez.

## Hızlı başlangıç {#hizli}

1. GStreamer kurulu değilse kurun (aşağıdaki bölüm). Program açılınca ayar alanında **✓ GStreamer** görünmeli.
2. **Ağ kartı** listesinden ST 2110 ağına bağlı kartı seçin.
3. Bir kanalda **SDP ▾** düğmesine basın: **SDP dosyası yükle…**, **SDP yapıştır / düzenle…** ya da **NMOS'tan seç…**
4. Akış hemen başlar. Durum satırı yeşil olur, görüntü ve VU metre çalışır.
5. Sesi dinlemek için kanaldaki **Solo**'ya basın (ya da klavyeden **1–4**).

> Windows "bilinmeyen yayıncı" uyarısı verirse: **Ek bilgi → Yine de çalıştır**. Windows güvenlik duvarı gst-launch için izin isterse **Erişime izin ver** deyin.

## GStreamer kurulumu {#gstreamer}

1. https://gstreamer.freedesktop.org/download/ adresinden Windows için **MSVC 64-bit runtime** paketini indirin.
2. Kurulumda **Complete** (tam) seçeneğini seçin. Tipik kurulumda bazı bileşenler eksik kalabilir.
3. Programda **GStreamer…** düğmesine basın. Pencere GStreamer sürümünü, yerini ve gerekli bileşenleri (udpsrc, rtpvrawdepay, rtpL24depay, level, wasapi2sink, decklinkvideosink) ✓ / ✗ olarak gösterir.

- Program GStreamer'ı şu yerlerde arar: `GSTREAMER_1_0_ROOT_MSVC_X86_64` ortam değişkeni, `C:\Program Files\gstreamer\1.0\msvc_x86_64\bin`, `C:\gstreamer\1.0\msvc_x86_64\bin` ve PATH.
- DeckLink için GStreamer **1.20 ve üstü** gerekir (`mode=auto`).
- **Güvenlik duvarı izni ekle** düğmesi gst-launch için gelen UDP kuralı ekler (yönetici izni ister).

## Ağ kartı ve multicast {#kart}

- **Otomatik:** Multicast'e Windows'un varsayılan kartından katılınır. Tek ağ kartı varsa yeterlidir.
- Birden fazla ağ varsa (ör. ofis ağı + ST 2110 ağı) **mutlaka kartı seçin**. Seçili kart, multicast katılımı (IGMP join) için GStreamer'a `multicast-iface` olarak verilir.
- Kartın altında IP, maske, MAC ve GStreamer'a giden ad (ör. `ethernet_32769`) görünür.
- Kartı değiştirince çalışan kanallar yeni kartla yeniden başlar.
- 1080p50 10 bit akış yaklaşık **2,2 Gbit/s**, 8 bit akış yaklaşık **1,7 Gbit/s**'dir: **1 GbE karta sığmaz**. 1 GbE ile test için 720p25 test profilini kullanın.

## PTP durumu {#ptp}

Ayar alanının altındaki **PTP** satırı, seçili ağ kartındaki PTP'yi (IEEE 1588, SMPTE ST 2059-2, AES67, Dante) sürekli gösterir. ST 2110 akışları PTP'ye bağlıdır: görüntü kırılıyor ya da ses tıklıyorsa ilk bakılacak yer burasıdır.

- **Yeşil ●:** alan, profil, grandmaster kimliği ve üreticisi, priority ve class, Sync hızı ve istemci sayısı. Birden fazla alan varsa sonunda "+1 alan" yazar.
- **Turuncu ⚠ / kırmızı ✖:** en önemli uyarı: master'dan duyuru gelmiyor, birden fazla grandmaster, holdover / serbest çalışma, seyrek Sync, port açılamadı…
- Grandmaster değişince ya da yeni master görününce alt satırda **PTP:** ile başlayan bir bildirim çıkar.
- Satıra ya da **Ayrıntı…** bağlantısına tıklayınca ayrıntı penceresi açılır: grandmaster özeti, bütün PTP cihazları (master ve istemciler, Sync / Announce hızı, yaklaşık fark, jitter) ve olay günlüğü.
- **PTP** kutusunun işaretini kaldırırsanız PTP dinlenmez.

Notlar:

- Program **sadece dinler**, ağa PTP mesajı göndermez. Portları (UDP 319/320) **paylaşımlı** açar; Dante Controller, Dante Virtual Soundcard ve Technoscope PTP Monitor ile aynı anda çalışır. PTP Monitor'de de "Dante Controller … açık" kutusunu işaretleyin.
- İlk açılışta Windows güvenlik duvarı bu program için izin isteyebilir: **Erişime izin ver** deyin ya da ayrıntı penceresindeki **Güvenlik duvarı izni** düğmesini kullanın.
- Ayrıntılı analiz, uzun süreli kayıt ve PTP master simülatörü için **Technoscope PTP Monitor**'ü kullanın.

## SDP {#sdp}

Kanaldaki **SDP ▾** menüsü:

| Komut | Ne yapar |
|---|---|
| SDP dosyası yükle… | `.sdp` dosyasını açar ve kanalı başlatır |
| SDP yapıştır / düzenle… | SDP metnini yapıştırıp düzenlersiniz; alttaki özet (çözünürlük, adres, bant genişliği, ses akışları) yazarken güncellenir. **Örnek SDP** hazır bir şablon koyar |
| NMOS'tan seç… | IS-04 registry'den kaynak seçip SDP'sini (manifest) alır |
| SDP'yi panoya kopyala / dosyaya kaydet | Kanalın SDP'sini dışarı verir |
| Kanalı temizle | Kanalı durdurur ve SDP'yi siler |

- Program SDP'den ilk görüntü akışını ve **bütün ses akışlarını** okur. Birden fazla ses akışı varsa kanalda **Ses akışı** seçicisi (A1, A2…) çıkar.
- Desteklenen ses: **L24** ve **L16** (ST 2110-30), istenen kanal sayısında. ST 2110-31 (AM824) desteklenmez.
- Desteklenen görüntü: ST 2110-20 ham video (YCbCr 4:2:2, 8 / 10 bit, her çözünürlük).
- Kanalların SDP'leri hatırlanır. Program yeniden açılınca **▶ Başlat** ile aynı akış açılır.

## Kanallar {#kanal}

- **Düzen:** 1 kanal, 2 kanal ya da 4 kanal (2×2).
- Bir kanala tıklayınca seçilir (mavi çerçeve). **F11** seçili kanalı çıkışa verir.
- **▶ Başlat / ■ Durdur:** kanalı başlatır ya da durdurur. SDP yoksa SDP menüsü açılır.
- **Test sinyali:** ağ olmadan renk barı + 1 kHz ton üretir. Ses ve monitör / DeckLink yolunu denemek için.
- **Güvenli alan:** %90 ve %80 güvenli alan çerçevesi ile merkez işareti.
- Durum satırı: yeşil **●** akış geliyor (önizleme kare hızıyla), turuncu **Görüntü bekleniyor…** akış henüz gelmiyor, kırmızı **✗** hata. Birkaç saniye görüntü gelmezse görüntü alanında kontrol listesi çıkar.
- Görüntünün altında çözünürlük, kare hızı ve multicast adresleri yazar.
- **Profil kaydet / Profil aç:** dört kanalın SDP'lerini, Solo ve ses ayarlarını `.json` dosyasına kaydeder ve geri yükler.
- **■ Tümünü durdur:** bütün kanalları, tam ekran pencereleri ve test vericisini durdurur.

## Ses, VU metre ve Solo {#ses}

- **VU metre** akıştaki bütün ses kanallarını gösterir (2 kanalda L R, 8 kanalda 8 çubuk). Yeşil −18 dBFS'e kadar, sarı −6'ya kadar, kırmızı üstü. Beyaz çizgi tepe değeridir. VU metre ses kapalıyken de çalışır.
- **Genel ses çıkışı:** kanallarda **Genel çıkış** seçiliyse ses buraya gider. Listede bilgisayarın bütün ses çıkışları vardır (Dante Virtual Soundcard dahil).
- Kanaldaki **Ses** seçimi: **Genel çıkış**, **Kapalı (sadece VU)** ya da belirli bir cihaz. Belirli bir cihaz seçilen kanal Solo'dan etkilenmez; böylece ör. kanal 1 hoparlöre, kanal 2 Dante'ye gidebilir.
- **Solo** (ya da **1–4** tuşları): Genel çıkıştaki kanallardan sadece solo olan çalar. Tekrar basınca solo kalkar, hepsi çalar.
- 2'den fazla kanallı seste dinlenen çıkış ilk iki kanaldır (1 → sol, 2 → sağ).
- Solo, ses cihazı ya da ses akışı değişince sadece ses yeniden başlar; görüntü kesilmez.

## Monitör ve DeckLink çıkışı {#cikis}

- Kanaldaki **Görüntü** listesi: **Sadece burada**, **Monitör 1, 2…** ya da **DeckLink** çıkışları.
- Bir monitör seçince kanal o monitörde **tam ekran** açılır. **Çıkışa ver**, **F11** ya da görüntüye çift tıklama da aynı işi yapar. Monitör seçilmemişse ana ekran dışındaki ilk monitör kullanılır.
- Tam ekranı kapatmak: **Esc** ya da çift tıklama.
- Tam ekran açıkken o kanalın önizlemesi 1280 piksel genişliğe çıkar (normalde 640).
- **DeckLink** seçilince görüntü, aynı GStreamer süreci içinde karta da gider (çözünürlük ve kare hızı akıştan, `mode=auto`). Test sinyali DeckLink'e 1080p25 olarak gider.

## Test vericisi {#test}

**Test vericisi…** penceresi bu bilgisayardan ST 2110 test akışı gönderir (renk barı + 1 kHz / 440 Hz ton). Seçili ağ kartı kullanılır.

| Profil | Bant genişliği |
|---|---|
| Sadece sesler (A1 + A2) | ≈ 5 Mbit/s |
| Video 720p25 | ≈ 390 Mbit/s (1 GbE'ye sığar) |
| Video 720p25 + 2 ses | ≈ 395 Mbit/s |
| Video 1080p50 + 2 ses | ≈ 1,7 Gbit/s (10 GbE) |
| Video 2160p50 | ≈ 6,9 Gbit/s (25 GbE) |

- **SDP'yi seçili kanala yükle** profilin SDP'sini seçili kanala koyar ve başlatır. Aynı bilgisayarda gönderip almak mümkündür.
- **Dosyaları dışa aktar** her profil için `.bat` (GStreamer'ı kendisi bulur) ve `.sdp` dosyası kaydeder; başka bir bilgisayarda verici olarak kullanılabilir.

> Ağa gerçek multicast trafiği çıkar. Canlı yayın ağında kullanmayın.

## Güncelleme {#guncelleme}

Program açılışta internetten yeni sürüm olup olmadığına bir kez bakar. İnternet yoksa hiçbir şey göstermez.

- Yeni sürüm varsa başlıkta "by Kamil Özgen · Technoscope" yazısının yerinde sarı bir bağlantı çıkar: **Yeni sürüm vX.Y hazır · Güncelle**.
- Bağlantıya basınca program onay ister. **Evet** derseniz yeni sürümü indirir, aynı klasöre koyar, yeni sürümü açar ve eski exe'yi siler.
- Başlıkta **İletişim**'in solundaki **Güncellemeleri denetle** bağlantısı aynı denetimi istediğiniz an yapar: yeni sürüm varsa indirmeyi önerir, yoksa programın güncel olduğunu söyler.
- Pencerenin altındaki **Masaüstüne kısayol oluştur** düğmesi masaüstüne programın kısayolunu koyar. Güncellemeden sonra kısayol yeni sürümü açar.
- Program kendiliğinden hiçbir şey kurmaz. Kanallar ya da test vericisi çalışıyorsa önce durdurun.
- Ayarlarınız ve kanalların SDP'leri korunur.

## Saatin yanı ve açılış {#saat}

Pencerenin altındaki üç kutu:

- **Çarpıya basınca kapanmasın, saatin yanında çalışsın:** çarpı pencereyi gizler, kanallar çalışmaya devam eder. Saatin yanındaki **ST 2110** simgesine tıklayınca pencere geri gelir; sağ tıkta **Programı aç** ve **Çıkış** vardır.
- **Windows ile başlat:** program Windows açılınca kendiliğinden başlar.
- **Windows açılışında saatin yanında başlasın:** yalnız Windows açarken pencere gizli başlar.

Masaüstü kısayolunun adı **ST 2110**'dur.

## Sorunlar {#sorunlar}

- **Görüntü bekleniyor… / Görüntü gelmiyor:** Doğru ağ kartı seçili mi? Switch'te IGMP snooping varsa bir **IGMP querier** açık mı? Kaynak gerçekten bu multicast adresine ve porta mı gönderiyor (SDP)? Windows güvenlik duvarı gst-launch'ı engelliyor olabilir: **GStreamer… → Güvenlik duvarı izni ekle**.
- **Görüntü kırık ya da donuyor:** Kart hızı yetmiyor olabilir (1080p50 1 GbE'ye sığmaz). Kartın alma tamponlarını (Receive Buffers) büyütün, aynı anda açık kanal sayısını azaltın.
- **"bileşeni yok" hatası:** GStreamer **Complete** kurulumla kurulmamış. Yeniden kurun.
- **Ses yok ama VU çalışıyor:** Kanalın sesi **Kapalı** ya da başka bir kanal Solo'da. Genel ses çıkışını kontrol edin.
- **Ses listesi boş:** gst-device-monitor ses cihazı bulamadı; **Yenile**'ye basın. Liste boş olsa da **Windows varsayılanı** çalışır.
- **AM824 desteklenmiyor:** ST 2110-31 (AES3 transparan) akışları bu sürümde dinlenemez.
- Soru ve öneriler için programdaki **İletişim** bağlantısını kullanın.
