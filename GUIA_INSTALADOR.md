# Guia de Geração e Deploy do Instalador (LightRec)

Este projeto utiliza o **Inno Setup 6** com compressão `lzma2/ultra64` para gerar um instalador padrão Windows (`LightRec_Setup_vX.Y.Z.exe`), com assistente em português, desinstalador nativo no Painel de Controle e instalação para usuário atual ou para todos os usuários da máquina.

---

## 1. Instalar o Inno Setup 6 (apenas 1 vez na máquina de build)

No PowerShell:

```powershell
winget install --id JRSoftware.InnoSetup -e
```

---

## 2. Gerar o Instalador em 1 Comando

Na pasta raiz do projeto (`C:\APPS\LightRec`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

O script executa todo o fluxo automaticamente:
1. Lê a versão definida em `<Version>` no `LightRec.csproj`.
2. Verifica se `tools\ffmpeg.exe` existe (e baixa automaticamente caso falte).
3. Publica o `LightRec` em modo `Release` dentro de `dist\` (limpando arquivos desnecessários).
4. Compila o `installer.iss` e salva o instalador em `setup_out\LightRec_Setup_v2.0.0.exe`, exibindo o tamanho final e o hash SHA-256.

> **Dica de ícone personalizado:** Se quiser um ícone próprio no instalador, basta criar a pasta `assets\` e salvar um arquivo `assets\app.ico`. O `installer.iss` detecta e aplica automaticamente na próxima compilação.

---

## 3. Comandos de Instalação Corporativa (TI / Deploy em Lote)

* **Instalação padrão (com assistente):** dê duplo clique em `LightRec_Setup_v2.0.0.exe`.
* **Instalação 100% silenciosa (sem janelas, para todos os usuários):**
  ```powershell
  .\LightRec_Setup_v2.0.0.exe /ALLUSERS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
  ```
* **Instalação silenciosa apenas para o usuário atual (sem precisar de permissão de Administrador):**
  ```powershell
  .\LightRec_Setup_v2.0.0.exe /CURRENTUSER /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
  ```
* **Desinstalação silenciosa:**
  ```powershell
  "C:\Program Files\LightRec\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
  ```

---

## 4. Publicação no GitHub Releases

Como `setup_out/` está no `.gitignore`, o executável gerado não pesa no repositório Git. Para distribuir internamente ou pelo GitHub:
1. Suba os arquivos `installer.iss`, `build_installer.ps1` e `GUIA_INSTALADOR.md` no Git.
2. Crie uma **Release** no GitHub (ex.: `v2.0.0`) e anexe o arquivo `setup_out\LightRec_Setup_v2.0.0.exe`.