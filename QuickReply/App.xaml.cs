using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using QuickReply.Models;
using QuickReply.Native;
using QuickReply.Services;
using QuickReply.Views;

namespace QuickReply;

public partial class App : Application
{
    private const string MutexName = "QuickReply.SingleInstance.Mutex";

    /// <summary>Verdadeiro durante o encerramento deliberado (Sair no tray) — nesse caso as janelas podem fechar de verdade.</summary>
    public static bool IsShuttingDown;

    private System.Threading.Mutex? _mutex;
    private HwndSource? _messageWindow;
    private GlobalHotkeyService? _hotkey;
    private TrayIconService? _tray;
    private TemplateService? _templates;
    private AppSettings _settings = new();

    private KeyboardHookService? _typingHook;          // hook permanente: detecta digitação
    private MouseHookService? _mouseHook;              // hook permanente: detecta cliques (foco mudou)
    private System.Windows.Threading.DispatcherTimer? _debounce;
    private System.Windows.Threading.DispatcherTimer? _verificacao; // segurança: esconde o botão se o foco saiu do campo
    private FloatingButtonWindow? _fab;
    private SuggestionWindow? _popup;
    private System.Windows.Threading.DispatcherTimer? _atalhoTimer; // debounce pra ler o campo e procurar atalho
    private bool _suprimirAtalho; // evita re-disparar logo após substituir
    private FocusedFieldInfo _lastField = new();

    public TemplateService Templates => _templates!;
    public AppSettings Settings => _settings;

    private string SettingsFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickReply", "settings.json");

    private bool PopupAberto => _popup != null && _popup.IsVisible;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        _mutex = new System.Threading.Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("O QuickReply já está em execução.", "QuickReply", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        LoadSettings();
        _templates = new TemplateService();
        _templates.Load();

        // Janela oculta que recebe WM_HOTKEY e os callbacks do tray.
        var ps = new HwndSourceParameters("QuickReplyMessageWindow")
        {
            Width = 1, Height = 1, PositionX = -100, PositionY = -100,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP invisível
        };
        _messageWindow = new HwndSource(ps);
        _messageWindow.AddHook(MessageHook);

        _hotkey = new GlobalHotkeyService(_messageWindow.Handle);
        _hotkey.Register(_settings.Hotkey);

        _tray = new TrayIconService(_messageWindow.Handle);
        _tray.AbrirGerenciador += AbrirGerenciador;
        _tray.SairSolicitado += Sair;
        _tray.IniciarComWindowsSolicitado += AlternarIniciarComWindows;
        _tray.IniciarComWindowsMarcado = _settings.IniciarComWindows;
        _tray.Add();

        // Botão flutuante "⚡"
        _fab = new FloatingButtonWindow();
        _fab.Clicado += () => Dispatcher.Invoke(AbrirSugestoes);

        // Hook de teclado permanente: toda tecla digitada reinicia o timer de detecção.
        _typingHook = new KeyboardHookService();
        _typingHook.KeyPressed += OnTypingKey;
        _typingHook.KeyReleased += OnTypingKeyReleased;
        _typingHook.Install();

        // Hook de mouse: clicar em outro lugar também reavalia o campo (botão aparece/some na hora do clique).
        _mouseHook = new MouseHookService();
        _mouseHook.BotaoEsquerdoPressionado += () =>
            Dispatcher.BeginInvoke(() => { _debounce?.Stop(); _debounce?.Start(); });
        _mouseHook.Install();

        _debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _debounce.Tick += (_, _) => DetectarCampoEAtualizarFab();

        // Verificação de atalho: 150ms após parar de digitar, lê o texto real do campo e procura atalho no fim.
        _atalhoTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _atalhoTimer.Tick += (_, _) => VerificarAtalhoNoCampo();

        // Log de diagnóstico em %AppData%\QuickReply\debug.log (cada detecção registra app + tipo de controle).
        var logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickReply");
        Directory.CreateDirectory(logDir);
        var logFile = Path.Combine(logDir, "debug.log");
        TextFieldDetector.Log = msg =>
        {
            try { File.AppendAllText(logFile, $"{DateTime.Now:HH:mm:ss.fff} {msg}{Environment.NewLine}"); } catch { }
        };

        // Checagem periódica de segurança: se o foco saiu do campo (trocou de janela, clicou fora etc.), esconde o ⚡.
        _verificacao = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _verificacao.Tick += (_, _) => DetectarCampoEAtualizarFab();
        _verificacao.Start();

        // Aplica a escolha do usuário: inicia com o Windows (HKCU Run — por usuário, sem admin) ou não.
        AplicarIniciarComWindows(_settings.IniciarComWindows);
    }

    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Alterna a opção "Iniciar com o Windows" do menu do tray: salva a escolha e ajusta a chave Run na hora.</summary>
    private void AlternarIniciarComWindows()
    {
        IniciarComWindows = !_settings.IniciarComWindows;
        _tray!.IniciarComWindowsMarcado = _settings.IniciarComWindows;
    }

    /// <summary>Estado da opção "Iniciar com o Windows" (menu do tray). Ao mudar, persiste e aplica/remover a chave Run.</summary>
    public bool IniciarComWindows
    {
        get => _settings.IniciarComWindows;
        set
        {
            _settings.IniciarComWindows = value;
            SaveSettings();
            AplicarIniciarComWindows(value);
        }
    }

    private static void AplicarIniciarComWindows(bool ativo)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return;
            if (ativo) key.SetValue("QuickReply", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("QuickReply", throwOnMissingValue: false);
        }
        catch { }
    }

    private static readonly uint[] TeclasModificadoras = { Interop.VK_SHIFT, 0x12 /*ALT*/, 0x5B, 0x5C /*WIN*/ };

    private bool _ctrlBaixo;
    private bool _ctrlUsadoEmComando;

    // Teclados físicos reportam Ctrl como VK_LCONTROL (0xA2) / VK_RCONTROL (0xA3); 0x11 só aparece em alguns contextos.
    private static bool IsCtrl(uint vk) => vk == Interop.VK_CONTROL || vk == Interop.VK_LCONTROL || vk == Interop.VK_RCONTROL;

    private void OnTypingKey(uint vk, uint scanCode)
    {
        // Ctrl sozinho abre a janela de sugestões.
        if (IsCtrl(vk))
        {
            _ctrlBaixo = true;
            _ctrlUsadoEmComando = false;
            return;
        }
        if (_ctrlBaixo) { _ctrlUsadoEmComando = true; return; } // Ctrl+C, Ctrl+V etc. não abrem a janela

        // Enquanto o popup estiver aberto, não rastreamos atalho.
        if (PopupAberto) return;
        if (TeclasModificadoras.Contains(vk)) return;

        Dispatcher.BeginInvoke(() =>
        {
            _debounce?.Stop();
            _debounce?.Start();
            _atalhoTimer?.Stop();
            _atalhoTimer?.Start(); // 150ms depois de parar de digitar, verifica atalho no texto do campo
        });
    }

    /// <summary>
    /// Lê o texto REAL do campo focado e, se terminar com um atalho cadastrado, substitui na hora.
    /// (Imune a layout de teclado/numlock — não depende de códigos de tecla.)
    /// </summary>
    private void VerificarAtalhoNoCampo()
    {
        if (PopupAberto || IsShuttingDown) return;
        // Nunca substitui texto dentro das janelas do próprio app (ex.: campo de atalho no editor de templates).
        if (JanelaPropria(Interop.GetForegroundWindow())) return;
        var campo = TextFieldDetector.Detect();
        if (!campo.IsTextField) return;
        _lastField = campo;

        var texto = TextFieldReader.GetText(campo.Element);
        if (string.IsNullOrWhiteSpace(texto)) return;
        TextFieldDetector.Log?.Invoke($"[AtalhoCheck] textoLen={texto.Length}");

        var match = _templates!.FindShortcutMatch(_settings.OperacaoAtual, texto);
        if (match != null && !_suprimirAtalho)
        {
            _suprimirAtalho = true; // só reseta quando o campo não terminar mais com o atalho (evita loop)
            var atalho = TemplateService.NormalizeAtalho(match.Atalho);
            TextFieldDetector.Log?.Invoke($"[Atalho] reconhecido no campo: {atalho} -> {match.Nome} (substituindo agora)");
            SubstituirAtalho(match, atalho);
        }
        else if (match == null)
        {
            _suprimirAtalho = false;
        }
    }

    /// <summary>
    /// Substitui o atalho pelo conteúdo do template. Estratégia principal: UIA ValuePattern —
    /// calcula o texto novo inteiro (campo atual sem o atalho no fim + conteúdo) e manda SetValue,
    /// que funciona direto no campo sem depender de teclas sintéticas.
    /// Fallbacks: selecionar atalho + colar; depois selecionar + digitar.
    /// </summary>
    private void SubstituirAtalho(Models.Template t, string atalho)
    {
        var campo = _lastField;
        var textoAtual = TextFieldReader.GetText(campo.Element);
        bool ok = false;
        string metodo = "";

        // 1) UIA ValuePattern.SetValue com o texto novo calculado
        if (campo.Element != null && !string.IsNullOrEmpty(textoAtual) &&
            textoAtual.EndsWith(atalho, StringComparison.OrdinalIgnoreCase) &&
            campo.Element.TryGetCurrentPattern(ValuePattern.Pattern, out var vp) && vp is ValuePattern pattern)
        {
            try
            {
                var novoTexto = textoAtual.Substring(0, textoAtual.Length - atalho.Length) + t.Conteudo;
                pattern.SetValue(novoTexto);
                ok = true;
                metodo = "ValuePattern";
            }
            catch { }
        }

        // 2) Fallback: seleciona o atalho (Shift+←) e cola por cima
        if (!ok)
        {
            TextInserter.SelectLastChars(atalho.Length);
            ok = TextInserter.InsertOverSelection(campo.Element, t.Conteudo);
            metodo = "colar";
        }

        TextFieldDetector.Log?.Invoke($"[Atalho] substituído: {atalho} -> {t.Nome} via={metodo} ok={ok}");

        // Verificação: 500ms depois, relê o campo. Se ainda termina com o atalho, tenta digitar direto.
        _ = Task.Delay(500).ContinueWith(_ => Dispatcher.Invoke(() =>
        {
            try
            {
                var agora = TextFieldDetector.Detect();
                var novoTexto = TextFieldReader.GetText(agora.Element);
                TextFieldDetector.Log?.Invoke($"[Atalho] depois da troca: len={novoTexto?.Length ?? -1}");
                if (!string.IsNullOrEmpty(novoTexto) && novoTexto.EndsWith(atalho, StringComparison.OrdinalIgnoreCase))
                {
                    TextFieldDetector.Log?.Invoke("[Atalho] texto não mudou; fallback digitando");
                    TextInserter.SelectLastChars(atalho.Length);
                    TextInserter.TypeTextPublic(t.Conteudo);
                }
            }
            catch { }
        }));
    }

    private void OnTypingKeyReleased(uint vk, uint scanCode)
    {
        if (!IsCtrl(vk)) return;
        var soCtrl = _ctrlBaixo && !_ctrlUsadoEmComando;
        _ctrlBaixo = false;
        _ctrlUsadoEmComando = false;
        if (!soCtrl || PopupAberto) return;

        // Re-detecta na hora: abre se estiver num campo de texto (não depende do estado do botão).
        var campo = TextFieldDetector.Detect();
        TextFieldDetector.Log?.Invoke($"[Ctrl] fabVisivel={_fab?.IsVisible} IsTextField={campo.IsTextField} -> {(campo.IsTextField ? "ABRINDO" : "ignorado")}");
        if (campo.IsTextField && !JanelaPropria(Interop.GetForegroundWindow())) Dispatcher.BeginInvoke(AbrirSugestoes);
    }

    private void DetectarCampoEAtualizarFab()
    {
        if (PopupAberto || IsShuttingDown) return;
        _lastField = TextFieldDetector.Detect();
        bool janelaPropria = JanelaPropria(Interop.GetForegroundWindow());
        if (_lastField.IsTextField && !janelaPropria)
            _fab?.ShowAt(_lastField);
        else
            _fab?.HideFab();
    }

    /// <summary>Verdadeiro se a janela em foco pertence ao próprio QuickReply (gerenciador, editor, popup, botão ⚡).
    /// Nessas janelas nunca mostramos o ⚡, não abrimos o popup e não expandimos atalhos.</summary>
    private bool JanelaPropria(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (hwnd == _fabHandle()) return true;
        return Windows.OfType<Window>().Any(w => w.IsVisible && new WindowInteropHelper(w).Handle == hwnd);
    }

    private IntPtr _fabHandle() => _fab != null ? new WindowInteropHelper(_fab).Handle : IntPtr.Zero;

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile))
                _settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile)) ?? new AppSettings();
        }
        catch { _settings = new AppSettings(); }

        // Sanitiza operações: remove vazias, reservadas e duplicadas; garante lista não vazia.
        _settings.Operacoes = (_settings.Operacoes ?? new List<string>())
            .Where(o => !string.IsNullOrWhiteSpace(o) && o.Trim() != "Todas" && o.Trim() != "Geral")
            .Select(o => o.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (_settings.Operacoes.Count == 0)
            _settings.Operacoes = new List<string> { "Aptiv", "Brasilseg" };

        // Se a operação atual foi excluída, volta para "Todas".
        if (_settings.OperacaoAtual != "Todas" && !_settings.Operacoes.Contains(_settings.OperacaoAtual))
            _settings.OperacaoAtual = "Todas";
    }

    public void SaveSettings()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsFile)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private IntPtr MessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case Interop.WM_HOTKEY:
                Dispatcher.Invoke(TogglePopup);
                handled = true;
                break;
            case Interop.WM_TRAYICON:
                var ev = (int)(lParam.ToInt64() & 0xFFFF);
                if (ev == Interop.WM_RBUTTONUP) _tray?.ShowContextMenu();
                else if (ev == Interop.WM_LBUTTONDBLCLK) AbrirGerenciador();
                handled = true;
                break;
        }
        return IntPtr.Zero;
    }

    private void TogglePopup()
    {
        if (PopupAberto) { _popup?.ClosePopup(); return; }
        AbrirSugestoes();
    }

    private void AbrirSugestoes()
    {
        if (PopupAberto) { _popup?.ClosePopup(); return; }
        _lastField = TextFieldDetector.Detect();
        // Lê o que já foi digitado no campo (só o tamanho vai pro log — o conteúdo nunca é registrado).
        var textoDigitado = TextFieldReader.GetText(_lastField.Element);
        TextFieldDetector.Log?.Invoke($"[LerTexto] tamanho={textoDigitado.Length}");

        var itens = _templates!.Query(_settings.OperacaoAtual, null).ToList();
        if (itens.Count == 0)
        {
            AbrirGerenciador();
            return;
        }
        itens = TemplateService.RankByRelevance(itens, textoDigitado);
        _fab?.HideFab();
        _popup = new SuggestionWindow(itens, _lastField, textoDigitado);
        _popup.TemplateSelecionado += t =>
        {
            TextFieldDetector.Log?.Invoke($"[Inserir] template=\"{t.Nome}\" via popup");
            TextInserter.Insert(_lastField.Element, t.Conteudo);
        };
        _popup.Closed += (_, _) => _debounce?.Start(); // volta a mostrar o ⚡ ao fechar
        _popup.ShowAt(_lastField);
    }

    private void AbrirGerenciador()
    {
        var existing = Windows.OfType<MainWindow>().FirstOrDefault();
        if (existing != null)
        {
            existing.Show();
            existing.Activate();
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            return;
        }
        var w = new MainWindow();
        w.Show();
    }

    private void Sair()
    {
        IsShuttingDown = true;
        Shutdown();
    }

    private void OnExit(object sender, ExitEventArgs e)
    {
        _typingHook?.Dispose();
        _mouseHook?.Dispose();
        _hotkey?.Unregister();
        _tray?.Dispose();
        _messageWindow?.RemoveHook(MessageHook);
        _messageWindow?.Dispose();
        _mutex?.Dispose();
    }
}
