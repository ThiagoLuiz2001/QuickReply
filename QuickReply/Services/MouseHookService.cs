using System.Runtime.InteropServices;
using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>Hook de mouse de baixo nível: avisa quando o usuário clica (botão esquerdo) em qualquer app.</summary>
public class MouseHookService : IDisposable
{
    private IntPtr _hook = IntPtr.Zero;
    private Interop.LowLevelKeyboardProc? _proc;

    public event Action? BotaoEsquerdoPressionado;

    public void Install()
    {
        if (_hook != IntPtr.Zero) return;
        _proc = HookCallback;
        _hook = Interop.SetWindowsHookEx(Interop.WH_MOUSE_LL, _proc,
            Interop.GetModuleHandle(null), 0);
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero)
        {
            Interop.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // NUNCA deixar exceção escapar do hook (pode travar a cadeia de input).
        try
        {
            if (nCode >= 0 && wParam == Interop.WM_LBUTTONDOWN)
                BotaoEsquerdoPressionado?.Invoke();
        }
        catch { }
        return Interop.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();
}
