param(
    [string]$Gxx = "g++",
    [string]$Destination = (Join-Path $PSScriptRoot "..\..\osu.Game\Practice\Native\minacalc.dll")
)

$ErrorActionPreference = "Stop"
$vendor = Join-Path $PSScriptRoot "vendor\Etterna\MinaCalc"
$bridge = Join-Path $PSScriptRoot "MinaCalcBridge.cpp"
$out = Join-Path $PSScriptRoot "minacalc.dll"

$args = @(
    "-std=c++20", "-O2", "-shared",
    "-DSTANDALONE_CALC", "-DMINADLL_COMPILE",
    "-I", $vendor,
    (Join-Path $vendor "MinaCalc.cpp"),
    $bridge,
    "-o", $out,
    "-static-libgcc", "-static-libstdc++", "-Wl,-Bstatic", "-lwinpthread"
)

& $Gxx @args

if (-not (Test-Path $out)) {
    throw "MinaCalc bridge did not produce minacalc.dll"
}

New-Item -ItemType Directory -Force -Path (Split-Path $Destination) | Out-Null
Copy-Item -LiteralPath $out -Destination $Destination -Force
Write-Host "Built $out and copied to $Destination"
