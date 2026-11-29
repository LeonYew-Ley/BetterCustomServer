param(
    [string]$GameDir = 'D:\SteamLibrary\steamapps\common\REPO',
    [string]$BepInExCore = "$env:APPDATA\com.kesomannen.gale\cache\BepInEx-BepInExPack\5.4.2305\BepInExPack\BepInEx\core",
    [string]$Plugin = "$PSScriptRoot\bin\Release\net48\BetterCustomServer.dll"
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'REPO_Data\Managed'
[void][Reflection.Assembly]::LoadFrom((Join-Path $BepInExCore 'Mono.Cecil.dll'))
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($managed)
$resolver.AddSearchDirectory($BepInExCore)
$options = New-Object Mono.Cecil.ReaderParameters
$options.AssemblyResolver = $resolver
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Plugin, $options)
$expected = @('Photon.Realtime.LoadBalancingClient.ConnectUsingSettings', 'Photon.Voice.VoiceFollowClient.ConnectOrJoinVoice', 'MenuPageRegions.GetRegions', 'MenuPageRegions.PickRegion')
$seen = @()
$count = 0
try {
    foreach ($reference in $assembly.MainModule.AssemblyReferences) { [void]$resolver.Resolve($reference) }
    foreach ($type in $assembly.MainModule.Types) {
        $classPatch = $type.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'HarmonyPatch' }
        foreach ($method in $type.Methods) {
            $methodPatch = $method.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'HarmonyPatch' }
            if (!$methodPatch) { continue }
            $arguments = @($classPatch.ConstructorArguments) + @($methodPatch.ConstructorArguments)
            $targetType = ($arguments | Where-Object { $_.Type.FullName -eq 'System.Type' }).Value.Resolve()
            $name = ($arguments | Where-Object { $_.Type.FullName -eq 'System.String' }).Value
            $signature = $arguments | Where-Object { $_.Type.FullName -eq 'System.Type[]' }
            $targets = @($targetType.Methods | Where-Object { $_.Name -ceq $name })
            if ($signature) {
                $parameterTypes = @($signature.Value | ForEach-Object { $_.Value.FullName })
                $targets = @($targets | Where-Object { ($_.Parameters.ParameterType.FullName -join ',') -eq ($parameterTypes -join ',') })
            }
            if ($targets.Count -ne 1) { throw "Ambiguous or missing target $($targetType.FullName).$name" }
            $target = $targets[0]
            $binding = "$($targetType.FullName).$name"
            if ($binding -notin $expected -or $binding -in $seen) { throw "Unexpected Harmony binding: $binding" }
            $seen += $binding
            $transpiler = $method.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'HarmonyTranspiler' }
            if ($transpiler) {
                $kind = $arguments | Where-Object { $_.Type.FullName -eq 'HarmonyLib.MethodType' }
                $enumerator = $kind.Type.Resolve().Fields | Where-Object Name -ceq Enumerator
                if ($binding -ne 'MenuPageRegions.GetRegions' -or !$enumerator -or $kind.Value -ne $enumerator.Constant) { throw "Unexpected transpiler target $binding" }
                $iterator = @($target.Body.Instructions | Where-Object { $_.OpCode.Name -ceq 'newobj' } | ForEach-Object { $_.Operand.DeclaringType.Resolve() })
                if ($iterator.Count -ne 1) { throw 'GetRegions no longer creates a single iterator' }
                $moveNext = $iterator[0].Methods | Where-Object Name -ceq MoveNext
                $calls = @($moveNext.Body.Instructions | Where-Object { $_.OpCode.Name -in 'call','callvirt' } | ForEach-Object { $_.Operand.FullName })
                $connect = 'System.Boolean Photon.Pun.PhotonNetwork::ConnectUsingSettings()'
                $recalculate = 'System.Boolean MenuScrollBox::RecalculateScrollHeight(System.Boolean)'
                foreach ($site in $connect, $recalculate) {
                    if (@($calls | Where-Object { $_ -ceq $site }).Count -ne 1) { throw "Missing or repeated GetRegions iterator call: $site" }
                }
                $disconnect = 'System.Void Photon.Pun.PhotonNetwork::Disconnect()'
                $instantiate = '!!0 UnityEngine.Object::Instantiate<UnityEngine.GameObject>(!!0,UnityEngine.Vector3,UnityEngine.Quaternion,UnityEngine.Transform)'
                foreach ($site in $disconnect, $instantiate) {
                    if (@($calls | Where-Object { $_ -ceq $site }).Count -ne 2) { throw "GetRegions layout hook changed: $site" }
                }
                $lastDisconnect = [Array]::LastIndexOf($calls, $disconnect)
                if ($lastDisconnect -le [Array]::LastIndexOf($calls, $instantiate) -or $lastDisconnect -le [Array]::IndexOf($calls, $connect) -or
                    $lastDisconnect -ge [Array]::IndexOf($calls, $recalculate) -or
                    !($iterator[0].Fields | Where-Object { $_.Name -ceq '<>4__this' -and $_.FieldType.FullName -ceq 'MenuPageRegions' })) { throw 'GetRegions discovery hook changed' }
                $firstDisconnect, $lastDisconnect = $moveNext.Body.Instructions | Where-Object { $_.Operand.FullName -ceq $disconnect }
                if ($firstDisconnect.Previous.OpCode.Name -cne 'stfld' -or $firstDisconnect.Previous.Operand.Name -cne '<>1__state' -or
                    $lastDisconnect.Next.OpCode.Name -cne 'ldloc.1' -or $lastDisconnect.Next.Next.Operand.Name -cne 'menuScrollBox' -or
                    $lastDisconnect.Next.Next.Next.Next.Operand.FullName -cne $recalculate) { throw 'GetRegions discovery boundaries changed' }
                $count++
                continue
            }
            foreach ($parameter in $method.Parameters) {
                if ($parameter.Name -eq '__state') { continue }
                if ($parameter.Name -eq '__result') { $expectedType = $target.ReturnType.FullName }
                elseif ($parameter.Name -eq '__instance') { $expectedType = $targetType.FullName }
                else {
                    $original = $target.Parameters | Where-Object { $_.Name -ceq $parameter.Name }
                    if (!$original) { throw "Missing parameter $($parameter.Name) on $target" }
                    $expectedType = $original.ParameterType.FullName
                }
                if ($parameter.ParameterType.FullName.TrimEnd('&') -cne $expectedType) { throw "Parameter type mismatch on $method" }
            }
            $count++
        }
    }
    if ($count -ne $expected.Count) { throw 'Missing required Photon binding' }
    $manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
    $metadata = $assembly.MainModule.GetType('BetterCustomServer.BetterCustomServer').CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'BepInPlugin' }
    $assemblyVersion = $assembly.Name.Version.ToString(3)
    $thunderstore = Get-Content -Raw (Join-Path $PSScriptRoot 'thunderstore.toml')
    if ($metadata.ConstructorArguments[2].Value -ne $manifest.version_number -or $assemblyVersion -ne $manifest.version_number -or
        $thunderstore -cnotmatch ('(?m)^versionNumber = "' + [regex]::Escape($assemblyVersion) + '"\r?$')) { throw 'Version mismatch' }
    $game = $resolver.Resolve(($assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'Assembly-CSharp'))
    $current = $game.MainModule.GetType('SteamLobbyManager').Fields | Where-Object { $_.Name -ceq 'currentLobby' -and $_.FieldType.FullName -ceq 'Steamworks.Data.Lobby' }
    if (!$current) { throw 'Steam currentLobby field changed' }
    foreach ($field in @(@('MenuElementRegion','regionCode'), @('DataDirector','networkRegion'), @('MenuManager','lastHoverMenuID'))) {
        if (!($game.MainModule.GetType($field[0]).Fields | Where-Object { $_.Name -ceq $field[1] -and $_.FieldType.FullName -eq 'System.String' })) { throw "Missing region field $field" }
    }
    $scroll = @($game.MainModule.GetType('MenuScrollBox').Methods | Where-Object Name -ceq RecalculateScrollHeight)
    if ($scroll.Count -ne 1 -or $scroll[0].ReturnType.FullName -ne 'System.Boolean' -or ($scroll[0].Parameters.ParameterType.FullName -join ',') -ne 'System.Boolean') { throw 'Scroll recalculation signature changed' }
    $photon = $resolver.Resolve(($assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'PhotonRealtime'))
    $cancel = $photon.MainModule.GetType('Photon.Realtime.RegionPinger').Properties | Where-Object Name -ceq Aborted
    if (!$cancel.SetMethod -or $cancel.PropertyType.FullName -ne 'System.Boolean') { throw 'RegionPinger cancellation signature changed' }
    $sync = $assembly.MainModule.GetType('BetterCustomServer.LobbyConfigSync')
    $accesses = foreach ($method in @($assembly.MainModule.Types.Methods) + @($sync.NestedTypes.Methods)) {
        if (!$method) { continue }
        if (!$method.HasBody) { continue }
        foreach ($instruction in $method.Body.Instructions) {
            $callee = $instruction.Operand
            if ($callee -isnot [Mono.Cecil.MethodReference] -or $callee.DeclaringType.FullName -ne 'Steamworks.Data.Lobby' -or $callee.Name -notin 'GetData','SetData','DeleteData') { continue }
            $keys = @($method.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' } | ForEach-Object Operand)
            if (($method.DeclaringType -ne $sync -and $method.DeclaringType.DeclaringType -ne $sync) -or $keys -cnotcontains 'BCS.Config') { throw "Unexpected lobby metadata access in $method" }
            $callee.Name
        }
    }
    if (($accesses | Sort-Object) -join ',' -ne 'DeleteData,GetData,SetData') { throw 'Expected one metadata deletion, read and write site each' }
    foreach ($reference in $assembly.MainModule.GetMemberReferences()) {
        if ($reference.DeclaringType.FullName -eq 'SteamLobbyManager' -and $reference.Name -eq 'instance') { [void]$reference.Resolve(); continue }
        if ($reference.DeclaringType.FullName -in @('SteamLobbyManager','MenuPageMain','MenuPageLobby','MenuPagePassword','NetworkConnect','GameManager','RunManager','NetworkManager','UnityEngine.GUIUtility')) { throw "Unexpected gameplay reference $reference" }
        if (!$reference.Resolve()) { throw "Unresolved member $reference" }
    }
    Write-Output "Verified $count Harmony bindings and member references: $($seen -join ', ')"
}
finally { $assembly.Dispose(); $resolver.Dispose() }
