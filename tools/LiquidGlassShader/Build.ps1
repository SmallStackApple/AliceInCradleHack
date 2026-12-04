param(
    [string]$UnityPath = "D:\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe",
    [string]$WorkDir = (Join-Path $env:TEMP "AliceInCradleHack.LiquidGlassShader")
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$shaderSource = Join-Path $root "AliceInCradleHack\resources\shaders"
$bundleTarget = Join-Path $shaderSource "liquidglass.bundle"

if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
    throw "Unity Editor was not found: $UnityPath"
}

if (Test-Path -LiteralPath $WorkDir) {
    Remove-Item -LiteralPath $WorkDir -Recurse -Force
}
New-Item -ItemType Directory -Path (Join-Path $WorkDir "Assets\Shaders") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $WorkDir "Assets\Editor") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $WorkDir "ProjectSettings") -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $shaderSource "LiquidGlass.shader") -Destination (Join-Path $WorkDir "Assets\Shaders")
Copy-Item -LiteralPath (Join-Path $shaderSource "LiquidGlassBlur.shader") -Destination (Join-Path $WorkDir "Assets\Shaders")
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "Editor\BuildLiquidGlass.cs") -Destination (Join-Path $WorkDir "Assets\Editor")
Set-Content -LiteralPath (Join-Path $WorkDir "ProjectSettings\ProjectVersion.txt") -Value "m_EditorVersion: 2022.3.62f3" -NoNewline

$log = Join-Path $WorkDir "build.log"
& $UnityPath -batchmode -nographics -quit -projectPath $WorkDir -executeMethod BuildLiquidGlass.Build -logFile $log | Out-Host
$exitCode = $LASTEXITCODE
if ($exitCode -ne 0) {
    Get-Content -LiteralPath $log -Tail 160 | Out-Host
    throw "Unity Shader Bundle build failed with exit code $exitCode. Log: $log"
}

$bundle = Join-Path $WorkDir "Build\liquidglass.bundle"
if (-not (Test-Path -LiteralPath $bundle -PathType Leaf)) {
    Get-Content -LiteralPath $log -Tail 160 | Out-Host
    throw "Unity did not produce the expected bundle. Log: $log"
}
Copy-Item -LiteralPath $bundle -Destination $bundleTarget -Force
Write-Host "Liquid glass bundle copied to $bundleTarget"
