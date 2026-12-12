# ⚡ QuickReply — Assistente de respostas rápidas para Windows

Aplicativo desktop (C# / .NET 8 + WPF) que detecta o campo de texto ativo em outros
aplicativos e mostra um popup flutuante com seus templates de resposta, inserindo o
texto com um clique ou Enter. Roda em segundo plano na bandeja do sistema.

## Como compilar e rodar (no Windows, com .NET 8 SDK instalado)

```
dotnet build -c Release
dotnet run --project QuickReply -c Release
```

Ou abra `QuickReply.csproj` no Visual Studio 2022 e pressione F5.

### Gerar o .exe (já prontos na pasta `dist/`)

- **Auto-contido** (roda em qualquer Windows 10/11, sem instalar nada — ~160 MB):
  `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`
- **Pequeno** (~200 KB, exige o [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) instalado):
  `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true`

## Como usar

1. O app inicia na bandeja (ícone ⚡). Clique duas vezes no ícone (ou "Abrir gerenciador") para cadastrar templates. **Fechar a janela do gerenciador só esconde o app — ele continua na bandeja;** para encerrar de vez, use "Sair" no menu do ícone.
2. Nos apps do dia a dia, basta **começar a digitar em um campo de texto**: o botão flutuante **⚡** aparece sozinho perto do campo (detecção automática, sem atalho).
3. Clique no ⚡, pressione **Ctrl** (sozinho, estando num campo de texto) ou **Ctrl+Shift+Space** para abrir a lista de templates perto do caret: navegue com **↑/↓**, insira com **→ (seta direita)** ou clique, feche com **Esc**. O **Enter fica livre** para o app (enviar mensagem / quebra de linha).
4. O app **só insere o texto** — o envio continua sendo você quem faz (botão do sistema ou seu atalho).

## Recursos do MVP

- Detecção de campo de texto via UI Automation + fallback pelo caret (Win32).
- Inserção via UIA ValuePattern → área de transferência + Ctrl+V → digitação simulada.
- Popup sem roubar foco (WS_EX_NOACTIVATE), com navegação por teclado via hook global.
- Templates por operação (Aptiv / Brasilseg / Geral) com pesquisa e filtro.
- Importar/exportar templates em JSON; dados salvos em `%AppData%\QuickReply\`.
- Inicia com o Windows (chave Run do registro, por usuário).
- 100% local: nada é transmitido para fora da máquina.

## Limitações conhecidas

- Apps com renderização própria (canvas) podem não expor o campo via UIA; nesse caso o popup abre na posição do caret e a inserção usa a área de transferência.
- A área de transferência é usada momentaneamente durante a inserção e restaurada em seguida.

Veja `ARQUITETURA.md` (na pasta raiz do projeto) para a análise técnica completa.
