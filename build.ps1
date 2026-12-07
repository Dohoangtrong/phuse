# Build phuse.exe (Windows) and mouse-server.jar (Android) into .\out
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
& $csc /nologo /codepage:65001 /target:winexe /optimize+ "/out:$out\phuse.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $sources
if ($LASTEXITCODE) { throw 'csc failed' }

# adb next to the exe, so the target machine does not need the Android SDK
$adbFiles = 'adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'libwinpthread-1.dll', 'NOTICE.txt'
foreach ($f in $adbFiles) {
    # skip existing files: a running adb server locks them
    if (-not (Test-Path "$out\$f")) { Copy-Item "$sdk\platform-tools\$f" $out }
}

# scrcpy (screen mirroring), pinned version, kept in .\vendor
$scrcpy = 'scrcpy-win64-v5.0.1'
$zip = Join-Path $root "vendor\$scrcpy.zip"
if (-not (Test-Path $zip)) {
    New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest "https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/$scrcpy.zip" -OutFile $zip -UseBasicParsing
}
if ((Get-FileHash $zip).Hash -ne 'b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5') {
    throw "Checksum mismatch: $zip"
}
$unpacked = Join-Path $root 'obj\scrcpy'
if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force }
Expand-Archive $zip $unpacked
New-Item -ItemType Directory -Force "$out\scrcpy" | Out-Null
# no adb here: scrcpy is pointed at the adb next to phuse.exe
Get-ChildItem "$unpacked\$scrcpy" -File |
    Where-Object { $_.Name -notmatch '^(adb\.exe|AdbWin.*\.dll|.*\.bat|.*\.vbs)$' } |
    Copy-Item -Destination "$out\scrcpy" -Force

# Portable package
$pkg = Join-Path $root 'obj\package\phuse'
if (Test-Path $pkg) { Remove-Item $pkg -Recurse -Force }
New-Item -ItemType Directory -Force $pkg | Out-Null
foreach ($f in @('phuse.exe', 'mouse-server.jar') + $adbFiles) { Copy-Item "$out\$f" $pkg }
Copy-Item "$root\HUONG-DAN.txt" $pkg
Copy-Item "$out\scrcpy" $pkg -Recurse
Compress-Archive -Path $pkg -DestinationPath "$root\phuse.zip" -Force

Write-Output "OK: $out\phuse.exe"
Write-Output "OK: $root\phuse.zip"
