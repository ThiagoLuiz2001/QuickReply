using System.Drawing;
using System.Runtime.InteropServices;
using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>
/// Ícone na bandeja do sistema via Shell_NotifyIcon (sem dependência externa).
/// O menu de contexto é um menu Win32 (CreatePopupMenu/TrackPopupMenu).
/// </summary>
public class TrayIconService : IDisposable
{
    public const uint CmdAbrir = 1001;
    public const uint CmdSair = 1002;
    public const uint CmdIniciarComWindows = 1003;

    private readonly IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _added;

    /// <summary>Estado atual da opção "Iniciar com o Windows" — reflete a flag no menu (MF_CHECKED).</summary>
    public bool IniciarComWindowsMarcado { get; set; } = true;

    public event Action? AbrirGerenciador;
    public event Action? SairSolicitado;
    public event Action? IniciarComWindowsSolicitado;

    public TrayIconService(IntPtr hwnd) { _hwnd = hwnd; }

    public void Add()
    {
        // Ícone simples gerado em tempo de execução (sem arquivo .ico externo no tray).
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(0x1F, 0x6F, 0xEB));
            using var pen = new Pen(Color.White, 3);
            g.DrawLine(pen, 6, 10, 6, 22);
            g.DrawLine(pen, 6, 10, 26, 10);
            g.DrawLine(pen, 6, 16, 20, 16);
        }
        _hIcon = bmp.GetHicon();

        var data = new Interop.NOTIFYICONDATAW
        {
            cbSize = Marshal.SizeOf<Interop.NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = Interop.NIF_MESSAGE | Interop.NIF_ICON | Interop.NIF_TIP,
            uCallbackMessage = Interop.WM_TRAYICON,
            hIcon = _hIcon,
            szTip = "QuickReply — assistente de respostas rápidas",
        };
        _added = Interop.Shell_NotifyIconW(Interop.NIM_ADD, ref data);
    }

    public void ShowContextMenu()
    {
        var menu = Interop.CreatePopupMenu();
        Interop.AppendMenuW(menu, Interop.MF_STRING, CmdAbrir, "Abrir gerenciador de templates");
        var flagIniciar = Interop.MF_STRING | (IniciarComWindowsMarcado ? Interop.MF_CHECKED : 0);
        Interop.AppendMenuW(menu, flagIniciar, CmdIniciarComWindows, "Iniciar com o Windows");
        Interop.AppendMenuW(menu, Interop.MF_SEPARATOR, 0, "");
        Interop.AppendMenuW(menu, Interop.MF_STRING, CmdSair, "Sair");
        Interop.GetCursorPos(out var p);
        Interop.SetForegroundWindow(_hwnd);
        var cmd = Interop.TrackPopupMenu(menu, Interop.TPM_LEFTALIGN | Interop.TPM_BOTTOMALIGN | Interop.TPM_RETURNCMD | Interop.TPM_NONOTIFY,
            p.X, p.Y, 0, _hwnd, IntPtr.Zero);
        Interop.DestroyMenu(menu);
        HandleCommand(cmd);
    }

    public void HandleCommand(uint cmd)
    {
        if (cmd == CmdAbrir) AbrirGerenciador?.Invoke();
        else if (cmd == CmdSair) SairSolicitado?.Invoke();
        else if (cmd == CmdIniciarComWindows) IniciarComWindowsSolicitado?.Invoke();
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = new Interop.NOTIFYICONDATAW { cbSize = Marshal.SizeOf<Interop.NOTIFYICONDATAW>(), hWnd = _hwnd, uID = 1 };
            Interop.Shell_NotifyIconW(Interop.NIM_DELETE, ref data);
        }
        if (_hIcon != IntPtr.Zero) Interop.DestroyIcon(_hIcon);
    }
}
