using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shell;

namespace Everything;

public partial class FenetrePrincipale : Window
{
    private readonly HttpClient _client = Boite.NouveauClient();
    private readonly CancellationTokenSource _fermeture = new();
    private readonly List<LigneOutil> _lignes = Boite.Outils.Select(o => new LigneOutil(o)).ToList();
    private readonly Version _maVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    private Publication? _everything;

    public FenetrePrincipale()
    {
        InitializeComponent();
        LogoPlaque.Source = Logo.Charger("icone.ico", 24);
        TexteVersion.Text = LigneOutil.Texte(_maVersion);
        Liste.ItemsSource = _lignes;
        ChercherSurLeDisque();
        Loaded += async (_, _) => await VerifierLesMisesAJour();
        // Revenir sur la fenêtre (après avoir fermé un outil, par exemple) relit le disque.
        Activated += (_, _) => { if (!_lignes.Any(l => l.EnCours)) ChercherSurLeDisque(); };
    }

    private void ChercherSurLeDisque()
    {
        var endroits = Boite.EndroitsHabituels();
        foreach (var ligne in _lignes)
        {
            ligne.Copie = Boite.Trouver(ligne.Outil, endroits);
            ligne.Rafraichir();
        }
        MettreAJourLePied();
    }

    /// <summary>La barre de titre prend la couleur du fond, comme dans Download Everything.</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var poignee = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        // Couleurs au format de Windows, 0x00BBVVRR. Sans effet avant Windows 11, où la barre reste sombre standard.
        var fond = 0x00141414;
        var texte = 0x00A3A3A3;
        var sombre = 1;
        _ = DwmSetWindowAttribute(poignee, 35, ref fond, sizeof(int));     // DWMWA_CAPTION_COLOR
        _ = DwmSetWindowAttribute(poignee, 36, ref texte, sizeof(int));    // DWMWA_TEXT_COLOR
        _ = DwmSetWindowAttribute(poignee, 20, ref sombre, sizeof(int));   // DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr fenetre, int attribut, ref int valeur, int taille);

    private async Task VerifierLesMisesAJour()
    {
        var taches = _lignes.Select(async l =>
        {
            l.Publication = await Boite.DernierePublication(_client, l.Outil.Depot, l.Outil.Exe, _fermeture.Token);
            l.Verifie = true;
            l.Rafraichir();
        }).ToList();
        var moi = Boite.DernierePublication(_client, "everything", "Everything.exe", _fermeture.Token);
        try
        {
            await Task.WhenAll(taches);
            _everything = await moi;
        }
        catch (OperationCanceledException) { return; }

        if (_everything is not null && _everything.Version > _maVersion)
        {
            BoutonNouvelleVersion.Content = $"Everything {LigneOutil.Texte(_everything.Version)} est sortie";
            BoutonNouvelleVersion.Visibility = Visibility.Visible;
        }
        MettreAJourLePied();
    }

    private void MettreAJourLePied()
    {
        var aMettreAJour = _lignes.Count(l => l.MiseAJourPossible);
        BoutonToutMettreAJour.Visibility = aMettreAJour >= 2 ? Visibility.Visible : Visibility.Collapsed;
        var enCours = _lignes.Where(l => l.EnCours).ToList();
        if (enCours.Count > 0)
        {
            TexteEtatGeneral.Text = enCours.Count == 1 ? $"Téléchargement de {enCours[0].Outil.Nom}…" : $"{enCours.Count} téléchargements en cours…";
            BarreDesTaches.ProgressState = TaskbarItemProgressState.Normal;
            BarreDesTaches.ProgressValue = enCours.Average(l => l.Avancement);
            return;
        }
        BarreDesTaches.ProgressState = TaskbarItemProgressState.None;
        if (!_lignes.All(l => l.Verifie)) { TexteEtatGeneral.Text = "Recherche des mises à jour…"; return; }
        TexteEtatGeneral.Text = _lignes.All(l => l.Publication is null) ? "GitHub ne répond pas : pas de mise à jour vérifiée"
            : aMettreAJour == 0 && _lignes.All(l => l.Copie is not null) ? "Tout est à jour"
            : aMettreAJour == 1 ? "Une mise à jour disponible"
            : aMettreAJour > 1 ? $"{aMettreAJour} mises à jour disponibles"
            : _lignes.Count(l => l.Copie is null) == 1 ? "Un outil pas encore sur ce PC"
            : $"{_lignes.Count(l => l.Copie is null)} outils pas encore sur ce PC";
    }

    // ------------------------------------------------------------------ actions

    private static LigneOutil LigneDe(object source) => (LigneOutil)((FrameworkElement)source).DataContext;

    private async void AgirSurLOutil(object sender, RoutedEventArgs e) => await Agir(LigneDe(sender), null);

    private async void MettreAJour(object sender, RoutedEventArgs e) => await Installer(LigneDe(sender));

    private async void CliquerSurLaLigne(object sender, MouseButtonEventArgs e)
    {
        // Un clic sur un bouton de la ligne est déjà traité par le bouton.
        if (e.OriginalSource is DependencyObject o && TrouverParent<ButtonBase>(o) is not null) return;
        var ligne = LigneDe(sender);
        if (!ligne.EnCours) await Agir(ligne, null);
    }

    private async void ToutMettreAJour(object sender, RoutedEventArgs e)
    {
        foreach (var ligne in _lignes.Where(l => l.MiseAJourPossible).ToList())
            await Installer(ligne);
    }

    private void OuvrirLaPageDEverything(object sender, RoutedEventArgs e)
    {
        if (_everything is not null) Process.Start(new ProcessStartInfo(_everything.Page) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>Ouvre l'outil (avec ces fichiers), l'installe d'abord s'il manque, ou arrête son téléchargement.</summary>
    private async Task Agir(LigneOutil ligne, string[]? fichiers)
    {
        if (ligne.EnCours) { ligne.Telechargement!.Cancel(); return; }
        if (ligne.Copie is null && !await Installer(ligne)) return;
        if (ligne.Copie is null) return;
        try
        {
            Boite.Ouvrir(ligne.Copie, ligne.Outil.PrendDesFichiers ? fichiers : null);
            ligne.Erreur = null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException)
        {
            ligne.Erreur = $"Impossible d'ouvrir {ligne.Outil.Nom} : {ex.Message}";
        }
        ligne.Rafraichir();
    }

    /// <summary>Télécharge la dernière version dans le dossier d'Everything. Vrai si c'est fait.</summary>
    private async Task<bool> Installer(LigneOutil ligne)
    {
        if (ligne.EnCours || ligne.Publication is null) return false;
        var destination = Path.Combine(Boite.DossierDesOutils, ligne.Outil.Exe);
        if (EstOuvert(destination))
        {
            ligne.Erreur = $"{ligne.Outil.Nom} est ouvert : ferme-le, puis recommence.";
            ligne.Rafraichir();
            return false;
        }
        ligne.Erreur = null;
        ligne.Avancement = 0;
        ligne.Telechargement = CancellationTokenSource.CreateLinkedTokenSource(_fermeture.Token);
        ligne.Rafraichir();
        MettreAJourLePied();
        var avancement = new Progress<double>(p =>
        {
            ligne.Avancement = p;
            ligne.Rafraichir();
            MettreAJourLePied();
        });
        var reussi = false;
        try
        {
            await Boite.Telecharger(_client, ligne.Publication, destination, avancement, ligne.Telechargement.Token);
            reussi = true;
        }
        catch (OperationCanceledException)
        {
            if (_fermeture.IsCancellationRequested) return false;
            ligne.Erreur = "Téléchargement annulé";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            ligne.Erreur = ex is HttpRequestException ? "GitHub ne répond pas : vérifie la connexion, puis recommence."
                                                       : $"Échec : {ex.Message}";
        }
        finally
        {
            ligne.Telechargement.Dispose();
            ligne.Telechargement = null;
        }
        ligne.Copie = Boite.Trouver(ligne.Outil, Boite.EndroitsHabituels());
        ligne.Rafraichir();
        MettreAJourLePied();
        return reussi;
    }

    /// <summary>Cet exe tourne-t-il en ce moment ? (on ne peut pas le remplacer pendant ce temps)</summary>
    private static bool EstOuvert(string chemin)
    {
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(chemin)))
            using (p)
            {
                try
                {
                    if (string.Equals(p.MainModule?.FileName, chemin, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { }
            }
        return false;
    }

    // ------------------------------------------------------------------ glisser des fichiers sur un outil

    private void SurvolerAvecDesFichiers(object sender, DragEventArgs e)
    {
        var ligne = LigneDe(sender);
        var accepte = e.Data.GetDataPresent(DataFormats.FileDrop) && ligne.Outil.PrendDesFichiers && !ligne.EnCours;
        e.Effects = accepte ? DragDropEffects.Copy : DragDropEffects.None;
        if (accepte) ((Border)sender).BorderBrush = (System.Windows.Media.Brush)FindResource("Signal");
        e.Handled = true;
    }

    private void QuitterAvecDesFichiers(object sender, DragEventArgs e) =>
        ((Border)sender).BorderBrush = (System.Windows.Media.Brush)FindResource("Filet");

    private async void DeposerDesFichiers(object sender, DragEventArgs e)
    {
        QuitterAvecDesFichiers(sender, e);
        var ligne = LigneDe(sender);
        if (!ligne.Outil.PrendDesFichiers || e.Data.GetData(DataFormats.FileDrop) is not string[] fichiers) return;
        await Agir(ligne, fichiers);
    }

    private static T? TrouverParent<T>(DependencyObject? o) where T : DependencyObject
    {
        while (o is not null and not T) o = System.Windows.Media.VisualTreeHelper.GetParent(o);
        return o as T;
    }

    private void FermerProprement(object? sender, CancelEventArgs e)
    {
        if (_lignes.Any(l => l.EnCours) &&
            MessageBox.Show(this, "Un téléchargement est en cours. L'arrêter et fermer ?", "Everything",
                            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        _fermeture.Cancel();
    }
}
