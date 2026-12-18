plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}
base { archivesName.set("VoidLauncher") }

android {
    namespace = "io.github.itachicancode.voidlauncher"
    compileSdk = 34
    defaultConfig {
        applicationId = "io.github.itachicancode.voidlauncher"
        minSdk = 21
        targetSdk = 34
        versionCode = 3
        versionName = "1.0.0-beta3"
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
    lint {
        checkOnly += listOf("NewApi", "InlinedApi")
        abortOnError = true
    }
}
