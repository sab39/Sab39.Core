<#
.SYNOPSIS
Scaffolds a new Sab39.* solution alongside this repo, wired up to Sab39.Core's shared build
settings, and initialized as a local git repo.

.DESCRIPTION
The new repo is created as a sibling of the Sab39.Core repo this script lives in, located via
$PSScriptRoot rather than a hardcoded path or git - so a copy of Sab39.Core somewhere else, even
one with its git metadata stripped, still scaffolds correctly next to itself.

Two different sharing mechanisms are used, deliberately. .editorconfig is symlinked, because it has
no include mechanism and nothing about it is expected to vary per repo. Directory.Build.props and
Directory.Build.targets are generated as real files that <Import> Sab39.Core's
Directory.Build.Common.props/.targets, so each repo keeps somewhere to put its own build settings.

.PARAMETER Name
Full project/solution name, e.g. Sab39.Foo. Created next to the Sab39.Core repo, e.g. C:\Code\Sab39.Foo.

.PARAMETER ProjectType
The short template name you'd pass to 'dotnet new <ProjectType>' (e.g. classlib, console, wpf).
If omitted, available template names are listed and the script stops without creating anything.

.EXAMPLE
New-Sab39Project.ps1 Sab39.Foo classlib
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Name,

    [Parameter(Position = 1)]
    [string]$ProjectType
)

if (-not $ProjectType) {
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

$root = Join-Path $codeRoot $Name
if (Test-Path $root) {
    throw "$root already exists."
}

New-Item -ItemType Directory -Path $root | Out-Null

dotnet new sln -n $Name -o $root
$slnFile = Get-ChildItem $root -Filter "$Name.sln*" | Select-Object -First 1 -ExpandProperty FullName

$projectDir = Join-Path $root $Name
dotnet new $ProjectType -n $Name -o $projectDir
$projFile = Get-ChildItem $projectDir -Filter "$Name.*proj" | Select-Object -First 1 -ExpandProperty FullName

dotnet sln $slnFile add $projFile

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

# Everything here is a real per-repo file, so all three are Solution Items. .editorconfig is not -
# it's a symlink to Sab39.Core's copy, not a file this repo owns.
$solutionItems = '.gitignore', 'Directory.Build.props', 'Directory.Build.targets'
$itemLines = ($solutionItems | ForEach-Object { "    <File Path=`"$_`" />" }) -join "`r`n"
$folderBlock = "  <Folder Name=`"/Solution Items/`">`r`n$itemLines`r`n  </Folder>`r`n"

$slnContent = Get-Content $slnFile -Raw
$slnContent = $slnContent -replace '<Solution>\r?\n', "<Solution>`r`n$folderBlock"
Set-Content -Path $slnFile -Value $slnContent -NoNewline

git -C $root init

Write-Host "Created $root ($ProjectType, solution $(Split-Path $slnFile -Leaf)), wired to $coreName, git-initialized."
