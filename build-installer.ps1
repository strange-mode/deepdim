# Builds artifacts\DeepDim-Setup-<version>.exe
#   .\build-installer.ps1
# Needs the .NET 10 SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\DeepDim\DeepDim.csproj'
$publish = Join-Path $root 'artifacts\publish'

# Single source of truth for the version: <Version> in the csproj
$version = (Select-Xml -Path $project -XPath '//Version').Node.InnerText
if (-not $version) { throw "No <Version> in $project" }

$iscc = @(
    (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup' }

Write-Host "Testing..." -ForegroundColor Cyan
dotnet test (Join-Path $root 'DeepDim.slnx') -c Release --nologo -v quiet
if ($LASTEXITCODE) { throw 'Tests failed' }

Write-Host "Publishing DeepDim $version..." -ForegroundColor Cyan
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
dotnet publish $project -p:PublishProfile=win-x64 -o $publish --nologo
if ($LASTEXITCODE) { throw 'Publish failed' }

Write-Host "Compiling installer..." -ForegroundColor Cyan
& $iscc /Q "/DAppVersion=$version" "/DPublishDir=$publish" (Join-Path $root 'installer\DeepDim.iss')
if ($LASTEXITCODE) { throw 'Inno Setup failed' }

$setup = Join-Path $root "artifacts\DeepDim-Setup-$version.exe"
Write-Host "Done: $setup ($([math]::Round((Get-Item $setup).Length / 1MB, 1)) MB)" -ForegroundColor Green
