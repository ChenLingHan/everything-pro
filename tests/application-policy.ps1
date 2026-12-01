$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$distPath = Join-Path $projectRoot 'dist'
$fixturePath = Join-Path $distPath 'application-fixtures'
if (Test-Path -LiteralPath $fixturePath) { throw 'Application fixture directory already exists' }
New-Item -Path $fixturePath -ItemType Directory | Out-Null
New-Item -Path (Join-Path $fixturePath 'folder') -ItemType Directory | Out-Null
[IO.File]::WriteAllText((Join-Path $fixturePath 'document.txt'), 'test document')
[IO.File]::WriteAllText((Join-Path $fixturePath 'b-unreadable.lnk'), 'invalid shortcut')
Copy-Item -LiteralPath (Join-Path $distPath 'EverythingPro.exe') -Destination (Join-Path $fixturePath 'direct.exe')
$shell = New-Object -ComObject WScript.Shell
$cases = @(for ($i = 0; $i -lt 270; $i++) { @{Name=('a{0:d3}-doc.lnk' -f $i); Target=(Join-Path $fixturePath 'document.txt')} })
$cases += @(
    @{Name='b-folder.exe.lnk'; Target=(Join-Path $fixturePath 'folder')},
    @{Name='b-missing.lnk'; Target=(Join-Path $fixturePath 'missing.exe')},
    @{Name='z-app.lnk'; Target=(Join-Path $distPath 'EverythingPro.exe')},
    @{Name='z-cached.lnk'; Target=(Join-Path $distPath 'EverythingPro.exe')}
)
foreach ($case in $cases) {
    $shortcut = $shell.CreateShortcut((Join-Path $fixturePath $case.Name))
    $shortcut.TargetPath = $case.Target
    $shortcut.Save()
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) | Out-Null
}
[Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$testPath = Join-Path $distPath 'ApplicationPolicyCheck.exe'
$references = @('System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 ('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')) ('/out:' + $testPath) ('/r:' + (Join-Path $distPath 'EverythingPro.exe')) @references (Join-Path $PSScriptRoot 'ApplicationPolicy.cs')
if ($LASTEXITCODE -ne 0) { throw 'Application policy test build failed' }
Start-Sleep -Milliseconds 1000
Copy-Item -LiteralPath (Join-Path $projectRoot 'src\app.config') -Destination ($testPath + '.config')
$process = Start-Process -FilePath $testPath -WorkingDirectory $distPath -WindowStyle Hidden -PassThru -Wait
Get-Content -LiteralPath (Join-Path $distPath 'application-policy-result.txt')
Move-Item -LiteralPath (Join-Path $distPath 'application-policy-result.txt') -Destination (Join-Path $PSScriptRoot 'application-policy-result.txt') -Force
Remove-Item -LiteralPath ($testPath + '.config')
Remove-Item -LiteralPath $testPath
# Only remove the exact files and empty directories created above.
foreach ($case in $cases) { Remove-Item -LiteralPath (Join-Path $fixturePath $case.Name) }
Remove-Item -LiteralPath (Join-Path $fixturePath 'b-unreadable.lnk'),(Join-Path $fixturePath 'document.txt'),(Join-Path $fixturePath 'direct.exe')
Remove-Item -LiteralPath (Join-Path $fixturePath 'folder')
Remove-Item -LiteralPath $fixturePath
if ($process.ExitCode -ne 0) { throw 'Application policy test failed' }
