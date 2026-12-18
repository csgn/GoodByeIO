# GoodByeIO v3.1 — Ekran görüntüsü engeli + izleme bildirimleri

Önceki tasarımların üzerine gelir. Boyut: **küçük proje**.

## Amaç
(1) Ekran görüntüsü almayı (bir veri çıkış yolu) zorlaştırmak. (2) Servisin sürekli izlediğini ve kural çiğnendiğinde masaüstünde bildirim göstererek caydırmak/kayıt altına almak.

## Kararlar (kullanıcı)
- Ekran görüntüsü: **en iyi çaba** — tam engelleme Windows'ta mümkün değil.
- Bildirim: koruma aktif olunca **bir kez** "izleme modunda" + her ihlalde (dakikada en çok bir, spam yok) "engellendi ve kaydedildi".

## Ekran görüntüsü (yeni kategori `Screenshot`)
Açılıp kapanabilir grup; mekanizma:
- **Politika (reg):** `HKLM\SOFTWARE\Policies\Microsoft\TabletPC\DisableSnippingTool=1` (RegistryRule, default yok → geri yüklemede silinir). Ekran Alıntısı Aracı'nı kapatır.
- **Tuş engeli:** `Screenshot` kategorisi aktifken tepside **sürekli** bir klavye kancası PrtSc, Alt+PrtSc ve Win+Shift+S'yi yutar. Tepsi `Status`'tan kategoriyi okur; aktifse kancayı kurar, pasifse bırakır. (Mevcut `KeyboardHook` genişler: `Lock` ve `Screenshot` modları.)
- **Sınır:** Ekran paylaşımı yapan uygulamalar, telefonla fotoğraf, VM ana makinesi engellenemez; kanca yalnızca tepsi o oturumda çalışırken ve yalnızca bu tuşlarda iş görür (AV bunu izleyici gibi görebilir).
- Kategori enum'a eklenir (9 kategori); `Rules.For(Screenshot)` politika kuralını verir; ClassBlock değil, servis yok. Ana sayfada otomatik kart (ikon + metinler). Grupta cihaz listesi olmaz.

## İzleme + bildirim
- **ViolationFeed** (yeni, serviste): `Report(kind)` ihlal kaydeder; aynı id'yi 60 sn içinde tekrar artırmaz (spam engeli). `Id`, `Kind` okunur. Birim testli.
- **TamperWatcher** turda ayar onardıysa ("tamper") veya enforce bir cihaz kapattıysa ("device") `onViolation(kind)` çağırır; servis bunu `ViolationFeed.Report`'a bağlar.
- **Status** alanları: `Monitoring` (=Active), `ViolationId` (int), `ViolationKind` (string).
- **Tepsi:** `Poll`'da `ViolationId` artınca `NotifyIcon` balon bildirimi ("GoodByeIO izleme/kayıt modunda — işlem engellendi ve kaydedildi"). Koruma pasiften aktife geçince bir kez "izleme modundadır" balonu. Son görülen id tepside tutulur.
- Not: USB bellek/CD gibi sürücü-seviyesi engeller olay üretmez (sürücü başlamaz); bildirim daha çok kurcalama ve ağ/kamera/Bluetooth/tek-cihaz denemelerinde çıkar.

## Yaklaşım
Ekran görüntüsü engeli mevcut RegistryRule + klavye kancası altyapısına oturur; bildirim mevcut izleyici + tepsi-poll + NotifyIcon'a oturur. Yeni mimari gerekmez.

## Doğrulama
- Birim: `Rules` Screenshot politikası; `ViolationFeed` (id artışı + 60 sn spam engeli).
- VM: Screenshot grubu aç → PrtSc/Win+Shift+S çalışmaz, Ekran Alıntısı açılmaz; kapat → geri gelir. Koruma aktif olunca "izleme modunda" bildirimi; regedit ile ayar değiştir veya engelli ağ/kamera aygıtı tak → "engellendi ve kaydedildi" bildirimi (dakikada bir).
