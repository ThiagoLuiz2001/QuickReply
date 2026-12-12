using System.Windows;
using System.Windows.Input;
using QuickReply.Services;

namespace QuickReply.Views;

/// <summary>
/// Janela de confirmação do atalho: nada é substituído sem confirmação explícita.
/// Enter/→ confirma, Esc cancela.
/// </summary>
public partial class ShortcutConfirmWindow : Window
{
    public event Action? Confirmado;

    public ShortcutConfirmWindow(string atalho, string nomeTemplate)
    {
        InitializeComponent();
        TxtPergunta.Text = $"⚡ Substituir \"{atalho}\" pelo template \"{nomeTemplate}\"?";
    }

    public void ShowAt(FocusedFieldInfo field)
    {
        var workArea = SystemParameters.WorkArea;
        var anchor = field.AnchorPoint ?? new Point(field.ScreenRect.Left, field.ScreenRect.Bottom);
        Left = Math.Max(workArea.Left, Math.Min(anchor.X, workArea.Right - 340));
        Top = anchor.Y + 6;
        if (Top + 120 > workArea.Bottom) Top = Math.Max(workArea.Top, anchor.Y - 130);
        Show();
        Activate();
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Return || e.Key == Key.Right)
        {
            Confirmado?.Invoke();
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}
