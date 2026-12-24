#Requires -Version 5.1
<#
.SYNOPSIS
    OphiStreamer setup steps, run by the installer or Repair setup as administrator.

.DESCRIPTION
    - Firewall: allow OphiStreamer's phone link and the streaming host, from the local network only
    - Installs Apollo and ViGEmBus with winget (or direct GitHub release fallback) if missing
    - Turns Sunshine off when Apollo is present (they fight over the same ports)
    - Tunes the Wi-Fi adapter (802.11ax/ac, lowest roaming, power saving off, AC max performance)
    - Uninstall removes the firewall rules and the startup entry.

    Keep this file ASCII-only (Windows PowerShell 5.1 reads BOM-less scripts as ANSI).
#>
param(
    [string]$AppPath,
    [switch]$InstallApollo,
    [switch]$InstallViGEm,
    [switch]$TuneWifi,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Continue'
$group = 'OphiStreamer'
$logDir = Join-Path $env:ProgramData 'OphiStreamer'
$statusFile = Join-Path $logDir 'setup-status.txt'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
Remove-Item -Path $statusFile -Force -ErrorAction SilentlyContinue
Start-Transcript -Path (Join-Path $logDir 'setup.log') -Append | Out-Null

function Step([string]$text) { Write-Output "== $text" }

if ($Uninstall) {
    Step 'Removing firewall rules'
    Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name OphiStreamer -ErrorAction SilentlyContinue
    Remove-Item -Path $statusFile -Force -ErrorAction SilentlyContinue
    Stop-Transcript | Out-Null
    exit 0
}

$failures = New-Object System.Collections.Generic.List[string]

# ---------------------------------------------------------------- hosts and drivers
function Resolve-Winget {
    $cmd = Get-Command winget -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $candidates = @()
    $pkgMatch = Get-ChildItem "$env:ProgramFiles\WindowsApps\Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe\winget.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if ($pkgMatch) { $candidates += $pkgMatch.FullName }
    $candidates += (Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\winget.exe')
    foreach ($path in $candidates) {
        if ($path -and (Test-Path $path)) { return $path }
    }
    return $null
}

function Install-WithWinget([string]$id) {
    $winget = Resolve-Winget
    if (-not $winget) {
        Write-Output "winget not found in elevated context; will try direct GitHub release for $id"
        return $false
    }
    Write-Output "Using winget: $winget"
    & $winget install --id $id -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity
    Write-Output "winget $id exit code $LASTEXITCODE"
    return ($LASTEXITCODE -eq 0)
}

function Install-FromGitHubRelease([string]$repo, [string]$assetPattern, [string]$silentArgs) {
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $headers = @{ 'User-Agent' = 'OphiStreamer-Setup' }
        $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -Headers $headers -TimeoutSec 30
        $asset = $release.assets | Where-Object { $_.name -match $assetPattern } | Select-Object -First 1
        if (-not $asset) { Write-Output "No matching release asset ($assetPattern) in $repo"; return $false }
        $tmp = Join-Path $env:TEMP ("ophistreamer-" + $asset.name)
        Write-Output "Downloading $($asset.browser_download_url)"
        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $tmp -Headers $headers -UseBasicParsing -TimeoutSec 120
        $proc = Start-Process -FilePath $tmp -ArgumentList $silentArgs -Wait -PassThru
        Remove-Item -Path $tmp -Force -ErrorAction SilentlyContinue
        Write-Output "Direct installer $($asset.name) exit code $($proc.ExitCode)"
        return ($proc.ExitCode -eq 0 -or $proc.ExitCode -eq 3010)
    }
    catch {
        Write-Output "Direct GitHub install failed for ${repo}: $($_.Exception.Message)"
        return $false
    }
}

if ($InstallApollo -and -not (Get-Service ApolloService -ErrorAction SilentlyContinue)) {
    Step 'Installing Apollo'
    $ok = Install-WithWinget 'ClassicOldSong.Apollo'
    if (-not $ok -or -not (Get-Service ApolloService -ErrorAction SilentlyContinue)) {
        Install-FromGitHubRelease 'ClassicOldSong/Apollo' '^Apollo-.*\.exe$' '/S' | Out-Null
    }
    if (-not (Get-Service ApolloService -ErrorAction SilentlyContinue)) {
        $failures.Add('Apollo streaming host')
    }
}

if ($InstallViGEm -and -not (Get-Service ViGEmBus -ErrorAction SilentlyContinue)) {
    Step 'Installing ViGEmBus (controller driver)'
    $ok = Install-WithWinget 'ViGEm.ViGEmBus'
    if (-not $ok -or -not (Get-Service ViGEmBus -ErrorAction SilentlyContinue)) {
        Install-FromGitHubRelease 'nefarius/ViGEmBus' '^ViGEmBus_.*\.exe$' '/qn /norestart' | Out-Null
    }
    if (-not (Get-Service ViGEmBus -ErrorAction SilentlyContinue)) {
        $failures.Add('ViGEmBus controller driver')
    }
}

# Apollo and Sunshine share ports 47984-48010 and both run as sunshine.exe: keep only Apollo.
if ((Get-Service ApolloService -ErrorAction SilentlyContinue) -and (Get-Service SunshineService -ErrorAction SilentlyContinue)) {
    Step 'Turning Sunshine off (Apollo is the host)'
    Stop-Service SunshineService -Force -ErrorAction SilentlyContinue
    Set-Service SunshineService -StartupType Disabled -ErrorAction SilentlyContinue
}
# Apollo may have been installed earlier and left Stopped/Manual, or started while Sunshine held the ports.
if (Get-Service ApolloService -ErrorAction SilentlyContinue) {
    Step 'Starting Apollo'
    Set-Service ApolloService -StartupType Automatic -ErrorAction SilentlyContinue
    Restart-Service ApolloService -Force -ErrorAction SilentlyContinue
}

# ---------------------------------------------------------------- firewall (local network only)
Step 'Firewall rules'
try {
    Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    if ($AppPath -and (Test-Path $AppPath)) {
        New-NetFirewallRule -DisplayName 'OphiStreamer phone link' -Group $group -Direction Inbound -Action Allow `
            -Program $AppPath -Protocol TCP -LocalPort 47900 -Profile Any -RemoteAddress LocalSubnet -ErrorAction Stop | Out-Null
    }
    foreach ($hostExe in @("$env:ProgramFiles\Apollo\sunshine.exe", "$env:ProgramFiles\Sunshine\sunshine.exe")) {
        if (Test-Path $hostExe) {
            New-NetFirewallRule -DisplayName "OphiStreamer host ($(Split-Path (Split-Path $hostExe) -Leaf))" -Group $group `
                -Direction Inbound -Action Allow -Program $hostExe -Profile Any -RemoteAddress LocalSubnet -ErrorAction Stop | Out-Null
        }
    }
    foreach ($proto in 'TCP', 'UDP') {
        New-NetFirewallRule -DisplayName "OphiStreamer host ports $proto" -Group $group -Direction Inbound -Action Allow `
            -Protocol $proto -LocalPort '47984-48010' -Profile Any -RemoteAddress LocalSubnet -ErrorAction Stop | Out-Null
    }
}
catch {
    Write-Output "Firewall setup failed: $($_.Exception.Message)"
    $failures.Add('Firewall rules')
}

# ---------------------------------------------------------------- Wi-Fi adapter and AC power tuning
if ($TuneWifi) {
    Step 'Wi-Fi AC power saving -> Maximum Performance'
    & powercfg /setacvalueindex SCHEME_CURRENT 19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a 0
    & powercfg /setactive SCHEME_CURRENT

    $nic = Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.PhysicalMediaType -match '802\.11' } | Select-Object -First 1
    if ($nic) {
        Step "Tuning $($nic.InterfaceDescription)"
        $changed = $false
        # Try preferred patterns in order (e.g. ax before ac) so Wi-Fi 6 cards are never downgraded.
        function Set-Adv([string]$namePattern, [string[]]$valuePatterns) {
            $prop = Get-NetAdapterAdvancedProperty -Name $nic.Name -ErrorAction SilentlyContinue |
                Where-Object { $_.DisplayName -match $namePattern } | Select-Object -First 1
            if (-not $prop) { Write-Output "  (no '$namePattern' on this adapter)"; return }
            $value = $null
            foreach ($vp in $valuePatterns) {
                $value = $prop.ValidDisplayValues | Where-Object { $_ -match $vp } | Select-Object -First 1
                if ($value) { break }
            }
            if (-not $value) { Write-Output "  '$($prop.DisplayName)': no value matching $($valuePatterns -join ', ')"; return }
            if ($prop.DisplayValue -ne $value) {
                Set-NetAdapterAdvancedProperty -Name $nic.Name -DisplayName $prop.DisplayName -DisplayValue $value -NoRestart
                Write-Output "  $($prop.DisplayName): $($prop.DisplayValue) -> $value"
                $script:changed = $true
            }
        }
        Set-Adv '802\.11n/ac' @('ax', 'ac', 'n')
        Set-Adv '^HT Mode' @('HE', 'VHT', 'HT')
        Set-Adv 'Roaming Aggressiveness' @('Lowest')
        Set-Adv 'MIMO Power Save' @('No SMPS')
        Set-Adv 'U-APSD' @('Disabled')
        Set-Adv 'Packet Coalescing' @('Disabled')
        Set-Adv 'Preferred Band' @('5')
        if ($changed) { Restart-NetAdapter -Name $nic.Name -ErrorAction SilentlyContinue }
    }
}

if ($failures.Count -eq 0) {
    $summary = 'Setup complete: Apollo, ViGEmBus, firewall and Wi-Fi tuning are ready.'
    Set-Content -Path $statusFile -Value $summary -Encoding ASCII
    Write-Output $summary
    Stop-Transcript | Out-Null
    exit 0
}
else {
    $summary = "Setup finished with issues: $($failures -join ', '). Click Repair setup in OphiStreamer or inspect $logDir\setup.log."
    Set-Content -Path $statusFile -Value $summary -Encoding ASCII
    Write-Output $summary
    Stop-Transcript | Out-Null
    exit 1
}
