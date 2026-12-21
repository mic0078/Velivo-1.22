// Velivo Sonic by Velivo Labs - MichAel – autorski silnik dźwięku Velivo: filtr Windows (APO), który oddaje cały dźwięk do Audio Balance.
// Wpina się w prawdziwe głośniki (efekt urządzenia, EFX) – bez wirtualnego kabla. Działa w usłudze dźwięku Windows (audiodg.exe),
// dlatego jest w C++ i nic tu nie może czekać (bez plików, okien i blokad w APOProcess).
// Rejestrację (COM, AudioEngine, FxProperties urządzenia) robi Instalator (C#) – z kopią i przywracaniem.

#include <windows.h>
#include <unknwn.h>
#include <mmreg.h>
#include <ks.h>
#include <ksmedia.h>
#include <audioenginebaseapo.h>
#include <audiomediatype.h>
#include <new>
#include <stdio.h>
#include <math.h>
#include <stdarg.h>
#include <sddl.h>

// 🔗 most do Audio Balance: wspólna pamięć (filtr pisze wejście, Audio Balance oddaje przetworzone), stałe opóźnienie ustawia Audio Balance.
// Gdy Audio Balance nie działa / nie zdąży - dźwięk idzie bez zmian (nigdy cisza). Jeden filtr naraz jest „właścicielem” mostu (pozostałe przepuszczają).
#pragma pack(push, 8)
struct Most
{
    volatile LONG magic, wersja, czestotliwosc, kanaly;   // 'VAPO', 1
    volatile LONGLONG wejscie, wyjscie;                   // ile ramek zapisał filtr / ile oddał Audio Balance (od początku)
    volatile LONGLONG filtrTik, abTik;                    // GetTickCount64 - znak życia obu stron
    volatile LONG abWlaczony, opoznienie;                 // Audio Balance przetwarza (1/0); opóźnienie w ramkach
    volatile LONGLONG wlasciciel;                         // który filtr (instancja) prowadzi most
    volatile LONG spoznienia;                             // ile razy Audio Balance nie zdążył (kawałek zastępczy) - Audio Balance zapisuje to w dzienniku
    BYTE zapas[128 - 68];
};
#pragma pack(pop)
static const UINT32 PIERSCIEN = 65536;   // ramek stereo w każdym pierścieniu (~1,4 s przy 48 kHz)
static const SIZE_T ROZMIAR = sizeof(Most) + 2ull * PIERSCIEN * 2 * sizeof(float);

// kody błędów silnika dźwięku (audioenginebaseapo.h) - zapasowo, gdy starszy zestaw SDK ich nie ma
#ifndef APOERR_APO_LOCKED
#define APOERR_APO_LOCKED ((HRESULT)0x887D000AL)
#endif
#ifndef APOERR_ALREADY_UNLOCKED
#define APOERR_ALREADY_UNLOCKED ((HRESULT)0x887D0006L)
#endif
#ifndef APOERR_NUM_CONNECTIONS_INVALID
#define APOERR_NUM_CONNECTIONS_INVALID ((HRESULT)0x887D0007L)
#endif
#ifndef APOERR_FORMAT_NOT_SUPPORTED
#define APOERR_FORMAT_NOT_SUPPORTED ((HRESULT)0x887D0003L)
#endif

// {373FF687-DF27-456F-8B4A-D4CB287AD4D1}
static const CLSID CLSID_VelivoApo = { 0x373ff687, 0xdf27, 0x456f, { 0x8b, 0x4a, 0xd4, 0xcb, 0x28, 0x7a, 0xd4, 0xd1 } };

static LONG g_obiekty = 0, g_blokady = 0, g_wpisy = 0;

static void Dziennik(const wchar_t* fmt, ...);
// 🔬 krok rozmowy Windows z filtrem (najwyżej 60 wpisów na uruchomienie usługi) - widać, na którym kroku Windows się zatrzymuje
#define Krok(...) do { if (InterlockedIncrement(&g_wpisy) <= 60) Dziennik(__VA_ARGS__); } while (0)
static const wchar_t* Iid(REFIID r, wchar_t* b) { StringFromGUID2(r, b, 40); return b; }
// 🔬 dziennik filtra (C:\ProgramData\Velivo\APO\filtr.log) - tylko poza wątkiem dźwięku; Audio Balance czyta go i mówi słowami, co jest nie tak
static void Dziennik(const wchar_t* fmt, ...)
{
    wchar_t sciezka[MAX_PATH]; if (!ExpandEnvironmentStringsW(L"%ProgramData%\\Velivo\\APO\\filtr.log", sciezka, MAX_PATH)) return;
    HANDLE h = CreateFileW(sciezka, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    LARGE_INTEGER sz; if (GetFileSizeEx(h, &sz) && sz.QuadPart > 256 * 1024) { CloseHandle(h); h = CreateFileW(sciezka, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr); if (h == INVALID_HANDLE_VALUE) return; }
    SYSTEMTIME t; GetLocalTime(&t); wchar_t b[600]; int n = swprintf_s(b, L"%04d-%02d-%02d %02d:%02d:%02d ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list a; va_start(a, fmt); n += vswprintf_s(b + n, 600 - n - 3, fmt, a); va_end(a); b[n++] = L'\r'; b[n++] = L'\n';
    char u[1800]; int m = WideCharToMultiByte(CP_UTF8, 0, b, n, u, sizeof(u), nullptr, nullptr); DWORD w; if (m > 0) WriteFile(h, u, (DWORD)m, &w, nullptr); CloseHandle(h);
}

// format: tylko 32-bitowe liczby zmiennoprzecinkowe (tak pracuje silnik dźwięku Windows)
static bool JestFloat(const WAVEFORMATEX* f)
{
    if (!f || f->wBitsPerSample != 32) return false;
    if (f->wFormatTag == WAVE_FORMAT_IEEE_FLOAT) return true;
    if (f->wFormatTag == WAVE_FORMAT_EXTENSIBLE && f->cbSize >= 22)
        return IsEqualGUID(reinterpret_cast<const WAVEFORMATEXTENSIBLE*>(f)->SubFormat, KSDATAFORMAT_SUBTYPE_IEEE_FLOAT) != FALSE;
    return false;
}

class VelivoApo : public IAudioProcessingObject, public IAudioProcessingObjectRT, public IAudioProcessingObjectConfiguration, public IAudioSystemEffects2
{
    LONG ref = 1; UINT32 kanaly = 2, czest = 48000; bool zablokowany = false, opozniony = false, zastepczy = false; float gZast = 1.0f; LONG dPrev = 0;
    ULONGLONG ostatni = 0; LONGLONG swiezeOd = 0; UINT32 cisza = 0;   // linia opóźniająca po ciszy: ostatnie wywołanie, od którego miejsca dane są nowe, ile ciszy już podano
    HANDLE mapa = nullptr, zdarzenie = nullptr; Most* most = nullptr;
    void Otworz()
    {   // poza wątkiem dźwięku (LockForProcess): pamięć i zdarzenie dostępne dla Audio Balance użytkownika (także niższy poziom integralności)
        if (most) return;
        PSECURITY_DESCRIPTOR sd = nullptr;
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GA;;;IU)S:(ML;;NW;;;LW)", SDDL_REVISION_1, &sd, nullptr)) sd = nullptr;
        SECURITY_ATTRIBUTES sa = { sizeof(sa), sd, FALSE };
        mapa = CreateFileMappingW(INVALID_HANDLE_VALUE, sd ? &sa : nullptr, PAGE_READWRITE, (DWORD)(ROZMIAR >> 32), (DWORD)ROZMIAR, L"Global\\VelivoApo.Most");
        if (mapa) most = static_cast<Most*>(MapViewOfFile(mapa, FILE_MAP_ALL_ACCESS, 0, 0, ROZMIAR));
        zdarzenie = CreateEventW(sd ? &sa : nullptr, FALSE, FALSE, L"Global\\VelivoApo.Dane");
        if (sd) LocalFree(sd);
        if (most && most->magic != 0x4F504156) { most->wersja = 1; most->opoznienie = 1440; most->magic = 0x4F504156; }
        Dziennik(L"most: %s (kod %lu)", most ? L"pamięć gotowa" : L"BŁĄD pamięci", most ? 0 : GetLastError());
    }
    void Zamknij() { if (most) UnmapViewOfFile(most); if (mapa) CloseHandle(mapa); if (zdarzenie) CloseHandle(zdarzenie); most = nullptr; mapa = zdarzenie = nullptr; }
public:
    // 🧩 agregacja COM: silnik dźwięku Windows tworzy filtr „wewnątrz” swojego obiektu (CreateInstance z pOuter) - bez tego filtr nigdy nie startował
    struct Wewn : IUnknown
    {
        VelivoApo* o = nullptr;
        STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override { return o->QiWewn(riid, ppv); }
        STDMETHODIMP_(ULONG) AddRef() override { return (ULONG)InterlockedIncrement(&o->ref); }
        STDMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&o->ref); if (r == 0) delete o; return (ULONG)r; }
    } wewn;
    IUnknown* zew = nullptr;   // do kogo idą QueryInterface/AddRef/Release interfejsów filtra: obiekt Windows (agregacja) albo własny
    explicit VelivoApo(IUnknown* outer) { wewn.o = this; zew = outer ? outer : static_cast<IUnknown*>(&wewn); InterlockedIncrement(&g_obiekty); }
    HRESULT QiWewn(REFIID riid, void** ppv)
    {
        if (!ppv) return E_POINTER;
        if (riid == __uuidof(IUnknown)) { *ppv = static_cast<IUnknown*>(&wewn); wewn.AddRef(); return S_OK; }
        if (riid == __uuidof(IAudioProcessingObject)) *ppv = static_cast<IAudioProcessingObject*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectRT)) *ppv = static_cast<IAudioProcessingObjectRT*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectConfiguration)) *ppv = static_cast<IAudioProcessingObjectConfiguration*>(this);
        else if (riid == __uuidof(IAudioSystemEffects) || riid == __uuidof(IAudioSystemEffects2)) *ppv = static_cast<IAudioSystemEffects2*>(this);
        else { wchar_t b[40]; Krok(L"Windows pyta o nieobsługiwany interfejs %s", Iid(riid, b)); *ppv = nullptr; return E_NOINTERFACE; }
        zew->AddRef(); return S_OK;
    }
    virtual ~VelivoApo() { Zamknij(); InterlockedDecrement(&g_obiekty); }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override { return zew->QueryInterface(riid, ppv); }
    STDMETHODIMP_(ULONG) AddRef() override { return zew->AddRef(); }
    STDMETHODIMP_(ULONG) Release() override { return zew->Release(); }

    // IAudioProcessingObject
    STDMETHODIMP Reset() override { return S_OK; }
    STDMETHODIMP GetLatency(HNSTIME* pTime) override { if (!pTime) return E_POINTER; *pTime = 0; return S_OK; }
    STDMETHODIMP GetRegistrationProperties(APO_REG_PROPERTIES** pp) override
    {
        if (!pp) return E_POINTER; Krok(L"Windows pobiera opis filtra (GetRegistrationProperties)");
        auto* r = static_cast<APO_REG_PROPERTIES*>(CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES)));
        if (!r) return E_OUTOFMEMORY;
        ZeroMemory(r, sizeof(*r));
        r->clsid = CLSID_VelivoApo;
        r->Flags = (APO_FLAG)(APO_FLAG_INPLACE | APO_FLAG_SAMPLESPERFRAME_MUST_MATCH | APO_FLAG_FRAMESPERSECOND_MUST_MATCH | APO_FLAG_BITSPERSAMPLE_MUST_MATCH);
        wcscpy_s(r->szFriendlyName, L"Velivo Sonic by Velivo Labs - MichAel");
        wcscpy_s(r->szCopyrightInfo, L"Velivo Labs - MichAel");
        r->u32MajorVersion = 1; r->u32MinorVersion = 0;
        r->u32MinInputConnections = 1; r->u32MaxInputConnections = 1; r->u32MinOutputConnections = 1; r->u32MaxOutputConnections = 1;
        r->u32MaxInstances = 0xFFFFFFFF; r->u32NumAPOInterfaces = 1; r->iidAPOInterfaceList[0] = __uuidof(IAudioProcessingObject);
        *pp = r; return S_OK;
    }
    STDMETHODIMP Initialize(UINT32 n, BYTE*) override { Dziennik(L"wczytany przez Windows (Initialize, %u B)", n); return S_OK; }   // dane urządzenia (APOInitSystemEffects2) - na razie niepotrzebne
    STDMETHODIMP IsInputFormatSupported(IAudioMediaType* pOpposite, IAudioMediaType* pRequested, IAudioMediaType** ppSupported) override { Krok(L"Windows sprawdza format wejścia"); return Format(pOpposite, pRequested, ppSupported); }
    STDMETHODIMP IsOutputFormatSupported(IAudioMediaType* pOpposite, IAudioMediaType* pRequested, IAudioMediaType** ppSupported) override { return Format(pOpposite, pRequested, ppSupported); }
    STDMETHODIMP GetInputChannelCount(UINT32* pu32ChannelCount) override { if (!pu32ChannelCount) return E_POINTER; *pu32ChannelCount = kanaly; return S_OK; }

    // IAudioProcessingObjectConfiguration
    STDMETHODIMP LockForProcess(UINT32 nIn, APO_CONNECTION_DESCRIPTOR** ppIn, UINT32 nOut, APO_CONNECTION_DESCRIPTOR** ppOut) override
    {
        if (zablokowany) return APOERR_APO_LOCKED;
        if (nIn != 1 || nOut != 1 || !ppIn || !ppOut || !ppIn[0] || !ppOut[0]) return APOERR_NUM_CONNECTIONS_INVALID;
        const WAVEFORMATEX* f = ppIn[0]->pFormat ? ppIn[0]->pFormat->GetAudioFormat() : nullptr;
        if (!JestFloat(f)) { Dziennik(L"LockForProcess: format nieobsługiwany (tag %u, %u bit)", f ? f->wFormatTag : 0, f ? f->wBitsPerSample : 0); return APOERR_FORMAT_NOT_SUPPORTED; }
        Dziennik(L"start: %u kanały, %u Hz", f->nChannels, f->nSamplesPerSec);
        kanaly = f->nChannels; czest = f->nSamplesPerSec; Otworz(); zablokowany = true; return S_OK;
    }
    STDMETHODIMP UnlockForProcess() override { if (!zablokowany) return APOERR_ALREADY_UNLOCKED; zablokowany = false; return S_OK; }

    // IAudioProcessingObjectRT - wątek czasu rzeczywistego: tylko liczenie, bez czekania
    STDMETHODIMP_(void) APOProcess(UINT32 nIn, APO_CONNECTION_PROPERTY** ppIn, UINT32 nOut, APO_CONNECTION_PROPERTY** ppOut) override
    {
        if (nIn < 1 || nOut < 1) return;
        APO_CONNECTION_PROPERTY* we = ppIn[0]; APO_CONNECTION_PROPERTY* wy = ppOut[0];
        if (we->u32BufferFlags == BUFFER_SILENT)
        {   // 🔇 cisza przy włączonym opóźnieniu: linia opóźniająca dostaje zera - koniec dźwięku dogrywa się do końca, a następny dźwięk nie zaczyna się starym ogonem
            UINT32 nc = we->u32ValidFrameCount;
            if (opozniony && Przez(nullptr, reinterpret_cast<float*>(wy->pBuffer), nc)) { wy->u32ValidFrameCount = nc; wy->u32BufferFlags = BUFFER_VALID; return; }
            wy->u32ValidFrameCount = nc; wy->u32BufferFlags = BUFFER_SILENT; return;
        }
        UINT32 n = we->u32ValidFrameCount; const float* in = reinterpret_cast<const float*>(we->pBuffer); float* out = reinterpret_cast<float*>(wy->pBuffer);
        if (Przez(in, out, n)) { wy->u32ValidFrameCount = n; wy->u32BufferFlags = BUFFER_VALID; return; }
        if (we->pBuffer != wy->pBuffer) CopyMemory(out, in, (size_t)n * kanaly * sizeof(float));   // bez Audio Balance - dźwięk bez zmian
        wy->u32ValidFrameCount = n; wy->u32BufferFlags = we->u32BufferFlags;
    }
    STDMETHODIMP_(UINT32) CalcInputFrames(UINT32 n) override { return n; }
    STDMETHODIMP_(UINT32) CalcOutputFrames(UINT32 n) override { return n; }

    // IAudioSystemEffects2 - lista efektów do panelu Windows (brak)
    STDMETHODIMP GetEffectsList(LPGUID* ppEffectsIds, UINT* pcEffects, HANDLE) override
    {
        if (!ppEffectsIds || !pcEffects) return E_POINTER;
        *ppEffectsIds = nullptr; *pcEffects = 0; return S_OK;
    }

private:
    // 🔗 przez Audio Balance (tylko stereo): wejście do pierścienia, wyjście sprzed „opoznienie” ramek - przetworzone, a gdy Audio Balance nie zdążył, oryginał z tego samego miejsca (stałe opóźnienie, bez skoków)
    //    in == nullptr: cisza od Windows (BUFFER_SILENT) - do pierścienia idą zera, dopóki opóźniony dźwięk się nie dogra
    bool Przez(const float* in, float* out, UINT32 n)
    {
        Most* m = most; if (!m || kanaly != 2 || n == 0 || n > PIERSCIEN / 4) return false;
        ULONGLONG teraz = GetTickCount64(); LONGLONG ja = (LONGLONG)(ULONG_PTR)this, w = m->wlasciciel;
        if (w != ja) { if (w != 0 && teraz - (ULONGLONG)m->filtrTik < 500) return false; if (InterlockedCompareExchange64(&m->wlasciciel, ja, w) != w) return false; }
        float* wej = reinterpret_cast<float*>(reinterpret_cast<BYTE*>(m) + sizeof(Most)); float* wyj = wej + PIERSCIEN * 2;
        LONGLONG p = m->wejscie;
        LONG d = m->opoznienie; if (d < (LONG)n || d > (LONG)(PIERSCIEN / 2)) d = 1440;
        if (!in) { if (cisza >= (UINT32)d + n) return false; cisza += n; } else cisza = 0;   // cisza dłuższa niż opóźnienie - wszystko już dograne, dalej zwykła cisza Windows
        // ⏸ przerwa (Windows zatrzymał dźwięk, filtr nie był wołany): ostatnie „d” ramek pierścienia to stary ogon sprzed przerwy - zera, a do „swiezeOd” dźwięk tylko z wejścia (bez starego wyjścia Audio Balance)
        if (opozniony && ostatni != 0 && teraz - ostatni > 200) { for (LONG i = 1; i <= d; i++) { UINT32 k = (UINT32)((p - i) & (PIERSCIEN - 1)); wej[2 * k] = wej[2 * k + 1] = 0; } swiezeOd = p; }
        ostatni = teraz;
        for (UINT32 i = 0; i < n; i++) { UINT32 k = (UINT32)((p + i) & (PIERSCIEN - 1)); wej[2 * k] = in ? in[2 * i] : 0; wej[2 * k + 1] = in ? in[2 * i + 1] : 0; }
        m->czestotliwosc = (LONG)czest; m->kanaly = (LONG)kanaly; MemoryBarrier(); m->wejscie = p + n; m->filtrTik = (LONGLONG)teraz;
        if (zdarzenie) SetEvent(zdarzenie);
        LONGLONG s = p + n - d; bool ab = m->abWlaczony && teraz - (ULONGLONG)m->abTik <= 500 && s >= 0;   // Audio Balance działa - dźwięk przetworzony, o stałe opóźnienie później
        if (!ab && (!opozniony || s < 0)) { opozniony = false; return false; }   // Audio Balance nie działa - bez opóźnienia, bez zmian
        // nie zdążył = kawałek zastępczy: oryginał z tego samego miejsca w głośności przetworzonego (gZast) - bez skoku poziomu; powrót przenika się w 5 ms
        LONG dStare = dPrev; dPrev = d; bool zmD = ab && opozniony && dStare != 0 && dStare != d && p + n - dStare >= 0;   // zmiana opóźnienia w oknie Audio Balance - przenikanie ze starego miejsca w nowe
        bool gotowe = ab && !zmD && s >= swiezeOd && m->wyjscie >= s + n; const float* zrodlo = gotowe ? wyj : wej;
        if (!ab) gZast = 1.0f;
        float g = ab && !gotowe ? gZast : 1.0f;
        if (ab && !gotowe && !zastepczy && !zmD && in && s >= swiezeOd) InterlockedIncrement(&m->spoznienia);
        UINT32 pp = gotowe && zastepczy ? (n < 240 ? n : 240) : 0;   // powrót z zastępczego - przenikanie
        // 🔇 przejście bez trzasku: przy włączeniu/wyłączeniu Audio Balance dźwięk przenika się w jednym bloku (bez skoku o opóźnienie)
        bool zmiana = ab != opozniony; opozniony = ab; zastepczy = ab && !gotowe;
        double eW = 0, eP = 0;
        for (UINT32 i = 0; i < n; i++)
        {
            UINT32 k = (UINT32)((s + i) & (PIERSCIEN - 1)); float l = zrodlo[2 * k] * g, r = zrodlo[2 * k + 1] * g;
            if (gotowe) { float wl = wej[2 * k], wr = wej[2 * k + 1]; eW += (double)wl * wl + (double)wr * wr; eP += (double)l * l + (double)r * r;
                if (i < pp) { float t = (i + 1.0f) / (pp + 1); l = wl * gZast * (1 - t) + l * t; r = wr * gZast * (1 - t) + r * t; } }
            if (zmD) { UINT32 k2 = (UINT32)((p + n - dStare + i) & (PIERSCIEN - 1)); float t = (i + 1.0f) / n; l = wej[2 * k2] * g * (1 - t) + l * t; r = wej[2 * k2 + 1] * g * (1 - t) + r * t; }
            if (zmiana) { float t = (i + 1.0f) / n; if (!ab) t = 1.0f - t; float il = in ? in[2 * i] : 0, ir = in ? in[2 * i + 1] : 0; l = il * (1 - t) + l * t; r = ir * (1 - t) + r * t; }
            out[2 * i] = l; out[2 * i + 1] = r;
        }
        if (gotowe && eW > 1e-7 * n) { float q = (float)sqrt(eP / eW); if (q > 16.0f) q = 16.0f; if (q < 0.01f) q = 0.01f; gZast += (q - gZast) * 0.3f; }   // stosunek przetworzony/oryginał - głośność kawałka zastępczego
        return true;
    }
    // proponowany format przyjmowany, gdy to float 32; inaczej - prośba o ten sam format jako float (silnik dźwięku sam przeliczy)
    HRESULT Format(IAudioMediaType*, IAudioMediaType* pRequested, IAudioMediaType** ppSupported)
    {
        if (!pRequested || !ppSupported) return E_POINTER;
        *ppSupported = nullptr;
        const WAVEFORMATEX* f = pRequested->GetAudioFormat();
        if (JestFloat(f)) { pRequested->AddRef(); *ppSupported = pRequested; return S_OK; }
        Dziennik(L"format odrzucony: tag %u, %u bit, %u kanały, %u Hz", f ? f->wFormatTag : 0, f ? f->wBitsPerSample : 0, f ? f->nChannels : 0, f ? f->nSamplesPerSec : 0);
        return APOERR_FORMAT_NOT_SUPPORTED;
    }
};

class Fabryka : public IClassFactory
{
public:
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == __uuidof(IUnknown) || riid == __uuidof(IClassFactory)) { *ppv = static_cast<IClassFactory*>(this); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* pOuter, REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER; *ppv = nullptr;
        wchar_t b[40]; Krok(L"Windows tworzy filtr (CreateInstance, interfejs %s, z agregacją: %s)", Iid(riid, b), pOuter ? L"tak" : L"nie");
        if (pOuter && riid != __uuidof(IUnknown)) return CLASS_E_NOAGGREGATION;   // przy agregacji COM wymaga IUnknown
        auto* o = new (std::nothrow) VelivoApo(pOuter); if (!o) return E_OUTOFMEMORY;
        HRESULT hr = o->QiWewn(riid, ppv); o->wewn.Release(); if (FAILED(hr)) Krok(L"tworzenie filtra nieudane: 0x%08X", (unsigned)hr); return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override { if (lock) InterlockedIncrement(&g_blokady); else InterlockedDecrement(&g_blokady); return S_OK; }
};
static Fabryka g_fabryka;

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv)
{
    wchar_t b[40], c[40]; Krok(L"Windows prosi o fabrykę filtra (DllGetClassObject %s, %s)", Iid(rclsid, b), Iid(riid, c));
    if (!IsEqualCLSID(rclsid, CLSID_VelivoApo)) return CLASS_E_CLASSNOTAVAILABLE;
    return g_fabryka.QueryInterface(riid, ppv);
}
extern "C" HRESULT __stdcall DllCanUnloadNow() { return g_obiekty == 0 && g_blokady == 0 ? S_OK : S_FALSE; }
BOOL APIENTRY DllMain(HMODULE, DWORD powod, LPVOID)
{   // 🔬 pierwszy znak: Windows w ogóle załadował plik filtra (zanim cokolwiek z nim zrobi)
    if (powod == DLL_PROCESS_ATTACH) { wchar_t exe[MAX_PATH] = L"?"; GetModuleFileNameW(nullptr, exe, MAX_PATH); const wchar_t* n = wcsrchr(exe, L'\\'); Dziennik(L"plik filtra załadowany przez %s", n ? n + 1 : exe); }
    return TRUE;
}
