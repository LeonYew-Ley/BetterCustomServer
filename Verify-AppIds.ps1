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
    foreach ($name in 'UnityEngine.CoreModule','UnityEngine','Photon3Unity3D','PhotonRealtime','Newtonsoft.Json','Facepunch.Steamworks.Win64','PhotonUnityNetworking','Unity.TextMeshPro','UnityEngine.UI','Assembly-CSharp') {
        [void][Reflection.Assembly]::LoadFrom((Join-Path $managed "$name.dll"))
    }
    [void][Reflection.Assembly]::LoadFrom((Join-Path $BepInExCore '0Harmony.dll'))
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
    if ($config.Count -ne 23 -or [IO.File]::ReadAllText($cfgPath) -match '(?m)^(Max Player Count|Use China Server|Language|Log Output)\s*=') { throw 'Config migration failed' }
    $enableMod = $config['Server','Enable Mod']
    if ($enableMod.SettingType -ne [bool] -or !$enableMod.DefaultValue -or !$enableMod.Value) { throw 'Expected Enable Mod to default to true under Server' }
    if ([IO.File]::ReadAllText($cfgPath) -notmatch '(?m)^Server Region = u s w') { throw 'Legacy rollback setting was lost' }
    $menu = $assembly.GetType('BetterCustomServer.RegionMenu', $true)
    $decode = $menu.GetMethod('CustomCode',$static)
    $codes = 'asia','au','cae','eu','hk','in','jp','ru','rue','za','sa','kr','tr','uae','us','usw','ussc','cn'
    $filter = $menu.GetMethod('EnabledCodes',$static)
    function Enabled { $filter.Invoke($null,$null) | ForEach-Object { $_ } }
    if (((Enabled) -join ',') -cne 'hk,cn') { throw 'Incorrect default region rows' }
    foreach ($code in $codes) {
        $entry = $config['Custom Regions',$code]
        if ($entry.SettingType -ne [bool] -or $entry.DefaultValue -ne ($code -in 'hk','cn')) { throw "Incorrect checkbox for $code" }
        $entry.Value = $code -eq 'eu'
    }
    $config = [BepInEx.Configuration.ConfigFile]::new($cfgPath, $false)
    $pluginType.GetMethod('Bind',$static).Invoke($null,(,$config))
    $enableMod = $config['Server','Enable Mod']
    if (((Enabled) -join ',') -cne 'eu') { throw 'Saved region rows changed after rebind' }
    $config['Custom Regions','eu'].Value = $false
    $stalePick = @('custom.eu'); $menu.GetMethod('Pick',$static).Invoke($null,$stalePick)
    if (@(Enabled).Count -ne 0 -or $stalePick[0] -cne 'eu' -or $null -ne $menu.GetField('selectedCustom',$static).GetValue($null)) { throw 'Disabled selection did not use the official path' }
    foreach ($code in $codes) { $config['Custom Regions',$code].Value = $true }
    if (((Enabled) -join ',') -cne ($codes -join ',')) { throw 'Enabled rows are missing or out of order' }
    Write-Output 'Passed all 18 checkbox defaults, live filtering, disabled selection and configuration restart'
    $warnings = [Collections.Generic.List[string]]::new()
    $warn = [Action[string]]{ param($message) $warnings.Add($message) }
    function Snapshot($code) { $local.Invoke($null,@($scratch.FullName,$code,$warn)) }
    function RoundTrip($snapshot) {
        $json = $server.GetMethod('Serialize',$instance).Invoke($snapshot,$null)
        $parse.Invoke($null,@($json,$warn))
    }
    $settings = [Photon.Realtime.AppSettings]::new()
    $settings.AppIdRealtime = 'native-game'; $settings.AppIdVoice = 'native-voice'; $settings.Server = 'native-host'
    $settings.AppVersion = 'test'; $settings.FixedRegion = 'us'; $settings.Port = 4321
    $settings.Protocol = [ExitGames.Client.Photon.ConnectionProtocol]::Tcp
    $globalId = [guid]::NewGuid().ToString(); $chinaId = [guid]::NewGuid().ToString(); $voiceId = [guid]::NewGuid().ToString()
    $customCodes = $menu.GetMethod('CustomCodes',$static)
    $menuWarnings = [Collections.Generic.List[string]]::new()
    $warnMenu = [Action[string]]{ param($message) $menuWarnings.Add($message) }
    function Check-Menu($expected, $reason) {
        $menuWarnings.Clear()
        $rows = $customCodes.Invoke($null,@($scratch.FullName,$settings,$warnMenu))
        if (($rows -join ',') -cne $expected -or
            ($reason -and ($null -ne $rows -or $menuWarnings.Count -ne 1 -or $menuWarnings[0] -notmatch $reason)) -or
            (!$reason -and $menuWarnings.Count -ne 0)) { throw "Unexpected menu source: $rows / $menuWarnings" }
    }
    foreach ($code in $codes) { $config['Custom Regions',$code].Value = $false }
    Check-Menu '' 'all 18 Custom Regions are disabled'
    foreach ($code in 'hk','cn') { $config['Custom Regions',$code].Value = $true }
    Check-Menu '' 'no usable PUN AppId'
    $config['Server','Photon Voice AppId'].Value = $voiceId
    Check-Menu '' 'no usable PUN AppId'
    $config['Server','Photon Pun Global AppId'].Value = $globalId
    Check-Menu 'hk' ''
    $config['Server','Photon Pun China AppId'].Value = $chinaId
    Check-Menu 'hk,cn' ''
    $settings.AppIdRealtime = $globalId
    Check-Menu 'cn' ''
    $settings.AppIdRealtime = 'native-game'
    $config['Server','Photon Pun China AppId'].Value = 'invalid'
    Check-Menu '' 'invalid Photon Pun China AppId'
    $config['Server','Photon Pun China AppId'].Value = $chinaId
    $config['Server','Photon Voice AppId'].Value = 'invalid'
    Check-Menu '' 'invalid Photon Voice AppId'
    $config['Server','Photon Voice AppId'].Value = $voiceId
    foreach ($code in $codes) { $config['Custom Regions',$code].Value = $true }
    Check-Menu ($codes -join ',') ''
    $enableMod.Value = $false
    Check-Menu '' ''
    if (@(Enabled).Count -ne 0) { throw 'Mod switch did not hide enabled custom regions' }
    $enableMod.Value = $true
    Check-Menu ($codes -join ',') ''
    Write-Output 'Passed custom-only region source and native fallback for disabled regions, missing PUN and malformed AppIds'
    function Check-Route($label, $snapshot, [bool]$voice, $id, $region, $hostname, [bool]$disabled = $false) {
        $route = $read.Invoke($null,@($voice,$snapshot))
        if ($routeType.GetField('Disabled',$instance).GetValue($route) -ne $disabled) { throw "Wrong voice switch: $label" }
        if ($disabled) { return }
        $copy = $apply.Invoke($route,@($settings,$voice))
        $actual = if ($voice) { $copy.AppIdVoice } else { $copy.AppIdRealtime }
        if ($actual -cne $id -or $copy.FixedRegion -cne $region -or $copy.Server -cne $hostname -or $copy.AppVersion -cne 'test' -or
            $copy.Protocol -ne $settings.Protocol -or $settings.FixedRegion -cne 'us' -or $settings.Server -cne 'native-host') { throw "Wrong route: $label" }
        if ($hostname -ceq 'native-host') {
            if ($copy.Port -ne 4321 -or $copy.AuthMode -ne $settings.AuthMode -or $copy.UseNameServer -ne $settings.UseNameServer -or
                ($region -ceq 'us' -and ![object]::ReferenceEquals($copy,$settings))) { throw "Native settings changed: $label" }
        } elseif (!$copy.UseNameServer -or $copy.Port -ne 0 -or $copy.AuthMode -ne [Photon.Realtime.AuthModeOption]::AuthOnce) { throw "Custom server settings incorrect: $label" }
    }
    $config['Server','Photon Pun Global AppId'].Value = " $globalId "
    $config['Server','Photon Pun China AppId'].Value = $chinaId
    $config['Server','Photon Voice AppId'].Value = $voiceId
    foreach ($code in $codes) {
        if ($decode.Invoke($null,@("custom.$code")) -cne $code -or $null -ne $decode.Invoke($null,@($code))) { throw "Row mapping failed for $code" }
        $snapshot = RoundTrip (Snapshot $code)
        if ($code -ceq 'cn') {
            Check-Route $code $snapshot $false $chinaId 'cn' 'ns.photonengine.cn'
            Check-Route $code $snapshot $true $voiceId 'hk' 'ns.photonengine.io'
        } else {
            Check-Route $code $snapshot $false $globalId $code 'ns.photonengine.io'
            Check-Route $code $snapshot $true $voiceId $code 'ns.photonengine.io'
        }
    }
    foreach ($selection in '', 'custom.', 'custom.xx', 'CUSTOM.eu', 'custom.cn.extra') {
        if ($null -ne $decode.Invoke($null,@($selection))) { throw "Invalid row accepted: $selection" }
    }
    $pick = $menu.GetMethod('Pick',$static)
    $selected = $menu.GetField('selectedCustom',$static)
    foreach ($choice in 'custom.cn','cn','custom.eu','') {
        $argsForPick = @($choice); $pick.Invoke($null,$argsForPick)
        if ($argsForPick[0] -cne $choice.Replace('custom.','') -or $selected.GetValue($null) -cne $decode.Invoke($null,@($choice))) { throw 'Pick did not clear or normalize selection' }
    }
    Write-Output 'Passed all 18 menu and PUN/Voice mappings, official selections and Pick Best Region'
    $config['Server','Use Voice Server'].Value = $false
    $official = RoundTrip (Snapshot $null)
    Check-Route 'native PUN' $official $false 'native-game' 'us' 'native-host'
    Check-Route 'native Voice' $official $true 'native-voice' 'us' 'native-host'
    Check-Route 'personal voice switch' (Snapshot 'cn') $true $null $null $null $true
    $config['Server','Use Voice Server'].Value = $true
    $config['Server','Photon Pun China AppId'].Value = ''
    $fallback = RoundTrip (Snapshot 'cn')
    Check-Route 'missing China ID, native cn' $fallback $false 'native-game' 'cn' 'native-host'
    Check-Route 'fallback native Voice' $fallback $true 'native-voice' 'cn' 'native-host'
    $config['Server','Photon Pun Global AppId'].Value = 'invalid'
    Check-Route 'invalid global ID, native eu' (Snapshot 'eu') $false 'native-game' 'eu' 'native-host'
    if ($warnings.Count -ne 2 -or $warnings[0] -notmatch 'custom.cn.*China AppId' -or $warnings[1] -notmatch 'custom.eu.*Global AppId') { throw 'Missing fallback warnings' }
    foreach ($entry in @(@('PhotonPunChina',$chinaId),@('PhotonPunGlobal',$globalId),@('PhotonVoice',$voiceId))) {
        [IO.File]::WriteAllText((Join-Path $scratch.FullName ($entry[0]+'.txt')), " $($entry[1]) ")
    }
    $config['Server','Photon Pun Global AppId'].Value = ''; $config['Server','Photon Voice AppId'].Value = ''
    Check-Route 'legacy China ID' (Snapshot 'cn') $false $chinaId 'cn' 'ns.photonengine.cn'
    Check-Route 'legacy global ID' (Snapshot 'eu') $false $globalId 'eu' 'ns.photonengine.io'
    Check-Route 'legacy Voice ID' (Snapshot 'cn') $true $voiceId 'hk' 'ns.photonengine.io'
    $config['Server','Photon Pun Global AppId'].Value = $chinaId
    Check-Route 'cfg before txt' (Snapshot 'eu') $false $chinaId 'eu' 'ns.photonengine.io'
    Write-Output 'Passed same-region native fallback, warning, cfg migration, three legacy files and voice preference'
    $classify = $sync.GetMethod('Classify',$static)
    foreach ($case in @(@(1,2,2,'Owner'),@(1,2,3,'Member'),@(0,2,2,'None'),@(1,0,3,'None'),@(1,2,0,'None'))) {
        if ($classify.Invoke($null,@([ulong]$case[0],[ulong]$case[1],[ulong]$case[2])).ToString() -ne $case[3]) { throw 'Lobby role mismatch' }
    }
    $localConfig = Snapshot 'eu'
    $select = $sync.GetMethod('Select',$static); $signature = $select.GetParameters().ParameterType
    $customHostJson = $server.GetMethod('Serialize',$instance).Invoke((Snapshot 'cn'),$null)
    foreach ($code in $codes) { $config['Custom Regions',$code].Value = $false }
    $selected.SetValue($null,'eu')
    $disabledSelection = $menu.GetProperty('LocalCustomRegion',$static).GetValue($null)
    $officialJson = $server.GetMethod('Serialize',$instance).Invoke((Snapshot $disabledSelection),$null)
    if ($officialJson -cne '{"mode":"Official"}') { throw 'Disabled host selection published custom settings' }
    foreach ($case in @(@('Owner','',0,1,1,$chinaId,'eu'),@('None','',0,1,0,$chinaId,'eu'),@('Member',$customHostJson,1,0,0,$chinaId,'cn'),
        @('Member','{"mode":"Official"}',1,0,0,$null,$null),@('Member','',1,0,0,$null,$null),@('Member','{}',1,0,0,$null,$null),
        @('Member','{"mode":"Custom","region":"cn"}',1,0,0,$null,'cn'))) {
        $calls = @{read=0; local=0; write=0}
        $metadata = { $calls.read++; return [string]$case[1] } -as $signature[1]
        $loadLocal = { $calls.local++; return $localConfig } -as $signature[2]
        $publish = { param($value) $calls.write++; if ($value -ne $localConfig) { throw 'Wrong snapshot published' } } -as $signature[3]
        $result = $select.Invoke($null,@([Enum]::Parse($signature[0],$case[0]),$metadata,$loadLocal,$publish,$warn))
        if ($calls.read -ne $case[2] -or $calls.local -ne $case[3] -or $calls.write -ne $case[4] -or
            $server.GetField('GameId',$instance).GetValue($result) -cne $case[5] -or $server.GetField('Region',$instance).GetValue($result) -cne $case[6]) { throw "Lobby selection failed: $case" }
    }
    $enableMod.Value = $false
    $metadata = { throw 'Disabled mod read lobby metadata' } -as $signature[1]
    $loadLocal = { throw 'Disabled mod loaded custom settings' } -as $signature[2]
    $publish = { throw 'Disabled mod published lobby metadata' } -as $signature[3]
    foreach ($role in 'None','Owner','Member') {
        $result = $select.Invoke($null,@([Enum]::Parse($signature[0],$role),$metadata,$loadLocal,$publish,$warn))
        Check-Route "disabled mod PUN: $role" $result $false 'native-game' 'us' 'native-host'
        Check-Route "disabled mod Voice: $role" $result $true 'native-voice' 'us' 'native-host'
    }
    $enableMod.Value = $true
    Write-Output 'Passed Enable Mod toggle, native routing and skipped lobby sync'
    foreach ($bad in '{','{}','{"mode":"Official","region":123}','{"mode":"unknown"}','{"mode":"Custom","region":"xx"}','{"mode":"Official","mode":"Custom"}',('x' * 2050)) {
        if ($null -ne $parse.Invoke($null,@($bad,$warn))) { throw 'Invalid lobby config accepted' }
    }
    Write-Output 'Passed Official/Custom host sync, missing or invalid metadata, role isolation and malformed payload handling'
} finally {
    $resolved = [IO.Path]::GetFullPath($scratch.FullName)
    if ([IO.Path]::GetDirectoryName($resolved) -eq $tempRoot -and $scratch.Name -as [guid]) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
