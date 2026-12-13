# 📋 Changelog — QuickReply

Todas as mudanças notáveis do projeto estão documentadas aqui.
Segue o formato [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e [Versionamento Semântico](https://semver.org/lang/pt-BR/).

## [1.0.3] - 2026-12-13

### ✨ Adicionado
- **Palavras-chave automáticas**: se o campo de palavras-chave ficar em branco ao salvar o template, o app gera as palavras a partir do próprio conteúdo (frequência, ignorando stopwords do português, mínimo de 4 caracteres, top 8). Se o conteúdo for curto, complementa com o nome. Dá para editar depois normalmente.

## [1.0.2] - 2026-12-13

### ✨ Adicionado
- **Opção "Iniciar com o Windows" no menu do tray** (botão direito no ⚡): item com flag ✅ que pode ser marcado/desmarcado pelo usuário. Ao desmarcar, a chave `HKCU\...\Run` é removida na hora; ao marcar, é recriada. A escolha fica salva em `settings.json` e é reaplicada a cada início. Antes o app sempre se registrava automaticamente.

## [1.0.1] - 2026-12-11

### 🐛 Corrigido
- **Atalho não é mais substituído dentro das janelas do próprio app**: antes, ao clicar no campo de atalho no editor de templates (ex.: `/ola`), o QuickReply considerava que o atalho havia sido digitado no campo e reescrevia o texto na hora. Agora o botão flutuante ⚡, o popup (Ctrl / Ctrl+Shift+Space) e a expansão de atalhos são ignorados em todas as janelas do próprio QuickReply (gerenciador, editor, popup).

### ✨ Adicionado
- **Operações totalmente editáveis**: novo botão **"Operações..."** no gerenciador permite **criar, renomear e excluir** operações — antes fixas em Aptiv/Brasilseg. Renomear atualiza automaticamente os templates existentes e o filtro ativo do popup; excluir move os templates da operação para **"Geral"** (vale para todas). Os combos de filtro, "Mostrar no popup" e do editor de template passam a ser preenchidos dinamicamente pelas operações cadastradas.

## [1.0.0] - 2026-12-11

### ✨ Lançamento inicial
- Botão flutuante ⚡ automático perto do caret em qualquer campo de texto de outro app.
- Sugestões inteligentes locais (⭐) que combinam com o texto digitado.
- Atalhos personalizados (ex.: `/resolvido`) que expandem o template direto no campo.
- Navegação por teclado na popup: `↑/↓` escolhe, `→` insere, `Esc` fecha.
- Gerenciador de templates: criar, editar, duplicar, excluir, pesquisar, filtrar por operação, importar/exportar JSON.
- Detecção de conflito de atalhos na mesma operação.
- Bandeja do sistema + inicia com o Windows. Processamento 100% local.
