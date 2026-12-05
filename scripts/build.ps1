[CmdletBinding()]
param([switch]$Installer)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    cargo build --release --locked
    if($LASTEXITCODE){throw 'Rust release build failed'}
    $stage=New-Item -ItemType Directory (Join-Path '.work' ('package-'+[guid]::NewGuid()))
    $out=New-Item -Force -ItemType Directory dist/portable
    Copy-Item target/release/linuxcore.exe $stage
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $resources=@('practice','capabilities','play-tone','test-mic','install-package','bootstrap') | ForEach-Object {"/resource:scripts/$_.sh,$_.sh"}
    $outputSwitch='/out:'+(Join-Path $stage.FullName 'LinuxCoreX.exe')
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $outputSwitch @resources @(Get-ChildItem desktop/*.cs | ForEach-Object FullName)
    if($LASTEXITCODE){throw 'Desktop compilation failed'}
    Copy-Item README.md,LICENSE,THIRD_PARTY_NOTICES.md,COMPATIBILITY_MATRIX.md,TEST_RESULTS.md,BENCHMARKS.md,KNOWN_ISSUES.md $stage
    $licenses=New-Item -ItemType Directory (Join-Path $stage.FullName 'licenses')
    $rustDocs=Join-Path (rustc --print sysroot) 'share\doc\rust'
    Copy-Item (Join-Path $rustDocs 'COPYRIGHT-library.html'),(Join-Path $rustDocs 'licenses\*.txt') $licenses
    if($Installer) {
        $found=@((Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),(Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),(Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')) | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
        if(!$found){throw 'Inno Setup 6 is required to generate the installer.'}
        Copy-Item (Join-Path (Split-Path $found) 'license.txt') (Join-Path $licenses 'Inno-Setup.txt')
        & $found /Qp ("/DPayload="+$stage.FullName) packaging/LinuxCoreX.iss
        if($LASTEXITCODE){throw 'Installer compilation failed'}
    }
    Copy-Item -Path (Join-Path $stage.FullName '*') -Destination $out -Recurse -Force
    Compress-Archive -Force -Path (Join-Path $stage.FullName '*') -DestinationPath dist/LinuxCoreX-portable-x64.zip
    $files=@('dist/LinuxCoreX-portable-x64.zip')
    if($Installer){$files+='dist/LinuxCoreX-Setup-x64.exe'}
    Get-FileHash -Path $files -Algorithm SHA256 | ForEach-Object {$_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path)} | Set-Content -Encoding ascii dist/SHA256SUMS
} finally {Pop-Location}
