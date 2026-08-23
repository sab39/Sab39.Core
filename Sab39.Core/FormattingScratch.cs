// TEMPORARY - the annotated source material behind Docs\csharp-style.md.
//
// Sections A-T have been answered; the inline comments below are those answers, and the write-up
// in Docs\csharp-style.md is what was made of them. That document is now canonical - this file is
// kept for the worked examples and the rejected forms, which the prose can only summarise.
//
// Sections U-Z are NOT yet answered and are the remaining input:
//   U. comments and XML docs      V. preprocessor and #region
//   Z. line length, wrapping of long signatures / conditions / argument lists, ternary layout,
//      one-type-per-file - deliberately NOT editorconfig-expressible. Those answers feed
//      ~\.claude\CLAUDE.md rather than .editorconfig.
//
// Note that this file deliberately CONTAINS rejected forms, several of them commented out with the
// reason attached. It is not an exemplar and will not be clean under the finished ruleset; the
// examples in Docs\csharp-style.md are the ones to copy.
//
// Gated behind TESTING_FORMATTING so it never affects a normal build. To let the formatter and the
// IDE analyzers see it (IDE diagnostics do not run inside inactive regions):
//   dotnet build C:\Code\Sab39.Core\Sab39.Core.slnx -t:Rebuild -p:DefineConstants=TESTING_FORMATTING -p:TreatWarningsAsErrors=false
#if TESTING_FORMATTING
#pragma warning disable CA1822, CS0169, CS0219, CS0414, CS0649, CS8321, IDE0044, IDE0051, IDE0052, IDE0059, IDE0060

// ============================================================================================
// A. USINGS - placement, sorting, grouping
//    Knobs: csharp_using_directive_placement, dotnet_sort_system_directives_first,
//           dotnet_separate_import_directive_groups
//    Reorder / regroup these into the order you want. Do you want System first? A blank line
//    between System.* and everything else? Aliases at the end?
// ============================================================================================

using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.Text;

using Microsoft.Win32.SafeHandles;

using Widgets = System.Collections.Generic.List<int>;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

// ============================================================================================
// B. NAMESPACE - file-scoped vs block-scoped
//    Knob: csharp_style_namespace_declarations
//    (A) is here; (B) is the block form. Assume (A) unless you say otherwise.
// ============================================================================================

namespace Sab39.Core;

// ============================================================================================
// C. TYPE DECLARATIONS - brace placement, base list, generic constraints
//    Knobs: csharp_new_line_before_open_brace, space_before_colon_in_inheritance_clause,
//           space_after_colon_in_inheritance_clause
// ============================================================================================

public interface IThing
{
    int Id { get; }

    string Describe(int depth);
}

public abstract class ThingBase : IThing
{
    public abstract int Id { get; }

    public abstract string Describe(int depth);
}

// Where does the constraint go, and how is a long base list wrapped?
// No strict criteria on how a base list is wrapped when it's long enough _by itself_ to need wrapping, although
// I think I'd lean to one-type-per-line in that case.
public sealed class Registry<TKey, TValue>
    : Dictionary<TKey, TValue>, IReadOnlyCollection<KeyValuePair<TKey, TValue>>
    where TKey : notnull
    where TValue : class, new()
{
    public TValue GetOrAdd(TKey key)
    {
        if (!TryGetValue(key, out var existing))
        {
            TValue created = new();
            Add(key, created);
            return created;
        }

        return existing;
    }
}

// ============================================================================================
// D. MEMBER ORDER, MODIFIERS, ACCESSIBILITY
//    Knobs: csharp_preferred_modifier_order, dotnet_style_require_accessibility_modifiers,
//           dotnet_style_readonly_field, csharp_prefer_static_local_function,
//           dotnet_style_predefined_type_for_locals_parameters_members,
//           dotnet_style_predefined_type_for_member_access, dotnet_style_qualification_for_*
//    Reorder the members into the order you want members declared in. Fix the modifier
//    ordering. Decide on int vs Int32 and on this./ThisType. qualification.
// ============================================================================================
// Class should be sealed by default, but this one can't be because it has a virtual method
public class MembersAndModifiers
{
    public const int MaxDepth = 8;

    private static readonly string[] defaults = ["a", "b"];

    private int count;
    private string name = "unset";

    // Empty default constructor - omit it
    // public MembersAndModifiers()
    // {
    // }

    public int Count => count;

     // Genuinely empty block all on one line
     // Alternatively multiline with braces and a comment
     // Don't omit implicit "private"
    private static void Helper() { }

    private static async Task<int> BadlyOrderedModifiersAsync() => await Task.FromResult(1);

    protected virtual void OnChanged()
    {
    }

    public void Qualification()
    {
        // Explicit this. or not?
        // 'this' for private fields/properties since their naming convention doesn't distinguish them from locals
        this.count = 1;
        count = 2;

        // int/string/bool or Int32/String/Boolean? Same question for static member access.
        // var for the type declarations, but always the keyword otherwise. List<int> etc.
        var explicitType = 3;
        var predefined = 4;
        var parsed = int.Parse("5");
        var parsedPredefined = int.Parse("6");
    }
}

// ============================================================================================
// E. CONSTRUCTORS
//    Knobs: csharp_style_prefer_primary_constructors,
//           csharp_style_allow_blank_line_after_colon_in_constructor_initializer_experimental
// ============================================================================================

// (A) primary constructor
// Primary constructor when the constructor would be public, but don't default to a public constructor
public sealed class Point(int x, int y)
{
    public int X { get; } = x; // Primary ctor param captures only in initializers (and maybe other ctors), never otherwise.

    public int Y { get; } = y;
}

// (B) classic constructor - note the : base() / : this() placement and wrapping
public sealed class Segment
{
    private readonly Point start;
    private readonly Point end;

    public Segment(Point start, Point end)
    {
        this.start = start;
        this.end = end;
    }

    public Segment(int x, int y)
        : this(new Point(x, y), new Point(0, 0))
    {
    }

    public Segment(int size)
        : this(size, size)
    {
    }
}

// ============================================================================================
// F. PROPERTIES
//    Knobs: dotnet_style_prefer_auto_properties, csharp_style_expression_bodied_properties,
//           csharp_style_expression_bodied_accessors, csharp_style_prefer_readonly_struct,
//           csharp_new_line_before_open_brace (accessors), csharp_prefer_simple_using_statement
// ============================================================================================

public class Properties
{
    // Auto, expression-bodied, block-bodied, single-line accessors, and the C# 14 'field'
    // keyword. Which of these forms do you want to see where?
    public int Auto { get; set; }

    public int InitOnly { get; init; }

    public required string Required { get; set; }

    public int ExpressionBodied => 42;

    public string LongSingleLineExpression
        => "Something quite long that wouldn't fit on the same line with the declaration";

    // Use `field` keyword when possible
    // All on one line like this is if the accessors are short and trivial
    public int SingleLineAccessors { get => backing; set => backing = value; }

    // One-line per accessor - better when the accessors are one line but not completely trivial
    public int SingleLinePairAccessors
    {
        get => backing;
        set => backing = value;
    }

    // Block accessors - only for more than one line bodies or if `=>` can't be used
    public int BlockAccessors
    {
        get
        {
            backing += 1;
            return backing;
        }

        set
        {
            Console.WriteLine("Updated");
            backing = value;
        }
    }

    // Also okay is if one of the accessors is a single line and the other is a block.

    // if it's literally `get => field;` or `set => field = value;` then it collapses to just `get;` or `set;` respectively
    public int UsingFieldKeyword
    {
        get;
        set => field = value < 0 ? 0 : value;
    }

    public string this[int index] => index.ToString();

    private int backing;
}

// ============================================================================================
// G. METHODS AND EXPRESSION BODIES
//    Knobs: csharp_style_expression_bodied_methods / _constructors / _operators /
//           _local_functions / _lambdas (true | false | when_on_single_line)
// ============================================================================================

public class Methods
{
    public int Short() => 1;

    // Short blocks sometimes okay
    public int ShortBlockBodied()
    {
        // Generally expression-bodied preferred, unless like here there's an intermediate comment.
        return 1;
    }

    // A one-liner that doesn't fit on one line - block, or wrapped expression body?
    public string LongExpression(string first, string second, string third)
        => string.Join(", ", first, second, third).Trim().ToUpperInvariant();

    public static Methods operator +(Methods left, Methods right) => left;

    public void WithLocalFunction()
    {
        var result = twice(3);

        int twice(int value) => value * 2;

        static int thrice(int value)
        {
            // without a comment this would become expression-bodied
            return value * 3;
        }
    }
}

// ============================================================================================
// H. CONTROL FLOW AND BRACES  *** the one we talked about ***
//    Knobs: csharp_prefer_braces (true | false | when_multiline),
//           csharp_style_allow_embedded_statements_on_same_line_experimental
//    Mark each of these OK / NOT OK. The interesting pair is 3 vs 4.
// ============================================================================================

public class Braces
{
    private bool condition;

    public void Cases(int value)
    {
        // 1. braces, multi-line body
        if (condition)
        {
            Log("a");
            Log("b");
        }

        // 2. braces, single-line body
        // Acceptable, doesn't need fixing, but usually if this short I'd write it as a oneliner
        if (condition)
        {
            Log("c");
        }

        // 3. no braces, embedded statement on the SAME line
        // Yes, good
        if (condition) Log("d"); 

        // 4. no braces, embedded statement on the NEXT line
        // NOPE. And it's red-squiggling from your analyzer already, awesome!
        if (condition)
            Log("e");

        // 5. same question for loops
        // Acceptable but the bar for how trivial the expression has to be is subjectively higher because there's more noise inside the parens.
        foreach (var item in defaults) Log(item);

        // Absolutely not, this needs braces. And again already red-squiggled!
        for (var i = 0; i < 10; i++)
            Log(i.ToString());


        // Fine, especially with a trivial condition like this.
        while (condition) Log("f");

        // 6. and for the statements that are conventionally allowed to stack
        // Use the newer block-scoped using to avoid the problem in general, but
        // if nested usings need to end before the end of a block then they do get nested
        // blocks, not stacking.
        using StringWriter scope = new();
        using StringWriter other = new();
        Log("g");

        // Ooh hadn't thought about lock, I think lock should never allow oneline form
        // because the semantics of an "open" and "close" are so critical to its purpose,
        // and because it should stand out. Same thing for unsafe if I ever use that
        lock (gate)
        {
            Log("h");
        }

        // 7. guard clauses specifically - is this the exception that proves the rule?
        if (value < 0) return;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);

        // but if I stop being a smartarse about your choice of example, yes, single-line is correct here and an intermediate newline would still be wrong.
        if (value > 100) throw new ArgumentOutOfRangeException(nameof(value));
    }

    // ------------------------------------------------------------------------------------
    // I. else / catch / finally placement
    //    Knobs: csharp_new_line_before_else, csharp_new_line_before_catch,
    //           csharp_new_line_before_finally
    // ------------------------------------------------------------------------------------

    public void Chains(int value)
    {
        if (value == 0)
        {
            Log("zero");
        }
        else if (value > 0)
        {
            Log("positive");
        }
        else
        {
            Log("negative");
        }

        // "cuddled" variants - delete whichever style loses
        if (value == 0) {
            Log("zero");
        } else {
            Log("other");
        }

        try
        {
            Log("try");
        }
        catch (InvalidOperationException ex) when (ex.Message.Length > 0)
        {
            Log("catch");
        }
        finally
        {
            Log("finally");
        }
    }

    private static readonly string[] defaults = ["a", "b"];
    private readonly object gate = new();

    private static void Log(string message)
    {
    }
}

// ============================================================================================
// J. SWITCH
//    Knobs: csharp_indent_switch_labels, csharp_indent_case_contents,
//           csharp_indent_case_contents_when_block, csharp_style_prefer_switch_expression,
//           csharp_style_prefer_pattern_matching
// ============================================================================================

public class Switches
{
    public string Statement(int value)
    {
        switch (value)
        {
            case 0: return "zero";

            case 1:
            case 2:
                return "small";

            case > 100:
            {
                // This is an obscure one that I've not actually run into enough to have a strong opinion on,
                // but on first glance this is how I think I'd do it.
                var scaled = value / 100;
                return $"big:{scaled}";
            }

            default: return "other";
        }
    }

    public string Expression(object value)
        => value switch // Always newline for a switch, otherwise the `=> value switch` can get lost and it just looks like the braces open a normal method body
        {
            null => "null",
            int i when i < 0 => "negative",
            int i when i > 100 => "big",
            Level.Low or Level.High => "level",
            string { Length: 0 } => "empty",
            string s => s,
            _ => "other", // YES to the trailing comma
        };

    // Same expression, different layout - which?
    // Single line acceptable for a case as simple as this, although I'd probably use `is null ? "null" : "other"` instead
    public string ExpressionAlt(object value)
        => value switch { null => "null", _ => "other" }; 
}

// ============================================================================================
// K. SPACING
//    Knobs: csharp_space_after_cast, csharp_space_after_keywords_in_control_flow_statements,
//           csharp_space_between_method_declaration_parameter_list_parentheses,
//           csharp_space_between_method_declaration_empty_parameter_list_parentheses,
//           csharp_space_between_method_declaration_name_and_open_parenthesis,
//           csharp_space_between_method_call_parameter_list_parentheses,
//           csharp_space_between_method_call_empty_parameter_list_parentheses,
//           csharp_space_between_method_call_name_and_opening_parenthesis,
//           csharp_space_after_comma, csharp_space_before_comma, csharp_space_after_dot,
//           csharp_space_before_dot, csharp_space_after_semicolon_in_for_statement,
//           csharp_space_before_semicolon_in_for_statement, csharp_space_around_declaration_statements,
//           csharp_space_before_open_square_brackets, csharp_space_between_empty_square_brackets,
//           csharp_space_between_square_brackets,
//           csharp_space_around_binary_operators (before_and_after | none | ignore)
//    These are all defaulted sanely already. Only touch what you actually want different.
// ============================================================================================

public class Spacing
{
    public int Method(int first, int second)
    {
        var cast = (int)3.5;
        var sum = first + second * 2;
        var compare = first < second && second > 0;
        var call = Method(1, 2);
        var noArgs = Empty();
        int[] items = [1, 2, 3]; // Collection expression not legacy array initializer
        var indexed = items[1]; // Indexing directly into a collection after creating it is unclear to read
        var lambda = (int x) => x + 1;

        for (var i = 0; i < 10; i++)
        {
        }

        return sum;
    }

    public int Empty() => 0;
}

// ============================================================================================
// L. BLANK LINES
//    Knobs: csharp_style_allow_multiple_blank_lines_experimental,
//           csharp_style_allow_statement_immediately_after_block_experimental,
//           csharp_style_allow_blank_lines_between_consecutive_braces_experimental,
//           dotnet_style_allow_multiple_blank_lines_experimental
//    Blank line after an opening brace? Before a closing brace? Between members? Between the
//    last statement of a block and the statement after it?
// ============================================================================================

public class BlankLines
{
    public void Method()
    {
        var a = 1;

        if (a > 0)
        {
            var b = 2; // Pointless of course, `b` is out of scope literally everywhere
        }

        var c = 3;

        if (a > 0)
        {
            var d = 4;
        }

        var e = 5;
        var f = 6;
    }
}

// ============================================================================================
// M. PARENTHESES AND OPERATORS
//    Knobs: dotnet_style_parentheses_in_arithmetic_binary_operators,
//           dotnet_style_parentheses_in_relational_binary_operators,
//           dotnet_style_parentheses_in_other_binary_operators,
//           dotnet_style_parentheses_in_other_operators
//    always_for_clarity | never_if_unnecessary. Which of these read better?
// ============================================================================================

public class Parens
{
    public void Cases(int a, int b, int c, bool p, bool q, bool r)
    {
        var clear = a + (b * c);
        var bare = a + b * c;

        var clearBool = (p && q) || r;
        //var bareBool = p && q || r; nope

        var clearRel = (a < b) == p;
        // var redundant = (a); nope unless there's a very good reason why that would make it clearer
    }
}

// ============================================================================================
// N. NULL HANDLING AND PATTERNS
//    Knobs: dotnet_style_null_propagation, dotnet_style_coalesce_expression,
//           csharp_style_conditional_delegate_call, csharp_style_throw_expression,
//           csharp_style_prefer_null_check_over_type_check,
//           csharp_style_prefer_not_pattern, csharp_style_prefer_extended_property_pattern,
//           csharp_style_inlined_variable_declaration, csharp_style_deconstructed_variable_declaration
// ============================================================================================

public class NullsAndPatterns
{
    private event EventHandler? Changed;

    public string Cases(string? input, IThing? thing)
    {
        var length = thing?.Describe(0)?.Length ?? 0;

        var name = input ?? "default";
        // var nameLong = input != null ? input : "default"; nah

        Changed?.Invoke(this, EventArgs.Empty);

        var isNull = thing is null;
        var isNotNull = thing is not null;
        // var isNotNullOld = !(thing is null); ew

        if (input is { Length: > 0 } text) return text; // formatting is fine but !string.IsNullOrEmpty(text) for this use case

        if (int.TryParse(input, out var parsed)) return parsed.ToString(); // yep

        var (x, y) = GetPair();

        // _ = input ?? throw new ArgumentNullException(nameof(input)); double ew
        ArgumentNullException.ThrowIfNull(input);

        return name;
    }

    private static (int X, int Y) GetPair() => (1, 2);
}

// ============================================================================================
// O. LAMBDAS, DELEGATES, LOCAL FUNCTIONS
//    Knobs: csharp_style_expression_bodied_lambdas, csharp_prefer_static_anonymous_function,
//           csharp_style_prefer_method_group_conversion, csharp_style_unused_value_*
// ============================================================================================

public class Lambdas
{
    public void Cases(List<int> values)
    {
        var doubled = values.Select(v => v * 2);
        //var doubledStatic = values.Select(static v => v * 2); // I _wish_ I were conscientious enough for this but no, readability cost isn't worth it unless it's profiled or proven perf-critical
        var printed = values.Select(v => $"{v}"); // nicer than ToString() and nullsafe
        var methodGroup = values.Select(Describe); // yes, if Describe already exists independently or is complicated
        // Not values.Select(v => Describe(v)) except in the rare situations where the subtly different semantics matter

        // Multi-line lambda passed as an argument - brace placement and closing-paren placement
        // yep
        var mapped = values.Select(v =>
        {
            var scaled = v * 2;
            return scaled.ToString();
        });

        //var mappedAlt = values.Select( // nope
        //    v =>
        //    {
        //        return v.ToString();
        //    });

        var noArgs = () => Console.WriteLine("x"); // lambdas natural type to Action and Func these days
        TwoArgFunc twoArgs = (a, b) => a + b; // if it's not Action/Func then this works
        var typedArgs = (int a, int b) => a + b; // otherwise this is nicer
    }
    private delegate int TwoArgFunc(int a, int b);

    private static string Describe(int value) => $"{value}";
}

// ============================================================================================
// P. INITIALIZERS AND COLLECTION EXPRESSIONS
//    Knobs: dotnet_style_object_initializer, dotnet_style_collection_initializer,
//           dotnet_style_prefer_collection_expression, csharp_new_line_before_members_in_object_initializers,
//           csharp_new_line_before_members_in_anonymous_types,
//           csharp_new_line_between_query_expression_clauses
//    Trailing commas? Where does the closing brace go? One member per line always?
// ============================================================================================

public class Initializers
{
    public void Cases()
    {
        Point inline = new(1, 2);

        Registry<string, List<int>> registry = new() // Really I don't have a good answer for this one, waiting on dictionary expressions
        {
            ["a"] = [1, 2, 3],
            ["b"] = [], // YES to the trailing comma
        };

        var anon = new { Name = "x", Size = 1 }; // acceptable if it's short like this

        var anonMultiline = new // generally better
        {
            Name = "x",
            Size = 1, // YES to the trailing comma
        };

        int[] array = [1, 2, 3];
        List<string> list = ["a", "b"];
        //List<string> listOld = new List<string> { "a", "b" }; ick

        int[] spread = [.. array, 4, 5];

        int[][] jagged = // haven't used jagged or multidimensional arrays in a while but this is probably how I'd do jagged
        [
            [1, 2],
            [3, 4],
        ];
    }
}

// ============================================================================================
// Q. LINQ QUERY SYNTAX
//    Knob: csharp_new_line_between_query_expression_clauses
//    Do you use query syntax at all? If never, say so and it stops mattering.
// ============================================================================================

public class Queries
{
    public void Cases(List<int> values)
    {
        // Query syntax preferred for something like this where multiple clauses apply and it's clean
        var query = from v in values
                    where v > 0
                    orderby v descending
                    select v * 2;

        // Fluent syntax preferred when it's simple, especially when it avoids saying "select" at all
        var oneLine = values.Where(v => v > 0);

        // Query syntax also good for when multiple variables get involved, like
        // from a in thing1
        // where a.Whatever
        // from b in thing2
        // select (a, b);
        // Or when "let" or the query syntax version of "group by" or "join" make what's going on clearer than lambdas would

        // General rule - go for whichever one expresses the intent more cleanly on a case-by-case basis

        // These two are the same as the first one so I'd go for query syntax instead
        //var fluent = values.Where(v => v > 0).OrderByDescending(v => v).Select(v => v * 2);

        //var fluentWrapped = values
        //    .Where(v => v > 0)
        //    .OrderByDescending(v => v)
        //    .Select(v => v * 2);
    }
}

// ============================================================================================
// R. ATTRIBUTES
//    No editorconfig knob for these - but the formatter does respect what you write, and
//    CLAUDE.md can carry the preference. Combined [A, B] or separate lines?
// ============================================================================================

public class Attributes
{
    [Obsolete("one")]
    [Conditional("DEBUG")]
    public void Separate()
    {
    }

    [Obsolete("two"), System.Diagnostics.Conditional("DEBUG")] // nope, that's weird
    public void Combined()
    {
    }

    public void Parameters([AllowNull] string value)
    {
    }
}

// ============================================================================================
// S. STRINGS
//    Knobs: csharp_style_prefer_utf8_string_literals, dotnet_style_prefer_simplified_interpolation
// ============================================================================================

public class Strings
{
    public void Cases(int value, string name)
    {
        var interpolated = $"value={value}, name={name}";
        // var concatenated = "value=" + value + ", name=" + name; // flashbacks to the early aughts, ugh
        // var formatted = string.Format("value={0}", value); // flashbacks to reading _other people's_ code in the early aughts, double ugh
        // var redundantToString = $"value={value.ToString()}"; // flashbacks to... actually, code I was working on a month ago at work and it was awful

        // all of these are good
        var verbatim = @"C:\Code\Sab39.Core";

        var raw = """
            {
                "key": "value"
            }
            """;

        var rawInterpolated = $$"""
            { "value": {{value}} }
            """;
    }
}

// ============================================================================================
// T. RECORDS, STRUCTS, ENUMS, DELEGATES
// ============================================================================================

// All of these are fine and I can see myself using any of them
public record Positional(int X, int Y);

public record Bodied
{
    public int X { get; init; }

    public int Y { get; init; }
}

public readonly record struct Small(int Value);

public readonly struct Coordinate(double latitude, double longitude)
{
    public double Latitude { get; } = latitude; // capturing in the initializer rather than in the method body

    public double Longitude { get; } = longitude;
}

public enum Level // If the numeric values matter yes
{
    None = 0,
    Low = 1,
    High = 2,
}

public enum Compact { None, Low, High } // If there are only a few values and the numeric values are irrelevant

[Flags]
public enum Options // yep
{
    None = 0,
    First = 1 << 0,
    Second = 1 << 1,
    Both = First | Second,
}

public delegate int Transform(int value);

// ============================================================================================
// U. COMMENTS AND DOCS
//    Knob: dotnet_diagnostic.CS1591 / documentation requirements; also file_header_template.
//    Do you want a file header on every file? XML docs required on public members?
// ============================================================================================

/// <summary>
/// Multi-line XML doc.
/// </summary>
public class Documented
{
    /// <summary>Single-line XML doc.</summary>
    public int Value { get; set; }

    // Ordinary comment, aligned with the code it describes.
    public void Method()
    {
        // Leading comment.
        var a = 1; // Trailing comment.

        /* block comment */
    }
}

// ============================================================================================
// V. PREPROCESSOR AND REGIONS
//    Knob: csharp_indent_preprocessor_directives (via indent settings), plus whether #region
//    is allowed at all.
// ============================================================================================

public class Preprocessor
{
    public void Method()
    {
#if DEBUG
        var debugOnly = 1;
#endif

        #region Indented region
        var inRegion = 2;
        #endregion
    }
}

// ============================================================================================
// Z. NOT EXPRESSIBLE IN .EDITORCONFIG
//    The formatter can't enforce any of these, but they're the ones that most affect how code
//    reads. Preferences here go in CLAUDE.md so hand-written code follows them.
// ============================================================================================

public class NotEnforceable
{
    // Z1. Max line length. Is there one? 100? 120? none?
    public void AVeryLongSignature(string firstParameter, string secondParameter, string thirdParameter, string fourthParameter)
    {
    }

    // Z2. How is a long signature wrapped when it exceeds it?
    public void WrappedOnePerLine(
        string firstParameter,
        string secondParameter,
        string thirdParameter)
    {
    }

    public void WrappedAligned(string firstParameter,
                               string secondParameter,
                               string thirdParameter)
    {
    }

    public void Cases(bool condition, int a, int b)
    {
        // Z3. Ternary layout when it doesn't fit
        var inline = condition ? a : b;

        var wrapped = condition
            ? a
            : b;

        var wrappedAlt = condition ?
            a :
            b;

        // Z4. Long boolean conditions - operator at end of line or start of next?
        if (a > 0 &&
            b > 0 &&
            condition)
        {
        }

        if (a > 0
            && b > 0
            && condition)
        {
        }

        // Z5. Long argument lists at a call site
        AVeryLongSignature("first", "second", "third", "fourth");

        AVeryLongSignature(
            "first",
            "second",
            "third",
            "fourth");

        // Z6. Blank line between logically-grouped statements, or dense blocks?
        var step1 = a + 1;
        var step2 = step1 * 2;

        var result = step2 - b;
    }

    // Z7. Member ordering within a type: fields/ctors/properties/methods? public before
    //     private? interface implementations grouped? Section D has one possible order in it -
    //     rewrite it into yours.

    // Z8. One type per file, or small related types together?
}

#pragma warning restore CA1822, CS0169, CS0219, CS0414, CS0649, CS8321, IDE0044, IDE0051, IDE0052, IDE0059, IDE0060
#endif
