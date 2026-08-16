$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework C# compiler was not found.'
}

$outputDirectory = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$outputFile = Join-Path $outputDirectory 'PersonalVI.exe'
$manifestFile = Join-Path $PSScriptRoot 'app.manifest'
$sourceFile = Join-Path $PSScriptRoot 'PersonalVI.cs'
$speechAssembly = Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" `
    -Recurse -Filter System.Speech.dll -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $speechAssembly) { throw 'System.Speech is not installed on this Windows system.' }

& $compiler /nologo /target:winexe /platform:anycpu /optimize+ `
    "/out:$outputFile" "/win32manifest:$manifestFile" `
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll /reference:System.Net.Http.dll /reference:System.Security.dll "/reference:$speechAssembly" `
    "$sourceFile"

if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
Write-Host "Built $outputFile"
