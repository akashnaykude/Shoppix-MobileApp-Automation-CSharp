<#
Adds (or moves) the user's own firewall rule on the stage SQL server to this machine's current public IP.
Touches only the rule "Allow Akash Naykude" (approved by the user 31/12/2026); never other rules or settings.
Needs: az login --tenant 957d766b-8558-4771-b48f-a6c9e96a639f (wp.numerator.com account, MFA once).
Usage: .\Tools\Azure\whitelist_ip.ps1 [-Ip <ipv4>] [-Check]
#>
param(
    [string]$Ip,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
$sub = '501fa2b7-aca9-45f1-8e8c-01dba0f372a1'
$rg = 'stage-shoppix-rg'
$server = 'stage-shoppix-dbserver'
$rule = 'Allow Akash Naykude'

$sw = [Diagnostics.Stopwatch]::StartNew()
if (-not $Ip) { $Ip = (Invoke-RestMethod -Uri 'https://api.ipify.org' -TimeoutSec 15).Trim() }
Write-Host "Public IP: $Ip"

$account = az account show --query user.name -o tsv 2>$null
if (-not $account) {
    Write-Host 'Not logged in. Run: az login --tenant 957d766b-8558-4771-b48f-a6c9e96a639f (approve MFA once).'
    exit 2
}

$current = az sql server firewall-rule show --subscription $sub -g $rg -s $server -n $rule --query startIpAddress -o tsv 2>$null
if ($current -eq $Ip) {
    Write-Host "Rule '$rule' already allows $Ip. Nothing to do. ($([int]$sw.Elapsed.TotalSeconds) s)"
    exit 0
}
if ($Check) {
    Write-Host "Rule '$rule' is '$current', current IP is $Ip (not whitelisted)."
    exit 1
}

if ($current) {
    az sql server firewall-rule update --subscription $sub -g $rg -s $server -n $rule --start-ip-address $Ip --end-ip-address $Ip -o none
    Write-Host "Rule '$rule' moved $current -> $Ip"
} else {
    az sql server firewall-rule create --subscription $sub -g $rg -s $server -n $rule --start-ip-address $Ip --end-ip-address $Ip -o none
    Write-Host "Rule '$rule' created for $Ip"
}
if ($LASTEXITCODE -ne 0) { throw 'az firewall-rule command failed' }
Write-Host "Done in $([int]$sw.Elapsed.TotalSeconds) s (Azure may take ~1 min to apply)."
