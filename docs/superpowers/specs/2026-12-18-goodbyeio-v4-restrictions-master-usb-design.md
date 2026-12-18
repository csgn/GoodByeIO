# GoodByeIO v4.0 — kısıtlamalar, bilgi kiosku, Master USB

## Amaç
Sahip birden çok bilgisayarını başkasına emanet ederken her hesabın neye erişeceğini seçsin ve kurulumu tek bellekle tekrarlasın.

## Kararlar
- Admin muaf; atanmamış hesap Kısıtlı.
- Program engeli: servis süreç izler (`Core/AppGuard`). AppLocker reddedildi (yanlış kural oturumu bozar, test zor).
- Klasör/disk: kullanıcı SID'ine NTFS deny (`Core/FolderPlan`, `Service/RestrictionEnforcer`), kayıtlı ve geri alınır.
- Aygıtlar makine genelidir: aktif konsol kullanıcısının profili uygulanır.
- Master USB: config + anahtar + exe + .goodbyeio/install.bat. Windows parolaları yazılmaz; eksik hesabın parolası yüklerken sorulur.

## Sınırlar
Store uygulamaları kapsam dışı; engelli program bir an görünebilir; yönetici/Güvenli Mod atlatabilir.
