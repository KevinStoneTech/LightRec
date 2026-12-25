# LightRec

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?style=flat-square)
![Framework](https://img.shields.io/badge/.NET%20Framework-4.8%20WPF-512BD4?style=flat-square)
![Engine](https://img.shields.io/badge/Engine-FFmpeg%20%2B%20NAudio-22C3E6?style=flat-square)
![Version](https://img.shields.io/badge/Release-v2.1.0-10B981?style=flat-square)

Gravador de tela e ferramenta de Print Screen gratuita, leve e portátil para **Windows 10 e 11**, projetada para ambientes corporativos e técnicos. Entrega alta nitidez para textos, planilhas e sistemas internos com o **menor tamanho de arquivo possível**, sem necessidade de licenças pagas ou instalação de runtimes adicionais.

---

## Download (Instalador Windows)

Baixe o instalador oficial mais recente na aba **[Releases](https://github.com/KevinStoneTech/LightRec/releases/latest)**:

* **Instalador padrão (Windows 10/11 64-bit):** `LightRec_Setup_v2.1.0.exe`
* **Instalação silenciosa (Deploy em lote / TI):**
  ```powershell
  LightRec_Setup_v2.1.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
  ```

---

## Principais Recursos

* **Executável Ultra Leve (< 1 MB):** Compilado sobre `.NET Framework 4.8` nativo do Windows 10/11, eliminando runtimes pesados de +140 MB.
* **Identidade Visual Própria:** Ícone vetorial multi-resolução (`app.ico` — 16px a 256px) aplicado ao executável, barra de tarefas, janelas, bandeja do sistema e instalador.
* **Compressão Inteligente (CRF + GOP Otimizado):** Alta fidelidade visual para planilhas, sistemas corporativos e apresentações gerando arquivos MP4 minúsculos com `+faststart` (abertura instantânea no Microsoft Teams, navegador e players padrão).
* **Captura Flexível:** Suporte a múltiplos monitores (**Exibição 1, 2...**) e **Região Personalizada** com moldura vermelha tracejada ao vivo.
* **Invisível na Gravação:** Utiliza a API nativa `WDA_EXCLUDEFROMCAPTURE` do Windows para manter a barra flutuante e a moldura fora do vídeo e dos prints.
* **Áudio Nativo sem Drivers Virtuais:** Captura simultânea ou separada de **Áudio do Sistema (WASAPI Loopback)** e **Microfone** via NAudio, com seleção dos dispositivos reais do Windows e botão rápido de mudo.
* **Pausa e Retomada Reais:** Segmentação sem recodificação (`-c copy`) preservando qualidade e velocidade de finalização.
* **Editor de Print Screen Integrado:** Abre automaticamente após a captura com ferramentas de **Seta**, **Retângulo**, **Elipse**, **Caneta**, **Texto** e **Desfoque/Mosaico irreversível** (para ocultar senhas, CPFs e dados sensíveis), paleta de cores, ajuste de espessura, `Ctrl+Z`, cópia direta (`Ctrl+V`) e salvamento em PNG.
* **Destaque Visual e Cliques do Mouse:** Halo colorido configurável ao redor do cursor (cor e tamanho em px) e animação de onda diferenciada para cliques do **botão esquerdo** e **botão direito** durante a gravação.
* **Gestão Integrada e Encerramento Seguro:** Parada automática (5 a 60 min), contagem regressiva, gaveta interna de gravações e prints recentes, além de confirmação de saída (`Encerrar aplicação? Sim / Não`) com encerramento completo do processo.
* **Deploy Corporativo:** Script **Inno Setup 6** incluso para gerar instalador compacto (LZMA2) com verificação automática do `.NET Framework 4.8`.

---

## Perfis de Compressão

| Perfil | Codec | Parâmetro | Indicação | Tamanho Estimado (1080p) |
| :--- | :--- | :--- | :--- | :--- |
| **H.264 Compacto** *(Padrão)* | `libx264` | `CRF 24` | Compatibilidade universal (Teams, Web, Windows) | ~1,5 a 4 MB/min |
| **H.265 Ultra Leve** | `libx265` | `CRF 28` | Menor tamanho possível em disco/envio | ~0,8 a 2,5 MB/min |
| **H.264 Alta Nitidez** | `libx264` | `CRF 19` | Tutoriais com fontes pequenas e planilhas | ~3 a 7 MB/min |

---

## Atalhos de Teclado

### Atalhos Globais
| Atalho | Ação |
| :--- | :--- |
| `Ctrl + Shift + R` | Iniciar / Parar gravação |
| `Ctrl + Shift + P` | Pausar / Retomar gravação |
| `Ctrl + Shift + S` | Print Screen de região (abre Editor ou salva + `Ctrl+V`) |
| `Ctrl + Shift + F` | Print Screen tela cheia (abre Editor ou salva + `Ctrl+V`) |
| `ESC` | Cancelar seleção de região |

### Atalhos no Editor de Print Screen
| Atalho | Ação |
| :--- | :--- |
| `Ctrl + Z` | Desfazer última anotação |
| `Enter` | Salvar PNG e copiar para a Área de Transferência (`Ctrl+V`) |
| `ESC` | Cancelar e fechar o editor |

---

## Estrutura do Projeto

```text
LightRec/
├── LightRec.csproj                      # Configuração do projeto (.NET Framework 4.8 WPF - v2.1.0)
├── app.manifest                         # Suporte PerMonitorV2 DPI Awareness
├── app.ico                              # Ícone multi-resolução (16px a 256px)
├── App.xaml / App.xaml.cs               # Tema escuro, estilos, ícones SVG e ShutdownMode
├── MainWindow.xaml / .cs                # Interface principal, dispositivos, bandeja e lista de mídia
├── RecordingToolbarWindow.xaml / .cs    # Barra flutuante compacta durante a gravação
├── RegionSelectorWindow.xaml / .cs      # Seletor de região multi-monitor DPI-aware
├── RegionFrameWindow.xaml / .cs         # Moldura vermelha tracejada click-through
├── ScreenshotEditorWindow.xaml / .cs    # Editor de Print Screen (formas, texto e mosaico/blur)
├── MouseEffectsOverlayWindow.xaml / .cs # Destaque do cursor e ondas de clique (hook global)
├── SettingsWindow.xaml / .cs            # Configurações (Saída, Mouse, Atalhos e Gravação)
├── Models.cs                            # Estruturas de domínio e perfis de compressão
├── AppSettings.cs                       # Persistência JSON (%AppData%\LightRec\settings.json)
├── NativeMethods.cs                     # Win32 APIs (Hotkeys, Mouse Hook, DPI, Display Affinity)
├── AudioCaptureService.cs               # Captura WASAPI Loopback + Microfone (NAudio)
├── RecordingEngine.cs                   # Orquestração FFmpeg, muxing AAC e concatenação sem perdas
├── ScreenshotService.cs                 # Captura de tela, exportação PNG e Clipboard
├── generate_icon.ps1                    # Gerador automático do app.ico multi-resolução
├── setup_ffmpeg.ps1                     # Download automático do ffmpeg.exe portátil oficial
├── installer.iss                        # Script Inno Setup 6 (LZMA2 + verificação .NET 4.8)
├── build_installer.ps1                  # Automação completa de build Release + instalador
├── build_installer.bat                  # Atalho de duplo clique para build_installer.ps1
├── .gitignore                           # Exclusão de binários, builds e mídias temporárias
└── README.md
```

---

## Pré-requisitos para Desenvolvimento

* **Windows 10 ou 11** (64-bit)
* **.NET SDK 8.0+** (compila `net48` automaticamente via `Microsoft.NETFramework.ReferenceAssemblies`)
* **PowerShell 5.1+**
* **Inno Setup 6** *(opcional — necessário apenas para gerar o instalador `.exe`)*:
  ```powershell
  winget install --id JRSoftware.InnoSetup -e
  ```

---

## Como Compilar e Gerar o Instalador

### 1. Clonar o repositório
```powershell
git clone [https://github.com/KevinStoneTech/LightRec.git](https://github.com/KevinStoneTech/LightRec.git)
cd LightRec
```

### 2. Baixar o motor FFmpeg (executado apenas 1 vez)
```powershell
powershell -ExecutionPolicy Bypass -File .\setup_ffmpeg.ps1
```
> O arquivo `tools\ffmpeg.exe` não é versionado no Git devido ao limite de tamanho do GitHub. O script baixa automaticamente a build portátil oficial.

### 3. Gerar ou regenerar o ícone `app.ico` (opcional)
```powershell
powershell -ExecutionPolicy Bypass -File .\generate_icon.ps1
```

### 4. Compilar e executar em desenvolvimento
```powershell
dotnet build
dotnet run
```

### 5. Gerar pacote portátil + instalador Windows (`setup_out\LightRec_Setup_v2.1.0.exe`)
Execute o script automatizado (ou dê duplo clique em `build_installer.bat`):
```powershell
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```
O script lê a versão diretamente do `LightRec.csproj`, valida `app.ico` e `tools\ffmpeg.exe`, compila em `Release` para `dist\` e gera o instalador comprimido em `setup_out\`.

---

## Publicação de Novas Versões (GitHub Releases)

Os instaladores finais (`setup_out\LightRec_Setup_v*.exe`) ficam fora do histórico Git via `.gitignore` e são distribuídos na aba **Releases**, vinculados à tag da versão:

```powershell
git tag -a v2.1.0 -m "LightRec v2.1.0"
git push origin v2.1.0
```

Em seguida, crie a Release no GitHub selecionando a tag `v2.1.0` e anexe o arquivo `setup_out\LightRec_Setup_v2.1.0.exe` (ou publique via GitHub CLI com `gh release create v2.1.0 .\setup_out\LightRec_Setup_v2.1.0.exe`).

---

## Configurações e Diretórios Padrão

* **Preferências do usuário:** `%AppData%\LightRec\settings.json`
* **Gravações:** `%UserProfile%\Videos\LightRec`
* **Prints:** `%UserProfile%\Videos\LightRec\Prints`

---

## Controle de Versões (Changelog)

### `v2.1.0` — Identidade Visual, Editor de Print e Efeitos de Mouse
* Adicionado ícone próprio multi-resolução (`app.ico` — 16px a 256px) aplicado ao executável, barra de tarefas, janelas, bandeja do sistema e instalador (`generate_icon.ps1`).
* Adicionado **Editor de Print Screen integrado** (`ScreenshotEditorWindow`) com Seta, Retângulo, Elipse, Caneta, Texto, Mosaico/Desfoque para dados sensíveis, seletor de cores, espessura e `Ctrl+Z`.
* Adicionado **Destaque visual do cursor e animação de cliques do mouse** (`MouseEffectsOverlayWindow`) configuráveis na aba **Mouse** (botão esquerdo/direito, cor e tamanho).
* Adicionada caixa de confirmação **Encerrar aplicação? (Sim / Não)** ao fechar a janela principal ou sair pela bandeja.
* Corrigido erro de referência nula na inicialização do editor de print.
* Corrigido encerramento do processo em segundo plano com `ShutdownMode="OnMainWindowClose"` e limpeza explícita de timers, hooks e `NotifyIcon`.
* Adicionada automação completa de build e empacotamento (`build_installer.ps1`, `build_installer.bat` e `installer.iss`).

### `v2.0.0` — Base Corporativa Leve
* Migração de `.NET 8 self-contained` para `.NET Framework 4.8` nativo do Windows (executável reduzido de ~150 MB para < 1 MB).
* Nova interface escura com cartões de Exibição (multi-monitor), Personalizar e Print Screen.
* Seleção de dispositivos reais de áudio (Microfone e Alto-falantes) com mute rápido.
* Moldura vermelha tracejada invisível na gravação (`RegionFrameWindow`) e barra compacta flutuante (`RecordingToolbarWindow`).
* Janela de configurações com persistência em JSON, contagem regressiva, parada automática e gaveta de arquivos recentes.

### `v1.0.0` — Protótipo Inicial
* Barra flutuante básica em C# WPF (.NET 8) com FFmpeg (H.264/H.265 CRF), captura WASAPI via NAudio, pausa/retomada e Print Screen com cópia direta para `Ctrl+V`.

---

## Roadmap (Próximas Versões)

* [ ] **v2.2.0** — Detecção automática de aceleração por hardware (Intel QuickSync, NVIDIA NVENC, AMD AMF) com fallback seguro para CPU.
* [ ] **v2.3.0** — Anotações ao vivo sobre a tela durante a gravação (caneta e setas em tempo real).
* [ ] **v2.4.0** — Exportação rápida em GIF otimizado e recorte simples de vídeo (trim) integrado na lista de vídeos.

---

## Padrão de Versionamento e Commits

Este repositório segue **Semantic Versioning (`MAJOR.MINOR.PATCH`)** e **Conventional Commits**:

* `feat:` nova funcionalidade (ex.: `feat: adiciona editor de blur no print screen`)
* `fix:` correção de bug (ex.: `fix: corrige encerramento do processo em segundo plano`)
* `perf:` otimização de compressão, CPU ou memória
* `docs:` atualização de documentação
* `build:` alterações no `.csproj`, scripts de build ou `installer.iss`