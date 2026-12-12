using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>Informações sobre o campo de texto atualmente focado.</summary>
public class FocusedFieldInfo
{
    public bool IsTextField { get; set; }
    public IntPtr Hwnd { get; set; }
    /// <summary>Retângulo do campo em coordenadas de tela.</summary>
    public Rect ScreenRect { get; set; }
    /// <summary>Ponto de ancoragem (caret) em coordenadas de tela — usado para posicionar o botão/popup perto de onde se digita.</summary>
    public Point? AnchorPoint { get; set; }
    public AutomationElement? Element { get; set; }
}

/// <summary>
/// Detecta o campo de texto focado. Camada principal: UI Automation global
/// (AutomationElement.FocusedElement), que enxerga o foco ENTRE PROCESSOS —
/// cobre Chrome, Edge, Discord/Electron etc. Fallback: hwnd foco + caret Win32.
/// </summary>
public static class TextFieldDetector
{
    /// <summary>Log de diagnóstico (arquivo debug.log) — ativado pelo App.</summary>
    public static Action<string>? Log;

    /// <summary>
    /// Critério de "é campo de texto editável":
    /// - ControlType.Edit (inputs, omnibox, RichEdit do Notepad, etc.), ou
    /// - ControlType.Document COM TextPattern e retângulo pequeno (editor rich web
    ///   como Discord/ProseMirror) — o documento inteiro da página é Document grande e fica de fora.
    /// ValuePattern sozinho NÃO vale (itens do Explorer e a página do Chrome também têm).
    /// </summary>
    private static bool IsEditableTextField(AutomationElement el)
    {
        var ct = el.Current.ControlType;
        // Edit = input/textarea normal; ComboBox = caixa de pesquisa com autocomplete (YouTube, Google, Twitter/X).
        if (ct == ControlType.Edit || ct == ControlType.ComboBox) return true;
        if (ct == ControlType.Document && el.TryGetCurrentPattern(TextPattern.Pattern, out _))
        {
            var r = el.Current.BoundingRectangle;
            double maxW = SystemParameters.VirtualScreenWidth * 0.6;
            double maxH = SystemParameters.VirtualScreenHeight * 0.5;
            return r.Width <= maxW && r.Height <= maxH && r.Width > 0 && r.Height > 0;
        }
        return false;
    }

    public static FocusedFieldInfo Detect()
    {
        var result = new FocusedFieldInfo();
        var hwndFg = Interop.GetForegroundWindow();
        if (hwndFg == IntPtr.Zero) return result;
        result.Hwnd = hwndFg;

        string procName = "?";
        try
        {
            var pid = 0u;
            Interop.GetWindowThreadProcessId(hwndFg, out pid);
            procName = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
        }
        catch { }

        // 1) UIA global: elemento focado real, mesmo em apps multiprocessos (Chrome/Electron).
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused != null)
            {
                result.Element = focused;
                if (focused.Current.NativeWindowHandle != 0)
                    result.Hwnd = (IntPtr)focused.Current.NativeWindowHandle;

                result.IsTextField = IsEditableTextField(focused);

                var br = focused.Current.BoundingRectangle;
                if (!br.IsEmpty)
                    result.ScreenRect = new Rect(br.X, br.Y, Math.Max(1, br.Width), Math.Max(1, br.Height));
            }
        }
        catch { /* continua para o fallback Win32 */ }

        // 2) Fallback Win32: hwnd do controle focado + retângulo do caret (Notepad, apps Win32 legados).
        var gti = new Interop.GUITHREADINFO { cbSize = Marshal.SizeOf<Interop.GUITHREADINFO>() };
        if (Interop.GetGUIThreadInfo(Interop.GetWindowThreadProcessId(hwndFg, out _), ref gti))
        {
            var hwndFocus = gti.hwndFocus != IntPtr.Zero ? gti.hwndFocus : hwndFg;
            if (result.Hwnd == hwndFg) result.Hwnd = hwndFocus;

            if (!result.IsTextField)
            {
                try
                {
                    var el = AutomationElement.FromHandle(hwndFocus);
                    if (el != null)
                    {
                        result.IsTextField = IsEditableTextField(el);
                        if (result.IsTextField) result.Element ??= el;
                        var br = el.Current.BoundingRectangle;
                        if (!br.IsEmpty)
                            result.ScreenRect = new Rect(br.X, br.Y, Math.Max(1, br.Width), Math.Max(1, br.Height));
                    }
                }
                catch { }
            }

            // Posicionamento pelo caret (coordenadas de tela).
            var caret = gti.rcCaret;
            if (caret.Right > caret.Left && caret.Bottom > caret.Top)
            {
                var p = new Interop.POINT { X = caret.Left, Y = caret.Bottom };
                if (Interop.ClientToScreen(hwndFg, ref p))
                {
                    var caretRect = new Rect(p.X, p.Y, Math.Max(1, caret.Right - caret.Left), Math.Max(1, caret.Bottom - caret.Top));
                    result.AnchorPoint = new Point(p.X, p.Y);
                    if (result.ScreenRect.IsEmpty || result.ScreenRect.Width > 800)
                        result.ScreenRect = caretRect;
                }
            }
        }

        // Se não temos caret Win32 (Chrome/Electron), tenta pegar o caret via UIA TextPattern.
        if (!result.AnchorPoint.HasValue && result.Element != null)
        {
            try
            {
                if (result.Element.TryGetCurrentPattern(TextPattern.Pattern, out var padrao) && padrao is TextPattern tp)
                {
                    var sel = tp.GetSelection();
                    if (sel.Length > 0)
                    {
                        var rects = sel[0].GetBoundingRectangles();
                        if (rects.Length > 0)
                            result.AnchorPoint = new Point(rects[0].X, rects[0].Y + rects[0].Height);
                    }
                }
            }
            catch { }
        }

        // Fallback final: canto inferior esquerdo do campo.
        if (!result.AnchorPoint.HasValue)
            result.AnchorPoint = new Point(result.ScreenRect.Left + 8, result.ScreenRect.Bottom);

        if (result.ScreenRect.IsEmpty)
            result.ScreenRect = new Rect(200, 200, 10, 10);

        try
        {
            var el = result.Element?.Current;
            var nome = el?.Name ?? "";
            if (nome.Length > 40) nome = nome.Substring(0, 40);
            Log?.Invoke($"[{procName}] IsTextField={result.IsTextField} CtrlTypeId={el?.ControlType.Id} Id={el?.AutomationId} Name={nome} Class={el?.ClassName} Rect={result.ScreenRect}");
        }
        catch { }

        return result;
    }
}
