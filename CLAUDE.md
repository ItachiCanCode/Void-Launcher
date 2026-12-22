# CLAUDE.md

Guidance for Claude and other AI assistants (and people) working in this repository.

## What this is

**Void Launcher** is a custom Android TV / Google TV home screen, plus two setup apps that install it on a TV over ADB.

| Part | Folder | Language / UI | Package or output |
|---|---|---|---|
| TV launcher | `app/` | Kotlin, framework views only (no Compose, no AndroidX, no XML layouts) | `io.github.itachicancode.voidlauncher` |
| Phone setup app | `setup-android/` | Kotlin, framework views; one library: `dev.mobile:dadb` (ADB client) | `io.github.itachicancode.voidlauncher.setup` |
| Windows setup app | `setup-windows/` | C# / .NET 8 WinForms, all controls drawn in code | `VoidLauncherSetup.exe` |

Release asset names are part of the contract: the setup apps download `releases/latest/download/VoidLauncher.apk`. Do not rename it without changing `Installer.APK_URL` (Kotlin) and `Core.ApkUrl` (C#).

## Toolchain (match CI)

Android Gradle Plugin 8.5.2, Kotlin 1.9.25, Gradle 8.7 (wrapper checked in: use `./gradlew`), JDK 17, compileSdk/targetSdk 34. Launcher minSdk **21**, phone setup app minSdk **24**; the phone app's integration test is only run against TVs on Android 9+ (dadb failed on Android 6 and 8 emulators).

## Build and test

```
./gradlew assembleDebug lintDebug                 # launcher; lint fails on APIs newer than minSdk (NewApi)
cd setup-android && ./gradlew testDebugUnitTest assembleDebug
dotnet publish setup-windows/VoidLauncherSetup.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Outputs are named after the product: `VoidLauncher-debug.apk`, `VoidLauncherSetup-debug.apk` (set via `base.archivesName`).

CI (`.github/workflows/`):
- `build.yml` builds the launcher and runs lint. `build-setup.yml` builds both setup apps and runs the phone app's unit tests.
- `compat.yml` (**TV Compatibility**) boots TV emulators and runs `scripts/emulator-checks.sh`: suite `smoke` (API 23, 26, 30, 34) is `scripts/smoke-test.sh`, which installs the launcher, reads the real screen with uiautomator, opens the app menu, pins, unpins, checks Back, pins again and checks the favorite survives a restart, and experiments with the Home button; suite `installer` (API 28 only) runs the phone app's install code against the emulator. Results are published as GitHub annotations (a failure message includes what was on screen).
- `release.yml` runs on `v*` tags: builds all three apps, writes `SHA256SUMS.txt`, publishes the release. `scripts/ci-gradle.sh` republishes Gradle errors as annotations.
- Nothing in this sandbox-style environment can build Android: **CI is the compiler.** Read failures from check-run annotations.

## Launcher code (`app/src/main/java/io/github/itachicancode/voidlauncher/MainActivity.kt`)

- `onCreate` installs an uncaught-exception handler that stores the stack trace in SharedPreferences (`launcher` / `crash`); the next start shows it on screen and OK clears it.
- `buildUi()` builds the gradient background, animated blobs (hardware layer; not animated on low-RAM devices) and a vertical `ScrollView` holding `content`.
- `loadApps()` lists `LEANBACK_LAUNCHER` and `LAUNCHER` activities, excluding this app, de-duplicated and sorted.
- `render()` rebuilds the screen: header (title, `headerButton()`s for Wi-Fi and Settings that are hidden if the TV has no such screen, date and time `TextClock`s), Favorites row (or the hint "Long-press any app to pin it here"), All Apps as a `GridLayout` (`gridSection()`).
- `tile()` shows the app's own banner, else its real icon on a backdrop tinted by `dominantColor()`/`shade()`; it sets `contentDescription` (used by the tests) and `tag = AppEntry` (used by the Menu key). Long-press, or Menu / Info / Y, opens `showMenu()`.
- Favorites are an ordered list in SharedPreferences `launcher` / `fav_order` (`Order.kt`, unit-tested; the old unordered `favs` set is migrated once). Hidden apps are the `hidden` string set; the header shows a **Hidden (n)** pill when any exist. The menu offers pin/remove, move left/right, hide, and App info (uninstall happens from there, so the app needs no permission).
- Back is swallowed on purpose so the home screen never closes.

## Setup apps

- Android: `Installer.kt` (no Android APIs: download, ADB key, `install()`, `parseTarget()`, `explain()`), `Scanner.kt` (finds TVs with port 5555 open in the local /24), `Ui.kt` (view factory), `MainActivity.kt` (four-step wizard). `install()` falls back to push + `pm install` if the streaming install fails, and **checks what is really on screen** (`dumpsys activity activities`) instead of trusting `set-home-activity`, which answers "Success" while Android TV keeps its own launcher.
- Windows: `Core.cs` (parsing, scanning, adb download/run, `Explain()`), `Ui.cs` (drawn controls: `VStack`, `Card`, `Para`, `StepRow`, `PillButton`, `StageRow`, `Meter`, `SideBar`), `MainForm.cs` (wizard). All pixel sizes go through `Theme.S()` for high-DPI. `adb start-server` is started without redirected pipes, otherwise the daemon keeps the pipes open and output reading hangs.
- Both mirror each other: same four steps, same wording, same honest handling of the Home button.

## Conventions and gotchas

- Launcher: framework APIs only, sizes in dp times the `dp` field, D-pad first (everything must be reachable and visibly focused with a remote), no network permission.
- ARGB hex colors above `0x7FFFFFFF` need `.toInt()`.
- A trailing lambda binds to the **last** parameter. When you add a parameter to `Installer.install`, check its callers and tests.
- Package visibility on Android 11+ depends on the `<queries>` block in the launcher manifest.
- Keep the docs in step: `README.md` (user-facing, includes the verified Home-button workaround), `CHANGELOG.md`, this file.
- `tools/make_assets.py` regenerates `banner.png`, `docs/banner.png` and `app.ico` (needs Pillow). The app icons are hand-written vector drawables.

## Releases and signing

Tagging `vX.Y.Z` runs `release.yml`: it builds all three apps, refuses to continue unless `VOID_KEYSTORE_B64` and `VOID_KEYSTORE_PASSWORD` exist, checks with `scripts/check-signature.sh` that the Android apps carry the permanent key's fingerprint (`SIGNING_CERT_SHA256` in the workflow, also in SECURITY.md), self-tests the Windows exe, and writes the release page with `scripts/release-notes.sh` from the matching `## X.Y.Z` section of `CHANGELOG.md`. So the changelog heading must be `## X.Y.Z (date)` before a tag is pushed. Non-release builds sign with the debug key (see `signingConfigs` in the Gradle files).

## Facts established by testing (do not undo without re-testing)

- `cmd package set-home-activity` reports Success but the Home button still opens the stock launcher on Android TV emulators (API 26, 28, 30, 34).
- Disabling the stock launcher (`pm disable-user --user 0 <pkg>`) makes Home open Void Launcher; `pm enable <pkg>` restores it. Verified on emulators API 26 and 28.
- dadb 1.2.10 cannot connect to Android 6 (`Failed to parse features`) and its install/push failed on an Android 8 emulator (`Broken pipe`); it works on Android 9. The Windows app uses real adb.
- Android TV 11+ images ask to approve a new ADB key; CI pre-authorizes one through `adb root`.
