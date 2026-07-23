[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$projectPath = Join-Path $repositoryRoot 'src\WASHCBAR.App\WASHCBAR.App.csproj'
$publishDirectory = Join-Path $repositoryRoot 'artifacts\publish\win-x64'

if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw "The WASHCBAR app project was not found at '$projectPath'."
}

& dotnet publish $projectPath `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $publishDirectory `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:PublishTrimmed=false `
    -p:DebugType=None `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Published WASHCBAR to: $publishDirectory"
