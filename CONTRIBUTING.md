# Contributing

Thanks for helping. Void Launcher is small on purpose, so changes are easy to review.

## Setup
- JDK 17 and the Android SDK (platform 34). Gradle comes with the repo: use `./gradlew`.
- Windows app: the .NET 8 SDK.

## Before you open a pull request
1. Branch from `main`, keep the change focused.
2. Run `./gradlew assembleDebug lintDebug`. For the phone app: `cd setup-android && ./gradlew testDebugUnitTest assembleDebug`.
3. If you touched UI or focus behavior, try it on a TV or emulator with a remote (D-pad), not just a mouse.
4. Update `README.md` and `CHANGELOG.md` if users will notice the change.
5. The CI checks must pass: **Build APK**, **Build Setup Apps**, **TV Compatibility**.

## Conventions
See [CLAUDE.md](CLAUDE.md): framework views only in the launcher, dp-based sizes, D-pad first, the `.toInt()` rule for ARGB colors, and why Back is swallowed.

## Reporting a problem
Open an issue with your TV model, Android version and, if you saw one, the text of the red error screen.
