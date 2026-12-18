# GoodByeIO v3 — Kullanıcı rolleri, güncelleyici ve Hakkında

Önceki tasarımların üzerine gelir; çelişkide bu geçerlidir. Boyut: **proje**.

## Amaç / neden
Bugün parola rolsüz: parolayı bilen tam yetki alır. Sahibi, PC'yi kullanan diğer kişilerin (ör. başka bir aile üyesi, ikinci hesap) korumayı değiştirmesini istemiyor; onlar sadece "böyle bir sistem çalışıyor, şunlar kapalı" diye görmeli ve tepsiyi kapatamamalı. Ayrıca uygulamanın kendini güncelleyebilmesi ve Hakkında'da lisans/geliştirici bilgisinin görünmesi isteniyor.

## İki parça (sırayla)
1. **Roller + salt-okunur görünüm** (büyük).
2. **Ayarlar: güncelleyici + Hakkında (lisans, bileşenler, geliştirici)** (orta).

## Kararlar (kullanıcı)
- Rol atanmamış / yeni kullanıcı → **parolasız kiosk** (giremez, sadece kapat/yeniden başlat).
- Salt-okunur rol → parolayla girer, **Durum + Tanılama + Hakkında** görür, hiçbir şeyi değiştiremez.
- Tepsi kilidi → servis, yetkisiz kullanıcının tepsisini öldürülürse yeniden başlatır ve Çıkış'ı gizler (tam "öldürülemez" süreç mümkün değil).
- Lisans metnini ben hazırlarım.

## Roller
Üç rol, Windows hesabının **SID**'ine bağlı, `HKLM\SOFTWARE\GoodByeIO\Roles` altında (değer adı = SID, değer = `admin`|`viewer`|`blocked`).
- **admin**: tam kontrol. Parolayı ilk belirleyen hesap otomatik admin olur.
- **viewer**: parolayla girer; arayüzde yalnızca okur.
- **blocked**: hiç giremez.

**Geçiş (migration):** `Roles` hiç ayarlanmamışsa sistem *legacy* modda: doğru parolayı giren admin sayılır (bugünkü davranış), kimse "blocked" olmaz. Herhangi bir rol atanınca *strict* mod: atanmamış herkes **blocked**. Böylece mevcut kurulumlar yükseltmede kilitlenmez; sahibi rolleri atayınca strict'e geçer.

### Rol çözümü (serviste)
- Oturum → SID: `WTSQueryUserToken(session)` → `GetTokenInformation(TokenUser)` → `ConvertSidToStringSid` (yeni `Native/Win32` + küçük yardımcı). Oturum başına önbellek.
- `RoleStore` (yeni): `GetRole(sid)`, `SetRole`, `IReadOnlyList<(sid,role)> List()`, `bool IsConfigured`. Legacy/strict mantığı burada.
- `Setup` komutu çağıranın SID'ini **admin** yazar (sahibi tohumlar).

### Kilit davranışı (role göre)
**(Değişiklik 1 — hata düzeltmesi)** Kilit **yalnızca koruma aktifken** gelir: `LockRequired => Active`. "Windows ile başlat" bundan sonra sadece tepsinin pasifken de otomatik açılmasını kontrol eder (kilidi tetiklemez). Koruma aktifken servis kilit için tepsiyi her halükârda başlatır.
`SessionManager.OnLogon`: oturumu kilitle eğer `Active` (her rol; blocked parolasız).
- Kilit ekranı rolü `Status.Role`'dan okur:
  - `blocked`: parola alanı ve "parolamı unuttum" YOK; sadece kapat/yeniden başlat + "Bu bilgisayar yönetiliyor" mesajı.
  - `viewer`: parola alanı VAR, "parolamı unuttum" YOK (kurtarma = parolayı sıfırlamak, adminlik; viewer'a kapalı).
  - `admin`: parola + "parolamı unuttum" + güç.
- Parola doğruysa masaüstü açılır (Gezgin geri gelir). Fark, girince GoodByeIO arayüzünde ne yapabildikleri.

### Yetki sınırı (savunma derinliği)
Rol kontrolü sadece UI'da değil **serviste**. Yazma komutları (`Activate`, `Deactivate`, `Apply`, `Settings`, `ChangePassword`, `RegenRecovery`, `PrepareKey`, `RemoveKey`, `ClearLog`, `Uninstall`, `Update`, `SetRole`) **yalnızca admin**. Viewer için `Err.Forbidden` döner. Okuma (`Status`, `Devices`, `Checks`, `Log`, `Users`) admin+viewer. UI atlatılsa bile servis reddeder.

### Tepsi hayatta tutma + Çıkış gizleme
- `SessionManager.Watch`: tepsi çıkarsa, kilitliyken **veya** rol admin değilken yeniden başlat (mevcut kilit-guard mantığı genişler; SID çözümü eklenir).
- UI: `Status.Role != admin` ise tepsi menüsünde **Çıkış yok**; ayar dişlisi yok; Home salt-okunur.

### Arayüz (role göre)
- **admin**: bugünkü tam arayüz + yeni "Kullanıcılar ve roller" ve "Yazılım güncelleme" satırları.
- **viewer**: Home salt-okunur — büyük durum kartı tıklanamaz, grup/cihaz anahtarları pasif, "bekleyen değişiklik/Uygula" yok, üstte "Salt-okunur: değişiklik yapamazsınız" şeridi. Dişli yerine Tanılama + Hakkında'ya erişim. Çıkış yok.
- **blocked**: arayüze hiç ulaşamaz (kilitte kalır).

### Kurulumda / sonra rol atama
- Parola belirlendikten sonra (sahibi=admin) **Kullanıcılar sayfası**: yerel hesapları listeler (`Win32_UserAccount WHERE LocalAccount=true`, ad + SID + devre dışı mı), her birine rol (Admin/Viewer/Blocked, varsayılan Blocked; sahibinin kendi hesabı Admin ve kilitli). Kaydet → `RoleStore`. Bu sayfa Ayarlar'dan da açılır (admin).
- Yeni komutlar: `Users` (liste: ad, sid, rol), `SetRole` (sid, rol) — admin-only.

## Admin Çıkış = servisi durdur (Değişiklik 2)
Admin tepsiden **Çıkış** derse: "Koruma servisi durdurulacak, bilgisayar korumasız kalacak" uyarısı + parola onayı. Onayda yeni `StopService` komutu: admin+parola doğrular, koruma aktifse geri yükler (bloklar kalkar), pasif işaretler, DACL'i gevşetir, hem sertleştirme hem kilit politikalarını bırakır, sonra servisi durdurur; tepsi kapanır. Servis otomatik başlangıçlı olduğundan sonraki açılışta pasif olarak yeniden gelir. Yetkisiz roller Çıkış'ı zaten görmez.

## Hesap oluşturma / silme (Değişiklik 3)
Kullanıcılar sayfasında (admin), rol atamaya ek olarak:
- **Yeni hesap oluştur:** ad + parola + rol. Servis arka planda yerel hesabı açar (`net user <ad> <parola> /add`, gerekli ise gruba ekler) ve rolünü yazar. Oluşturduğu SID'leri `HKLM\SOFTWARE\GoodByeIO\Managed` altında işaretler.
- **Sil:** yalnızca **GoodByeIO'nun oluşturduğu** (Managed'daki) hesaplar silinebilir — `net user <ad> /delete` + profil klasörü ve `Win32_UserProfile` kaydı kaldırılır (veri kalıcı olmaz). Sahibinin mevcut hesapları **silinemez**, onlara yalnızca rol atanır (yanlışlıkla gerçek hesap silinmesini önlemek için — benim kararım).
- Yeni komutlar: `CreateUser(name, password, role)`, `DeleteUser(sid)` — admin-only; parola onayı ister. Parolalar düz metin olarak saklanmaz (Windows hesabına verilir, bizde tutulmaz).

## Yeni aygıt grupları (Değişiklik 4)
`Category` büyür: UsbStorage, CdDvd, Phones, Printers, **Network, Bluetooth, Camera, Audio**. Mekanizmalar mevcut motora eklenir; HID (klavye/fare) hiçbirinde engellenmez.

Yeni **sınıf-engeli (ClassBlock)** yeteneği: bir kategori, o sınıftaki **tüm mevcut ve sonradan takılacak** aygıtları devre dışı bırakır. Motor, `IDeviceControl.List()`'ten `DeviceInfo.Category`'ye göre eşleşen HID-olmayan aygıtları kapatır; kurcalama/aygıt-değişimi turunda yeni gelenleri de kapatır; geri yüklemede hepsini yeniden etkinleştirir (kayıt: `SOFTWARE\GoodByeIO\ClassDevices`, id→kategori). `DeviceClassifier` genişler: Net→Network, Bluetooth/BluetoothRadio→Bluetooth, Camera/Image→Camera.

Kategori mekanizmaları:
- **Network (Ağ/İnternet):** ClassBlock(Net) — tüm ağ bağdaştırıcılarını (Ethernet/Wi-Fi/USB) kapatır. Yerel servis adaptöre bağlı değil (named pipe), etkilenmez.
- **Bluetooth:** servis(`bthserv` durdur + Start=4) + ClassBlock(Bluetooth). **Uyarı:** Bluetooth klavye/fare kullanılıyorsa onlar da kesilir; grup kartında uyarı gösterilir.
- **Camera:** reg(`SOFTWARE\Policies\Microsoft\Camera\AllowCamera=0`, dword) + ClassBlock(Camera/Image) — dahili ve USB kameralar.
- **Audio (Ses: mikrofon + hoparlör):** servis(`Audiosrv` ve `AudioEndpointBuilder` durdur + Start=4). Mikrofon ve hoparlör birlikte susar (kullanıcı kararı).

Birim testleri: `DeviceClassifier` yeni sınıflar; motor ClassBlock apply/enforce/restore (FakeDevices ile), `bthserv`/`Audiosrv` servis kuralları, camera dword kuralı.

## Güncelleyici
Ayarlar → **Yazılım güncelleme** (admin) → zip seç → parola onayı → UAC. Akış (servis korumalı DACL yüzünden admin tek başına durduramaz, o yüzden servis devreye girer):
1. UI `Update` komutu gönderir (admin + parola + zip yolu). Servis: parolayı doğrular, zip'i `%TEMP%\GoodByeIO-update\`'e açar, `GoodByeIO.exe` var mı doğrular, DACL'i gevşetir (`ServiceSecurity.Apply(false)`, `_relaxed=true`), oradaki **geçici kopyayı** `--apply-update "<installdir>"` ile SYSTEM olarak başlatır, OK döner. UI "güncelleniyor, servis yeniden başlayacak" gösterir ve eski tepsi çıkar.
2. Geçici kopya (kilitli değil, DACL gevşek): `sc stop GoodByeIO` → bekle → `GoodByeIO.exe`(+`.config`) → installdir'e kopyala → `sc start GoodByeIO` → kurulu tepsiyi başlat → çık. Yeni servis açılınca korumayı ve DACL'i yeniden kurar.
- Zip bizim dağıtım zip'imiz biçiminde (kökte `GoodByeIO.exe`). Sürüm `Update` yanıtında eski→yeni olarak loglanır.
- Test edilemediği için en son yapılır; README'ye Güvenli Mod'da elle değiştirme yedeği yazılır.

## Hakkında
Ayrı **Hakkında sayfası** (admin+viewer): ürün adı + sürüm; **lisans** (aşağıdaki kısa özel lisans, TR+EN); "Üçüncü taraf açık kaynak bileşen: yok — yalnızca .NET Framework 4.8 (işletim sistemi bileşeni)"; **geliştirici: Sergen Çepoğlu, dev.sergencepoglu@gmail.com**. Zip'e `LICENSE.txt` eklenir.

Lisans özeti (taslak, onaya tabi): *GoodByeIO ücretsiz kullanılabilir. Kapalı kaynaktır. Satılamaz, kiralanamaz, ücret karşılığı dağıtılamaz; tersine mühendislik ve değiştirme yasaktır. Yazılım "olduğu gibi" sağlanır, garanti verilmez. © 2026 Sergen Çepoğlu.* (Tam metni TR+EN yazacağım.)

## Hedef dışı / sınırlar
- Tam "öldürülemez" süreç yok (servis yeniden başlatır).
- Bluetooth engeli BT klavye/fareyi de keser (uyarı gösterilir).
- Mikrofon ve hoparlör ayrı ayrı değil, tek "Ses" grubuyla kesilir (kullanıcı kararı).
- Ağ engeli tüm adaptörleri kapatır (yerel ağ dahil).
- Hesap silme yalnızca GoodByeIO'nun oluşturduğu hesaplara uygulanır.
- Güncelleyici ve roller Güvenli Mod'da aşılabilir (kabul edildi).
- Alan (domain) hesapları: SID yine çalışır ama kurulum listesi yerel hesapları gösterir; domain kullanıcıları "atanmamış = blocked" olur.

## Yaklaşım
Tek mantıklı mimari: roller SID bazlı HKLM'de, serviste çözülür ve yazma komutları serviste role göre reddedilir; UI sadece görünümü ayarlar. Alternatif (rolü yalnızca UI'da zorlamak) reddedildi — UI atlatılırsa güvenlik çöker.

## Builder'a bırakılan
Tam metinler (lisans TR+EN, yeni arayüz dizeleri), yerleşim ölçüleri, kullanıcı listesinde devre dışı/sistem hesaplarının elenmesi.

## Doğrulama
- Birim: `RoleStore` (legacy/strict, default blocked, admin tohumu), rol-gated komut reddi (`CommandHandler` viewer → Forbidden), zip doğrulama (kökte exe).
- VM: viewer hesabıyla gir → Home pasif, Çıkış yok, tepsi öldürülünce geri gelir; blocked hesapla gir → parolasız kilit, sadece güç; admin → tam; Kullanıcılar sayfasından rol değiştir; güncelleyici ile yeni zip uygula → sürüm artar; Hakkında'da lisans/geliştirici görünür.
