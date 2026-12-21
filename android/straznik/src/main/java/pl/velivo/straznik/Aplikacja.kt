package pl.velivo.straznik

import android.app.Application

// 🌍 przy starcie procesu: „Zawsze włączony VPN” Androida (także po restarcie telefonu) włącza wybrany tryb - VPN Strażnika albo ochronę linków
class Aplikacja : Application() {
    override fun onCreate() { super.onCreate(); Vpn.przyStarcie(this) }
}
