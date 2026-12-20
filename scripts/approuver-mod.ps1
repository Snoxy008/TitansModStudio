<#
  Publie un mod soumis par issue quand il contient du code (le robot ne peut pas le compiler).
  1. Relis le code dans l'issue (le robot a joint le rapport de vérification).
  2. .\scripts\approuver-mod.cmd 12        (12 = numéro de l'issue)
  Le script télécharge le mod, le vérifie, compile son code, le range dans library\mods, pousse, et ferme l'issue.
#>
param([Parameter(Mandatory)][int]$Issue)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
& git pull -q
$body = Join-Path $env:TEMP "tms-issue-$Issue.md"
& gh issue view $Issue --json body -q .body | Set-Content $body -Encoding utf8
$idFile = Join-Path $env:TEMP "tms-issue-$Issue.id"
& python tools/tms.py import-issue $body --apply --allow-code --id-file $idFile --report "$env:TEMP\tms-report.md"
if ($LASTEXITCODE -ne 0) { Get-Content "$env:TEMP\tms-report.md"; throw "Mod refusé par la vérification." }
$id = (Get-Content $idFile).Trim()
if (Test-Path "library\mods\$id\src") { & "$PSScriptRoot\compiler-mod.ps1" -Id $id }
& git add "library/mods/$id"
& git commit -q -m "Bibliothèque : $id (#$Issue)"
& git push -q
& gh issue comment $Issue --body "🎉 **Publié !** Code relu et compilé par un mainteneur. Le mod apparaîtra dans la bibliothèque du jeu (menu MODS, onglet Bibliothèque) dans quelques minutes."
& gh issue close $Issue --reason completed
Write-Host "Publié : $id" -ForegroundColor Green
