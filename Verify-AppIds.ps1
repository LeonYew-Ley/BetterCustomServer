param(
    [string]$GameDir = 'D:\SteamLibrary\steamapps\common\REPO',
    [string]$BepInExCore = "$env:APPDATA\com.kesomannen.gale\cache\BepInEx-BepInExPack\5.4.2305\BepInExPack\BepInEx\core",
    [string]$Plugin = "$PSScriptRoot\bin\Release\net48\BetterCustomServer.dll"
)
$ErrorActionPreference = 'Stop'
$managed = [IO.Path]::Combine($GameDir, 'REPO_Data', 'Managed')
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$scratch = [IO.Directory]::CreateDirectory([IO.Path]::Combine($tempRoot, [guid]::NewGuid().ToString()))
try {
    foreach ($name in 'UnityEngine.CoreModule','UnityEngine','Photon3Unity3D','PhotonRealtime','Newtonsoft.Json','Facepunch.Steamworks.Win64') {
        [void][Reflection.Assembly]::LoadFrom((Join-Path $managed "$name.dll"))
    }
    [void][Reflection.Assembly]::LoadFrom((Join-Path $BepInExCore 'BepInEx.dll'))
    $static = [Reflection.BindingFlags]'NonPublic, Static'
    $instance = [Reflection.BindingFlags]'NonPublic, Instance'
    [void][BepInEx.Paths].GetMethod('SetExecutablePath', $static).Invoke($null, @([IO.Path]::Combine($scratch.FullName,'test.exe'), $scratch.FullName, $managed, $null))
    $assembly = [Reflection.Assembly]::LoadFrom($Plugin)
    $pluginType = $assembly.GetType('BetterCustomServer.BetterCustomServer', $true)
    $routeType = $assembly.GetType('BetterCustomServer.PhotonRoute', $true)
    $sync = $assembly.GetType('BetterCustomServer.LobbyConfigSync', $true)
    $server = $assembly.GetType('BetterCustomServer.ServerConfig', $true)
    $local = $server.GetMethod('Local', $static)
    $parse = $server.GetMethod('Parse', $static)
    $read = $routeType.GetMethod('FromConfig', $static)
    $apply = $routeType.GetMethod('Apply', $instance)
    $cfgPath = [IO.Path]::Combine($scratch.FullName, 'test.cfg')
    [IO.File]::WriteAllText($cfgPath, "[Server]`nMax Player Count = 9`nUse China Server = false`nServer Region = u s w`n[Debug]`nLanguage = ZH`nLog Output = true`n")
    $config = [BepInEx.Configuration.ConfigFile]::new($cfgPath, $false)
    $pluginType.GetMethod('Bind', $static).Invoke($null, (, $config))
    if ($config.Count -ne 5 -or $config['Server','Server Region'].Value -cne 'usw' -or
        [IO.File]::ReadAllText($cfgPath) -match '(?m)^(Max Player Count|Use China Server|Language|Log Output)\s*=') { throw 'Config migration failed' }
    $settings = [Photon.Realtime.AppSettings]::new()
    $settings.AppVersion = 'test'; $settings.FixedRegion = 'original'; $settings.Protocol = [ExitGames.Client.Photon.ConnectionProtocol]::Tcp
    $global = [guid]::NewGuid().ToString(); $china = [guid]::NewGuid().ToString(); $voiceId = [guid]::NewGuid().ToString()
    function Check-Route($label, [bool]$voice, $id, $region, $server, [bool]$disabled = $false, [bool]$discovery = $false) {
        $snapshot = $local.Invoke($null, @($scratch.FullName))
        $route = $read.Invoke($null, @($voice, $snapshot))
        if ($routeType.GetField('Disabled', $instance).GetValue($route) -ne $disabled -or $routeType.GetField('AppId', $instance).GetValue($route) -ne $id) { throw "Incorrect ID or switch in $label" }
        if ($id) {
            $copy = $apply.Invoke($route, @($settings,$voice,$discovery))
            $actual = if ($voice) { $copy.AppIdVoice } else { $copy.AppIdRealtime }
            if ($actual -ne $id -or $copy.Server -cne $server -or $copy.FixedRegion -cne $region -or !$copy.UseNameServer -or $copy.Port -ne 0 -or
                $copy.Protocol -ne $settings.Protocol -or $copy.AppVersion -cne 'test' -or $settings.FixedRegion -cne 'original') { throw "Incorrect connection settings in $label" }
        }
        Write-Output "Passed $label"
    }
    Check-Route 'empty config, native PUN' $false $null $null $null
    Check-Route 'empty config disables Voice' $true $null $null $null $true
    $config['Server','Photon Pun Global AppId'].Value = " $global "
    Check-Route 'global PUN' $false $global 'usw' 'ns.photonengine.io'
    Check-Route 'region discovery preserves empty FixedRegion' $false $global '' 'ns.photonengine.io' $false $true
    Check-Route 'custom PUN without Voice' $true $null $null $null $true
    $config['Server','Photon Voice AppId'].Value = $voiceId
    Check-Route 'global Voice' $true $voiceId 'usw' 'ns.photonengine.io'
    $config['Server','Server Region'].Value = 'cn'
    Check-Route 'missing China ID falls back to Global' $false $global 'hk' 'ns.photonengine.io'
    [IO.File]::WriteAllText((Join-Path $scratch.FullName 'PhotonPunChina.txt'), " $china ")
    Check-Route 'legacy China ID' $false $china 'cn' 'ns.photonengine.cn'
    Check-Route 'China PUN uses global Voice' $true $voiceId 'hk' 'ns.photonengine.io'
    $config['Server','Use Voice Server'].Value = $false
    Check-Route 'voice disabled' $true $null $null $null $true
    $config['Server','Use Voice Server'].Value = $true
    $config['Server','Server Region'].Value = 'hk'
    [IO.File]::WriteAllText((Join-Path $scratch.FullName 'PhotonPunGlobal.txt'), $china)
    Check-Route 'config overrides old file' $false $global 'hk' 'ns.photonengine.io'
    $config['Server','Photon Pun Global AppId'].Value = ' '
    Check-Route 'legacy global ID' $false $china 'hk' 'ns.photonengine.io'
    [IO.File]::WriteAllText((Join-Path $scratch.FullName 'PhotonVoice.txt'), $voiceId)
    $config['Server','Photon Voice AppId'].Value = ' '
    Check-Route 'legacy voice ID' $true $voiceId 'hk' 'ns.photonengine.io'
    $classify = $sync.GetMethod('Classify', $static)
    foreach ($case in @(@(1,2,2,'Owner'),@(1,2,3,'Member'),@(0,2,2,'None'),@(1,0,3,'None'),@(1,2,0,'None'))) {
        if ($classify.Invoke($null,@([ulong]$case[0],[ulong]$case[1],[ulong]$case[2])).ToString() -ne $case[3]) { throw 'Lobby role mismatch' }
    }
    $config['Server','Server Region'].Value = 'cn'
    $hostConfig = $local.Invoke($null, @($scratch.FullName))
    $json = $server.GetMethod('Serialize',$instance).Invoke($hostConfig,$null)
    $remote = $parse.Invoke($null,@($json))
    foreach ($field in 'GlobalId','ChinaId','VoiceId','Region') {
        $member = $server.GetField($field,$instance)
        if ($member.GetValue($hostConfig) -cne $member.GetValue($remote)) { throw "JSON round trip failed for $field" }
    }
    $config['Server','Server Region'].Value = 'eu'
    $guestGame = $read.Invoke($null,@($false,$remote)); $guestVoice = $read.Invoke($null,@($true,$remote))
    if ($routeType.GetField('Region',$instance).GetValue($guestGame) -cne 'cn' -or $routeType.GetField('Region',$instance).GetValue($guestVoice) -cne 'hk' -or
        $config['Server','Server Region'].Value -cne 'eu') { throw 'Guest routes or local config isolation failed' }
    foreach ($bad in '', '{', '{}', $json.Replace('"cn"','"xx"'), $json.Replace(':true', ':false'), $json.Replace($voiceId, 'invalid'), ('x' * 2050)) {
        if ($null -ne $parse.Invoke($null,@($bad))) { throw 'Invalid lobby config accepted' }
    }
    $select = $sync.GetMethod('Select',$static)
    $signature = $select.GetParameters().ParameterType
    $localConfig = $local.Invoke($null, @($scratch.FullName))
    foreach ($case in @(@('Owner',$json,0,1,1),@('Member',$json,1,0,0),@('Member','',1,1,0),@('Member','{}',1,1,0),@('None',$json,0,1,0))) {
        $calls = @{read=0; local=0; write=0}
        $metadata = { $calls.read++; return [string]$case[1] } -as $signature[1]
        $loadLocal = { $calls.local++; return $localConfig } -as $signature[2]
        $write = { param($value) $calls.write++; if ($value -ne $localConfig) { throw 'Wrong snapshot published' } } -as $signature[3]
        $selected = $select.Invoke($null,@([Enum]::Parse($signature[0],$case[0]),$metadata,$loadLocal,$write))
        if ($calls.read -ne $case[2] -or $calls.local -ne $case[3] -or $calls.write -ne $case[4] -or
            (($selected -eq $localConfig) -ne ($case[3] -eq 1))) { throw "Wrong metadata access or fallback for $($case[0])" }
    }
    Write-Output 'Passed role selection, config round trip, malformed metadata rejection and guest routes without local persistence'
} finally {
    $resolved = [IO.Path]::GetFullPath($scratch.FullName)
    if ([IO.Path]::GetDirectoryName($resolved) -eq $tempRoot -and $scratch.Name -as [guid]) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
