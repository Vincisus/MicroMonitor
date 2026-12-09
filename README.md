<p align="center">
  <img src="docs/media/banner.svg" width="100%" alt="MicroMonitor: CPU, GPU, RAM e temperature nella barra delle applicazioni di Windows">
</p>

<p align="center">
  <a href="https://github.com/Vincisus/MicroMonitor/releases/latest"><img src="https://img.shields.io/github/v/release/Vincisus/MicroMonitor?label=ultima%20versione&color=4ade80&labelColor=0a0d0b&style=for-the-badge" alt="Ultima versione"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%C2%B7%2011-0a0d0b?style=for-the-badge&labelColor=0a0d0b" alt="Windows 10 e 11">
  <img src="https://img.shields.io/badge/prezzo-gratis-0a0d0b?style=for-the-badge&labelColor=4ade80" alt="Gratis">
  <a href="https://paypal.me/dammilpizzo"><img src="https://img.shields.io/badge/sostieni-PayPal-0a0d0b?style=for-the-badge&logo=paypal&logoColor=white&labelColor=4ade80" alt="Sostieni MicroMonitor con PayPal"></a>
</p>

<p align="center">
  <a href="https://github.com/Vincisus/MicroMonitor/releases/latest/download/MicroMonitor.exe"><img src="https://img.shields.io/badge/%E2%AC%87%20%20Scarica-MicroMonitor.exe-0a0d0b?style=for-the-badge&labelColor=4ade80" alt="Scarica MicroMonitor.exe" height="52"></a>
</p>

<p align="center"><sub>Windows 10 e 11 · 64 bit · circa 70 MB · <a href="https://github.com/Vincisus/MicroMonitor/releases/latest">tutte le versioni</a></sub></p>

<p align="center">
  Due righe di testo nella barra delle applicazioni, subito a sinistra della freccia delle icone nascoste:<br>
  uso e temperatura di CPU e GPU, e la RAM occupata. Si aggiorna ogni 2 secondi, non apre finestre<br>
  e non serve installarlo: è un solo file <code>.exe</code>.
</p>

<br>

<p align="center">
  <img src="docs/media/demo.gif" width="92%" alt="La barra delle applicazioni con MicroMonitor: il carico della CPU sale al 99% e torna giù">
</p>

<br>

## Avvia MicroMonitor in 6 passi

**1. Scarica il programma.** Clicca [**Scarica MicroMonitor.exe**](https://github.com/Vincisus/MicroMonitor/releases/latest/download/MicroMonitor.exe): il download parte subito (circa 70 MB, dentro c'è già tutto quello che gli serve). Se il browser chiede conferma, scegli **Mantieni**.

**2. Dagli una cartella fissa.** Crea `C:\MicroMonitor` e sposta lì il file. Da quella cartella partirà anche l'avvio automatico del passo 5.

**3. Avvialo con un doppio clic.** Windows può mostrare *«PC protetto da Windows»*, perché il file non ha una firma a pagamento. Clicca **Ulteriori informazioni** e poi **Esegui comunque**. Il widget compare nella barra, a sinistra della freccia `^`.

**4. Accendi le temperature della CPU.** Senza permessi di amministratore la CPU mostra `--°C`. Chiudi il widget, fai clic destro su `MicroMonitor.exe` e scegli **Esegui come amministratore**.

**5. Fallo partire con Windows.** Apri PowerShell **come amministratore** e incolla:

```powershell
schtasks /create /tn "MicroMonitor" /tr "C:\MicroMonitor\MicroMonitor.exe" /sc onlogon /rl highest /f
```

Così parte a ogni accesso, già con i permessi del passo 4. Per avviarlo subito senza riavviare: `schtasks /run /tn "MicroMonitor"`.

**6. Per chiuderlo** fai clic destro sulle scritte del widget, oppure sull'icona di MicroMonitor in **Mostra icone nascoste** (la freccia `^` vicino all'orologio), e scegli **Esci**.

Fatto: da qui in poi non devi più toccarlo.

<br>

## Cosa mostra

<p align="center">
  <img src="docs/media/widget.png" width="62%" alt="Il widget ingrandito: CPU in alto, GPU e RAM in basso">
</p>

| Riga | Cosa leggi |
|---|---|
| **CPU** | uso totale in % e temperatura del processore |
| **GPU** | uso del core in % e temperatura della scheda video |
| **RAM** | GB occupati sul totale installato |

I sensori arrivano da [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), quindi funziona con processori Intel e AMD e con schede NVIDIA, AMD e Intel.

<br>

## Segue la barra, anche quando si nasconde

<p align="center">
  <img src="docs/media/autohide.gif" width="92%" alt="La barra a scomparsa automatica sale e scende e il widget la segue">
</p>

Il widget vive *dentro* la barra delle applicazioni: se la barra è a scomparsa automatica sale e scende insieme a lei nello stesso fotogramma, compare anche quando premi il tasto Windows o apri Start, e sparisce con lei nei giochi a schermo intero. Non ruba mai il focus e non compare tra i programmi aperti.

Mentre la barra è nascosta i sensori non vengono letti: appena ricompare i numeri si aggiornano subito.

<br>

## Icona nell'area di notifica

In **Mostra icone nascoste** (la freccia `^` vicino all'orologio) trovi l'icona di MicroMonitor:

| Azione | Cosa fa |
|---|---|
| passa sopra col mouse | CPU, GPU e RAM in un riquadro |
| clic sinistro | mostra o nasconde il widget nella barra |
| clic destro | menu: *Mostra pannello*, *Temperatura CPU*, *Temperatura GPU*, *Esci* |

Le scelte del menu vengono salvate in `settings.json`.

<br>

## Impostazioni

Al primo avvio MicroMonitor crea questo file:

```text
%LOCALAPPDATA%\MicroMonitor\settings.json
```

```json
{
  "RefreshIntervalMs": 2000,
  "ShowCpuTemperature": true,
  "ShowGpuTemperature": true,
  "ShowPanel": true
}
```

| Voce | Cosa fa |
|---|---|
| `RefreshIntervalMs` | ogni quanto si aggiornano i numeri, in millisecondi (da 500 a 10000) |
| `ShowCpuTemperature` | `false` nasconde la temperatura della CPU |
| `ShowGpuTemperature` | `false` nasconde la temperatura della GPU |
| `ShowPanel` | `false` nasconde il widget (resta l'icona nell'area di notifica) |

Le temperature e il pannello si cambiano anche dal menu dell'icona, senza riavviare. Per `RefreshIntervalMs` salva il file e riavvia il widget.

<br>

## Cosa serve

| Cosa | Serve |
|---|---|
| **Sistema** | Windows 10 o 11, 64 bit |
| **.NET** | nessuno da installare: è già dentro l'`.exe` |
| **Spazio su disco** | circa 70 MB |
| **Permessi** | normali; da amministratore per la temperatura della CPU |
| **Barra delle applicazioni** | in basso, tema scuro (il testo è bianco) |

<br>

## Domande frequenti

<details>
<summary><b>Windows dice che l'app potrebbe essere pericolosa. È normale?</b></summary>
<br>
Sì. SmartScreen avvisa per i programmi senza una firma digitale a pagamento. Clicca <b>Ulteriori informazioni › Esegui comunque</b>. Il codice è tutto in questo repository, sono meno di 900 righe.
</details>

<details>
<summary><b>La CPU mostra <code>--°C</code>.</b></summary>
<br>
Per leggere la temperatura del processore LibreHardwareMonitor ha bisogno dei permessi di amministratore. Avvialo con <b>Esegui come amministratore</b>, oppure crea l'avvio automatico del passo 5, che lo fa già. Se resta <code>--°C</code>, la scheda madre non espone il sensore.
</details>

<details>
<summary><b>Non vedo il widget.</b></summary>
<br>
Controlla che la barra sia visibile: con la scomparsa automatica il widget compare solo quando la barra sale. Se è già in esecuzione una copia, la seconda si chiude da sola. Con il tema chiaro di Windows il testo bianco si legge poco: usa il tema scuro in <i>Impostazioni › Personalizzazione › Colori</i>.
</details>

<details>
<summary><b>Pesa sul PC?</b></summary>
<br>
Pochissimo: circa 11 MB di memoria privata. I sensori si leggono ogni 2 secondi su un thread a bassa priorità, solo quando la barra è visibile, e la finestra si ridisegna solo se i numeri cambiano. Se vuoi ancora meno, alza <code>RefreshIntervalMs</code> nelle impostazioni.
</details>

<details>
<summary><b>Funziona con più monitor?</b></summary>
<br>
Il widget sta sulla barra del monitor principale.
</details>

<details>
<summary><b>Come lo tolgo del tutto?</b></summary>
<br>
Fai clic destro sul widget o sull'icona nell'area di notifica › <b>Esci</b>. Se hai creato l'avvio automatico, da PowerShell come amministratore: <code>schtasks /delete /tn "MicroMonitor" /f</code>. Poi cancella la cartella <code>C:\MicroMonitor</code> e, se vuoi, <code>%LOCALAPPDATA%\MicroMonitor</code>.
</details>

<br>

## Per chi sviluppa

È un'app WinForms in C# per .NET 8. Il widget è una finestra figlia di `Shell_TrayWnd` con lo sfondo trasparente (color key), quindi si muove con la barra senza inseguirla; `SetWinEventHook` serve solo a sapere quando la barra ricompare. I sensori arrivano da `LibreHardwareMonitorLib` e si leggono su un thread separato.

| File | Cosa fa |
|---|---|
| `Program.cs` | avvio, una sola copia alla volta |
| `TrayApp.cs` | icona nell'area di notifica, menu, thread dei sensori, aggancio alla barra |
| `WidgetForm.cs` | la finestra dentro la barra, la sua posizione e il disegno delle due righe |
| `HardwareMonitor.cs` | CPU e GPU: uso e temperature |
| `MemoryMonitor.cs` | RAM occupata e totale |
| `SettingsManager.cs` | `settings.json` in `%LOCALAPPDATA%\MicroMonitor` |

Serve il [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`winget install Microsoft.DotNet.SDK.8`).

```powershell
dotnet run -c Release                    # prova al volo
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Il secondo comando crea `publish\MicroMonitor.exe`. Per una nuova versione basta pubblicare una release `vX.Y.Z` su GitHub: l'azione in `.github/workflows/release.yml` compila l'exe e lo allega da sola.

<br>

## Sostieni MicroMonitor

MicroMonitor è gratis e resta gratis. Se ti è utile, puoi offrire un caffè a chi lo sviluppa: aiuta a pagare il tempo per le prossime versioni.

<p align="center">
  <a href="https://paypal.me/dammilpizzo"><img src="https://img.shields.io/badge/Offrimi%20un%20caff%C3%A8-PayPal-0a0d0b?style=for-the-badge&logo=paypal&logoColor=white&labelColor=4ade80" alt="Offrimi un caffè con PayPal" height="44"></a>
</p>

<br>

<p align="center"><sub>MicroMonitor usa <a href="https://github.com/LibreHardwareMonitor/LibreHardwareMonitor">LibreHardwareMonitor</a> (MPL 2.0) per leggere i sensori.</sub></p>
