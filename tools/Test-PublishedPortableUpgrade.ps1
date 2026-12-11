param([string]$Repository, [string]$Previous, [string]$Expected)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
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
    # In this disposable runner, confirm only the single-file launch with both independently verified hashes.
    if (!$confirmed -and (Get-FileHash $exe).Hash -eq $expectedHash) {
        $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
        $helpers = Get-CimInstance Win32_Process -Filter "Name='Observer.ControlCenter.exe'" | Where-Object {
            $_.ExecutablePath -and $_.ExecutablePath -match ('^' + [regex]::Escape($tempRoot) + '\\ObserverUpdate-[a-f0-9]{32}\\helper\\Observer\.ControlCenter\.exe
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $end)
if (!$new) {
    Write-Host "After helper: installed version $((Get-Item $exe).VersionInfo.ProductVersion), SHA-256 $((Get-FileHash $exe).Hash); expected $expectedHash"
    Get-ChildItem $dir | Select-Object Name,Length | Out-Host
    Get-CimInstance Win32_Process -Filter "Name='Observer.ControlCenter.exe'" | Select-Object ProcessId,ExecutablePath | Out-Host
    foreach ($win in [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,[Windows.Automation.Condition]::TrueCondition)) {
        Write-Host "Window: $($win.Current.Name) class $($win.Current.ClassName)"
        if ($win.Current.ClassName -eq '#32770') {
            foreach ($item in $win.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)) { Write-Host "Dialog: $($item.Current.Name)" }
        }
    }
    throw 'Updated application did not relaunch'
}
$null = WaitControl $new.Id 'BtnUpdates'
if ((Get-FileHash $exe).Hash -ne $expectedHash) { throw 'Installed file hash mismatch' }
if ((Get-Item $exe).VersionInfo.ProductVersion.Split('+')[0] -ne $Expected.TrimStart('v')) { throw 'Installed version mismatch' }
Write-Host "Confirmed replacement and relaunch of $Expected SHA-256 $expectedHash"
$new.CloseMainWindow() | Out-Null
)
        }
        foreach ($helper in $helpers) {
            if ((Get-FileHash $helper.ExecutablePath).Hash -ne $oldHash) { continue }
            $owner = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,[int]$helper.ProcessId)
            foreach ($dialog in [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$owner)) {
                if ($dialog.Current.Name -ne 'Open File - Security Warning') { continue }
                $elements = $dialog.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)
                $run = $elements | Where-Object { $_.Current.Name -eq 'Run' -and $_.Current.ControlType -eq [Windows.Automation.ControlType]::Button } | Select-Object -First 1
                if ($run) { InvokeControl $run; $confirmed = $true; Write-Host 'Confirmed one Windows launch of verified release; security settings retained.' }
            }
        }
    }
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $end)
if (!$new) {
    Write-Host "After helper: installed version $((Get-Item $exe).VersionInfo.ProductVersion), SHA-256 $((Get-FileHash $exe).Hash); expected $expectedHash"
    Get-ChildItem $dir | Select-Object Name,Length | Out-Host
    Get-CimInstance Win32_Process -Filter "Name='Observer.ControlCenter.exe'" | Select-Object ProcessId,ExecutablePath | Out-Host
    foreach ($win in [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,[Windows.Automation.Condition]::TrueCondition)) {
        Write-Host "Window: $($win.Current.Name) class $($win.Current.ClassName)"
        if ($win.Current.ClassName -eq '#32770') {
            foreach ($item in $win.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)) { Write-Host "Dialog: $($item.Current.Name)" }
        }
    }
    throw 'Updated application did not relaunch'
}
$null = WaitControl $new.Id 'BtnUpdates'
if ((Get-FileHash $exe).Hash -ne $expectedHash) { throw 'Installed file hash mismatch' }
if ((Get-Item $exe).VersionInfo.ProductVersion.Split('+')[0] -ne $Expected.TrimStart('v')) { throw 'Installed version mismatch' }
Write-Host "Confirmed replacement and relaunch of $Expected SHA-256 $expectedHash"
$new.CloseMainWindow() | Out-Null
