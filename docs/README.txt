GoodByeIO 3.1.0
===============

EN — Blocks data ports (USB storage, CD/DVD, phones/cameras, printers) so data cannot be copied off
this PC while it is at a repair shop or used by someone else. Keyboards and mice are never blocked.

Install
  1. Run GoodByeIO.exe and click "Install" (administrator approval required once).
     It installs to C:\Program Files\GoodByeIO and registers the "GoodByeIO Protection Service".
  2. Create a password and store the recovery key that is shown once.
  3. Click the shield card to turn protection on. Group blocking also covers devices plugged in later.

Sign-in lock: while "Start with Windows" is on (default), every sign-in shows a full-screen lock
before the desktop. While locked, Explorer, Run, Command Prompt, Registry Editor and Task Manager
are unavailable; they return after unlocking.

Forgot your password?  Use the recovery key ("Forgot password?").
Lost the recovery key too?  Plug in the GoodByeIO USB unlock key (Settings > USB unlock key).
  It turns protection off, unlocks, resets the password and lets an administrator stop/uninstall the service.
Uninstall:  Settings > Uninstall GoodByeIO (password required).

Requirements: Windows 10 / 11, .NET Framework 4.8 (built in). Per-device blocking needs Windows 10 2004+.

TR — Bilgisayar tamirdeyken veya başkası kullanırken veri çıkışını engeller: USB depolama, CD/DVD,
telefon/kamera ve yazıcı. Klavye ve fare asla engellenmez.

Kurulum
  1. GoodByeIO.exe'yi çalıştırın ve "Kur"a tıklayın (bir kez yönetici onayı gerekir).
     C:\Program Files\GoodByeIO altına kurulur ve "GoodByeIO Protection Service" servisini kaydeder.
  2. Parola oluşturun; bir kez gösterilen kurtarma anahtarını saklayın.
  3. Korumayı açmak için kalkan kartına tıklayın. Grup engeli sonradan takılan cihazları da kapsar.

Giriş kilidi: "Windows ile başlat" açıkken (varsayılan) her oturum açılışında masaüstünden önce tam
ekran kilit gelir. Kilitliyken Gezgin, Çalıştır, Komut İstemi, Kayıt Defteri Düzenleyicisi ve Görev
Yöneticisi kullanılamaz; kilit açılınca geri gelir.

Parolayı mı unuttunuz?  Kurtarma anahtarını kullanın ("Parolanızı mı unuttunuz?").
O da mı kayıp?  GoodByeIO USB kilit açma anahtarını takın (Ayarlar > USB kilit açma anahtarı).
  Korumayı kapatır, kilidi açar, parolayı sıfırlar ve yöneticinin servisi durdurup kaldırmasına izin verir.
Kaldırma:  Ayarlar > GoodByeIO'yu kaldır (parola gerekir).

Known limits / Bilinen sınırlar: a determined administrator (Safe Mode, taking ownership, removing the
disk) can still get around it; use BitLocker for disk-level protection. / Kararlı bir yönetici (Güvenli
Mod, sahiplik alma, diski sökme) yine atlatabilir; disk düzeyi koruma için BitLocker kullanın.

v3 — Users & roles, more device groups, updater
  - Roles per Windows account: Admin (full), View only (sees status, cannot change),
    Blocked (cannot sign in). Set them in Settings > Users & roles. Until you assign
    roles, the app stays single-password (everyone admin), so upgrades don't lock anyone out.
  - Create/delete local accounts from Users & roles (deleting a GoodByeIO-created account
    also removes its data).
  - New blockable groups: Network/Internet, Bluetooth, Camera, Audio (mic + speakers).
    Bluetooth blocking also disables Bluetooth keyboards/mice.
  - Lock only appears while protection is active.
  - Admin tray > Exit stops the protection service (with a warning).
  - Settings > Software update: pick a new .zip to update. If it fails, replace
    GoodByeIO.exe in C:\Program Files\GoodByeIO in Safe Mode.
  - About: version, license, developer (Sergen Çepoğlu).

v3 — Kullanıcılar/roller, daha fazla aygıt grubu, güncelleyici
  - Windows hesabı başına rol: Yönetici (tam), Yalnızca görüntüle (durumu görür,
    değiştiremez), Engelli (giriş yapamaz). Ayarlar > Kullanıcılar ve roller'den atayın.
    Rol atamadıkça tek parolalı kalır (herkes yönetici), yükseltme kimseyi kilitlemez.
  - Kullanıcılar sayfasından yerel hesap oluşturma/silme (GoodByeIO'nun oluşturduğu hesabı
    silmek verilerini de kaldırır).
  - Yeni gruplar: Ağ/İnternet, Bluetooth, Kamera, Ses (mikrofon + hoparlör). Bluetooth
    engeli Bluetooth klavye/fareyi de kapatır.
  - Kilit yalnızca koruma aktifken gelir.
  - Yönetici tepsi > Çıkış, koruma servisini durdurur (uyarıyla).
  - Ayarlar > Yazılım güncelleme: yeni .zip seçip güncelleyin. Başarısız olursa Güvenli
    Mod'da C:\Program Files\GoodByeIO içindeki GoodByeIO.exe'yi değiştirin.
  - Hakkında: sürüm, lisans, geliştirici (Sergen Çepoğlu).

v3.1 — Screenshot block + monitoring notifications
  - New "Screenshots" group: blocks Print Screen / Win+Shift+S and disables the Snipping
    Tool while active. Best effort — screen-sharing apps, a phone camera or a VM host can
    still capture; the key block works only while the tray runs in that session.
  - Background monitoring shows a desktop notification when protection turns on
    ("monitoring and logging mode") and when a blocked action is detected (at most once a
    minute). Driver-level blocks (USB storage/CD) do not raise an event.

v3.1 — Ekran görüntüsü engeli + izleme bildirimleri
  - Yeni "Ekran görüntüsü" grubu: aktifken Print Screen / Win+Shift+S engellenir ve Ekran
    Alıntısı Aracı kapatılır. En iyi çaba — ekran paylaşımı uygulamaları, telefon kamerası
    veya sanal makine ana makinesi yine yakalayabilir; tuş engeli yalnızca tepsi o oturumda
    çalışırken iş görür.
  - Arka plan izleme: koruma açılınca ("izleme ve kayıt modunda") ve engellenen bir işlem
    algılanınca (dakikada en çok bir) masaüstü bildirimi çıkar. Sürücü seviyesi engeller
    (USB bellek/CD) olay üretmez.
