# GoodByeIO v2.1 — VM test listesi

> Sadece VM'de, anlık görüntü (snapshot) alarak test edin. Giriş kilidi ve kurcalama koruması kendinizi dışarıda bırakabilir; kurtarma anahtarını not edin.

## Kurulum
1. Snapshot al. `GoodByeIO.exe`'yi çalıştır → tepside kalkan çıkar, pencere görev çubuğunun yanında açılır, "Kur" → UAC onayı.
2. Kurulum sonrası pencere yeniden açılır → parola oluştur → **kurtarma anahtarını kaydet** (Kopyala / Dosyaya kaydet) → "Sakladım" → Devam.
3. `services.msc`: "GoodByeIO Protection Service" çalışıyor, başlangıç Otomatik.

## Arayüz
4. Pencere taşınamıyor (sürükleme yok, Alt+Space → Taşı çalışmıyor). Görev çubuğunu sola/sağa/üste al → pencere ona göre hizalanır.
5. Sağ üstte Ayarlar ve Kapat. Kapat/Esc → tepside kalır; tekrar açınca **parola sorar**.
6. Dil: Windows dili Türkçe ise Türkçe, değilse İngilizce. Ayarlar → Dil değişince arayüz ve tepsi menüsü değişir.

## Gruplar ve cihazlar
7. USB bellek tak → USB depolama kartında görünür. Cihaz anahtarına basmak **hemen uygulamaz**; altta "N bekleyen değişiklik — Vazgeç / Uygula" çıkar. Vazgeç geri alır.
8. Grup açıkken cihaz satırları "Grup ile engelli", cihaz anahtarları pasif.
9. Klavye ve fare kartı her zaman "izinli", anahtarı yok.

## Aktif / Pasif
10. Kalkan kartına tıkla → koyu yükleme ekranı, adımlar tek tek (USB depolama engelleniyor, ... Kurcalama koruması başlatılıyor) → yeşil tik. Tepsi ikonu **yeşil**, kart yeşil.
11. Yeni bir USB bellek tak → açılmamalı (grup engeli sonradan takılanları kapsar). CD ISO → okunmamalı. Yazıcı → Spooler durmuş. Telefon MTP → aktarım yok. **Windows 11 Home'da MTP sonucunu not et.**
12. Kart tekrar tıkla → parola penceresi → "geri alınıyor" adımları → ikon gri, her şey eski haline.

## Kurcalama koruması
13. Aktifken regedit ile `HKLM\SYSTEM\CurrentControlSet\Services\USBSTOR\Start` = 3 yap → birkaç saniye içinde 4'e döner (Tanılama → Log: "Tamper detected").
14. `HKLM\SOFTWARE\GoodByeIO` altını değiştirmeyi dene (yönetici) → yazma reddedilir.
15. Yönetici cmd: `sc stop GoodByeIO` → erişim reddedilir. Görev Yöneticisi'nden servisi sonlandır → servis kendiliğinden yeniden başlar.

## Giriş kilidi ve çoklu kullanıcı
16. "Windows ile başlat" açık, koruma **pasif** iken yeniden başlat → oturum açınca tam ekran kilit (tüm monitörler). Görev çubuğu/Başlat yok (Gezgin kapalı). Win, Win+R, Alt+Tab, Alt+F4, Ctrl+Esc, Ctrl+Shift+Esc çalışmaz. Ctrl+Alt+Del ekranında Görev Yöneticisi pasif. Kilit açılınca Gezgin geri gelir; cmd, regedit, Çalıştır, Görev Yöneticisi yeniden açılır.
16b. Kilitliyken servisi bir şekilde sonlandırmayı dene → kilit **açılmamalı**, servis kendini yeniden başlatmalı.
17. Yanlış parola ×3 → 30 sn bekleme. Doğru parola → masaüstü.
18. Kilitte "Parolanızı mı unuttunuz?" → kurtarma anahtarı + yeni parola → açılır.
19. İkinci (standart) bir kullanıcı oluştur, onunla gir → kilit ve engeller onda da geçerli; tepsi onda da çalışır.
20. Ayarlar → "Windows ile başlat" kapat → yeniden başlat → kilit gelmez, tepsi otomatik açılmaz (engeller aktifse yine geçerli).

## USB kurtarma anahtarı
21. Pasifken Ayarlar → USB kilit açma anahtarı → sürücü seç → Anahtar oluştur (sürücüde gizli `GoodByeIO.key`).
22. Aktif et, yeniden başlat, kilit ekranındayken anahtar USB'yi tak → ~10–25 sn içinde koruma kapanır, kilit açılır, parola sıfırlanır (sonraki açılışta yeni parola istenir). Ardından yönetici cmd: `sc stop GoodByeIO` **çalışmalı**.
23. Başka (anahtarsız) bir USB takmak hiçbir şeyi açmaz.

## Kaldırma
24. Ayarlar → GoodByeIO'yu kaldır → parola → UAC → servis ve dosyalar silinir, tüm engeller geri alınır.

Sonuçları (özellikle 11, 13–16, 22) Tanılama → Log "Kopyala" ile bana iletin.

## v2.2 — ek testler
25. Kiosk (koruma aktif + Windows ile başlat) iken Windows kilidini aç (Win+L → çöz): GoodByeIO kilidi yeniden gelmeli. Oturumu kapatıp tekrar gir: yine kilit.
26. Kilit ekranında "Bilgisayarı kapat" ve "Yeniden başlat" düğmeleri çalışmalı (kullanıcı mahsur kalmamalı).
27. Kilitliyken Ctrl+Shift+Esc → Görev Yöneticisi açılmamalı.
28. Koruma AKTİF iken: Ayarlar > Hesaplar > Diğer kullanıcılar sayfası gizli olmalı; "Bu bilgisayara başka birini ekle" ve Microsoft hesabı ekleme engelli olmalı. Koruma KAPATILINCA bu kısıtlar kalkmalı (eski ayara dönmeli).
29. Yeni bir Windows hesabı (komut satırından) açılırsa, o hesapla girişte de kiosk kilidi gelmeli (koruma makine geneli).
30. Servis kurulu değilken programı aç: sarı uyarı kartı ("henüz kurulu değil, yönetici onayıyla kurun") görünmeli.
31. Servisi (DACL korumalıyken) öldürmeye çalış: kısa sürede kendini yeniden başlatmalı (tekrarlı denemelerde de).

## v3 — roller, hesaplar, yeni gruplar, güncelleyici
32. Kurulumda parola+kurtarma sonrası "Kullanıcılar ve roller" sayfası gelir; roller atanır veya atlanır.
33. Rol atandıktan sonra: Viewer hesabıyla gir → parolayla açılır ama arayüz salt-okunur (hero/kartlar pasif, "salt-okunur" şeridi, Çıkış ve dişli yok; Tanılama/Hakkında erişilebilir). Viewer tepsiyi öldürürse servis geri başlatır.
34. Blocked hesabıyla gir → kilit ekranında parola alanı yok, sadece kapat/yeniden başlat ve "yönetiliyor" mesajı.
35. Viewer/Blocked serviste yazma komutlarını çağıramaz (UI atlatılsa bile reddedilir).
36. Kullanıcılar sayfasından yeni hesap oluştur (ad+parola+rol) → Windows hesabı açılır, o rolle. Sil → hesap ve verisi kalkar. Sahibinin mevcut hesabı silinemez (Sil düğmesi yok).
37. Yeni gruplar: Ağ aç → internet/LAN gider; Kamera aç → kamera çalışmaz; Ses aç → mikrofon+hoparlör susar; Bluetooth aç → BT gider (BT klavye/fare uyarısı). Kapatınca hepsi geri gelir. Koruma aktifken sonradan takılan ağ/kamera/BT aygıtı da kapatılır.
38. Lock: koruma KAPALIyken giriş kilit sormaz; AÇIKken sorar.
39. Admin tepsi > Çıkış → "servis durdurulacak" uyarısı + parola → servis durur, tepsi kapanır.
40. Ayarlar > Yazılım güncelleme → yeni 3.0.0 zip seç → parola → servis yeniden başlar, sürüm artar. (Başarısızsa Güvenli Mod yedeği.)
41. Hakkında: sürüm 3.0.0, lisans (TR/EN), "açık kaynak bileşen yok", Sergen Çepoğlu / e-posta.

## v3.1 — ekran görüntüsü + bildirim
42. Ekran görüntüsü grubunu aç → PrtSc ve Win+Shift+S çalışmaz, Ekran Alıntısı Aracı açılmaz. Kapat → geri gelir.
43. Koruma aktif olunca bir kez "izleme ve kayıt modunda" bildirimi çıkar.
44. Regedit ile engelli bir ayarı değiştir veya engelli ağ/kamera aygıtı tak → "engellendi ve kaydedildi" bildirimi (dakikada en çok bir).

## v4.0 (her adımdan önce VM anlık görüntüsü alın)

İki hesap: `sahip` (yönetici) ve `tamirci` (standart).

- [ ] Kur, parola belirle, `tamirci` hesabını Kısıtlı yap, korumayı aç. `sahip` oturumunda hiçbir şey engelli değil.
- [ ] `tamirci` girişinde şifresiz bilgi ekranı gelir; "Devam et" masaüstünü açar. Win+L sonrası tekrar gelmez.
- [ ] Tepside "Çıkış" yok; "Aç" yalnızca bilgi gösterir. Tepsi süreci kapanırsa geri gelir.
- [ ] cmd, PowerShell, Terminal, regedit, Görev Yöneticisi açılır açılmaz kapanır. Gezgin, Başlat, Ayarlar çalışır.
- [ ] Yalnızca Word seçiliyken Word açılır ve çalışır; PowerPoint ve Masaüstüne kopyalanan bir exe kapanır.
- [ ] Yalnızca Masaüstü seçiliyken Belgeler/İndirilenler açılmaz; Masaüstüne kaydetme ve Word çalışır.
- [ ] İkinci disk gizlenince Gezgin'de görünmez ve `D:\` açılmaz.
- [ ] Mikrofon engelliyken kayıt yok, hoparlör çalışıyor; kamera engeli ayrı çalışıyor.
- [ ] Korumayı kapat: tüm klasör izinleri geri gelir (`icacls` ile DENY kalmadığını kontrol et). Aynısı kaldırmadan sonra.
- [ ] Hesap silerken yükleniyor ekranı görünür.
- [ ] USB bellek (mümkünse UASP) listede görünür; anahtar oluşturunca takılıyken koruma kapanmaz, çıkarıp takınca kapanır.
- [ ] Master USB oluştur, ikinci VM'de `.goodbyeio\install.bat`: kurulur, eksik hesap parolası sorulur, ayarlar yüklenir.
- [ ] Kurulu VM'de belleği tak (koruma kapalı): yükleme bildirimi gelir, mevcut parolayı ister.

## v4.1

- [ ] 4.0.0 kurulu VM'de 4.1.0 zip'i ile güncelle (başka bir hesapta oturum ve tepsi açıkken): servis yeni sürümle açılır, ayarlar durur, bildirim gelir.
- [ ] Zip olmayan / başka bir programın zip'i reddedilir.
- [ ] Bozuk exe içeren zip ile eski sürüm geri gelir (log'da "Restoring").
- [ ] Bilgi ekranı ve giriş ekranı farklı çözünürlüklerde (1366x768, %150 ölçek) düzgün görünür.

## v4.2.1

- [ ] Yalnızca Masaüstü izinli hesapta: Bu Bilgisayar'da C: yok; adres çubuğuna `C:\` ve `C:\Program Files` yazınca açılmaz.
- [ ] Aynı hesapta Masaüstü açılır, dosya kaydedilir, izinli programlar ve Başlat menüsü çalışır.
- [ ] PrtSc, Win+Shift+S, Başlat > Ekran Alıntısı Aracı ve Win+G ekran görüntüsü vermez.
- [ ] Korumayı kapatıp yeniden giriş yapınca C: geri gelir.

## v4.2.2

- [ ] "Giriş yapamaz" hesabında parola yazısı yok; "Oturumu kapat" Windows giriş ekranına döner.
- [ ] Kısıtlı hesabın bilgi ekranında "Oturumu kapat" çalışır ve tekrar girişte ekran yine gelir.

## v4.3

- [ ] Güncelleme sayfası açılınca "En güncel sürümü kullanıyorsunuz" (ya da yeni sürüm) yazar.
- [ ] Ağ bağlantısı kesikken yalnızca "İnternet bağlantınız yok" yazar; zip ile güncelleme çalışır.
- [ ] Eski sürüm kuruluyken "İndir ve güncelle" parolayı sorar, günceller, ayarlar kalır.

## v4.4

- [ ] Güncellemede pencere açık kalır: "Güncelleniyor" sonra "Programı yeniden başlat"; düğme yeni sürümü açar.
- [ ] Aynı anda açık kısıtlı oturumun tepsisi kendiliğinden yeni sürüme geçer.
- [ ] Üst üste iki güncelleme (eski tepsi hâlâ açıkken) başarısız olmaz.
- [ ] Master USB'deki config.json ve GoodByeIO.key okunabilir metin içermez; yüklerken parola sorulur.
- [ ] "Master USB'yi kaldır" yalnızca GoodByeIO dosyalarını siler.
- [ ] Sihirbazda üç seçenek de çalışır; tek ayarlı bellek yüklenince tüm hesaplar o ayarı alır.
- [ ] 4.3.1 kuruluyken 4.4.0 zip ile güncelle, mesaj kutusunu bir süre açık bırak: kapattıktan sonra tepsi simgesi geri gelir.
- [ ] Koruma açıkken anahtar takılınca soru çıkar (masaüstü ve giriş ekranı); "Hiçbir şey yapma" hiçbir şeyi değiştirmez.

## v4.5

- [ ] Servis durdurulmuşken Sorun giderme açılır, "Servisi başlat" çalışır, rapor panoya kopyalanır.

## v4.6

- [ ] Bellekteki .goodbyeio klasörüne daha yeni zip koyup takınca güncelleme sorulur ve kurulur; aynı sürüm sorulmaz.

## v4.7

- [ ] "Takılı kaldığı sürece durdur": engeller kalkar; bellek çıkınca birkaç saniyede koruma geri gelir ve uyarı çıkar.
- [ ] Kısıtlı hesapta anahtar belleği Gezgin'de açılmaz; yöneticiye geçince yeniden açılır. Kaldırmadan sonra da açılır.
- [ ] İki oturum açıkken (hızlı kullanıcı değiştirme) Sorun giderme her ikisini doğru rolle listeler.

## v4.7.2

- [ ] "Takılı kaldığı sürece durdur" sonrası bellek ve diğer diskler yönetici oturumunda görünür.
- [ ] Kısıtlı oturumda disk gizleme açılıp kapanınca Gezgin yenilenir ve sonuç hemen görünür.
- [ ] Giriş ekranında "takılı kaldığı sürece durdur" seçince masaüstünde soru tekrar çıkmaz; belleği çıkarınca giriş ekranı geri gelir.
- [ ] Kısıtlı hesapta C: "Bu Bilgisayar"da görünmez; duraklatıp belleği çıkardıktan sonra da görünmez.
- [ ] Kısıtlı hesapta belleği çıkarınca bilgi ekranı GELMEZ, masaüstünde yalnızca sağ alt uyarı çıkar; giriş yapamayan hesap kilit ekranına döner.
- [ ] USB grubu kapalıyken bir belleğe izin verilince yalnız o açılır; sonradan takılan başka bellek kapanır.
- [ ] Yalnız Görev Yöneticisi açıkken cmd ve PowerShell kapanır, Görev Yöneticisi çalışır.
- [ ] Hazır ayarla oluşturulan hesapta girişten itibaren o kısıtlamalar uygulanır.
