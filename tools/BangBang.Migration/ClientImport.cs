using System.Security.Cryptography;
using System.Text.Json;

internal static class ClientImport
{
    private sealed record Entry(string Path, long Bytes, string Sha256);
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    { ".png", ".webp", ".jpg", ".swf", ".js", ".json", ".css", ".html", ".mp3", ".map", ".wasm", ".xml", ".mo", ".cub", ".dat", ".txt" };

    public static void Run(string sourceDirectory, string projectDirectory)
    {
        string source = Path.GetFullPath(sourceDirectory), project = Path.GetFullPath(projectDirectory);
        if (!File.Exists(Path.Combine(project, "BangBang.sln")) || project.Equals(source, StringComparison.OrdinalIgnoreCase)
            || project.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Import into the separate existing C# project only.");
        string www = Path.Combine(source, "www"), destination = Path.Combine(project, "client", "www");
        CheckLink(source); CheckLink(www); CheckLink(project); CheckLink(Path.Combine(project, "client")); CheckLink(destination);
        if (!File.Exists(Path.Combine(www, "html5", "index.html"))) throw new FileNotFoundException("Original client missing.");
        var files = new List<string>();
        foreach (string folder in new[] { "html5", "rez" }) Collect(Path.Combine(www, folder), files);
        // Reject unexpected executables, scripts, account stores or private environment files before copying anything.
        foreach (string file in files)
            if (!Extensions.Contains(Path.GetExtension(file)) && Path.GetFileName(file) is not ("LICENSE_APACHE" or "LICENSE_MIT"))
                throw new InvalidDataException("Unexpected public client file type: " + Path.GetRelativePath(www, file));
        var manifest = new List<Entry>(files.Count);
        foreach (string file in files)
        {
            string relative = Path.GetRelativePath(www, file), target = Path.Combine(destination, relative);
            EnsureDirectory(Path.GetDirectoryName(target)!, destination); CheckLink(target);
            string hash = Hash(file);
            if (!File.Exists(target) || new FileInfo(file).Length != new FileInfo(target).Length || Hash(target) != hash)
            {
                string temporary = target + ".importing-" + Guid.NewGuid().ToString("N");
                File.Copy(file, temporary);
                if (Hash(temporary) != hash) throw new IOException("Source changed during import: " + relative);
                File.Move(temporary, target, overwrite: true);
            }
            manifest.Add(new(relative.Replace('\\', '/'), new FileInfo(target).Length, hash));
            if (manifest.Count % 2000 == 0) Console.WriteLine($"Verified {manifest.Count}/{files.Count} original client files");
        }
        string referenceSource = Path.Combine(source, "server", "normal_shop_catalog.json");
        string referenceDirectory = Path.Combine(project, "client", "reference");
        CheckLink(Path.Combine(source, "server")); CheckLink(referenceSource); CheckLink(referenceDirectory);
        Directory.CreateDirectory(referenceDirectory);
        string referenceTarget = Path.Combine(referenceDirectory, "normal-shop-source.json"); CheckLink(referenceTarget);
        string referenceHash = Hash(referenceSource);
        if (!File.Exists(referenceTarget) || Hash(referenceTarget) != referenceHash)
        {
            string temporary = referenceTarget + ".importing-" + Guid.NewGuid().ToString("N");
            File.Copy(referenceSource, temporary);
            if (Hash(temporary) != referenceHash) throw new IOException("Source shop reference changed during import.");
            File.Move(temporary, referenceTarget, overwrite: true);
        }
        File.WriteAllText(Path.Combine(project, "client", "import-manifest.json"), JsonSerializer.Serialize(new
        {
            source = "BangBang_Offline/www/html5 + www/rez",
            files = manifest,
            privateReferences = new[] { new { path = "reference/normal-shop-source.json", sha256 = referenceHash } },
            generatedUtc = DateTimeOffset.UtcNow,
            runtime = "Public JavaScript client and art only; no Python/admin/users"
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        Console.WriteLine($"Verified {manifest.Count} files, {manifest.Sum(f => f.Bytes)} bytes.");
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
    private static void CheckLink(string path)
    {
        if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked import path refused: " + path);
    }
    private static void Collect(string directory, List<string> files)
    {
        CheckLink(directory);
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            CheckLink(entry);
            if (Directory.Exists(entry)) Collect(entry, files); else files.Add(entry);
        }
    }
    private static void EnsureDirectory(string path, string root)
    {
        CheckLink(path);
        if (Directory.Exists(path)) return;
        if (!path.Equals(root, StringComparison.OrdinalIgnoreCase)) EnsureDirectory(Path.GetDirectoryName(path)!, root);
        Directory.CreateDirectory(path);
    }
}
