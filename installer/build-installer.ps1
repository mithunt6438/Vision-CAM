param(
    [string]$Configuration = "Release",
    [string]$Version = "2.1.1"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$pubDir = Join-Path $root "artifacts\pc-stage"
$obfDir = Join-Path $pubDir "obfuscated"
$obfXml = Join-Path $pubDir "obfuscar.xml"

foreach ($stale in @((Join-Path $root "artifacts\pc-test"), (Join-Path $root "artifacts\pc-trim"), $pubDir)) {
    if (Test-Path $stale) {
        Remove-Item $stale -Recurse -Force
    }
}

Write-Host "Publishing self-contained Windows x64 build..."
dotnet publish (Join-Path $root "src\Vision.Desktop\Vision.Desktop.csproj") `
    -c $Configuration -r win-x64 --self-contained true -p:DebugType=none -p:DebugSymbols=false -o $pubDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Write-Host "Running Obfuscar..."
$xml = @"
<?xml version="1.0" encoding="utf-8"?>
<Obfuscator>
  <Var name="InPath" value="$pubDir" />
  <Var name="OutPath" value="$obfDir" />
  <Var name="KeepPublicApi" value="true" />
  <Var name="HidePrivateApi" value="true" />
  <Var name="RenameProperties" value="false" />
  <Var name="RenameEvents" value="false" />
  <Var name="RenameFields" value="true" />
  <Var name="HideStrings" value="true" />
  <Var name="OptimizeMethods" value="true" />
  <Var name="UseUnicodeNames" value="true" />
  <Var name="SuppressIldasm" value="true" />
  <Var name="AnalyzeXaml" value="true" />
  <Module file="$pubDir\Vision.Protocol.dll">
    <SkipMethod type="*" name="Equals" />
    <SkipMethod type="*" name="GetHashCode" />
    <SkipMethod type="*" name="ToString" />
    <SkipMethod type="*" name="PrintMembers" />
    <SkipMethod type="*" name="op_Equality" />
    <SkipMethod type="*" name="op_Inequality" />
  </Module>
  <Module file="$pubDir\Vision.dll">
    <SkipMethod type="*" name="Equals" />
    <SkipMethod type="*" name="GetHashCode" />
    <SkipMethod type="*" name="ToString" />
    <SkipMethod type="*" name="PrintMembers" />
    <SkipMethod type="*" name="op_Equality" />
    <SkipMethod type="*" name="op_Inequality" />
  </Module>
</Obfuscator>
"@
[System.IO.File]::WriteAllText($obfXml, $xml, [System.Text.UTF8Encoding]::new($false))

obfuscar.console $obfXml
if ($LASTEXITCODE -ne 0) { throw "Obfuscar failed with exit code $LASTEXITCODE" }

Copy-Item (Join-Path $obfDir "Vision.dll") (Join-Path $pubDir "Vision.dll") -Force
Copy-Item (Join-Path $obfDir "Vision.Protocol.dll") (Join-Path $pubDir "Vision.Protocol.dll") -Force
Remove-Item $obfDir -Recurse -Force
Remove-Item $obfXml -Force

# Keep Vision.resources.dll for all UI languages; trim .NET framework system satellite resources
Get-ChildItem $pubDir -Directory | Where-Object { $_.Name -ne "Assets" } | ForEach-Object {
    Get-ChildItem $_.FullName -Filter "*.resources.dll" -Recurse | Where-Object { $_.Name -ne "Vision.resources.dll" } | Remove-Item -Force
}

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) was not found." }

Write-Host "Building Inno Setup installer..."
& $iscc "/DAppVersion=$Version" "/DPublishDir=$pubDir" (Join-Path $root "installer\vision.iss")
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }

$setupExe = Join-Path $root "artifacts\Vision-CAM-Setup-$Version.exe"
Write-Host "Built installer: $setupExe"
