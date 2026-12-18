# GoodByeIO v3 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kullanıcı rolleri (admin/viewer/blocked), hesap oluştur/sil, yeni aygıt grupları (Ağ/Bluetooth/Kamera/Ses), admin-çıkış=servisi durdur, lock-yalnızca-aktifken, güncelleyici ve Hakkında.

**Architecture:** Roller SID bazlı HKLM'de; servis çözer ve yazma komutlarını role göre reddeder. Yeni gruplar motora RegistryRule/ServiceRule ve yeni ClassBlock (aygıt sınıfı devre dışı) ile eklenir. UI role göre salt-okunur/tam render eder.

**Tech Stack:** C# / .NET Framework 4.8 / WinForms / xUnit (mevcut yapı).

**Spec:** `docs/superpowers/specs/2026-12-18-goodbyeio-v3-roles-updater-design.md`

## Global Constraints
- Sürüm **3.0.0** (csproj Version/AssemblyVersion/FileVersion + `CommandHandler.Version`).
- HID (klavye/fare) hiçbir kategoride engellenmez.
- Yazma komutları yalnızca admin; okuma admin+viewer; blocked hiç giremez.
- Legacy geçiş: `RoleStore` boşsa eski davranış (parola=admin), kimse kilitlenmez.
- Hesap silme yalnızca GoodByeIO'nun oluşturduğu (Managed) hesaplara.
- Arayüz dili TR/EN, mevcut `Strings` tablosu (en/tr anahtar eşitliği testi korunur).

## Review Focus
1. Legacy (rol atanmamış) kurulum yükseltmede kimseyi blocked yapıp kilitlemez — Task 4 testi.
2. Viewer UI atlatılsa bile servis yazma komutunu reddeder — Task 5 testi.
3. Bir kategori profilden çıkınca ClassBlock ile kapatılan aygıtlar geri açılır — Task 3 testi.
4. Silme komutu Managed olmayan (sahibinin gerçek) hesabı silmeyi reddeder — Task 6 testi.
5. Koruma pasifken giriş kilitlemez (lock bug) — Task 1 testi.

---

### Task 1: Kilit yalnızca aktifken
**Files:** Modify `src/GoodByeIO/Core/Config.cs`, `src/GoodByeIO/Service/SessionManager.cs`; Test `tests/GoodByeIO.Tests/ConfigTests.cs`

**Interfaces:** Produces: `Config.LockRequired => Active`.

- [ ] **Step 1:** ConfigTests: `LockRequired_IsTrueOnlyWhenActive` (Active=false,StartWithWindows=true → false; Active=true → true). Eski `LockRequired_FollowsStartWithWindows...` testini değiştir.
- [ ] **Step 2:** Fail gör.
- [ ] **Step 3:** `Config.LockRequired` → `return Active;`. `SessionManager.OnLogon`/`OnServiceStart`: tepsi başlatma `cfg.Active || cfg.StartWithWindows`, kilit `cfg.LockRequired` (=Active). `OnServiceStart` boot dalında da aynı.
- [ ] **Step 4:** `dotnet test` PASS.
- [ ] **Step 5:** Commit.

### Task 2: Yeni kategoriler — enum, kurallar, sınıflandırıcı
**Files:** Modify `src/GoodByeIO/Core/Rules.cs`, `src/GoodByeIO/Core/DeviceClassifier.cs`; Test `tests/GoodByeIO.Tests/RulesTests.cs`, `DeviceClassifierTests.cs`

**Interfaces:**
- Produces: `enum Category { UsbStorage, CdDvd, Phones, Printers, Network, Bluetooth, Camera, Audio }`
  `Rules.ClassBlock(Category) : bool` (Network/Bluetooth/Camera=true).
  Camera reg kuralı: `SOFTWARE\Policies\Microsoft\Camera` `AllowCamera`=0 (default null→sil). ServiceRule: `bthserv`(Bluetooth), `Audiosrv`+`AudioEndpointBuilder`(Audio), hepsi Start=4 reg kuralı + StopOnBlock.

- [ ] **Step 1:** RulesTests: `Camera_HasAllowCameraZero`, `Bluetooth_StopsBthserv`, `Audio_StopsAudiosrvAndEndpointBuilder`, `ClassBlock_TrueForNetworkBluetoothCamera_FalseForOthers`, `EveryCategoryHasRulesOrClassBlock` (Network yalnızca ClassBlock, reg/servis kuralı olmayabilir). DeviceClassifierTests: `Net→Network`, `Bluetooth/BluetoothRadio→Bluetooth`, `Camera/Image→Camera`, HID yine korunur.
- [ ] **Step 2:** Fail gör.
- [ ] **Step 3:** Enum'u genişlet; `Rules` yeni reg/servis kurallarını ve `ClassBlock` kümesini ekle; `DeviceClassifier.Classify` yeni sınıfları döndür (HID önce). `Network` için reg/servis kuralı yok (saf ClassBlock).
- [ ] **Step 4:** PASS (mevcut kategori testleri kırılırsa say-bazlı olanları güncelle).
- [ ] **Step 5:** Commit.

### Task 3: Motor ClassBlock
**Files:** Modify `src/GoodByeIO/Core/ShieldEngine.cs`; Test `tests/GoodByeIO.Tests/EngineV2Tests.cs`

**Interfaces:**
- Consumes: `Rules.ClassBlock`, `IDeviceControl`, `DeviceInfo.Category`.
- Produces: ClassBlock kategorileri için `Apply` tüm `List()` aygıtlarından `Category==cat && !IsHid && !Disabled` olanları `Disable` eder ve `ClassDevicesPath=SOFTWARE\GoodByeIO\ClassDevices` altında id→cat yazar; `Restore(cat)` o kategorinin kayıtlarını `Enable` edip siler; `Enforce` aktif ClassBlock kategorilerinde kapatılmamış eşleşen aygıtları kapatır (gelecekteki aygıtlar). `IsActive`/`IsCategoryApplied` ClassBlock kategorisini ClassDevices kaydı veya reg-backup üzerinden de görür.

- [ ] **Step 1:** EngineV2Tests: `Apply_Network_DisablesAllNetDevices_AndRecords`, `Restore_Network_ReEnablesThem`, `Enforce_Network_DisablesNewlyAppearedDevice`, `ClassBlock_SkipsHidDevices`, `Sync_DropNetwork_ReEnables`, `Camera_AppliesPolicyAndClassBlockTogether`. FakeDevices'a gerekiyorsa Category atanır (zaten var).
- [ ] **Step 2:** Fail gör.
- [ ] **Step 3:** ShieldEngine'e ClassBlock uygula/geri al/enforce ekle; `Apply`/`Restore`/`Sync`/`Enforce` ClassBlock kategorilerini de işlesin. HID koru.
- [ ] **Step 4:** PASS.
- [ ] **Step 5:** Commit.

### Task 4: RoleStore
**Files:** Create `src/GoodByeIO/Service/RoleStore.cs`; Test `tests/GoodByeIO.Tests/RoleStoreTests.cs`

**Interfaces:**
- Produces: `enum Role { Admin, Viewer, Blocked }`, `class RoleStore { RoleStore(IRegistry); bool IsConfigured; Role GetRole(string sid); void SetRole(string sid, Role); void Remove(string sid); IReadOnlyList<KeyValuePair<string,Role>> List(); }`. `RolesPath=SOFTWARE\GoodByeIO\Roles`. Boşken `IsConfigured=false` ve `GetRole→Admin` (legacy); doluyken atanmamış `GetRole→Blocked`.

- [ ] **Step 1:** RoleStoreTests: `Empty_IsNotConfigured_GetRoleReturnsAdmin` (Review 1), `AfterSetRole_IsConfigured_UnknownSidIsBlocked`, `SetThenGet_RoundTrips`, `Remove_ClearsSid`, `List_ReturnsAll`.
- [ ] **Step 2:** Fail gör → uygula → PASS. Commit.

### Task 5: CommandHandler rol zorlaması + SID çözümü
**Files:** Modify `src/GoodByeIO/Service/CommandHandler.cs`, `src/GoodByeIO/Ipc/Protocol.cs` (StatusDto.Role, Err.Forbidden), `src/GoodByeIO/Service/PipeServer.cs` (SID resolver), `src/GoodByeIO/Native/Win32.cs` (token user SID); Test `tests/GoodByeIO.Tests/CommandHandlerTests.cs`

**Interfaces:**
- Consumes: `RoleStore`.
- Produces: `CommandHandler` ctor'a `RoleStore roles` ve `Func<int,string> sessionSid` eklenir. `Setup` çağıranın SID'ini Admin yazar. Yazma komutları (Activate, Deactivate, Apply, Settings, ChangePassword, RegenRecovery, PrepareKey, RemoveKey, ClearLog, Uninstall + yeni StopService, CreateUser, DeleteUser, SetRole, Update) rol!=Admin ise `Err.Forbidden`. `Auth`/`Verify`/`Unlock`: rol==Blocked ise `Err.Forbidden`. `Status.Role` doldurulur.

- [ ] **Step 1:** CommandHandlerTests (test kurulumu sessionSid=fake SID, RoleStore enjekte): `Setup_SeedsCallerAsAdmin`, `Viewer_Activate_Forbidden_NoChange` (Review 2), `Viewer_Status_AllowedAndReadOnlyFlag`, `Blocked_Auth_Forbidden`, `Admin_AllWriteCommandsAllowed`, `Legacy_NoRoles_PasswordHolderIsAdmin`.
- [ ] **Step 2:** Fail gör → uygula (Win32: OpenProcessToken/GetTokenInformation/ConvertSidToStringSid; PipeServer client PID→SID; CommandHandler rol kapıları) → PASS. Mevcut handler testlerini yeni ctor imzasına uyarla.
- [ ] **Step 5:** Commit.

### Task 6: Hesap oluştur/sil
**Files:** Create `src/GoodByeIO/Service/UserManager.cs`; Modify `CommandHandler.cs`, `Protocol.cs` (Users/CreateUser/DeleteUser DTO'ları, Cmd sabitleri); Test `tests/GoodByeIO.Tests/UserManagerTests.cs`, `CommandHandlerTests.cs`

**Interfaces:**
- Produces: `interface IUserManager { IReadOnlyList<UserDto> ListLocalUsers(); bool Create(string name, string password); bool Delete(string sid); bool IsManaged(string sid); void MarkManaged(string sid); }` (gerçek: `net user` + `Win32_UserProfile`; Managed işareti `SOFTWARE\GoodByeIO\Managed`). `UserDto { Name, Sid, Disabled, Managed }`. CommandHandler: `Users`, `CreateUser(name,pw,role)`, `DeleteUser(sid)`.
- Consumes: RoleStore (yeni hesaba rol yaz), token+parola.

- [ ] **Step 1:** CommandHandlerTests (FakeUserManager): `CreateUser_CreatesAndAssignsRole_MarksManaged`, `DeleteUser_Managed_Deletes`, `DeleteUser_NotManaged_Refused` (Review 4), `Users_ListsWithRoles`. UserManagerTests: `IsManaged` yalnızca işaretliler.
- [ ] **Step 2:** Fail gör → uygula → PASS. Commit.

### Task 7: UI — rol render, kilit ekranı, admin çıkış
**Files:** Modify `src/GoodByeIO/UI/Pages/HomePage.cs`, `UI/FlyoutForm.cs`, `UI/TrayApp.cs`, `UI/LockScreen.cs`, `UI/Svc.cs`, `UI/Strings.cs`; (Protocol StopService)
- HomePage: `Status.Role==Viewer` → hero tıklanamaz, grup/cihaz anahtarları pasif, pending/apply yok, üstte salt-okunur şeridi; alt bilgi çubuğunda Tanılama + Hakkında bağlantıları.
- FlyoutForm: viewer'da dişli gizli; başlıkta rol rozetine gerek yok.
- TrayApp: `Role!=Admin` → menüde Çıkış yok. Admin Çıkış → `pw.exit.warn` onayı → `StopService` komutu → tepsi kapanır.
- LockScreen: `Status.Role` (kilitli oturumun rolü) → Blocked: parola+kurtarma gizli, "lock.managed" mesajı + güç; Viewer: parola var, "parolamı unuttum" gizli; Admin: tümü.
- [ ] **Step 1:** Yeni Strings anahtarları (en/tr): `role.readonly.banner`, `lock.managed`, `pw.exit.warn`, `home.viewonly.diag`, `home.viewonly.about`. StringsTests anahtar eşitliği geçmeli.
- [ ] **Step 2:** Uygula; `dotnet build -c Release` temiz; `dotnet test` (StringsTests dahil) PASS.
- [ ] **Step 3:** Commit.

### Task 8: UI — Kullanıcılar ve roller sayfası
**Files:** Create `src/GoodByeIO/UI/Pages/UsersPage.cs`; Modify `SettingsPage.cs` (admin'de "Kullanıcılar ve roller" satırı), `Strings.cs`
- Yerel kullanıcıları listeler (ad, rol açılır: Admin/Viewer/Blocked), "Yeni hesap" (ad+parola+rol), Managed hesaplarda "Sil". `Users`/`SetRole`/`CreateUser`/`DeleteUser` çağırır. Kurulumda parola+kurtarma sonrası bu sayfa gösterilir (atlanabilir).
- [ ] **Step 1:** Strings anahtarları (en/tr): `users.title`, `users.add`, `users.delete`, `users.role`, `role.Admin/Viewer/Blocked`, `users.newname`, `users.setup.hint`. Eşitlik testi geçmeli.
- [ ] **Step 2:** Uygula; build temiz; test PASS. Commit.

### Task 9: UI — yeni grup kartları
**Files:** Modify `src/GoodByeIO/UI/Pages/HomePage.cs` (8 kategori), `UI/Theme.cs` (Glyph: Network, Bluetooth, Camera, Audio), `Strings.cs`
- Yeni kategoriler kart olarak; Bluetooth kartında BT klavye/fare uyarısı; ClassBlock kategorilerinde cihaz alt-listesi bilgi amaçlı (bireysel anahtar yok).
- [ ] **Step 1:** Strings: `cat.Network/Bluetooth/Camera/Audio`, `catsub.*`, `apply.*`/`restore.*` adım metinleri, `home.bluetooth.warn`. Eşitlik testi geçmeli.
- [ ] **Step 2:** Uygula; build temiz; test PASS. Commit.

### Task 10: Güncelleyici
**Files:** Create `src/GoodByeIO/Service/Updater.cs`; Modify `Program.cs` (`--apply-update`), `CommandHandler.cs` (`Update`), `Installer.cs` (yardımcılar), `UI/Pages/SettingsPage.cs` (admin "Yazılım güncelleme"), `Strings.cs`; Test `tests/GoodByeIO.Tests/UpdaterTests.cs`
**Interfaces:** `Updater.ValidateZip(path, out string exeVersion)` (kökte `GoodByeIO.exe` var mı, FileVersion). `Update` komutu: admin+parola; zip'i temp'e açar, doğrular, DACL gevşetir, temp kopyayı `--apply-update "<installdir>"` ile başlatır. `--apply-update`: sc stop → kopyala → sc start → tepsi başlat.
- [ ] **Step 1:** UpdaterTests: `ValidateZip_WithExeAtRoot_Ok`, `ValidateZip_Missing_Fails` (geçici zip dosyaları oluştur). Fail → uygula → PASS.
- [ ] **Step 2:** UI + komut + `--apply-update` akışı; build temiz. (Çalışma zamanı yalnızca VM'de doğrulanır.) Commit.

### Task 11: Hakkında + lisans
**Files:** Create `src/GoodByeIO/UI/Pages/AboutPage.cs`, `docs/LICENSE.txt`; Modify `SettingsPage.cs` (About satırı → AboutPage), `Strings.cs`
- AboutPage (admin+viewer): sürüm, lisans (TR+EN kısa özel lisans), "üçüncü taraf açık kaynak bileşen yok — yalnızca .NET Framework 4.8", geliştirici Sergen Çepoğlu / dev.sergencepoglu@gmail.com (kopyalanabilir). `LICENSE.txt` zip'e eklenir.
- [ ] **Step 1:** Strings: `about.*`, lisans metni anahtarları (en/tr). Eşitlik testi geçmeli.
- [ ] **Step 2:** Uygula; build temiz; test PASS. Commit.

### Task 12: Belgeler, sürüm, zip
**Files:** Modify `csproj` (3.0.0), `CommandHandler.Version`, `docs/README.txt`, `docs/vm-test-checklist.md`; Create `dist/GoodByeIO-3.0.0.zip`
- [ ] **Step 1:** Sürümü 3.0.0 yap; README + VM listesine v3 maddeleri (roller, kullanıcı oluştur/sil, yeni gruplar, admin-çıkış, güncelleyici, Hakkında). `LICENSE.txt` zip'e.
- [ ] **Step 2:** `dotnet test` tümü PASS; `dotnet publish -c Release`; zip oluştur ve içeriği doğrula. Commit.

---

## Self-Review
- **Kapsam:** roller (T4,T5), legacy geçiş (T4), viewer salt-okunur + servis reddi (T5,T7), blocked kilit (T5,T7), hesap oluştur/sil + managed guard (T6,T8), yeni gruplar + ClassBlock + gelecekteki aygıt (T2,T3,T9), lock-aktifken (T1), admin-çıkış (T5,T7), güncelleyici (T10), Hakkında/lisans (T11), sürüm/zip (T12) → hepsi bir göreve bağlı.
- **Tip tutarlılığı:** `Role`, `RoleStore`, `Category` (8), `ClassBlock`, `StatusDto.Role`, `Err.Forbidden`, `IUserManager` görevler arası tutarlı.
- **Orantı:** Gövde yok; imza + test adları. Çalışma zamanı UI/servis parçaları VM'de doğrulanır (kullanıcı testi).
