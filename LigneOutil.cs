using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Everything;

/// <summary>Une ligne de la fenêtre : un outil, la copie trouvée sur ce PC, la dernière version publiée, ce qui s'y passe.</summary>
public sealed class LigneOutil(Outil outil) : INotifyPropertyChanged
{
    public Outil Outil { get; } = outil;
    public Copie? Copie { get; set; }
    public Publication? Publication { get; set; }
    /// <summary>GitHub a été interrogé (qu'il ait répondu ou non).</summary>
    public bool Verifie { get; set; }
    public CancellationTokenSource? Telechargement { get; set; }
    public double Avancement { get; set; }
    public string? Erreur { get; set; }

    public string Nom => Outil.Nom.ToUpperInvariant();
    public string Role => Outil.Role;
    public ImageSource Icone { get; } = new BitmapImage(new Uri($"pack://application:,,,/icones/{outil.Icone}"));

    public bool EnCours => Telechargement is not null;
    public bool AJour => Copie is not null && (Publication is null || Copie.Version >= Publication.Version);
    public bool MiseAJourPossible => !EnCours && Copie is not null && Publication is not null && Publication.Version > Copie.Version;

    public string Etat
    {
        get
        {
            if (EnCours)
            {
                var total = Publication?.Taille ?? 0;
                return total > 0
                    ? $"Téléchargement… {Avancement:0 %} · {Boite.Lisible((long)(Avancement * total))} sur {Boite.Lisible(total)}"
                    : $"Téléchargement… {Avancement:0 %}";
            }
            if (Erreur is not null) return Erreur;
            if (Copie is null)
                return Publication is not null ? $"Pas encore sur ce PC · {Boite.Lisible(Publication.Taille)} à télécharger"
                     : Verifie ? "Pas encore sur ce PC, et GitHub ne répond pas"
                     : "Pas encore sur ce PC";
            var ou = Boite.Endroit(Copie.Chemin);
            if (Publication is null) return $"Version {Texte(Copie.Version)} · {ou}";
            return Publication.Version > Copie.Version
                ? $"Version {Texte(Copie.Version)} · {ou} · la {Texte(Publication.Version)} est sortie"
                : $"Version {Texte(Copie.Version)}, la dernière · {ou}";
        }
    }

    public bool EtatEnAlerte => Erreur is not null && !EnCours;

    /// <summary>Le bouton principal de la ligne.</summary>
    public string TexteBouton => EnCours ? "Annuler" : Copie is not null ? "Ouvrir" : "Installer";
    public bool BoutonActif => EnCours || Copie is not null || Publication is not null;
    public string TexteMiseAJour => Publication is null ? "" : $"Mettre à jour · {Boite.Lisible(Publication.Taille)}";

    public static string Texte(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Redessine toute la ligne.</summary>
    public void Rafraichir() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
