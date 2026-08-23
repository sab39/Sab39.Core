<#
.SYNOPSIS
Scaffolds a new Sab39.* solution alongside this repo, wired up to the shared Sab39.Core
.editorconfig / Directory.Build.props via symlink, and initialized as a local git repo.

.DESCRIPTION
The new repo is created as a sibling of the Sab39.Core repo this script lives in, located via
$PSScriptRoot rather than a hardcoded path or git - so a copy of Sab39.Core somewhere else, even
one with its git metadata stripped, still scaffolds correctly next to itself.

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

# Relative symlink targets, resolved against the new repo's own folder - which is a sibling of
# $coreRoot, hence the "..\$coreName\" form. Kept relative so the pair of repos stays movable.
New-Item -ItemType SymbolicLink -Path (Join-Path $root ".editorconfig") -Target "..\$coreName\.editorconfig" | Out-Null
New-Item -ItemType SymbolicLink -Path (Join-Path $root "Directory.Build.props") -Target "..\$coreName\Directory.Build.props" | Out-Null

dotnet new gitignore -o $root

# .gitignore is generated fresh per-project (unlike .editorconfig/Directory.Build.props, which are
# maintained in Sab39.Core and symlinked in), so it's the only one of the three added as a Solution Item.
$slnContent = Get-Content $slnFile -Raw
$slnContent = $slnContent -replace '<Solution>\r?\n', "<Solution>`r`n  <Folder Name=`"/Solution Items/`">`r`n    <File Path=`".gitignore`" />`r`n  </Folder>`r`n"
Set-Content -Path $slnFile -Value $slnContent -NoNewline

git -C $root init

Write-Host "Created $root ($ProjectType, solution $(Split-Path $slnFile -Leaf)), symlinked to $coreName, git-initialized."
