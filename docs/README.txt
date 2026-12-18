GoodByeIO 4.8.2
===============

v4.8.2
  - Klasör anahtarını kapatıp açmak artık değişiklik sayılmaz.
  - Kaydırma yumuşak; kaydırma çubuğu sürüklenirken içerik anında hareket eder.
  - Listelerin sonunda boşluk bırakılır, son kart kesilmez.
  - Kullanıcı sözleşmesi Hakkında sayfasında da okunabilir.

v4.8.1
  - Kaldırdıktan sonra yeniden kurulum, başka bir hesapta açık kalan tepsi yüzünden başarısız olmaz.

v4.8.0
  - Yeni kısıtlama ekranı: Aygıtlar / Programlar / Dosyalar sekmeleri; anahtar açık = hesap kullanabilir.
  - Hazır ayarlar (Serbest, Tamirci, Sıkı); yeni hesap oluştururken seçilebilir.
  - Kapalı bir aygıt grubunda tek tek aygıtlara izin verilebilir.
  - Sistem araçları (cmd, PowerShell, kayıt defteri, Görev Yöneticisi, betikler) ayrı ayrı açılabilir.
  - Giriş yapamayan hesapta ayar gösterilmez.

v4.7.6
  - Kurulumdan önce kullanıcı sözleşmesi gösterilir; kabul edilmeden kurulmaz.

v4.7.5
  - "Engellenen işlem" uyarısı yalnız engellenen hesaba gösterilir; yönetici bunu tanılama kaydında görür.

v4.7.4
  - Güncellemeden sonra "Yeniden başlat" eski kopyayı gerçekten kapatır; oturum başına tek kopya çalışır.
  - Bellek çıkarılınca gelen uyarı görünür (Gezgin yeniden başladıktan sonra gösterilir).
  - Klasör listesinde yöneticinin yolu yerine "Hesabın kendi klasörü" yazar.

v4.7.3
  - İzinli klasörler için masaüstüne kısayol konur (Windows diski kapalıyken de açılır). Masaüstü her
    zaman okunabilir kalır.
  - Bellek çıkarılınca kısıtlı hesap masaüstünde kalır; yalnızca giriş yapamayan hesap kilit ekranına döner.
  - "&" içeren yazılar doğru görünür.

v4.7.2
  - Disk gizleme, koruma geri geldiğinde de Gezgin yenilenerek uygulanır; gizli diskin simgesi (ve
    "Özellikler" penceresi) görünmez.
  - USB sorusu her takışta bir kez sorulur (giriş ekranında yanıtladıysanız masaüstünde tekrar çıkmaz).
  - Koruma geri gelince yönetici olmayan açık oturumlar giriş ekranına döner.
  - Lisans artık Apache 2.0.
  - Giriş ekranındaki alt düğmeler ortalandı.
  - Koruma bellekle durdurulunca bellek yeniden bağlanır ve görünür.
  - Disk gizleme değişince o kullanıcının Gezgin'i yenilenir (açık klasör pencereleri kapanır).
  - "Koruma yeniden açık" yalnızca sağ alttaki bildirimle söylenir.

v4.7.1
  - "Komut satırını engelle" anahtarı diğerleriyle aynı yönde: açık = engelli. Kayıtlı ayarlar değişmez.

v4.7
  - Anahtar/Master USB takılınca: "takılı kaldığı sürece durdur" (çıkarınca koruma geri gelir ve uyarır),
    "korumayı tamamen durdur", "parolayı sıfırla" ya da "yoksay".
  - Koruma açıkken ya da duraklatılmışken kısıtlı kullanıcı anahtar belleğini okuyamaz ve yazamaz.
  - Sorun giderme ekranı her açık oturuma ne uygulandığını gösterir.

v4.6
  - Master USB'deki .goodbyeio klasörüne daha yeni bir güncelleme zip'i koyarsanız, yönetici oturumunda
    güncellemek isteyip istemediğiniz sorulur (parola gerekir).

v4.5.1
  - Master USB'yi oluştururken artık "Master USB takıldı" sorusu çıkmaz.

v4.5
  - Sorun giderme: Ayarlar > Sorun giderme (servis kapalıyken de açılır). Servisi, korumayı, sürümü,
    hesabın rolünü ve son hataları denetler, servisi başlatır, rapor kopyalar.

v4.4.1
  - Servis çalışmıyorsa pencereden "Servisi başlat" ile (yönetici onayıyla) başlatılabilir.

v4.4
  - "Anahtar oluştur" ayrı bir işlem değil: Master USB oluşturunca anahtar da oluşur (Ayarlar > Master USB).
  - Master USB takılınca artık kendiliğinden bir şey yapılmaz: masaüstünde ve giriş ekranında ne yapmak
    istediğiniz sorulur.
  - Güncellemeden sonra tepsi simgesinin kaybolması düzeltildi.
  - Master USB sihirbazı: tüm hesaplar, yalnızca varsayılan ayar ya da bir hesabın ayarını kopyala.
  - Master USB ayarları parolanızla şifrelenir; anahtar dosyası o belleğe bağlı olarak şifrelenir.
    "Master USB'yi kaldır" bellekteki GoodByeIO dosyalarını siler.
  - USB bellek bölümleri artık "Telefonlar ve kameralar" altında görünmez.
  - Koruma kapalıyken aygıtlarda "Engellenecek" yazar.
  - Master USB dosyaları bellekte tek bir .goodbyeio klasöründe durur; kurulum betiği install.bat.
    Daha önce oluşturduğunuz belleğin kökündeki eski dosyaları silip Master USB'yi yeniden oluşturun.
  - Güncellemede pencere artık kapanmaz: "Güncelleniyor" ve ardından "Programı yeniden başlat" gösterilir.
    Kısıtlı hesapların tepsisi sessizce yenilenir. (4.3.x'ten bu sürüme geçerken eski davranış görülür.)

v4.3.1
  - USB bellekler artık listeleniyor (sürücü sorgusu her zaman hata veriyordu).
  - Koruma kapanınca yazıcı, ses ve Bluetooth hizmetleri yeniden başlatmaya gerek kalmadan açılıyor.
  - İzin sırası bozuk klasörlerde engel artık eklenip kaldırılabiliyor.

v4.3
  - İnternetten güncelleme: Ayarlar > Yazılım güncelleme sayfası GitHub'daki sürümleri denetler;
    "İndir ve güncelle" ile parolanızı girerek kurarsınız. İnternet yoksa yalnızca bunu söyler.
  - Online update: the Software update page checks GitHub releases; "Download and update" installs it.

v4.2.2
  - Kullanıcılar sayfasında kendi yönetici hesabınız en üstte ve ayarsız görünür. Başka bir hesabı
    yönetici yapmak onay ister.
  - Giriş ekranına "Oturumu kapat" eklendi. "Engelli" rolünün adı "Giriş yapamaz" oldu ve bu ekranda
    artık parola istenmiyor.

v4.2.1
  - Klasör kısıtlaması olan hesapta Windows diski (C:) Gezgin'de gizlenir ve gezinmeye kapanır.
    C: diski "Gizlenen diskler"den de seçilebilir. Değişiklik o hesabın sonraki oturumunda görünür.
  - Ekran görüntüsü engeli artık Ekran Alıntısı Aracı'nı, Oyun Çubuğu'nu ve Adım Kaydedici'yi de kapatır.
    Üçüncü taraf araçlar için "İzinli programlar" listesini kullanın; sanal makinede ana makinenin
    ekran görüntüsü engellenemez.

v4.2
  - Yenilenen program / klasör / disk seçimi (arama, simgeler, sürükle-bırak) ve açılır listeler.
  - Redesigned program / folder / disk picker (search, icons, drag and drop) and drop-down lists.

v4.1
  - Güncelleme (internetsiz): Ayarlar > Yazılım güncelleme > yeni sürümün .zip dosyasını seçin
    veya sayfaya sürükleyin, "Güncelle"ye basıp parolanızı girin. Ayarlar korunur; yeni sürüm
    açılmazsa eskisi geri yüklenir. Sonuç C:\ProgramData\GoodByeIO\goodbyeio.log dosyasına yazılır.
  - Update (offline): Settings > Software update > pick or drop the new .zip and press "Update".
    Settings are kept; if the new version does not start, the previous one is restored.
  - Yenilenen bilgi ekranı / redesigned information screen.

v4.0 — TR
  - Yönetici hesapları tüm kısıtlamalardan muaftır. Diğer hesaplar "Kısıtlı" sayılır.
  - Her kullanıcıya ayrı ayar: aygıt grupları (mikrofon ve kamera ayrı), izinli programlar,
    izinli klasörler, gizli diskler, komut satırı ve sistem araçları (varsayılan kapalı).
  - Varsayılan profilde tüm aygıt grupları (ağ ve ses dahil) engellidir; koruma açmadan önce
    "Yeni / diğer hesaplar" ve her kullanıcı için seçimleri gözden geçirin.
  - Kısıtlı kullanıcı girişte şifresiz bilgi ekranı görür ve "Devam et" ile masaüstüne geçer.
  - Master USB: Ayarlar > USB kilit açma anahtarı > "Master USB oluştur". Diğer bilgisayarda
    .goodbyeio klasöründeki install.bat dosyasını çalıştırın. Bellek parola özetini taşır ve kilidi açar; anahtar gibi saklayın.
    Korumanın açık olduğu bir bilgisayara takılırsa korumayı kapatır ve parolayı sıfırlar.

v4.0 — EN
  - Admin accounts are exempt from every restriction. All other accounts are "Restricted".
  - Per user: device groups, allowed programs, allowed folders, hidden disks, command line and
    system tools (off by default). The default profile blocks all device groups, network and audio included.
  - Restricted users see an information screen at sign-in and continue without a password.
  - Master USB: unlock key + installer + settings; run .goodbyeio\install.bat on the other PC.

Known limits (v4) / Bilinen sınırlar
  - Yasak program bir an görünüp kapanabilir; Microsoft Store uygulamaları program listesinde
    yoktur ve engellenmez. / A blocked program may flash briefly; Store apps are not covered.
  - Klasör engeli NTFS izniyle yapılır; yönetici veya Güvenli Mod atlatabilir.
  - Masaüstü/Belgeler OneDrive'a yönlendirilmişse OneDrive klasörünü "Klasör ekle" ile seçin.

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
