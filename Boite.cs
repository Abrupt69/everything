using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Everything;

/// <summary>Un outil de la famille : son nom, son dépôt GitHub, le nom de son exe, ce qu'il fait.</summary>
/// <param name="AutresNoms">Les noms sous lesquels on le trouve aussi sur le disque (copie du Bureau…).</param>
/// <param name="PrendDesFichiers">Il accepte des fichiers en argument : on peut en glisser sur sa ligne.</param>
public sealed record Outil(string Nom, string Depot, string Exe, string[] AutresNoms, string Role, string Icone, bool PrendDesFichiers);

/// <summary>Une copie de l'outil trouvée sur le disque.</summary>
public sealed record Copie(string Chemin, Version Version);

/// <summary>La dernière version publiée sur GitHub, et de quoi la télécharger.</summary>
public sealed record Publication(Version Version, string Adresse, long Taille, string? Empreinte, string Page);

/// <summary>
/// La boîte à outils : quels outils existent, où ils sont sur ce PC, quelle est leur dernière version sur GitHub, et le
/// téléchargement. Ne connaît pas la fenêtre, d'où les tests.
/// </summary>
public static class Boite
{
    public const string Proprietaire = "Abrupt69";

    public static readonly Outil[] Outils =
    [
        new("Download Everything", "download-everything", "DownloadEverything.exe", ["Download Everything.exe"],
            "Récupère les vidéos, musiques et images de n'importe quel lien", "download.ico", false),
        new("Compress Everything", "compress-everything", "CompressEverything.exe", [],
            "Réduit la taille de tes vidéos, photos, PDF et documents", "compress.ico", true),
        new("Convert Everything", "convert-everything", "ConvertEverything.exe", [],
            "Change le format de tes images, vidéos, sons et documents", "convert.ico", true),
        new("Clean Everything", "clean-everything", "CleanEverything.exe", [],
            "Enlève les métadonnées de tes photos, ou nettoie ton PC", "clean.ico", true),
        new("Record Everything", "record-everything", "RecordEverything.exe", [],
            "Filme ton écran, une fenêtre ou une zone, avec le son et une pause", "record.ico", false),
        new("Transcribe Everything", "transcribe-everything", "TranscribeEverything.exe", [],
            "Transforme une vidéo, un vocal ou une réunion en texte, sans Internet", "transcribe.ico", true),
        new("Share Everything", "share-everything", "ShareEverything.exe", [],
            "Envoie des fichiers du PC au téléphone par un QR code, et retour", "share.ico", true),
        new("Detour Everything", "detour-everything", "DetourEverything.exe", [],
            "Détoure une photo : tu entoures l'objet, une IA trouve le contour", "detour.ico", true),
    ];

    /// <summary>
    /// Pour les essais seulement : « EVERYTHING_DOSSIERS=a;b » remplace les endroits où chercher, et le premier devient
    /// le dossier où Everything range ce qu'il télécharge.
    /// </summary>
    private static readonly string[] DossiersDEssai =
        (Environment.GetEnvironmentVariable("EVERYTHING_DOSSIERS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Où Everything range les outils qu'il télécharge.</summary>
    public static string DossierDesOutils { get; } = DossiersDEssai.FirstOrDefault() ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Everything", "Outils");

    /// <summary>Où chercher les outils, dans l'ordre de préférence à version égale.</summary>
    public static IReadOnlyList<string> EndroitsHabituels()
    {
        if (DossiersDEssai.Length > 0) return DossiersDEssai;
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new[]
        {
            DossierDesOutils,
            Path.GetDirectoryName(Environment.ProcessPath) ?? "",
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(profil, "Downloads"),
            Path.Combine(profil, "Téléchargements"),
        }.Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>La copie la plus récente de l'outil dans ces dossiers (le premier dossier l'emporte à version égale).</summary>
    public static Copie? Trouver(Outil outil, IEnumerable<string> dossiers)
    {
        Copie? meilleure = null;
        foreach (var dossier in dossiers)
            foreach (var nom in outil.AutresNoms.Prepend(outil.Exe))
            {
                var chemin = Path.Combine(dossier, nom);
                if (!File.Exists(chemin)) continue;
                var version = VersionDe(chemin);
                if (version is null) continue;
                if (meilleure is null || version > meilleure.Version) meilleure = new Copie(chemin, version);
            }
        return meilleure;
    }

    /// <summary>La version écrite dans l'exe (1.0.1), null si ce n'est pas un exe lisible.</summary>
    public static Version? VersionDe(string chemin)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(chemin);
            return info.FileMajorPart + info.FileMinorPart + info.FileBuildPart == 0
                ? null
                : new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
        }
        catch (FileNotFoundException) { return null; }
    }

    /// <summary>« v1.5.0 » → 1.5.0. Null si l'étiquette n'est pas une version.</summary>
    public static Version? VersionDeLEtiquette(string? etiquette)
    {
        var texte = (etiquette ?? "").Trim().TrimStart('v', 'V');
        if (!Version.TryParse(texte, out var v)) return null;
        return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    /// <summary>Lit la réponse de GitHub (« releases/latest ») et y trouve l'exe de l'outil.</summary>
    public static Publication? LirePublication(string json, string exe)
    {
        using var doc = JsonDocument.Parse(json);
        var racine = doc.RootElement;
        var version = VersionDeLEtiquette(racine.TryGetProperty("tag_name", out var t) ? t.GetString() : null);
        if (version is null || !racine.TryGetProperty("assets", out var pieces)) return null;
        var page = racine.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
        foreach (var piece in pieces.EnumerateArray())
        {
            if (!string.Equals(piece.GetProperty("name").GetString(), exe, StringComparison.OrdinalIgnoreCase)) continue;
            var empreinte = piece.TryGetProperty("digest", out var d) && d.GetString() is { } s && s.StartsWith("sha256:")
                ? s["sha256:".Length..].ToLowerInvariant()
                : null;
            return new Publication(version, piece.GetProperty("browser_download_url").GetString()!,
                                   piece.GetProperty("size").GetInt64(), empreinte, page);
        }
        return null;
    }

    public static HttpClient NouveauClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Everything/1.0 (+https://github.com/Abrupt69/everything)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    /// <summary>La dernière version publiée de ce dépôt. Null si GitHub ne répond pas (hors ligne…) ou n'a pas d'exe.</summary>
    public static async Task<Publication?> DernierePublication(HttpClient client, string depot, string exe, CancellationToken arret)
    {
        try
        {
            using var delai = CancellationTokenSource.CreateLinkedTokenSource(arret);
            delai.CancelAfter(TimeSpan.FromSeconds(8));
            var json = await client.GetStringAsync($"https://api.github.com/repos/{Proprietaire}/{depot}/releases/latest", delai.Token);
            return LirePublication(json, exe);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            if (arret.IsCancellationRequested) throw;
            return null;
        }
    }

    /// <summary>
    /// Télécharge l'exe publié vers ce chemin : d'abord dans un fichier « .partiel », vérifié (taille et empreinte
    /// SHA-256 annoncées par GitHub), puis mis à la place de l'ancien. Un téléchargement coupé ne laisse rien de cassé.
    /// </summary>
    public static async Task Telecharger(HttpClient client, Publication publication, string destination,
                                         IProgress<double> avancement, CancellationToken arret)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var partiel = destination + ".partiel";
        try
        {
            using (var reponse = await client.GetAsync(publication.Adresse, HttpCompletionOption.ResponseHeadersRead, arret))
            {
                reponse.EnsureSuccessStatusCode();
                var total = reponse.Content.Headers.ContentLength ?? publication.Taille;
                await using var entree = await reponse.Content.ReadAsStreamAsync(arret);
                await using var sortie = new FileStream(partiel, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, true);
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var tampon = new byte[1 << 16];
                long recu = 0;
                int lu;
                while ((lu = await entree.ReadAsync(tampon, arret)) > 0)
                {
                    await sortie.WriteAsync(tampon.AsMemory(0, lu), arret);
                    sha.AppendData(tampon, 0, lu);
                    recu += lu;
                    if (total > 0) avancement.Report(Math.Min(1, (double)recu / total));
                }
                if (publication.Taille > 0 && recu != publication.Taille)
                    throw new IOException($"Téléchargement incomplet ({recu} octets sur {publication.Taille}).");
                var empreinte = Convert.ToHexStringLower(sha.GetHashAndReset());
                if (publication.Empreinte is not null && empreinte != publication.Empreinte)
                    throw new IOException("Le fichier reçu ne correspond pas à celui publié (empreinte différente).");
            }
            File.Move(partiel, destination, overwrite: true);
        }
        finally
        {
            try { File.Delete(partiel); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>« 156 Mo »</summary>
    public static string Lisible(long octets)
    {
        const double Mo = 1024 * 1024;
        if (octets >= 1024 * Mo) return $"{octets / (1024 * Mo):0.0} Go";
        if (octets >= 10 * Mo) return $"{octets / Mo:0} Mo";
        if (octets >= Mo) return $"{octets / Mo:0.0} Mo";
        return $"{Math.Max(1, octets / 1024)} Ko";
    }

    /// <summary>Où est la copie, dit simplement : « sur le Bureau », « dans Téléchargements »…</summary>
    public static string Endroit(string chemin)
    {
        var dossier = Path.GetDirectoryName(chemin) ?? "";
        bool Est(string autre) => string.Equals(dossier.TrimEnd('\\'), autre.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (Est(DossierDesOutils)) return "rangé par Everything";
        if (Est(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))) return "sur le Bureau";
        if (Est(Path.Combine(profil, "Downloads")) || Est(Path.Combine(profil, "Téléchargements"))) return "dans Téléchargements";
        if (Est(Path.GetDirectoryName(Environment.ProcessPath) ?? "")) return "à côté d'Everything";
        return "dans " + Path.GetFileName(dossier);
    }

    /// <summary>Ouvre l'outil, avec des fichiers s'il en prend.</summary>
    public static void Ouvrir(Copie copie, IEnumerable<string>? fichiers = null)
    {
        var info = new ProcessStartInfo(copie.Chemin)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(copie.Chemin)!,
        };
        foreach (var f in fichiers ?? []) info.ArgumentList.Add(f);
        using var _ = Process.Start(info);
    }
}
