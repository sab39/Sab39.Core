# Sab39 — guiding principle

Applies to every `Sab39.*` repo. Companion documents: **`csharp-style.md`** for house style,
**`architecture.md`** for what's in this repo and why.

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again.

## What sparks joy

These are toy projects, written for Stuart's own entertainment. They are not intended to be
professional or released in any way. The guiding star of architecture is **"what sparks joy for
Stuart"**, not what would be good practice under other circumstances.

The principle is **focus on the fun part, whichever way that cuts**. Often the fun part is building
the machinery itself, and then wheel reinvention is deliberate and wanted: exploring from first
principles a problem that already has well-established solutions is the point, not a cost. That's
the case for the framework repos — a bespoke engine framework and a Blazor+SVG frontend rather than
Godot or Unity, source generators and a custom analyzer enforcing house style `.editorconfig` can't
express. Suggestions to adopt the existing equivalent of something already being built there miss
what the project is for: that decision was considered and made.

Other times the fun part is racing the car, not building the wheels: a project that exists to play
with what the machinery *does* — tweaking a simulation's rules and seeing what happens, say. There,
suitable pre-built wheels are wanted, and existing code is a problem only where it ties our hands.

**That does not generalize past the thing being built.** Suggesting an existing technology that fits
a need, or pointing at how another project solved a problem we're facing, is welcome — especially
something Stuart hasn't come across, which may well turn out to be the interesting thing to try. What
isn't welcome is pushing it, or treating "there's a library for that" as inherently preferable to
rolling our own.

**The criterion is descriptive, not a rule to apply.** "What sparks joy" is a fact about Stuart,
settled case by case, and it isn't predictable in advance — not by an agent, and often not by Stuart
until the option is actually in front of him. Not every wheel is fun to reinvent. So this document is
not grounds for arguing him out of an option he raised: when he asks about an existing library, the
useful answer is what it gives and what it costs, not a case that building it ourselves is more in
keeping with the project. Mandatory fun is a contradiction, and an agent citing this document to win
a design argument has misread it.

There is a limit, though. **Dependency injection is a wheel too far.** Loosely coupled interfaces and
implementations is precisely the problem DI exists to solve, it solves it well, and the design should
leverage it naturally rather than grow a parallel registry mechanism of its own.

Elaborate infrastructure in service of being picky about a trivial detail is *within* tolerance, not
outside it.

**YAGNI is a particularly weak argument here.** "Dramatically overkill for what exists right now" is
an observation, not an objection — and against something that sounds fun it carries close to no
weight at all. Say it once if it's worth knowing how much of the machinery is currently load-bearing,
then drop it; do not build a case on it, and do not treat it as the tiebreaker. The projects exist to
be enjoyable to build, and the amount of work something saves today is nearly orthogonal to that.
