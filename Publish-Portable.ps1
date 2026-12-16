$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$project = Join-Path $PSScriptRoot 'StudioForLiteDBPro\StudioForLiteDBPro.csproj'
$publishRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'artifacts\portable'))
New-Item -ItemType Directory -Path $publishRoot -Force | Out-Null

foreach ($runtime in @('win-x86', 'win-x64')) {
    $output = [System.IO.Path]::GetFullPath((Join-Path $publishRoot $runtime))
    if (-not $output.StartsWith($publishRoot + [System.IO.Path]::DirectorySeparatorChar,
            [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Unexpected publish directory: $output"
    }

    if (Test-Path -LiteralPath $output) {
        Remove-Item -LiteralPath $output -Recurse -Force
    }

    dotnet publish $project -c Release -r $runtime --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:PublishTrimmed=false `
        -p:DebugType=None `
        -o $output
    if ($LASTEXITCODE -ne 0) {
        throw "Publishing $runtime failed."
    }

    $executable = Join-Path $output 'StudioForLiteDBPro.exe'
    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
        throw "The $runtime executable was not created."
    }

    $archive = Join-Path $publishRoot "StudioForLiteDBPro-$runtime.zip"
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive -Force
    Write-Host "Portable $runtime build: $output"
    Write-Host "Release archive: $archive"
}
