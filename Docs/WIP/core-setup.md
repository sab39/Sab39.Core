# Sab39.Core setup

Fleshing out the actual content of Sab39.Core now that the repo scaffolding exists: solution, three
projects, shared `.editorconfig` and `Directory.Build.Common.props`/`.targets`.

> **Maintaining this doc.** Record decisions and measured facts — not transient status, not verification
> status, not history. It's re-read by every future agent before any work starts, so everything here
> has to earn that: "we considered X and rejected it" only does when it stops *every* future reader
> asking again. (Task-list state is this doc's job and is the exception.)

**Architecture lives in `Docs/architecture.md`** — what's in the repo, how the build plumbing and
the analyzers and `Sab39.Core.Components` work, and the open design questions. This one is status:
what's done, what isn't, and what to do next.

## Task list

1. [x] `.gitignore` — `*.local.*`, the local-only file convention
2. [~] **`.editorconfig` — full pass.** Written from `Docs/csharp-style.md`, which is the canonical
   statement of house style. Outstanding: the open questions listed at the end of `csharp-style.md`,
   which need `FormattingScratch.cs` sections U–Z answered before this can be called done. Sections
   A–T are annotated and written up in `csharp-style.md`; that doc's "Not yet decided" list is the
   outstanding input.
3. [ ] **`Directory.Build.Common.props` — full pass.** What it sets so far, and the severity policy
   behind it, are in `architecture.md`. Not yet reviewed end to end.
4. [x] **Analyzer + fixer for the var / target-typed-new rule** (SAB0001).
5. [x] `CollectionExtensions`.
6. [x] **Analyzer + fixer for the braces rule** (SAB0002).
7. [x] **Split `Directory.Build.props`/`.targets` from symlink to Common-file-plus-import.** Done in
   this repo and in `New-Sab39Project.ps1`'s scaffolding.
8. [x] **`New-Sab39Project.ps1`: multi-project repo/solution support.**
9. [x] **`New-Sab39Project.ps1`: trim the no-`-ProjectType` template listing.**
10. [x] **`New-Sab39Project.ps1` lives in `Utils\` here.**
11. [x] **`Sab39.Core.Components`** — property-change plumbing.

## Expected analyzer diagnostic count

The `TESTING_ANALYZER` build (command in `architecture.md`) should report **21 diagnostics**:
8 × SAB0001, 10 × SAB0002, 2 × IDE0090, 1 × IDE0007. `AnalyzerScratch.cs` currently holds 37
annotated cases. Update this when cases are added.

## Notes

- **After task 2 is complete:** run the finished ruleset over a *copy* of `Sab39.Core.Analyzers`' own
  source to check the house style against real code. The analyzer can't run on itself (circular), so
  this needs the files copied into a project that references it.
- No analyzer unit-test project yet. Behaviour is currently pinned only by the scratch files and a
  manual build, which won't catch a regression. Worth considering once the rule set stops moving.
