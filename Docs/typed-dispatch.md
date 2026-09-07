# Typed dispatch

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again.

Pick the best concrete handler for each concrete subject type at compile time, register the lot, and
dispatch to the right one at runtime from a reference typed only as the subject root. The
abstractions are in `Sab39.Core.TypedDispatch`; both generators are in `Sab39.Core.CodeGen`.

The first consumer is Sabric's rendering seam, which pairs a game object with the view that renders
it — see that repo's `Docs/architecture.md`. Nothing here knows about games or rendering.

## Two halves, and why they don't generalize equally far

The registration half works on symbols. A handler interface is an `INamedTypeSymbol` and closing it
over `PlayerPlanet` is a method call, so that half generalizes completely.

The dispatch half has to write the same thing in C#:

```csharp
RenderFragment IDispatcher<GameObjectBase, RenderFragment>.Dispatch<T>(T subject)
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
chain below for why it does not have to be a class declaring `Accept` abstract.

Two attributes, in the same namespace:

- **`[DispatchRegistration]`** marks a method that registers one subject/handler pairing. It takes no
  arguments: everything the generator needs is already in the signature, which must be
  `<TSubject, THandler>` in that order, each with a constraint — the subject's naming the dispatch
  root, the handler's naming the generic type a handler closes over its subject.
- **`[RegisterDispatch(Type handlerType)]`** marks the partial method to be implemented with every
  pairing the compilation can see, naming the unbound handler type that selects which
  `[DispatchRegistration]` method to call.

## The matching rule

For each concrete subject, rank every handler that admits it and take the winner. A handler's target
is the type it *describes* — a class, plus a set of interfaces:

- `<Target>` describes `Target`, and every interface `Target` implements.
- `<T> where T : Target, IFoo` describes `Target` plus `IFoo`, and everything each of those implies.

Rank on two keys, in order.

1. **Described type specificity.** A is more specific than B when A's class is B's class or derived
   from it, **and** A's interface set is a superset of B's — each closed over inheritance, so `IFoo`
   deriving from `IBar` makes `{IFoo}` a superset of `{IBar}`. This is a partial order: where neither
   side dominates, the two are *equally specific*, and that is the ambiguity error.
2. **Direct beats constraint**, between two handlers describing the same type. `<Target>` beats
   `<T> where T : Target`.

Key 2 is key 1 applied one rung further down. `<T> where T : Target, IFoo` is the constraint form of a
notional `<Target, IFoo>` that C# cannot express, so it beats the next expressible thing below it —
`<Target>` — while `<Target>` still beats its own constraint form.

**This is not set inclusion over the subjects a handler admits**, and the two come apart on the first
example that matters: `<Target>` admits exactly `{Target}`, while `<T> where T : Target, IFoo` admits
`Target` and every `IFoo` subclass of it — a strictly larger set, and the one that wins. Rank the
described type, not the admitted set. Reaching for "smallest admitted set" gets the interface rule
backwards.

Two rulings that go with it:

- **A concrete subject with no handler is allowed**, and is not a build error. What that costs is a
  consumer's business — for Sabric it stays a resolution-time `InvalidOperationException`.
- **Two equally specific handlers for one subject is a build error.** Ambiguity is the only thing the
  generator refuses; that subject is left unregistered.

### Worked

For a concrete `FooPlanet : PlanetBase, IFoo`, where `PlanetBase` does not itself implement `IFoo`:

| Candidates | Winner |
|---|---|
| `<FooPlanet>` vs `<T> where T : FooPlanet` | `<FooPlanet>` — same described type, so key 2 decides |
| `<T> where T : PlanetBase, IFoo` vs `<PlanetBase>` | the constraint — same class, strict superset of interfaces |
| `<FooPlanet>` vs `<T> where T : PlanetBase` | `<FooPlanet>` — nearer class, and no interface on the other side to offset it |
| `<PlanetBase>` vs `<T> where T : GameObjectBase, IFoo` | **ambiguity error** — nearer class against a superset interface set, neither dominates |

The last row flips if `PlanetBase` does implement `IFoo`: `<PlanetBase>` then dominates on both halves
of key 1 and wins outright.

Rows 2 and 4 put a handler declared at `PlanetBase` up for a `FooPlanet`, which only happens when the
handler type is contravariant. Read the next section before using them as a model.

## Admission, and what variance has to do with it

Ranking only runs over handlers that *admit* the subject, and admission is asked of the compiler
rather than decided by a rule here. A handler `C` admits subject `S` when:

- `C` is non-generic and convertible to `H<S>`; or
- `C` has exactly one type parameter, `S` satisfies its constraints, and `C<S>` is convertible to
  `H<S>`.

That is the whole test, and it is the same question the generated `Add<S, C>()` call will put to the
compiler anyway.

**What follows from it is the part worth understanding.** A handler declared at a base type —
`PlanetBaseView : H<PlanetBase>` — can serve a `FooPlanet` only if `H<PlanetBase>` converts to
`H<FooPlanet>`, and that conversion exists only when `H`'s type parameter is declared `in`. So:

- **`H` is a contravariant interface** → a base-typed handler admits every subject under it, and the
  ranking above is live as written.
- **`H` is a class, or uses its parameter in output position** → a handler admits exactly the type it
  names, and the way to cover a range of subjects is an open generic handler that the generator
  closes over each one.

Neither regime is a degradation, and the generator needs no rule to tell them apart. The second is
what Sporbits already does: `PlainPlanetView<TPlanet>` is the fallback precisely because the concrete
views mean "exactly this planet".

**There is no fourth door, and it is worth saying why**, because "it operates on a `PlanetBase`, and a
`FooPlanet` is one" is true and still not enough. The seam has to hand something to a caller holding
an `H<FooPlanet>`-shaped hole. Doing that without a conversion needs either an adapter type per
pairing, forwarding the handler's own members — the higher-kinded hole above, which nothing closes —
or a bridge registration from `H<PlanetBase>` to `H<FooPlanet>`, which is a conversion with extra
steps. `in` is not a requirement imposed here; it is the only way to tell the compiler what you
already know about the handler, and the condition under which the compiler accepts it — the parameter
appears only in input position — is exactly the condition under which the claim is true.

**SAB0216 exists because forgetting `in` fails silently.** Nothing breaks; the handler just matches
less than intended. The check is a high-confidence subset rather than real variance safety: it fires
only when every member obviously permits `in` — methods whose return type does not mention the
parameter and which use it only as a by-value parameter type, set-only properties of exactly that
type — recursing through base interfaces that carry the same parameter through unchanged
(`IFoo<T> : IBar<T>`), since forgetting `in` on a layered interface set usually means forgetting it at
every level. Anything more exotic and it stays silent. A false positive would advise a change that
does not compile, which is worse than the cases it misses.

## What a consumer writes

Two pieces, and **they are in different assemblies of necessity**. The sweep has to run in the app
host, because a game's objects and views aren't visible from the library. A partial method's
implementation must be in the same assembly as its declaration, so the partial method is the app's,
while the pairing knowledge stays in the library:

```csharp
// Sab39.Sabric.UI.BlazorSVG - unchanged but for the attribute, and still in its extension block
[DispatchRegistration]
public IServiceCollection AddGameObjectView<TObject, TComponent>()
    where TObject : GameObjectBase
    where TComponent : GameObjectViewBase<TObject>
    => services.AddItemView<TObject, TComponent>();
```

```csharp
// Sab39.Sporbits...Web.Client - the whole of what the host writes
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
mechanism opt-in — and it is why the host names the method rather than the generator inventing one.

It also gives the diagnostics somewhere to point. Subjects and handlers arrive as metadata symbols
with empty `Locations`, so everything except the marked partial method and the
`[DispatchRegistration]` method has no line to land on. Report there.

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

Triggers on a type declaration implementing one or more closed `IDispatchable<>` interfaces, read off
`AllInterfaces`, rather than on deriving from a named base. The emitted body is literally
`dispatcher.Dispatch(this)`, which is already independent of what any of it is for.

Per root, what to emit is decided by whether anything above already answers for that root:

| Type | Nothing above does | Something above does |
|---|---|---|
| abstract | `public abstract TResult Accept<TResult>(IDispatcher<TRoot, TResult> dispatcher);` | nothing |
| concrete, unsealed | `public virtual ... => dispatcher.Dispatch(this);` | `public override ...` |
| concrete, sealed | `public ...` | `public override ...` |

**"Anything above" is asked structurally — does a base type implement `IDispatchable<TRoot>` — rather
than by looking for an inherited `Accept`.** It has to be: a base class in the same compilation gets
its member from this same generator, and one generator cannot see another's output, so a symbol
search would find nothing and write `virtual` where `override` was needed.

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

The sweep is anchored on two assemblies — those referencing the handler's, union those referencing
the root's, plus this compilation — because a subject's assembly need not know the handler layer
exists and the handler's need not know the root's. Then, per site:

- **Subjects** — concrete, non-generic, accessible types convertible to the root.
- **Handlers** — concrete accessible types deriving from or implementing the handler type, *including*
  open generics with one type parameter, which is the `PlainPlanetView<TPlanet>` case a sweep over
  handlers alone cannot see: such a type names no subject, so it has to be asked about each subject in
  turn rather than asked what it handles. More than one type parameter is skipped, nothing being
  available to close a second one with.

For each subject, rank the handlers that admit it, register the winner, and report a tie. Two
internal helpers are the substance of this generator:

- **Constraint satisfaction** (`Analysis/Constraints.cs`) — "does subject `S` satisfy handler type
  parameter `T`". Roslyn exposes `ConstraintTypes`, `HasReferenceTypeConstraint`,
  `HasConstructorConstraint` and the rest, but nothing that answers the question, so it is hand-rolled,
  including substituting `S` into a constraint that names its own parameter (`where T : IComparable<T>`).
  **Its uncertain cases say no**, which is not arbitrary: a false yes closes a generic over something
  that does not satisfy it and the failure lands inside generated code that nobody wrote, while a false
  no leaves a pairing unregistered — the ordinary "no handler for this subject" the design already
  allows for, and which a hand-written registration fixes.
- **Specificity** (`TypedDispatch/Register/DescribedType.cs`) — the described type of a handler and the
  partial order over those. Where neither side dominates, that is the tie.

Every generic is closed at compile time, so a container sees only closed registrations and the seam
stays reflection-free end to end.

**Diagnostics about a `[DispatchRegistration]` method are reported only where that method is declared
in source.** The attribute is visible from every downstream compilation too, and reporting from each
of them would duplicate the message with no location to hang it on.

## Multiple and nested roots

A type implementing `IDispatchable<A>` and `IDispatchable<B>` gets two `Accept` overloads,
distinguished by parameter type, with the same body. It is the direct analogue of one handler
registered against two roots, and it falls out rather than needing a rule.

This is a real gain over a hardcoded root: a handler set covering only part of a hierarchy can have a
dispatcher typed to a narrower root, with the registration sweep narrowed to match.

Nested roots work out. `AetherObjectBase : GameObjectBase` implementing `IDispatchable<AetherObjectBase>`
introduces a second abstract `Accept` there, and a concrete `Ship` below it overrides both. `TRoot` is
invariant, so no conversion exists between `IDispatcher<GameObjectBase, _>` and
`IDispatcher<AetherObjectBase, _>` and every call site picks exactly one overload. The only ambiguity
is a dispatcher implementing both interfaces, which is a cast at the call site.

## Diagnostics

`SyncWith` holds SAB0101–SAB0105.

| Id | Severity | |
|---|---|---|
| SAB0201 | error | Subject must be partial so its `Accept` can be generated |
| SAB0202 | warning | Subject declares its own `Accept` for this root, so none is generated |
| SAB0203 | error | Type implements `IDispatchable<TRoot>` but is not convertible to `TRoot` |
| SAB0211 | error | `[DispatchRegistration]` method malformed — not two type parameters, or a constraint that names neither a root nor a handler type |
| SAB0212 | warning | `[DispatchRegistration]`'s subject parameter is not constrained to a type implementing `IDispatchable` |
| SAB0213 | error | No `[DispatchRegistration]` method found for the handler type named on a `[RegisterDispatch]` partial |
| SAB0214 | error | `[RegisterDispatch]` on a method that is not partial, already implemented, without a parameter to chain from, or in a type that is not partial throughout |
| SAB0215 | error | Two equally specific handlers for one subject |
| SAB0216 | warning | Handler type parameter could be declared `in` and isn't |

SAB0203 is what keeps `class Foo : IDispatchable<GameObjectBase>`, legal C# even when `Foo` is not a
game object, from surfacing as a constraint failure inside generated code.

SAB0212 is **a warning rather than an error deliberately**: the registration half stands on its own,
so the pairings still generate and still work. What does not work is dispatching to them from a
reference typed as the root, which is a different feature the consumer may simply not be using.

SAB0214 does not check that the registration call can actually chain off the named parameter. That
needs modelling extension receivers for both the classic and extension-block forms; the compiler
reports it instead, against the generated file.

## Open

- **Naming.** `[DispatchRegistration]` and `[RegisterDispatch]` are close enough to be mistaken for
  each other, and which one goes where is not guessable from the names.
