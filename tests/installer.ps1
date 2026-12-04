[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{F0425C39-7A81-4B82-A846-A8DF6B019290}_is1'
    if(Test-Path $key){throw 'An existing per-user installation is present. Use a clean account for the lifecycle test.'}
    $folder=Join-Path (Resolve-Path .work) ('installer-'+[guid]::NewGuid())
    $installer=(Resolve-Path dist/LinuxCoreX-Setup-x64.exe).Path
    $p=Start-Process -WindowStyle Hidden -FilePath $installer -ArgumentList ('/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS /DIR="'+$folder+'"') -Wait -PassThru
    if($p.ExitCode){throw "Setup failed: $($p.ExitCode)"}
    try{
        $actual=(Get-FileHash -LiteralPath (Join-Path $folder 'LinuxCoreX.exe')).Hash
        if($actual -ne (Get-FileHash dist/portable/LinuxCoreX.exe).Hash){throw 'Installed desktop differs from portable build'}
        & (Join-Path $folder 'linuxcore.exe') version
        if($LASTEXITCODE -or !(Test-Path $key)){throw 'Installed application or registration failed'}
    }finally{
        $uninstaller=Join-Path $folder 'unins000.exe'
        if(Test-Path $uninstaller){
            $p=Start-Process -WindowStyle Hidden -FilePath $uninstaller -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait -PassThru
            if($p.ExitCode){throw "Uninstall failed: $($p.ExitCode)"}
        }
    }
    if((Test-Path $key) -or (Test-Path (Join-Path $folder 'linuxcore.exe'))){throw 'Uninstall left an application registration or binary'}
    Write-Host 'PASS per-user installer, matching desktop binary, CLI execution and uninstall.'
} finally {Pop-Location}
