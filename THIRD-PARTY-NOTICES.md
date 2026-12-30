# Velivo – elementy innych autorów / Third-party components

Velivo (© MichAel) korzysta z poniższych bibliotek i programów innych autorów. Każdy z nich podlega własnej licencji.
Velivo uses the following third-party libraries and programs. Each is subject to its own license.

| Element / Component | Licencja / License | Gdzie / Where | Strona / Website |
|---|---|---|---|
| LibVLC, LibVLCSharp (VideoLAN) | LGPL 2.1 (LibVLC), LGPL 2.1 (LibVLCSharp) | Odtwarzacz filmów i TV (Windows, Android) / video & TV player | videolan.org, code.videolan.org/videolan/LibVLCSharp |
| NAudio | MIT | Audio Balance for Windows | github.com/naudio/NAudio |
| ONNX Runtime (DirectML) | MIT | Lektor Supertonic / Supertonic reader | github.com/microsoft/onnxruntime |
| Supertonic (kod / code) | MIT | Lektor / reader | github.com/supertone-inc/supertonic |
| Piper (program) | MIT | Lektor i czytanie stron / reader | github.com/rhasspy/piper |
| PDF.js (Mozilla) | Apache 2.0 | Podgląd PDF / PDF viewer (`src/PdfJs/LICENSE.txt`) | mozilla.github.io/pdf.js |
| Microsoft WebView2 | Microsoft Software License (redistributable) | Przeglądarka i okna stron / browser | developer.microsoft.com/microsoft-edge/webview2 |
| AndroidX WebKit | Apache 2.0 | Przeglądarka Android / Android browser | developer.android.com/jetpack/androidx |
| Czcionki Nunito i Audiowide / Nunito and Audiowide fonts | SIL Open Font License 1.1 | Velivo Orbit (`velivo-orbit/czcionka`) | fonts.google.com |
| Zdjęcia NASA i innych autorów / pictures by NASA and others | przy każdym zdjęciu / with each picture | Velivo Orbit (`dokumentacja/zdjecia-orbit.md`) | nasa.gov |
| PawnIO (gdy dołączony / when included) | zobacz licencję producenta / see vendor license | Velivo Procesor (temperatura) | pawnio.eu |

## Pobierane osobno na komputer użytkownika / Downloaded separately by the user

Velivo nie dołącza ich do instalatora; pobiera je na życzenie użytkownika. Obowiązują ich własne licencje.
Not bundled with the installer; downloaded on the user's request. Their own licenses apply.

* **Głosy Piper / Piper voices** (rhasspy/piper-voices na Hugging Face) – każdy głos ma osobną licencję w pliku `MODEL_CARD`; część głosów jest tylko do użytku niekomercyjnego. / each voice has its own license in `MODEL_CARD`; some voices are non-commercial only.
* **Model Supertonic / Supertonic model** – licencja modelu na stronie modelu (osobna od licencji kodu). / model license on the model page (separate from the code license).
* **VLC (paczka Windows / Windows package)** – LGPL 2.1 / GPL (videolan.org).

## LGPL – kod źródłowy / source code

LibVLC jest używany jako osobne biblioteki (DLL / .so), które można podmienić na własną wersję. Kod źródłowy LibVLC: https://code.videolan.org/videolan/vlc
LibVLC is used as separate, replaceable libraries (DLL / .so). LibVLC source code: https://code.videolan.org/videolan/vlc

---
Licencje głosów Piper i modelu Supertonic należy sprawdzić przed publikacją w sklepach (stan na 2026-11-30: niesprawdzone). /
Piper voice and Supertonic model licenses must be verified before store publication (as of 2026-11-30: not verified).
