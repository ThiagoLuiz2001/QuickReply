using System.Windows;
using System.Windows.Controls;
using QuickReply.Models;

namespace QuickReply.Views;

public partial class TemplateEditorWindow : Window
{
    public Template? Resultado { get; private set; }
    private readonly string? _idExistente;

    public TemplateEditorWindow(Template? existente = null)
    {
        InitializeComponent();
        _idExistente = existente?.Id;
        if (existente != null)
        {
            Title = "Editar template";
            TxtNome.Text = existente.Nome;
            TxtCategoria.Text = existente.Categoria;
            TxtPalavras.Text = existente.PalavrasChave;
            TxtAtalho.Text = existente.Atalho;
            TxtConteudo.Text = existente.Conteudo;
            CmbOperacao.SelectedIndex = existente.Operacao switch
            {
                "Aptiv" => 0,
                "Brasilseg" => 1,
                _ => 2,
            };
        }
        else
        {
            Title = "Novo template";
        }
    }

    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtNome.Text) || string.IsNullOrWhiteSpace(TxtConteudo.Text))
        {
            MessageBox.Show(this, "Preencha pelo menos o nome e o conteúdo.", "QuickReply",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var operacao = (CmbOperacao.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Geral";
        var atalho = TxtAtalho.Text.Trim();
        // Conflito: mesmo atalho em templates que aparecem juntos (mesma operação ou Geral involved).
        if (((App)Application.Current).Templates.ConflictExists(atalho, operacao, _idExistente))
        {
            MessageBox.Show(this, $"O atalho \"{atalho}\" já está sendo usado por outro template nessa operação. Escolha outro atalho.",
                "Conflito de atalho", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Resultado = new Template
        {
            Nome = TxtNome.Text.Trim(),
            Conteudo = TxtConteudo.Text,
            Categoria = TxtCategoria.Text.Trim(),
            PalavrasChave = TxtPalavras.Text.Trim(),
            Atalho = atalho,
            Operacao = operacao,
        };
        DialogResult = true;
        Close();
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
