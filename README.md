# 🖱️ A4Tech G10-810FL Remapper

<p align="center">
  <b>🇧🇷 Português</b> | <a href="README.en.md">🇺🇸 English</a>
</p>

<p align="center">
  <a href="https://github.com/Emertels/A4Tech-G10-810FL-Remapper/releases"><img src="https://img.shields.io/badge/Release-v1.0.0-blue.svg" alt="Versão v1.0.0"></a>
  <img src="https://img.shields.io/badge/.NET%20Framework-4.0%2B%20(C%23%205)-512BD4.svg" alt=".NET Framework">
  <a href="https://www.microsoft.com/windows"><img src="https://img.shields.io/badge/OS-Windows%2010%20%2F%2011-0078D6.svg" alt="Windows"></a>
  <img src="https://img.shields.io/badge/Hardware-VID__09DA%3APID__054F-F58220.svg" alt="VID_09DA:PID_054F">
  <img src="https://img.shields.io/badge/i18n-10%20Idiomas-success.svg" alt="10 Idiomas">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-brightgreen.svg" alt="Licença MIT"></a>
</p>

Utilitário leve, portátil e nativo para Windows desenvolvido por **Emerson Teles** (`@Emertels`) para substituir por completo o software legado *G10 Multi-Mode / Office Shuttle* do mouse sem fio **A4Tech G10-810FL** (`VID_09DA&PID_054F`), sem precisar instalar drivers antigos nem suítes pesadas em segundo plano.

<p align="center">
  <img src="MOUSE.png" alt="Interface principal do A4Tech G10-810FL Remapper" width="85%">
</p>

<p align="center">
  <img src="SOBRE.png" alt="Aba Sobre / Dicas com links rápidos do A4Tech G10-810FL Remapper" width="85%">
</p>

---

## 📋 Sumário

1. [O Problema Original](#-o-problema-original)
2. [Como Funciona](#-como-funciona)
3. [Recursos Principais](#-recursos-principais)
4. [Como Baixar e Usar](#-como-baixar-e-usar)
5. [Como Compilar](#-como-compilar)
6. [Estrutura do Repositório](#-estrutura-do-repositório)
7. [Licença](#-licença)
8. [Sobre o Autor](#-sobre-o-autor)

---

## 🛑 O Problema Original

O mouse **A4Tech G10-810FL** utiliza um firmware com comportamentos difíceis de contornar sem o programa oficial antigo:
- O botão ao lado esquerdo do scroll (`0x40`) envia automaticamente `Win + R` → `www.win2.cn/g10` → `Enter` pela interface de teclado HID (`COL01`).
- O botão abaixo do scroll (`0x80`) só é reportado no canal proprietário Vendor HID (`MI_00&COL04`, UsagePage `0xFFA0:0x00A5`), não aparecendo como botão padrão do Windows.
- O software oficial antigo depende de módulos legados pesados e nem sempre funciona bem no Windows 10/11 moderno.

---

## ⚡ Como Funciona

O **A4Tech G10-810FL Remapper** é um único executável nativo em C# (.NET Framework 4.0+):
1. Escuta pacotes brutos de **9 bytes** via **Raw Input (`RIDEV_INPUTSINK`)** diretamente no canal proprietário `MI_00&COL04` (`0xFFA0:0x00A5`), aceitando relatórios em **125 Hz (`04 44 30`)**, **250 Hz (`04 41 2C`)** e **500 Hz (`04 82 26`)**.
2. Intercepta seletivamente em `WH_KEYBOARD_LL` / `WH_MOUSE_LL` apenas a sequência `Win+R -> www.win2.cn/g10 -> Enter` (com suporte a teclado **ABNT2**) e os botões remapeados, mantendo cliques padrão e outros mouses intactos.
3. Executa cliques pareados (`DOWN/UP`) e atalhos de teclado completos (incluindo `F1–F24`, modificadores combinados e teclas de mídia com `KEYEVENTF_EXTENDEDKEY`).

---

## ✨ Recursos Principais

- **🚫 Bloqueio Automático de `www.win2.cn/g10`:** neutraliza o atalho chinês de fábrica no botão `0x40` (executando Duplo Clique por padrão ou qualquer ação/tecla configurada).
- **🎛️ Remapeamento Completo (7 Botões + Scroll):**
  - Botão ao lado do scroll (`0x40`), botão abaixo do scroll (`0x80`), botões laterais 1 (`0x08`) e 2 (`0x10`), clique do scroll (`0x04`), esquerdo (`0x01`), direito (`0x02`), scroll para cima e scroll para baixo.
  - **Gravador de Combinações:** clique na caixa de captura e pressione qualquer tecla (`F1–F24`, `CTRL`, `SHIFT`, `ALT`, `WIN`, `PrintScreen`, `Pause`, ABNT2, teclado numérico) para gravar o atalho na hora.
  - **Auto-repetição suave:** segurar `VOL_UP`, `VOL_DOWN`, `SPEED_UP`, `SPEED_DOWN` ou teclas de navegação repete de forma contínua.
  - **Contorno para Clique Direito / Scroll Nativo:** eventos pareados `DOWN/UP` sem bloquear o mouse principal e supressão de `Alt+Esc` disparado por macros antigas de EEPROM no clique do meio.
- **🖱️ Aba *Mouse / Windows*:**
  - Velocidade do ponteiro (`1–20`), passo e ciclo personalizado de DPI simulado com mini-OSD flutuante silencioso.
  - Linhas do scroll, intervalo de duplo clique (`ms`), rastro do ponteiro, aprimorar precisão, mover para o botão padrão, ocultar ao digitar, localizar com `CTRL` e inverter botões.
  - Seletor rápido de **Esquemas de Ponteiros do Windows** (lê temas padrões em `HKLM` e temas personalizados do usuário em `HKCU`).
  - Controle de inicialização automática (`--silent` no registro para abrir minimizado), ocultação da bandeja e comportamento do botão fechar (`×`).
- **📊 Medidor de Polling Rate (Hz) & Log em Tempo Real:**
  - Medidor integrado da taxa de relatório real em Hz via `WM_INPUT` (`MI_01`).
  - Janela de log acoplável com filtros independentes para **heartbeat / scroll raw** e **movimento do mouse (`MI_01`)**.
- **🌐 Suporte Nativo a 10 Idiomas (em ordem alfabética):**
  - Seletor compacto no canto superior direito (`PT-BR ▾`) que troca toda a interface, abas, ações, bandeja, medidor de Hz, log e aba *Sobre / Dicas* instantaneamente (salvo em `LANGUAGE=` no `config.ini`), com detecção automática do idioma do Windows na primeira execução.

| # | Idioma | Código | Rótulo no seletor |
| :-: | :--- | :---: | :---: |
| 1 | **Deutsch** | `de-DE` | `DE` |
| 2 | **English** | `en-US` | `EN` |
| 3 | **Español** | `es-ES` | `ES` |
| 4 | **Français** | `fr-FR` | `FR` |
| 5 | **Italiano** | `it-IT` | `IT` |
| 6 | **Português (BR)** | `pt-BR` | `PT-BR` |
| 7 | **Русский** | `ru-RU` | `RU` |
| 8 | **日本語** | `ja-JP` | `JA` |
| 9 | **한국어** | `ko-KR` | `KO` |
| 10 | **简体中文** | `zh-CN` | `ZH` |

- **🔗 Links Rápidos na aba *Sobre / Dicas*:**
  - Botões no estilo do NocturneDock para **GitHub**, **YouTube**, **Discord** e **Ko-fi**.
- **🎨 Interface Escura Arredondada e Portátil:** funciona no Windows 10 e 11 com cantos arredondados reais, detecção automática de status **Ativo / Em repouso (4 s)** e salvamento instantâneo em `config.ini`.

---

## 📥 Como Baixar e Usar

1. Acesse a aba **[Releases](https://github.com/Emertels/A4Tech-G10-810FL-Remapper/releases)** e baixe o arquivo **`A4Tech-G10-810FL-Remapper-v1.0.0-Portable.zip`**.
2. Extraia o executável **`A4TechG10Remapper.exe`** para qualquer pasta.
3. Dê um duplo clique em **`A4TechG10Remapper.exe`** — a janela de configurações abre diretamente e cria o `config.ini` na primeira execução.
4. Ajuste os botões ou opções do Windows — todas as mudanças são aplicadas e salvas automaticamente!

Para detalhes passo a passo, consulte o **[MANUAL.md](MANUAL.md)**.

---

## 🔨 Como Compilar

Não é necessário Visual Studio nem NuGet. Basta executar:

```bat
build.bat
```

O script compila `A4TechG10Remapper.cs` usando o `csc.exe` nativo do .NET Framework 4.0+ já presente no Windows 10/11 e embute o ícone `app.ico`.

---

## 📂 Estrutura do Repositório

```text
A4Tech-G10-810FL-Remapper/
├── A4TechG10Remapper.cs   # Código-fonte único em C# 5 (.NET Framework 4.0+)
├── app.ico                # Ícone embutido no executável e bandeja
├── build.bat              # Script de compilação nativa via csc.exe
├── MOUSE.png              # Captura da interface principal (Botões do Mouse)
├── SOBRE.png              # Captura da aba Sobre / Dicas e links rápidos
├── README.md              # Apresentação do projeto em Português
├── README.en.md           # Apresentação do projeto em Inglês
├── MANUAL.md              # Mini manual de uso (PT-BR)
├── MANUAL.en.md           # Mini manual de uso (EN)
├── AGENTS.md              # Arquitetura técnica e protocolo HID (PT-BR)
├── AGENTS.en.md           # Arquitetura técnica e protocolo HID (EN)
├── LICENSE                # Licença MIT de código aberto
└── .gitignore             # Filtros do repositório Git
```

---

## 📄 Licença

Distribuído sob a licença **MIT**. Veja o arquivo [LICENSE](LICENSE) para mais informações.

---

## 👨‍💻 Sobre o Autor

Desenvolvido e mantido por **Emerson Teles** (conhecido na comunidade como **Emertels**).

Entusiasta de tecnologia, informática, jogos, manutenção de sistemas e tradução/localização de softwares para Português do Brasil (PT-BR). Desenvolvedor focado em utilitários práticos, ferramentas de produtividade, automação inteligente em PowerShell e soluções técnicas para a comunidade.

### 🛠️ Projetos & Contribuições

- [AI-Chat-Vault](https://github.com/Emertels/AI-Chat-Vault) — Backup portátil e recuperação de conversas locais de 20+ ferramentas e assistentes de IA.
- [Antigravity — Tradução PT-BR](https://github.com/Emertels/Antigravity-Traducao-PTBR) — Localização completa do Antigravity para Português do Brasil.
- [ASUS Network Monitor](https://github.com/Emertels/ASUS-Network-Monitor) — Monitor de rede e diagnóstico térmico em tempo real para roteadores ASUS.
- [Cursor AI — Tradução PT-BR](https://github.com/Emertels/Cursor-Traducao-PTBR) — Localização completa do Cursor AI para Português do Brasil.
- [ICYoosee Viewer](https://github.com/Emertels/ICYoosee-Viewer) — Visualizador desktop leve e portátil para câmeras Yoosee/ICSee.
- [Microsoft Photos Fix](https://github.com/Emertels/Microsoft-Photos-Fix) — Solução em PowerShell e C# para rota rápida e visualização no app Fotos do Windows.
- [NocturneDock](https://github.com/Emertels/NocturneDock) — Dock portátil para Windows com atalhos fixados e visual moderno.
- [PSBBN-Translator](https://github.com/Emertels/PSBBN-Translator) — Suíte de tradução e localização para o PSBBN Definitive Project (PS2).
- [ROCCAT Torch Fix](https://github.com/Emertels/ROCCAT-Torch-Fix) — Solução para destravar o microfone ROCCAT Torch travado em mudo e LED vermelho.
- [StudioVox](https://github.com/Emertels/Studio-Vox) — Estúdio multilíngue de Texto para Áudio e Transcrição.
- [Xbox 360 Calibration Tool](https://github.com/Emertels/Xbox-360-Controller-Calibration-Tool) — Ferramenta de calibração avançada para controles Xbox 360 no Windows.

### 🌐 Conecte-se comigo & Comunidades Oficiais

<div align="left">

[![GitHub](https://img.shields.io/badge/GitHub-Emertels-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/emertels)
[![Website](https://img.shields.io/badge/Website-Emerson_Teles-0070F3?style=for-the-badge&logo=googlechrome&logoColor=white)](https://emertels.github.io)
[![Discord](https://img.shields.io/badge/Discord-Emertels%20Server-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://emertels.github.io/discord)
[![X / Twitter](https://img.shields.io/badge/X_Twitter-@emertels-000000?style=for-the-badge&logo=x&logoColor=white)](https://x.com/emertels)
[![YouTube](https://img.shields.io/badge/YouTube-Emerson_Teles-FF0000?style=for-the-badge&logo=youtube&logoColor=white)](https://www.youtube.com/@emersonteles2379)
[![Telegram](https://img.shields.io/badge/Telegram-Aplicativos%20Mods-2CA5E0?style=for-the-badge&logo=telegram&logoColor=white)](https://t.me/apksmodsandroid)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Apoiar%20Projeto-FF5E5B?style=for-the-badge&logo=kofi&logoColor=white)](https://ko-fi.com/emertels)

</div>
