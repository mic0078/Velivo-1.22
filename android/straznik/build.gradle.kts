plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 🛡 Velivo Strażnik - osobna aplikacja: oryginalność systemu (zaświadczenie sprzętowe), niebezpieczne uprawnienia aplikacji, ochrona przed fałszywymi stronami
val zmiany = runCatching { ((providers.exec { commandLine("git", "log", "-1", "--format=%ct") }.standardOutput.asText.get().trim().toLong() - 1577836800L) / 60).toInt() }.getOrDefault(2)   // minuty od 2020 do ostatniej zmiany - rośnie z każdą zmianą, niezależnie od tego, ile historii ma kopia (płytka kopia dawała ~50 = „starsza wersja”); zawsze więcej niż dawne liczby zmian

android {
    namespace = "pl.velivo.straznik"
    compileSdk = 35
    defaultConfig {
        applicationId = "pl.velivo.straznik"
        minSdk = 26   // Android 8+ - zaświadczenie sprzętowe jest od Androida 7, kanały powiadomień od 8
        targetSdk = 35
        versionCode = zmiany
        versionName = "1.24.$zmiany"
    }
    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
}

// 🌍 VPN: oficjalna biblioteka WireGuard (GoBackend - tunel w aplikacji, bez roota); minSdk 26 ma java.time i strumienie, więc bez desugaringu
dependencies { implementation("com.wireguard.android:tunnel:1.0.20230706") }

// plik instalacyjny: Velivo-straznik-release.apk
base { archivesName.set("Velivo-straznik") }
