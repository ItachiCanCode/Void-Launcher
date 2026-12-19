# Changelog

All notable changes to Void Launcher. Versions follow the release tags.

## 1.0.0-beta3 (2026-12-02)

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
- CI starts the launcher on TV emulators (Android 6, 8, 11 and 14 must pass; Android 9 is advisory because of an emulator display quirk) and checks real on-screen behavior, and runs the phone app's install code against an Android 9 TV emulator.

## 1.0.0-beta2
- First public beta: launcher with Favorites row, Settings and Wi-Fi shortcuts, and basic setup apps.
