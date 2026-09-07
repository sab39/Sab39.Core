using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Sab39.Core.CodeGen.Analysis;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// Writes the property accessors and the paired sync methods declared by
/// <c>SyncWithAttribute</c>.
/// </summary>
/// <remarks>
/// The point of generating both directions together is that they cannot then disagree about which
/// properties are in the list - a property present in one sweep and missing from the other is the
/// quiet failure this exists to remove.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class SyncGenerator : IIncrementalGenerator
{
    private const string SyncWithName = "Sab39.Core.Components.SyncWithAttribute";
    private const string SyncPropertyName = "Sab39.Core.Components.SyncPropertyAttribute";
    private const string SyncConversionName = "Sab39.Core.Components.SyncConversionAttribute";
    private const string ComponentsNamespace = "Sab39.Core.Components";
    private const string Comparer = "global::System.Collections.Generic.EqualityComparer";

    private static readonly DiagnosticDescriptor receiverNotFound = new(
        id: "SAB0101",
        title: "Sync receiver not found",
        messageFormat: "'{0}' has no member '{1}' to synchronize against",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor targetNotFound = new(
        id: "SAB0102",
        title: "Sync target member not found",
        messageFormat: "'{0}' has no readable and writable member '{1}'",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor noConversion = new(
        id: "SAB0103",
        title: "No conversion between synchronized types",
        messageFormat: "No conversion is registered between '{0}' and '{1}'; mark one with [SyncConversion]",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor mustBePartial = new(
        id: "SAB0104",
        title: "Synchronized type must be partial",
        messageFormat: "'{0}' must be declared partial so that its synchronization can be generated",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor propertyNotFound = new(
        id: "SAB0105",
        title: "Synchronized property not found",
        messageFormat: "'{0}' has no property '{1}'",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var output = context.CompilationProvider.Select(static (compilation, cancellationToken)
            => Collect(compilation, cancellationToken));

        context.RegisterSourceOutput(output, Emit);
    }

    private static void Emit(SourceProductionContext context, SyncOutput output)
    {
        foreach (var diagnostic in output.Diagnostics) context.ReportDiagnostic(diagnostic);

        foreach (var file in output.Files) context.AddSource(file.HintName, SourceText.From(file.Source, Encoding.UTF8));
    }

    private static SyncOutput Collect(Compilation compilation, CancellationToken cancellationToken)
    {
        if (compilation.GetTypeByMetadataName(SyncWithName) is not { } syncWith) return new([], []);
        if (compilation.GetTypeByMetadataName(SyncPropertyName) is not { } syncProperty) return new([], []);
        if (compilation.GetTypeByMetadataName(SyncConversionName) is not { } syncConversion) return new([], []);

        var conversions = ConversionRegistry.Build(compilation, syncConversion, cancellationToken);

        var files = ImmutableArray.CreateBuilder<GeneratedFile>();
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();

        foreach (var type in Symbols.Types(compilation.Assembly.GlobalNamespace, cancellationToken))
        {
            var targets = Describe(type, syncWith, syncProperty, conversions, diagnostics);
            if (targets.IsEmpty) continue;

            if (!Symbols.IsPartialThroughout(type))
            {
                diagnostics.Add(Diagnostic.Create(mustBePartial, type.Locations.FirstOrDefault(), type.Name));
                continue;
            }

            files.Add(new(Symbols.HintNameFor(type, "Sync"), Render(type, targets)));
        }

        return new(files.ToImmutable(), diagnostics.ToImmutable());
    }

    private static ImmutableArray<SyncTarget> Describe(
        INamedTypeSymbol type,
        INamedTypeSymbol syncWith,
        INamedTypeSymbol syncProperty,
        ConversionRegistry conversions,
        ImmutableArray<Diagnostic>.Builder diagnostics)
    {
        var declared = Symbols.AttributesOn(type, syncProperty)
            .Select(FromType)
            .Concat(type.GetMembers()
                .OfType<IPropertySymbol>()
                .SelectMany(property => Symbols.AttributesOn(property, syncWith).Select(data => FromProperty(data, property))));

        var entries = new List<(string Receiver, SyncEntry Entry)>();

        foreach (var declaration in declared)
        {
            if (declaration is null) continue;

            if (Resolve(type, declaration, conversions, diagnostics) is { } resolved) entries.Add(resolved);
        }

        return entries
            .GroupBy(entry => entry.Receiver)
            .OrderBy(group => group.Key, System.StringComparer.Ordinal)
            .Select(group => new SyncTarget(
                group.Key,
                DeclaredInBase(type, $"SyncTo{group.Key}"),
                [.. group.Select(entry => entry.Entry)]))
            .ToImmutableArray();
    }

    /// <summary>
    /// The type-level form, where the property is named because it may well be declared elsewhere.
    /// </summary>
    private static SyncDeclaration? FromType(AttributeData data)
    {
        if (Argument(data, 0) is not { } propertyName) return null;
        if (Argument(data, 1) is not { } receiver) return null;

        return new(propertyName, receiver, Argument(data, 2) ?? propertyName, LocationOf(data));
    }

    /// <summary>
    /// The property-level form, where the property carrying the attribute is the one meant.
    /// </summary>
    private static SyncDeclaration? FromProperty(AttributeData data, IPropertySymbol property)
    {
        if (Argument(data, 0) is not { } receiver) return null;

        return new(property.Name, receiver, Argument(data, 1) ?? property.Name, LocationOf(data));
    }

    private static string? Argument(AttributeData data, int index)
        => index < data.ConstructorArguments.Length ? (string?)data.ConstructorArguments[index].Value : null;

    private static Location? LocationOf(AttributeData data) => data.ApplicationSyntaxReference?.GetSyntax().GetLocation();

    private static (string Receiver, SyncEntry Entry)? Resolve(
        INamedTypeSymbol type,
        SyncDeclaration declaration,
        ConversionRegistry conversions,
        ImmutableArray<Diagnostic>.Builder diagnostics)
    {
        var (propertyName, receiverName, targetName, location) = declaration;

        if (Symbols.Lookup(type, receiverName) is not { } receiver || Symbols.TypeOf(receiver) is not { } receiverType)
        {
            diagnostics.Add(Diagnostic.Create(receiverNotFound, location, type.Name, receiverName));
            return null;
        }

        if (Symbols.Lookup(type, propertyName) is not IPropertySymbol property)
        {
            diagnostics.Add(Diagnostic.Create(propertyNotFound, location, type.Name, propertyName));
            return null;
        }

        if (Symbols.Lookup((INamedTypeSymbol)receiverType, targetName) is not { } target || Symbols.TypeOf(target) is not { } targetType)
        {
            diagnostics.Add(Diagnostic.Create(targetNotFound, location, receiverType.Name, targetName));
            return null;
        }

        if (!conversions.Bridges(property.Type, targetType) || !conversions.Bridges(targetType, property.Type))
        {
            diagnostics.Add(Diagnostic.Create(noConversion, location, Symbols.Name(property.Type), Symbols.Name(targetType)));
            return null;
        }

        // Only a partial property declared on this very type is this generator's to write; anything
        // else takes part in the sync with the accessors it already has.
        var implement = SymbolEqualityComparer.Default.Equals(property.ContainingType, type) && Symbols.IsPartial(property);

        return (receiverName, new SyncEntry(
            property.Name,
            Symbols.Name(property.Type),
            Symbols.Accessibility(property),
            $"{receiverName}.{targetName}",
            Symbols.Name(targetType),
            conversions.Find(property.Type, targetType),
            conversions.Find(targetType, property.Type),
            implement));
    }

    private static bool DeclaredInBase(INamedTypeSymbol type, string name)
        => Symbols.Hierarchy(type)
            .Skip(1)
            .SelectMany(current => current.GetMembers(name))
            .OfType<IMethodSymbol>()
            .Any(method => method.Parameters.IsEmpty);

    private static string Render(INamedTypeSymbol type, ImmutableArray<SyncTarget> targets)
    {
        var entries = targets.SelectMany(target => target.Entries).ToList();

        var imports = entries
            .SelectMany(entry => (ConversionCall?[])[entry.ToTarget, entry.FromTarget])
            .Where(conversion => conversion is { IsExtension: true })
            .Select(conversion => conversion!.Namespace)
            .Concat(entries.Where(entry => entry.ImplementProperty).Select(_ => ComponentsNamespace))
            .Distinct()
            .OrderBy(name => name, System.StringComparer.Ordinal);

        StringBuilder builder = new();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();

        foreach (var import in imports) builder.AppendLine($"using {import};");

        builder.AppendLine();

        var depth = 0;

        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            builder.AppendLine($"namespace {type.ContainingNamespace.ToDisplayString()}");
            builder.AppendLine("{");
            depth++;
        }

        foreach (var container in Symbols.Containers(type))
        {
            builder.AppendLine($"{Symbols.Indent(depth)}partial {Symbols.Keyword(container)} {Symbols.NameWithTypeParameters(container)}");
            builder.AppendLine($"{Symbols.Indent(depth)}{{");
            depth++;
        }

        builder.AppendLine($"{Symbols.Indent(depth)}partial {Symbols.Keyword(type)} {Symbols.NameWithTypeParameters(type)}");
        builder.AppendLine($"{Symbols.Indent(depth)}{{");

        foreach (var entry in entries.Where(entry => entry.ImplementProperty))
        {
            builder.AppendLine($"{Symbols.Indent(depth + 1)}{entry.PropertyAccessibility} partial {entry.PropertyType} {entry.PropertyName} {{ get; set => this.SetProperty(ref field, value); }}");
        }

        foreach (var target in targets)
        {
            builder.AppendLine();
            RenderPush(builder, depth + 1, target);
            builder.AppendLine();
            RenderPull(builder, depth + 1, target);
        }

        builder.AppendLine($"{Symbols.Indent(depth)}}}");

        while (depth > 0)
        {
            depth--;
            builder.AppendLine($"{Symbols.Indent(depth)}}}");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Writes each property into the receiver, but only where the receiver doesn't already hold that
    /// value. Writing is the expensive direction, and after the pull the two agree unless something
    /// assigned in between.
    /// </summary>
    private static void RenderPush(StringBuilder builder, int depth, SyncTarget target)
    {
        builder.AppendLine($"{Symbols.Indent(depth)}protected internal {Modifier(target)} void SyncTo{target.Receiver}()");
        builder.AppendLine($"{Symbols.Indent(depth)}{{");

        if (target.Overrides) builder.AppendLine($"{Symbols.Indent(depth + 1)}base.SyncTo{target.Receiver}();");

        foreach (var entry in target.Entries)
        {
            builder.AppendLine($"{Symbols.Indent(depth + 1)}{{");
            builder.AppendLine($"{Symbols.Indent(depth + 2)}var value = {Apply(entry.ToTarget, entry.PropertyName)};");
            builder.AppendLine($"{Symbols.Indent(depth + 2)}if (!{Comparer}<{entry.TargetType}>.Default.Equals({entry.TargetMember}, value)) {entry.TargetMember} = value;");
            builder.AppendLine($"{Symbols.Indent(depth + 1)}}}");
        }

        builder.AppendLine($"{Symbols.Indent(depth)}}}");
    }

    /// <summary>
    /// Reads each property back out. Unguarded on purpose: SetProperty's own equality check already
    /// stops an unchanged value turning into a notification, which was the only cost worth avoiding.
    /// </summary>
    private static void RenderPull(StringBuilder builder, int depth, SyncTarget target)
    {
        builder.AppendLine($"{Symbols.Indent(depth)}protected internal {Modifier(target)} void SyncFrom{target.Receiver}()");
        builder.AppendLine($"{Symbols.Indent(depth)}{{");

        if (target.Overrides) builder.AppendLine($"{Symbols.Indent(depth + 1)}base.SyncFrom{target.Receiver}();");

        foreach (var entry in target.Entries)
        {
            builder.AppendLine($"{Symbols.Indent(depth + 1)}{entry.PropertyName} = {Apply(entry.FromTarget, entry.TargetMember)};");
        }

        builder.AppendLine($"{Symbols.Indent(depth)}}}");
    }

    private static string Modifier(SyncTarget target) => target.Overrides ? "override" : "virtual";

    private static string Apply(ConversionCall? conversion, string expression)
        => conversion is null ? expression : conversion.Apply(expression);
}
