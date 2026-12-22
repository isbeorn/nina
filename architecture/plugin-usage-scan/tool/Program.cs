// Reads the metadata of plugin packages and lists what they reference in the
// NINA assemblies. No assembly is loaded or run: packages are opened as zip
// streams and each managed file is read with System.Reflection.Metadata.
//
// Usage: PluginUsageScan <packagesRoot> <referenceDir> <outFile>
//   packagesRoot  folders 001, 002, ... each with one file "package.bin"
//   referenceDir  build output of NINA, used to tell whether a referenced
//                 type or member still exists and whether it is obsolete
//   outFile       tab-separated result

using System.Collections.Immutable;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

internal static class Program {
    private const long MaxEntryBytes = 400L * 1024 * 1024;

    private static readonly string[] TrackedPrefixes = {
        "NINA", "Accord", "GalaSoft", "System.Configuration.ConfigurationManager"
    };

    private static int Main(string[] args) {
        if (args.Length > 0 && args[0] == "xaml") {
            return XamlScan.Run(args);
        }

        if (args.Length != 3) {
            Console.Error.WriteLine("usage: PluginUsageScan <packagesRoot> <referenceDir> <outFile>");
            return 1;
        }

        var index = ReferenceIndex.Load(args[1]);
        Console.WriteLine($"reference: {index.AssemblyNames.Count} assemblies, {index.TypeToAssembly.Count} types, {index.Members.Count} members");

        using var writer = new StreamWriter(args[2], false, new System.Text.UTF8Encoding(false));
        writer.WriteLine("Plugin\tKind\tFile\tTargetAsm\tType\tMember\tSignature\tFlags");

        foreach (var dir in Directory.GetDirectories(args[0]).OrderBy(d => d, StringComparer.Ordinal)) {
            var plugin = Path.GetFileName(dir);
            var package = Path.Combine(dir, "package.bin");

            if (!File.Exists(package)) {
                Row(writer, plugin, "package", "", "", "missing", "", "", "");
                continue;
            }

            try {
                ScanPackage(package, plugin, index, writer);
            } catch (Exception ex) {
                Row(writer, plugin, "package", "", "", "unreadable", ex.GetType().Name + ": " + ex.Message, "", "");
            }
        }

        return 0;
    }

    private static void ScanPackage(string package, string plugin, ReferenceIndex index, TextWriter writer) {
        using var file = File.OpenRead(package);
        var magic = new byte[2];
        file.ReadExactly(magic, 0, 2);
        file.Position = 0;

        if (magic[0] == (byte)'M' && magic[1] == (byte)'Z') {
            var data = new MemoryStream();
            file.CopyTo(data);
            Row(writer, plugin, "package", "", "", "dll", "1", "", "");
            ScanFile(data, "(package)", plugin, index, writer);
            return;
        }

        if (magic[0] != (byte)'P' || magic[1] != (byte)'K') {
            Row(writer, plugin, "package", "", "", "unreadable", "not a zip or dll", "", "");
            return;
        }

        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        Row(writer, plugin, "package", "", "", "zip", zip.Entries.Count.ToString(), "", "");

        foreach (var entry in zip.Entries) {
            var ext = Path.GetExtension(entry.FullName).ToLowerInvariant();

            if (ext != ".dll" && ext != ".exe") {
                continue;
            }

            if (entry.Length > MaxEntryBytes) {
                Row(writer, plugin, "file", entry.FullName, "", "skipped", "too large", "", "");
                continue;
            }

            var data = new MemoryStream();

            using (var stream = entry.Open()) {
                CopyLimited(stream, data, MaxEntryBytes);
            }

            ScanFile(data, entry.FullName, plugin, index, writer);
        }
    }

    private static void CopyLimited(Stream source, Stream target, long limit) {
        var buffer = new byte[81920];
        long total = 0;
        int read;

        while ((read = source.Read(buffer, 0, buffer.Length)) > 0) {
            total += read;

            if (total > limit) {
                throw new InvalidDataException("entry larger than the limit");
            }

            target.Write(buffer, 0, read);
        }
    }

    private static void ScanFile(MemoryStream data, string fileName, string plugin, ReferenceIndex index, TextWriter writer) {
        data.Position = 0;
        var length = data.Length;

        try {
            using var pe = new PEReader(data);

            if (!pe.HasMetadata) {
                Row(writer, plugin, "file", fileName, "", "native", length.ToString(), "", "");
                return;
            }

            var reader = pe.GetMetadataReader();

            if (!reader.IsAssembly) {
                Row(writer, plugin, "file", fileName, "", "module", length.ToString(), "", "");
                return;
            }

            ScanAssembly(reader, fileName, plugin, length, index, writer);
        } catch (BadImageFormatException) {
            Row(writer, plugin, "file", fileName, "", "native", length.ToString(), "", "");
        }
    }

    private static void ScanAssembly(MetadataReader reader, string fileName, string plugin, long size, ReferenceIndex index, TextWriter writer) {
        var definition = reader.GetAssemblyDefinition();
        var name = reader.GetString(definition.Name);
        var framework = "";

        foreach (var handle in definition.GetCustomAttributes()) {
            var attribute = reader.GetCustomAttribute(handle);

            if (Meta.AttributeTypeName(reader, attribute) == "System.Runtime.Versioning.TargetFrameworkAttribute") {
                var blob = reader.GetBlobReader(attribute.Value);

                if (blob.ReadUInt16() == 1) {
                    framework = blob.ReadSerializedString() ?? "";
                }
            }
        }

        var hostCopy = index.AssemblyNames.Contains(name);
        Row(writer, plugin, "file", fileName, name, hostCopy ? "host-copy" : "managed", definition.Version.ToString(), framework, size.ToString());

        if (hostCopy) {
            return;
        }

        foreach (var handle in reader.AssemblyReferences) {
            var reference = reader.GetAssemblyReference(handle);
            Row(writer, plugin, "asmref", fileName, reader.GetString(reference.Name), "", reference.Version.ToString(), "", "");
        }

        var provider = new NameProvider();

        foreach (var handle in reader.TypeReferences) {
            var (asm, type) = Meta.ResolveTypeRef(reader, handle);

            if (!Tracked(asm)) {
                continue;
            }

            Row(writer, plugin, "type", fileName, asm, type, "", "", index.TypeFlags(asm, type));
        }

        foreach (var handle in reader.MemberReferences) {
            var member = reader.GetMemberReference(handle);
            var parent = Meta.ResolveHandle(reader, member.Parent, provider);

            if (parent is null || !Tracked(parent.Value.Asm)) {
                continue;
            }

            var memberName = reader.GetString(member.Name);
            string signature;

            try {
                if (member.GetKind() == MemberReferenceKind.Method) {
                    var decoded = member.DecodeMethodSignature(provider, null);
                    signature = decoded.ReturnType + " (" + string.Join(", ", decoded.ParameterTypes) + ")";
                } else {
                    signature = "field " + member.DecodeFieldSignature(provider, null);
                }
            } catch (Exception ex) {
                signature = "undecoded: " + ex.GetType().Name;
            }

            Row(writer, plugin, "member", fileName, parent.Value.Asm, parent.Value.Type, memberName, signature,
                index.MemberFlags(parent.Value.Asm, parent.Value.Type, memberName, signature));
        }

        foreach (var handle in reader.TypeDefinitions) {
            var type = reader.GetTypeDefinition(handle);
            var ownName = Meta.DefinitionName(reader, handle);
            var baseType = Meta.ResolveHandle(reader, type.BaseType, provider);

            if (baseType is not null && Tracked(baseType.Value.Asm)) {
                Row(writer, plugin, "inherits", fileName, baseType.Value.Asm, baseType.Value.Type, ownName, "", "");
            }

            foreach (var implementation in type.GetInterfaceImplementations()) {
                var contract = Meta.ResolveHandle(reader, reader.GetInterfaceImplementation(implementation).Interface, provider);

                if (contract is not null && Tracked(contract.Value.Asm)) {
                    Row(writer, plugin, "implements", fileName, contract.Value.Asm, contract.Value.Type, ownName, "", "");
                }
            }
        }
    }

    private static bool Tracked(string assembly) {
        foreach (var prefix in TrackedPrefixes) {
            if (assembly.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
        }

        return false;
    }

    private static void Row(TextWriter writer, params string[] cells) {
        for (var i = 0; i < cells.Length; i++) {
            cells[i] = cells[i].Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        writer.WriteLine(string.Join('\t', cells));
    }
}

internal static class Meta {
    public static string FullName(string ns, string name) {
        return ns.Length == 0 ? name : ns + "." + name;
    }

    public static (string Asm, string Type) ResolveTypeRef(MetadataReader reader, TypeReferenceHandle handle) {
        var reference = reader.GetTypeReference(handle);
        var ns = reader.GetString(reference.Namespace);
        var name = reader.GetString(reference.Name);
        var scope = reference.ResolutionScope;

        if (scope.IsNil) {
            return ("", FullName(ns, name));
        }

        switch (scope.Kind) {
            case HandleKind.AssemblyReference:
                var assembly = reader.GetAssemblyReference((AssemblyReferenceHandle)scope);
                return (reader.GetString(assembly.Name), FullName(ns, name));

            case HandleKind.TypeReference:
                var (asm, outer) = ResolveTypeRef(reader, (TypeReferenceHandle)scope);
                return (asm, outer + "+" + name);

            default:
                return ("", FullName(ns, name));
        }
    }

    public static string DefinitionName(MetadataReader reader, TypeDefinitionHandle handle) {
        var type = reader.GetTypeDefinition(handle);
        var name = reader.GetString(type.Name);
        var declaring = type.GetDeclaringType();

        if (!declaring.IsNil) {
            return DefinitionName(reader, declaring) + "+" + name;
        }

        return FullName(reader.GetString(type.Namespace), name);
    }

    // Returns assembly and type for a type reference or an instantiated
    // generic type; null for types defined in the scanned assembly itself.
    public static (string Asm, string Type)? ResolveHandle(MetadataReader reader, EntityHandle handle, NameProvider provider) {
        if (handle.IsNil) {
            return null;
        }

        switch (handle.Kind) {
            case HandleKind.TypeReference:
                return ResolveTypeRef(reader, (TypeReferenceHandle)handle);

            case HandleKind.TypeSpecification:
                string decoded;

                try {
                    decoded = reader.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(provider, null);
                } catch (Exception) {
                    return null;
                }

                return ParseDecoded(decoded);

            default:
                return null;
        }
    }

    public static (string Asm, string Type)? ParseDecoded(string decoded) {
        if (!decoded.StartsWith('[')) {
            return null;
        }

        var close = decoded.IndexOf(']');

        if (close < 0) {
            return null;
        }

        var asm = decoded.Substring(1, close - 1);
        var rest = decoded.Substring(close + 1);
        var generic = rest.IndexOf('<');

        if (generic >= 0) {
            rest = rest.Substring(0, generic);
        }

        if (rest.EndsWith(']') || rest.EndsWith('&') || rest.EndsWith('*')) {
            return null;
        }

        return (asm, rest);
    }

    public static string AttributeTypeName(MetadataReader reader, CustomAttribute attribute) {
        switch (attribute.Constructor.Kind) {
            case HandleKind.MemberReference:
                var member = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);

                if (member.Parent.Kind == HandleKind.TypeReference) {
                    var reference = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
                    return FullName(reader.GetString(reference.Namespace), reader.GetString(reference.Name));
                }

                return "";

            case HandleKind.MethodDefinition:
                var method = reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor);
                return DefinitionName(reader, method.GetDeclaringType());

            default:
                return "";
        }
    }

    public static bool IsObsolete(MetadataReader reader, CustomAttributeHandleCollection attributes) {
        foreach (var handle in attributes) {
            if (AttributeTypeName(reader, reader.GetCustomAttribute(handle)) == "System.ObsoleteAttribute") {
                return true;
            }
        }

        return false;
    }
}

internal sealed class NameProvider : ISignatureTypeProvider<string, object?> {
    public string GetPrimitiveType(PrimitiveTypeCode typeCode) {
        return typeCode.ToString().ToLowerInvariant();
    }

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) {
        return "[.]" + Meta.DefinitionName(reader, handle);
    }

    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) {
        var (asm, type) = Meta.ResolveTypeRef(reader, handle);
        return "[" + asm + "]" + type;
    }

    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) {
        return reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
    }

    public string GetSZArrayType(string elementType) {
        return elementType + "[]";
    }

    public string GetArrayType(string elementType, ArrayShape shape) {
        return elementType + "[" + new string(',', shape.Rank - 1) + "]";
    }

    public string GetByReferenceType(string elementType) {
        return elementType + "&";
    }

    public string GetPointerType(string elementType) {
        return elementType + "*";
    }

    public string GetPinnedType(string elementType) {
        return elementType;
    }

    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) {
        return genericType + "<" + string.Join(",", typeArguments) + ">";
    }

    public string GetGenericMethodParameter(object? genericContext, int index) {
        return "!!" + index;
    }

    public string GetGenericTypeParameter(object? genericContext, int index) {
        return "!" + index;
    }

    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) {
        return unmodifiedType;
    }

    public string GetFunctionPointerType(MethodSignature<string> signature) {
        return "fnptr";
    }
}

internal sealed class ReferenceIndex {
    public HashSet<string> AssemblyNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> TypeToAssembly { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Forwarded { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ObsoleteTypes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> BaseOf { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Members { get; } = new(StringComparer.Ordinal);

    public HashSet<string> ObsoleteMembers { get; } = new(StringComparer.Ordinal);

    // Keys with the signature, so that overloads are told apart.
    public HashSet<string> Signatures { get; } = new(StringComparer.Ordinal);

    public HashSet<string> ObsoleteSignatures { get; } = new(StringComparer.Ordinal);

    // Removes the assembly qualifier of each type, keeps array brackets.
    public static string Normalize(string signature) {
        return System.Text.RegularExpressions.Regex.Replace(signature, @"\[(?!,*\])[^\]]*\]", "");
    }

    private static string MethodSignature(MetadataReader reader, MethodDefinition method, NameProvider provider) {
        try {
            var decoded = method.DecodeSignature(provider, null);
            return Normalize(decoded.ReturnType + " (" + string.Join(", ", decoded.ParameterTypes) + ")");
        } catch (Exception) {
            return "undecoded";
        }
    }

    public static ReferenceIndex Load(string directory) {
        var index = new ReferenceIndex();

        foreach (var path in Directory.GetFiles(directory, "NINA*.dll")) {
            using var pe = new PEReader(File.OpenRead(path));

            if (!pe.HasMetadata) {
                continue;
            }

            index.Add(pe.GetMetadataReader());
        }

        return index;
    }

    private void Add(MetadataReader reader) {
        var assembly = reader.GetString(reader.GetAssemblyDefinition().Name);
        var provider = new NameProvider();
        AssemblyNames.Add(assembly);

        foreach (var handle in reader.ExportedTypes) {
            var exported = reader.GetExportedType(handle);

            if (exported.IsForwarder) {
                Forwarded.Add(assembly + "|" + Meta.FullName(reader.GetString(exported.Namespace), reader.GetString(exported.Name)));
            }
        }

        foreach (var handle in reader.TypeDefinitions) {
            var type = reader.GetTypeDefinition(handle);
            var name = Meta.DefinitionName(reader, handle);
            TypeToAssembly.TryAdd(name, assembly);

            if (Meta.IsObsolete(reader, type.GetCustomAttributes())) {
                ObsoleteTypes.Add(name);
            }

            var baseType = Meta.ResolveHandle(reader, type.BaseType, provider);

            if (baseType is not null) {
                BaseOf[name] = baseType.Value.Type;
            } else if (type.BaseType.Kind == HandleKind.TypeDefinition && !type.BaseType.IsNil) {
                BaseOf[name] = Meta.DefinitionName(reader, (TypeDefinitionHandle)type.BaseType);
            }

            foreach (var methodHandle in type.GetMethods()) {
                var method = reader.GetMethodDefinition(methodHandle);
                var key = name + "|" + reader.GetString(method.Name);
                var exact = key + "|" + MethodSignature(reader, method, provider);
                Members.Add(key);
                Signatures.Add(exact);

                if (Meta.IsObsolete(reader, method.GetCustomAttributes())) {
                    ObsoleteMembers.Add(key);
                    ObsoleteSignatures.Add(exact);
                }
            }

            foreach (var fieldHandle in type.GetFields()) {
                var field = reader.GetFieldDefinition(fieldHandle);
                var key = name + "|" + reader.GetString(field.Name);
                string fieldSignature;

                try {
                    fieldSignature = Normalize("field " + field.DecodeSignature(provider, null));
                } catch (Exception) {
                    fieldSignature = "undecoded";
                }

                Members.Add(key);
                Signatures.Add(key + "|" + fieldSignature);

                if (Meta.IsObsolete(reader, field.GetCustomAttributes())) {
                    ObsoleteMembers.Add(key);
                    ObsoleteSignatures.Add(key + "|" + fieldSignature);
                }
            }

            foreach (var propertyHandle in type.GetProperties()) {
                var property = reader.GetPropertyDefinition(propertyHandle);

                if (!Meta.IsObsolete(reader, property.GetCustomAttributes())) {
                    continue;
                }

                var accessors = property.GetAccessors();
                MarkObsolete(reader, name, accessors.Getter, provider);
                MarkObsolete(reader, name, accessors.Setter, provider);
            }

            foreach (var eventHandle in type.GetEvents()) {
                var definition = reader.GetEventDefinition(eventHandle);

                if (!Meta.IsObsolete(reader, definition.GetCustomAttributes())) {
                    continue;
                }

                var accessors = definition.GetAccessors();
                MarkObsolete(reader, name, accessors.Adder, provider);
                MarkObsolete(reader, name, accessors.Remover, provider);
            }
        }
    }

    private void MarkObsolete(MetadataReader reader, string type, MethodDefinitionHandle handle, NameProvider provider) {
        if (handle.IsNil) {
            return;
        }

        var method = reader.GetMethodDefinition(handle);
        var key = type + "|" + reader.GetString(method.Name);
        ObsoleteMembers.Add(key);
        ObsoleteSignatures.Add(key + "|" + MethodSignature(reader, method, provider));
    }

    public string TypeFlags(string assembly, string type) {
        if (!assembly.StartsWith("NINA", StringComparison.OrdinalIgnoreCase)) {
            return "";
        }

        if (!TypeToAssembly.TryGetValue(type, out var definedIn)) {
            return Forwarded.Contains(assembly + "|" + type) ? "forwarded" : "missing-type";
        }

        var flags = new List<string>();

        if (!definedIn.Equals(assembly, StringComparison.OrdinalIgnoreCase)) {
            flags.Add(Forwarded.Contains(assembly + "|" + type) ? "forwarded" : "moved");
        }

        if (ObsoleteTypes.Contains(type)) {
            flags.Add("obsolete-type");
        }

        return string.Join(",", flags);
    }

    public string MemberFlags(string assembly, string type, string member, string signature) {
        if (!assembly.StartsWith("NINA", StringComparison.OrdinalIgnoreCase)) {
            return "";
        }

        var typeFlags = TypeFlags(assembly, type);

        if (typeFlags.Contains("missing-type")) {
            return typeFlags;
        }

        var flags = new List<string>();

        if (typeFlags.Length > 0) {
            flags.Add(typeFlags);
        }

        string? current = type;
        var found = false;
        var exactFound = false;
        var normalized = Normalize(signature);
        var depth = 0;

        while (current is not null && depth++ < 20) {
            var key = current + "|" + member;

            if (Members.Contains(key)) {
                found = true;

                if (Signatures.Contains(key + "|" + normalized)) {
                    exactFound = true;

                    if (ObsoleteSignatures.Contains(key + "|" + normalized)) {
                        flags.Add("obsolete");
                    }

                    break;
                }
            }

            current = BaseOf.TryGetValue(current, out var next) ? next : null;
        }

        if (!found) {
            flags.Add(BaseLeavesReference(type) ? "inherited-outside" : "missing-member");
        } else if (!exactFound) {
            flags.Add("no-exact-overload");
        }

        return string.Join(",", flags);
    }

    // True when the base chain ends in a type outside the reference set, so a
    // member that was not found may be inherited from a framework type.
    private bool BaseLeavesReference(string type) {
        string? current = type;
        var depth = 0;

        while (current is not null && depth++ < 20) {
            if (!BaseOf.TryGetValue(current, out var next)) {
                return false;
            }

            if (!TypeToAssembly.ContainsKey(next) && next != "System.Object") {
                return true;
            }

            current = next;
        }

        return false;
    }
}
