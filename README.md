# Void Launcher

![Void Launcher](docs/banner.png)

[![Build APK](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/build.yml/badge.svg)](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/build.yml)
[![Setup apps](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/build-setup.yml/badge.svg)](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/build-setup.yml)
[![TV Compatibility](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/compat.yml/badge.svg)](https://github.com/ItachiCanCode/Void-Launcher/actions/workflows/compat.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A custom home screen for **Android TV and Google TV**: a frosted-glass look, an app grid that shows every app's own artwork, a Favorites row, a clock, and quick Wi-Fi and Settings shortcuts. Built for the remote, with no ads, no analytics and no third-party libraries. **Beta.**

## Features
- **All your apps in a grid**, A to Z, with names always visible. Each app keeps its **original artwork**: its own TV banner, or its real icon on a backdrop tinted from the icon's colors.
- **Favorites row** on top. Pin the apps you use most.
- **App menu** on any app: pin or unpin, App info, Uninstall. Open it with a long-press on OK, or the Menu / Info button on your remote.
- **Header** with the clock and date, plus Wi-Fi and Settings shortcuts (shown only if your TV has those screens).
- Smooth focus animations and scrolling. The background animation switches itself off on low-memory TVs.
- Back never closes the home screen.
- If something ever goes wrong, the next start shows the error on screen (press OK to retry), so you can report it.
- Privacy: the launcher has **no internet permission**. The only permission it asks for is the one needed to uninstall apps from the menu.

## Install on your TV

You need a way to send the app to the TV. The easy way is one of the **setup apps**, which walk you through every step inside the app. Download them from the [latest release](https://github.com/ItachiCanCode/Void-Launcher/releases/latest).

| | Setup app | Works with |
|---|---|---|
| Phone | `VoidLauncherSetup-Android.apk` | Android phone or tablet (Android 7+), TV on Android 9 or newer. For older TVs use the Windows app |
| Windows PC | `VoidLauncherSetup.exe` | Windows 10 or 11 (64-bit), any Android TV |
| Manual | `VoidLauncher.apk` | Any TV, using adb or a USB stick |

Both setup apps open with a guide: **Welcome, Prepare your TV, Find your TV, Install**. They scan your network for the TV, show a live checklist while installing, and explain any problem in plain words.

### Step 1: turn on debugging on the TV (once)
1. Open **Settings** on the TV.
2. Go to **Device Preferences > About** (on some TVs: **System > About**).
3. Select **Android TV OS build** (or **Build**) and press **OK 7 times**, until it says you are a developer.
4. Press Back and open **Developer options**.
5. Turn on **USB debugging**. If you also see **Network debugging** or **ADB debugging over network**, turn that on too.

A TV that only offers *Wireless debugging* with a pairing code is not supported by the setup apps. Use a USB stick instead (see Manual install).

### Step 2: run a setup app
Open the setup app on your phone or PC, follow the four steps, and when the TV shows **Allow USB debugging?**, tick **Always allow** and choose **Allow**. Your phone or PC must be on the same network as the TV.

Windows will say "unknown publisher" the first time, because the app is not code-signed. Choose **More info**, then **Run anyway**. The app downloads Google's official `adb` tool and Void Launcher from GitHub. You can check any download against `SHA256SUMS.txt` on the release page.

### Manual install
With adb on a computer (use your TV's own IP address, shown under Settings > Network & Internet):
```
adb connect 192.168.1.50
adb install VoidLauncher.apk
```
Without a computer, copy `VoidLauncher.apk` to a USB stick, plug it into the TV and open it with a file manager app, or use a sideloading app such as *Send Files to TV*.

## Using Void Launcher

| Action | Remote |
|---|---|
| Move focus | D-pad |
| Open an app | OK |
| App menu (pin, info, uninstall) | Long-press OK, or the Menu / Info button |
| After an error screen, try again | OK |

When you have no favorites yet, the top row tells you how to add one.

## Make it your Home button (advanced)

**By default, Android TV keeps its own home screen on the Home button.** The setup apps ask Android to switch, but most TVs ignore the request, so after installing you open Void Launcher from the TV's apps list.

If you want the **Home button** to open Void Launcher, the usual approach is to switch off the TV's stock launcher. It is reversible, and it is the only way I know of that works without root. In our emulator tests (Android 8, 9, 11 and 14 TV images) disabling the stock launcher made Home open Void Launcher, and enabling it again restored the original. I have not been able to test it on physical TVs, so treat it as "works on the emulator, reported by others to work on many TVs".

1. Install Void Launcher first and make sure it opens from the apps list.
2. With adb connected (see Manual install), find the stock launcher's name:
   ```
   adb shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME
   ```
   It usually prints `com.google.android.tvlauncher/...` (Android TV) or something like `com.google.android.apps.tv.launcherx/...` (Google TV).
3. Disable it, using the part before the `/`:
   ```
   adb shell pm disable-user --user 0 com.google.android.tvlauncher
   ```
4. Press Home. Void Launcher opens.

**To undo it at any time:**
```
adb shell pm enable com.google.android.tvlauncher
```

Things to know:
- If you uninstall Void Launcher while the stock launcher is disabled, the TV may have no home screen. Run the `enable` command above to fix that.
- Some features of the stock launcher (such as recommendations and live channels rows) will be gone while it is disabled.
- TV system updates can switch the stock launcher back on.
- Amazon Fire TV and some provider-locked TVs do not allow this at all.

## Compatibility

- **Launcher:** written for Android 5.0 (API 21) up to Android 14, at 720p, 1080p and 4K. The build fails if the code uses anything newer than Android 5.0 without a guard.
- **Tested automatically:** every change runs the launcher on TV emulators (see the **TV Compatibility** badge and workflow). On Android 6, 8, 11 and 14 the test installs the launcher the way the setup apps do, opens it, reads what is on screen, presses remote keys, opens the app menu, pins an app, unpins it, checks that Back does not leave, pins again and checks the favorite survives a restart, and looks for crashes. All of that must pass. On the Android 9 emulator the same test runs as advisory only: that emulator image sometimes does not show the menu dialog to the test tool, although the launcher's own log shows the dialog was opened. The phone setup app's install code is tested on that Android 9 emulator.
- **Not tested:** Android 5 and 7 (the Android 5 emulator cannot start in CI), and physical TVs. Please tell us what works and what doesn't: open an [issue](https://github.com/ItachiCanCode/Void-Launcher/issues) with your TV model and Android version.
- **Phone setup app:** needs a phone with Android 7+. Its install code is verified against TV emulators on Android 9 and newer; on an Android 8 emulator its ADB library failed, so for TVs older than Android 9 use the Windows app or install manually.
- **Windows setup app:** it builds in CI and runs the same adb commands the emulator test uses, but nobody has run the finished app end to end on a PC yet. If something is off, please open an issue.

## Troubleshooting

| Problem | What to do |
|---|---|
| "The TV refused the connection" | On the TV, turn on USB debugging (and Network debugging if offered), then try again. |
| "Couldn't reach the TV" | Check the IP address, and that your phone or PC is on the same Wi-Fi or network as the TV. |
| The TV shows "Allow USB debugging?" and nothing happens | Choose **Allow** on the TV. Tick **Always allow** so it doesn't ask again. |
| "No TV found" when scanning | Debugging must be on (Step 1). Type the IP address by hand if the scan still misses it. |
| "No published release" | Download `VoidLauncher.apk` from the Releases page and install it manually. |
| The Home button still opens the old home screen | That is how Android TV works by default. See *Make it your Home button*. |
| A red error screen appears | Photograph it, press OK to retry, and send the text in an issue. |
| An app's tile looks wrong or has no banner | Some apps do not ship a TV banner. Void Launcher then shows the app's icon. |

## Build from source

You need JDK 17 and the Android SDK (platform 34). Gradle is included (`./gradlew`).

```
./gradlew assembleDebug                      # launcher -> app/build/outputs/apk/debug/VoidLauncher-debug.apk
./gradlew lintDebug                          # fails if the code needs an API newer than Android 5.0

cd setup-android
./gradlew testDebugUnitTest assembleDebug    # phone setup app -> VoidLauncherSetup-debug.apk

dotnet publish setup-windows/VoidLauncherSetup.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Pushing a tag such as `v1.0.0` builds all three apps in GitHub Actions and publishes them, with checksums, as a release.

## Project structure
```
app/                     the TV launcher (Kotlin, framework views only, no libraries)
setup-android/           phone setup app (Kotlin, one library: dadb, an ADB client)
setup-windows/           Windows setup app (C#, WinForms, drawn in code)
scripts/                 emulator tests and CI helpers
tools/make_assets.py     regenerates the banner, README image and Windows icon
docs/                    README images
.github/workflows/       build, setup-app build, TV compatibility tests, release
```

## Contributing
See [CONTRIBUTING.md](CONTRIBUTING.md). [CLAUDE.md](CLAUDE.md) explains the code layout and conventions for people and AI assistants alike. Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## License
MIT. See [LICENSE](LICENSE).
