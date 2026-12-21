plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 📋 Velivo Schowek na Androida - osobna, lekka aplikacja: pliki telefon ↔ moje komputery (ten sam protokół i szyfrowanie co Velivo Schowek na Windows).
val zmiany = runCatching { ((providers.exec { commandLine("git", "log", "-1", "--format=%ct") }.standardOutput.asText.get().trim().toLong() - 1577836800L) / 60).toInt() }.getOrDefault(2)   // minuty od 2020 do ostatniej zmiany - rośnie z każdą zmianą, niezależnie od tego, ile historii ma kopia (płytka kopia dawała ~50 = „starsza wersja”); zawsze więcej niż dawne liczby zmian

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
