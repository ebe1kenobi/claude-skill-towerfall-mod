<#
.SYNOPSIS
  Cree le squelette d'un mod TowerFall / FortRise 5 a la maniere du depot d'Eric.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File New-TowerFallMod.ps1 -Name Juggernaut -Slug gamemode-juggernaut -Description "Versus mode: ..."

  Produit D:\__dev\code\tf-mod-fortrise-gamemode-juggernaut\ avec :
    ModFile\meta.json, script\*.bat, VSCode\TFModFortRiseJuggernaut.csproj,
    VSCode\TFModFortRiseJuggernautModule.cs, ...Settings.cs, Core\IHookable.cs, Core\Logger.cs,
    README.md, .gitignore
#>
param(
  # Nom en PascalCase : donne le namespace TFModFortRise<Name> et le dossier Ebe1.<Name>.
  [Parameter(Mandatory = $true)][string]$Name,
  # Suffixe du depot : tf-mod-fortrise-<Slug> (ex. gamemode-juggernaut, variant-storm, pickup-gravity).
  [Parameter(Mandatory = $true)][string]$Slug,
  # "name" du meta.json : identifiant FortRise du mod (celui que GetApi et les dependances citent).
  [string]$MetaName = $Name,
  [string]$Description = "TODO",
  [string]$Root = "D:\__dev\code"
)

$ErrorActionPreference = "Stop"

if ($Name -notmatch '^[A-Z][A-Za-z0-9]*$') {
  throw "Name doit etre un identifiant PascalCase (lettres et chiffres) : '$Name'"
}
# FortRise ecarte SANS UNE LIGNE de journal un meta.json dont le nom contient un tiret.
if ($MetaName -notmatch '^[\w\s.]+$') {
  throw "MetaName refuse par FortRise (lettres, chiffres, _, espace, point ; pas de tiret) : '$MetaName'"
}
if ($Description -match '"') {
  throw "Description : pas de guillemets doubles (elle va dans du JSON et du XML)"
}

$project = "TFModFortRise$Name"
$modDir  = "Ebe1.$Name"
$repo    = Join-Path $Root "tf-mod-fortrise-$Slug"
$template = Join-Path $PSScriptRoot "..\assets\template"

if (Test-Path $repo) { throw "Le dossier existe deja : $repo" }

$map = @{
  '__PROJECT__'  = $project
  '__META__'     = $MetaName
  '__MODDIR__'   = $modDir
  '__REPOPATH__' = $repo
  '__DRIVE__'    = $repo.Substring(0, 2)
  '__DESC__'     = $Description
}

$utf8 = New-Object System.Text.UTF8Encoding($false)
$templateFull = (Resolve-Path $template).Path

Get-ChildItem $templateFull -Recurse -File | ForEach-Object {
  $relative = $_.FullName.Substring($templateFull.Length).TrimStart('\')
  foreach ($k in $map.Keys) { $relative = $relative.Replace($k, $map[$k]) }
  if ($relative -eq 'gitignore.txt') { $relative = '.gitignore' }

  $target = Join-Path $repo $relative
  New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null

  $text = [System.IO.File]::ReadAllText($_.FullName)
  foreach ($k in $map.Keys) { $text = $text.Replace($k, $map[$k]) }
  # Fins de ligne Windows partout (les .bat en ont besoin), UTF-8 sans BOM.
  $text = $text -replace "`r?`n", "`r`n"
  [System.IO.File]::WriteAllText($target, $text, $utf8)
}

New-Item -ItemType Directory -Force (Join-Path $repo "ModFile\Content\Atlas") | Out-Null

Write-Output "Mod cree : $repo"
Write-Output "  projet    : VSCode\$project.csproj"
Write-Output "  meta name : $MetaName   (dossier deploye : Mods\$modDir)"
Write-Output "Compiler : cd '$repo\VSCode'; dotnet build"


