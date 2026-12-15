<#
.SYNOPSIS
  Fonctions pour piloter TowerFall par le mod Probe, depuis PowerShell.

.DESCRIPTION
  A charger par dot-source dans la commande qui pilote :

    . "$HOME\.claude\skills\towerfall-mod\scripts\ProbeDrive.ps1"
    Send-Probe 'Down 4', 'C 4'
    Wait-Probe { $_.scene -eq 'Level' } -Timeout 60
    (Get-ProbeState).'ui.selected'

  Les commandes d'un outil de Claude ne gardent pas l'etat d'un appel a l'autre :
  dot-sourcer le fichier au debut de CHAQUE commande qui s'en sert.
#>

$script:ProbeDir = "C:\Program Files (x86)\Steam\steamapps\common\TowerFall\FortRise\Saves\Probe"

function Get-ProbeState {
  <# Lit state.txt en table : cle=valeur par ligne. $null si le fichier manque. #>
  $file = Join-Path $script:ProbeDir "state.txt"
  if (-not (Test-Path $file)) { return $null }

  $state = [ordered]@{}
  foreach ($line in [System.IO.File]::ReadAllLines($file)) {
    $i = $line.IndexOf('=')
    if ($i -gt 0) { $state[$line.Substring(0, $i)] = $line.Substring($i + 1) }
  }

  # L'etat n'est frais que si le jeu l'a ecrit il y a peu : jeu ferme ou bloque, le
  # fichier reste tel quel et ne le dit pas.
  $age = $null
  if ($state['time']) {
    $written = [datetime]::ParseExact($state['time'], 'HH:mm:ss', $null)
    $age = [math]::Abs(((Get-Date) - $written).TotalSeconds)
  }
  $state['fresh'] = ($null -ne $age -and $age -lt 5)

  return [pscustomobject]$state
}

function Send-Probe {
  <#
    Ajoute des ordres a input.txt (un par element) : 'Down 4', 'C', 'wait 30',
    'take 1', 'release 1', 'auto off', 'clear'. Ajoute plutot qu'ecraser : un ordre
    pas encore lu n'est pas perdu.
  #>
  param([Parameter(Mandatory = $true)][string[]]$Lines)

  New-Item -ItemType Directory -Force $script:ProbeDir | Out-Null
  $file = Join-Path $script:ProbeDir "input.txt"
  [System.IO.File]::AppendAllLines($file, [string[]]$Lines)
}

function Wait-Probe {
  <#
    Attend que la condition soit vraie sur l'etat ($_ = Get-ProbeState), et que la file
    de touches soit vide. Rend l'etat, ou leve apres -Timeout secondes en disant ou l'on
    en est - jamais de reussite silencieuse.
  #>
  param(
    [Parameter(Mandatory = $true)][scriptblock]$Until,
    [int]$Timeout = 30
  )

  $deadline = (Get-Date).AddSeconds($Timeout)
  $state = $null

  while ((Get-Date) -lt $deadline) {
    $state = Get-ProbeState
    if ($state -and $state.fresh -and $state.queue -eq '0' `
        -and (Test-Path (Join-Path $script:ProbeDir "input.txt")) -eq $false `
        -and ($state | ForEach-Object $Until)) {
      return $state
    }
    Start-Sleep -Milliseconds 250
  }

  $where = if ($state) { "scene=$($state.scene) selected=$($state.'ui.selected') queue=$($state.queue) fresh=$($state.fresh)" } else { "pas de state.txt" }
  throw "Wait-Probe : delai depasse ($where)"
}

function Clear-Probe {
  <# Vide la file en jeu et retire un input.txt laisse en plan (sinon il se jouera au prochain demarrage). #>
  $file = Join-Path $script:ProbeDir "input.txt"
  if (Test-Path $file) { Remove-Item $file }

  # 'clear' seulement si le jeu tourne : sinon ce serait justement l'ordre laisse en plan.
  $state = Get-ProbeState
  if ($state -and $state.fresh) { Send-Probe 'clear' }
}
