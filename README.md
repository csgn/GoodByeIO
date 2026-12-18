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
| **Devices** | USB storage, CD/DVD, phones and cameras (MTP/PTP), printers, network, Bluetooth, camera, microphone, audio, screenshots. Single devices can be blocked, or allowed while their group is blocked. |
| **Programs** | Only the programs you check can run. |
| **Folders** | Only the folders you check can be opened, for example just the Desktop. |
| **Disks** | Hide disks. On the Windows disk, browsing is blocked while programs keep working. |
| **System tools** | Command Prompt, PowerShell, Registry Editor, Task Manager and scripts/WSL/consoles, each allowed or blocked on its own. |

Keyboards and mice are never blocked.

The home page has three tabs (**Devices**, **Programs**, **Files**) with one rule: a switch that is on means the account can use it. A preset (**Open**, **Repair shop**, **Strict**) fills them in one step, and can be chosen when an account is created.

> [!NOTE]
> A group with an allowed device is enforced by disabling the other devices one by one, so a newly plugged-in device can be visible for a few seconds before it is turned off.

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

## Master USB

<img src="docs/images/usb.png" width="300" align="right" alt="Master USB page">

**One drive, two jobs.** A Master USB is your spare key and also sets up all your other computers. It holds the unlock key, the installer and the settings you choose.

When it is plugged in, GoodByeIO asks what to do, on the desktop and on the sign-in screen; nothing changes until you choose:

- **Pause while the drive is plugged in.** Protection comes back, with a warning, when you remove it. Restricted accounts stay on the desktop; an account that cannot sign in goes back to the lock screen.
- **Turn protection off.** Stays off until you turn it on again.
- **Forgot the password? Reset it.**
- **Ignore.**

Restricted accounts cannot read or change the drive while protection is on or paused.

1. Go to **Settings → Master USB → Create Master USB** and choose what goes on the drive: all accounts, only the default settings, or one account's settings for everyone.
2. On the other PC, open the `.goodbyeio` folder on the drive and run `install.bat`.
3. Enter the password of the computer that created the drive, then one for each account that does not exist there yet.

The settings file on the drive is encrypted with your password (AES-256). The unlock key file is encrypted and tied to that physical drive, so a copy on another drive does not work. **Remove Master USB** deletes the GoodByeIO files from the drive.

A running GoodByeIO also notices the drive and offers to load the settings.

> [!CAUTION]
> Treat the drive like a house key. It can set up other computers, and anyone who plugs it into a protected PC that knows the key **can turn protection off and reset the password**. Windows account passwords are never written to it.

<br clear="right">

## Updating

<img src="docs/images/update.png" width="300" align="right" alt="Offline software update page">

**Online.** Open **Settings → Software update**. GoodByeIO checks this repository's releases, and **Download and update** installs the newest one after you enter your password. The download is checked against the SHA-256 that GitHub publishes. GoodByeIO contacts GitHub only while this page is open.

**From the USB drive.** Copy a newer `GoodByeIO-x.y.z.zip` into the `.goodbyeio` folder of your Master USB. When an administrator plugs it in, GoodByeIO offers to install it.

**Offline.**

1. Download the new `GoodByeIO-x.y.z.zip` from the [releases page](../../releases).
2. Open **Settings → Software update**.
3. Under **From a file**, choose the zip, or drag it onto the page, then press **Update**.

When the update finishes, the window offers to restart GoodByeIO. Settings are kept, and protection keeps running. If the new version does not start, the previous one is restored.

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
- While the Windows disk is closed in Explorer, each allowed folder gets a shortcut on the desktop (through its own drive letter). The desktop itself always stays readable.
- Folder limits use NTFS permissions. Blocking the Windows disk relies on an Explorer policy, so also set **Allowed programs** to keep other file managers out.
- If Desktop or Documents is redirected to OneDrive, add the OneDrive folder yourself.
- Screenshots cannot be blocked for phone cameras, screen sharing, or the host of a virtual machine.
- Another administrator, Safe Mode, or removing the disk can get around any of this. Use BitLocker for disk-level protection.

## Troubleshooting

Open **Settings → Troubleshoot** (also available when the service is stopped). It checks the service, protection, versions, your role and recent errors, can start the service, and copies a report you can send when asking for help.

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

Copyright 2026 Sergen Çepoğlu. Licensed under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE).
