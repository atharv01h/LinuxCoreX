$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $json=cargo metadata --locked --offline --format-version 1
    if($LASTEXITCODE){throw 'Dependency lockfile validation failed'}
    $graph=$json | ConvertFrom-Json
    if(@($graph.packages).Count -ne 1 -or $graph.packages[0].name -ne 'linuxcore') {
        throw 'The dependency inventory changed. Review upstream advisories, sources and redistribution licenses before updating this gate.'
    }
    foreach($file in 'LICENSE','DEPENDENCIES.md','THIRD_PARTY_NOTICES.md','Cargo.lock') {
        if(!(Test-Path -LiteralPath $file)){throw "Missing $file"}
    }
    $hits=git ls-files | Where-Object {$_ -match '(^|/)(\.env|id_rsa|id_ed25519)$|\.(pem|key|pfx|vhdx?|iso|qcow2|tar|exe|zip)$'}
    if($hits){throw "Forbidden tracked artifact: $hits"}
    Write-Host 'Locked dependency graph contains only LinuxCore X. License and tracked-file checks passed.'
} finally {Pop-Location}
