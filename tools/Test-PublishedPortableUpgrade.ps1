param([string]$Repository, [string]$Previous, [string]$Expected)
$ErrorActionPreference = 'Stop'
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Use a disposable GitHub-hosted Windows runner.' }
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$dir = Join-Path $env:RUNNER_TEMP ("ObserverUpgrade-" + [guid]::NewGuid())
New-Item $dir -ItemType Directory | Out-Null
$exe = Join-Path $dir 'Observer.ControlCenter.exe'
function ReleaseUrl($tag) { "https://github.com/$Repository/releases/download/$tag/Observer.ControlCenter.exe" }
function ExpectedHash($tag) {
    $line = (Invoke-WebRequest "$(ReleaseUrl $tag).sha256" -UseBasicParsing).Content
    if ($line -is [byte[]]) { $line = [Text.Encoding]::ASCII.GetString($line) }
    if ($line.Trim() -notmatch '^([a-fA-F0-9]{64})\s+\*?Observer\.ControlCenter\.exe$') { throw 'Invalid checksum file' }
    return $Matches[1]
}
function FindControl($processId, $controlId) {
    $root = [Windows.Automation.AutomationElement]::RootElement
    $owner = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$processId)
    $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, [string]$controlId)
    foreach ($window in $root.FindAll([Windows.Automation.TreeScope]::Children, $owner)) {
        $control = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $id)
        if ($control -and $control.Current.IsEnabled -and !$control.Current.IsOffscreen) { return $control }
    }
}
function WaitControl($processId, $controlId) {
    $end = (Get-Date).AddSeconds(75)
    do {
        $control = FindControl $processId $controlId
        if ($control) { return $control }
        Start-Sleep -Milliseconds 400
    } while ((Get-Date) -lt $end)
    throw "Missing window control $controlId for PID $processId"
}
function InvokeControl($control) {
    $control.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
Invoke-WebRequest (ReleaseUrl $Previous) -OutFile $exe -UseBasicParsing
if ((Get-FileHash $exe).Hash -ne (ExpectedHash $Previous)) { throw 'Old portable hash mismatch' }
$expectedHash = ExpectedHash $Expected
python tools/test_widget_desktop.py $exe --seed
if ($LASTEXITCODE) { throw 'Could not seed the isolated widget profile' }
$layout = Join-Path $env:LOCALAPPDATA 'ObserverControlCenter/widgets.json'
$filterFile = Join-Path $env:LOCALAPPDATA 'ObserverControlCenter/nat-network-filters.txt'
Set-Content -Path $filterFile -Value '192.0.2.0/24' -Encoding ascii
$oldFilterHash = (Get-FileHash $filterFile).Hash
$oldLayoutHash = (Get-FileHash $layout).Hash
$oldHash = (Get-FileHash $exe).Hash
$confirmed = $false
$old = Start-Process $exe -PassThru
InvokeControl (WaitControl $old.Id 'BtnUpdates')
InvokeControl (WaitControl $old.Id 'CheckButton')
$install = WaitControl $old.Id 'InstallButton'
$notes = WaitControl $old.Id 'ReleaseNotes'
if (!$notes.Current.Name.Contains($Expected)) { throw "Unexpected advertised version: $($notes.Current.Name)" }
Write-Host "Old application found $Expected in the public channel"
InvokeControl $install
InvokeControl (WaitControl $old.Id '6') # IDYES in the native confirmation dialog
if (!$old.WaitForExit(180000)) { throw 'Old application did not exit after download' }
$end = (Get-Date).AddSeconds(90)
do {
    $new = Get-Process -Name 'Observer.ControlCenter' -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old.Id -and $_.Path -eq $exe } | Select-Object -First 1
    if ($new) { break }
    if (!$confirmed) {
        $root = [Windows.Automation.AutomationElement]::RootElement
        $title = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'Open File - Security Warning')
        $warning = $root.FindFirst([Windows.Automation.TreeScope]::Children, $title)
        if ($warning) {
            if ((Get-FileHash $exe).Hash -ne $expectedHash) { throw 'Unexpected file at relaunch prompt' }
            $backup = @(Get-ChildItem "$exe.*.bak")
            if ($backup.Count -ne 1 -or (Get-FileHash $backup[0].FullName).Hash -ne $oldHash) { throw 'Old EXE backup mismatch' }
            Write-Host "Replacement verified against public SHA-256; old binary retained in backup."
            python tools/confirm_test_portable.py $exe $warning.Current.NativeWindowHandle
            if ($LASTEXITCODE) { throw 'Could not confirm this single file in the Windows dialog' }
            $confirmed = $true
        }
    }
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $end)
if (!$new) { throw 'Updated application did not relaunch' }
$null = WaitControl $new.Id 'BtnUpdates'
if ((Get-FileHash $exe).Hash -ne $expectedHash) { throw 'Installed file hash mismatch' }
if ((Get-Item $exe).VersionInfo.ProductVersion.Split('+')[0] -ne $Expected.TrimStart('v')) { throw 'Installed version mismatch' }
Write-Host "Confirmed replacement and relaunch of $Expected SHA-256 $expectedHash"
if ((Get-FileHash $layout).Hash -ne $oldLayoutHash) { throw 'Existing widget layout changed during update' }
if ((Get-FileHash $filterFile).Hash -ne $oldFilterHash) { throw 'Saved NAT filter changed during update' }
Write-Host 'Existing widget layout and saved NAT filter survived the update'
python tools/test_widget_desktop.py $exe --resumed-pid $new.Id
if ($LASTEXITCODE) { throw 'Desktop drag failed in relaunched Portable' }
$new.CloseMainWindow() | Out-Null
