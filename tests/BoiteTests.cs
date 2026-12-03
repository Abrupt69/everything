using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Everything;
using Xunit;

/// <summary>La boîte à outils : trouver les outils sur le disque, lire GitHub, télécharger sans rien casser.</summary>
public sealed class BoiteTests : IDisposable
{
    private readonly DirectoryInfo _dossier = Directory.CreateTempSubdirectory("everything-");

    public void Dispose()
    {
        try { _dossier.Delete(true); } catch (IOException) { }
    }

    private string Dossier(string nom) => Directory.CreateDirectory(Path.Combine(_dossier.FullName, nom)).FullName;

    private static readonly Outil Clean = Boite.Outils.Single(o => o.Depot == "clean-everything");
    private static readonly Outil Download = Boite.Outils.Single(o => o.Depot == "download-everything");

    private const string Reponse = """
        {
          "tag_name": "v1.0.1",
          "html_url": "https://github.com/Abrupt69/clean-everything/releases/tag/v1.0.1",
          "assets": [
            { "name": "notes.txt", "size": 10, "browser_download_url": "https://exemple/notes.txt" },
            { "name": "CleanEverything.exe", "size": 163094420, "digest": "sha256:8C5D3D10ACF95B594BBCB2141E17BAFC7BCAA16859A2E001862D62F1734D2E46",
              "browser_download_url": "https://github.com/Abrupt69/clean-everything/releases/download/v1.0.1/CleanEverything.exe" }
          ]
        }
        """;

    [Fact]
    public void Lit_la_derniere_publication_de_GitHub()
    {
        var p = Boite.LirePublication(Reponse, "CleanEverything.exe");
        Assert.NotNull(p);
        Assert.Equal(new Version(1, 0, 1), p.Version);
        Assert.Equal(163094420, p.Taille);
        Assert.EndsWith("/v1.0.1/CleanEverything.exe", p.Adresse);
        Assert.Equal("8c5d3d10acf95b594bbcb2141e17bafc7bcaa16859a2e001862d62f1734d2e46", p.Empreinte);
        Assert.EndsWith("/tag/v1.0.1", p.Page);

        Assert.Null(Boite.LirePublication(Reponse, "AutreChose.exe"));             // pas d'exe à ce nom
        Assert.Null(Boite.LirePublication("""{ "tag_name": "essai", "assets": [] }""", "CleanEverything.exe"));
    }

    [Theory]
    [InlineData("v1.5.0", "1.5.0")]
    [InlineData("V2.0", "2.0.0")]
    [InlineData("1.0.10", "1.0.10")]
    public void Etiquettes_de_version(string etiquette, string attendu) =>
        Assert.Equal(Version.Parse(attendu), Boite.VersionDeLEtiquette(etiquette));

    [Fact]
    public void Etiquette_qui_n_est_pas_une_version() => Assert.Null(Boite.VersionDeLEtiquette("bêta"));

    [Fact]
    public void Trouve_la_copie_la_plus_recente_sous_tous_ses_noms()
    {
        // Deux vrais exe aux versions différentes, déguisés en Download Everything (dont le nom du Bureau, avec une espace).
        var recent = Process.GetCurrentProcess().MainModule!.FileName;                       // testhost, 17.x
        var ancien = Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", "..", "dotnet.exe");
        Assert.True(Boite.VersionDe(recent) > Boite.VersionDe(ancien));

        var range = Dossier("rangé");
        var bureau = Dossier("Bureau");
        var vide = Dossier("vide");
        File.Copy(ancien, Path.Combine(range, "DownloadEverything.exe"));
        File.Copy(recent, Path.Combine(bureau, "Download Everything.exe"));
        File.WriteAllText(Path.Combine(vide, "DownloadEverything.exe"), "pas un exe");     // ignoré

        var c = Boite.Trouver(Download, [vide, range, bureau, Path.Combine(_dossier.FullName, "n'existe pas")]);
        Assert.NotNull(c);
        Assert.Equal(Path.Combine(bureau, "Download Everything.exe"), c.Chemin);
        Assert.Equal(Boite.VersionDe(recent), c.Version);

        // À version égale, le premier dossier l'emporte (celui où Everything range ses outils).
        File.Copy(recent, Path.Combine(range, "DownloadEverything.exe"), overwrite: true);
        Assert.Equal(Path.Combine(range, "DownloadEverything.exe"), Boite.Trouver(Download, [range, bureau])!.Chemin);

        Assert.Null(Boite.Trouver(Clean, [range, bureau, vide]));
    }

    // -------------------------------------------------------------- téléchargement

    /// <summary>Un faux GitHub qui sert ces octets.</summary>
    private sealed class Serveur(byte[] contenu) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken arret) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(contenu) });
    }

    private static Publication PublicationDe(byte[] contenu, string? empreinte = null) =>
        new(new Version(1, 0, 0), "https://exemple/outil.exe", contenu.Length,
            empreinte ?? Convert.ToHexStringLower(SHA256.HashData(contenu)), "");

    [Fact]
    public async Task Telecharge_verifie_et_remplace_l_ancienne_version()
    {
        var contenu = new byte[3_000_000];
        new Random(1).NextBytes(contenu);
        var destination = Path.Combine(_dossier.FullName, "Outils", "CleanEverything.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, "ancienne version");
        var etapes = new List<double>();

        using var client = new HttpClient(new Serveur(contenu));
        await Boite.Telecharger(client, PublicationDe(contenu), destination, new ProgressImmediat(etapes.Add), CancellationToken.None);

        Assert.Equal(contenu, File.ReadAllBytes(destination));
        Assert.False(File.Exists(destination + ".partiel"));
        Assert.Equal(1.0, etapes[^1]);
    }

    [Fact]
    public async Task Fichier_abime_refuse_et_ancienne_version_gardee()
    {
        var contenu = new byte[200_000];
        new Random(2).NextBytes(contenu);
        var destination = Path.Combine(_dossier.FullName, "CleanEverything.exe");
        File.WriteAllText(destination, "ancienne version");

        using var client = new HttpClient(new Serveur(contenu));
        var faux = PublicationDe(contenu, empreinte: new string('0', 64));
        await Assert.ThrowsAsync<IOException>(() =>
            Boite.Telecharger(client, faux, destination, new ProgressImmediat(_ => { }), CancellationToken.None));
        Assert.Equal("ancienne version", File.ReadAllText(destination));
        Assert.False(File.Exists(destination + ".partiel"));

        // Coupé en route : moins d'octets qu'annoncé.
        var tronque = PublicationDe(contenu) with { Taille = contenu.Length + 1 };
        await Assert.ThrowsAsync<IOException>(() =>
            Boite.Telecharger(client, tronque, destination, new ProgressImmediat(_ => { }), CancellationToken.None));
        Assert.Equal("ancienne version", File.ReadAllText(destination));
    }

    /// <summary>Le vrai GitHub : chaque outil de la famille a une version publiée avec son exe et son empreinte.</summary>
    [Fact]
    public async Task Les_quatre_outils_sont_publies_sur_GitHub()
    {
        using var client = Boite.NouveauClient();
        foreach (var outil in Boite.Outils)
        {
            var p = await Boite.DernierePublication(client, outil.Depot, outil.Exe, CancellationToken.None);
            Assert.True(p is not null, $"{outil.Nom} : pas de publication lisible");
            Assert.True(p.Taille > 10_000_000, $"{outil.Nom} : exe trop petit");
            Assert.NotNull(p.Empreinte);
        }
    }

    [Fact]
    public void Tailles_lisibles()
    {
        Assert.Equal("156 Mo", Boite.Lisible(163094420));
        Assert.Equal("1,5 Go", Boite.Lisible(1610612736));
    }

    /// <summary>Progress&lt;T&gt; passe par le contexte de synchronisation ; ici on veut les étapes tout de suite.</summary>
    private sealed class ProgressImmediat(Action<double> action) : IProgress<double>
    {
        public void Report(double valeur) => action(valeur);
    }
}
