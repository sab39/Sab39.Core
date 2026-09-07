using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Sab39.Core.CodeGen.Analysis;
using Sab39.Core.CodeGen.TypedDispatch;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Sab39.Core.CodeGen.TypedDispatch.Register;

/// <summary>
/// Implements a <c>[RegisterDispatch]</c> partial method with one registration call per
/// subject/handler pairing the compilation can see.
/// </summary>
/// <remarks>
/// Nothing is generated for a compilation that marks no method, which is what makes the mechanism
/// opt-in and is why the host names the method rather than this inventing one.
///
/// Every generic is closed here, at compile time, so the pairing is checked by the registration
/// method's own constraints and whatever consumes the registrations never sees an open generic.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class DispatchRegistrationGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor malformedRegistration = new(
        id: "SAB0211",
        title: "Malformed [DispatchRegistration] method",
        messageFormat: "'{0}' must have two type parameters, <TSubject, THandler>, the first constrained "
            + "to the dispatch root and the second to a generic type with one type parameter",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor subjectNotDispatchable = new(
        id: "SAB0212",
        title: "Dispatch root does not implement IDispatchable",
        messageFormat: "'{0}' is constrained to '{1}', which does not implement IDispatchable<{1}>",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A warning rather than an error deliberately: the registration half stands on its "
            + "own, so the pairings still generate and still work. What does not work is dispatching to "
            + "them from a reference typed as the root, which is a different feature the consumer may "
            + "simply not be using.");

    private static readonly DiagnosticDescriptor noRegistrationMethod = new(
        id: "SAB0213",
        title: "No [DispatchRegistration] method for this handler type",
        messageFormat: "No [DispatchRegistration] method was found whose handler constraint is '{0}'",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor cannotChain = new(
        id: "SAB0214",
        title: "[RegisterDispatch] method cannot be implemented",
        messageFormat: "'{0}' must be a partial method with no implementing part, taking at least one "
            + "parameter for the registration calls to chain from, in a type that is partial throughout",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Whether the registration method can actually be called on that parameter is left "
            + "to the compiler, which reports it against the generated file.");

    private static readonly DiagnosticDescriptor ambiguousHandler = new(
        id: "SAB0215",
        title: "More than one equally specific handler",
        messageFormat: "'{0}' has more than one equally specific handler ({1}); none is registered",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Ambiguity is the only thing the ranking refuses. A subject with no handler at all "
            + "is allowed, and is a resolution-time problem rather than a build error.");

    private static readonly DiagnosticDescriptor couldBeContravariant = new(
        id: "SAB0216",
        title: "Handler type could be contravariant",
        messageFormat: "Handler type parameter '{0}' could be declared 'in', which is what a handler "
            + "declared at a base type needs in order to serve subjects derived from it; add it to: {1}",
        category: "Sab39.Core.CodeGen",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Contravariance is what lets a handler declared at a base type serve subjects under "
            + "it, because the generated registration needs a conversion to the handler type closed over "
            + "the subject. Reported only where nothing in the interface would prevent it.");

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // The declaring half is checked where it is declared. The attribute is visible from every
        // downstream compilation too, and reporting from each of them would duplicate the message
        // with no location to hang it on.
        var declared = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                DispatchNames.DispatchRegistration,
                static (node, _) => node is MethodDeclarationSyntax,
                static (attributeContext, _) => (IMethodSymbol)attributeContext.TargetSymbol)
            .Combine(context.CompilationProvider)
            .Select(static (pair, _) => Validate(pair.Left, pair.Right));

        context.RegisterSourceOutput(declared, Report);

        var sites = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                DispatchNames.RegisterDispatch,
                static (node, _) => node is MethodDeclarationSyntax,
                static (attributeContext, _) => new DispatchSiteInput(
                    (IMethodSymbol)attributeContext.TargetSymbol,
                    attributeContext.Attributes[0]))
            .Combine(context.CompilationProvider)
            .Select(static (pair, cancellationToken) => Describe(pair.Left, pair.Right, cancellationToken));

        context.RegisterSourceOutput(sites, Emit);
    }

    private static void Report(SourceProductionContext context, ImmutableArray<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics) context.ReportDiagnostic(diagnostic);
    }

    private static void Emit(SourceProductionContext context, DispatchSite site)
    {
        foreach (var diagnostic in site.Diagnostics) context.ReportDiagnostic(diagnostic);

        if (site.Source is { } source) context.AddSource(site.HintName, SourceText.From(source, Encoding.UTF8));
    }

    private static ImmutableArray<Diagnostic> Validate(IMethodSymbol method, Compilation compilation)
    {
        if (RegistrationMethod.Describe(method) is not { } registration)
        {
            return [Diagnostic.Create(malformedRegistration, LocationOf(method), method.Name)];
        }

        if (compilation.GetTypeByMetadataName(DispatchNames.Dispatchable) is not { } dispatchable) return [];
        if (IsDispatchable(registration.Root, dispatchable)) return [];

        return [Diagnostic.Create(subjectNotDispatchable, LocationOf(method), method.Name, Symbols.Name(registration.Root))];
    }

    private static bool IsDispatchable(INamedTypeSymbol root, INamedTypeSymbol dispatchable)
        => root.AllInterfaces.Any(candidate
            => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, dispatchable)
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], root));

    private static DispatchSite Describe(
        DispatchSiteInput input,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var (method, attribute) = input;
        var hintName = Symbols.HintNameFor(method.ContainingType, method.Name);

        if (!CanChain(method))
        {
            return new(hintName, null, [Diagnostic.Create(cannotChain, LocationOf(method), method.Name)]);
        }

        if (attribute.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol named)
        {
            return new(hintName, null, [Diagnostic.Create(noRegistrationMethod, LocationOf(method), "?")]);
        }

        var handler = named.OriginalDefinition;

        if (Registration(compilation, handler, cancellationToken) is not { } registration)
        {
            return new(hintName, null, [Diagnostic.Create(noRegistrationMethod, LocationOf(method), Symbols.Name(handler))]);
        }

        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        var missing = Variance.MissingContravariance(handler);

        if (!missing.IsEmpty)
        {
            diagnostics.Add(Diagnostic.Create(
                couldBeContravariant,
                LocationOf(method),
                handler.TypeParameters[0].Name,
                string.Join(", ", missing.Select(Symbols.Name))));
        }

        var pairings = Pair(compilation, registration, handler, diagnostics, LocationOf(method), cancellationToken);

        return new(hintName, Render(method, registration, pairings), diagnostics.ToImmutable());
    }

    private static bool CanChain(IMethodSymbol method)
        => Symbols.IsPartial(method)
            && method.PartialDefinitionPart is null
            && method.PartialImplementationPart is null
            && !method.Parameters.IsEmpty
            && Symbols.IsPartialThroughout(method.ContainingType);

    /// <summary>
    /// The <c>[DispatchRegistration]</c> method this site's handler type selects.
    /// </summary>
    private static RegistrationMethod? Registration(
        Compilation compilation,
        INamedTypeSymbol handler,
        CancellationToken cancellationToken)
    {
        if (compilation.GetTypeByMetadataName(DispatchNames.DispatchRegistration) is not { } marker) return null;

        return Symbols.Assemblies(compilation, handler.ContainingAssembly.Name)
            .SelectMany(assembly => Symbols.Types(assembly.GlobalNamespace, cancellationToken))
            .SelectMany(type => type.GetMembers().OfType<IMethodSymbol>())
            .Where(candidate => Symbols.HasAttribute(candidate, marker))
            .OrderBy(candidate => Symbols.Name(candidate.ContainingType), StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Name, StringComparer.Ordinal)
            .Select(RegistrationMethod.Describe)
            .FirstOrDefault(candidate => candidate is not null
                && SymbolEqualityComparer.Default.Equals(candidate.Handler, handler));
    }

    private static ImmutableArray<DispatchPairing> Pair(
        Compilation compilation,
        RegistrationMethod registration,
        INamedTypeSymbol handler,
        ImmutableArray<Diagnostic>.Builder diagnostics,
        Location? location,
        CancellationToken cancellationToken)
    {
        // Both anchors, because a subject's assembly need not know the handler layer exists and the
        // handler's need not know the root's.
        var types = Symbols
            .Assemblies(compilation, handler.ContainingAssembly.Name, registration.Root.ContainingAssembly.Name)
            .SelectMany(assembly => Symbols.Types(assembly.GlobalNamespace, cancellationToken))
            .ToList();

        var handlers = types.Where(type => IsHandler(compilation, type, handler)).ToList();

        var subjects = types
            .Where(type => IsSubject(compilation, type, registration.Root))
            .OrderBy(Symbols.Name, StringComparer.Ordinal);

        var pairings = ImmutableArray.CreateBuilder<DispatchPairing>();

        foreach (var subject in subjects)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidates = handlers
                .Select(candidate => Admits(compilation, candidate, subject, handler))
                .OfType<DispatchCandidate>()
                .OrderBy(candidate => Symbols.Name(candidate.Closed), StringComparer.Ordinal)
                .ToList();

            // A concrete subject with no handler is allowed, and is not a build error. Whatever
            // consumes the registrations answers for it when something actually dispatches.
            if (candidates.Count == 0) continue;

            var best = DispatchCandidate.Maximal(candidates);

            if (best.Length > 1)
            {
                diagnostics.Add(Diagnostic.Create(
                    ambiguousHandler,
                    location,
                    Symbols.Name(subject),
                    string.Join(", ", best.Select(candidate => Symbols.Name(candidate.Closed)))));

                continue;
            }

            pairings.Add(new(Symbols.Name(subject), Symbols.Name(best[0].Closed)));
        }

        return pairings.ToImmutable();
    }

    /// <summary>
    /// Whether a type can appear as the subject argument: closed, constructible, reachable from the
    /// assembly the registrations are being written into, and under the root.
    /// </summary>
    private static bool IsSubject(Compilation compilation, INamedTypeSymbol type, INamedTypeSymbol root)
        => type is { IsAbstract: false, IsStatic: false, IsGenericType: false, TypeKind: TypeKind.Class or TypeKind.Struct }
            && compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)
            && Symbols.Convert(compilation, type, root) is { IsIdentity: true } or { IsReference: true };

    /// <summary>
    /// Open generics with one type parameter are included, which is the fallback-handler case a
    /// sweep over handlers alone cannot see: such a type names no subject, so it has to be asked
    /// about each subject in turn rather than asked what it handles.
    /// </summary>
    /// <remarks>
    /// More than one type parameter is skipped. Nothing closes a second one, and inventing a rule
    /// for it here would settle a question that has not been asked.
    /// </remarks>
    private static bool IsHandler(Compilation compilation, INamedTypeSymbol type, INamedTypeSymbol handler)
        => type is { IsAbstract: false, IsStatic: false, TypeKind: TypeKind.Class }
            && type.TypeParameters.Length <= 1
            && compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)
            && Closures(type, handler).Any();

    private static IEnumerable<INamedTypeSymbol> Closures(INamedTypeSymbol type, INamedTypeSymbol handler)
        => type.AllInterfaces
            .Concat(Symbols.Hierarchy(type))
            .Where(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, handler)
                && candidate.TypeArguments.Length == 1);

    /// <summary>
    /// Whether this handler can serve this subject, and what it describes if so.
    /// </summary>
    /// <remarks>
    /// The admission test is the compiler's own: does a conversion exist to the handler type closed
    /// over the subject. Asking rather than assuming is what lets a contravariant handler type serve
    /// derived subjects from a base-typed handler and an invariant one match exactly, with no rule
    /// here about which regime a consumer is in.
    /// </remarks>
    private static DispatchCandidate? Admits(
        Compilation compilation,
        INamedTypeSymbol candidate,
        INamedTypeSymbol subject,
        INamedTypeSymbol handler)
    {
        var wanted = handler.Construct(subject);

        if (candidate.TypeParameters.IsEmpty)
        {
            return compilation.HasImplicitConversion(candidate, wanted)
                ? new DispatchCandidate(
                    candidate,
                    DescribedType.Of(Closures(candidate, handler)
                        .Select(closure => closure.TypeArguments[0])
                        .OfType<INamedTypeSymbol>()),
                    IsDirect: true)
                : null;
        }

        var parameter = candidate.TypeParameters[0];

        if (!Constraints.SatisfiedBy(parameter, subject, compilation)) return null;

        var closed = candidate.Construct(subject);

        return compilation.HasImplicitConversion(closed, wanted)
            ? new DispatchCandidate(
                closed,
                DescribedType.Of(parameter.ConstraintTypes.OfType<INamedTypeSymbol>()),
                IsDirect: false)
            : null;
    }

    private static Location? LocationOf(ISymbol symbol) => symbol.Locations.FirstOrDefault();

    private static string Render(
        IMethodSymbol method,
        RegistrationMethod registration,
        ImmutableArray<DispatchPairing> pairings)
    {
        var type = method.ContainingType;

        StringBuilder builder = new();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();

        // The registration method is reached as an extension member, so it has to be in scope
        // rather than qualified.
        if (!registration.Method.ContainingNamespace.IsGlobalNamespace)
        {
            builder.AppendLine($"using {registration.Method.ContainingNamespace.ToDisplayString()};");
            builder.AppendLine();
        }

        var depth = 0;

        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            builder.AppendLine($"namespace {type.ContainingNamespace.ToDisplayString()}");
            builder.AppendLine("{");
            depth++;
        }

        foreach (var container in Symbols.Containers(type))
        {
            builder.AppendLine($"{Symbols.Indent(depth)}{Declaration(container)}");
            builder.AppendLine($"{Symbols.Indent(depth)}{{");
            depth++;
        }

        builder.AppendLine($"{Symbols.Indent(depth)}{Declaration(type)}");
        builder.AppendLine($"{Symbols.Indent(depth)}{{");
        builder.AppendLine($"{Symbols.Indent(depth + 1)}{Signature(method)}");

        var receiver = method.Parameters[0].Name;

        if (pairings.IsEmpty)
        {
            builder.AppendLine($"{Symbols.Indent(depth + 2)}=> {receiver};");
        }
        else
        {
            var calls = pairings.Select(pairing
                => $"{Symbols.Indent(depth + 3)}.{registration.Method.Name}<{pairing.Subject}, {pairing.Handler}>()");

            builder.AppendLine($"{Symbols.Indent(depth + 2)}=> {receiver}");
            builder.AppendLine($"{string.Join(Environment.NewLine, calls)};");
        }

        builder.AppendLine($"{Symbols.Indent(depth)}}}");

        while (depth > 0)
        {
            depth--;
            builder.AppendLine($"{Symbols.Indent(depth)}}}");
        }

        return builder.ToString();
    }

    private static string Declaration(INamedTypeSymbol type)
        => $"{(type.IsStatic ? "static " : string.Empty)}partial {Symbols.Keyword(type)} {Symbols.NameWithTypeParameters(type)}";

    /// <summary>
    /// Modifiers are copied from the declaring syntax rather than rebuilt from the symbol, because
    /// the two parts of a partial method have to agree on them textually - an implementation that
    /// spells out an accessibility the definition left implicit does not compile.
    /// </summary>
    private static string Signature(IMethodSymbol method)
    {
        var modifiers = method.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<MethodDeclarationSyntax>()
            .Select(syntax => string.Join(" ", syntax.Modifiers.Select(modifier => modifier.ValueText)))
            .FirstOrDefault() ?? "partial";

        var parameters = method.Parameters.Select((parameter, index)
            => $"{Prefix(method, parameter, index)}{Symbols.Name(parameter.Type)} {parameter.Name}");

        return $"{modifiers} {Symbols.Name(method.ReturnType)} {method.Name}({string.Join(", ", parameters)})";
    }

    private static string Prefix(IMethodSymbol method, IParameterSymbol parameter, int index)
    {
        if (index == 0 && method.IsExtensionMethod) return "this ";

        return parameter.RefKind switch
        {
            RefKind.Ref => "ref ",
            RefKind.Out => "out ",
            RefKind.In => "in ",
            _ => string.Empty,
        };
    }
}
