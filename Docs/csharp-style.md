# C# style

House style for `Sab39.*`. This is the *story* — the judgement calls and the reasons behind them.
The mechanically enforceable subset lives in `.editorconfig`, and the two rules that aren't
expressible there live in `Sab39.Core.Analyzers` (SAB0001, SAB0002). Where this doc and a tool
disagree, this doc is what was meant.

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again.

That gap is a backlog, not a settlement. Several rules below are stated more strongly than anything
currently enforces them, because the tooling can't express the condition rather than because the
rule is soft — those are collected under "Wanted but not enforced" at the end. Encoding more of
them as custom analyzers, the way SAB0001 and SAB0002 already are, is a standing option that hasn't
been taken up yet.

**What's written here is decided. Silence is not.** Where this doc says nothing, how the tooling
currently behaves is not evidence of how it's meant to behave — it's just where the setup happens
to have got to.

**The glaring case is analyzer selection and diagnostic severity.** Most of `.editorconfig` and
most of this doc are deliberate; which analyzers run, and at what severity, emphatically is not.
Expect considerably more to be enabled than is today, some `WarningsNotAsErrors` and `NoWarn`
carve-outs to appear, and more custom analyzers in the vein of SAB0001 and SAB0002 wherever
`.editorconfig` can't express what's actually wanted. Warnings-as-errors itself is staying. A
formatter pass is expected too — `dotnet format` on build, on save, on commit, or as a tooling
hook — with only its least-annoying home still undecided.

The practical consequence, and the reason this is worth stating: **a clean build does not mean the
code matches house style, and a diagnostic that isn't currently firing is not one that has been
decided against.** Read the rules here. Don't infer them from what the compiler lets through.

Derived from the annotated pass over `Sab39.Core\FormattingScratch.cs`, sections A–T. Section
letters are referenced below where it's useful to go back and look at the example.

Two themes run through most of what follows, and predict the answer more often than any individual
rule does:

- **Line breaks are a signal.** A construct that fits on one line is being called trivial. Spread it
  over several and you're saying it has parts worth looking at separately. Most of the layout rules
  here are that idea applied to a specific construct.
- **A comment changes the shape of the code.** Once something needs explaining mid-body it stops
  being a one-liner, and the syntax should follow.

---

## Naming

- **`camelCase`, no leading underscore**: private fields, private properties, parameters, locals.
- **Local functions are `camelCase` too** — they're locals, not members. `int twice(int value)`,
  not `Twice`.
- **`PascalCase`**: everything else — public and internal members, types, namespaces, events, enum
  members.
- **`IPascalCase`** for interfaces, **`TPascalCase`** for type parameters. Bare `T` is fine.

Two carve-outs from "private means camelCase", one taken and one deliberately not:

- **Constants stay PascalCase even when private.** A `const` is a named literal rather than state,
  and PascalCase constants are near-universal even in codebases that camelCase their fields. This
  is a judgement call rather than something stated — one rule in `.editorconfig` reverses it.
- **`static readonly` does *not* get that exemption** and stays camelCase when private, matching
  `private static readonly string[] defaults` as originally written.

The absent underscore has a direct consequence, below.

## `this.`

**Qualify field access with `this.`** Not for style symmetry — because the naming convention
deliberately doesn't distinguish fields from locals, so `this.` is the only thing left carrying
that information. Having given up the prefix, the qualifier does its job.

Private properties are camelCase too and carry exactly the same ambiguity, so ideally they'd be
qualified as well. They aren't, because the option can't filter by accessibility: turning it on
would demand `this.` on public property access from inside the type. Private properties are rare
next to the usual private-field-wrapped-by-a-public-property arrangement, so a rule aimed at the
rare case would tax the common one for no benefit. Properties are therefore left unqualified, and
the rule that was actually wanted goes on the analyzer pile.

Methods and events don't need it — they're PascalCase, so nothing collides.

## `var` and type names

- `var` for every local declaration, *except* object creation, which names the type on the left and
  target-types the `new`: `Point p = new(1, 2)`. Enforced by SAB0001; see `Docs/WIP/core-setup.md`
  for why that carve-out needs an analyzer.
- Everywhere a type is actually spelled — parameters, returns, fields, static member access — use
  the keyword: `int`, `string`, `bool`, and `int.Parse` rather than `Int32.Parse`.

## Types

- **Seal by default.** Unsealed is a decision, and needs a reason present in the type — a `virtual`
  member, or an intended derived type.
- Accessibility is always explicit. `private` is never left implicit just because it's the default;
  a reader shouldn't have to know the defaulting rules to read the declaration.

  **Public interface members are the exception.** The rule is about not having to know the
  defaulting rules — and for an implicitly-public interface member there is no rule to know,
  because there was never another possibility. `public` there is noise, not information.
  `dotnet_style_require_accessibility_modifiers = for_non_interface_members` encodes exactly this,
  so the carve-out is enforced rather than merely intended. Interface members that are
  `private`, `protected` or `static` are still covered, which is the case where a reader
  genuinely can't guess.
- Modifier order follows the conventional `private static async`, not `async static`.

A long base list moves to its own line with a leading colon, and the constraints follow it:

```csharp
public sealed class Registry<TKey, TValue>
    : Dictionary<TKey, TValue>, IReadOnlyCollection<KeyValuePair<TKey, TValue>>
    where TKey : notnull
    where TValue : class, new()
```

If the base list is long enough to need wrapping *by itself*, one type per line. (Soft preference —
this hasn't come up often enough to be firm.)

## Constructors

- **Primary constructor when the constructor would be public** — but don't reach for a public
  constructor just because the primary form is available. The order of reasoning is: decide the API
  first, then use the primary form if it fits.
- **Primary constructor parameters are captured in initializers only** — `public int X { get; } = x;`
  — never referenced from a method body. A parameter that's silently alive for the whole type is a
  field wearing a disguise; capturing it once at the top makes the storage explicit.

  Both halves of this are enforced. IDE0290 fires only on `public` constructors, so it encodes
  "would have been public" exactly, and its fix keeps the fields and initialises them from the
  parameters (`private readonly int start = start;`) rather than letting bodies reference the
  parameters directly. The fields shadow the parameters, so the capture rule holds by construction.
- Empty default constructors are omitted entirely.
- A constructor initializer goes on its own line, indented:

  ```csharp
  public Segment(int x, int y)
      : this(new Point(x, y), new Point(0, 0))
  {
  }
  ```

## Properties

Use the `field` keyword wherever it removes a backing field. The accessor form scales with how much
the accessors are actually doing:

```csharp
public int Auto { get; set; }                                    // nothing to say
public int ExpressionBodied => 42;                               // computed, no setter
public int Trivial { get => backing; set => backing = value; }   // short and trivial: one line
public int NotQuiteTrivial                                       // one line each, but worth reading
{
    get => backing;
    set => backing = value;
}
public int Complex                                               // multi-line, or '=>' won't do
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
```

Mixing is fine and often right — one accessor a single line, the other a block.

**A trivial accessor collapses to nothing.** If an accessor is literally `get => field;` or
`set => field = value;`, write `get;` / `set;`:

```csharp
public int Clamped
{
    get;
    set => field = value < 0 ? 0 : value;
}
```

A long expression body wraps with the `=>` leading the continuation line:

```csharp
public string LongSingleLineExpression
    => "Something quite long that wouldn't fit on the same line with the declaration";
```

## Methods and expression bodies

Expression-bodied by default. Two things pull a method back to a block:

1. The body genuinely needs more than one statement.
2. **There's a comment that has to sit inside it.** A comment above an expression body reads as
   commentary on the whole method; a comment that belongs to the `return` needs a block to live in.
   That's the entire reason `ShortBlockBodied` and the `thrice` local function in section G are
   blocks rather than one-liners — without their comments both would collapse.

Long expression bodies wrap the same way properties do, with a leading `=>`.

Genuinely empty bodies go on one line: `private static void Helper() { }`. An empty body that needs
explaining gets braces and the comment.

## Braces and control flow

**The rule, enforced by SAB0002:** braces may be omitted only when the whole construct is on one
line. An `if`/`else` chain counts as one construct, and braces are all-or-nothing across it.

```csharp
if (condition) Log("d");        // fine
if (condition)                  // never
    Log("e");
```

Beyond the hard rule, whether to *use* the one-line form is judgement:

- **`if` with a trivial condition and a trivial body**: yes. Guard clauses are the canonical case —
  `if (value < 0) return;`.
- **`while`**: fine, especially with a trivial condition.
- **`foreach`**: allowed, but the bar for the body is subjectively higher — there's already more
  noise inside the parens, so the line has less room left before it stops being scannable.
- **`lock`: never.** Not a formatting preference. The open and close *are* the semantics, and a
  `lock` should stand out from the code around it rather than blend into a line. Same for `unsafe`,
  if it ever comes up.

### `using`

Prefer the declaration form and let scope do the work:

```csharp
using StringWriter scope = new();
using StringWriter other = new();
```

This sidesteps stacked `using` statements entirely, which is why SAB0002 doesn't need to exempt
them. When a resource genuinely has to be released before the end of the block, that's a real nested
scope, and it gets real nested braces — not stacking.

### Argument validation

Prefer the framework's throw helpers over hand-rolled checks:
`ArgumentNullException.ThrowIfNull(input)`, `ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100)`.

## Throw expressions

**Throw expressions are good** and used freely — `get => throw new NotImplementedException();`,
`value switch { ..., _ => throw new UnreachableException() }`, and
`CallSomething(thing ?? throw new ArgumentNullException(nameof(thing)));` are all fine.

What's rejected is narrower and worth stating separately, because it isn't about `throw` at all:

```csharp
_ = input ?? throw new ArgumentNullException(nameof(input));   // no
```

**Don't use a discard to force an expression into statement position.** `_ =` is there for
genuinely discarding a value you didn't want, not as a syntactic crowbar for using an expression
form where a statement is what's needed. When the result is being thrown away to get a side effect,
write the statement — here, `ArgumentNullException.ThrowIfNull(input)`.

## `switch`

A `case` whose body is one simple statement goes on the label's line. Otherwise the body is indented
under it, and stacked labels share one body:

```csharp
switch (value)
{
    case 0: return "zero";

    case 1:
    case 2:
        return "small";

    case > 100:
    {
        var scaled = value / 100;
        return $"big:{scaled}";
    }

    default: return "other";
}
```

The braced-case layout (brace aligned with the label, contents indented inside) is a first-instinct
answer rather than a settled one — it hasn't come up often enough to be sure.

**Switch expressions put `=> value switch` on its own line.** Not arbitrary: on the signature line
the `switch` gets lost and the block below it reads like an ordinary method body.

```csharp
public string Expression(object value)
    => value switch
    {
        null => "null",
        int i when i < 0 => "negative",
        string s => s,
        _ => "other",
    };
```

A single-line switch expression is acceptable when it's genuinely that small — though at two arms a
ternary usually says it better: `value is null ? "null" : "other"`.

## Trailing commas

**Yes, everywhere a multi-line list allows one** — switch expression arms, object and collection
initializers, anonymous types, enum members.

## Null handling and patterns

- `?.` chains and `??`. Never `x != null ? x : y`.
- `Changed?.Invoke(this, EventArgs.Empty)` for events.
- `is null` / `is not null`. Never `!(x is null)`.
- `out var` inlined at the call: `if (int.TryParse(input, out var parsed))`.
- Deconstruction: `var (x, y) = GetPair();`.
- Property patterns are fine, but don't reach past a clearer BCL method to get to one —
  `!string.IsNullOrEmpty(text)` beats `input is { Length: > 0 } text` when that's what you meant.

## Parentheses

Parenthesize for clarity, but the three cases don't carry the same weight.

**Mixed `&&`/`||` unparenthesized is an error**, not a warning — the one place in this document
where a style rule is promoted that far. The justification is honest and specific: there's no
handy acronym for `&&` vs `||` precedence the way there is for arithmetic, and someone
autistic-fascinated with language minutiae, who is fastidious enough about these parens to have
never needed to know, *still doesn't know* what `a && b || c` resolves to. A rule whose author
can't evaluate the counterexample isn't a preference; the compiler should just refuse it.

```csharp
var clearBool = (p && q) || r;   // required
var bareBool = p && q || r;      // error
```

Error rather than warning is deliberate given `TreatWarningsAsErrors` is a global switch meant to
be flippable mid-refactor. This one should survive that being turned off.

- `(a < b) == p` — parenthesized. Warning.
- `a + (b * c)` — preferred, but more forgivable to omit, because everyone does know PEMDAS.
  Suggestion.
- Redundant parens around a single term, no — unless they're genuinely making something clearer.

All three report as **IDE0048**, but the per-option severity suffix separates them, which is
verified rather than assumed (the `parens-test` scratch project):

```ini
dotnet_style_parentheses_in_arithmetic_binary_operators = always_for_clarity:suggestion
dotnet_style_parentheses_in_relational_binary_operators = always_for_clarity:warning
dotnet_style_parentheses_in_other_binary_operators = always_for_clarity:error
```

**Do not also set `dotnet_diagnostic.IDE0048.severity`.** It takes precedence over all three
suffixes and flattens them to a single severity — tested, and it silently loses the error.

## Lambdas and local functions

- **`static` lambdas: no.** The allocation win doesn't pay for the reading cost — revisit only where
  it's profiled or provably perf-critical.
- `$"{v}"` in preference to `v.ToString()` — shorter and null-safe.
- Method group conversion (`values.Select(Describe)`) when the method already exists independently
  or is complicated enough to want a name. Not `v => Describe(v)`, except in the rare cases where
  the difference in capture/eval semantics is the point.
- A multi-line lambda argument opens on the call line and closes with `});`:

  ```csharp
  var mapped = values.Select(v =>
  {
      var scaled = v * 2;
      return scaled.ToString();
  });
  ```

  Not the variant that puts the lambda on its own line below the open paren.
- Let lambdas take their natural type: `var noArgs = () => Console.WriteLine("x");`,
  `var typedArgs = (int a, int b) => a + b;`. Name a delegate type only when the target genuinely
  isn't `Action`/`Func`, and then declare the variable with it.

## Collections and initializers

- Collection expressions, always: `int[] array = [1, 2, 3];`, `List<string> list = ["a", "b"];`.
  Never `new List<string> { "a", "b" }`, never a legacy array initializer.
- Spreads: `int[] spread = [.. array, 4, 5];`.
- Jagged arrays get the collection-expression layout, opening bracket on its own line:

  ```csharp
  int[][] jagged =
  [
      [1, 2],
      [3, 4],
  ];
  ```

- Short anonymous types on one line are acceptable; multi-line is generally better.
- **Don't index straight into a collection you've just constructed** — split the construction out
  and index the variable.
- Dictionary initializers have no settled form yet. Waiting on dictionary expressions.

## LINQ

Both syntaxes are in use; pick whichever expresses the intent more cleanly, case by case.

**Query syntax** when several clauses apply and it stays clean, when more than one range variable is
involved, or when `let` / `group by` / `join` say it better than the lambda equivalents would:

```csharp
var query = from v in values
            where v > 0
            orderby v descending
            select v * 2;
```

**Fluent** when it's simple — especially when it avoids having to say `select` at all:
`values.Where(v => v > 0)`.

The tell is usually the `select`: if it's doing nothing, fluent was the right call.

## Strings

Interpolation, always. Not concatenation, not `string.Format`, and never `.ToString()` inside an
interpolation hole. Verbatim, raw, and interpolated-raw literals are all fine and used on merit.

## Attributes

One per line. Never combined into `[A, B]`. Import the namespace and use the short name —
`[Conditional("DEBUG")]`, not `[System.Diagnostics.Conditional("DEBUG")]`. Parameter attributes stay
inline: `void Parameters([AllowNull] string value)`.

## Extension members

**Extension blocks are slightly preferred over classic `this`-parameter extension methods**, with
real wiggle room — the classic form is clearer for some cases, and that's a reason to use it, not a
violation.

```csharp
public static class CollectionExtensions
{
    extension<T>(IReadOnlyList<T> source)
    {
        public bool Any() => source.Count > 0;
        public T First() => source[0];
    }
}
```

The block form earns the preference where it pays for itself: several extensions over the same
receiver stop repeating the parameter, and it's the only form that can add extension *properties*
and operators. A single one-off extension method gains nothing from the extra nesting.

## Records, structs, enums

All the forms — positional records, bodied records, `readonly record struct`, `readonly struct` with
a primary constructor — are in use on merit. Primary constructor parameters are captured in property
initializers, as everywhere else.

Enums get explicit values **when the values matter**:

```csharp
public enum Level { None = 0, Low = 1, High = 2 }   // written multi-line
public enum Compact { None, Low, High }             // few values, numbers irrelevant: one line
```

`[Flags]` enums use shifts, and name their combinations:

```csharp
[Flags]
public enum Options
{
    None = 0,
    First = 1 << 0,
    Second = 1 << 1,
    Both = First | Second,
}
```

## Whitespace

- Allman braces. 4 spaces, CRLF, UTF-8, final newline, no trailing whitespace.
- No blank line immediately after `{` or before `}`.
- Never two consecutive blank lines.
- **A block gets air on both sides.** A statement doesn't sit immediately below a closing brace, and
  a block isn't jammed against the statement above it.
- Consecutive simple statements are otherwise dense — blank lines separate *groups*, and only where
  there's a group to separate.
- Standard spacing throughout: space after `,` and after control-flow keywords, no space after a
  cast, spaces around binary operators.

## Usings

Alphabetical, with `System.*` first, and a blank line between groups.

Unresolved, and worth a decision rather than a default: **where namespaces sharing the current
file's top-level namespace go** — `Sab39.*` from inside `Sab39.Core`. First, second-after-`System`,
or last are all defensible. Second-after-`System` is the suggestion: it puts the two groups whose
contents you're expected to already know at the top, and lets genuinely foreign dependencies —
the ones worth noticing when they appear — sit together at the bottom where a new entry stands out.

## Member ordering

**Grouping and ordering of members follows their purpose more than their kind.** A private helper
lives next to the public method it serves; members that exist for one reason sit together
regardless of whether they're fields, properties or methods; a constant used in exactly one place
can sit next to that place.

This is in tension with wanting fields and auto-properties near the top so that shared state —
mutable state especially — stays visible together, and that tension is not resolved. Purpose-based
grouping is the tiebreaker when it's a conscious choice, and state-at-the-top wins often enough
that it isn't wrong when it does.

Honest caveat, and the reason this will never be a rule: a lot of the time this is vibes and
laziness rather than a decision. Don't reorder existing members to satisfy a principle.

---

## Wanted but not enforced

These are real rules, held as firmly as anything above. Nothing currently checks them, because
`.editorconfig` can't express the condition — each would need a custom analyzer, which is a
standing option rather than a plan.

- **Expression body unless a comment forces a block.** `csharp_style_expression_bodied_*` has no
  setting that encodes this. `true` is right about everything except comment-bearing blocks, which
  it flags and would collapse, destroying exactly the comment placement the rule exists to protect;
  `when_on_single_line` is worse, rejecting the wrapped leading-`=>` form outright. Verified both
  ways. Set to `true` at **suggestion**, so it advises correctly in the common case and is simply
  not taken where a comment is the reason for the braces.
- **Trailing commas in multi-line lists.** No knob at all.
- **Seal by default.** CA1852 only covers internal types.
- **`lock` never on one line.** SAB0002 permits it; the prohibition is stricter than the general
  rule and specific to `lock` and `unsafe`.
- **`this.` on private properties.** IDE0003/IDE0009 can't filter by accessibility, so enabling it
  for properties would apply to public ones too. Fields are enforced; properties are off entirely.
- **PascalCase on enum members.** The naming analyzer cannot see them at all — there is no
  `enum_member` kind, and neither `field` nor `*` reaches them. Verified.
- **Extension blocks preferred over classic extension methods.**

## Not yet decided

Left open deliberately rather than guessed at:

- **Where `Sab39.*` usings sort** relative to `System` and third-party namespaces — see Usings for
  the argument, but it hasn't been chosen.
- **Alias placement** within the using block.
- **`else` / `catch` / `finally` placement.** Section I's cuddled variant was left unmarked, most
  likely just overlooked. Everything else in the file is Allman and `.editorconfig` is currently
  set that way, but it hasn't actually been stated.
- **Braced-`case` layout** — brace aligned with the label rather than indented under it. Encoded,
  but on a first instinct rather than experience.
- **Sections U–Z of the scratch file** — comments and XML docs, preprocessor and `#region`, and the
  whole of Z (line length, wrapping of long signatures / conditions / argument lists, ternary
  layout, one-type-per-file). Z is where the remaining non-mechanical preferences are, and it feeds
  `~/.claude/CLAUDE.md` rather than `.editorconfig`.
