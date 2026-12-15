# Vision CAM

[English](README.md) | **Polski**

**Vision CAM** (stworzony przez **MITHUN6438**) zamienia wbudowaną kamerkę laptopa, kamerę USB albo **zapętlone nagranie wideo** w wirtualną kamerę (**DirectShow Softcam**) dla Teams, Zooma, Google Meet, Discorda i OBS — z własnym tłem AI i **17 efektami teleportacji**.

## Funkcje

- **Wideo nagrane wcześniej (`P`)** - przełącznik między kamerą na żywo a dowolnym zapętlonym plikiem `.mp4`, `.mov`, `.avi`, `.mkv` lub `.webm`.
- **Kamery komputera** - wbudowana kamera laptopa albo kamerka USB jako źródło obrazu.
- **Kamera wirtualna** - obraz trafia do każdej aplikacji obsługującej kamery DirectShow. Aplikacja pokazuje, czy Teams, Zoom lub inna aplikacja właśnie jej używa.
- **Własne tło** - zdjęcie albo pętla wideo zamiast prawdziwego tła; wycinanie osoby działa na karcie graficznej (DirectML) albo na procesorze.
- **Teleportacja** - znikanie i pojawianie się z jednym z 13 efektów inspirowanych anime, komiksami i filmami (klawisz **T**).
- **Automatyczne aktualizacje** - aplikacja na Windows pobiera nowe wersje w tle i instaluje je po zamknięciu.
- **11 języków** - polski, angielski, francuski, niemiecki, hiszpański, portugalski, włoski, czeski, turecki, japoński i chiński uproszczony; zmiana bez restartu.

### Efekty teleportacji

| Efekt | Inspiracja |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (6 kolorów promienia) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| BAMF! | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |

## Wymagania

| | Minimum |
|---|---|
| Komputer | Windows 10 lub 11 (64-bit) |
| Własne tło | zalecana karta graficzna z obsługą DirectX 12 |

## Instalacja

### Instalacja na Windows

1. Pobierz `Vision-CAM-Setup-<wersja>.exe` z zakładki [Releases](https://github.com/mithunt6438/Vision-CAM/releases).
2. Uruchom instalator. Windows może pokazać ostrzeżenie SmartScreen, bo instalator nie jest podpisany certyfikatem - wybierz **Więcej informacji → Uruchom mimo to**.
3. Instalator rejestruje kamerę wirtualną.

## Użycie

1. Uruchom **Vision CAM** na komputerze.
2. Wybierz źródło obrazu na górnym pasku: jedną z kamer komputera lub przycisk **Pre-recorded (`P`)** dla wideo z dysku.
3. W Google Meet, Teams, Zoomie, Discordzie lub OBS wybierz kamerę **DirectShow Softcam**.

Po stronie komputera:

- Pływający pasek pod podglądem obraca (w lewo/w prawo), odbija lustrzanie i przywraca obraz wysyłany do kamery wirtualnej.
- **Tło** otwiera bibliotekę teł. **Dodaj tło…** kopiuje zdjęcie lub film do `%AppData%\Vision\Backgrounds`.
- **Teleportacja** pozwala wybrać efekt (oraz kolor promienia dla Ranger Teleport). Klawisz **T** go uruchamia; musi być włączone własne tło.
- **Ustawienia** - domyślne odbicie lustrzane dla źródeł, uruchamianie z Windows, start zminimalizowany, zapamiętywanie ostatniego tła i źródła, karta graficzna/procesor do usuwania tła, język oraz aktualizacje.
- Kropka na pasku stanu jest zielona, gdy źródło jest połączone; pigułka w prawym górnym rogu pokazuje, czy kamera wirtualna jest gotowa, czy w użyciu.

Podgląd w oknie pokazuje dokładnie to, co widzą inni. Po rozłączeniu źródła kamera wirtualna pokazuje czarny obraz zamiast zamrożonej klatki.

## Rozwiązywanie problemów

**Kamera komputera: „używa jej inna aplikacja”**
- Kamera może być używana tylko przez jedną aplikację naraz. Wyłącz ją w Teams/Zoomie i wybierz tam **DirectShow Softcam**.
- Jeśli nie ma obrazu wcale, zezwól aplikacjom klasycznym na dostęp do kamery w *Ustawienia → Prywatność i zabezpieczenia → Kamera*.

**Aplikacja nie widzi kamery „DirectShow Softcam”**
- Zamknij aplikację (np. Discorda także z zasobnika systemowego) i uruchom ją ponownie — lista kamer jest odczytywana przy starcie.
- Aplikacje 32-bitowe nie widzą 64-bitowej kamery wirtualnej.
- W Chrome / Edge wyłącz flagę `MediaFoundation Video Capture` (`chrome://flags/#enable-media-foundation-video-capture` lub `edge://flags/#enable-media-foundation-video-capture`) i uruchom ponownie przeglądarkę.

## Budowanie ze źródeł

Wymagane: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) na Windows 10/11 (x64).

```bash
git clone https://github.com/mithunt6438/Vision-CAM.git
cd Vision-CAM
dotnet build src/Vision.Desktop/Vision.Desktop.csproj -c Release
dotnet test tests/Vision.Protocol.Tests/Vision.Protocol.Tests.csproj
```

Kamera wirtualna wymaga jednorazowej rejestracji Softcama (jako administrator):

```bash
regsvr32 artifacts\pc\softcam.dll
```

### Budowanie wydania

```powershell
dotnet publish src/Vision.Desktop -c Release -r win-x64 --self-contained false -o artifacts/pc
```

Wersja aplikacji na Windows jest ustawiona w `Directory.Build.props`.

### Struktura repozytorium

```
src/
  Vision.Desktop/    aplikacja Windows (WPF, MVVM): kamery komputera, wideo nagrane wcześniej, kamera wirtualna, tła AI, 17 efektów teleportacji
  Vision.Protocol/   protokół ramek
tests/               testy jednostkowe
tools/               narzędzia deweloperskie
third_party/         biblioteki zewnętrzne dołączane do aplikacji
installer/           skrypt instalatora Windows
```

## Wsparcie

Vision CAM jest darmowy i ma otwarty kod. Jeśli Ci się przydaje, możesz postawić kawę twórcy (**MITHUN6438**):

👉 **[Postaw kawę przez UPI — vision-coffee-pay.vercel.app](https://vision-coffee-pay.vercel.app)**

## Właściciel i licencja

© 2026 **MITHUN6438** — Wyłączny twórca, właściciel i wydawca.

Vision CAM udostępniany na licencji [GNU GPL v3.0](LICENSE).

Projekt korzysta z bibliotek i modeli innych autorów — szczegóły w [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
