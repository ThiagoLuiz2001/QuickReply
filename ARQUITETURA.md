# QuickReply — Análise Técnica, Arquitetura e Plano de Desenvolvimento

## 1. Análise de requisitos

O QuickReply é um assistente de respostas rápidas para Windows que:

- Roda em segundo plano (System Tray) e inicia com o Windows.
- Detecta quando o usuário está em um campo de texto de outro aplicativo.
- Exibe uma janela flutuante discreta próxima ao campo com os templates cadastrados.
- Insere o conteúdo do template selecionado no campo ativo, mediante ação explícita do usuário.
- Gerencia templates por operação (Aptiv, Brasilseg, Geral) com pesquisa, importação/exportação e atalhos.
- É 100% local: sem envio de dados a servidores, sem captura de senhas ou campos protegidos.

## 2. Viabilidade técnica e limitações (ponto mais crítico)

### 2.1 Detecção de campo de texto ativo

A abordagem recomendada combina três camadas:

1. **Janela em foco + controle focado (Win32)**: `GetForegroundWindow` + `GetGUIThreadInfo` dão o `hwnd` do controle com foco e o retângulo do caret (`rcCaret`). Isso funciona em praticamente qualquer app Win32.
2. **Windows UI Automation (UIA)**: a partir do hwnd focado, sobe-se até o elemento focado (`AutomationElement.FocusedElement`) e verifica-se se ele suporta `TextPattern`, `ValuePattern` ou `LegacyIAccessiblePattern`, e se o `ControlType` é `Edit`/`Document`. A UIA também fornece o `BoundingRectangle`, usado para posicionar o popup próximo ao campo.
3. **Fallback pelo caret**: se a UIA não conseguir identificar o controle (apps com renderização própria, terminais, alguns apps Electron legados), usa-se o `rcCaret` do `GetGUIThreadInfo` apenas para posicionar o popup — a inserção continua funcionando.

**Limitação importante**: nenhum método garante 100% de cobertura. Apps com canvas próprio (alguns jogos, apps remotos/terminal, controles customizados muito fechados) podem não expor o campo via UIA. Nesses casos o fallback é o atalho global + inserção por área de transferência.

### 2.2 Inserção de texto

Ordem de tentativa (mais confiável primeiro):

1. **UIA `ValuePattern.SetValue` / `TextPattern`**: funciona bem em apps que implementam UIA corretamente (Office, muitos apps Win32/WPF/WinForms).
2. **Área de transferência + `SendInput` (Ctrl+V)**: funciona em navegadores (Chrome/Edge), Teams, Electron e na maioria dos apps. O app salva o conteúdo atual da área de transferência, coloca o template, envia Ctrl+V e restaura o clipboard original em seguida.
3. **Digitação simulada (`SendInput` tecla a tecla)**: último recurso, mais lento e pode falhar em campos com máscara.

A'insertion nunca é automática no envio da mensagem: o app só insere o texto; o envio fica a cargo do botão do sistema ou de um atalho configurável pelo usuário.

### 2.3 Atalho global e popup

- Registro de hotkey global via `RegisterHotKey` (ex.: `Ctrl+Shift+Espaço`) para abrir/fechar o popup de sugestões.
- Popup em WPF com `WS_EX_NOACTIVATE` / `ShowActivated=false`, `Topmost`, sem roubar foco, fechando com `Esc`, ao perder foco do campo ou ao clicar fora.

### 2.4 Tecnologias consideradas

| Opção | Avaliação |
|---|---|
| **C# / .NET 8 + WPF** (recomendada) | UIA é API nativa do Windows com suporte de primeira classe; baixo consumo de memória (~30–60 MB); aparência nativa Win11 com WPF moderno; tray, hotkeys e auto-start são diretos. Melhor custo-benefício para este caso de uso. |
| Python (pywin32/pyautogui) | Funciona, mas empacotamento (PyInstaller) gera executável pesado (~50–100 MB), consumo maior e UIA via pywin32 é menos ergonomica. |
| Electron | Pesado demais (~150 MB+) para um utilitário que roda o dia todo em segundo plano. Descartado. |

**Decisão**: C# com .NET 8 + WPF, app `net8.0-windows`, sem dependências externas obrigatórias (tray via P/Invoke `Shell_NotifyIcon`, evitando pacote NuGet para o MVP).

## 3. Arquitetura recomendada

```
QuickReply (WPF, net8.0-windows)
├── App.xaml / App.xaml.cs          → inicialização, tray, auto-start (Registro: HKCU\...\Run)
├── Services/
│   ├── TextFieldDetector.cs        → hwnd focado + UIA + fallback caret
│   ├── TextInserter.cs             → ValuePattern → clipboard+Ctrl+V → SendInput
│   ├── GlobalHotkeyService.cs      → RegisterHotKey/UnregisterHotKey + hook de mensagem da janela oculta
│   ├── TemplateService.cs          → CRUD + persistência JSON em %AppData%\QuickReply
│   └── TrayIconService.cs          → Shell_NotifyIcon via P/Invoke
├── Models/Template.cs              → Nome, Conteúdo, Categoria, Operação, PalavrasChave
├── Views/
│   ├── MainWindow.xaml(.cs)        → gerenciamento de templates (pesquisa, filtro, CRUD, import/export)
│   └── SuggestionWindow.xaml(.cs)  → popup flutuante (Topmost, sem foco, navegação por teclado)
└── Native/Interop.cs               → P/Invokes Win32
```

Persistência: `templates.json` em `%AppData%\QuickReply\`, sem banco de dados. Privacidade: nada sai da máquina; o app nunca lê o conteúdo do campo, apenas insere.

## 4. Plano de desenvolvimento por etapas

1. **Etapa 1 — MVP funcional**: projeto WPF compilável, tray, hotkey global, detecção de campo via UIA + caret, popup com lista de templates, inserção por clipboard/UIA, 5 templates de exemplo por operação.
2. **Etapa 2 — Gerenciamento completo**: tela principal com pesquisa/filtro por operação, criar/editar/duplicar/excluir, importar/exportar JSON.
3. **Etapa 3 — Refinamentos**: auto-start, configurações (atalho, comportamento do popup), ordenação por uso, são os próximos passos após o MVP validar стабильно.

## 5. Como compilar (na máquina Windows do usuário)

```
dotnet build -c Release
dotnet run --project QuickReply -c Release
```

Requer .NET 8 SDK (ou superior) instalado no Windows.
