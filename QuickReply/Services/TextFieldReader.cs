using System.Windows.Automation;

namespace QuickReply.Services;

/// <summary>
/// Lê o texto atual do campo focado via UI Automation (TextPattern/ValuePattern).
/// Usado só para ranquear sugestões localmente — o conteúdo nunca é salvo nem enviado.
/// </summary>
public static class TextFieldReader
{
    public static string GetText(AutomationElement? element)
    {
        if (element == null) return string.Empty;
        try
        {
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out var tp) && tp is TextPattern pattern)
                return pattern.DocumentRange.GetText(2000) ?? string.Empty; // limite de 2000 chars
        }
        catch { }
        try
        {
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var vp) && vp is ValuePattern value)
                return value.Current.Value ?? string.Empty;
        }
        catch { }
        return string.Empty;
    }
}
