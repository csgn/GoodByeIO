# GoodByeIO v3.2 — Kullanıcıya özel engel profilleri

Önceki tasarımların üzerine gelir. Boyut: **proje**.

## Amaç / neden
Bugün tek ortak profil (neyin engelleneceği) tüm kullanıcılara uygulanıyor. Sahibi, her kullanıcının kendi engel listesine sahip olmasını istiyor: tamirci hesabında her şey kapalı, kendi hesabında açık.

## Kritik kısıt (neden "aktif kullanıcı")
Engelleme yöntemlerinin çoğu makine geneli (HKLM servis `Start=4`, çıkarılabilir depolama/kamera/ekran politikaları, `pnputil` cihaz devre dışı). Aynı anda iki kullanıcıya farklı engel uygulanamaz. Bu yüzden model: **profil kullanıcı başına saklanır; servis o an fiziksel konsolda aktif olan kullanıcının profilini uygular.** Kullanıcı değişince (logon/unlock/console connect/switch) aktif profili yeniden hesaplar ve uygular.
- Normal kullanımda (tek seferde bir kişi) herkesin kendi listesi olur.
- Sınır (kabul edildi): aynı anda iki oturum açıksa yalnızca aktif konsol kullanıcısınınki geçerli; geçişte birkaç saniye örtüşme.

## Kararlar (kullanıcı)
- Aktif kullanıcıya göre uygula.
- Ana menüde üstte **kullanıcı seçici**; admin seçtiği kullanıcının engellerini düzenler. Viewer yalnızca kendi profilini salt-okunur görür.

## Veri modeli
- **ProfileStore** (yeni): `HKLM\SOFTWARE\GoodByeIO\Profiles` altında değer çiftleri `<sid>|c` (kategoriler csv) ve `<sid>|d` (cihaz id'leri). Özel `default` sid'i, profili olmayan/atanmamış kullanıcılar için.
  - `Profile Get(string sid)` (yoksa `Default`), `void Set(string sid, Profile)`, `Profile Default get/set`, `IReadOnlyList<string> Sids()`.
- **Migration:** ProfileStore boşsa, mevcut `Config.Profile` → `Default` olarak taşınır (bugünkü davranış korunur). `Config.Profile` artık yalnızca geçişte okunur; profil yazımı ProfileStore'a gider. `Config` yine `Active` (global aç/kapa), ayarlar, usbkey tutar.

## Servis — aktif kullanıcı
- `Win32.WTSGetActiveConsoleSessionId()` eklenir → aktif konsol oturumu → `SessionUserSid` → aktif SID.
- Servis `ActiveProfile()` = `ProfileStore.Get(aktifSID)`. Oturum değişiminde (`OnSessionChange` tüm sebepler + ilk başlangıç) yeniden hesaplar; `Active` ise `engine.Sync(ActiveProfile())`.
- **TamperWatcher** artık `Func<Profile>` sağlayıcıdan aktif profili okur (bugünkü `_store.Current.Profile` yerine). Enforce ve repair aktif profile göre çalışır.

## CommandHandler
- Yeni/uyarlanan komutlar (admin):
  - `GetProfile` (Sid) → o kullanıcının kategorileri+cihazları (`Response.Categories/Devices`).
  - `Apply` (Sid, Categories, Devices) → o kullanıcının profilini ProfileStore'a yazar; Sid aktif kullanıcı ve `Active` ise `engine.Sync` ile hemen uygular, değilse yalnızca kaydeder.
  - `Activate` → `Active=true`; aktif kullanıcının profilini uygular. `Deactivate` → global geri al.
- `Status`: `Active` (global) + `Categories/Devices` = aktif kullanıcının profili (özet için) + `ActiveSid` + `ActiveUserName`. Viewer için `Apply` yine reddedilir; `GetProfile` kendi SID'i için okunabilir, başkası için admin gerekir.
- Rol kuralları değişmez (yazma = admin). `GetProfile` başkasının profili için admin ister; kendi SID'i için viewer da okuyabilir.

## Arayüz (Home)
- Üstte **kullanıcı seçici** (admin): `Users` listesinden; seçilen kullanıcının profili `GetProfile` ile yüklenir; grup/cihaz değişiklikleri "Uygula" ile o kullanıcıya yazılır (`Apply` + Sid). Varsayılan seçim: aktif kullanıcı.
- Hero (aç/kapa) global `Active` kalır.
- Viewer: seçici gizli; kendi profilini salt-okunur görür (bugünkü salt-okunur davranış).
- "default" profili de seçicide "Diğer / atanmamış kullanıcılar" olarak düzenlenebilir.

## Hedef dışı / sınırlar
- Aynı anda birden çok aktif oturumda bağımsız engel yok (aktif konsol kullanıcısınınki geçerli).
- Active (koruma aç/kapa) global kalır; kullanıcıya özel olan sadece engel listesidir.

## Yaklaşım
Profil tek yerine SID→profil sözlüğü olur; `ShieldEngine.Sync(Profile)` zaten profil alıyor, değişmez. Servis aktif konsol kullanıcısını izleyip onun profilini uygular. Alternatif (HKCU politikalarıyla gerçek eşzamanlı per-user) reddedildi: yöntemlerin çoğunun HKCU karşılığı yok (servis Start, pnputil), tutarsız olurdu.

## Doğrulama
- Birim: `ProfileStore` (get/set/default/migration), `CommandHandler` GetProfile/Apply-with-sid (admin yazar, viewer kendi profilini okur/başkasını yazamaz), aktif-profil sağlayıcıyla Activate doğru profili uygular.
- VM: iki hesap; her birine farklı profil ata; tamirci hesabına gir → onun engelleri; sahibine gir → onunki; kullanıcı değişince engeller değişir. Admin Home'da seçiciyle her kullanıcının listesini düzenler; viewer kendi listesini salt-okunur görür.
