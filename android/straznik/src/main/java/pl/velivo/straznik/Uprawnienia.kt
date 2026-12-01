package pl.velivo.straznik

import android.app.AppOpsManager
import android.app.admin.DevicePolicyManager
import android.content.Context
import android.content.pm.ApplicationInfo
import android.content.pm.PackageManager
import android.os.Build
import android.provider.Settings

// 🔎 Aplikacje z uprawnieniami, którymi oszuści przejmują telefon: ułatwienia dostępu (czytanie ekranu i klikanie),
// administrator urządzenia (blokuje odinstalowanie), wyświetlanie nad innymi aplikacjami (fałszywe okna). Plus opcje programisty.
// Aplikacja ze Sklepu Play albo systemowa = spokojnie; spoza Sklepu = ostrzeżenie.
object Uprawnienia {
    class Ryzyko(val pakiet: String, val nazwa: String, val co: String, val ciezkie: Boolean)

    private fun zeSklepu(pm: PackageManager, p: String): Boolean = runCatching {
        val src = if (Build.VERSION.SDK_INT >= 30) pm.getInstallSourceInfo(p).installingPackageName else @Suppress("DEPRECATION") pm.getInstallerPackageName(p)
        src in setOf("com.android.vending", "com.google.android.feedback", "com.sec.android.app.samsungapps", "com.huawei.appmarket", "com.xiaomi.market", "com.heytap.market", "com.oppo.market")
    }.getOrDefault(false)
    private fun systemowa(ai: ApplicationInfo) = ai.flags and (ApplicationInfo.FLAG_SYSTEM or ApplicationInfo.FLAG_UPDATED_SYSTEM_APP) != 0
    // 0 = zaufana (Sklep albo system podpisany kluczem producenta), 1 = wgrana do systemu innym kluczem (przetrwa reset - komis?), 2 = spoza Sklepu
    private fun zaufanie(ctx: Context, p: String): Int {
        val pm = ctx.packageManager
        if (p == ctx.packageName || p.startsWith("pl.velivo") || zeSklepu(pm, p)) return 0
        val ai = runCatching { pm.getApplicationInfo(p, 0) }.getOrNull() ?: return 2
        if (!systemowa(ai)) return 2
        return if (pm.checkSignatures("android", p) == PackageManager.SIGNATURE_MATCH || PRODUCENCI.any { p.startsWith(it) }) 0 else 1
    }
    // aplikacje producentów (Oppo/ColorOS, Xiaomi, Samsung…) bywają podpisane innym kluczem niż system - nie są „wgrane przez komis”
    private val PRODUCENCI = listOf("com.google.android.", "com.android.", "com.coloros.", "com.oppo.", "com.oplus.", "com.heytap.", "com.realme.", "com.miui.", "com.xiaomi.", "com.samsung.", "com.sec.", "com.huawei.", "com.hihonor.", "com.motorola.", "com.sonymobile.", "com.lge.", "com.oneplus.", "com.vivo.", "com.nothing.")
    private fun zaufana(ctx: Context, p: String) = zaufanie(ctx, p) == 0
    private fun skad(ctx: Context, p: String) = if (zaufanie(ctx, p) == 1) Tekst.t("wgrana do systemu – przetrwa reset", "built into the system – survives a reset") else Tekst.t("spoza Sklepu", "not from the Store")
    private fun nazwa(ctx: Context, p: String) = runCatching { ctx.packageManager.getApplicationLabel(ctx.packageManager.getApplicationInfo(p, 0)).toString() }.getOrDefault(p)

    fun dostepnosc(ctx: Context): Set<String> = (Settings.Secure.getString(ctx.contentResolver, Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES) ?: "")
        .split(':').mapNotNull { it.substringBefore('/').takeIf { s -> s.isNotBlank() } }.toSet()

    fun sprawdz(ctx: Context): List<Ryzyko> {
        val t = Tekst::t; val out = ArrayList<Ryzyko>(); val pm = ctx.packageManager
        for (p in dostepnosc(ctx)) if (!zaufana(ctx, p)) out.add(Ryzyko(p, nazwa(ctx, p), t("ma ułatwienia dostępu – może czytać ekran i klikać za Ciebie (", "has accessibility – can read the screen and tap for you (") + skad(ctx, p) + ")", true))
        val dpm = ctx.getSystemService(DevicePolicyManager::class.java)
        for (c in dpm.activeAdmins ?: emptyList()) if (!zaufana(ctx, c.packageName)) out.add(Ryzyko(c.packageName, nazwa(ctx, c.packageName), t("jest administratorem urządzenia – może blokować odinstalowanie (", "is a device admin – can block uninstalling (") + skad(ctx, c.packageName) + ")", true))
        val ops = ctx.getSystemService(AppOpsManager::class.java)
        for (pi in runCatching { pm.getPackagesHoldingPermissions(arrayOf(android.Manifest.permission.SYSTEM_ALERT_WINDOW), 0) }.getOrDefault(emptyList())) {
            val ai = pi.applicationInfo ?: continue
            if (zaufana(ctx, pi.packageName)) continue
            val tryb = runCatching { if (Build.VERSION.SDK_INT >= 29) ops.unsafeCheckOpNoThrow(AppOpsManager.OPSTR_SYSTEM_ALERT_WINDOW, ai.uid, pi.packageName) else @Suppress("DEPRECATION") ops.checkOpNoThrow(AppOpsManager.OPSTR_SYSTEM_ALERT_WINDOW, ai.uid, pi.packageName) }.getOrDefault(AppOpsManager.MODE_ERRORED)
            if (tryb == AppOpsManager.MODE_ALLOWED) out.add(Ryzyko(pi.packageName, nazwa(ctx, pi.packageName), t("może wyświetlać okna nad innymi aplikacjami (", "can draw over other apps (") + skad(ctx, pi.packageName) + ")", false))
        }
        if (Settings.Global.getInt(ctx.contentResolver, Settings.Global.ADB_ENABLED, 0) == 1) out.add(Ryzyko("", t("Debugowanie USB włączone", "USB debugging on"), t("komputer podłączony kablem może instalować aplikacje", "a cable-connected computer can install apps"), false))
        return out
    }
}
