using System.Windows;
using System.Windows.Automation;
using QuickReply.Native;

namespace QuickReply.Services;

/// <summary>
/// Insere texto no campo focado. Ordem de tentativa:
/// 1) UIA ValuePattern.SetValue  2) área de transferência + Ctrl+V  3) digitação simulada.
/// Nunca envia a mensagem — apenas insere o texto no campo.
/// </summary>
public static class TextInserter
{
    public static bool Insert(AutomationElement? element, string text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        // 1) UIA ValuePattern
        if (element != null && element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern))
        {
            try
            {
                ((ValuePattern)pattern).SetValue(text);
                return true;
            }
            catch { /* cai para o próximo método */ }
        }

        // 2) Área de transferência + Ctrl+V (mais compatível com navegadores, Teams, Electron)
        try
        {
            var dispatcher = Application.Current?.Dispatcher;
            string? anterior = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            Clipboard.SetText(text);
            SendCtrlV();
            // Restaura a área de transferência original pouco depois.
            if (dispatcher != null)
            {
                _ = Task.Delay(400).ContinueWith(_ =>
                {
                    try
                    {
                        dispatcher.Invoke(() =>
                        {
                            if (anterior == null) Clipboard.Clear();
                            else Clipboard.SetText(anterior);
                        });
                    }
                    catch { }
                });
            }
            return true;
        }
        catch { /* cai para o próximo método */ }

        // 3) Digitação simulada tecla a tecla
        try { TypeText(text); return true; }
        catch { return false; }
    }

    /// <summary>
    /// Insere sobrescrevendo a seleção atual (usado na substituição de atalho):
    /// vai direto pro clipboard+Ctrl+V, porque ValuePattern.SetValue apagaria o campo inteiro.
    /// </summary>
    public static bool InsertOverSelection(AutomationElement? element, string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        try
        {
            var dispatcher = Application.Current?.Dispatcher;
            string? anterior = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            Clipboard.SetText(text);
            SendCtrlV();
            if (dispatcher != null)
            {
                _ = Task.Delay(400).ContinueWith(_ =>
                {
                    try
                    {
                        dispatcher.Invoke(() =>
                        {
                            if (anterior == null) Clipboard.Clear();
                            else Clipboard.SetText(anterior);
                        });
                    }
                    catch { }
                });
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Seleciona os últimos N caracteres antes do caret (Shift+Left × N) para poder substituir pelo conteúdo.</summary>
    public static void SelectLastChars(int n)
    {
        var inputs = new List<Interop.INPUT> { Key(Interop.VK_SHIFT, 0) };
        for (int i = 0; i < n; i++)
        {
            inputs.Add(Key(Interop.VK_LEFT, 0));
            inputs.Add(Key(Interop.VK_LEFT, Interop.KEYEVENTF_KEYUP));
        }
        inputs.Add(Key(Interop.VK_SHIFT, Interop.KEYEVENTF_KEYUP));
        Interop.SendInput((uint)inputs.Count, inputs.ToArray(), System.Runtime.InteropServices.Marshal.SizeOf<Interop.INPUT>());
    }

    /// <summary>Envia N backspaces (fallback para apagar o atalho digitado quando não há TextPattern).</summary>
    public static void SendBackspaces(int n)
    {
        var inputs = new List<Interop.INPUT>();
        for (int i = 0; i < n; i++)
        {
            inputs.Add(Key(Interop.VK_BACK, 0));
            inputs.Add(Key(Interop.VK_BACK, Interop.KEYEVENTF_KEYUP));
        }
        if (inputs.Count > 0)
            Interop.SendInput((uint)inputs.Count, inputs.ToArray(), System.Runtime.InteropServices.Marshal.SizeOf<Interop.INPUT>());
    }

    private static void SendCtrlV()
    {
        var inputs = new[]
        {
            Key(Interop.VK_CONTROL, 0),
            Key(Interop.VK_V, 0),
            Key(Interop.VK_V, Interop.KEYEVENTF_KEYUP),
            Key(Interop.VK_CONTROL, Interop.KEYEVENTF_KEYUP),
        };
        Interop.SendInput((uint)inputs.Length, inputs, System.Runtime.InteropServices.Marshal.SizeOf<Interop.INPUT>());
    }

    /// <summary>Digita o texto tecla a tecla (fallback quando colar não altera o campo).</summary>
    public static void TypeTextPublic(string text) => TypeText(text);

    private static void TypeText(string text)
    {
        var inputs = new List<Interop.INPUT>();
        foreach (var c in text)
        {
            uint vk = VkForChar(c);
            bool shift = char.IsUpper(c) || "!@#$%^&*()_+{}|:<>?~".IndexOf(c) >= 0;
            if (shift) inputs.Add(Key(Interop.VK_SHIFT, 0));
            inputs.Add(Key(vk, 0));
            inputs.Add(Key(vk, Interop.KEYEVENTF_KEYUP));
            if (shift) inputs.Add(Key(Interop.VK_SHIFT, Interop.KEYEVENTF_KEYUP));
        }
        Interop.SendInput((uint)inputs.Count, inputs.ToArray(), System.Runtime.InteropServices.Marshal.SizeOf<Interop.INPUT>());
    }

    private static uint VkForChar(char c)
    {
        if (c >= 'a' && c <= 'z') return (uint)('A' + (c - 'a'));
        if (c >= 'A' && c <= 'Z') return (uint)c;
        if (c >= '0' && c <= '9') return (uint)c;
        return c switch
        {
            ' ' => Interop.VK_SPACE,
            '\n' or '\r' => Interop.VK_RETURN,
            '\t' => 0x09,
            '.' or ',' => (uint)c,
            '-' => 0xBD, '_' => 0xBD, ';' => 0xBA, ':' => 0xBA,
            '/' => 0xBF, '\\' => 0xDC, '[' => 0xDB, ']' => 0xDD,
            '=' => 0xBB, '`' => 0xC0, '\'' => 0xDE,
            _ => (uint)c,
        };
    }

    private static Interop.INPUT Key(uint vk, uint flags) => new()
    {
        type = Interop.INPUT_KEYBOARD,
        ki = new Interop.KEYBDINPUT { wVk = (ushort)vk, dwFlags = flags }
    };
}
