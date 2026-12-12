using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QuickReply.Models;

namespace QuickReply.Views;

public partial class MainWindow : Window
{
    private App App => (App)Application.Current;

    public MainWindow()
    {
        InitializeComponent();
        PreencherCombos();
        AtualizarAtalho();
        AtualizarLista();
    }

    /// <summary>Preenche os combos de filtro com "Todas" + operações cadastradas (+ "Geral" no filtro), preservando a seleção atual.</summary>
    private void PreencherCombos()
    {
        var filtroSel = FiltroAtual;
        var atualSel = App.Settings.OperacaoAtual;

        CmbFiltro.Items.Clear();
        CmbFiltro.Items.Add("Todas");
        foreach (var op in App.Settings.Operacoes) CmbFiltro.Items.Add(op);
        CmbFiltro.Items.Add("Geral");

        CmbOperacaoAtual.Items.Clear();
        CmbOperacaoAtual.Items.Add("Todas");
        foreach (var op in App.Settings.Operacoes) CmbOperacaoAtual.Items.Add(op);

        CmbFiltro.SelectedItem = CmbFiltro.Items.Cast<string>().FirstOrDefault(x => x == filtroSel) ?? "Todas";
        CmbOperacaoAtual.SelectedItem = CmbOperacaoAtual.Items.Cast<string>().FirstOrDefault(x => x == atualSel) ?? "Todas";
    }

    private string FiltroAtual => CmbFiltro.SelectedItem as string ?? "Todas";

    /// <summary>Fechar a janela só esconde para a bandeja; o app só encerra pelo menu "Sair" do tray.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.IsShuttingDown)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    public void AtualizarLista()
    {
        if (Grid == null) return;
        Grid.ItemsSource = App.Templates.Query(FiltroAtual, TxtBusca?.Text).ToList();
        var conflitos = App.Templates.ListConflicts().ToList();
        TxtConflitos.Text = conflitos.Count > 0
            ? "⚠ Conflitos de atalho: " + string.Join(" | ", conflitos)
            : "";
    }

    private void AtualizarLista(object sender, RoutedEventArgs e) => AtualizarLista();
    private void AtualizarLista(object sender, TextChangedEventArgs e) => AtualizarLista();

    private void OperacaoAtual_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CmbOperacaoAtual == null) return;
        App.Settings.OperacaoAtual = CmbOperacaoAtual.SelectedItem as string ?? "Todas";
        App.SaveSettings();
    }

    private void GerenciarOperacoes_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OperacoesWindow { Owner = this };
        dlg.ShowDialog();
        PreencherCombos();
        AtualizarLista();
    }

    private void AtualizarAtalho() => TxtAtalho.Text = $"Atalho do popup: {App.Settings.Hotkey}";

    private Template? Selecionado => Grid.SelectedItem as Template;

    private void Novo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new TemplateEditorWindow { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Resultado != null)
        {
            App.Templates.Add(dlg.Resultado);
            AtualizarLista();
        }
    }

    private void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado == null) return;
        var dlg = new TemplateEditorWindow(Selecionado) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Resultado != null)
        {
            dlg.Resultado.Id = Selecionado.Id;
            App.Templates.Update(dlg.Resultado);
            AtualizarLista();
        }
    }

    private void Duplicar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado == null) return;
        App.Templates.Duplicate(Selecionado.Id);
        AtualizarLista();
    }

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado == null) return;
        if (MessageBox.Show(this, $"Excluir o template \"{Selecionado.Nome}\"?", "QuickReply",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            App.Templates.Remove(Selecionado.Id);
            AtualizarLista();
        }
    }

    private void Importar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json", Title = "Importar templates" };
        if (dlg.ShowDialog(this) == true)
        {
            var n = App.Templates.Import(dlg.FileName);
            MessageBox.Show(this, $"{n} template(s) importado(s).", "QuickReply", MessageBoxButton.OK, MessageBoxImage.Information);
            AtualizarLista();
        }
    }

    private void Exportar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "quickreply-templates.json", Title = "Exportar templates" };
        if (dlg.ShowDialog(this) == true)
        {
            App.Templates.Export(dlg.FileName);
            MessageBox.Show(this, "Templates exportados com sucesso.", "QuickReply", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
