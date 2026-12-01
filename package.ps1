param([string]$Destination = 'artifacts\EverythingPro-Glass.zip')
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$files = @('EverythingPro.exe','EverythingPro.exe.config','Everything64.dll','SearchWindow.xaml','Everything-SDK-LICENSE.txt')
foreach ($file in $files) {
    if (-not (Test-Path -LiteralPath (Join-Path $projectRoot ('dist\' + $file)))) { throw ('Build first: missing ' + $file) }
}
if (-not [IO.Path]::IsPathRooted($Destination)) { $Destination = Join-Path $projectRoot $Destination }
$outputDirectory = Split-Path $Destination -Parent
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
# Use a fresh staging directory and an explicit allowlist, excluding saved preferences and logs.
$staging = Join-Path $outputDirectory ('package-' + [Guid]::NewGuid().ToString('N'))
$stagedDist = Join-Path $staging 'dist'
New-Item -ItemType Directory -Path $stagedDist -Force | Out-Null
try {
    foreach ($file in $files) { Copy-Item -LiteralPath (Join-Path $projectRoot ('dist\' + $file)) -Destination $stagedDist }
    foreach ($file in @('启动搜索.cmd','setup-startup.ps1','README.md')) { Copy-Item -LiteralPath (Join-Path $projectRoot $file) -Destination $staging }
    Compress-Archive -LiteralPath (Join-Path $staging 'dist'),(Join-Path $staging '启动搜索.cmd'),(Join-Path $staging 'setup-startup.ps1'),(Join-Path $staging 'README.md') -DestinationPath $Destination -Force
} finally {
    foreach ($file in $files) { Remove-Item -LiteralPath (Join-Path $stagedDist $file) -ErrorAction SilentlyContinue }
    foreach ($file in @('启动搜索.cmd','setup-startup.ps1','README.md')) { Remove-Item -LiteralPath (Join-Path $staging $file) -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $stagedDist -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $staging -ErrorAction SilentlyContinue
}
Write-Output ('Packaged ' + $Destination)
