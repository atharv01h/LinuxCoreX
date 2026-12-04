[CmdletBinding()]
param([string]$Distro)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $core=(Resolve-Path dist/portable/linuxcore.exe).Path
    $tmp=New-Item -ItemType Directory (Join-Path '.work' ('cli-test-'+[guid]::NewGuid()))
    try {
        $origHome=$env:USERPROFILE
        $env:USERPROFILE=$tmp.FullName
        try {
            & $core profile show | Out-Null; if($LASTEXITCODE){throw 'profile show failed'}
            & $core profile apply eco | Out-Null; if($LASTEXITCODE){throw 'profile eco failed'}
            $cfg=Get-Content -Raw (Join-Path $tmp.FullName '.wslconfig')
            if($cfg -notmatch 'memory=512MB' -or $cfg -notmatch 'autoMemoryReclaim=gradual'){throw 'eco .wslconfig mismatch'}
            & $core profile apply custom 1536 3 512 mirrored | Out-Null; if($LASTEXITCODE){throw 'profile custom failed'}
            $cfg2=Get-Content -Raw (Join-Path $tmp.FullName '.wslconfig')
            if($cfg2 -notmatch 'memory=1536MB' -or $cfg2 -notmatch 'networkingMode=mirrored'){throw 'custom .wslconfig mismatch'}
            Write-Host 'PASS .wslconfig profile show/apply'
        } finally { $env:USERPROFILE=$origHome }

        if($Distro) {
            $argsFile=Join-Path $tmp.FullName 'session.args'
            [IO.File]::WriteAllText($argsFile,"exec`0$Distro`0sh`0-c`0printf 'a;b\nc'`0",[Text.UTF8Encoding]::new($false))
            $out=((& $core "@$argsFile" | Out-String).Replace("`r`n","`n")).TrimEnd("`n")
            if($LASTEXITCODE -or $out -ne "a;b`nc" -or (Test-Path $argsFile)){throw "session @args failed: $out"}
            Write-Host 'PASS @session.args NUL-delimited execution'
        }

        $qemuImg=Join-Path $env:ProgramFiles 'qemu\qemu-img.exe'
        if(Test-Path -LiteralPath $qemuImg) {
            $qcow=Join-Path $tmp.FullName 'test.qcow2'
            $compact=Join-Path $tmp.FullName 'compacted.qcow2'
            & $core vm-create $qcow 2 | Out-Null; if($LASTEXITCODE){throw 'vm-create failed'}
            & $core vm-info $qcow | Out-Null; if($LASTEXITCODE){throw 'vm-info failed'}
            & $core vm-check $qcow | Out-Null; if($LASTEXITCODE){throw 'vm-check failed'}
            & $core vm-snapshot $qcow create v1 | Out-Null; if($LASTEXITCODE){throw 'vm-snapshot create failed'}
            $snaps=(& $core vm-snapshot $qcow list | Out-String)
            if($LASTEXITCODE -or $snaps -notmatch 'v1'){throw 'vm-snapshot list failed'}
            & $core vm-snapshot $qcow apply v1 | Out-Null; if($LASTEXITCODE){throw 'vm-snapshot apply failed'}
            & $core vm-snapshot $qcow delete v1 | Out-Null; if($LASTEXITCODE){throw 'vm-snapshot delete failed'}
            & $core vm-compact $qcow $compact | Out-Null; if($LASTEXITCODE -or !(Test-Path $compact)){throw 'vm-compact failed'}
            Write-Host 'PASS qemu-img vm-create/info/check/snapshot/compact'
        } else {
            Write-Host 'SKIP qemu-img checks (QEMU not installed on host)'
        }
    } finally {
        Remove-Item -Recurse -Force $tmp.FullName -ErrorAction SilentlyContinue
    }
} finally { Pop-Location }

