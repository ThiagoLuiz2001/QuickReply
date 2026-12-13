namespace QuickReply.Models;

/// <summary>
/// Um template de resposta rápida cadastrado pelo usuário.
/// Operacao: "Aptiv", "Brasilseg" ou "Geral" (válido para as duas operações).
/// </summary>
public class Template
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nome { get; set; } = string.Empty;
    public string Conteudo { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Operacao { get; set; } = "Geral";
    public string PalavrasChave { get; set; } = string.Empty;
    /// <summary>Atalho opcional, ex.: "/resolvido". Vazio = sem atalho (template continua funcionando normal).</summary>
    public string Atalho { get; set; } = string.Empty;
}

/// <summary>Configurações persistidas em %AppData%\QuickReply\settings.json</summary>
public class AppSettings
{
    /// <summary>Atalho global para abrir o popup, ex.: "Ctrl+Shift+Space".</summary>
    public string Hotkey { get; set; } = "Ctrl+Shift+Space";

    /// <summary>Filtro de operação aplicado no popup: "Todas" ou uma das operações cadastradas.</summary>
    public string OperacaoAtual { get; set; } = "Todas";

    /// <summary>Operações cadastradas pelo usuário (editáveis no gerenciador).
    /// "Geral" é reservada e sempre entra junto com a operação filtrada; "Todas" mostra tudo.</summary>
    public List<string> Operacoes { get; set; } = new() { "Aptiv", "Brasilseg" };

    /// <summary>Se o app deve iniciar junto com o Windows (chave HKCU\...\Run). Escolhido pelo usuário no menu do tray.</summary>
    public bool IniciarComWindows { get; set; } = true;
}
