# Invoked with $configB64 from the host. No free-form script comes from the interface.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
$c=ConvertFrom-Json ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($configB64)))
$nic=Get-DnsClientServerAddress -AddressFamily IPv4 -InterfaceIndex $c.index
if(!$nic){exit 11}
$dir=$c.root
$record=Join-Path $dir ('resolver-'+$c.guid+'.state')
function Read-ResolverState([string]$file){
    $plain=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($file),$null,'LocalMachine')
    ConvertFrom-Json ([Text.Encoding]::UTF8.GetString($plain))
}
function Write-ResolverState($value){
    $plain=[Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $value -Compress))
    $data=[Security.Cryptography.ProtectedData]::Protect($plain,$null,'LocalMachine')
    $temp=Join-Path $dir ([guid]::NewGuid().ToString('N')+'.tmp')
    [IO.File]::WriteAllBytes($temp,$data)
    if([IO.File]::Exists($record)){[IO.File]::Replace($temp,$record,$record+'.old');[IO.File]::Delete($record+'.old')}
    else{[IO.File]::Move($temp,$record)}
}
function Restore-ResolverTemplate($state){
    if(!$state){return}
    $current=Get-DnsClientDohServerAddress | Where-Object ServerAddress -eq $state.ip
    if(!$current -or $current.DohTemplate -cne $state.url -or !$current.AutoUpgrade -or $current.AllowFallbackToUdp){return}
    if($state.existed){
        Set-DnsClientDohServerAddress -ServerAddress $state.ip -DohTemplate $state.url -AutoUpgrade $state.auto -AllowFallbackToUdp $state.udp
    }else{
        Remove-DnsClientDohServerAddress -ServerAddress $state.ip -Confirm:$false
    }
}
$previous=$null
if([IO.File]::Exists($record)){$previous=Read-ResolverState $record}
$next=$null
$changed=$false
$priorAddresses=@($nic.ServerAddresses)
try {
    if($c.doh){
        if(!(Get-Command Add-DnsClientDohServerAddress -ErrorAction SilentlyContinue)){exit 12}
        $ip=$c.ips[0]
        foreach($f in [IO.Directory]::GetFiles($dir,'resolver-*.state')){
            if($f -ne $record -and (Read-ResolverState $f).ip -eq $ip){exit 15}
        }
        $old=Get-DnsClientDohServerAddress | Where-Object ServerAddress -eq $ip
        if($old -and $old.DohTemplate -cne $c.doh){exit 13}
        $next=@{ip=$ip;url=$c.doh;existed=[bool]$old;auto=[bool]$old.AutoUpgrade;udp=[bool]$old.AllowFallbackToUdp}
        if($previous -and $previous.ip -eq $ip){$next=$previous}
        if($old){
            if(!$old.AutoUpgrade -or $old.AllowFallbackToUdp){
                Set-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $c.doh -AutoUpgrade $true -AllowFallbackToUdp $false
                $changed=$true
            }
        }else{
            Add-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $c.doh -AutoUpgrade $true -AllowFallbackToUdp $false
            $changed=$true
        }
    }
    if($c.ips.Count){$nic | Set-DnsClientServerAddress -ServerAddresses ([string[]]$c.ips)}
    else{$nic | Set-DnsClientServerAddress -ResetServerAddresses}
    if($next){Write-ResolverState $next}
    if($previous -and (!$next -or $previous.ip -ne $next.ip)){Restore-ResolverTemplate $previous}
    if(!$next -and [IO.File]::Exists($record)){[IO.File]::Delete($record)}
}catch{
    if($changed){Restore-ResolverTemplate $next}
    if($previous){Write-ResolverState $previous}
    if($priorAddresses.Count){$nic | Set-DnsClientServerAddress -ServerAddresses $priorAddresses}
    else{$nic | Set-DnsClientServerAddress -ResetServerAddresses}
    exit 14
}
Clear-DnsClientCache -ErrorAction SilentlyContinue
