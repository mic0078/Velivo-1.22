package pl.velivo.straznik

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent

// po włączeniu telefonu i po aktualizacji Strażnika - ochrona wraca sama
class Start : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) { runCatching { Straz.start(c) }; runCatching { Ochrona.start(c) } }
}
