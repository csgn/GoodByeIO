# Teslim Modu (Shield) — Tasarım

## Amaç
Bilgisayar tamire veya başka birine verilirken, makineden **veri sızdıran fiziksel çıkış yollarını** kapatmak: USB depolama, CD/DVD, telefon (MTP/PTP) ve yazıcı. Mouse, klavye ve diğer HID cihazlar çalışmaya devam eder. Windows 10 ve 11.

## Karar verilenler (kullanıcı)
- Tek bir **exe uygulaması**, yaklaşım A: C# / .NET Framework 4.8 / WinForms.
- Tamirci **ayrı bir hesapla** girer (standart kullanıcı). Sahibi yönetici hesabı kendinde tutar. Güvenliğin kapısı Windows'un UAC/yönetici ayrımıdır.

## Hedefler
- AÇ / KAPAT ile tek tıkla Teslim Modu.
- Kategori bazlı kontrol: USB depolama, CD/DVD, taşınabilir cihazlar (MTP/PTP), yazıcı. Varsayılan: hepsi seçili.
- Durum ekranı **gerçek sistem durumunu** okur (kayıtlı değil).
- KAPAT önceki değerleri birebir geri yükler.
- HID (mouse/klavye), USB hub, USB ağ adaptörü etkilenmez.

## Gruplar ve tek tek cihaz (kullanıcı isteği)
- Ana pencerede cihazlar **gruba göre** gösterilir: USB Depolama, CD/DVD, Telefon (MTP), Yazıcı. Her grubun başlığında grup AÇ/KAPAT anahtarı, altında o gruba ait takılı cihazların listesi vardır.
- Her cihaz **tek tek** de kapatılıp açılabilir (grup kapalı olmasa bile). Grup kapalıyken altındaki cihazlar "grup tarafından engelli" görünür ve tek tek açılamaz.
- Tek tek engelleme, cihazı Windows'ta **devre dışı bırakarak** yapılır (`pnputil /disable-device`). Devre dışı bırakılan cihazların kimlikleri registry'de saklanır, Teslim Modu KAPAT bunları geri etkinleştirir.
- **HID cihazlar listede "Korunan" olarak görünür, kilit simgesiyle, engellenemez.** Motor da bunu reddeder (UI atlatılsa bile).
- Sınır (benim kararım): tek tek engelleme sadece PnP cihazlarda çalışır (USB bellek/disk, CD/DVD sürücü, telefon, USB yazıcı). Ağ ve sanal yazıcılar (PDF gibi) için sadece grup düzeyi vardır (Spooler). `pnputil /disable-device` Windows 10 sürüm 2004 ve üstünü ister; eskisinde tek tek engelleme kapalı, grup düzeyi çalışır.

## Tepsi uygulaması ve parola (kullanıcı isteği)
- Uygulama sistem tepsisinde (tray) yaşar, araç kutusu gibi. Tepsi simgesine tıklayınca pencere açılır, pencere kapatılınca tepside kalır.
- **Pencereyi her açışta parola sorulur.** **Her kapatışta parola sorulur** (aşağıdaki yorumuma bak).
- Parola ilk çalıştırmada belirlenir. Sadece tuzlu hash olarak saklanır (PBKDF2), düz metin asla saklanmaz.
- Yanlış parolada 3 denemeden sonra 30 sn bekleme.
- Teslim Modu ayarları registry'de kalıcıdır: uygulama kapansa bile engeller sürer. Uygulama sadece kontrol paneli.
- Tek kopya çalışır (ikinci açılış mevcut tepsi simgesini öne çıkarır).

## Hata ayıklama arayüzü (kullanıcı isteği: testleri VM'de kendisi yapacak)
- Ana pencerede **Log** sekmesi/menüsü: her işlem (hangi registry değeri, eski → yeni, servis durdur/başlat sonucu, hata) zaman damgasıyla canlı akar.
- Log dosyaya da yazılır (`%ProgramData%\ShieldApp\shield.log`); menüden "Kopyala", "Temizle", "Klasörü aç".
- **Doğrulama paneli** (Debug sekmesi): her kategori için beklenen ve gerçek durum yan yana, ✔/✘ ile ("USBSTOR Start = 4 → gerçek: 4 ✔"). Böylece VM'de "çalıştı mı" tek bakışta anlaşılır.
- Panelde takılı USB/CD/yazıcı cihazların listesi ve her birinin engelli olup olmadığı gösterilir; "Yenile" düğmesi vardır.
- HID cihazların (mouse/klavye) hâlâ etkin olduğunu gösteren ayrı bir satır (anti-hedef kontrolü).

## Hedef dışı (v1)
- Ağ üzerinden çıkış (internet, e-posta, bulut), Bluetooth dosya aktarımı.
- Diski sökmeye karşı koruma (BitLocker önerilir, araç değil).
- Yönetici yetkisi olan birine karşı koruma.
- Arka plan koruma servisi (v2 adayı).

## Anti-hedef
Mouse veya klavyeyi kapatmak ya da kullanıcıyı kilitlemek. Bu olursa araç başarısızdır. KAPAT her zaman çalışmalı.

## Yöntem (hepsi makine geneli, HKLM)
| Kategori | Mekanizma |
|---|---|
| USB depolama | `Services\USBSTOR\Start=4`, `Services\UASPStor\Start=4` (Home dahil tüm sürümlerde çalışır) |
| CD/DVD | `Services\cdrom\Start=4` + RemovableStorageDevices politikası (CD/DVD GUID) |
| Telefon/MTP | RemovableStorageDevices politikası (WPD GUID'leri) Deny_All |
| Yazıcı | Spooler servisini durdur + `Start=4` |
Önceki değerler `HKLM\SOFTWARE\ShieldApp\Backup` altına yazılır.

## Yaklaşımlar (değerlendirilen)
A) C# .NET Framework 4.8 WinForms tek exe — **seçildi** (küçük, kurulum yok, yönetici manifesti). B) Python+PyInstaller — büyük exe, antivirüs yanlış alarm riski. C) Rust/Go — arayüz ve registry işi pahalı.

## Benim kararlarım (düzeltebilirsin)
- "Kapatış" yorumum: parola şu durumlarda sorulur: (1) pencereyi açarken, (2) **Teslim Modu'nu KAPAT**ırken, (3) uygulamadan **Çıkış** yaparken. Pencerenin X'i sadece tepsiye gizler ve parola sormaz (zaten açarken sorulacak). Düzeltmek istersen söyle.
- Parola unutulursa yönetici hesabıyla `shield.exe /resetpassword` ile sıfırlanır (UAC kapısı).
- CLI `/off` ve `/resetpassword` da parola ister (konsoldan sorar). `/on` ve `/status` istemez.
- "Windows ile başlat" kutusu (varsayılan kapalı): yönetici yetkisiyle açılabilmesi için Görev Zamanlayıcı kaydı kullanır.
- Komut satırı: `shield.exe /on`, `/off`, `/status` (otomasyon için).
- Takılı bir sürücü yeni ayarlara kadar çalışmaya devam edebilir; araç bunu uyarır ve yeniden başlatma önerir.
- Derleme için ek yükleme gerektirmeyen Windows'un `csc.exe` derleyicisi tercih edilir (SDK varsa o da olur).
- Registry mantığı bir arayüz arkasında tutulur ki birim testlenebilsin; gerçek doğrulama sanal makinede elle yapılır.

## Doğrulanacak (uygulamada)
- Windows 11 Home'da RemovableStorageDevices politikasının gerçekten uygulandığı. Uygulanmıyorsa `USBSTOR`/`cdrom` servis yöntemi esas alınır, MTP için alternatif aranır.
