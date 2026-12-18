# GoodByeIO

Windows 10/11 için paylaşılan veya servise verilen bilgisayarlarda kullanıcı başına kısıtlama aracı:
aygıtlar (USB, CD/DVD, telefon, yazıcı, ağ, Bluetooth, kamera, mikrofon, ses), programlar, klasörler ve diskler.
Yönetici hesapları muaftır.

Kullanım: [docs/README.txt](docs/README.txt) · VM test listesi: [docs/vm-test-checklist.md](docs/vm-test-checklist.md)

## Derleme

```powershell
dotnet test tests/GoodByeIO.Tests
```

```powershell
dotnet build src/GoodByeIO -c Release
```

Gereksinim: .NET SDK ve .NET Framework 4.8. Çıktı: `src/GoodByeIO/bin/Release/net48/GoodByeIO.exe`.
