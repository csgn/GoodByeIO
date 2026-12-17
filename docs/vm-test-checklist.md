# VM test listesi (dist\Shield.exe)

0. VM anlık görüntüsü al. Yönetici hesapla çalıştır.
1. İlk açılış: parola belirletir, tepsi simgesi çıkar. Simgeye çift tık: her seferinde parola sorar. Pencere X'i: tepside kalır.
2. `Shield.exe /status` (yönetici konsol): hepsi `--` (engel yok).
3. "Teslim Modunu AÇ": Debug sekmesinde tüm satırlar ✔. Log sekmesinde registry işlemleri görünür.
4. USB bellek tak (AÇ'tan sonra): açılmamalı. ISO bağla: okunmamalı. Yazıcı: Spooler durmuş. Mouse/klavye çalışmalı; Debug'da "HID: etkin ✔".
5. Windows 11 Home'da telefon (MTP) engeli gerçekten çalışıyor mu? Çalışmıyorsa Log'u ve sonucu not et (bilinen risk).
6. Grup onay kutusunu kaldır: parola ister, sadece o grup açılır. Tek cihaz kutusu: o cihaz devre dışı kalır, geri açmak parola ister. HID düğümünde onay kutusu yok.
7. AÇ'a iki kez bas, sonra KAPAT (parola): değerler orijinale döner, Spooler tekrar çalışır.
8. Yanlış parola ×3: 30 sn bekleme. İkinci exe açılışı yeni simge yaratmaz. Çıkış parola ister.
9. Yönetici olmadan çalıştır: hata mesajı. `/off` parola ister.
