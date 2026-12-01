$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force dist | Out-Null
if (-not (Test-Path 'src\app.ico')) {
    Add-Type -AssemblyName System.Drawing
    $bitmap = [System.Drawing.Bitmap]::new(64,64)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.Clear([System.Drawing.Color]::FromArgb(0,103,192))
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::White,5)
    $graphics.DrawEllipse($pen,15,13,26,26)
    $graphics.DrawLine($pen,37,36,50,49)
    $icon = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $output = [System.IO.File]::Create((Join-Path $PSScriptRoot 'src\app.ico'))
    $icon.Save($output)
    $output.Dispose(); $icon.Dispose(); $pen.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
Copy-Item -LiteralPath 'lib\sdk\dll\Everything64.dll' -Destination 'dist\Everything64.dll'
Copy-Item -LiteralPath 'src\SearchWindow.xaml' -Destination 'dist\SearchWindow.xaml'
Copy-Item -LiteralPath 'src\app.config' -Destination 'dist\EverythingPro.exe.config'
Copy-Item -LiteralPath 'lib\sdk\LICENSE.txt' -Destination 'dist\Everything-SDK-LICENSE.txt'
$refs = @('System.dll','System.Core.dll','System.Xaml.dll','System.Drawing.dll','System.Windows.Forms.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:src\app.ico /win32manifest:src\app.manifest /out:dist\EverythingPro.exe @refs src\Engine.cs src\FileIcons.cs src\ApplicationShortcuts.cs src\EverythingPro.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Output 'Built dist\EverythingPro.exe'
