plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}
base { archivesName.set("VoidLauncherSetup") }

android {
    namespace = "io.github.itachicancode.voidlauncher.setup"
    compileSdk = 34
    defaultConfig {
        applicationId = "io.github.itachicancode.voidlauncher.setup"
        minSdk = 24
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
        // Permanent release key when CI provides it; otherwise the debug key so every build is installable for testing.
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
            isMinifyEnabled = false
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }
    lint {
        abortOnError = true
        warningsAsErrors = false
    }
    packaging { resources { excludes += setOf("META-INF/*.kotlin_module", "META-INF/INDEX.LIST", "META-INF/io.netty.versions.properties") } }
}
dependencies {
    implementation("dev.mobile:dadb:1.2.10")
    testImplementation("junit:junit:4.13.2")
}

tasks.withType<Test> {
    testLogging {
        events("passed", "failed", "skipped")
        showExceptions = true
        showCauses = true
        showStackTraces = true
        exceptionFormat = org.gradle.api.tasks.testing.logging.TestExceptionFormat.FULL
        showStandardStreams = true
    }
}
