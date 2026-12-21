package pl.velivo.schowek

import android.app.Activity
import android.app.Dialog
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageInstaller
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.ImageDecoder
import android.net.Uri
import android.os.Build
import android.provider.Settings
import android.view.GestureDetector
import android.view.MotionEvent
import android.view.ScaleGestureDetector
import android.view.ViewGroup
import android.webkit.MimeTypeMap
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast

// 👁 otwieranie pobranego pliku w Schowku: obraz - pełny ekran z powiększaniem (dwa palce, dwa stuknięcia), tekst - czytanie w aplikacji,
// APK - instalacja wprost (PackageInstaller, jak w Komunikatorze), film i muzyka - odtwarzacz Velivo albo telefonu, inne - aplikacja telefonu; zawsze skutek albo powód słowami.
object Otworz {
    private fun ext(n: String) = n.substringAfterLast('.', "").lowercase()
    private val OBRAZ = setOf("jpg", "jpeg", "png", "gif", "webp", "bmp", "heic", "heif")
    private val TEKST = setOf("txt", "log", "md", "csv", "json", "xml", "ini", "cfg", "conf", "srt", "sub", "ps1", "bat", "cmd", "kt", "cs", "java", "py", "js", "html", "htm", "css", "yml", "yaml", "nfo")

    fun otworz(a: Activity, uri: Uri, nazwa: String) {
        when (ext(nazwa)) {
            in OBRAZ -> obraz(a, uri, nazwa)
            in TEKST -> tekst(a, uri, nazwa)
            "apk" -> apk(a, uri)
            else -> inna(a, uri, nazwa)
        }
    }

    private fun obraz(a: Activity, uri: Uri, nazwa: String) {
        Thread {
            val bmp = runCatching {
                if (Build.VERSION.SDK_INT >= 28) ImageDecoder.decodeBitmap(ImageDecoder.createSource(a.contentResolver, uri)) { d, info, _ ->
                    val m = maxOf(info.size.width, info.size.height); if (m > 4096) d.setTargetSampleSize((m + 4095) / 4096); d.allocator = ImageDecoder.ALLOCATOR_SOFTWARE }   // obrót z EXIF stosuje ImageDecoder sam
                else a.contentResolver.openInputStream(uri)!!.use { BitmapFactory.decodeStream(it) }
            }.getOrNull()
            a.runOnUiThread { if (bmp == null) inna(a, uri, nazwa) else pokazObraz(a, bmp, nazwa) }
        }.start()
    }

    private fun pokazObraz(a: Activity, bmp: Bitmap, nazwa: String) {
        val d = Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen)
        val iv = ImageView(a).apply { setImageBitmap(bmp); scaleType = ImageView.ScaleType.FIT_CENTER; setBackgroundColor(Color.BLACK) }
        var skala = 1f
        val sg = ScaleGestureDetector(a, object : ScaleGestureDetector.SimpleOnScaleGestureListener() {
            override fun onScale(g: ScaleGestureDetector): Boolean { skala = (skala * g.scaleFactor).coerceIn(1f, 8f); iv.scaleX = skala; iv.scaleY = skala; if (skala == 1f) { iv.translationX = 0f; iv.translationY = 0f }; return true }
        })
        val gd = GestureDetector(a, object : GestureDetector.SimpleOnGestureListener() {
            override fun onDoubleTap(e: MotionEvent): Boolean { skala = if (skala > 1f) 1f else 2.5f; iv.scaleX = skala; iv.scaleY = skala; iv.translationX = 0f; iv.translationY = 0f; return true }
            override fun onScroll(e1: MotionEvent?, e2: MotionEvent, dx: Float, dy: Float): Boolean { if (skala > 1f) { iv.translationX -= dx; iv.translationY -= dy }; return true }
            override fun onSingleTapConfirmed(e: MotionEvent): Boolean { if (skala == 1f) d.dismiss(); return true }
        })
        val ramka = FrameLayout(a).apply {
            setBackgroundColor(Color.BLACK); addView(iv, FrameLayout.LayoutParams(-1, -1))
            addView(TextView(a).apply { text = "✕  $nazwa"; setTextColor(Color.WHITE); textSize = 15f; setPadding(36, 48, 36, 24); setBackgroundColor(0x88000000.toInt()); setOnClickListener { d.dismiss() } }, FrameLayout.LayoutParams(-1, ViewGroup.LayoutParams.WRAP_CONTENT))
            setOnTouchListener { _, e -> sg.onTouchEvent(e); gd.onTouchEvent(e); true }
        }
        d.setContentView(ramka); d.setOnDismissListener { iv.setImageDrawable(null) }; d.show()
    }

    private fun tekst(a: Activity, uri: Uri, nazwa: String) {
        Thread {
            val t = runCatching { a.contentResolver.openInputStream(uri)!!.use { s -> val b = s.readNBytesCompat(2 shl 20); String(b, Charsets.UTF_8) + if (s.read() >= 0) "\n\n…" + Tekst.t("(plik dłuższy niż 2 MB – pokazany początek)", "(file longer than 2 MB – beginning shown)") else "" } }.getOrNull()
            a.runOnUiThread {
                if (t == null) { inna(a, uri, nazwa); return@runOnUiThread }
                val d = Dialog(a, android.R.style.Theme_Material_NoActionBar)
                val kol = android.widget.LinearLayout(a).apply { orientation = android.widget.LinearLayout.VERTICAL; setBackgroundColor(Color.parseColor("#14102A")) }
                kol.addView(TextView(a).apply { text = "✕  $nazwa"; setTextColor(Color.WHITE); textSize = 16f; setPadding(36, 48, 36, 24); setBackgroundColor(Color.parseColor("#1E3A5F")); setOnClickListener { d.dismiss() } })
                kol.addView(ScrollView(a).apply { addView(TextView(a).apply { text = t; setTextColor(Color.parseColor("#ECE8FF")); textSize = 14f; setPadding(36, 24, 36, 48); setTextIsSelectable(true); typeface = android.graphics.Typeface.MONOSPACE }) }, android.widget.LinearLayout.LayoutParams(-1, 0, 1f))
                d.setContentView(kol); d.show()
            }
        }.start()
    }
    private fun java.io.InputStream.readNBytesCompat(n: Int): ByteArray { val b = ByteArray(n); var o = 0; while (o < n) { val r = read(b, o, n - o); if (r <= 0) break; o += r }; return b.copyOf(o) }

    // 📦 jak w Komunikatorze: sesja PackageInstaller - Android pyta „Zainstalować?”; bez zgody na instalowanie z tej aplikacji - ustawienia z wyjaśnieniem
    private fun apk(a: Activity, uri: Uri) {
        if (!a.packageManager.canRequestPackageInstalls()) {
            Toast.makeText(a, Tekst.t("Pozwól Velivo Schowek instalować aplikacje (włącz przełącznik i wróć), potem stuknij plik jeszcze raz.", "Allow Velivo Schowek to install apps (turn the switch on and come back), then tap the file again."), Toast.LENGTH_LONG).show()
            runCatching { a.startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.packageName))) }; return
        }
        Toast.makeText(a, Tekst.t("Przygotowuję instalację…", "Preparing the installation…"), Toast.LENGTH_SHORT).show()
        Thread {
            val err = runCatching {
                val pi = a.packageManager.packageInstaller
                val id = pi.createSession(PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL))
                val act = "pl.velivo.schowek.INSTALL.$id"
                val rcv = object : BroadcastReceiver() {
                    override fun onReceive(c0: Context, i: Intent) {
                        when (i.getIntExtra(PackageInstaller.EXTRA_STATUS, -999)) {
                            PackageInstaller.STATUS_PENDING_USER_ACTION -> { @Suppress("DEPRECATION") val ui = i.getParcelableExtra<Intent>(Intent.EXTRA_INTENT); ui?.let { runCatching { a.startActivity(it.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } } }
                            PackageInstaller.STATUS_SUCCESS -> { runCatching { a.unregisterReceiver(this) }; Toast.makeText(a, Tekst.t("Zainstalowano", "Installed"), Toast.LENGTH_LONG).show() }
                            else -> { runCatching { a.unregisterReceiver(this) }; Toast.makeText(a, Tekst.t("Nie zainstalowano: ", "Not installed: ") + (i.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE) ?: "?"), Toast.LENGTH_LONG).show() }
                        }
                    }
                }
                if (Build.VERSION.SDK_INT >= 33) a.registerReceiver(rcv, IntentFilter(act), Context.RECEIVER_NOT_EXPORTED) else a.registerReceiver(rcv, IntentFilter(act))
                pi.openSession(id).use { ss ->
                    ss.openWrite("app.apk", 0, -1).use { o -> a.contentResolver.openInputStream(uri)!!.use { it.copyTo(o) }; ss.fsync(o) }
                    val flags = PendingIntent.FLAG_UPDATE_CURRENT or (if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0)
                    ss.commit(PendingIntent.getBroadcast(a, id, Intent(act).setPackage(a.packageName), flags).intentSender)
                }
            }.exceptionOrNull()
            if (err != null) a.runOnUiThread { Toast.makeText(a, Tekst.t("Nie zainstalowano: ", "Not installed: ") + (err.message ?: err.javaClass.simpleName), Toast.LENGTH_LONG).show() }
        }.start()
    }

    // inne pliki (PDF, film, muzyka, dokument) - aplikacja telefonu, z prawem odczytu tego jednego pliku
    private fun inna(a: Activity, uri: Uri, nazwa: String) {
        val typ = MimeTypeMap.getSingleton().getMimeTypeFromExtension(ext(nazwa)) ?: a.contentResolver.getType(uri) ?: "*/*"
        val i = Intent(Intent.ACTION_VIEW).setDataAndType(uri, typ).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK).apply { clipData = ClipData.newRawUri(nazwa, uri) }
        // 🎬🎵 film i muzyka - najpierw odtwarzacz Velivo (Velivo Odtwarzacz albo przeglądarka Velivo na telefonie: VLC, wszystkie kodeki - H.265, MKV, FLAC…), bez niej odtwarzacz telefonu
        if (typ.startsWith("video/") || typ.startsWith("audio/")) for (pk in listOf("pl.velivo.odtwarzacz", "pl.velivo.browser", "pl.velivo"))   // Velivo Odtwarzacz, przeglądarka Velivo, wersja ze sklepu - ten sam odtwarzacz
            if (runCatching { a.startActivity(Intent(i).setClassName(pk, "pl.velivo.browser.PlayerActivity")) }.isSuccess) return
        runCatching { a.startActivity(i) }.onFailure { Toast.makeText(a, Tekst.t("Brak aplikacji, która otworzy „$nazwa” – plik jest w Pobrane/Velivo Schowek.", "No app can open “$nazwa” – the file is in Download/Velivo Schowek."), Toast.LENGTH_LONG).show() }
    }
}
