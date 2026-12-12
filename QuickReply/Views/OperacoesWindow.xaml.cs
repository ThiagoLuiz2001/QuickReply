using System.Windows;

namespace QuickReply.Views;

/// <summary>Permite criar, renomear e excluir operações (ex.: Aptiv, Brasilseg ou qualquer outra).
/// Renomear atualiza os templates existentes; excluir move os templates da operação para "Geral".</summary>
public partial class OperacoesWindow : Window
{
    private App App => (App)Application.Current;

    public OperacoesWindow()
    {
        InitializeComponent();
        AtualizarLista();
    }

    private void AtualizarLista() => LstOperacoes.ItemsSource = App.Settings.Operacoes.ToList();

    private string? NomeDigitado()
    {
        var nome = TxtNome.Text.Trim();
        if (string.IsNullOrEmpty(nome))
        {
            MessageBox.Show(this, "Digite um nome no campo de texto.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        if (nome is "Todas" or "Geral")
        {
            MessageBox.Show(this, $"\"{nome}\" é um nome reservado e não pode ser usado como operação.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        return nome;
    }

    private bool JaExiste(string nome, string? ignorar) =>
        App.Settings.Operacoes.Any(o => o.Equals(nome, StringComparison.OrdinalIgnoreCase) && o != ignorar);

    private void Adicionar_Click(object sender, RoutedEventArgs e)
    {
        var nome = NomeDigitado();
        if (nome == null) return;
        if (JaExiste(nome, null))
        {
            MessageBox.Show(this, $"A operação \"{nome}\" já existe.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        App.Settings.Operacoes.Add(nome);
        App.SaveSettings();
        TxtNome.Clear();
        AtualizarLista();
    }

    private void Renomear_Click(object sender, RoutedEventArgs e)
    {
        var antigo = LstOperacoes.SelectedItem as string;
        if (antigo == null)
        {
            MessageBox.Show(this, "Selecione uma operação na lista para renomear.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var novo = NomeDigitado();
        if (novo == null) return;
        if (JaExiste(novo, antigo))
        {
            MessageBox.Show(this, $"A operação \"{novo}\" já existe.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var idx = App.Settings.Operacoes.IndexOf(antigo);
        App.Settings.Operacoes[idx] = novo;
        App.Templates.RenameOperacao(antigo, novo);
        if (App.Settings.OperacaoAtual == antigo)
            App.Settings.OperacaoAtual = novo;
        App.SaveSettings();
        TxtNome.Clear();
        AtualizarLista();
    }

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        var nome = LstOperacoes.SelectedItem as string;
        if (nome == null)
        {
            MessageBox.Show(this, "Selecione uma operação na lista para excluir.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var result = MessageBox.Show(this,
            $"Excluir a operação \"{nome}\"?\nOs templates dessa operação passarão para \"Geral\" (valem para todas as operações).",
            "Confirmar exclusão", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        App.Settings.Operacoes.Remove(nome);
        App.Templates.RemoveOperacao(nome);
        if (App.Settings.OperacaoAtual == nome)
            App.Settings.OperacaoAtual = "Todas";
        App.SaveSettings();
        AtualizarLista();
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
