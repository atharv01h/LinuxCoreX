[CmdletBinding()]
param([Parameter(Mandatory)][string]$Distro,[ValidateRange(3,100)][int]$Samples=7)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:WSL_UTF8='1'
    $core=(Resolve-Path dist/portable/linuxcore.exe).Path
    $desktop=(Resolve-Path dist/portable/LinuxCoreX.exe).Path
    $wsl=Join-Path $env:windir 'System32\wsl.exe'
    $ui=[Diagnostics.Stopwatch]::StartNew()
    $proc=Start-Process -FilePath $desktop -PassThru -WindowStyle Hidden
    try {
        if(!$proc.WaitForInputIdle(15000)){throw 'UI failed to idle'}
        $first=$ui.Elapsed.TotalMilliseconds
        Start-Sleep -Seconds 2
        $proc.Refresh()
        $working=$proc.WorkingSet64/1MB
        $private=$proc.PrivateMemorySize64/1MB
        $startCpu=$proc.TotalProcessorTime.TotalSeconds
        Start-Sleep -Seconds 2
        $proc.Refresh()
        $idleCpu=$proc.TotalProcessorTime.TotalSeconds-$startCpu
    } finally {
        if(!$proc.HasExited){$null=$proc.CloseMainWindow();if(!$proc.WaitForExit(3000)){$proc.Kill();$proc.WaitForExit()}}
        $proc.Dispose()
    }
    & $core exec $Distro true
    if($LASTEXITCODE){throw 'Selected guest failed to warm up'}
    $direct=@();$adapter=@()
    for($i=0;$i -lt $Samples;$i++){
        $timer=[Diagnostics.Stopwatch]::StartNew()
        & $wsl -d $Distro --cd '~' --exec true
        if($LASTEXITCODE){throw 'WSL baseline failed'}
        $direct+=[math]::Round($timer.Elapsed.TotalMilliseconds,2)
        $timer.Restart()
        & $core exec $Distro true
        if($LASTEXITCODE){throw 'Adapter benchmark failed'}
        $adapter+=[math]::Round($timer.Elapsed.TotalMilliseconds,2)
    }
    $vmMem=@(Get-Process -Name vmmemWSL -ErrorAction SilentlyContinue | ForEach-Object {[math]::Round($_.WorkingSet64/1MB,2)})
    [ordered]@{ samples=$Samples; ui_start_to_first_input_idle_ms=[math]::Round($first,2); ui_working_set_MiB=[math]::Round($working,2);
        ui_private_bytes_MiB=[math]::Round($private,2); ui_idle_cpu_seconds_over_2s=$idleCpu;
        direct_wsl_ms=$direct; linuxcore_wsl_ms=$adapter; shared_vmmemWSL_working_set_MiB=$vmMem;
        guest_meminfo=(& $core exec $Distro head -n 3 /proc/meminfo);logical_processors=[Environment]::ProcessorCount;
        cpu=(Get-CimInstance Win32_Processor).Name;windows=(Get-CimInstance Win32_OperatingSystem).Version
    } | ConvertTo-Json
} finally {Pop-Location}
