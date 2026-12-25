<#
.SYNOPSIS
  Baut den ChoiceX - We aRe oNe - Player, erzeugt den Installer und veröffentlicht optional ein GitHub-Release.

.EXAMPLE
  .\build-release.ps1              # nur bauen -> dist\ChoiceX-We-aRe-oNe-Player-Setup-<Version>.exe
  .\build-release.ps1 -Publish     # zusätzlich Tag setzen, pushen und Release mit Setup anlegen
#>
param(
    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'WaoPlayer\WaoPlayer.csproj'
$dist = Join-Path $root 'dist'
$appDir = Join-Path $dist 'app'

# Version aus der Projektdatei lesen
[xml]$csproj = Get-Content $project
$version = ($csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if (-not $version) { throw 'Keine Version in WaoPlayer.csproj gefunden.' }
Write-Host "ChoiceX - We aRe oNe - Player $version" -ForegroundColor Cyan

# Inno Setup finden
$isccCandidates = @(
    "$env:LocalAppData\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 wurde nicht gefunden. Installation: winget install JRSoftware.InnoSetup' }

# Aufräumen und veröffentlichen (self-contained, .NET ist enthalten)
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $appDir | Out-Null

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -o $appDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish fehlgeschlagen.' }

# Nur das Nötige in den Installer übernehmen
Get-ChildItem $appDir -Include *.pdb, *.xml -Recurse | Remove-Item -Force
if (-not (Test-Path (Join-Path $appDir 'WeAreOnePlayer.exe'))) { throw 'WeAreOnePlayer.exe fehlt im Publish-Ordner.' }
if (-not (Test-Path (Join-Path $appDir 'Assets'))) { throw 'Assets-Ordner fehlt im Publish-Ordner.' }

# Installer bauen
& $iscc /Q "/DAppVersion=$version" "/DSourceDir=$appDir" (Join-Path $root 'installer\WaoPlayer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup fehlgeschlagen.' }

$setup = Join-Path $dist "ChoiceX-We-aRe-oNe-Player-Setup-$version.exe"
if (-not (Test-Path $setup)) { throw "Installer wurde nicht erzeugt: $setup" }
$sizeMb = [Math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host "Installer: $setup ($sizeMb MB)" -ForegroundColor Green

if (-not $Publish) { return }

# Release-Text aus dem Changelog der aktuellen Version
$changelog = Get-Content (Join-Path $root 'WaoPlayer\Changelog.cs') -Raw
$notes = "ChoiceX - We aRe oNe - Player $version"
$pattern = 'new\("' + [regex]::Escape($version) + '",\s*\[(?<items>[\s\S]*?)\]\)'
$match = [regex]::Match($changelog, $pattern)
if ($match.Success) {
    $lines = [regex]::Matches($match.Groups['items'].Value, '"([^"]+)"') | ForEach-Object { '- ' + $_.Groups[1].Value }
    if ($lines) { $notes = ($lines -join "`n") }
}
$notesFile = Join-Path $dist 'release-notes.md'
[IO.File]::WriteAllText($notesFile, $notes, (New-Object Text.UTF8Encoding $false))

# stderr nativer Programme nicht in den Fehlerstrom umleiten: unter Stop würde
# ein fehlendes Tag oder Release das Skript sonst vor der Exit-Code-Prüfung beenden.
gh auth status | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Nicht bei GitHub angemeldet. Bitte zuerst: gh auth login' }

$tag = "v$version"
git -C $root rev-parse -q --verify "refs/tags/$tag" | Out-Null
if ($LASTEXITCODE -ne 0) {
    git -C $root tag -a $tag -m "ChoiceX - We aRe oNe - Player $version"
    if ($LASTEXITCODE -ne 0) { throw 'git tag fehlgeschlagen.' }
}
git -C $root push origin HEAD --tags
if ($LASTEXITCODE -ne 0) { throw 'git push fehlgeschlagen.' }

gh release view $tag | Out-Null
if ($LASTEXITCODE -eq 0) {
    gh release upload $tag $setup --clobber
} else {
    gh release create $tag $setup --title "ChoiceX - We aRe oNe - Player $version" --notes-file $notesFile
}
if ($LASTEXITCODE -ne 0) { throw 'GitHub-Release fehlgeschlagen.' }

# Die Mac-DMGs entstehen im Workflow mac-dmg nach dem Release und werden dort angehängt.
Write-Host "Release $tag veröffentlicht. Die macOS-DMGs werden vom Workflow mac-dmg nachgezogen." -ForegroundColor Green
