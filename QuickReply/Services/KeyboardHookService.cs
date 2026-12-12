using System.Runtime.InteropServices;
using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>
/// Hook de teclado de baixo nível ativo apenas enquanto o popup está aberto,
/// permitindo navegar pelas sugestões (setas/enter/esc) sem roubar o foco do campo original.
/// </summary>
public class KeyboardHookService : IDisposable
{
    private IntPtr _hook = IntPtr.Zero;
    private Interop.LowLevelKeyboardProc? _proc;

    public event Action<uint, uint>? KeyPressed;   // (vkCode, scanCode)
    public event Action<uint, uint>? KeyReleased; // (vkCode, scanCode)

    public void Install()
    {
        if (_hook != IntPtr.Zero) return;
        _proc = HookCallback;
        _hook = Interop.SetWindowsHookEx(Interop.WH_KEYBOARD_LL, _proc,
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
        // NUNCA deixar exceção escapar do hook: isso quebra a cadeia de hooks e "trava" o teclado.
        try
        {
            if (nCode >= 0 && wParam == Interop.WM_KEYDOWN)
            {
                var kb = Marshal.PtrToStructure<Interop.KBDLLHOOKSTRUCT>(lParam);
                KeyPressed?.Invoke(kb.vkCode, kb.scanCode);
            }
            else if (nCode >= 0 && wParam == Interop.WM_KEYUP)
            {
                var kb = Marshal.PtrToStructure<Interop.KBDLLHOOKSTRUCT>(lParam);
                KeyReleased?.Invoke(kb.vkCode, kb.scanCode);
            }
        }
        catch { }
        return Interop.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();
}
