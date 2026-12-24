# Removes Loopyball, its settings, its Start menu shortcut and its sign-in entry.
& {
    $app = Join-Path $env:LOCALAPPDATA 'Loopyball'
    $exe = Join-Path $app 'Loopyball.exe'
    if (Test-Path $exe) {
        Start-Process $exe 'stop' -Wait
        Start-Sleep 2
        Get-Process Loopyball -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
        Start-Sleep 1
    }
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' 'Loopyball' -ErrorAction SilentlyContinue
    Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Loopyball.lnk') -ErrorAction SilentlyContinue
    foreach ($d in $app, (Join-Path $env:APPDATA 'Loopyball')) { if (Test-Path $d) { Remove-Item $d -Recurse -Force } }
    Write-Host 'Loopyball is removed.'
}
