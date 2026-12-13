# ⚡ QuickReply — Assistente de respostas rápidas para Windows

Aplicativo desktop para Windows 10/11 que detecta quando você está digitando em um
campo de texto de **qualquer outro aplicativo** (Chrome, Edge, Discord, Teams, sistemas
corporativos, Bloco de Notas...) e oferece seus **templates de respostas** bem ali,
perto do cursor — além de **atalhos** do tipo `/resolvido` que expandem direto no campo.

Tudo roda **100% local**: nenhum texto digitado é armazenado, logado ou enviado para
servidores externos.

---

## 📥 Download — v1.0.0

Baixe o executável na página de [Releases](https://github.com/ThiagoLuiz2001/QuickReply/releases):

| Arquivo | Tamanho aprox. | Quando usar |
|---|---|---|
| `QuickReply-autocontido.exe` | ~155 MB | PC **sem** .NET instalado — roda em qualquer Windows 10/11, sem instalar nada |
| `QuickReply-pequeno.exe` | ~230 KB | PC já com o [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) instalado |

**Instalação**: nenhuma. Basta executar o `.exe` — o app roda em segundo plano (ícone ⚡
na bandeja do sistema) e pode iniciar automaticamente com o Windows.

### Requisitos
- Windows 10/11 (64 bits)
- Versão pequena: [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

---

## ✨ Funcionalidades

- **Botão flutuante ⚡ automático**: aparece sozinho perto do caret quando você entra
  num campo de texto e some ao clicar fora / trocar de janela.
- **Sugestões inteligentes locais**: ao abrir a lista (clique no ⚡, **Ctrl** ou
  **Ctrl+Shift+Space**), o app lê o que você já digitou e coloca no topo (⭐) sugerindo
  qual template é mais apropriado.
- **Palavras-chave automáticas**: se deixar o campo de palavras-chave **em branco** ao salvar,
  o app gera as palavras a partir do conteúdo do template (frequência, ignorando palavras
  comuns) — e você ainda pode editar depois.
- **Atalhos personalizados** (ex.: `/resolvido`): ao terminar de digitar o atalho no
  campo, o texto inteiro do template entra no lugar **instantaneamente**.
- **Navegação por teclado na popup**: `↑/↓` escolhe, `→` insere, `Esc` fecha.
  O `Enter` fica livre para o app (enviar mensagem / quebra de linha).
- **Gerenciador de templates**: criar, editar, duplicar, excluir, pesquisar, filtrar por
  operação, importar/exportar JSON.
- **Operações totalmente editáveis**: pelo botão **Operações...** dá para criar, renomear
  ou excluir operações (renomear atualiza os templates existentes; excluir manda eles para
  **Geral**, que vale para todas). **Todas** mostra tudo no popup.
- **Atalhos com detecção de conflito**: o mesmo atalho não pode ser usado duas vezes na
  mesma operação (o gerenciador avisa em vermelho).
- **Bandeja do sistema com menu próprio**: botão direito no ⚡ abre "Abrir gerenciador",
  **"Iniciar com o Windows"** (com flag ✅ — marca/desmarca na hora, ajustando a chave Run
  por usuário, sem admin) e "Sair".
  Fechar a janela do gerenciador só esconde o app; "Sair" no tray encerra de vez.
- **Ignora as próprias janelas**: o ⚡, o popup e os atalhos nunca disparam dentro do
  QuickReply (gerenciador/editor) — dá para digitar `/ola` no campo de atalho sem que o
  texto seja substituído.

## 🧠 Como funciona (arquitetura)

Tecnologia: **C# / .NET 8 + WPF** (`net8.0-windows`), sem serviços externos.

1. **Detecção do campo de texto** — `Services/TextFieldDetector.cs`:
   - Principal: **UI Automation** (`AutomationElement.FocusedElement`), que enxerga o
     foco **entre processos** (Chrome/Electron/Discord). Campo válido = `ControlType.Edit`
     ou `ComboBox` (caixas de pesquisa), ou `Document` pequeno com `TextPattern`
     (editores rich). Páginas inteiras (`Document` gigante) e itens do Explorer **não**
     contam como campo.
   - Fallback: `GetGUIThreadInfo` (hwnd foco + retângulo do caret) para apps Win32.
   - Posição do ⚡/popup segue o **caret** (UIA TextPattern ou `rcCaret`).
2. **Monitoramento de digitação/clique** — hooks de baixo nível (`WH_KEYBOARD_LL`,
   `WH_MOUSE_LL`) apenas para reagir; nunca bloqueiam o teclado (sempre `CallNextHookEx`,
   com try/catch no callback).
3. **Reconhecimento de atalho** — 150 ms após parar de digitar, lê o **texto real do
   campo** (`TextFieldReader`, via TextPattern/ValuePattern) e verifica se termina com
   um atalho cadastrado. Imune a layout de teclado.
4. **Inserção** — `Services/TextInserter.cs`:
   - Atalho: calcula o texto novo (campo − atalho + conteúdo) e grava via
     `ValuePattern.SetValue`; fallbacks: selecionar atalho (Shift+←) + colar (clipboard
     restaurado depois) + digitar tecla a tecla.
   - Template da popup: `ValuePattern` → clipboard+Ctrl+V → digitação.
5. **Popup sem roubar foco** — janela WPF `Topmost` + `WS_EX_NOACTIVATE`; navegação por
   teclado via hook ativo só enquanto a popup está aberta.
6. **Persistência** — JSON em `%AppData%\QuickReply\` (`templates.json`,
   `settings.json`). Log de diagnóstico opcional em `debug.log` (nunca registra o
   conteúdo digitado, só metadados).

Veja `ARQUITETURA.md` para a análise de viabilidade e limitações detalhadas.

## 🔨 Como compilar

Requer o [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) no Windows:

```bash
dotnet build -c Release
dotnet run --project QuickReply -c Release
```

### Gerar o .exe

- **Auto-contido** (roda em qualquer Windows, sem instalar nada — ~160 MB):
  ```bash
  dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
  ```
- **Pequeno** (~200 KB, exige .NET 8 Desktop Runtime):
  ```bash
  dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
  ```

## ⌨️ Como usar

1. Rode o app → ícone ⚡ na bandeja. Duplo clique abre o gerenciador de templates.
2. Num campo de texto, o ⚡ aparece sozinho. Clique nele, ou aperte **Ctrl** (sozinho),
   ou **Ctrl+Shift+Space** → abre a lista de templates perto do caret.
3. `↑/↓` navega, `→` insere, `Esc` fecha. A ⭐ é a melhor sugestão pro texto digitado.
4. Atalho: digite `/resolvido` no campo → ao completar, o texto do template entra no lugar.
5. Gerencie templates/atalhos no painel (pesquisa, filtros por operação, importar/exportar).

## 🔒 Privacidade

- Processamento 100% local; nada é transmitido.
- O app **não armazena** o que é digitado nos campos (o log guarda só metadados).
- Inserção só acontece por ação sua (clique/tecla); nunca envia mensagens sozinha.

## ⚠️ Limitações conhecidas

- Apps com renderização própria (canvas) podem não expor o campo via UIA; nesse caso o
  atalho global e a posição pelo caret continuam funcionando.
- A área de transferência é usada momentaneamente durante a inserção e restaurada.

## 📁 Estrutura

```
QuickReply/
├── App.xaml(.cs)            tray, hooks, atalhos, popup
├── Models/Template.cs       modelo (Nome, Conteúdo, Operação, PalavrasChave, Atalho)
├── Native/Interop.cs        P/Invoke Win32
├── Services/                detector de campo, leitor, inseridor, templates, hooks, tray
└── Views/                   MainWindow (gerenciador), SuggestionWindow, FloatingButtonWindow, editor
```
