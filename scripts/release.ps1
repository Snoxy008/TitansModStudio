<#
  Fabrique une version de Titans Mod Studio et (option) la publie sur GitHub.

    .\scripts\release.ps1                 # construit dist\TitansModStudio.zip + dist\TitansModStudio-Setup.exe
    .\scripts\release.ps1 -Publish        # + crée la release GitHub vX.Y.Z (gh doit être connecté)

  Le runtime (plugins BepInEx) se compile contre les DLL du jeu : il faut Titans Tamer installé
  (variable TITANS_TAMER_DIR, ou dépôt cloné dans le dossier du jeu).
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

[xml]$proj = Get-Content "$root\src\Studio\TitansModStudio.csproj"
$version = ($proj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
Write-Host "== Titans Mod Studio $version" -ForegroundColor Magenta

$dist = "$root\dist"; $stage = "$dist\stage"
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\studio", "$stage\runtime\plugins", "$stage\runtime\patchers" | Out-Null

function Build($csproj, $out, [string[]]$extra) {
  Write-Host "-> $csproj"
  & dotnet build $csproj -c Release -o $out -p:DeployToGame=false "-p:GameDir=$GameDir\" @extra --nologo -v q
  if ($LASTEXITCODE -ne 0) { throw "Échec de compilation : $csproj" }
}

# 1) Runtime (plugins du jeu)
Build "src\Runtime\ModManager\ModManager.csproj" "$dist\obj\mm" @()
Build "src\Runtime\CustomContent\CustomContent.csproj" "$dist\obj\cc" @()
Build "src\Runtime\ModManagerPatcher\ModManagerPatcher.csproj" "$dist\obj\pa" @()
Copy-Item "$dist\obj\mm\ModManager.dll", "$dist\obj\cc\CustomContent.dll" "$stage\runtime\plugins\"
Copy-Item "$dist\obj\pa\ModManager.Patcher.dll" "$stage\runtime\patchers\"

# 2) Interface : éditeur de code Monaco
Push-Location "src\Studio"
if (-not (Test-Path "node_modules\monaco-editor")) { & npm ci --no-audit --no-fund; if ($LASTEXITCODE -ne 0) { & npm install --no-audit --no-fund } }
Remove-Item "web\vendor\monaco" -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "web\vendor\monaco" | Out-Null
Copy-Item "node_modules\monaco-editor\min\vs" "web\vendor\monaco\vs" -Recurse
Copy-Item "node_modules\monaco-editor\LICENSE" "web\vendor\monaco\LICENSE"
Pop-Location

# 3) Studio + installeur
Build "src\Studio\TitansModStudio.csproj" "$stage\studio" @()
Get-ChildItem "$stage\studio" -Include *.pdb, *.xml -Recurse | Remove-Item -Force
Remove-Item "$stage\studio\Microsoft.Web.WebView2.Wpf.dll" -ErrorAction SilentlyContinue
Build "src\Installer\Installer.csproj" "$dist\obj\setup" @()
Copy-Item "$dist\obj\setup\TitansModStudio-Setup.exe" "$stage\studio\"
Copy-Item "$dist\obj\setup\TitansModStudio-Setup.exe" "$dist\"
Set-Content "$stage\version.txt" $version -NoNewline -Encoding ascii

# 4) Paquet
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, "$dist\TitansModStudio.zip", 'Optimal', $false)
Remove-Item "$dist\obj", $stage -Recurse -Force
$size = [math]::Round((Get-Item "$dist\TitansModStudio.zip").Length / 1MB, 1)
Write-Host "OK : dist\TitansModStudio.zip ($size Mo) + dist\TitansModStudio-Setup.exe" -ForegroundColor Green

# 5) Publication
if ($Publish) {
  if (-not $Notes) { $Notes = "Titans Mod Studio $version. Télécharge **TitansModStudio-Setup.exe** et lance-le : il installe toujours la dernière version, puis le Studio se met à jour tout seul." }
  & gh release create "v$version" "$dist\TitansModStudio.zip" "$dist\TitansModStudio-Setup.exe" --title "Titans Mod Studio $version" --notes $Notes --latest
  if ($LASTEXITCODE -ne 0) { throw "Échec de la publication." }
  Write-Host "Release v$version publiée." -ForegroundColor Green
}
