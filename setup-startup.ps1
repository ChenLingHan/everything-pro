$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$applicationPath = Join-Path $projectRoot 'dist\EverythingPro.exe'
if (-not (Test-Path -LiteralPath $applicationPath)) { throw 'Build Everything Pro first.' }
$everythingPath = Join-Path ${env:ProgramFiles(x86)} 'Everything\Everything.exe'
if (-not (Test-Path -LiteralPath $everythingPath)) { $everythingPath = Join-Path $env:ProgramFiles 'Everything\Everything.exe' }
$settingsPath = Join-Path $env:APPDATA 'Everything\Everything.ini'
if (-not (Test-Path -LiteralPath $settingsPath)) { throw 'Everything settings were not found.' }

# Stop only this user's client so Everything does not overwrite its INI on exit.
# The indexing service in session 0 is left running.
$currentSessionId = (Get-Process -Id $PID).SessionId
$clients = @(Get-Process Everything -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $currentSessionId })
if ($clients.Count -gt 0) {
    Start-Process -FilePath $everythingPath -ArgumentList '-exit' -WindowStyle Hidden -Wait
    foreach ($client in $clients) {
        if (-not $client.HasExited -and -not $client.WaitForExit(5000)) { Stop-Process -Id $client.Id; $client.WaitForExit() }
    }
}
$backupDirectory = Join-Path $projectRoot 'backup'
New-Item -ItemType Directory -Path $backupDirectory -Force | Out-Null
$backupPath = Join-Path $backupDirectory ('Everything-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.ini')
Copy-Item -LiteralPath $settingsPath -Destination $backupPath
$settings = [System.IO.File]::ReadAllText($settingsPath)
foreach ($entry in @(@{Name='show_tray_icon';Value='0'}, @{Name='run_in_background';Value='1'})) {
    $pattern = '(?m)^' + [regex]::Escape($entry.Name) + '=.*$'
    $replacement = $entry.Name + '=' + $entry.Value
    if ($settings -match $pattern) { $settings = [regex]::Replace($settings, $pattern, $replacement) }
    else { $settings = $settings -replace '(?m)^\[Everything\]', ('[Everything]' + "`r`n" + $replacement) }
}
[System.IO.File]::WriteAllText($settingsPath, $settings, [System.Text.UTF8Encoding]::new($true))
$runKeyPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$existingRunKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Run')
if ($null -ne $existingRunKey) {
    $runEntries = @($existingRunKey.GetValueNames() | ForEach-Object {
        [pscustomobject]@{ Name=$_; Value=$existingRunKey.GetValue($_); Kind=$existingRunKey.GetValueKind($_).ToString() }
    })
    $existingRunKey.Dispose()
    $runEntries | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backupDirectory ('StartupRun-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json')) -Encoding utf8
}
if (-not (Test-Path -LiteralPath $runKeyPath)) { New-Item -Path $runKeyPath | Out-Null }
$startupCommand = '"' + $applicationPath + '" --background'
New-ItemProperty -Path $runKeyPath -Name 'EverythingPro' -Value $startupCommand -PropertyType String -Force | Out-Null
Start-Process -FilePath $everythingPath -ArgumentList '-startup' -WindowStyle Hidden
Write-Output 'Enabled Everything Pro background startup for the current user.'
Write-Output 'Hidden the original Everything notification icon.'
Write-Output ('Settings backup: ' + $backupPath)
