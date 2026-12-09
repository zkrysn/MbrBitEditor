$ErrorActionPreference = "Stop"

$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$binDir = Join-Path $projectDir "bin"
$fx2Dir = "C:\Windows\Microsoft.NET\Framework64\v2.0.50727"
$fx4Dir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

if (-not (Test-Path (Join-Path $fx4Dir "mscorlib.dll"))) {
    throw ".NET Framework 4.x referans DLL'leri bulunamadı: $fx4Dir"
}

$sdkRoot = "C:\Program Files\dotnet\sdk"
$roslynCsc = $null
if (Test-Path $sdkRoot) {
    $roslynCsc = Get-ChildItem -Path $sdkRoot -Directory | Sort-Object Name -Descending | ForEach-Object {
        $candidate = Join-Path $_.FullName "Roslyn\bincore\csc.dll"
        if (Test-Path $candidate) { $candidate }
    } | Select-Object -First 1
}

if (-not $roslynCsc) {
    throw "Roslyn derleyicisi (dotnet SDK) bulunamadı."
}

if (-not (Test-Path $binDir)) {
    New-Item -ItemType Directory -Path $binDir | Out-Null
}

$manifest = Join-Path $projectDir "app.manifest"
$cfgSrc = Join-Path $projectDir "MbrBitEditor.exe.config"
$sources = @(
    (Join-Path $projectDir "Program.cs"),
    (Join-Path $projectDir "MbrModel.cs"),
    (Join-Path $projectDir "NativeDisk.cs"),
    (Join-Path $projectDir "HexGridControl.cs"),
    (Join-Path $projectDir "WriteConfirmDialog.cs"),
    (Join-Path $projectDir "MainForm.cs")
)

# 1) Primary standalone .exe (.NET 4.0 — Win10/11 + Win7 with .NET 4.x, NO .config file required!)
$exe4Out = Join-Path $binDir "MbrBitEditor.exe"
Write-Host "1) Derleniyor: MbrBitEditor.exe (CLR v4.0.30319, tek dosya — .config gerektirmez)..."
& dotnet $roslynCsc `
    /nologo /nostdlib /noconfig /langversion:3 /target:winexe /platform:anycpu /optimize+ /utf8output `
    "/win32manifest:$manifest" `
    "/r:$fx4Dir\mscorlib.dll" `
    "/r:$fx4Dir\System.dll" `
    "/r:$fx4Dir\System.Drawing.dll" `
    "/r:$fx4Dir\System.Windows.Forms.dll" `
    "/out:$exe4Out" `
    @sources

if ($LASTEXITCODE -ne 0) {
    throw "MbrBitEditor.exe (.NET 4.0) derlemesi başarısız (exit code $LASTEXITCODE)."
}

# Remove stale .config next to the .NET 4.0 exe (not needed!)
Remove-Item -Path (Join-Path $binDir "MbrBitEditor.exe.config") -ErrorAction SilentlyContinue

# 2) Clean Windows 7 Pro (.NET 2.0/3.5 built-in, zero updates) build
$exe2Out = Join-Path $binDir "MbrBitEditor_Win7_Net20.exe"
$exe2Cfg = Join-Path $binDir "MbrBitEditor_Win7_Net20.exe.config"
if (Test-Path (Join-Path $fx2Dir "mscorlib.dll")) {
    Write-Host "2) Derleniyor: MbrBitEditor_Win7_Net20.exe (CLR v2.0.50727 — temiz Windows 7 Pro dahili .NET 2.0/3.5)..."
    & dotnet $roslynCsc `
        /nologo /nostdlib /noconfig /langversion:3 /target:winexe /platform:anycpu /optimize+ /utf8output `
        "/win32manifest:$manifest" `
        "/r:$fx2Dir\mscorlib.dll" `
        "/r:$fx2Dir\System.dll" `
        "/r:$fx2Dir\System.Drawing.dll" `
        "/r:$fx2Dir\System.Windows.Forms.dll" `
        "/out:$exe2Out" `
        @sources

    if ($LASTEXITCODE -ne 0) {
        throw "MbrBitEditor_Win7_Net20.exe derlemesi başarısız (exit code $LASTEXITCODE)."
    }
    Copy-Item -Path $cfgSrc -Destination $exe2Cfg -Force
}

# 3) Build & run unit tests (.NET 4.0)
Write-Host "3) Birim testleri derleniyor ve çalıştırılıyor..."
$testExe = Join-Path $binDir "MbrTests.exe"
Remove-Item -Path (Join-Path $binDir "MbrTests.exe.config") -ErrorAction SilentlyContinue
& dotnet $roslynCsc `
    /nologo /nostdlib /noconfig /langversion:3 /target:exe /platform:anycpu /optimize+ /utf8output `
    "/r:$fx4Dir\mscorlib.dll" `
    "/r:$fx4Dir\System.dll" `
    "/out:$testExe" `
    (Join-Path $projectDir "MbrModel.cs") `
    (Join-Path $projectDir "NativeDisk.cs") `
    (Join-Path $projectDir "tests\MbrTests.cs")

if ($LASTEXITCODE -ne 0) {
    throw "MbrTests.exe derlemesi başarısız."
}

& $testExe
if ($LASTEXITCODE -ne 0) {
    throw "Birim testleri başarısız!"
}

Write-Host ""
Write-Host "BAŞARILI! Oluşturulan dosyalar:"
Get-Item $exe4Out, $exe2Out -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "  - $($_.FullName) ($($_.Length) bayt)"
}
