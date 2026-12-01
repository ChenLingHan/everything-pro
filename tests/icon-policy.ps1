$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$distPath = Join-Path $projectRoot 'dist'
$fixturePath = Join-Path $distPath 'icon-fixtures'
New-Item -Path $fixturePath -ItemType Directory -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $fixturePath 'report.pdf'), '%PDF-1.0')
$shell = New-Object -ComObject WScript.Shell
foreach ($case in @(@{Name='report.pdf.lnk'; Target=(Join-Path $fixturePath 'report.pdf')}, @{Name='app.lnk'; Target=(Join-Path $distPath 'EverythingPro.exe')})) {
    $shortcut = $shell.CreateShortcut((Join-Path $fixturePath $case.Name))
    $shortcut.TargetPath = $case.Target
    $shortcut.Save()
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) | Out-Null
}
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$references = @('System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }
$testPath = Join-Path $distPath 'IconPolicyCheck.exe'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 ('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')) ('/out:' + $testPath) ('/r:' + (Join-Path $distPath 'EverythingPro.exe')) @references (Join-Path $PSScriptRoot 'IconPolicy.cs')
if ($LASTEXITCODE -ne 0) { throw 'Icon policy test build failed' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'src\app.config') -Destination ($testPath + '.config')
$process = Start-Process -FilePath $testPath -WorkingDirectory $distPath -WindowStyle Hidden -PassThru -Wait
Get-Content -LiteralPath (Join-Path $distPath 'icon-policy-result.txt')
Move-Item -LiteralPath (Join-Path $distPath 'icon-preview.png') -Destination (Join-Path $PSScriptRoot 'icon-preview.png') -Force -ErrorAction SilentlyContinue
Move-Item -LiteralPath (Join-Path $distPath 'icon-policy-result.txt') -Destination (Join-Path $PSScriptRoot 'icon-policy-result.txt') -Force
Remove-Item -LiteralPath ($testPath + '.config')
Remove-Item -LiteralPath $testPath,(Join-Path $fixturePath 'report.pdf'),(Join-Path $fixturePath 'report.pdf.lnk'),(Join-Path $fixturePath 'app.lnk')
Remove-Item -LiteralPath $fixturePath
if ($process.ExitCode -ne 0) { throw 'Icon policy test failed' }
