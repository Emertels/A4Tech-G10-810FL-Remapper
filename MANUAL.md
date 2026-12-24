# Mini Manual — A4Tech G10-810FL Remapper `v1.0.0`

**Idiomas:** Português (`MANUAL.md`) | [English](MANUAL.en.md) | [README](README.md)

## 1. Abrir e inicializar o programa
- Dê um duplo clique em **`A4TechG10Remapper.exe`**.
- Na inicialização manual, a janela de configurações abre diretamente (e gera o arquivo `config.ini` na primeira execução).
- Quando iniciado automaticamente com o Windows (argumento `--silent`), ele inicia **minimizado na bandeja do sistema** (perto do relógio).
- Se você ativar **Ocultar ícone da bandeja**, execute o `.exe` novamente para reabrir a janela de configurações.

## 2. Configurar botões (`Botões do Mouse`)
- **Botão ao lado do scroll (`0x40`)**: bloqueia automaticamente o atalho `win2.cn/g10` do firmware. No modo padrão (`DEFAULT`), executa **Duplo clique esquerdo**.
- **Botão abaixo do scroll (`0x80`)**: padrão **Alterar DPI** (cicla velocidades simuladas do ponteiro, ex.: `800, 1000, 1200, 1600, 2000` na escala `1–20` do Windows).
- **Botão lateral 1 (`0x08`)** e **Botão lateral 2 (`0x10`)**: configuráveis para Volume `+`/`-`, Voltar/Avançar ou qualquer atalho (segurar repete continuamente em ações compatíveis).
- **Clique do scroll (`0x04`)**, **Esquerdo (`0x01`)**, **Direito (`0x02`)** e **Scroll cima/baixo**: podem manter o padrão nativo ou receber qualquer ação.
- **Cores na interface**:
  - **Verde-ciano**: ação padrão de origem do mouse para aquele botão.
  - **Laranja**: ação personalizada.
- **Gravador de Combinação**: selecione o botão alvo, clique dentro da caixa de captura, pressione as teclas desejadas (`F1–F24`, `CTRL`, `SHIFT`, `ALT`, `WIN`, `PrintScreen`, `Pause`, ABNT2, teclado numérico) e clique em **Aplicar**.

## 3. Ajustar o Windows (`Mouse / Windows`)
- **Velocidade / Scroll / Duplo clique**: arraste a barra de velocidade ou altere os números — aplica e salva na hora.
- **Opções do ponteiro**: rastro do ponteiro, aprimorar precisão, mover para o botão padrão em diálogos, ocultar ao digitar, localizar com `CTRL` e inverter botões esquerdo/direito.
- **Notificações e Bandeja**:
  - **Notificações gerais** vs. **Aviso DPI/Vel (sem som)** são independentes.
  - **Iniciar com o Windows (no systray)** registra a inicialização automática com `--silent`.
  - Escolha se o botão **fechar (`×`)** minimiza para a bandeja ou encerra o programa.
- **Esquema de Ponteiros**: escolha qualquer tema instalado (`HKLM` ou personalizado em `HKCU`) para aplicar imediatamente.
- **Medidor Polling Rate (Hz)**: abre a janela de medição em tempo real da taxa de relatório do mouse (`MI_01`).

## 4. Aba `Sobre / Dicas` e Idiomas
- Traz referências rápidas de **DPI por resolução de monitor**, **Polling Rate (125 / 250 / 500 Hz)**, dicas de **bateria e sinal RF**, **Scroll 4-Way** (`Shift + scroll`) e resumo de atalhos do app.
- No final da aba, há botões de acesso rápido para **GitHub**, **YouTube**, **Discord** e **Ko-fi** (no estilo do NocturneDock).
- No canto superior direito (ao lado das abas), clique no seletor de idioma (ex.: **`PT-BR ▾`**) para alternar instantaneamente entre os **10 idiomas** suportados (salvo em `LANGUAGE=` no `config.ini`): **Deutsch**, **English**, **Español**, **Français**, **Italiano**, **Português (BR)**, **Русский**, **日本語**, **한국어** e **简体中文**.

## 5. Log em tempo real
- Clique em **Log em tempo real** para acoplar o painel ao lado das configurações.
- Use **Mostrar heartbeat / scroll raw** para ver pacotes ociosos (`04 03`) e giros de scroll.
- Use **Mostrar movimento** para inspecionar eventos de deslocamento (`MI_01`).
- Use **Copiar Tudo** ou **Limpar** conforme necessário.

## 6. Arquivo `config.ini`
- Todas as configurações são salvas automaticamente em **`config.ini`** ao lado do executável.
- Caso edite o arquivo manualmente no Bloco de Notas, clique com o botão direito no ícone da bandeja → **Recarregar config.ini**.
