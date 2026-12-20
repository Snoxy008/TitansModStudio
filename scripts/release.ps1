<#
  Fabrique une version du gestionnaire de mods et (option) la publie sur GitHub.

    .\scripts\release.cmd                 # construit dist\TitansModStudio.zip + dist\TitansModStudio-Setup.exe
    .\scripts\release.cmd -Publish        # + crée la release GitHub vX.Y.Z (gh doit être connecté)

  Les plugins se compilent contre les DLL du jeu : il faut Titans Tamer installé
  (variable TITANS_TAMER_DIR, ou dépôt cloné dans le dossier du jeu).
  La version est celle de src\Installer\Installer.csproj.
#>
param(
  [switch]$Publish,
  [string]$Notes = "",
  [string]$GameDir = $env:TITANS_TAMER_DIR
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
if (-not $GameDir) { $GameDir = (Resolve-Path "$root\..").Path }
if (-not (Test-Path "$GameDir\Titans Tamer.exe")) { throw "Jeu introuvable ($GameDir). Indique-le avec -GameDir ou TITANS_TAMER_DIR." }

[xml]$proj = Get-Content "$root\src\Installer\Installer.csproj"
$version = ($proj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
Write-Host "== Titans Mod Studio $version" -ForegroundColor Magenta

$dist = "$root\dist"; $stage = "$dist\stage"
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\runtime\plugins", "$stage\runtime\patchers" | Out-Null

function Build($csproj, $out) {
  Write-Host "-> $csproj"
  & dotnet build $csproj -c Release -o $out -p:DeployToGame=false "-p:GameDir=$GameDir\" --nologo -v q
  if ($LASTEXITCODE -ne 0) { throw "Échec de compilation : $csproj" }
}

Build "src\Runtime\ModManager\ModManager.csproj" "$dist\obj\mm"
Build "src\Runtime\CustomContent\CustomContent.csproj" "$dist\obj\cc"
Build "src\Runtime\ModManagerPatcher\ModManagerPatcher.csproj" "$dist\obj\pa"
Build "src\Installer\Installer.csproj" "$dist\obj\setup"
Copy-Item "$dist\obj\mm\ModManager.dll", "$dist\obj\cc\CustomContent.dll" "$stage\runtime\plugins\"
Copy-Item "$dist\obj\pa\ModManager.Patcher.dll" "$stage\runtime\patchers\"
Copy-Item "$dist\obj\setup\TitansModStudio-Setup.exe" "$stage\"
Copy-Item "$dist\obj\setup\TitansModStudio-Setup.exe" "$dist\"
Set-Content "$stage\version.txt" $version -NoNewline -Encoding ascii

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, "$dist\TitansModStudio.zip", 'Optimal', $false)
Remove-Item "$dist\obj", $stage -Recurse -Force
Write-Host "OK : dist\TitansModStudio.zip + dist\TitansModStudio-Setup.exe" -ForegroundColor Green

if ($Publish) {
  if (-not $Notes) { $Notes = "Version $version. Télécharge **TitansModStudio-Setup.exe** et lance-le : il installe le bouton MODS dans le jeu (avec BepInEx s'il manque). Les jeux déjà équipés proposent la mise à jour dans le menu MODS." }
  & gh release create "v$version" "$dist\TitansModStudio.zip" "$dist\TitansModStudio-Setup.exe" --title "Titans Mod Studio $version" --notes $Notes --latest
  if ($LASTEXITCODE -ne 0) { throw "Échec de la publication." }
  Write-Host "Release v$version publiée." -ForegroundColor Green
}
