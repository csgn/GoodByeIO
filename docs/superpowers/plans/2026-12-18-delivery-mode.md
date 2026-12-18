# Teslim Modu Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Tek exe: USB depolama, CD/DVD, telefon (MTP) ve yazıcıyı tek tıkla kapatıp geri açan, VM'de doğrulanabilir log ve debug arayüzü olan Windows aracı.

**Architecture:** Kural tablosu (kategori → registry değerleri / servisler) tek yerde tanımlanır. `ShieldEngine` sistemi `IRegistry` ve `IServices` arayüzleri üzerinden değiştirir (testte sahte, gerçekte Windows). UI ve CLI sadece engine'i ve logger'ı çağırır.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WinForms, SDK-style csproj (SDK 10 kurulu, net48 targeting pack kurulu), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-18-delivery-mode-design.md`

## Global Constraints

- Hedef: Windows 10 ve 11, `net48`, **tek exe** (ayrı dll yok; testler exe projesini referans alır).
- Manifest: `requireAdministrator`.
- Tüm ayarlar HKLM (makine geneli). Yedek: `HKLM\SOFTWARE\ShieldApp\Backup`.
- Log dosyası: `%ProgramData%\ShieldApp\shield.log`.
- Arayüz dili Türkçe.
- Kurallar HID'e (HidUsb, kbdhid, mouhid, usbhub) asla dokunmaz.
- CLI: `/on`, `/off`, `/status`, `/resetpassword`. `/off` ve `/resetpassword` parola ister.
- Tepsi uygulaması (`NotifyIcon`), tek kopya (named Mutex). Pencere açılışı, Teslim Modu KAPAT ve Çıkış parola ister; pencere X'i sadece gizler.
- Parola: PBKDF2 (Rfc2898DeriveBytes, SHA256, en az 100000 yineleme, 16 bayt tuz), hash `HKLM\SOFTWARE\ShieldApp\Auth`. 3 yanlış → 30 sn bekleme.

## Review Focus

1. `/on` iki kez çalışınca yedek bozulmaz: ikinci çağrı engelli değeri "orijinal" diye yedeklememeli, `/off` gerçek orijinale dönmeli.
2. `/off`, yedek yokken (hiç açılmamış / yedek silinmiş) çökmeden bilinen varsayılanlara dönmeli.
3. Apply ortasında bir değer yazılamazsa: hata loglanır, kalan kurallar denenir, sonuç "kısmi" raporlanır, çökme yok.
4. Yönetici değilken: açılışta net hata mesajı, sessiz başarısızlık yok.
5. Log dosyası yazılamazsa uygulama çalışmaya devam eder (bellek içi log kalır).
6. Orijinalde var olmayan değer (örn. Deny_Read) `/off`'ta **silinir**, 0 olarak bırakılmaz.
7. Yanlış/boş/çok uzun parola reddedilir; 3 yanlıştan sonra doğru parola bile bekleme süresince reddedilir.
8. Parola hiç belirlenmemişken (ilk açılış) pencere parola belirletir; boş parola kabul edilmez.
9. İkinci exe açılışı yeni tepsi simgesi yaratmaz; mevcut olanı açma isteğine çevirir.
10. Pencere X'i ile kapatınca uygulama çıkmaz ve engeller etkilenmez.
11. HID cihaz hiçbir yoldan (UI, motor, kayıtlı liste) devre dışı bırakılamaz; eski sürüm Windows'ta `pnputil` desteği yoksa tek tek engelleme sessizce kapalı kalır, grup düzeyi çalışır.
12. Engelli cihazın kimliği özel karakter içerir (`USB\VID_...\5&2A...&0&1`): `pnputil` argümanı doğru tırnaklanmalı.

---

### Task 1: İskele + Logger

**Files:**
- Create: `src/Shield/Shield.csproj`, `src/Shield/Program.cs` (boş Main), `src/Shield/app.manifest`, `src/Shield/Core/Logger.cs`
- Create: `tests/Shield.Tests/Shield.Tests.csproj`, `tests/Shield.Tests/LoggerTests.cs`

**Interfaces:**
- Produces: `class Logger { Logger(string filePath); event Action<LogEntry> Entry; IReadOnlyList<LogEntry> Entries; void Info(string m); void Warn(string m); void Error(string m); void Clear(); string FilePath; }`, `record`-benzeri `class LogEntry { DateTime Time; string Level; string Message; }`

- [ ] **Step 1:** Exe projesi (net48, WinForms, manifest `requireAdministrator`, `UseWindowsForms`) ve xUnit test projesi (net48, exe projesine ProjectReference) oluştur.
- [ ] **Step 2:** Testler yaz: `Info_AddsEntryAndRaisesEvent`, `Info_WritesLineToFile`, `UnwritableFile_DoesNotThrow_KeepsMemoryEntries` (dosya yolu geçersiz bir dizin), `Clear_EmptiesEntriesButNotFile`.
- [ ] **Step 3:** Çalıştır, fail gör: `dotnet test tests/Shield.Tests` → derleme/başarısız.
- [ ] **Step 4:** `Logger` uygula; dosya hatalarını yutup `Entries`'e `Warn` ekle. Thread-safe (lock).
- [ ] **Step 5:** `dotnet test` → PASS.
- [ ] **Step 6:** Commit (repo yoksa `git init` önce): `git add . && git commit -m "scaffold and logger"`

### Task 2: Kural tablosu

**Files:**
- Create: `src/Shield/Core/Rules.cs`, `tests/Shield.Tests/RulesTests.cs`

**Interfaces:**
- Produces:
  `enum Category { UsbStorage, CdDvd, Phones, Printers }`
  `class RegistryRule { Category Category; string Path; string Name; int BlockedValue; int? DefaultValue; }` (`DefaultValue` null = varsayılan olarak değer yok → `/off`'ta silinir)
  `class ServiceRule { Category Category; string ServiceName; bool StopOnBlock; }` (Spooler: Start=4 ayrı bir RegistryRule olarak da bulunur)
  `static class Rules { IReadOnlyList<RegistryRule> Registry; IReadOnlyList<ServiceRule> Services; IEnumerable<RegistryRule> For(Category c); }`

- [ ] **Step 1:** Testler: `UsbStorage_ContainsUsbstorAndUaspStartEquals4` (Path `SYSTEM\CurrentControlSet\Services\USBSTOR`, `...\UASPStor`, Name `Start`, Blocked 4, Default 3), `CdDvd_ContainsCdromStart4Default1_AndPolicyDeny`, `Phones_ContainsBothWpdGuids` (`{6AC27878-A6FA-4155-BA85-F98F491D4F33}`, `{F33FDC04-D1AC-4E8D-9A30-19BBD4B108AE}` altında `Deny_Read`,`Deny_Write`, Default null), `Printers_SpoolerStart4_AndServiceStopped`, `NoRuleTouchesHid` (hiçbir Path `HidUsb|kbdhid|mouhid|usbhub|i8042prt` içermez), `EveryCategoryHasRules`.
- [ ] **Step 2:** Fail gör (`dotnet test`).
- [ ] **Step 3:** `Rules`'u spec tablosuna göre doldur. CD/DVD politikası: `SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f56308-b6bf-11d0-94f2-00a0c91efb8b}` altında `Deny_Read`/`Deny_Write`=1.
- [ ] **Step 4:** PASS, commit.

### Task 3: ShieldEngine (yedek, uygula, geri yükle, kontrol)

**Files:**
- Create: `src/Shield/Core/Abstractions.cs`, `src/Shield/Core/ShieldEngine.cs`, `tests/Shield.Tests/FakeSystem.cs`, `tests/Shield.Tests/EngineTests.cs`

**Interfaces:**
- Consumes: `Rules`, `Logger`, `Category` (Task 1-2)
- Produces:
  `interface IRegistry { int? GetDword(string path, string name); void SetDword(string path, string name, int v); void Delete(string path, string name); }` (HKLM'e göre)
  `interface IServices { bool Exists(string name); void Stop(string name); bool IsRunning(string name); }`
  `class DeviceInfo { string InstanceId; string Name; Category? Category /*null = HID/diğer*/; bool IsHid; bool Disabled; }`
  `interface IDeviceControl { IReadOnlyList<DeviceInfo> List(); bool Disable(string instanceId); bool Enable(string instanceId); bool IsSupported { get; } }`
  `class CheckRow { Category Category; string Item; string Expected; string Actual; bool Ok; }`
  `class ApplyResult { bool Success; int Failed; }`
  `class ShieldEngine { ShieldEngine(IRegistry r, IServices s, IDeviceControl d, Logger log); ApplyResult Apply(IEnumerable<Category> cats); ApplyResult Restore(); IReadOnlyList<CheckRow> Check(IEnumerable<Category> cats); bool IsActive { get; } bool BlockDevice(string instanceId); bool UnblockDevice(string instanceId); IReadOnlyList<string> BlockedDevices { get; } }`
- Tek tek engellenen kimlikler `HKLM\SOFTWARE\ShieldApp\Devices` altında saklanır (ad = kimlik, değer 1). `BlockDevice` HID cihazları ve bilinmeyen kimliği reddeder (false + log). `Restore()` listedeki her cihazı `Enable` eder ve kayıtları siler; cihaz takılı değilse hata saymaz.
- Yedek formatı: `SOFTWARE\ShieldApp\Backup\<Path|Name>` altında `Original` (dword) veya `Absent`=1. Yedek anahtarı yalnızca yoksa yazılır.

- [ ] **Step 1:** Testler (FakeSystem bellek içi sözlük): `Apply_SetsBlockedValuesAndBacksUpOriginals`, `Apply_Twice_DoesNotOverwriteBackup` (Review 1), `Restore_RestoresOriginalValues`, `Restore_DeletesValuesThatWereAbsent` (Review 6), `Restore_WithoutBackup_FallsBackToRuleDefaults_NoThrow` (Review 2), `Apply_WhenOneWriteThrows_ContinuesAndReportsPartial` (Review 3, Fake belirli yola atar), `Apply_StopsSpoolerService`, `Check_ReportsExpectedVsActualPerRule`, `Check_AfterRestore_AllNotBlocked`, `Apply_OnlySelectedCategories_LeavesOthersUntouched`, `BlockDevice_DisablesAndPersistsId`, `BlockDevice_Hid_RefusedAndNotPersisted` (Review 11), `BlockDevice_UnknownId_Refused`, `Restore_ReEnablesBlockedDevices_AndClearsRecords`, `Restore_DeviceNoLongerPresent_NotAnError`, `BlockDevice_WhenUnsupported_ReturnsFalseWithLog`.
- [ ] **Step 2:** Fail gör.
- [ ] **Step 3:** Engine'i uygula. Her işlem `Logger.Info` ile "yol\ad: eski → yeni" yazar; hata `Logger.Error`. `IsActive` = yedek anahtarı var.
- [ ] **Step 4:** `dotnet test` → PASS.
- [ ] **Step 5:** Commit.

### Task 3A: Parola kasası

**Files:**
- Create: `src/Shield/Core/PasswordGate.cs`, `tests/Shield.Tests/PasswordGateTests.cs`

**Interfaces:**
- Consumes: `IRegistry` ek metotlar gerekir: `string GetString(string path, string name); void SetString(string path, string name, string v)` (Task 3 arayüzüne ekle, FakeSystem'i güncelle), `Logger`
- Produces: `class PasswordGate { PasswordGate(IRegistry r, Logger log, Func<DateTime> clock); bool IsSet { get; } void Set(string password); VerifyResult Verify(string password); void Reset(); }`, `enum VerifyResult { Ok, Wrong, LockedOut }`, `TimeSpan PasswordGate.LockRemaining { get; }`

- [ ] **Step 1:** Testler: `Set_Then_Verify_Ok`, `Verify_Wrong_ReturnsWrong`, `Set_EmptyPassword_Throws` (Review 8), `StoredValue_IsNotPlaintext`, `ThreeWrong_ThenCorrectDuringLock_ReturnsLockedOut` (Review 7, sahte saat), `AfterLockExpires_CorrectPassword_Ok`, `Verify_VeryLongPassword_NoCrash`, `Reset_ClearsHash`.
- [ ] **Step 2:** Fail → uygula (hash ve tuz `HKLM\SOFTWARE\ShieldApp\Auth` altında base64; sabit-zamanlı karşılaştırma) → PASS.
- [ ] **Step 3:** Commit.

### Task 4: Gerçek Windows uygulaması + cihaz listesi

**Files:**
- Create: `src/Shield/Core/WindowsRegistry.cs`, `src/Shield/Core/WindowsServices.cs`, `src/Shield/Core/PnpDeviceControl.cs`, `src/Shield/Core/DeviceClassifier.cs`, `tests/Shield.Tests/DeviceClassifierTests.cs`

**Interfaces:**
- Consumes: `IRegistry`, `IServices` (Task 3)
- Produces: `class WindowsRegistry : IRegistry` (HKLM, 64-bit view, yazılabilir anahtarı oluşturur), `class WindowsServices : IServices` (`ServiceController`, Stop sonrası 10 sn bekle, servis yoksa `Exists`=false), `class PnpDeviceControl : IDeviceControl` (`List()` WMI `Win32_PnPEntity`; `Disable`/`Enable` `pnputil /disable-device|/enable-device "<id>"` çalıştırır, çıkış kodu ve çıktıyı loglar; `IsSupported` = `pnputil /?` çıktısında `disable-device` var mı), `static class DeviceClassifier { static Category? Classify(string pnpClass, string instanceId, out bool isHid); }`

- [ ] **Step 1:** `DeviceClassifier.Classify` için test (aşağıdaki eşleşmeler `Category`/`isHid` döndürür; `PrintQueue` → Printers; bilinmeyen sınıf → null ve isHid=false): `HIDClass`/`Keyboard`/`Mouse` → "HID", `DiskDrive` + `USBSTOR` → "USB Depolama", `CDROM` → "CD/DVD", `WPD` → "Telefon", `PrintQueue`/`Printer` → "Yazıcı". Saf fonksiyon, WMI gerektirmez.
- [ ] **Step 2:** Fail → uygula → PASS.
- [ ] **Step 3:** `List()` WMI `Win32_PnPEntity` sorgusuyla cihazları `DeviceInfo` olarak döndürür (`Disabled`: `ConfigManagerErrorCode == 22`); WMI hatasında boş liste + log. Yalnızca takılı (`Present`) cihazlar.
- [ ] **Step 4:** `WindowsRegistry`/`WindowsServices` uygula (otomatik test yok; Task 7'de VM'de doğrulanır).
- [ ] **Step 5:** Commit.

### Task 5: CLI ve yönetici kontrolü

**Files:**
- Create: `src/Shield/CliRunner.cs`, `tests/Shield.Tests/CliRunnerTests.cs`
- Modify: `src/Shield/Program.cs`

**Interfaces:**
- Consumes: `ShieldEngine`, `Logger`
- Produces: `static class CliRunner { int Run(string[] args, ShieldEngine e, PasswordGate g, Logger log, TextReader @in, TextWriter @out); }` — çıkış kodu: 0 başarı, 1 kısmi/hata/yanlış parola, 2 bilinmeyen argüman. `/on` hepsini Apply, `/off` parolayı `@in`'den okuyup Restore, `/status` Check'i tablo yazar, `/resetpassword` mevcut parolayı doğrulayıp yenisini ister.
- `Program.Main`: argüman varsa CLI; yoksa UI. Yönetici değilse (`WindowsPrincipal`) Türkçe hata mesajı ve çıkış 1 (Review 4).

- [ ] **Step 1:** Testler: `On_AppliesAllCategories_Returns0`, `Off_WrongPassword_Returns1_AndDoesNotRestore`, `Off_CorrectPassword_Restores_Returns0`, `On_DoesNotAskPassword`, `Status_PrintsRowsWithOkMarks`, `Unknown_Returns2`, `PartialFailure_Returns1`.
- [ ] **Step 2:** Fail → uygula → PASS.
- [ ] **Step 3:** `Program.Main` bağla, yönetici kontrolünü ekle (manifest zaten ister; bu yedek kontroldür).
- [ ] **Step 4:** Commit.

### Task 6: Tepsi uygulaması ve arayüz (Ana, Log, Debug sekmeleri)

**Files:**
- Create: `src/Shield/UI/TrayApp.cs`, `src/Shield/UI/PasswordDialog.cs`, `src/Shield/UI/MainForm.cs`, `src/Shield/UI/LogTab.cs`, `src/Shield/UI/DebugTab.cs`, `src/Shield/Core/StartupTask.cs`
- Modify: `src/Shield/Program.cs`
- Test: `tests/Shield.Tests/TrayFlowTests.cs` (UI'den ayrılmış karar mantığı)

**Interfaces:**
- Consumes: `ShieldEngine`, `PasswordGate`, `Logger`, `IDeviceControl`, `Category`
- Produces:
  `class TrayFlow { TrayFlow(PasswordGate g, Func<string, string> askPassword /*istem metni → girilen veya null=iptal*/, Logger log); bool CanOpenWindow(); bool CanDisable(); bool CanExit(); }` — her biri parola sorar ve `Ok` ise true. İlk kullanımda (`!IsSet`) parola belirletir (iki kez sorar, eşleşmeli).
  `class TrayApp : ApplicationContext { TrayApp(ShieldEngine e, PasswordGate g, Logger log); }` — `NotifyIcon` + sağ tık menüsü: "Aç", "Çıkış". Sol çift tık = Aç.
  `class MainForm : Form { MainForm(ShieldEngine e, TrayFlow f, Logger log); }` — X `Cancel` edip `Hide()` yapar (Review 10). KAPAT düğmesi `f.CanDisable()` ister.
  `static class StartupTask { bool IsEnabled(); void Enable(); void Disable(); }` — `schtasks` ile "ONLOGON, HIGHEST" görevi.

- [ ] **Step 0 (TrayFlow testleri):** `Open_AsksPasswordEveryTime`, `Open_Cancel_ReturnsFalse`, `Disable_WrongPassword_ReturnsFalse`, `Exit_RequiresPassword`, `FirstRun_AsksTwice_MismatchRejects` (Review 8), `FirstRun_EmptyRejected`. Fail → `TrayFlow` uygula → PASS.
- [ ] **Step 0b:** `Program.Main`: named Mutex `Global\ShieldApp`; ikinci kopya ilkini öne çıkarmak için `EventWaitHandle` sinyali gönderip çıkar (Review 9). Argüman varsa CLI, yoksa `Application.Run(new TrayApp(...))`.
- [ ] **Step 0c:** `PasswordDialog`: maskeli metin kutusu, Tamam/İptal, kalan bekleme süresini gösterir (LockedOut).
- [ ] **Step 1: Ana sekme:** durum etiketi (AKTİF/KAPALI, `IsActive`) ve "Teslim Modunu AÇ" / "KAPAT" düğmeleri. Altında **gruplu `TreeView` (onay kutulu)**: 4 grup düğümü (USB Depolama, CD/DVD, Telefon, Yazıcı), her birinin altında `IDeviceControl.List()`'ten o gruba ait cihazlar. Grup onay kutusu grubu (kategori) açar/kapatır; cihaz onay kutusu tek cihazı `BlockDevice/UnblockDevice` ile açar/kapatır (cihaz işlemi parola sormaz, pencere zaten parolayla açıldı; **cihazı geri açma** `CanDisable()` ister). Grup kapalıyken çocuklar gri ve "grup tarafından engelli" etiketli. "Korunan (HID)" ayrı bir düğüm, kilit simgeli, onay kutusuz. `IsSupported` false ise cihaz onay kutuları devre dışı ve tooltip'te sebep yazar. "Yenile" düğmesi ve cihaz takılıp çıkınca (`WM_DEVICECHANGE`) otomatik yenileme.
- [ ] **Step 1b:** Ana sekmenin eski kısmı: işlem sonrası İşlem sonrası kısmi başarısızlıkta kırmızı uyarı; USB/CD için "takılı sürücüyü çıkarın / yeniden başlatın" uyarısı. İşlemler arka plan thread'inde, düğmeler o sırada devre dışı.
- [ ] **Step 2: Log sekmesi:** `Logger.Entry` olayıyla canlı `ListView` (zaman, seviye, mesaj; Error kırmızı, Warn sarı; UI thread'e `Invoke`). Düğmeler: Kopyala (tümünü panoya), Temizle, Klasörü Aç (`explorer` ile log klasörü). Üstte menü: `Log` → aynı eylemler.
- [ ] **Step 3: Debug sekmesi:** `Check()` sonuçlarını tablo olarak göster (Kategori, Öğe, Beklenen, Gerçek, ✔/✘). Altında `IDeviceControl.List()` düz tablosu (kimlik, ad, grup, devre dışı mı; HID satırları yeşil, "HID: etkin ✔" özet satırı). "Yenile" düğmesi ve açılışta otomatik yenileme.
- [ ] **Step 4:** Derle: `dotnet build src/Shield -c Release`; kendine ait manuel kontrol: uygulama açılır, sekmeler görünür (yönetici terminalinde). Commit.

### Task 7: Tek exe yayını ve VM test listesi

**Files:**
- Modify: `src/Shield/Shield.csproj`
- Create: `docs/vm-test-checklist.md`

- [ ] **Step 1:** `dotnet publish src/Shield -c Release -o dist` çalıştır; `dist` içinde yalnızca `Shield.exe` (+ pdb/config) olduğunu doğrula. Ek dll varsa referansı çıkar (bağımlılık yok olmalı).
- [ ] **Step 2:** `docs/vm-test-checklist.md` yaz: (a) VM anlık görüntüsü al, (b) `/status` temiz başlangıç, (b2) ilk açılışta parola belirletir; tepsi simgesi görünür; pencereyi her açışta ve KAPAT/Çıkış'ta parola sorar; X'e basınca tepside kalır; 3 yanlış parola → bekleme; ikinci exe açılışı yeni simge yaratmaz; `/off` parola ister, (c) AÇ → USB bellek tak: açılmamalı; CD ISO bağla: okunmamalı; yazıcı: Spooler durmuş olmalı; mouse/klavye çalışıyor; Debug sekmesinde hepsi ✔, (d) **Windows 11 Home'da MTP politikası** gerçekten uygulandı mı (spec riski) — uygulanmadıysa log ve notla bildir, (e) KAPAT → her şey geri gelir, (f) AÇ'ı iki kez bas → KAPAT yine orijinale döner, (g) yönetici olmadan çalıştır → hata mesajı.
- [ ] **Step 3:** Commit.

---

## Self-Review

- **Spec kapsamı:** AÇ/KAPAT, kategoriler, gerçek durum okuma (Check), geri yükleme, HID koruması (Rules testi), CLI, log + dosya + menü eylemleri, doğrulama paneli, cihaz listesi, HID satırı, MTP/Home riski → hepsi bir göreve bağlı.
- **Tip tutarlılığı:** `Category`, `Rules`, `ShieldEngine`, `Logger`, `DeviceInfo` adları görevler arasında aynı.
- **Orantı:** Kod gövdesi yok, imza + test adları var.
