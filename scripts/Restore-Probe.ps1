<#
.SYNOPSIS
  Remet en place le mod Probe (Ebe1.Probe) a partir de l'instantane du skill.

.DESCRIPTION
  Recopie assets\probe dans <Root>\tf-mod-fortrise-probe, en y posant les chemins de
  cette machine, puis (avec -Deploy) compile et deploie le mod dans FortRise\Mods.

  Le depot d'Eric a sa propre copie, versionnee : si elle existe, ce script refuse de
  l'ecraser. Compiler et deployer alors depuis ce depot (voir references\probe.md).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Restore-Probe.ps1 -Deploy
#>
param(
  [string]$Root = "D:\__dev\code",
  # Le dossier FortRise du jeu (celui qui contient FortRise.exe et Mods\).
  [string]$FortRise = "C:\Program Files (x86)\Steam\steamapps\common\TowerFall\FortRise",
  # Compile puis deploie (release\Ebe1.Probe recopie dans Mods\, doublon retire).
  [switch]$Deploy
)

$ErrorActionPreference = "Stop"

$repo = Join-Path $Root "tf-mod-fortrise-probe"
$source = (Resolve-Path (Join-Path $PSScriptRoot "..\assets\probe")).Path
$FortRise = $FortRise.TrimEnd('\')

if (-not (Test-Path (Join-Path $FortRise "FortRise.exe"))) {
  throw "FortRise.exe introuvable dans '$FortRise' : installer FortRise d'abord (references\installation.md)"
}
if (Test-Path $repo) {
  throw "Le depot existe deja : $repo. Compiler et deployer depuis lui (references\probe.md)."
}

$map = @{
  '__REPOPATH__'  = $repo
  '__DRIVE__'     = $repo.Substring(0, 2)
  '__FORTRISE__'  = $FortRise
  '__GAMEDRIVE__' = $FortRise.Substring(0, 2)
}

$utf8 = New-Object System.Text.UTF8Encoding($false)

Get-ChildItem $source -Recurse -File | ForEach-Object {
  $relative = $_.FullName.Substring($source.Length).TrimStart('\')
  if ($relative -eq 'gitignore.txt') { $relative = '.gitignore' }

  $target = Join-Path $repo $relative
  New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null

  $text = [System.IO.File]::ReadAllText($_.FullName)
  foreach ($k in $map.Keys) { $text = $text.Replace($k, $map[$k]) }
  # Les .bat veulent des fins de ligne Windows ; le reste les supporte.
  $text = $text -replace "`r?`n", "`r`n"
  [System.IO.File]::WriteAllText($target, $text, $utf8)
}

Write-Output "Probe recopie dans $repo"

if (-not $Deploy) {
  Write-Output "Deployer : relancer avec -Deploy, ou voir references\probe.md"
  return
}

# Compiler SANS la publication automatique de FortRise.Configuration : elle poserait un
# second dossier Mods\TFModFortRiseProbe a cote de Mods\Ebe1.Probe, et le jeu ne
# demarrerait plus ("An item with the same key has already been added").
Push-Location (Join-Path $repo "VSCode")
try {
  dotnet build -p:ModEnablePublish=false
  if ($LASTEXITCODE -ne 0) { throw "La compilation a echoue" }
}
finally { Pop-Location }

# release_deploy.bat : release\Ebe1.Probe puis recopie dans Mods\ (efface aussi le doublon).
cmd /c "set `"NoDefaultCurrentDirectoryInExePath=`" && cd /d `"$repo\script`" && .\release_deploy.bat"

$deployed = Join-Path $FortRise "Mods\Ebe1.Probe\TFModFortRiseProbe.dll"
if (-not (Test-Path $deployed)) { throw "Deploiement rate : $deployed absent" }
if (Test-Path (Join-Path $FortRise "Mods\TFModFortRiseProbe")) {
  throw "Doublon Mods\TFModFortRiseProbe present : le supprimer avant de lancer le jeu"
}

Write-Output "Deploye : $deployed"
Write-Output "Penser a retirer `"Ebe1.Probe`" de Mods\blacklist.txt pour l'activer (et a l'y remettre ensuite)."
