$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$references=@('System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/r:'+(Join-Path $framework $_) }
$testPath=Join-Path $projectRoot 'dist\WindowPolicyCheck.exe'
$appPath=Join-Path $projectRoot 'dist\EverythingPro.exe'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 ('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')) ('/out:'+$testPath) ('/r:'+$appPath) @references (Join-Path $PSScriptRoot 'WindowPolicy.cs')
if($LASTEXITCODE -ne 0){throw 'Window policy test build failed'}
Copy-Item -LiteralPath (Join-Path $projectRoot 'src\app.config') -Destination ($testPath + '.config')
$process=Start-Process -FilePath $testPath -WorkingDirectory (Join-Path $projectRoot 'dist') -WindowStyle Hidden -PassThru -Wait
Get-Content -LiteralPath (Join-Path $projectRoot 'dist\window-policy-result.txt')
Remove-Item -LiteralPath ($testPath + '.config')
Remove-Item -LiteralPath $testPath
if($process.ExitCode -ne 0){throw 'Window policy test failed'}
