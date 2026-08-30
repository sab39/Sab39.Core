<#
.SYNOPSIS
Scaffolds a new Sab39.* project, either in a new sibling repo of this one - wired up to Sab39.Core's
shared build settings and initialized as a local git repo - or in an existing repo's solution.

.DESCRIPTION
The first two dot-separated components of the given name are the repo name; the whole name is the
project name. So Sab39.Foo creates repo Sab39.Foo containing project Sab39.Foo, and Sab39.Foo.Bar
creates - or extends - repo Sab39.Foo, adding project Sab39.Foo.Bar to it. Whether a repo is created
or extended depends only on whether its directory already exists.

The repo is created as a sibling of the Sab39.Core repo this script lives in, located via
$PSScriptRoot rather than a hardcoded path or git - so a copy of Sab39.Core somewhere else, even
one with its git metadata stripped, still scaffolds correctly next to itself.

Two different sharing mechanisms are used, deliberately. .editorconfig is symlinked, because it has
no include mechanism and nothing about it is expected to vary per repo. Directory.Build.props and
Directory.Build.targets are generated as real files that <Import> Sab39.Core's
Directory.Build.Common.props/.targets, so each repo keeps somewhere to put its own build settings.
All of those are repo-level, so they're only produced when the repo itself is being created - as is
the solution folder holding Sab39.Core's own projects, which are in the solution because the
Directory.Build wiring references them.

A project added to a repo that already has projects in it picks up default ProjectReferences to its
ancestors by name: for each ancestor from its parent down to the repo, that ancestor's .Core project
and then the ancestor itself, whichever of them the solution already contains.

-Include pulls another repo's projects into this repo's solution, in a solution folder of that repo's
name - the same shape the Sab39.Core folder has, and what a game repo does with the engine repo it's
built on. Includes are transitive: including a repo also includes whatever it includes, each read
from its own solution rather than copied out of the one that included it, so what lands here is what
each repo currently says about itself and not a stale copy of it.

-Include only affects solution membership: the ProjectReferences between the two repos' projects are
a per-project matter and stay hand-written.

.PARAMETER Name
Full project name, e.g. Sab39.Foo or Sab39.Foo.Bar. Needs at least two dot-separated components,
since the first two are the repo name. The repo sits next to the Sab39.Core repo, e.g.
C:\Code\Sab39.Foo, and the project in a folder of its own name beneath it. A two-component name is
therefore a repo's root project, and is only accepted when that repo is being created - or, with
-Include and no ProjectType, when that existing repo is the one being included *into*.

.PARAMETER ProjectType
The short template name you'd pass to 'dotnet new <ProjectType>' (e.g. classlib, console, wpf).
If omitted, available template names are listed and the script stops without creating anything -
unless -Include was given, in which case no project is created and only the includes are added.

.PARAMETER Include
One or more repo names, e.g. Sab39.Bar, whose projects are added to this repo's solution under a
solution folder of that name. Each must exist as a sibling of Sab39.Core and have a solution, which
is where its projects - and the further repos it includes - are read from. Repos the solution already
has are skipped when reached transitively, and rejected when named outright.

.EXAMPLE
New-Sab39Project.ps1 Sab39.Foo classlib

.EXAMPLE
New-Sab39Project.ps1 Sab39.Foo.Tests mstest

.EXAMPLE
New-Sab39Project.ps1 Sab39.Foo classlib -Include Sab39.Bar

.EXAMPLE
New-Sab39Project.ps1 Sab39.Foo -Include Sab39.Bar
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Name,

    [Parameter(Position = 1)]
    [string]$ProjectType,

    [string[]]$Include
)

# Without a project type there's normally nothing to do but say what the options are. With -Include
# there is: the includes alone are a whole job, so an omitted type means "just do those".
if (-not $ProjectType -and -not $Include) {
    Write-Host "Specify a project type - the short name you'd pass to 'dotnet new <type>'. Available project templates:"

    $lines = dotnet new list --type project
    $sepIdx = 0..($lines.Count - 1) | Where-Object { $lines[$_] -match '^-+\s+-+' } | Select-Object -First 1
    $sep = $lines[$sepIdx]
    $shortNameCol = [regex]::Matches($sep, '-+')[1]
    $start = $shortNameCol.Index
    $end = $start + $shortNameCol.Length

    $shortNames = @()
    for ($i = $sepIdx + 1; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ([string]::IsNullOrWhiteSpace($line) -or $line.Length -lt $start) { continue }
        $len = [Math]::Min($end, $line.Length) - $start
        if ($len -le 0) { continue }
        $col = $line.Substring($start, $len).Trim()
        if ($col) { $shortNames += ($col -split ',')[0] }
    }

    # classlib/console/mstest/blazor first since they're the ones actually used here; rest alphabetical.
    $priority = @('classlib', 'console', 'mstest', 'blazor')
    $rest = $shortNames | Where-Object { $priority -notcontains $_ } | Sort-Object -Unique
    Write-Host (($priority + $rest) -join ', ')
    return
}

# This script lives in <coreRoot>\Utils, and new repos are created as siblings of <coreRoot>.
# Derived from $PSScriptRoot rather than a hardcoded path or `git rev-parse`, so a relocated or
# git-stripped copy of Sab39.Core still scaffolds correctly relative to itself.
$coreRoot = Split-Path $PSScriptRoot -Parent
$coreName = Split-Path $coreRoot -Leaf
$codeRoot = Split-Path $coreRoot -Parent

# The first two components are the repo; the whole name is the project. One component gives no repo
# name to work with, so it's an error rather than a guess.
$parts = $Name -split '\.'
if ($parts.Count -lt 2) {
    throw "'$Name' has only one component. A name needs at least two dot-separated ones, since the first two are the repo name - e.g. Sab39.Foo, or Sab39.Foo.Bar for a project inside the Sab39.Foo repo."
}

$repoName = $parts[0..1] -join '.'
$root = Join-Path $codeRoot $repoName

# Reads one repo's solution for what -Include needs from it: the projects it owns, and the names of
# the repos it includes in turn. Only the *names* are taken from its out-of-repo entries, never the
# entries themselves - those are that solution's copy of another repo and can have drifted from it,
# so each repo is resolved from its own solution, which is the one authority on what it contains.
function Resolve-Sab39IncludeRepo {
    [CmdletBinding()]
    param([Parameter(Mandatory = $true)][string]$RepoName)

    $includeParts = $RepoName -split '\.'
    if ($includeParts.Count -ne 2) {
        throw "'$RepoName' isn't a repo name - a repo is exactly two dot-separated components, so that would be $($includeParts[0..1] -join '.')."
    }

    $includeRoot = Join-Path $codeRoot $RepoName
    if (-not (Test-Path $includeRoot)) {
        throw "No $RepoName repo at $includeRoot."
    }

    $includeSln = Get-ChildItem $includeRoot -Filter "$RepoName.sln*" | Select-Object -First 1 -ExpandProperty FullName
    if (-not $includeSln) {
        throw "$includeRoot has no $RepoName solution file, so there's nothing authoritative to take its project list from."
    }

    $projects = @()
    $dependsOn = @()
    foreach ($entry in @(dotnet sln $includeSln list | Where-Object { $_ -match '\.[^\\/.]+proj$' })) {
        $full = [IO.Path]::GetFullPath((Join-Path $includeRoot $entry))
        if ($entry -notmatch '^\.\.[\\/]') {
            $projects += $full
            continue
        }
        # Out-of-repo, so an include of its own. Which repo it is comes from where the resolved path
        # lands under the code root, rather than from the text, so any way of spelling it works.
        if (-not $full.StartsWith("$codeRoot$([IO.Path]::DirectorySeparatorChar)", [StringComparison]::OrdinalIgnoreCase)) {
            throw "$RepoName's solution has $entry, which is outside $codeRoot - not an include this can follow."
        }
        $dependsOn += ($full.Substring($codeRoot.Length + 1) -split '[\\/]')[0]
    }

    [pscustomobject]@{
        Name = $RepoName
        Projects = $projects
        DependsOn = @($dependsOn | Select-Object -Unique)
    }
}

# Resolved before anything is created, so a mistyped or missing include fails without leaving a
# half-made repo behind. Breadth-first from the named repos through whatever they include, with the
# repo being added to seeded as visited: a cycle back to it is simply where the walk stops.
$includeRepos = @()
if ($Include) {
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $seen.Add($repoName) | Out-Null

    $pending = [Collections.Generic.Queue[string]]::new()
    foreach ($includeName in $Include) {
        if ($includeName -eq $repoName) {
            throw "-Include $includeName names $repoName itself, which is the repo being included into."
        }
        if ($seen.Add($includeName)) { $pending.Enqueue($includeName) }
    }

    while ($pending.Count) {
        $resolved = Resolve-Sab39IncludeRepo $pending.Dequeue()
        $includeRepos += $resolved
        foreach ($dependency in $resolved.DependsOn) {
            if ($seen.Add($dependency)) { $pending.Enqueue($dependency) }
        }
    }
}

# An existing repo directory is the normal multi-project case, so it can't double as collision
# protection any more; the solution file has to be there for this to be a repo we scaffolded.
$isNewRepo = -not (Test-Path $root)

# -Include with no project type is a whole job on its own: add the includes and create nothing. That
# needs an existing repo to add them to - a repo is still only ever created along with its root
# project - and the name given is that repo, not a project in it.
$includeOnly = -not $ProjectType
if ($includeOnly) {
    if ($isNewRepo) {
        throw "There's no $repoName repo at $root to add $($Include -join ', ') to. A repo is created with its root project, so give a project type as well to create it."
    }
    if ($Name -ne $repoName) {
        throw "$Name names a project, so it needs a project type. To only add $($Include -join ', ') to its repo's solution, name the repo: $repoName."
    }
}

if ($isNewRepo) {
    New-Item -ItemType Directory -Path $root | Out-Null
    dotnet new sln -n $repoName -o $root
}
elseif (-not (Test-Path (Join-Path $root "$repoName.sln*"))) {
    throw "$root exists but has no $repoName solution file in it - unrelated folder, or a half-scaffolded repo."
}

$slnFile = Get-ChildItem $root -Filter "$repoName.sln*" | Select-Object -First 1 -ExpandProperty FullName

# Snapshot of what this repo already had, taken before anything is added to the solution: used both
# to reject a duplicate and to work out which default references the new project should get.
$slnProjects = @(dotnet sln $slnFile list | Where-Object { $_ -match '\.[^\\/.]+proj$' })

if ($isNewRepo) {
    # The Directory.Build wrapper gives every project here a ProjectReference to Sab39.Core's own
    # projects, which don't build from this solution unless they're in it. Taken from the Common
    # files rather than hardcoded, so this stays right if that wiring changes. They go in a solution
    # folder of their own: present and browsable, but out of the way of the repo's own projects.
    $commonContent = ('props', 'targets' | ForEach-Object { Get-Content (Join-Path $coreRoot "Directory.Build.Common.$_") -Raw }) -join "`n"
    $coreProjects = @(
        [regex]::Matches($commonContent, 'ProjectReference\s+Include="\$\(MSBuildThisFileDirectory\)([^"]+)"') |
            ForEach-Object { Join-Path $coreRoot $_.Groups[1].Value } | Select-Object -Unique
    )

    if ($coreProjects) {
        dotnet sln $slnFile add --include-references false --solution-folder $coreName @coreProjects
    }
    else {
        Write-Warning "No ProjectReference to a $coreName project found in Directory.Build.Common.props/.targets, so none were added to the solution. If that wiring still exists, this script's parsing of it has gone stale."
    }
}

# Which repos the solution already carries, from the ..\<repo>\ prefix their entries have - plus, for
# a repo just created, Sab39.Core, which the block above has this moment put there.
$existingIncludes = @(
    $slnProjects | ForEach-Object { if ($_ -match '^\.\.[\\/]([^\\/]+)[\\/]') { $Matches[1] } } | Select-Object -Unique
)
if ($isNewRepo) { $existingIncludes += $coreName }

# Naming one that's already there is a mistake worth reporting. Reaching one transitively isn't: two
# included repos sharing a dependency, or including a repo that also builds on Sab39.Core, is the
# ordinary case, and it just means there's nothing left to do for that one.
foreach ($includeName in $Include) {
    if ($existingIncludes -contains $includeName) {
        throw "$includeName is already in $(Split-Path $slnFile -Leaf)."
    }
}

$addedIncludes = @()
foreach ($includeRepo in @($includeRepos | Where-Object { $existingIncludes -notcontains $_.Name })) {
    if (-not $includeRepo.Projects) {
        Write-Warning "$($includeRepo.Name)'s solution lists none of its own projects, so nothing was added for it."
        continue
    }
    dotnet sln $slnFile add --include-references false --solution-folder $includeRepo.Name @($includeRepo.Projects)
    $addedIncludes += $includeRepo.Name
}

$includeSummary = if ($addedIncludes) { " Including $($addedIncludes -join ', ')." }

if ($includeOnly) {
    if ($addedIncludes) {
        Write-Host "Added $($addedIncludes -join ', ') to $(Split-Path $slnFile -Leaf) in $root."
    }
    return
}

$projectDir = Join-Path $root $Name
if (-not $isNewRepo) {
    # A root-named project is only ever the one a repo is created with, so a two-component name into
    # an existing repo is always a mistake - whether or not that root project is still there.
    if ($Name -eq $repoName) {
        throw "$Name names the root project of the $repoName repo, which already exists. A root project can only be created along with its repo; give the new project a longer name, e.g. $Name.Core."
    }
    if (Test-Path $projectDir) {
        throw "$projectDir already exists."
    }
    if ($slnProjects -match "[\\/]$([regex]::Escape($Name))\.[^\\/.]+proj$") {
        throw "$Name is already a project in $(Split-Path $slnFile -Leaf)."
    }
}

# A repo isn't meant to have both X and X.Core. Adding the Core second is allowed, but it's worth
# saying so, since the default reference below then points from the Core at the root - the opposite
# of the direction that pairing usually wants.
$coreParent = if ($parts[-1] -eq 'Core') { $parts[0..($parts.Count - 2)] -join '.' }
if ($coreParent -and ($slnProjects | Where-Object { [IO.Path]::GetFileNameWithoutExtension($_) -eq $coreParent })) {
    Write-Warning "$coreParent is already a project in $(Split-Path $slnFile -Leaf); a repo normally has one of $coreParent and $Name, not both. $Name will reference $coreParent - reverse or remove that if it's the wrong way round."
}

dotnet new $ProjectType -n $Name -o $projectDir

# A template is free to scaffold more than one project, so add whatever it actually produced rather
# than assuming a single <Name>.<x>proj.
$projFiles = @(Get-ChildItem $projectDir -Recurse -Filter '*.*proj' | Select-Object -ExpandProperty FullName)
if (-not $projFiles) {
    throw "'dotnet new $ProjectType' produced no project file under $projectDir."
}

# --include-references defaults to true, which would pull Sab39.Core's own analyzer/codegen/core
# projects - reached via the Directory.Build wrapper - into this solution alongside the new project.
dotnet sln $slnFile add --include-references false @projFiles

# Default references: walk up the name one component at a time, from the new project's parent down
# to the repo, and for each ancestor take its .Core project then the ancestor itself. So
# Sab39.Foo.Top.Middle.Bottom looks for Sab39.Foo.Top.Middle.Core, Sab39.Foo.Top.Middle,
# Sab39.Foo.Top.Core, Sab39.Foo.Top, Sab39.Foo.Core, Sab39.Foo - in that order. Whichever of those
# are already projects in the solution get referenced; the rest are simply absent.
$candidates = @()
for ($i = $parts.Count - 1; $i -ge 2; $i--) {
    $ancestor = $parts[0..($i - 1)] -join '.'
    # An ancestor's own .Core can name the new project itself, e.g. adding Sab39.Foo.Core.
    $candidates += @("$ancestor.Core", $ancestor) | Where-Object { $_ -ne $Name }
}

$refs = @(
    foreach ($candidate in $candidates) {
        $match = $slnProjects | Where-Object { [IO.Path]::GetFileNameWithoutExtension($_) -eq $candidate } | Select-Object -First 1
        if ($match) { Join-Path $root $match }
    }
)

if ($refs) {
    foreach ($projFile in $projFiles) {
        dotnet add $projFile reference @refs
    }
}

$refSummary = if ($refs) {
    " Referencing $(($refs | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) }) -join ', ')."
}

if (-not $isNewRepo) {
    Write-Host "Added $Name ($ProjectType, $($projFiles.Count) project$(if ($projFiles.Count -ne 1) { 's' })) to the existing $(Split-Path $slnFile -Leaf) in $root.$refSummary$includeSummary"
    return
}

# Everything from here down is repo-level, and only applies when the repo is the one just created.

# Relative symlink target, resolved against the new repo's own folder - which is a sibling of
# $coreRoot, hence the "..\$coreName\" form. Kept relative so the pair of repos stays movable.
New-Item -ItemType SymbolicLink -Path (Join-Path $root ".editorconfig") -Target "..\$coreName\.editorconfig" | Out-Null

# Directory.Build.props/.targets are real files rather than symlinks so this repo has somewhere to
# put build settings of its own - anything added after the Import overrides the shared value.
foreach ($ext in 'props', 'targets') {
    $wrapper = @"
<Project>

  <!--
    Shared Sab39.* build settings live in $coreName\Directory.Build.Common.$ext. This file is the
    per-repo wrapper: add anything specific to this repo *after* the Import, where it overrides.
  -->

  <Import Project="`$(MSBuildThisFileDirectory)..\$coreName\Directory.Build.Common.$ext" />

</Project>
"@
    Set-Content -Path (Join-Path $root "Directory.Build.$ext") -Value $wrapper
}

dotnet new gitignore -o $root

# Local-only files (*.local.*) are never published, even in a repo with a pushed upstream.
Add-Content -Path (Join-Path $root ".gitignore") -Value @"

# Local-only files, not for the published repo
*.local.*
"@

# Everything here is a real per-repo file, so all three are Solution Items. .editorconfig is not -
# it's a symlink to Sab39.Core's copy, not a file this repo owns.
$solutionItems = '.gitignore', 'Directory.Build.props', 'Directory.Build.targets'
$itemLines = ($solutionItems | ForEach-Object { "    <File Path=`"$_`" />" }) -join "`r`n"
$folderBlock = "  <Folder Name=`"/Solution Items/`">`r`n$itemLines`r`n  </Folder>`r`n"

$slnContent = Get-Content $slnFile -Raw
$slnContent = $slnContent -replace '<Solution>\r?\n', "<Solution>`r`n$folderBlock"
Set-Content -Path $slnFile -Value $slnContent -NoNewline

git -C $root init

Write-Host "Created $root (solution $(Split-Path $slnFile -Leaf), project $Name from $ProjectType), wired to $coreName, git-initialized.$refSummary$includeSummary"
