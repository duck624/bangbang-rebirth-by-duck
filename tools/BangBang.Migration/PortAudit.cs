using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class PortAudit
{
    public static void Run(string sourceDirectory, string projectDirectory)
    {
        string source = Path.GetFullPath(Path.Combine(sourceDirectory, "server")), project = Path.GetFullPath(projectDirectory);
        if (!File.Exists(Path.Combine(project, "BangBang.sln"))) throw new ArgumentException("Use the existing C# project.");
        var baseline = JsonNode.Parse(File.ReadAllText(Path.Combine(project, "docs", "python-port-inventory.json")))!.AsObject();
        var progress = JsonNode.Parse(File.ReadAllText(Path.Combine(project, "docs", "port-progress.json")))!.AsObject();
        var modules = baseline["modules"]!.AsArray(); var status = progress["modules"]!.AsObject();
        var missing = new List<string>(); var changed = new List<string>(); var introduced = new List<string>(); var missingCode = new List<string>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        var rows = new JsonArray();
        foreach (JsonObject module in modules.Cast<JsonObject>())
        {
            string name = module["module"]!.GetValue<string>(); known.Add(name);
            string path = Path.Combine(source, name);
            if (!File.Exists(path)) missing.Add(name);
            else
            {
                using var stream = File.OpenRead(path);
                if (Convert.ToHexStringLower(SHA256.HashData(stream)) != module["sha256"]!.GetValue<string>()) changed.Add(name);
            }
            var record = status[name] as JsonObject;
            if (record?["implementation"] is JsonArray files)
                foreach (JsonNode? file in files)
                {
                    string relative = file!.GetValue<string>(); string resolved = Path.GetFullPath(Path.Combine(project, relative));
                    if (!resolved.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(resolved)) missingCode.Add(relative);
                }
            rows.Add(new JsonObject
            {
                ["module"] = name,
                ["sourceUnchanged"] = !missing.Contains(name) && !changed.Contains(name),
                ["status"] = record?["status"]?.DeepClone() ?? JsonValue.Create("pending"),
                ["scope"] = record?["scope"]?.DeepClone(),
                ["remaining"] = record?["remaining"]?.DeepClone(),
                ["implementation"] = record?["implementation"]?.DeepClone()
            });
        }
        foreach (string file in Directory.EnumerateFiles(source, "*.py", SearchOption.TopDirectoryOnly))
            if (!known.Contains(Path.GetFileName(file))) introduced.Add(Path.GetFileName(file));
        var result = new JsonObject
        {
            ["dateUtc"] = DateTimeOffset.UtcNow.ToString("O"),
            ["sourceModules"] = modules.Count,
            ["sourceLines"] = baseline["summary"]!["lines"]!.DeepClone(),
            ["fullGamePortComplete"] = false,
            ["completeModules"] = rows.Cast<JsonObject>().Count(r => r["status"]!.GetValue<string>() == "complete"),
            ["partialModules"] = rows.Cast<JsonObject>().Count(r => r["status"]!.GetValue<string>() == "partial"),
            ["pendingModules"] = rows.Cast<JsonObject>().Count(r => r["status"]!.GetValue<string>() == "pending"),
            ["missingSource"] = JsonSerializer.SerializeToNode(missing),
            ["changedSource"] = JsonSerializer.SerializeToNode(changed),
            ["newSource"] = JsonSerializer.SerializeToNode(introduced),
            ["missingImplementationFiles"] = JsonSerializer.SerializeToNode(missingCode),
            ["modules"] = rows
        };
        File.WriteAllText(Path.Combine(project, "docs", "port-audit-result.json"), result.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Source audit: {modules.Count} modules, partial={result["partialModules"]}, pending={result["pendingModules"]}, complete={result["completeModules"]}; full game port is NOT complete.");
        if (missing.Count + changed.Count + introduced.Count + missingCode.Count > 0) throw new InvalidDataException("Source/coverage changed or code references missing. Review docs/port-audit-result.json.");
    }
}
