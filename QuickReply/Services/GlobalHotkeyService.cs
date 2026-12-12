using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>Registra um atalho global via RegisterHotKey. O WM_HOTKEY chega na janela oculta do app.</summary>
public class GlobalHotkeyService
{
    public const int HotkeyId = 0x9001;

    private readonly IntPtr _hwnd;
    public string CurrentHotkey { get; private set; } = "Ctrl+Shift+Space";

    public GlobalHotkeyService(IntPtr hwnd) { _hwnd = hwnd; }

    public bool Register(string hotkey)
    {
        Unregister();
        if (!TryParse(hotkey, out var mods, out var vk)) return false;
        var ok = Interop.RegisterHotKey(_hwnd, HotkeyId, mods | Interop.MOD_NOREPEAT, vk);
        if (ok) CurrentHotkey = hotkey;
        return ok;
    }

    public void Unregister() => Interop.UnregisterHotKey(_hwnd, HotkeyId);

    public static bool TryParse(string hotkey, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        var parts = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        foreach (var p in parts[..^1])
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= Interop.MOD_CONTROL; break;
                case "shift": mods |= Interop.MOD_SHIFT; break;
                case "alt": mods |= Interop.MOD_ALT; break;
                default: return false;
            }
        }
        vk = parts[^1].ToLowerInvariant() switch
        {
            "space" or "espaço" => Interop.VK_SPACE,
            "enter" or "return" => Interop.VK_RETURN,
            "esc" or "escape" => Interop.VK_ESCAPE,
            "tab" => 0x09,
            "f1" => 0x70, "f2" => 0x71, "f3" => 0x72, "f4" => 0x73,
            "f5" => 0x74, "f6" => 0x75, "f7" => 0x76, "f8" => 0x77,
            "f9" => 0x78, "f10" => 0x79, "f11" => 0x7A, "f12" => 0x7B,
            var c when c.Length == 1 && c[0] >= 'a' && c[0] <= 'z' => (uint)('A' + (c[0] - 'a')),
            var c when c.Length == 1 && c[0] >= '0' && c[0] <= '9' => (uint)c[0],
            _ => 0,
        };
        return vk != 0 && mods != 0;
    }
}
