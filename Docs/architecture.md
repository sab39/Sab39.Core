# Sab39.Core — architecture

Infrastructure shared across the `Sab39.*` repos, with nothing to do with any particular domain:
house-style enforcement, source generators, small general-purpose libraries, and the build plumbing
that wires all of it into a sibling repo automatically.

Companion documents: **`csharp-style.md`** is the canonical statement of house style, of which
`.editorconfig` is the enforceable subset, and **`typed-dispatch.md`** covers the dispatch
abstractions and their two generators in full. This document covers everything else — what's in the
repo, how it's put together, and why.

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again.

---

## What's in the repo

```
Sab39.Core                     net10.0 library: Collections, Components, TypedDispatch
Sab39.Core.Analyzers           netstandard2.0 Roslyn analyzers + code fixes
Sab39.Core.CodeGen             netstandard2.0 source generators
  Analysis\                    symbol questions Roslyn doesn't answer: Symbols, Constraints, Variance
  Sync\                        the [SyncWith] generator
  TypedDispatch\Accept\        the Accept generator
  TypedDispatch\Register\      the registration generator
Utils\New-Sab39Project.ps1     repo/project scaffolding

.editorconfig                  the enforceable subset of csharp-style.md
Directory.Build.Common.props   shared build settings, imported by every repo
Directory.Build.Common.targets deliberately empty; see below
Directory.Build.props/.targets this repo's own wrappers around the Common pair
```

The two Roslyn projects target `netstandard2.0` because that's what a Roslyn component must target.
That single fact drives a chunk of the build wiring below.

---

# Build and repo infrastructure

## Directory.Build: Common file plus import

`.editorconfig` is shared by symlink; the `Directory.Build` files are **not**. Symlinking those meant
no repo, Sab39.Core included, could add its own settings without editing the shared file. Shape now:

- **`Directory.Build.Common.props`** / **`Directory.Build.Common.targets`** here — the canonical
  shared content. Never consumed directly by MSBuild; only ever reached via an import.
- **`Directory.Build.props`** / **`Directory.Build.targets`** in every repo, Sab39.Core included —
  real, non-symlinked per-repo files that do nothing but `<Import>` the matching Common file, and are
  the place any repo-specific content goes. Sab39.Core's import the sibling file directly; other
  repos import `..\Sab39.Core\Directory.Build.Common.*`.
- All four are Solution Items in `Sab39.Core.slnx`, alongside `.editorconfig` and `.gitignore`. In a
  scaffolded sibling repo, Solution Items are `.gitignore` plus the two wrappers — everything that
  repo genuinely owns. Its `.editorconfig` is left out, being a symlink to this repo's copy.

Two sharing mechanisms side by side, which is deliberate: `.editorconfig` has no include mechanism
and nothing about it is expected to vary per repo, so it stays a symlink; the `Directory.Build` files
gain a per-repo override point, which is the entire reason for the split.

**Overrides go *after* the `Import` in a wrapper** — last property definition wins.

**Which file new content belongs in:** `.props` is imported at the top of every project and
`.targets` at the bottom, so anything that must see the project file's own values goes in `.targets`;
plain settings go in `.props`. `Directory.Build.Common.targets` is **deliberately empty** — it exists
so the plumbing (both wrappers, both Solution Items entries, the scaffolding step in
`New-Sab39Project.ps1`) is already in place if anything ever needs late-evaluation semantics, rather
than having to be redone then.

With a real import rather than a symlink, `$(MSBuildThisFileDirectory)` always resolves to *this*
repo's root regardless of which repo did the importing — so the injected `ProjectReference` paths are
plain `$(MSBuildThisFileDirectory)Sab39.Core.Analyzers\...` with no `..\Sab39.Core\` guarding.

### What gets injected, and what opts out

- The `ProjectReference`s this injects only build from a sibling repo's solution if those projects
  are *in* that solution, which is why the scaffolding puts them there in a `/Sab39.Core/` solution
  folder.
- **The injected `Sab39.Core` reference is withheld from any project named `*.Analyzers` or
  `*.CodeGen`**, not just Sab39.Core's own two. A Roslyn component targets `netstandard2.0` and could
  not reference `net10.0` `Sab39.Core` in any case; the suffix is the marker, so a generator in a
  sibling repo works without a per-repo override. The analyzers themselves are still injected into
  those projects — only Sab39.Core's own two opt out of that, and only to avoid a cycle.

### Build settings and the severity policy

`Directory.Build.Common.props` sets `LangVersion=latest`, `Nullable=enable`,
`EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, and a `NoWarn` for the analyzer-authoring rules.

**Severities stay at `warning` in `.editorconfig`** so `TreatWarningsAsErrors` is one global switch
to flip off mid-refactor, with `WarningsNotAsErrors` as the per-rule escape hatch. `.editorconfig`'s
own header states the full severity policy — what error / warning / suggestion / none each mean.

## Solution folders in the .slnx

`Sab39.Core.slnx` has two solution folders, both root-level peers of the three projects:
`/Solution Items/` (`.editorconfig`, `.gitignore`, the four `Directory.Build.*` files) and `/Utils/`
(the scripts). A scaffolded sibling repo gets `/Solution Items/`, holding the three real files it
owns, plus a `/Sab39.Core/` folder holding this repo's projects.

**A solution folder cannot reference a physical directory.** `.slnx` folders are virtual and hold
individual `<File Path="..."/>` entries; there is no glob and no directory reference. So **any new
script added under `Utils\` has to be added to `Sab39.Core.slnx` by hand**, or it simply won't appear
in the solution. Same for any other file that should be visible there. Nested folders are available
if `Utils\` ever grows subdirectories — `<Folder Name="/Utils/Git/">`.

## .editorconfig gotchas found the hard way

All measured, not assumed, with the scratch projects that measured them (`parens-test`,
`naming-test`) left in place as evidence.

- **`dotnet_naming_rule.*.severity` drives the IDE only.** Without
  `dotnet_diagnostic.IDE1006.severity`, naming rules are silently unenforced at build —
  indistinguishable from having no violations. The repo's original naming rule had never actually
  run.
- **Per-option severity suffixes work even when several options share one diagnostic ID.** All four
  parentheses options are IDE0048, yet `always_for_clarity:error` on one and `:suggestion` on another
  land differently in the same build. But setting `dotnet_diagnostic.IDE0048.severity` alongside them
  overrides and flattens all of them, silently losing the error.
- **Enum members are invisible to the naming analyzer.** No `enum_member` kind exists and neither
  `field` nor `*` reaches them.
- **IDE0005 won't run at build without `GenerateDocumentationFile=true`** (dotnet/roslyn#41640),
  which would also switch on CS1591 for every undocumented public member.
- **IDE0290 encodes the primary-constructor rule exactly** and is on at `warning`. It fires only on
  `public` constructors — the "would have been public" condition — declines when the body does real
  work, and its fix keeps the fields and initialises them from the parameters, which is the house
  capture rule holding by shadowing. Worth checking a rule's fix output before writing a rule off on
  an assumption about what it would produce.

---

# Analyzers

`Sab39.Core.Analyzers` holds the parts of house style that `.editorconfig` cannot express. Where an
analyzer and a built-in IDE rule cover the same ground, the built-in one is turned off rather than
left to overlap.

## SAB0001 — var, except target-typed new

Rule: `var` everywhere, except that an object creation names its type on the left and uses a
target-typed `new` on the right — `Foo foo = new(...)`.

- **SAB0001** (`UseTargetTypedNewAnalyzer` + `UseTargetTypedNewCodeFixProvider`) rewrites local
  declarations in both forms, `var x = new Foo(...)` and `Foo x = new Foo(...)`, to
  `Foo x = new(...)`.
- **SABS0001** (`ExplicitTypeForObjectCreationSuppressor`) suppresses IDE0007 on object creations.
  Currently inert; deliberately retained, with the reasons in the class's `<remarks>`.
- **IDE0090** is left on, covering the contexts `var` was never legal in: fields, properties, return
  statements, arguments, array elements.

**SAB0001 has to cover *both* local forms**, because IDE0007 and IDE0090 each stand down on
`Foo x = new Foo()` when the var preference is on, leaving it unenforced by either.

## SAB0002 — braces unless the whole construct is one line

Rule: an embedded statement may go without braces **only when the entire construct is on one line**.
`if (c) Do();` yes; the same body wrapped onto the next line, no. An `if`/`else` chain is judged as
one unit — "one line" means the whole chain, and braces are all-or-nothing across it (if one arm has
them, every arm gets them). No idiomatic exemptions: `else if` and stacked `using`/`lock`/`fixed` are
embedded statements like any other.

**Not expressible in `.editorconfig`, and that was measured rather than assumed:**
`csharp_prefer_braces = when_multiline` fires on *neither* form, `= true` fires on both. "Multiline"
asks only whether the embedded statement itself spans lines and never whether it shares a line with
the header. `csharp_style_allow_embedded_statements_on_same_line_experimental = false` is the wrong
lever — it splits the good form onto two lines rather than bracing the bad one. So
`dotnet_diagnostic.IDE0011.severity = none` and SAB0002 owns the rule outright.

`RequireBracesUnlessSingleLineAnalyzer` + `RequireBracesUnlessSingleLineCodeFixProvider` raise **one
diagnostic per construct rather than per arm**, since the fix rewrites the whole chain and a second
would overlap it under fix-all. Two code fixes:

- **Add braces** — braces every unbraced arm in the construct at once. Brace placement is left to
  `Formatter.Annotation`, so it follows `.editorconfig` rather than being baked into the fixer.
- **Put the whole statement on one line** — the nicer answer for a one-word body like `return;`.
  Offered only when it's a pure whitespace change: no comments or directives inside the construct, no
  arm already braced, no arm spanning lines, no nested control flow.

## Exercising the analyzers

There is no analyzer unit-test project. Behaviour is pinned by scratch files in `Sab39.Core\`, gated
behind constants that are undefined by default so the repo builds green:

- **`AnalyzerScratch.cs`** (`TESTING_ANALYZER`) — annotated cases covering every form that should and
  shouldn't fire. Extend it for each new rule.
- **`FormattingScratch.cs`** (`TESTING_FORMATTING`) — every construct with a formatting knob
  attached, sectioned A–Z, hand-edited into house style and then read back into `.editorconfig`.
  Section Z is the deliberately *non*-expressible set, whose answers go to `~/.claude/CLAUDE.md`.

Two separate constants so neither perturbs the other's expected diagnostic counts.

```bash
dotnet build C:\Code\Sab39.Core\Sab39.Core.slnx -t:Rebuild -p:DefineConstants=TESTING_ANALYZER -p:TreatWarningsAsErrors=false
```

Note `-t:Rebuild` — incremental builds don't re-evaluate a changed `.editorconfig`. What it should
report is whatever `AnalyzerScratch.cs`'s own annotations say, which is the point of annotating them.

Exercising the *fixer* from the CLI needs the constant set in the project rather than passed in,
since `dotnet format` has no property passthrough — add
`<DefineConstants>TESTING_ANALYZER</DefineConstants>` to `Sab39.Core.csproj` temporarily, then:

```bash
dotnet format analyzers C:\Code\Sab39.Core\Sab39.Core\Sab39.Core.csproj --diagnostics SAB0001 --severity warn
```

The analyzer cannot run on its own source (circular). Checking house style against real analyzer code
needs the files copied into a project that references it.

---

# Sab39.Core.Components

Change-notification plumbing, deliberately minimal, and usable by anything. Its first consumers are
in `Sab39.Sabric` — see that repo's `Docs/architecture.md` for how a Blazor view layer is built on
top of it.

## Property change

Two marker interfaces, each with a `SetProperty` extension over it in an `extension` block:

- **`IPropertyChange`** — `void OnPropertyChanged(string? propertyName)`.
- **`IPropertyValueChange`** — the old/new-value variant, `OnPropertyChanged<T>(string?, T, T)`.
  Written alongside the other and currently unused.

An implementing type gets `public int Foo { get; set => this.SetProperty(ref field, value); }`, with
`[CallerMemberName]` supplying the name. Implementing the interface **explicitly** keeps raising the
event off the public surface, which is what the first consumer does.

**A third overload extends `object`**, doing the same guarded assignment and announcing nothing, so
that one line is what every setter says whether or not its type announces anything. It carries
`[OverloadResolutionPriority(-1)]`, and that is load-bearing rather than tidy: given two arguments,
overload resolution prefers the candidate that needs no optional argument filled in, so without the
priority this one would win for types that *do* implement `IPropertyChange` and notification would
silently stop. It takes no `[CallerMemberName]`, there being nobody to tell.

All three gate on `EqualityComparer<T>.Default`, which the JIT devirtualizes for a value type
implementing `IEquatable<T>` — so a `float` or a `Vector2` compares without boxing, and assigning an
unchanged value costs no notification. See the open question below about reference types.

## Coarse change notification

Alongside the property-level interfaces, the deliberately coarse form and the collection built on it:

- **`IChangeNotifier`** — `event EventHandler? Changed`. No args, because a consumer's answer to any
  change is the same one. A type raising this from its `SetProperty` drops the property name at the
  source rather than making every consumer ignore it.
- **`IReadOnlyNotifyingList<out T> : IReadOnlyList<T>, IChangeNotifier`** and **`NotifyingList<T>`**.
  **Named to be un-confusable with `ObservableCollection`**, whose notification is detailed where
  this one is deliberately not. Covariance costs nothing because `IChangeNotifier` says nothing about
  `T`, and it is what lets an owner hand its own narrower list to something typed on a base. Bulk
  operations raise once; an operation that changed nothing raises not at all.

Nothing in `System.ComponentModel` is involved, and there is no `EventArgs` object per notification.
`IPropertyValueChange` is the interface to raise *alongside* `IChangeNotifier` rather than in place of
it, if a consumer ever does need to know which property moved.

## SyncWith: mirroring a property onto another object

`[SyncWith]` says a property mirrors a member of some other object, and the generator in
`Sab39.Core.CodeGen` writes the pair of methods that push it there and pull it back —
`SyncTo{Receiver}` / `SyncFrom{Receiver}`, named after the receiver so a type mirroring two things
gets two pairs. The first consumer mirrors onto an Aether physics `Body`; nothing in the generator
knows that.

**Generating *both* directions from one declaration is the whole point.** A property present in one
sweep and missing from the other is a quiet failure — the property simply reads its initial value
forever — and one list cannot disagree with itself.

- **Two attributes, not two overloads.** `[SyncWith(receiver)]` on a property;
  `[SyncProperty(property, receiver)]` on a type, which is the form for a property declared by a base
  class that has no business knowing the receiver exists.

  Both take an optional trailing target-member name, defaulting to the property's own name — which is
  the common case and worth not saying twice. That optional parameter is why these are separate
  attributes rather than two constructors: arity would no longer distinguish them.
- **A partial property is implemented too**, accessors and all. A property that implements itself
  still takes part in the sync — only the accessors are left alone — which is what a property needing
  an initializer requires, since the generated half has no way to know about one.
- **The push is guarded, the pull isn't.** Writing is the expensive direction; reading is not, and
  `SetProperty`'s own equality check already stops a no-op read turning into a notification. Sabric's
  architecture doc has the full reasoning, since the cost is a physics-engine fact rather than a
  generator one.
- **Conversions are found, not configured.** `[SyncConversion]` marks both the holding type and the
  methods, the type-level mark being what stops the generator walking everything. Source type is the
  extension receiver where there is one and the sole parameter otherwise; target is the return type.
  Both the classic and the extension-block forms work, and the generated file imports the namespace
  rather than qualifying the call, because an extension member can only be reached by being in scope.
  First registration wins.
- **Diagnostics SAB0101–SAB0105**: receiver not found, target member not found, no conversion
  registered, type not partial, property not found. All errors — every one of them means the
  synchronization silently wouldn't happen.

**Making the attribute compulsory is decided against.** Requiring every settable property to be
classified, so that forgetting one is an error, was considered and isn't wanted: a property that
should sync and doesn't simply doesn't work, which shows up immediately, and the price would be
annotating every property that has nothing to do with the receiver.

---

# Sab39.Core.TypedDispatch

Pick the best concrete handler for each concrete subject type at compile time, register the lot, and
dispatch to the right one at runtime from a reference typed only as the subject root. Two generators
back it: one writes `Accept` into every subject, the other implements a partial method with the
registration calls.

**`Docs/typed-dispatch.md` is the full account** — the abstractions, the specificity ranking, why
admission is asked of the compiler rather than ruled on, and the SAB02xx diagnostics. What is worth
knowing from here is only how it sits alongside `SyncWith`:

- **Same shape as `SyncWith`: the generator knows nothing about its consumer**, and the first consumer
  lives in another repo. Sabric's rendering seam pairs a game object with the view that renders it;
  nothing in `Sab39.Core.CodeGen` mentions a game, a view or a component.
- **`Analysis\` is shared between all three generators**, and is where anything that is a question
  about symbols rather than about a feature belongs. `Symbols` is the walking; `Constraints` answers
  "could this type be written as that type argument"; `Variance` answers "could this type parameter
  carry `in`". None of the three is dispatch-specific, which is why they aren't under
  `TypedDispatch\`.
- **The two halves are independent**, and were landed one at a time against a live consumer. Neither
  generator reads the other's attributes, and a consumer can use the registration half with no
  dispatching at all — which is what SAB0212 being a warning rather than an error is protecting.

---

# New-Sab39Project.ps1

`Utils\New-Sab39Project.ps1` scaffolds a new repo, adds a project to an existing one, or pulls
another repo's projects into a solution with `-Include` — any combination of the three. It lives
here rather than in a personal scripts folder because it's a Sab39.Core authoring tool: it has to
know this repo's layout — the shared `.editorconfig`, the `Directory.Build` files, the
analyzer/codegen wiring — so it belongs next to what it knows about.

## Paths

Nothing is hardcoded to `C:\Code`. Paths come from `$PSScriptRoot`:

```
$coreRoot = Split-Path $PSScriptRoot -Parent   # this repo's root
$coreName = Split-Path $coreRoot -Leaf         # used for the ..\<name>\ symlink targets
$codeRoot = Split-Path $coreRoot -Parent       # where new sibling repos get created
```

Deliberately **not** `git rev-parse --show-toplevel`: `$PSScriptRoot` keeps working in a relocated or
git-metadata-stripped copy of this repo. `$coreName` matters for the same reason — the symlink
targets are `..\$coreName\.editorconfig` rather than a literal `..\Sab39.Core\`, so a renamed copy
still links to itself rather than to whatever happens to sit at `..\Sab39.Core`. The symlink targets
stay *relative* so the sibling pair of repos remains movable as a unit.

## Naming: repo versus project

The first two dot-separated components of the given name are always the repo name; the whole given
name is the project name. `Sab39.Sabric.Core` → repo `Sab39.Sabric`, project `Sab39.Sabric.Core`.
Nothing keys off a `Sab39.` prefix specifically — it's just "first two components". A
*single*-component name is a hard error; two components still means repo = project.

Whether the repo is created or extended depends only on whether `$codeRoot\<repo>` exists. If it
does, everything repo-level — `git init`, `.gitignore`, the `Directory.Build` wrappers, the
`.editorconfig` symlink, the Solution Items folder — is skipped, and the new project is added to the
existing `<repo>.sln*`. Since the directory existing is the normal multi-project trigger rather than
an error, the collision protection it used to provide moved to specific guards: the directory must
contain a matching solution file (otherwise it's an unrelated folder or a half-scaffolded repo), and
the project must not already exist either on disk or in the solution.

A two-component name *is* a repo's root project, so it's rejected outright for an existing repo —
whether or not that root project is still present. A root project only ever comes into being
alongside its repo. The one two-component name aimed at an existing repo that *is* accepted names no
project at all: it's the include-only form below, where the name identifies the repo being added to.

## Default ProjectReferences

A new project picks up references to its ancestors by name: for each ancestor from its parent down to
the repo, that ancestor's `.Core` project and then the ancestor itself, in that order, keeping
whichever the solution already contains. So `Sab39.Foo.Top.Middle.Bottom` looks for
`Sab39.Foo.Top.Middle.Core`, `Sab39.Foo.Top.Middle`, `Sab39.Foo.Top.Core`, `Sab39.Foo.Top`,
`Sab39.Foo.Core`, `Sab39.Foo`. A candidate naming the new project itself is dropped, which is what
stops `Sab39.Foo.Core` referencing itself. In a brand-new repo no ancestor exists yet, so the same
code adds nothing and the path needs no special-casing.

`X` and `X.Core` aren't meant to coexist, so adding an `X.Core` to a solution that already has `X`
warns and continues. The reference it gets points from the `.Core` at the root, which is the opposite
of the direction that pairing usually wants — hence the warning rather than silence.

## `-Include`: another repo's projects in this solution

`-Include Sab39.Bar` adds every project `Sab39.Bar` owns to this repo's solution, in a solution folder
of that name. That's the shape `/Sab39.Core/` already has, and the shape a game repo has for the
engine repo beneath it — the flag is the generalization of both. It takes a list, and combines freely
with creating a project or a repo.

**It only affects solution membership.** The `ProjectReference`s from this repo's projects to the
included repo's are per-project and stay hand-written: real ones pair projects by suffix, reach past
the obvious counterpart, and reference generators as `OutputItemType="Analyzer"`. No heuristic gets
that right, and a wrong default reference is worse than none.

**Includes are transitive**, and each repo is read from *its own* solution. An included repo's
out-of-repo entries are used only to learn which further repo names to go and resolve; the entries
themselves are never copied. An includer's copy of another repo is a snapshot that can drift, so
taking it would propagate a stale list — resolving each repo from the one solution that is authority
on its own contents can't. Which repo an out-of-repo entry means comes from resolving its path against
`$codeRoot`, not from the text, so any way of spelling it works.

The walk is breadth-first with a visited set seeded with the repo being added to, so a cycle back to
it is simply where the walk stops. A repo the solution already carries — spotted by the `..\<repo>\`
prefix its entries have — is skipped when reached transitively, since two included repos sharing a
dependency (or an included repo also building on Sab39.Core) is the ordinary case, but it's an error
when named outright, where it can only be a mistake. All of this resolves *before* anything is
created, so a mistyped include fails without leaving a half-made repo behind.

**Include-only**: `-Include` with no `-ProjectType` creates nothing and just adds the includes, so it
takes a repo-level name identifying the repo to add them to, and that repo must already exist. There's
no new-repo form, because creating a repo means creating its root project, which needs a type.

## Other behaviour worth knowing

- **Multi-project templates** are handled by adding whatever `dotnet new` actually produced: every
  `*.*proj` found recursively under the project directory goes into the solution and gets the default
  references, rather than assuming a single `<Name>.<x>proj`. None of the four priority templates
  (`classlib`/`console`/`mstest`/`blazor`) exercise this.
- **Sab39.Core's own projects go into a new repo's solution**, in a solution folder named after this
  repo, since the `ProjectReference`s the `Directory.Build` wrapper injects don't build from that
  solution otherwise. The paths are parsed out of `Directory.Build.Common.props`/`.targets` — the same
  `ProjectReference Include="$(MSBuildThisFileDirectory)…"` entries that create the need — rather than
  hardcoded, so the two can't drift apart; if that parse ever finds nothing, the script warns rather
  than silently scaffolding a solution that won't build. Repo-level, so it happens once, at creation.
- **`dotnet sln add --include-references` defaults to true**, which pulls a project's
  `ProjectReference` targets into the solution as well — meaning Sab39.Core's analyzer/codegen/core
  projects, which every repo reaches through the `Directory.Build` wrapper. The script pins it to
  false. The new-repo path never showed this only because `dotnet sln add` runs before the wrapper is
  written, so the references didn't exist yet at that moment.
- **With no `-ProjectType` and no `-Include`** it lists the available templates:
  `dotnet new list --type project`, parsed down to the Short Name column, printing
  `classlib, console, mstest, blazor` first (blazor = the unified Server+WASM "Blazor Web App"
  template) then the rest alphabetically. With `-Include` there's a job to do without a type, so an
  omitted one means the include-only form instead.

---

# Open design questions

## The `SetProperty` equality check for reference types

`EqualityComparer<T>.Default.Equals` is the non-boxing choice for structs but means *semantic*
equality for reference types — an arbitrarily expensive `Equals` sitting in what may be a per-frame
path. What's wanted is reference equality for classes and value equality for structs: the
conservative choice, risking a redundant notification rather than a slow comparison. Nothing today
has an expensive `Equals`, so this is a "when it's fun" item rather than a problem.

Constraint-based dispatch of this shape is known to work, so the exercise is reconstruction rather
than invention. The one thing worth knowing going in: `where T : class` and `where T : struct`
overloads can't be declared in the same class, because constraints aren't part of the signature.
Resolution itself is fine with them — it drops candidates whose constraints don't hold — so they need
to live in separate static classes, which extension methods give for free.

## Is `/Solution Items/` the right name and grouping?

It's the default name inherited from the old `.sln` convention, and it holds two fairly different
kinds of thing — build configuration and repo metadata. Whether to rename it, split it into more than
one folder, or leave it alone is undecided.
