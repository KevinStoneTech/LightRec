# LightRec

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?style=flat-square)
![Framework](https://img.shields.io/badge/.NET%20Framework-4.8%20WPF-512BD4?style=flat-square)
![Engine](https://img.shields.io/badge/Engine-FFmpeg%20%2B%20NAudio-22C3E6?style=flat-square)
![Version](https://img.shields.io/badge/Version-2.0.0-10B981?style=flat-square)

Gravador de tela e ferramenta de Print Screen gratuita, leve e portátil para **Windows 10 e 11**, projetada para ambientes corporativos. Entrega alta nitidez de texto e interface com o **menor tamanho de arquivo possível**, sem necessidade de licenças pagas ou instalação de runtimes adicionais.

-----

## Principais Recursos

* **Executável Ultra Leve (~850 KB):** Compilado sobre `.NET Framework 4.8` nativo do Windows 10/11, eliminando runtimes pesados de +140 MB.
* **Compressão Inteligente (CRF + GOP Otimizado):** Alta fidelidade visual para planilhas, sistemas corporativos e apresentações gerando arquivos minúsculos.
* **Captura Flexível:** Suporte a múltiplos monitores (**Exibição 1, 2...**) e **Região Personalizada** com moldura vermelha tracejada ao vivo.
* **Invisível na Gravação:** Utiliza a API nativa `WDA_EXCLUDEFROMCAPTURE` do Windows para manter a barra flutuante e a moldura fora do vídeo e dos prints.
* **Áudio Nativo sem Drivers Virtuais:** Captura simultânea ou separada de **Áudio do Sistema (WASAPI Loopback)** e **Microfone** via NAudio, com seleção de dispositivos reais do Windows.
* **Pausa e Retomada Reais:** Segmentação sem recodificação (`-c copy`) e finalização com `+faststart` para reprodução instantânea no Microsoft Teams, navegador e players corporativos.
* **Print Screen Rápido:** Captura de região ou tela cheia em PNG com cópia automática para a Área de Transferência (`Ctrl+V`).
* **Parada Automática e Lista Integrada:** Temporizador configurável (5 a 60 min) e gaveta interna de gravações e prints recentes.
* **Deploy Corporativo:** Script **Inno Setup** incluso para gerar instalador compacto (LZMA2) com suporte a instalação silenciosa (`/VERYSILENT`).

-----

## Perfis de Compressão

| Perfil | Codec | Parâmetro | Indicação | Tamanho Estimado (1080p) |
| :--- | :--- | :--- | :--- | :--- |
| **H.264 Compacto** *(Padrão)* | `libx264` | `CRF 24` | Compatibilidade universal (Teams, Web, Windows) | ~1,5 a 4 MB/min |
| **H.265 Ultra Leve** | `libx265` | `CRF 28` | Menor tamanho possível em disco/envio | ~0,8 a 2,5 MB/min |
| **H.264 Alta Nitidez** | `libx264` | `CRF 19` | Tutoriais com fontes pequenas e planilhas | ~3 a 7 MB/min |

-----

## Atalhos Globais

| Atalho | Ação |
| :--- | :--- |
| `Ctrl + Shift + R` | Iniciar / Parar gravação |
| `Ctrl + Shift + P` | Pausar / Retomar gravação |
| `Ctrl + Shift + S` | Print Screen de região (salva + copia `Ctrl+V`) |
| `Ctrl + Shift + F` | Print Screen tela cheia (salva + copia `Ctrl+V`) |
| `ESC` | Cancelar seleção de região |

-----

## Estrutura do Projeto

```text
LightRec/
├── LightRec.csproj                  # Configuração do projeto (.NET Framework 4.8 WPF)
├── app.manifest                     # Suporte PerMonitorV2 DPI Awareness
├── App.xaml / App.xaml.cs           # Tema escuro, estilos e ícones vetoriais SVG
├── MainWindow.xaml / .cs            # Interface principal, dispositivos e lista de arquivos
├── RecordingToolbarWindow.xaml / .cs# Barra flutuante compacta durante a gravação
├── RegionSelectorWindow.xaml / .cs  # Seletor de região multi-monitor DPI-aware
├── RegionFrameWindow.xaml / .cs     # Moldura vermelha tracejada click-through
├── SettingsWindow.xaml / .cs        # Janela de configurações (Saída, Mouse, Atalhos, Gravação)
├── Models.cs                        # Estruturas de domínio e perfis
├── AppSettings.cs                   # Persistência JSON (%AppData%\LightRec\settings.json)
├── NativeMethods.cs                 # Win32 APIs (Hotkeys, DPI, Display Affinity)
├── AudioCaptureService.cs           # Captura WASAPI Loopback + Microfone (NAudio)
├── RecordingEngine.cs               # Orquestração FFmpeg, muxing AAC e concatenação
├── ScreenshotService.cs             # Captura PNG + Clipboard
├── setup_ffmpeg.ps1                 # Script automatizado para baixar o ffmpeg.exe portátil
├── installer.iss                    # Script Inno Setup para empacotamento corporativo
├── .gitignore                       # Exclusão de binários, builds e mídias temporárias
└── README.md