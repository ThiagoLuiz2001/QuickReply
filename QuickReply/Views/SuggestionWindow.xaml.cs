using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using QuickReply.Models;
using QuickReply.Native;
using QuickReply.Services;

namespace QuickReply.Views;

/// <summary>
/// Popup flutuante de sugestões. Não rouba o foco do campo original (ShowActivated=false
/// + WS_EX_NOACTIVATE); a navegação por teclado é feita via hook global enquanto aberto.
/// </summary>
public partial class SuggestionWindow : Window
{
    /// <summary>Item da lista com flag de destaque (⭐ = melhor sugestão para o texto digitado).</summary>
    public class SugestaoVm
    {
        public Template T { get; }
        public bool Destaque { get; }
        public string Nome => (Destaque ? "⭐ " : "") + T.Nome;
        public string Conteudo => T.Conteudo;
        public SugestaoVm(Template t, bool destaque) { T = t; Destaque = destaque; }
    }

    private readonly List<SugestaoVm> _itens;
    private readonly KeyboardHookService _hook = new();
    private readonly System.Windows.Threading.DispatcherTimer _timer;
    private IntPtr _openedForeground;

    public event Action<Template>? TemplateSelecionado;

    public SuggestionWindow(List<Template> itens, FocusedFieldInfo field, string textoDigitado = "")
    {
        InitializeComponent();
        bool temTexto = !string.IsNullOrWhiteSpace(textoDigitado);
        _itens = itens.Select((t, i) => new SugestaoVm(t, temTexto && i == 0)).ToList();
        Lista.ItemsSource = _itens;
        if (_itens.Count > 0) Lista.SelectedIndex = 0;

        _hook.KeyPressed += OnGlobalKey;

        // Fecha se a janela em primeiro plano mudar (campo perdeu o foco).
        _openedForeground = Interop.GetForegroundWindow();
        _timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _timer.Tick += (_, _) =>
        {
            var fg = Interop.GetForegroundWindow();
            if (fg != _openedForeground && fg != new WindowInteropHelper(this).Handle)
                ClosePopup();
        };
    }

    public void ShowAt(Services.FocusedFieldInfo field)
    {
        // Posiciona perto do caret, abaixo dele; se não couber, acima do campo.
        var workArea = SystemParameters.WorkArea;
        var anchor = field.AnchorPoint ?? new Point(field.ScreenRect.Left, field.ScreenRect.Bottom);

        Left = Math.Max(workArea.Left, Math.Min(anchor.X, workArea.Right - 320));
        Top = anchor.Y + 6;
        if (Top + 320 > workArea.Bottom) Top = Math.Max(workArea.Top, field.ScreenRect.Top - 320 - 4);

        Show();
        // Garante WS_EX_NOACTIVATE: abrir a janela não tira o foco do campo de texto.
        var helper = new WindowInteropHelper(this);
        var ex = (int)GetWindowLong(helper.Handle, GWL_EXSTYLE);
        SetWindowLong(helper.Handle, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE);

        _hook.Install();
        _timer.Start();
    }

    private void OnGlobalKey(uint vk, uint scanCode)
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
            switch (vk)
            {
                case Interop.VK_ESCAPE:
                    ClosePopup();
                    break;
                case Interop.VK_UP:
                    if (Lista.SelectedIndex > 0) Lista.SelectedIndex--;
                    Lista.ScrollIntoView(Lista.SelectedItem);
                    break;
                case Interop.VK_DOWN:
                    if (Lista.SelectedIndex < _itens.Count - 1) Lista.SelectedIndex++;
                    Lista.ScrollIntoView(Lista.SelectedItem);
                    break;
                case Interop.VK_RIGHT: // Enter fica livre para o app (enviar msg / quebra de linha)
                    SelecionarAtual();
                    break;
            }
            });
        }
        catch { }
    }

    private void SelecionarAtual()
    {
        if (Lista.SelectedItem is SugestaoVm vm)
        {
            TemplateSelecionado?.Invoke(vm.T);
            ClosePopup();
        }
    }

    public void ClosePopup()
    {
        _timer.Stop();
        _hook.Uninstall();
        if (IsVisible) Close();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        SelecionarAtual();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _hook.Dispose();
        base.OnClosed(e);
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
