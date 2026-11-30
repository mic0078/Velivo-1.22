plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 📋 Velivo Schowek na Androida - osobna, lekka aplikacja: pliki telefon ↔ moje komputery (ten sam protokół i szyfrowanie co Velivo Schowek na Windows).
val zmiany = runCatching { providers.exec { commandLine("git", "rev-list", "--count", "HEAD") }.standardOutput.asText.get().trim().toInt() }.getOrDefault(2)

android {
    namespace = "pl.velivo.schowek"
    compileSdk = 35
    defaultConfig {
        applicationId = "pl.velivo.schowek"
        minSdk = 29
        targetSdk = 35
        versionCode = zmiany
        versionName = "1.24.$zmiany"
    }
    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
}

// plik instalacyjny: Velivo-schowek-release.apk
base { archivesName.set("Velivo-schowek") }
