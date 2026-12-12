using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace QuickReply.Views;

/// <summary>Botão flutuante "⚡" que aparece perto do campo de texto enquanto o usuário digita.</summary>
public partial class FloatingButtonWindow : Window
{
    public event Action? Clicado;

    public FloatingButtonWindow()
    {
        InitializeComponent();
    }

    public void ShowAt(Services.FocusedFieldInfo field)
    {
        var workArea = SystemParameters.WorkArea;
        var anchor = field.AnchorPoint ?? new Point(field.ScreenRect.Left + 8, field.ScreenRect.Bottom);

        // Botão perto do caret; se não couber abaixo, coloca acima do caret.
        Left = Math.Max(workArea.Left, Math.Min(anchor.X + 6, workArea.Right - 40));
        Top = anchor.Y + 6;
        if (Top + 40 > workArea.Bottom) Top = anchor.Y - 40;
        Top = Math.Max(workArea.Top, Top);

        if (!IsVisible) Show();
        // Não rouba o foco do campo de texto.
        var helper = new WindowInteropHelper(this);
        var ex = GetWindowLong(helper.Handle, GWL_EXSTYLE);
        SetWindowLong(helper.Handle, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE);
    }

    public void HideFab() { if (IsVisible) Hide(); }

    private void Bd_Click(object sender, MouseButtonEventArgs e) => Clicado?.Invoke();

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
