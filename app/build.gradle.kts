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
        versionCode = 110
        versionName = "1.1.0"
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
    signingConfigs {
        // Release builds use the permanent key when CI provides it (VOID_KEYSTORE ...); otherwise the debug key,
        // so every build is installable for testing. Tagged releases refuse to build without the permanent key.
        System.getenv("VOID_KEYSTORE")?.let { path ->
            create("release") {
                storeFile = file(path)
                storeType = "pkcs12"
                storePassword = System.getenv("VOID_KEYSTORE_PASSWORD")
                keyAlias = System.getenv("VOID_KEY_ALIAS")
                keyPassword = System.getenv("VOID_KEY_PASSWORD")
            }
        }
    }
    buildTypes {
        release {
            isMinifyEnabled = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }
    lint {
        abortOnError = true
        warningsAsErrors = false
    }
}

dependencies {
    testImplementation("junit:junit:4.13.2")
}
