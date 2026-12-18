# GoodByeIO

**Decide what every account on your Windows PC can reach, before you hand the computer to someone else.**

GoodByeIO is a small Windows 10/11 tool for shared computers and for PCs going to a repair shop. The administrator picks, per user account, which devices, programs, folders and disks are available. Administrators are never restricted.

> [!WARNING]
> **Pre-release.** The logic is covered by automated tests, but the restrictions have not yet been verified end to end on a real installation. Try it in a virtual machine first (see the [VM test checklist](docs/vm-test-checklist.md)).

<p align="center">
  <img src="docs/images/home.png" width="320" alt="Home screen: protection toggle, account selector and restriction settings">
  &nbsp;&nbsp;
  <img src="docs/images/info.png" width="320" alt="Information screen shown to a restricted user">
</p>

## What you can control

| Area | What it does |
|---|---|
| **Devices** | USB storage, CD/DVD, phones and cameras (MTP/PTP), printers, network, Bluetooth, camera, microphone, audio, screenshots. Single devices can be blocked too. |
| **Programs** | Only the programs you check can run. |
| **Folders** | Only the folders you check can be opened, for example just the Desktop. |
| **Disks** | Hide disks. On the Windows disk, browsing is blocked while programs keep working. |
| **System tools** | Command Prompt, PowerShell, Registry Editor, Task Manager and script hosts are off by default. |

Keyboards and mice are never blocked.

## How it works

1. **Install** once with administrator approval. A Windows service does the enforcing.
2. **Create a password** and keep the recovery key that is shown once.
3. **Add accounts** and give each a role.
4. **Pick the restrictions** for each account.
5. **Turn protection on** with the shield card. Saving settings alone does not turn it on.

| Role | Behaviour |
|---|---|
| **Admin** | No restrictions, no sign-in screen. Your own account is pinned to the top of the list and has no settings, so it cannot be changed by mistake. |
| **Restricted** | Sees an information screen at sign-in, presses **Continue**, and works within the limits. The tray icon is read-only and has no Exit. |
| **Cannot sign in** | Sees a notice with a **Sign out** button while protection is on. |

<p align="center">
  <img src="docs/images/users.png" width="320" alt="Users and roles page">
</p>

## Choosing programs and folders

Search the installed programs, or add your own with the file picker or drag and drop. Selecting nothing means everything is allowed.

<p align="center">
  <img src="docs/images/programs.png" width="320" alt="Allowed programs picker">
  &nbsp;&nbsp;
  <img src="docs/images/folders.png" width="320" alt="Allowed folders picker">
</p>

## Sign-in screen

A restricted user is told up front what is available. No password is needed to continue, and **Sign out**, **Shut down** and **Restart** are always there.

<p align="center">
  <img src="docs/images/sign-in.png" width="760" alt="Full-screen information screen at sign-in">
</p>

## USB unlock key and Master USB

<img src="docs/images/usb.png" width="300" align="right" alt="USB unlock key page">

**USB unlock key.** A physical key for when both the password and the recovery key are lost.

**Master USB.** One drive to set up all your computers. It holds the installer, your settings, the accounts and their restrictions, and the unlock key.

1. Go to **Settings → USB unlock key → Create Master USB**.
2. On the other PC, run `kur.bat` from the drive.
3. Enter a password for each account that does not exist there yet.

A running GoodByeIO also notices the drive and offers to load the settings.

> [!CAUTION]
> Treat the drive like a house key. It carries a hash of your password, and plugging it into a protected PC that knows the key **turns protection off and resets the password**. Windows account passwords are never written to it.

<br clear="right">

## Updating

<img src="docs/images/update.png" width="300" align="right" alt="Offline software update page">

**Online.** Open **Settings → Software update**. GoodByeIO checks this repository's releases, and **Download and update** installs the newest one after you enter your password. The download is checked against the SHA-256 that GitHub publishes. GoodByeIO contacts GitHub only while this page is open.

**Offline.**

1. Download the new `GoodByeIO-x.y.z.zip` from the [releases page](../../releases).
2. Open **Settings → Software update**.
3. Under **From a file**, choose the zip, or drag it onto the page, then press **Update**.

Settings are kept. If the new version does not start, the previous one is restored.

<br clear="right">

## Installation

1. Download the latest zip from the [releases page](../../releases) and extract it.
2. Run `GoodByeIO.exe` and click **Install**.
3. Follow the setup screens.

**Requirements:** Windows 10 or 11 and .NET Framework 4.8 (built into Windows). Blocking a single device needs Windows 10 version 2004 or later.

**Uninstall:** Settings → Uninstall GoodByeIO (password required).

The interface is available in English and Turkish.

## Limitations

- A blocked program may appear for a moment before it is closed.
- Microsoft Store apps are not listed and are not blocked, except the screen capture tools.
- Folder limits use NTFS permissions. Blocking the Windows disk relies on an Explorer policy, so also set **Allowed programs** to keep other file managers out.
- If Desktop or Documents is redirected to OneDrive, add the OneDrive folder yourself.
- Screenshots cannot be blocked for phone cameras, screen sharing, or the host of a virtual machine.
- Another administrator, Safe Mode, or removing the disk can get around any of this. Use BitLocker for disk-level protection.

## Troubleshooting

The service logs to `C:\ProgramData\GoodByeIO\goodbyeio.log`. For each signed-in session it records whether the account is restricted, exempt as an administrator, or whether protection is off.

## Building from source

Requires the .NET SDK and the .NET Framework 4.8 targeting pack.

```powershell
dotnet test tests/GoodByeIO.Tests
```

```powershell
dotnet build src/GoodByeIO -c Release
```

The executable is written to `src/GoodByeIO/bin/Release/net48/GoodByeIO.exe`.

| Folder | Contents |
|---|---|
| `src/GoodByeIO/Core` | Rules and decision logic |
| `src/GoodByeIO/Service` | Windows service, enforcement, USB key, updater |
| `src/GoodByeIO/UI` | Tray application and screens |
| `tests/GoodByeIO.Tests` | Automated tests |

## License

Free to use on your own computers. Proprietary, closed source. See [LICENSE](docs/LICENSE.txt).
