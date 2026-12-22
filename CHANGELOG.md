# Changelog

All notable changes to Void Launcher. Versions follow the release tags.

## 1.1.0 (2026-12-21)

The first stable version: a launcher you can install with three taps and use every day.

### Launcher
- **Hide apps** you never use (menu: "Hide from Home") and bring them back from the **Hidden** button in the header.
- **Reorder your favorites** with "Move left" and "Move right".
- Every app shows its **original artwork**: its own TV banner, or its real icon on a backdrop tinted from the icon.
- Wrapping app grid with clear names, clock and date, Wi-Fi and Settings shortcuts, and a menu on every app (long-press OK, or the Menu / Info button): pin, move, hide, App info.
- **No permissions at all.** The Uninstall entry, which needed a permission, is gone: open **App info** to uninstall an app.
- Release build with unused code removed, backups off, no internet permission.

### Setup apps (Android and Windows)
- Completely redesigned: **three calm screens** (Get your TV ready, Choose your TV, Install) with the step-by-step guide built in. Your TV is found automatically.
- **The download is checked** against the published SHA-256 checksum before anything is installed on your TV.
- **"Make it my Home button"**: an optional tool that switches off the TV's own home screen app so the Home button opens Void Launcher, with **"Restore this TV's original home screen"** to undo it. It checks the result and puts everything back at once if Void Launcher does not take over.
- Clear, plain-language messages for every failure.
- The Windows app is much smaller to download (compressed single file).

### Security
- Releases are signed with a permanent release key; its fingerprint is in the README and SECURITY.md, and the release pipeline refuses to publish anything signed with another key.
- New SECURITY.md: what each app can do, how to verify a download, how to report a problem.

### Quality
- Emulator tests on Android 6, 8, 11 and 14 install the shipped (shrunk) release build, press remote keys, open menus, pin, hide, unhide, unpin, check Back and persistence, and look for crashes. The phone app's install code, checksum check and Home button tool run against an Android 9 emulator.
- The Windows app runs a self-test on a real Windows machine in CI: logic checks plus a rendering of every screen.
- Android lint is now fully enabled; unit tests cover favorites ordering, address parsing, checksums and error messages.

### Upgrading from a beta
Android treats this version as a different app from the betas (new name and signature). Uninstall the beta from the TV and phone first; favorites from the beta do not carry over.

## 1.0.0-beta4 (2026-12-19)

### Changed
- The Windows setup app download is much smaller: the single file is now compressed (about half of the 150 MB it was).
- Kotlin 1.9.25 (patch update).
- Dependabot now only proposes low-risk updates. Major upgrades, and Android Gradle Plugin, Kotlin and Gradle minor upgrades, are done by hand.

### Testing
- The Android 9 emulator behavior test was removed (that emulator image sometimes does not show dialogs to the test tool). The launcher is still tested on Android 6, 8, 11 and 14 emulators, and the phone app's install code on an Android 9 emulator.

## 1.0.0-beta3 (2026-12-19)

### Added
- **Setup apps with a built-in guide.** The Android phone app and the Windows app are now four-step wizards (Welcome, Prepare your TV, Find your TV, Install). They scan the network for TVs, show a live install checklist, and explain failures in plain words.
- Every app tile shows the app's **original artwork**: its TV banner, or its real icon on a backdrop tinted from the icon.
- App menu (long-press OK, or the Menu / Info / Y button): pin or unpin, App info, Uninstall.
- Date next to the clock, plus Wi-Fi and Settings shortcuts that only appear if the TV has those screens.
- Real artwork: TV banner, app icons for all three apps, Windows icon.
- Gradle wrapper (`./gradlew`), so building needs no separate Gradle install.
- SHA-256 checksums on every release.

### Changed
- The app list is now a wrapping grid with larger, always-visible labels.
- Real package names: `io.github.itachicancode.voidlauncher` (launcher) and `io.github.itachicancode.voidlauncher.setup` (phone app). This is a new app to Android: remove an older test build before installing.
- Project renamed to **Void Launcher**; release files are `VoidLauncher.apk`, `VoidLauncherSetup-Android.apk`, `VoidLauncherSetup.exe`.
- The setup apps now report truthfully whether Void Launcher became the home screen. Android often answers "Success" to the set-home command and still keeps its own launcher. The README explains the reversible way to take over the Home button.
- Minimum Android version is 5.0 (API 21), enforced by lint.

### Fixed
- Pin, unpin and Back behavior verified end to end on TV emulators.
- Installing on TVs that reject the streaming install now falls back to the classic method.

### Testing
- CI starts the launcher on TV emulators (Android 6, 8, 11 and 14) and checks real on-screen behavior, and runs the phone app's install code against an Android 9 TV emulator.

## 1.0.0-beta2
- First public beta: launcher with Favorites row, Settings and Wi-Fi shortcuts, and basic setup apps.
