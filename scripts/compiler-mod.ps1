<#
  Compile le code d'un mod de la bibliothèque (library\mods\<id>\src\*.cs) en library\mods\<id>\bin\<id>.dll.
  À lancer par le mainteneur, APRÈS avoir relu le code : il faut le jeu installé (ses DLL servent de références).

    .\scripts\compiler-mod.cmd exemples.vitesse-du-jeu
#>
param([Parameter(Mandatory)][string]$Id, [string]$GameDir = $env:TITANS_TAMER_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $GameDir) { $GameDir = (Resolve-Path "$root\..").Path }
$mod = "$root\library\mods\$Id"
if (-not (Test-Path "$mod\src")) { throw "Pas de code dans $mod\src." }
$tmp = Join-Path $env:TEMP "tms-build-$Id"
Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $tmp | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="$root\src\Runtime\Mods.props" />
  <PropertyGroup>
    <AssemblyName>$Id</AssemblyName>
    <DeployToGame>false</DeployToGame>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
  <ItemGroup><Compile Include="$mod\src\**\*.cs" /></ItemGroup>
</Project>
"@ | Set-Content "$tmp\mod.csproj" -Encoding utf8
& dotnet build "$tmp\mod.csproj" -c Release -o "$tmp\out" "-p:GameDir=$GameDir\" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Le code de $Id ne compile pas." }
New-Item -ItemType Directory -Force "$mod\bin" | Out-Null
Copy-Item "$tmp\out\$Id.dll" "$mod\bin\$Id.dll" -Force
Remove-Item $tmp -Recurse -Force
Write-Host "OK : library\mods\$Id\bin\$Id.dll" -ForegroundColor Green
