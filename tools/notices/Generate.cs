#:property PublishAot=false
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

// Run after restore. Work offline from the same package cache as the build.
if (args.Length != 2)
    throw new ArgumentException("Expected project.assets.json and output file paths.");

using var assets = JsonDocument.Parse(File.ReadAllText(args[0]));
var root = assets.RootElement;
var folders = root.GetProperty("packageFolders").EnumerateObject().Select(f => f.Name).ToArray();
var report = new StringBuilder("HelioBreeze — third-party NuGet notices\n\n");
report.AppendLine("Includes build dependencies. Each package retains its own license and copyright.");
var texts = new Dictionary<string, List<string>>(StringComparer.Ordinal);
var licenses = new HashSet<string>();
var extras = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["Net.Codecrete.QrCodeGenerator"] = "QR.txt",
    ["Xamarin.Android.Glide"] = "Glide.txt",
    ["Xamarin.AndroidX.Camera.Core"] = "libyuv.txt"
};
var count = 0;
foreach (var lib in root.GetProperty("libraries").EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
{
    if (lib.Value.GetProperty("type").GetString() != "package")
        continue;
    var path = lib.Value.GetProperty("path").GetString()!;
    var dir = folders.Select(f => Path.Combine(f, path)).First(Directory.Exists);
    var spec = XDocument.Load(Directory.EnumerateFiles(dir, "*.nuspec").Single());
    var metadata = spec.Root!.Elements().Single(e => e.Name.LocalName == "metadata");
    string? Field(string key) => metadata.Element(metadata.Name.Namespace + key)?.Value.Trim();
    var expression = Field("license") ?? throw new InvalidDataException($"Missing license for {lib.Name}");
    var terms = expression.Split(" AND ");
    var documents = Directory.EnumerateFiles(dir).Where(file =>
        Path.GetFileNameWithoutExtension(file).ToUpperInvariant() is
            "LICENSE" or "NOTICE" or "THIRD-PARTY-NOTICES" or "THIRDPARTYNOTICES" or "COPYRIGHT")
        .Order(StringComparer.Ordinal).ToArray();

    report.AppendLine().AppendLine($"{lib.Name} — {expression}");
    report.AppendLine(Field("copyright") ?? $"Authors: {Field("authors")}");
    foreach (var term in terms)
    {
        if (term is not ("MIT" or "Apache-2.0" or "BSD-2-Clause" or "BSD-3-Clause"))
            throw new InvalidDataException($"Review new license for {lib.Name}: {expression}");
        if (term.StartsWith("BSD-", StringComparison.Ordinal) &&
            !documents.Any(f => File.ReadAllText(f).Contains("BSD", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Check BSD terms for {lib.Name}");
        licenses.Add(term);
    }
    if (extras.TryGetValue(lib.Name.Split('/')[0], out var extra))
        report.AppendLine(File.ReadAllText(Path.Combine("tools/notices", extra)));
    foreach (var file in documents)
    {
        var text = File.ReadAllText(file);
        if (!texts.TryGetValue(text, out var packages))
            texts[text] = packages = [];
        packages.Add($"{lib.Name} ({Path.GetFileName(file)})");
    }
    count++;
}

if (count == 0)
    throw new InvalidDataException("No NuGet dependencies found.");
foreach (var term in new[] { "MIT", "Apache-2.0" }.Where(licenses.Contains))
    report.AppendLine().AppendLine(File.ReadAllText($"tools/notices/{term}.txt"));
foreach (var (text, packages) in texts)
    report.AppendLine().AppendLine(string.Join("\n", packages)).AppendLine().AppendLine(text);

File.WriteAllText(args[1], report.ToString());
Console.WriteLine($"Collected notices for {count} packages in {args[1]}.");
