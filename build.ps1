# Build PhoneMouse.exe (Windows) and mouse-server.jar (Android) into .\out
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'out'
$classes = Join-Path $root 'obj\classes'
New-Item -ItemType Directory -Force $out, $classes | Out-Null

$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { "$env:LOCALAPPDATA\Android\Sdk" }
$androidJar = Get-ChildItem "$sdk\platforms\*\android.jar" | Sort-Object FullName | Select-Object -Last 1
$buildTools = Get-ChildItem "$sdk\build-tools" -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1

# Android server
javac -encoding UTF-8 --release 8 -classpath $androidJar.FullName -d $classes "$root\android\MouseServer.java"
if ($LASTEXITCODE) { throw 'javac failed' }
& "$($buildTools.FullName)\d8.bat" --min-api 28 --lib $androidJar.FullName --output "$out\mouse-server.jar" "$classes\MouseServer.class"
if ($LASTEXITCODE) { throw 'd8 failed' }

# Windows app
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$sources = Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName
& $csc /nologo /codepage:65001 /target:winexe /optimize+ "/out:$out\PhoneMouse.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $sources
if ($LASTEXITCODE) { throw 'csc failed' }

# adb next to the exe, so the target machine does not need the Android SDK
$adbFiles = 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'libwinpthread-1.dll', 'NOTICE.txt'
foreach ($f in $adbFiles) {
    # skip existing files: a running adb server locks them
    if (-not (Test-Path "$out\$f")) { Copy-Item "$sdk\platform-tools\$f" $out }
}

# Portable package
$pkg = Join-Path $root 'obj\package\PhoneMouse'
if (Test-Path $pkg) { Remove-Item $pkg -Recurse -Force }
New-Item -ItemType Directory -Force $pkg | Out-Null
foreach ($f in @('PhoneMouse.exe', 'mouse-server.jar') + $adbFiles) { Copy-Item "$out\$f" $pkg }
Copy-Item "$root\HUONG-DAN.txt" $pkg
Compress-Archive -Path $pkg -DestinationPath "$root\PhoneMouse.zip" -Force

Write-Output "OK: $out\PhoneMouse.exe"
Write-Output "OK: $root\PhoneMouse.zip"
