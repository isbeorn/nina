// Second mode of the scan: what the compiled XAML of a plugin refers to.
// Reads the BAML resources of each plugin assembly as bytes and looks for the
// strings they contain. No resource is deserialized and no assembly is loaded.
//
// Usage: PluginUsageScan xaml <packagesRoot> <referenceDir> <keysFile> <outFile>
//   keysFile  one resource key of the NINA XAML files per line

using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;

internal static class XamlScan {
    private const long MaxEntryBytes = 400L * 1024 * 1024;

    private static readonly Regex AssemblyName = new(@"^(NINA[\w.]*), Version=\d", RegexOptions.Compiled);

    private static readonly Regex TemplateKey = new(
        @"^.{2,}(_Dockable|_Mini|_Options|_CameraDetails|_CameraSettings|_DomeSettings|_FilterWheelSettings|_FlatDeviceSettings|_FocuserSettings|_GuiderSettings|_RotatorSettings|_SafetyMonitorSettings|_SwitchSettings|_TelescopeSettings|_WeatherDataSettings|_GnssSourceSettings)$",
        RegexOptions.Compiled);

    public static int Run(string[] args) {
        if (args.Length != 5) {
            Console.Error.WriteLine("usage: PluginUsageScan xaml <packagesRoot> <referenceDir> <keysFile> <outFile>");
            return 1;
        }

        var index = ReferenceIndex.Load(args[2]);
        var keys = new HashSet<string>(File.ReadAllLines(args[3]).Where(k => k.Length >= 4), StringComparer.Ordinal);
        Console.WriteLine($"reference: {index.TypeToAssembly.Count} types, {keys.Count} resource keys");

        using var writer = new StreamWriter(args[4], false, new UTF8Encoding(false));
        writer.WriteLine("Plugin\tKind\tFile\tName\tDetail");

        foreach (var dir in Directory.GetDirectories(args[1]).OrderBy(d => d, StringComparer.Ordinal)) {
            var plugin = Path.GetFileName(dir);
            var package = Path.Combine(dir, "package.bin");

            if (!File.Exists(package)) {
                continue;
            }

            try {
                foreach (var (name, data) in Files(package)) {
                    ScanFile(data, name, plugin, index, keys, writer);
                }
            } catch (Exception ex) {
                Row(writer, plugin, "error", "", ex.GetType().Name, ex.Message);
            }
        }

        return 0;
    }

    private static IEnumerable<(string Name, MemoryStream Data)> Files(string package) {
        using var file = File.OpenRead(package);
        var magic = new byte[2];
        file.ReadExactly(magic, 0, 2);
        file.Position = 0;

        if (magic[0] == (byte)'M' && magic[1] == (byte)'Z') {
            var single = new MemoryStream();
            file.CopyTo(single);
            yield return ("(package)", single);
            yield break;
        }

        if (magic[0] != (byte)'P' || magic[1] != (byte)'K') {
            yield break;
        }

        using var zip = new ZipArchive(file, ZipArchiveMode.Read);

        foreach (var entry in zip.Entries) {
            var ext = Path.GetExtension(entry.FullName).ToLowerInvariant();

            if ((ext != ".dll" && ext != ".exe") || entry.Length > MaxEntryBytes) {
                continue;
            }

            var data = new MemoryStream();

            using (var stream = entry.Open()) {
                stream.CopyTo(data);
            }

            yield return (entry.FullName, data);
        }
    }

    private static void ScanFile(MemoryStream data, string fileName, string plugin, ReferenceIndex index, HashSet<string> keys, TextWriter writer) {
        data.Position = 0;

        try {
            using var pe = new PEReader(data);

            if (!pe.HasMetadata) {
                return;
            }

            var reader = pe.GetMetadataReader();

            if (!reader.IsAssembly) {
                return;
            }

            var name = reader.GetString(reader.GetAssemblyDefinition().Name);

            if (index.AssemblyNames.Contains(name) || !ReferencesHost(reader, index)) {
                return;
            }

            Row(writer, plugin, "assembly", fileName, name, "");
            ScanTypes(reader, fileName, plugin, writer);
            ScanUserStrings(reader, fileName, plugin, keys, writer);
            ScanBaml(pe, reader, fileName, plugin, index, keys, writer);
        } catch (BadImageFormatException) {
        }
    }

    private static bool ReferencesHost(MetadataReader reader, ReferenceIndex index) {
        foreach (var handle in reader.AssemblyReferences) {
            if (index.AssemblyNames.Contains(reader.GetString(reader.GetAssemblyReference(handle).Name))) {
                return true;
            }
        }

        return false;
    }

    // Base classes and interfaces from the WPF assemblies, and exports of a
    // resource dictionary.
    private static void ScanTypes(MetadataReader reader, string fileName, string plugin, TextWriter writer) {
        var provider = new NameProvider();

        foreach (var handle in reader.TypeDefinitions) {
            var type = reader.GetTypeDefinition(handle);
            var ownName = Meta.DefinitionName(reader, handle);
            var baseType = Meta.ResolveHandle(reader, type.BaseType, provider);

            if (baseType is not null && IsWpf(baseType.Value.Asm)) {
                Row(writer, plugin, "ui-base", fileName, baseType.Value.Type, ownName);
            }

            foreach (var implementation in type.GetInterfaceImplementations()) {
                var contract = Meta.ResolveHandle(reader, reader.GetInterfaceImplementation(implementation).Interface, provider);

                if (contract is not null && IsWpf(contract.Value.Asm)) {
                    Row(writer, plugin, "ui-interface", fileName, contract.Value.Type, ownName);
                }
            }

            foreach (var attributeHandle in type.GetCustomAttributes()) {
                var attribute = reader.GetCustomAttribute(attributeHandle);

                if (Meta.AttributeTypeName(reader, attribute) != "System.ComponentModel.Composition.ExportAttribute") {
                    continue;
                }

                var blob = Encoding.ASCII.GetString(reader.GetBlobBytes(attribute.Value));

                if (blob.Contains("System.Windows.ResourceDictionary")) {
                    Row(writer, plugin, "export-dictionary", fileName, ownName, "");
                }
            }
        }
    }

    private static bool IsWpf(string assembly) {
        return assembly is "PresentationFramework" or "PresentationCore" or "WindowsBase" or "System.Xaml";
    }

    // Resource keys that the code looks up by string.
    private static void ScanUserStrings(MetadataReader reader, string fileName, string plugin, HashSet<string> keys, TextWriter writer) {
        if (reader.GetHeapSize(HeapIndex.UserString) == 0) {
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var handle = MetadataTokens.UserStringHandle(0);

        do {
            var value = reader.GetUserString(handle);

            if (keys.Contains(value) && seen.Add(value)) {
                Row(writer, plugin, "code-key", fileName, value, "");
            }

            handle = reader.GetNextHandle(handle);
        } while (!handle.IsNil);
    }

    private static void ScanBaml(PEReader pe, MetadataReader reader, string fileName, string plugin, ReferenceIndex index, HashSet<string> keys, TextWriter writer) {
        var directory = pe.PEHeaders.CorHeader?.ResourcesDirectory;

        if (directory is null || directory.Value.Size == 0) {
            return;
        }

        foreach (var handle in reader.ManifestResources) {
            var resource = reader.GetManifestResource(handle);

            if (!resource.Implementation.IsNil || !reader.GetString(resource.Name).EndsWith(".g.resources", StringComparison.Ordinal)) {
                continue;
            }

            var block = pe.GetSectionData(directory.Value.RelativeVirtualAddress);
            var blob = block.GetReader((int)resource.Offset, block.Length - (int)resource.Offset);
            var bytes = blob.ReadBytes(blob.ReadInt32());

            using var resources = new ResourceReader(new MemoryStream(bytes));
            var enumerator = resources.GetEnumerator();

            // Only the key is read here; the value is taken as raw bytes below.
            while (enumerator.MoveNext()) {
                var key = (string)enumerator.Key;

                if (!key.EndsWith(".baml", StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                resources.GetResourceData(key, out _, out var baml);
                Row(writer, plugin, "baml", fileName, key, baml.Length.ToString());
                ScanStrings(baml, key, fileName, plugin, index, keys, writer);
            }
        }
    }

    // BAML stores a string as a length byte followed by its characters. Every
    // position is tried as a length; a candidate counts only when it equals a
    // known key, type or name pattern.
    private static void ScanStrings(byte[] baml, string bamlName, string fileName, string plugin, ReferenceIndex index, HashSet<string> keys, TextWriter writer) {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var candidate in Candidates(baml)) {
            if (!seen.Add(candidate)) {
                continue;
            }

            if (keys.Contains(candidate)) {
                Row(writer, plugin, "xaml-key", fileName, candidate, bamlName);
            }

            if (candidate.StartsWith("NINA.", StringComparison.Ordinal) && index.TypeToAssembly.TryGetValue(candidate, out var assembly)) {
                Row(writer, plugin, "xaml-type", fileName, candidate, assembly);
            }

            var match = AssemblyName.Match(candidate);

            if (match.Success && index.AssemblyNames.Contains(match.Groups[1].Value)) {
                Row(writer, plugin, "xaml-assembly", fileName, match.Groups[1].Value, bamlName);
            }

            var template = TemplateKey.Match(candidate);

            if (template.Success) {
                Row(writer, plugin, "template-key", fileName, candidate, template.Groups[1].Value);
            }
        }
    }

    private static IEnumerable<string> Candidates(byte[] data) {
        for (var i = 0; i < data.Length - 4; i++) {
            int length = data[i];

            if (length < 4 || length > 127 || i + 1 + length > data.Length) {
                continue;
            }

            var printable = true;

            for (var j = i + 1; j <= i + length; j++) {
                if (data[j] < 0x20 || data[j] > 0x7E) {
                    printable = false;
                    break;
                }
            }

            if (printable) {
                yield return Encoding.ASCII.GetString(data, i + 1, length);
            }
        }
    }

    private static void Row(TextWriter writer, params string[] cells) {
        for (var i = 0; i < cells.Length; i++) {
            cells[i] = cells[i].Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        writer.WriteLine(string.Join('\t', cells));
    }
}
