using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuickReply.Models;

namespace QuickReply.Services;

/// <summary>
/// Persistência local dos templates em %AppData%\QuickReply\templates.json.
/// Nenhum dado sai da máquina.
/// </summary>
public class TemplateService
{
    private readonly string _dir;
    private readonly string _file;
    private List<Template> _templates = new();

    public IReadOnlyList<Template> Templates => _templates;

    public TemplateService()
    {
        _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickReply");
        _file = Path.Combine(_dir, "templates.json");
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_file))
            {
                var json = File.ReadAllText(_file);
                _templates = JsonSerializer.Deserialize<List<Template>>(json) ?? new List<Template>();
            }
            else
            {
                SeedExamples();
                Save();
            }
        }
        catch
        {
            _templates = new List<Template>();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(_dir);
        var json = JsonSerializer.Serialize(_templates, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_file, json);
    }

    public void Add(Template t) { _templates.Add(t); Save(); }
    public void Update(Template t)
    {
        var i = _templates.FindIndex(x => x.Id == t.Id);
        if (i >= 0) { _templates[i] = t; Save(); }
    }
    public void Remove(string id)
    {
        _templates.RemoveAll(x => x.Id == id);
        Save();
    }
    public Template Duplicate(string id)
    {
        var original = _templates.First(x => x.Id == id);
        var copy = new Template
        {
            Nome = original.Nome + " (cópia)",
            Conteudo = original.Conteudo,
            Categoria = original.Categoria,
            Operacao = original.Operacao,
            PalavrasChave = original.PalavrasChave,
        };
        Add(copy);
        return copy;
    }

    /// <summary>Filtra por operação atual ("Todas" não filtra; "Geral" sempre entra junto) e por texto de pesquisa.</summary>
    public IEnumerable<Template> Query(string operacaoAtual, string? search)
    {
        IEnumerable<Template> q = _templates;
        if (!string.IsNullOrWhiteSpace(operacaoAtual) && operacaoAtual != "Todas")
            q = q.Where(t => t.Operacao == operacaoAtual || t.Operacao == "Geral");
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            q = q.Where(t =>
                t.Nome.ToLowerInvariant().Contains(s) ||
                t.Categoria.ToLowerInvariant().Contains(s) ||
                t.PalavrasChave.ToLowerInvariant().Contains(s) ||
                t.Atalho.ToLowerInvariant().Contains(s) ||
                t.Conteudo.ToLowerInvariant().Contains(s));
        }
        return q.OrderBy(t => t.Operacao).ThenBy(t => t.Nome).ToList();
    }

    /// <summary>Pontua um template contra o texto digitado (palavras-chave valem mais que palavras do nome).</summary>
    public static int Score(Template t, string texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return 0;
        var tl = texto.ToLowerInvariant();
        int score = 0;
        foreach (var p in t.PalavrasChave.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pl = p.ToLowerInvariant();
            if (pl.Length < 3) continue;
            int idx = 0, count = 0;
            while ((idx = tl.IndexOf(pl, idx, StringComparison.Ordinal)) >= 0) { count++; idx += pl.Length; }
            score += count * 10;
        }
        foreach (var w in t.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var wl = w.ToLowerInvariant();
            if (wl.Length >= 4 && tl.Contains(wl, StringComparison.Ordinal)) score += 5;
        }
        return score;
    }

    /// <summary>Ordena os templates pelo melhor match com o texto digitado. Sem texto, mantém a ordem normal.</summary>
    public static List<Template> RankByRelevance(IEnumerable<Template> itens, string textoDigitado)
    {
        var lista = itens.ToList();
        if (string.IsNullOrWhiteSpace(textoDigitado)) return lista;
        return lista
            .Select(t => (t, s: Score(t, textoDigitado)))
            .OrderByDescending(x => x.s)
            .ThenBy(x => x.t.Nome)
            .Select(x => x.t)
            .ToList();
    }

    public static string NormalizeAtalho(string? a) => a?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Stopwords comuns do português — ignoradas na geração automática de palavras-chave.</summary>
    private static readonly HashSet<string> StopwordsPt = new(StringComparer.Ordinal)
    {
        "o","a","os","as","um","uma","uns","umas","de","da","do","das","dos","em","no","na","nos","nas",
        "por","para","com","sem","sob","sobre","entre","ate","desde","que","se","como","quando","onde",
        "porque","pois","mas","ou","e","nem","ja","ainda","tambem","nao","voce","seu","sua","seus","suas",
        "ele","ela","eles","elas","eu","me","te","lhe","lhes","este","esta","estes","estas","esse","essa",
        "esses","essas","aquele","aquela","aqueles","aquilas","aquilo","isto","isso","aqui","ai","ali","la",
        "muito","muita","muitos","muitas","mais","menos","pouco","pouca","poucos","poucas","toda","todo",
        "todas","todos","outro","outra","outros","outras","cada","qual","quais","ser","foi","era","tem",
        "alem","assim","entao","logo","apos","antes","depois","ate","so","sendo","estava","estao",
        "favor","pode","podemos","podem","vamos",
    };

    /// <summary>Gera palavras-chave automaticamente a partir do conteúdo do template (frequência, ignorando stopwords).
    /// Usado quando o campo de palavras-chave fica em branco no editor. Se o conteúdo tiver poucas palavras, complementa com o nome.</summary>
    public static string GerarPalavrasChave(string conteudo, string? nome = null)
    {
        var freq = new Dictionary<string, int>();
        void Contar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return;
            foreach (Match m in Regex.Matches(texto.ToLowerInvariant(), @"[\p{L}\p{N}]+"))
            {
                var w = m.Value;
                if (w.Length < 4 || StopwordsPt.Contains(w)) continue;
                freq[w] = freq.TryGetValue(w, out var c) ? c + 1 : 1;
            }
        }
        Contar(conteudo);
        if (freq.Count < 3) Contar(nome); // conteúdo curto: tenta complementar com o nome do template
        return string.Join(", ", freq
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(8)
            .Select(kv => kv.Key));
    }

    /// <summary>Se o texto digitado termina com um atalho cadastrado (na operação atual + Geral), retorna o template. Pega o atalho mais longo.</summary>
    public Template? FindShortcutMatch(string operacaoAtual, string textoDigitado)
    {
        if (string.IsNullOrEmpty(textoDigitado)) return null;
        var tl = textoDigitado.ToLowerInvariant();
        string? melhor = null;
        Template? melhorT = null;
        foreach (var t in Query(operacaoAtual, null))
        {
            var a = NormalizeAtalho(t.Atalho);
            if (a.Length == 0) continue;
            if (tl.EndsWith(a, StringComparison.Ordinal) && (melhor == null || a.Length > melhor.Length))
            {
                melhor = a;
                melhorT = t;
            }
        }
        return melhorT;
    }

    /// <summary>Conflito: mesmo atalho em templates diferentes que aparecem juntos (mesma operação, ou um deles é Geral).</summary>
    public bool ConflictExists(string atalho, string operacao, string? excludeId)
    {
        var a = NormalizeAtalho(atalho);
        if (a.Length == 0) return false;
        return _templates.Any(t => t.Id != excludeId && NormalizeAtalho(t.Atalho) == a &&
            (t.Operacao == operacao || t.Operacao == "Geral" || operacao == "Geral"));
    }

    /// <summary>Lista atalhos duplicados em contexto de conflito, para exibir no gerenciador.</summary>
    public IEnumerable<string> ListConflicts()
    {
        return _templates
            .Where(t => !string.IsNullOrWhiteSpace(t.Atalho))
            .GroupBy(t => NormalizeAtalho(t.Atalho))
            .Where(g => g.Count() > 1 && g.Any(t => t.Operacao == "Geral") || g.Count() > 1 && g.Select(t => t.Operacao).Distinct().Count() == 1)
            .Select(g => $"{g.Key} → {string.Join(", ", g.Select(t => t.Nome))}");
    }

    /// <summary>Renomeia uma operação em todos os templates que a usam.</summary>
    public void RenameOperacao(string antigo, string novo)
    {
        foreach (var t in _templates)
            if (t.Operacao == antigo) t.Operacao = novo;
        Save();
    }

    /// <summary>Remove uma operação; os templates dela passam para "Geral" (valem para todas).</summary>
    public void RemoveOperacao(string nome)
    {
        foreach (var t in _templates)
            if (t.Operacao == nome) t.Operacao = "Geral";
        Save();
    }

    public void Export(string path)
    {
        var json = JsonSerializer.Serialize(_templates, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    public int Import(string path)
    {
        var json = File.ReadAllText(path);
        var imported = JsonSerializer.Deserialize<List<Template>>(json);
        if (imported == null) return 0;
        foreach (var t in imported) t.Id = Guid.NewGuid().ToString("N"); // evita colisão de Id
        _templates.AddRange(imported);
        Save();
        return imported.Count;
    }

    private void SeedExamples()
    {
        _templates = new List<Template>
        {
            new() { Nome = "Solicitação de informações adicionais", Operacao = "Aptiv", Categoria = "Atendimento",
                PalavrasChave = "info, dados, faltando", Atalho = "/info",
                Conteudo = "Olá! Para dar andamento ao seu atendimento, precisamos de algumas informações adicionais. Pode nos enviar, por favor?" },
            new() { Nome = "Encaminhado ao suporte responsável", Operacao = "Aptiv", Categoria = "Atendimento",
                PalavrasChave = "suporte, encaminhar, equipe", Atalho = "/encaminhado",
                Conteudo = "Sua solicitação foi encaminhada ao suporte responsável e em breve retornaremos com uma posição." },
            new() { Nome = "Confirmação de resolução", Operacao = "Aptiv", Categoria = "Encerramento",
                PalavrasChave = "resolvido, footer, encerrar", Atalho = "/resolvido",
                Conteudo = "Confirmamos que sua solicitação foi resolvida. Caso precise de algo mais, é só chamar. Tenha um ótimo dia!" },
            new() { Nome = "Orientação ao usuário", Operacao = "Aptiv", Categoria = "Atendimento",
                PalavrasChave = "orientar, como, passo", Atalho = "/orientacao",
                Conteudo = "Para resolver, siga os passos abaixo. Qualquer dúvida, estamos à disposição." },
            new() { Nome = "Encerramento de atendimento", Operacao = "Aptiv", Categoria = "Encerramento",
                PalavrasChave = "encerrar, tchau, até", Atalho = "/encerrar",
                Conteudo = "Atendimento encerrado. Agradecemos o contato!" },
            new() { Nome = "Confirmação de recebimento", Operacao = "Brasilseg", Categoria = "Atendimento",
                PalavrasChave = "recebido, confirmar", Atalho = "/recebido",
                Conteudo = "Confirmamos o recebimento da sua solicitação. Em breve daremos retorno." },
            new() { Nome = "Solicitação de documentação", Operacao = "Brasilseg", Categoria = "Documentos",
                PalavrasChave = "documento, anexo, enviar", Atalho = "/documentos",
                Conteudo = "Para prosseguir, por favor anexe a documentação solicitada." },
            new() { Nome = "Retorno ao cliente", Operacao = "Brasilseg", Categoria = "Atendimento",
                PalavrasChave = "retorno, cliente", Atalho = "/retorno",
                Conteudo = "Olá! Segue o retorno sobre a sua solicitação." },
            new() { Nome = "Andamento da solicitação", Operacao = "Brasilseg", Categoria = "Atendimento",
                PalavrasChave = "andamento, status", Atalho = "/andamento",
                Conteudo = "Sua solicitação está em andamento. Assim que houver novidades, avisamos." },
            new() { Nome = "Saudação inicial", Operacao = "Geral", Categoria = "Abertura",
                PalavrasChave = "oi, olá, bom dia", Atalho = "/ola",
                Conteudo = "Olá! Tudo bem? Como posso ajudar hoje?" },
            new() { Nome = "Aguarde um momento", Operacao = "Geral", Categoria = "Abertura",
                PalavrasChave = "aguarde, momento, verificar", Atalho = "/aguarde",
                Conteudo = "Um momento, por favor, enquanto verifico essa informação para você." },
        };
    }
}
