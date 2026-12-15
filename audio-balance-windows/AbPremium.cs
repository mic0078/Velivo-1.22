using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Velivo
{
    // ⭐ Premium - tylko w wersji z Microsoft Store (pakiet). Wersja z instalatora Velivo ma wszystko odblokowane.
    //    Darmowe: wyrównywanie LUFS, Velivo Sonic, widżet. Premium: FULL AUTO i SI, kompresor i VST3, korektor i bardzo ciche, nagrywanie i pliki.
    //    Zakup jednorazowy (dodatek sklepu „Durable”, Product ID poniżej) - licencję sprawdza Microsoft Store; próba 7 dni liczona od pierwszego uruchomienia.
    static class AbPremium
    {
        internal const string ProduktId = "premium";   // Product ID dodatku w Partner Center
        const int DniProby = 7;
        static Func<string, string> get; static Action<string, string> put;
        internal static volatile bool Kupione;
        internal const bool Platne = false;   // ⭐ właściciel 2026-12-15: na razie wszystko bezpłatne (także w Microsoft Store) – wersje płatne później, osobno dla każdego programu; true = próba 7 dni i zakup w sklepie
        internal static bool Sklep => StartZWindows.Spakowany;

        internal static void Init(Func<string, string> g, Action<string, string> p)
        {
            get = g; put = p; Kupione = g("premium-kupione") == "1";   // ostatni znany stan licencji - działa też bez internetu
            if (Sklep && string.IsNullOrEmpty(g("premium-start"))) p("premium-start", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        }
        internal static int DniZostalo
        {
            get
            {
                if (!DateTime.TryParse(get?.Invoke("premium-start"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var s)) return DniProby;
                return Math.Clamp(DniProby - (int)Math.Floor((DateTime.UtcNow - s).TotalDays), 0, DniProby);
            }
        }
        internal static bool Ma => !Platne || !Sklep || Kupione || DniZostalo > 0;
        internal static bool Proba => Platne && Sklep && !Kupione && DniZostalo > 0;

        // licencja z Microsoft Store (zakup, zwrot); bez połączenia zostaje ostatni znany stan
        internal static async Task Sprawdz()
        {
            if (!Platne || !Sklep) return;
            try
            {
                var lic = await Windows.Services.Store.StoreContext.GetDefault().GetAppLicenseAsync();
                bool k = lic.AddOnLicenses.Values.Any(l => l.IsActive && string.Equals(l.InAppOfferToken, ProduktId, StringComparison.OrdinalIgnoreCase));
                Kupione = k; put?.Invoke("premium-kupione", k ? "1" : "0");
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        static async Task<Windows.Services.Store.StoreProduct> Produkt(IntPtr okno)
        {
            var ctx = Windows.Services.Store.StoreContext.GetDefault(); WinRT.Interop.InitializeWithWindow.Initialize(ctx, okno);
            var r = await ctx.GetAssociatedStoreProductsAsync(new[] { "Durable" });
            return r.Products.Values.FirstOrDefault(x => string.Equals(x.InAppOfferToken, ProduktId, StringComparison.OrdinalIgnoreCase));
        }
        internal static async Task<string> Cena(IntPtr okno) { try { return (await Produkt(okno))?.Price?.FormattedPrice; } catch (Exception) { return null; } }

        // null - kupione; "" - użytkownik zrezygnował; inaczej powód słowami
        internal static async Task<string> Kup(IntPtr okno)
        {
            try
            {
                var p = await Produkt(okno);
                if (p == null) return L.T("Premium nie jest jeszcze dostępne w Microsoft Store – spróbuj później.");
                var r = await p.RequestPurchaseAsync();
                if (r.Status == Windows.Services.Store.StorePurchaseStatus.Succeeded || r.Status == Windows.Services.Store.StorePurchaseStatus.AlreadyPurchased)
                { Kupione = true; put?.Invoke("premium-kupione", "1"); App.LogInfo("Premium kupione"); return null; }
                if (r.Status == Windows.Services.Store.StorePurchaseStatus.NotPurchased) return "";
                return r.Status == Windows.Services.Store.StorePurchaseStatus.NetworkError ? L.T("Brak połączenia z Microsoft Store – sprawdź internet i spróbuj jeszcze raz.") : L.T("Microsoft Store nie zrealizował zakupu – spróbuj jeszcze raz.");
            }
            catch (Exception ex) { App.LogError(ex); return L.T("Microsoft Store nie zrealizował zakupu – spróbuj jeszcze raz."); }
        }
    }
}
