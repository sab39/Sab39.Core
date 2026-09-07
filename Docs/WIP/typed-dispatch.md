# Typed dispatch

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again.

Pick the best concrete handler for each concrete subject type at compile time, register the lot, and
dispatch to the right one at runtime from a reference typed only as the subject root. The
abstractions live in `Sab39.Core.TypedDispatch`; both generators go in `Sab39.Core.CodeGen`
alongside `SyncGenerator`.

**Read Sabric's `Docs/WIP/view-matching.md` first.** This generalizes the mechanism designed there,
and does not restate it. In particular the specificity ranking — how candidates are ordered, what
counts as ambiguity, and why it ranks the described type rather than the admitted set — is settled
there and is adopted here unchanged.

Sequencing: build the general mechanism here first, then rework Sabric's view matching as its first
consumer. This repeats the shape `SyncWith` already has — the generator knows nothing about its
consumer, and the first consumer lives in another repo. See `Docs/architecture.md`.

## Two halves, and why they don't generalize equally far

The registration half works on symbols. A handler interface is an `INamedTypeSymbol` and closing it
over `PlayerPlanet` is a method call, so that half generalizes completely.

The dispatch half has to write the same thing in C#:

```csharp
RenderFragment IGameObjectDispatcher<RenderFragment>.Dispatch<T>(T subject)
    => this.services.GetRequiredService<IItemView<T>>().Render(subject, this.key);
```

`IItemView<T>` is a type constructor applied to a type parameter. Abstracting over it needs higher-
kinded types, which C# does not have. **So there is an irreducible hole exactly at the handler
interface, and nothing closes it.** The dispatcher abstraction generalizes; the resolver that
implements it is a few hand-written lines per handler interface and stays that way. The generator is
what compensates for the missing higher-kinded type on the registration side; on this side the
compensation is that the missing piece is small.

Two consequences worth having recorded, because both look like obvious wins from a distance:

- **A shared `DispatcherBase<TRoot, TResult>` is not one.** It saves about two lines and only works by
  making the resolver its own dispatcher — which Sabric's `GameObjectViewResolver` rejects
  deliberately, because the key has to reach `Dispatch` and `Accept` has nowhere to put it.
- **The resolver is not worth generating either.** What is mechanical about it is the one line above;
  everything around it is the handler's own operation signature, which the generator would have to be
  told.

## The abstractions

```csharp
namespace Sab39.Core.TypedDispatch;

public interface IDispatchable<TRoot>
    where TRoot : class, IDispatchable<TRoot>
{
    TResult Accept<TResult>(IDispatcher<TRoot, TResult> dispatcher);
}

public interface IDispatcher<TRoot, out TResult>
    where TRoot : class, IDispatchable<TRoot>
{
    TResult Dispatch<T>(T subject) where T : TRoot;
}
```

`where T : TRoot` is a naked type-parameter constraint, and it is what lands `Dispatch` on the
concrete type rather than on the root.

`TRoot` is not a self type — every derived subject inherits `IDispatchable<TRoot>` too. It names the
root of a dispatch hierarchy, and the self-referential constraint is only what ties `Accept` to the
dispatcher for the right root. The root may be a class or an interface; see the `virtual`/`override`
chain below for why it no longer has to be a class declaring `Accept` abstract.

Two attributes, in the same namespace:

- **`[DispatchRegistration]`** marks a method that registers one subject/handler pairing. It takes no
  arguments: everything the generator needs is already in the signature, which must be
  `<TSubject, THandler>` in that order, each with a constraint — the subject's naming the dispatch
  root, the handler's naming the generic type a handler closes over its subject.
- **`[RegisterDispatch(Type handlerType)]`** marks the partial method to be implemented with every
  pairing the compilation can see, naming the unbound handler type that selects which
  `[DispatchRegistration]` method to call.

Sabric then keeps its own readable aliases and changes almost nothing:

```csharp
public abstract class GameObjectBase : ..., IDispatchable<GameObjectBase>
public interface IGameObjectDispatcher<out TResult> : IDispatcher<GameObjectBase, TResult>;
```

`GameObjectViewResolver` is otherwise unchanged — it is already as general as C# allows.

## What a consumer writes

Two pieces, and **they are in different assemblies of necessity**. The sweep has to run in the app
host, because a game's objects and views aren't visible from the library — which is the same reason
`Sabric/Docs/architecture.md` gives for the view generator running there. A partial method's
implementation must be in the same assembly as its declaration, so the partial method is the app's,
while the pairing knowledge stays in the library:

```csharp
// Sab39.Sabric.UI.BlazorSVG - unchanged but for the attribute, and it may stay in its extension block
[DispatchRegistration]
public IServiceCollection AddGameObjectView<TObject, TComponent>()
    where TObject : GameObjectBase
    where TComponent : GameObjectViewBase<TObject>
    => services.AddItemView<TObject, TComponent>();
```

```csharp
// Sab39.Sporbits.App - the whole of what the host writes
public static partial class ViewRegistrations
{
    [RegisterDispatch(typeof(GameObjectViewBase<>))]
    public static partial IServiceCollection AddGameObjectViews(this IServiceCollection services);
}
```

The generator implements that partial method by chaining one call per pairing, and emits a `using`
for the registration method's namespace so it is in scope as an extension member. With no pairings
the body is `=> services;`.

**Nothing is generated for a compilation with no marked partial method**, which makes the whole
mechanism opt-in. That is a gain over Sabric's current generator, which emits `AddGeneratedViews`
into every project's root namespace whether or not it is a host — and it is why the host names the
method rather than the generator inventing one.

It also gives the diagnostics somewhere to point. Subjects and handlers arrive as metadata symbols
with empty `Locations`, so `view-matching.md`'s note about a diagnostic landing on the project rather
than a line applies to everything except the marked partial method, which is in the host's source.
Report there.

### Partial members, extension blocks and `nameof` — measured

All three of these are why the shape above is written the way it is, and all three are things house
style would otherwise push the other way. Measured on .NET SDK 10.0.400, `LangVersion=latest`.

- **A `partial` member inside an `extension` block is CS0751**, "a partial member must be declared
  within a partial type", even with both halves in the same block — the extension declaration is
  itself the containing type and cannot be `partial`. There is no arrangement that works, so the
  host's partial method uses classic `this`-parameter syntax and sits in a `partial static class`.
  `csharp-style.md`'s preference for extension blocks does not reach this case.
- **The `[DispatchRegistration]` method is under no such constraint** and may use either syntax: an
  attribute on an extension-block member is fine, and nothing about the design reads the method by
  name.
- **`nameof` cannot name an extension method as an extension method** — CS8093, "extension method
  groups are not allowed as an argument to `nameof`" — for classic and extension-block members alike,
  generic or not. `nameof(IServiceCollection.AddGameObjectView)` does not compile.
  `nameof(ServiceCollectionExtensions.AddGameObjectView)` does, being an ordinary static method group,
  but yields the bare name with the qualifier stripped, so it identifies nothing the generator could
  resolve without reading the attribute's syntax back. Hence naming the handler type instead: no
  string, compiler-checked, and the same identifier the generator matches handlers on.

## The `Accept` generator

Triggers on a class or record declaration implementing one or more closed `IDispatchable<>`
interfaces, read off `AllInterfaces`, rather than on deriving from a named base. The emitted body
stays literally `dispatcher.Dispatch(this)`, which is already independent of what any of it is for.
The first-declaring-part guard, the partial checks and the nested-container reopening all carry over
from Sabric's `AcceptGenerator` unchanged, as do the `Symbols` helpers.

Per root, what to emit is decided by walking up to see whether anything above already has an `Accept`
for that root:

| Type | Nothing above declares one | Something above does |
|---|---|---|
| abstract | `public abstract TResult Accept<TResult>(IDispatcher<TRoot, TResult> dispatcher);` | nothing |
| concrete, unsealed | `public virtual ... => dispatcher.Dispatch(this);` | `public override ...` |
| concrete, sealed | `public ...` | `public override ...` |

**The `virtual`/`override` chain is what makes an interface root safe**, and is the answer to the
concern that an interface cannot require each concrete implementor to re-declare a member: an
unreached derived type inherits an override that is virtual, so any generated override below it still
wins. The residual exposure is a concrete type in an assembly built without the generator, which no
interface design reaches either. This is Claude's analysis rather than a measured fact — it is the
reasoning to check first if dispatch ever lands on the wrong handler.

## The registration generator

Triggers on `[RegisterDispatch]`, combined with the compilation for the sweep. Per marked partial
method: find the `[DispatchRegistration]` method whose `THandler` constraint has the named unbound
type as its original definition, and read the subject root off its `TSubject` constraint.

The sweep widens as `view-matching.md` requires — assemblies referencing the handler's assembly,
union those referencing the root's, plus this compilation. `Symbols.Assemblies` takes one anchor
today and needs a set. Then, per site:

- **Subjects** — concrete, non-generic, accessible types convertible to the root.
- **Handlers** — concrete types deriving from or implementing the handler type, *including* open
  generics with one type parameter, which is the `PlainPlanetView<TPlanet>` case the current
  generator cannot see.

For each subject, rank the handlers that admit it by `view-matching.md`'s two keys, register the
winner, and report a tie. Two internal helpers are the substance of this generator and exist nowhere
yet:

- **Constraint satisfaction** — "does subject `S` satisfy handler type parameter `T`". Roslyn exposes
  `ConstraintTypes`, `HasReferenceTypeConstraint`, `HasConstructorConstraint` and the rest, but
  nothing that answers the question, so it is hand-rolled base-and-interface walking.
- **Specificity** — the described type of a handler (a class plus an interface set, each closed over
  inheritance) and the partial order over those. Where neither side dominates, that is the tie.

Every generic is closed at compile time, so the container still sees only closed registrations and
the seam stays reflection-free end to end.

**Diagnostics about a `[DispatchRegistration]` method are reported only where that method is declared
in source.** The attribute is visible from every downstream compilation too, and reporting from each
of them would duplicate the message with no location to hang it on.

## Multiple and nested roots

A type implementing `IDispatchable<A>` and `IDispatchable<B>` gets two `Accept` overloads,
distinguished by parameter type, with the same body. It is the direct analogue of one handler
registered against two roots, and it falls out rather than needing a rule.

This is a real gain over a hardcoded root: a handler set covering only part of a hierarchy can have a
dispatcher typed to a narrower root, with the registration sweep narrowed to match. Sabric cannot
express that today.

Nested roots work out. `AetherObjectBase : GameObjectBase` implementing `IDispatchable<AetherObjectBase>`
introduces a second abstract `Accept` there, and a concrete `Ship` below it overrides both. `TRoot` is
invariant, so no conversion exists between `IDispatcher<GameObjectBase, _>` and
`IDispatcher<AetherObjectBase, _>` and every call site picks exactly one overload. The only ambiguity
is a dispatcher implementing both interfaces, which is a cast at the call site.

## Diagnostics

Proposed allocation, `SyncWith` holding SAB0101–SAB0105.

| Id | Severity | |
|---|---|---|
| SAB0201 | error | Subject must be partial so its `Accept` can be generated |
| SAB0202 | warning | Subject declares its own `Accept` for this root, so none is generated |
| SAB0203 | error | Type implements `IDispatchable<TRoot>` but is not convertible to `TRoot` |
| SAB0211 | error | `[DispatchRegistration]` method malformed — not two type parameters, or a constraint that names neither a root nor a handler type |
| SAB0212 | warning | `[DispatchRegistration]`'s subject parameter is not constrained to a type implementing `IDispatchable` |
| SAB0213 | error | No `[DispatchRegistration]` method found for the handler type named on a `[RegisterDispatch]` partial |
| SAB0214 | error | `[RegisterDispatch]` on a method that is not partial, or whose signature cannot chain the registration call |
| SAB0215 | error | Two equally specific handlers for one subject |

SAB0203 is what keeps `class Foo : IDispatchable<GameObjectBase>`, legal C# even when `Foo` is not a
game object, from surfacing as a constraint failure inside generated code.

SAB0212 is **a warning rather than an error deliberately**: the registration half stands on its own,
so the pairings still generate and still work. What does not work is dispatching to them from a
reference typed as the root, which is a different feature the consumer may simply not be using.

## Open

- **Whether to restrict matching to handlers with a single type parameter.** Nothing closes a second
  one, but no rule has been agreed. Inherited from `view-matching.md`.
- **Naming.** `[DispatchRegistration]` and `[RegisterDispatch]` are close enough to be mistaken for
  each other, and which one goes where is not guessable from the names.
- **Where the abstractions leave.** Putting `IDispatcher` in `Sab39.Core` moves the visitor
  abstraction out of Sabric's engine, which Sabric's `Docs/architecture.md` describes as part of a
  settled seam — a change to make deliberately rather than in passing.

## On landing

- Sabric's `Docs/WIP/view-matching.md` gains this as its dependency, and its "what it takes" section
  narrows to what is left over once the general mechanism exists.
- Sabric's `Docs/architecture.md` rendering-seam section changes as the dispatcher abstraction moves;
  its SBR0001/SBR0002 entries go, those diagnostics becoming SAB02xx here.
- The `AddPlanetView` lines come out of Sporbits' `Program.cs`.
- `Docs/architecture.md` here gains a section next to `SyncWith`.
