namespace Sab39.Core.CodeGen.Sync;

/// <summary>
/// One way of getting from a value of the source type to a value of the target type.
/// </summary>
/// <param name="Namespace">
/// Imported by the generated file rather than qualified at the call, because an extension member
/// can only be reached by being in scope.
/// </param>
internal sealed record ConversionCall(string MethodName, string ContainingType, string Namespace, bool IsExtension)
{
    public string Apply(string expression)
        => IsExtension ? $"{expression}.{MethodName}()" : $"{ContainingType}.{MethodName}({expression})";
}
