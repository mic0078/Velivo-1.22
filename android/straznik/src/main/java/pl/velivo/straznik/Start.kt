package pl.velivo.straznik

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent

// po włączeniu telefonu i po aktualizacji Strażnika - ochrona (i VPN, jeśli był włączony) wraca sama
class Start : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) { runCatching { Straz.start(c) }; if (Vpn.wlaczony(c)) Thread { Vpn.wlacz(c) }.start() else runCatching { Ochrona.start(c) } }   // włączony VPN wraca sam (bez „Zawsze włączonego” Androida też)
}
