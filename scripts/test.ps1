[CmdletBinding()]
param([string]$Distro,[switch]$Extended)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    cargo test --locked
    if($LASTEXITCODE){throw 'Rust tests failed'}
    $work=New-Item -Force -ItemType Directory .work/desktop-test
    Copy-Item dist/portable/linuxcore.exe $work
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $sources=@(Get-ChildItem desktop/*.cs | ForEach-Object FullName)
    $resources=@('practice','capabilities','play-tone','test-mic','install-package','bootstrap') | ForEach-Object {"/resource:scripts/$_.sh,$_.sh"}
    & $compiler /nologo /target:exe /platform:x64 /main:DesktopSmoke /warnaserror+ /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:.work/desktop-test/smoke.exe @resources @sources (Resolve-Path tests/DesktopSmoke.cs).Path
    if($LASTEXITCODE){throw 'Desktop test compilation failed'}
    if($Distro){& .work/desktop-test/smoke.exe $Distro}else{& .work/desktop-test/smoke.exe}
    if($LASTEXITCODE){throw 'Desktop smoke failed'}
    if($Distro){$options=@('--distro',$Distro);if($Extended){$options+='--extended'};python tests/live.py @options;if($LASTEXITCODE){throw 'Guest integration failed'}}
} finally {Pop-Location}
