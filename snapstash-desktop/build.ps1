$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Could not find .NET Framework C# compiler at $csc"
}

$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$exeOut = Join-Path $distDir "SnapStash.exe"
$testOut = Join-Path $distDir "SnipStoreLogicTests.exe"
$icoPath = Join-Path $root "assets\snapstash.ico"
$manifestPath = Join-Path $root "app.manifest"

$refWindowsBase = Join-Path $wpfDir "WindowsBase.dll"
$refPresCore = Join-Path $wpfDir "PresentationCore.dll"
$refPresFramework = Join-Path $wpfDir "PresentationFramework.dll"

$srcFiles = @(
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\SnipStoreLogic.cs"),
    (Join-Path $root "src\ImageMarkup.cs"),
    (Join-Path $root "src\StartupManager.cs"),
    (Join-Path $root "src\VaultManager.cs"),
    (Join-Path $root "src\Win32Interop.cs"),
    (Join-Path $root "src\CaptureOverlayForm.cs"),
    (Join-Path $root "src\NamePromptWindow.cs"),
    (Join-Path $root "src\MainWindow.cs"),
    (Join-Path $root "src\App.cs")
)

Write-Host "Building SnapStash v2 Desktop..."
& $csc /nologo /target:winexe /optimize+ `
    "/out:$exeOut" `
    "/win32icon:$icoPath" `
    "/win32manifest:$manifestPath" `
    "/reference:System.dll" `
    "/reference:System.Core.dll" `
    "/reference:System.Drawing.dll" `
    "/reference:System.Windows.Forms.dll" `
    "/reference:System.Web.Extensions.dll" `
    "/reference:$refWindowsBase" `
    "/reference:$refPresCore" `
    "/reference:$refPresFramework" `
    "/reference:System.Xaml.dll" `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "SnapStash.exe compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Building & running unit tests..."
$testFiles = @(
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\SnipStoreLogic.cs"),
    (Join-Path $root "src\ImageMarkup.cs"),
    (Join-Path $root "tests\SnipStoreLogicTests.cs")
)

& $csc /nologo /target:exe /optimize+ `
    "/out:$testOut" `
    "/reference:System.dll" `
    "/reference:System.Core.dll" `
    "/reference:System.Drawing.dll" `
    $testFiles

if ($LASTEXITCODE -ne 0) {
    throw "Test compilation failed with exit code $LASTEXITCODE"
}

& $testOut
if ($LASTEXITCODE -ne 0) {
    throw "Unit tests failed with exit code $LASTEXITCODE"
}

$releaseZip = Join-Path $distDir "SnapStash-v2.0.0-win-x64.zip"
if (Test-Path $releaseZip) {
    Remove-Item $releaseZip -Force
}

$stagingDir = Join-Path $distDir "_release_stage"
if (Test-Path $stagingDir) {
    Remove-Item $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null
Copy-Item $exeOut (Join-Path $stagingDir "SnapStash.exe")
Copy-Item (Join-Path $root "README.md") (Join-Path $stagingDir "README.md")

Compress-Archive -Path (Join-Path $stagingDir "*") -DestinationPath $releaseZip -Force
Remove-Item $stagingDir -Recurse -Force

Write-Host "Build succeeded: $exeOut"
Write-Host "Release package: $releaseZip"
