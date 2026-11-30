// Velivo Audio Balance – własny filtr dźwięku Windows (APO), etap 1: tylko przepuszcza dźwięk.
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

static LONG g_obiekty = 0, g_blokady = 0;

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
    LONG ref = 1; UINT32 kanaly = 2; bool zablokowany = false;
public:
    VelivoApo() { InterlockedIncrement(&g_obiekty); }
    virtual ~VelivoApo() { InterlockedDecrement(&g_obiekty); }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == __uuidof(IUnknown) || riid == __uuidof(IAudioProcessingObject)) *ppv = static_cast<IAudioProcessingObject*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectRT)) *ppv = static_cast<IAudioProcessingObjectRT*>(this);
        else if (riid == __uuidof(IAudioProcessingObjectConfiguration)) *ppv = static_cast<IAudioProcessingObjectConfiguration*>(this);
        else if (riid == __uuidof(IAudioSystemEffects) || riid == __uuidof(IAudioSystemEffects2)) *ppv = static_cast<IAudioSystemEffects2*>(this);
        else { *ppv = nullptr; return E_NOINTERFACE; }
        AddRef(); return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return (ULONG)InterlockedIncrement(&ref); }
    STDMETHODIMP_(ULONG) Release() override { LONG r = InterlockedDecrement(&ref); if (r == 0) delete this; return (ULONG)r; }

    // IAudioProcessingObject
    STDMETHODIMP Reset() override { return S_OK; }
    STDMETHODIMP GetLatency(HNSTIME* pTime) override { if (!pTime) return E_POINTER; *pTime = 0; return S_OK; }
    STDMETHODIMP GetRegistrationProperties(APO_REG_PROPERTIES** pp) override
    {
        if (!pp) return E_POINTER;
        auto* r = static_cast<APO_REG_PROPERTIES*>(CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES)));
        if (!r) return E_OUTOFMEMORY;
        ZeroMemory(r, sizeof(*r));
        r->clsid = CLSID_VelivoApo;
        r->Flags = (APO_FLAG)(APO_FLAG_INPLACE | APO_FLAG_SAMPLESPERFRAME_MUST_MATCH | APO_FLAG_FRAMESPERSECOND_MUST_MATCH | APO_FLAG_BITSPERSAMPLE_MUST_MATCH);
        wcscpy_s(r->szFriendlyName, L"Velivo Audio Balance");
        wcscpy_s(r->szCopyrightInfo, L"Velivo");
        r->u32MajorVersion = 1; r->u32MinorVersion = 0;
        r->u32MinInputConnections = 1; r->u32MaxInputConnections = 1; r->u32MinOutputConnections = 1; r->u32MaxOutputConnections = 1;
        r->u32MaxInstances = 0xFFFFFFFF; r->u32NumAPOInterfaces = 1; r->iidAPOInterfaceList[0] = __uuidof(IAudioProcessingObject);
        *pp = r; return S_OK;
    }
    STDMETHODIMP Initialize(UINT32, BYTE*) override { return S_OK; }   // dane urządzenia (APOInitSystemEffects2) - na razie niepotrzebne
    STDMETHODIMP IsInputFormatSupported(IAudioMediaType* pOpposite, IAudioMediaType* pRequested, IAudioMediaType** ppSupported) override { return Format(pOpposite, pRequested, ppSupported); }
    STDMETHODIMP IsOutputFormatSupported(IAudioMediaType* pOpposite, IAudioMediaType* pRequested, IAudioMediaType** ppSupported) override { return Format(pOpposite, pRequested, ppSupported); }
    STDMETHODIMP GetInputChannelCount(UINT32* pu32ChannelCount) override { if (!pu32ChannelCount) return E_POINTER; *pu32ChannelCount = kanaly; return S_OK; }

    // IAudioProcessingObjectConfiguration
    STDMETHODIMP LockForProcess(UINT32 nIn, APO_CONNECTION_DESCRIPTOR** ppIn, UINT32 nOut, APO_CONNECTION_DESCRIPTOR** ppOut) override
    {
        if (zablokowany) return APOERR_APO_LOCKED;
        if (nIn != 1 || nOut != 1 || !ppIn || !ppOut || !ppIn[0] || !ppOut[0]) return APOERR_NUM_CONNECTIONS_INVALID;
        const WAVEFORMATEX* f = ppIn[0]->pFormat ? ppIn[0]->pFormat->GetAudioFormat() : nullptr;
        if (!JestFloat(f)) return APOERR_FORMAT_NOT_SUPPORTED;
        kanaly = f->nChannels; zablokowany = true; return S_OK;
    }
    STDMETHODIMP UnlockForProcess() override { if (!zablokowany) return APOERR_ALREADY_UNLOCKED; zablokowany = false; return S_OK; }

    // IAudioProcessingObjectRT - wątek czasu rzeczywistego: tylko liczenie, bez czekania
    STDMETHODIMP_(void) APOProcess(UINT32 nIn, APO_CONNECTION_PROPERTY** ppIn, UINT32 nOut, APO_CONNECTION_PROPERTY** ppOut) override
    {
        if (nIn < 1 || nOut < 1) return;
        APO_CONNECTION_PROPERTY* we = ppIn[0]; APO_CONNECTION_PROPERTY* wy = ppOut[0];
        if (we->u32BufferFlags == BUFFER_SILENT) { wy->u32ValidFrameCount = we->u32ValidFrameCount; wy->u32BufferFlags = BUFFER_SILENT; return; }
        if (we->pBuffer != wy->pBuffer)
            CopyMemory(reinterpret_cast<void*>(wy->pBuffer), reinterpret_cast<const void*>(we->pBuffer), (size_t)we->u32ValidFrameCount * kanaly * sizeof(float));
        // etap 1: dźwięk bez zmian (etap 2: silnik Audio Balance)
        wy->u32ValidFrameCount = we->u32ValidFrameCount; wy->u32BufferFlags = we->u32BufferFlags;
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
    // proponowany format przyjmowany, gdy to float 32; inaczej - prośba o ten sam format jako float (silnik dźwięku sam przeliczy)
    HRESULT Format(IAudioMediaType*, IAudioMediaType* pRequested, IAudioMediaType** ppSupported)
    {
        if (!pRequested || !ppSupported) return E_POINTER;
        *ppSupported = nullptr;
        if (JestFloat(pRequested->GetAudioFormat())) { pRequested->AddRef(); *ppSupported = pRequested; return S_OK; }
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
        if (pOuter) return CLASS_E_NOAGGREGATION;
        auto* o = new (std::nothrow) VelivoApo(); if (!o) return E_OUTOFMEMORY;
        HRESULT hr = o->QueryInterface(riid, ppv); o->Release(); return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override { if (lock) InterlockedIncrement(&g_blokady); else InterlockedDecrement(&g_blokady); return S_OK; }
};
static Fabryka g_fabryka;

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv)
{
    if (!IsEqualCLSID(rclsid, CLSID_VelivoApo)) return CLASS_E_CLASSNOTAVAILABLE;
    return g_fabryka.QueryInterface(riid, ppv);
}
extern "C" HRESULT __stdcall DllCanUnloadNow() { return g_obiekty == 0 && g_blokady == 0 ? S_OK : S_FALSE; }
BOOL APIENTRY DllMain(HMODULE, DWORD, LPVOID) { return TRUE; }
