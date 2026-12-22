# Security

Void Launcher is a home screen for Android TV plus two small tools that install it. This page says what they can and can't do, how to check that a download is genuine, and how to report a problem.

## What the apps can do

| App | Permissions | Network use |
|---|---|---|
| **Void Launcher** (TV) | **None.** It asks Android for no permissions at all. | **None.** It has no internet permission. Nothing leaves your TV. |
| **Setup app for Android** | Internet only | Downloads the launcher and its checksum list from this repository's GitHub release, and talks to *your* TV on your own network (ADB, port 5555). |
| **Setup app for Windows** | Runs as a normal user, no admin rights | Downloads Google's official `adb` tool and the launcher from GitHub, and talks to *your* TV on your own network. |

- The launcher stores only your favorites and hidden apps, on the TV, in its private app storage. It has no analytics, no ads and no accounts.
- Backups are switched off for the Android apps (`allowBackup=false`), and they refuse plain-HTTP connections.
- The setup apps **check the downloaded launcher against the published SHA-256 checksum** and stop if it does not match. (A file you pick yourself in the Windows app is not checked.)
- The setup apps only ever run a fixed set of commands on your TV: install the launcher, ask Android which home screen is showing, and, if you choose "Make it my Home button", switch your TV's own home screen app off or back on. Names of apps are checked before they are put into any command.
- The optional "Make it my Home button" tool is reversible: "Restore this TV's original home screen" switches the original app back on. If the launcher is ever uninstalled while the original is off, the same restore button (or `adb shell pm enable <package>`) fixes it.

## Checking a download

Every release lists a **SHA256SUMS.txt**. On Windows: `certutil -hashfile VoidLauncher.apk SHA256`; on macOS or Linux: `sha256sum VoidLauncher.apk`. The result must equal the line in SHA256SUMS.txt.

The Android apps are signed with the Void Launcher release key. Its certificate fingerprint is:

```
SHA-256: 0D:55:0D:E4:99:84:56:46:04:3C:8F:CD:49:45:86:D2:E5:C3:9F:B5:1C:6D:AE:58:A5:35:D6:3E:49:E3:54:AB
```

You can check it with the Android SDK tool: `apksigner verify --print-certs VoidLauncher.apk`. Android also refuses to install an update that is signed with a different key than the app already on the device, which protects you from look-alike updates.

## Google Play Protect, "unknown developer" and similar notices

Android and Windows warn about software that does not come from their app stores, whatever it does. Expect one of these:

- **Android: "App not scanned" or "Blocked by Play Protect".** Void Launcher is installed outside Google Play, so Google has not scanned it before. Choose **More details**, then **Install anyway**, or **Scan app** to let Google check it. Nothing in these apps asks for permissions that Play Protect treats as dangerous, but only Google decides what it shows, and this project cannot turn the notice off.
- **Windows SmartScreen: "Windows protected your PC".** The Windows app is not code-signed (that needs a paid certificate). Choose **More info**, then **Run anyway**, after checking the checksum above.

If you are not comfortable with that, you can read every line of the source and build the apps yourself (see the README).

## Reporting a vulnerability

Please use GitHub's private reporting: https://github.com/ItachiCanCode/Void-Launcher/security/advisories/new . Do not open a public issue for a security problem. You will get an answer within a few days.

## For the maintainer: signing key and secrets

Releases are built by GitHub Actions and refuse to build without the permanent key, so a release can never be signed with a temporary key by accident. Add two repository secrets (Settings, Secrets and variables, Actions):

| Secret | Value |
|---|---|
| `VOID_KEYSTORE_B64` | the whole contents of `keystore.b64` (the key file, base64) |
| `VOID_KEYSTORE_PASSWORD` | the key file's password |

Keep a copy of the key file and password somewhere safe and private. **Anyone with the key can publish updates that Android accepts as yours; if you lose it, existing installs can only be updated after uninstalling.** Never commit the key. The fingerprint above must match the key (the release workflow checks this).
