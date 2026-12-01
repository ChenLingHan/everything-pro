$ErrorActionPreference = 'Stop'
$appRoot = Split-Path $PSScriptRoot -Parent
$distPath = Join-Path $appRoot 'dist'
$cases = @(
    @{Query='盖章'; Pattern='OK total=[1-9]'; Name='Chinese search'},
    @{Query='ext:pdf 盖章'; Pattern='OK total=[1-9]'; Name='Document filter'},
    @{Query='folder: Everything'; Pattern='OK total=[1-9]'; Name='Folder filter'},
    @{Query='codex-no-match-a063191b8a2c4fa0'; Pattern='OK total=0 returned=0'; Name='No results'}
)
foreach ($case in $cases) {
    $process = Start-Process -FilePath (Join-Path $distPath 'EverythingPro.exe') -ArgumentList @('--check', ('"' + $case.Query + '"')) -WorkingDirectory $distPath -WindowStyle Hidden -PassThru -Wait
    $content = Get-Content (Join-Path $distPath 'check-result.txt') -Raw
    if ($process.ExitCode -ne 0 -or $content -notmatch $case.Pattern) { throw ($case.Name + ': ' + $content) }
    if ($case.Name -eq 'Document filter' -and $content -match '\.lnk') { throw 'Document filter included shortcuts' }
    Write-Output ('PASS ' + $case.Name)
}
