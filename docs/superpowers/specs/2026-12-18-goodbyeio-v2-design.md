# GoodByeIO v2 — Tasarım eki (kullanıcı istekleri, soru sorulmadan önerilen ayarlarla)

Bu ek, `2026-12-18-teslim-modu-design.md` üzerine gelir; çelişkide bu ek geçerlidir.

## İstekler (kullanıcıdan)
- Ad: **GoodByeIO**. Modern, kurumsal arayüz; ikonlar.
- Cihaz seçince hemen uygulanmasın; **Uygula** demeden hiçbir şey değişmesin (seçince bağlantı kopma hatası).
- Tek buton ile **Aktif/Pasif**; geçişte adım adım yükleme ekranı (uygulanıyor / geri alınıyor).
- i18n: İngilizce varsayılan, Türkçe; sistem diline göre otomatik.
- Grup bazlı engel, sonradan takılacak cihazları da kapsar.
- Tepsi ikonu aktif/pasife göre değişir.
- Özel başlık çubuğu: sağ üstte Ayarlar + Kapat. Pencere taşınamaz; görev çubuğunun konumuna (alt/üst/sol/sağ) göre kendini hizalar.
- Dışarıdan (regedit vb.) değişikliğe karşı arka planda izleyici servis. Windows ile başlama ayarı. Başka kullanıcıyla girişte de çalışır.
- Otomatik başlatma açıkken Windows girişinde parola sorulur; masaüstüne geçilemez, Görev Yöneticisi açılamaz.
- Parola unutulursa **kurtarma anahtarı**; o da unutulursa programdan hazırlanan **USB anahtar** ile koruma kapatılır.

## Mimari
- Tek exe, üç mod: `--service` (LocalSystem Windows servisi: tüm yetkili işler), tepsi arayüzü (varsayılan, yönetici gerektirmez), `--install` / `--uninstall` (yönetici).
- Arayüz ↔ servis: yerel named pipe `GoodByeIO`, satır başına JSON. Ağdan erişim reddedilir.
- Servis, her oturum açılışında (hangi kullanıcı olursa olsun) tepsiyi o oturumda başlatır; kilit gerekiyorsa oturumu kilitli işaretler. Kilitliyken tepsi kapatılırsa servis yeniden başlatır.
- Parola, kurtarma anahtarı ve kilit sayacı serviste (HKLM\SOFTWARE\GoodByeIO, SYSTEM yazabilir, Yöneticiler sadece okur).

## Davranış (benim kararlarım)
- **Profil**: hangi grupların ve hangi tek cihazların engelleneceği. Pasifken profil sadece kaydedilir; Aktifken Uygula farkı uygular.
- Grup engeli: sürücü servisi kapatma + Windows çıkarılabilir depolama politikası (USB'ye çıkarılabilir disk politikası eklendi) → yeni takılan cihazlar da engelli.
- Pencereyi açmak parola ister; açıkken verilen oturum belirteci (15 dk) ile işlemler yapılır. **Pasife geçmek ve Çıkış her zaman parolayı yeniden ister.**
- Giriş kilidi (v2.1, kullanıcı kararı): **"Windows ile başlat" açıksa her oturum açılışında**, koruma pasif olsa bile; ayrı kilit ayarı yok. Servise ulaşılamazsa kilit kendini açmaz. Kilitliyken o oturumda Gezgin kapalı tutulur, `DisableRegistryTools`, `NoRun`, `DisableCMD` da geçici açılır ve kilit kalkınca geri alınır. Ayrıca: tam ekran tüm monitörlerde, Win/Alt+Tab/Alt+F4/Ctrl+Esc/Ctrl+Shift+Esc tuşları engelli, makine politikası `DisableTaskMgr=1`. Ctrl+Alt+Del Windows tarafından engellenemez (ekranda Görev Yöneticisi seçeneği devre dışı olur).
- Kurcalama koruması (varsayılan açık): servis kayıt anahtarı değişikliklerini anında (RegNotifyChangeKeyValue) + 3 sn yoklama ile geri alır; kendi ayarlarını bellekteki doğru kopyadan geri yazar; servis DACL'i Yöneticilerin durdurmasını engeller; çökme/sonlandırmada servis otomatik yeniden başlar.
- Kurtarma anahtarı: ilk parola belirlemede üretilir, bir kez gösterilir (kopyala / dosyaya kaydet). Parola sıfırlamaya yarar. Ayarlardan yenilenebilir (parola gerekir).
- USB anahtar: sadece pasifken hazırlanır; USB'nin donanım kimliği + kök dizinde `GoodByeIO.key` (32 bayt gizli, serviste yalnızca SHA-256'sı). Aktifken bu USB takılınca servis USB depolamayı o an için açar, dosyayı doğrular; geçerliyse korumayı kapatır, tüm kilitleri açar, parolayı sıfırlar (bir sonraki açılışta yeni parola istenir). Geçersizse engeli hemen geri koyar. (v2.1) Geçerli anahtar ayrıca servis korumasını (DACL) servis yeniden başlayana kadar kaldırır: yönetici servisi durdurup kaldırabilir.
- Kaldırma: Ayarlar → Kaldır (parola) → servis her şeyi geri alır ve kendini durdurulabilir yapar → yönetici onayıyla kaldırılır.
- CLI (`/on` vb.) kaldırıldı; yerini servis aldı.

## Sınırlar (bilinen)
- Yönetici yetkili, kararlı biri (güvenli mod, sahiplik alma, diski sökme) yine atlatabilir; amaç bunu zorlaştırmak.
- Tek tek cihaz engelleme Windows 10 2004+ (`pnputil`) gerektirir.
