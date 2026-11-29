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
$expected = @('Photon.Realtime.LoadBalancingClient.ConnectUsingSettings', 'Photon.Voice.VoiceFollowClient.ConnectOrJoinVoice')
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
            foreach ($parameter in $method.Parameters) {
                if ($parameter.Name -eq '__state') { continue }
                if ($parameter.Name -eq '__instance') { $expectedType = $targetType.FullName }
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
    if ($metadata.ConstructorArguments[2].Value -ne $manifest.version_number -or $assemblyVersion -ne $manifest.version_number) { throw 'Version mismatch' }
    $game = $resolver.Resolve(($assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'Assembly-CSharp'))
    $current = $game.MainModule.GetType('SteamLobbyManager').Fields | Where-Object { $_.Name -ceq 'currentLobby' -and $_.FieldType.FullName -ceq 'Steamworks.Data.Lobby' }
    if (!$current) { throw 'Steam currentLobby field changed' }
    $sync = $assembly.MainModule.GetType('BetterCustomServer.LobbyConfigSync')
    $accesses = foreach ($method in @($assembly.MainModule.Types.Methods) + @($sync.NestedTypes.Methods)) {
        if (!$method) { continue }
        if (!$method.HasBody) { continue }
        foreach ($instruction in $method.Body.Instructions) {
            $callee = $instruction.Operand
            if ($callee -isnot [Mono.Cecil.MethodReference] -or $callee.DeclaringType.FullName -ne 'Steamworks.Data.Lobby' -or $callee.Name -notin 'GetData','SetData') { continue }
            $keys = @($method.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' } | ForEach-Object Operand)
            if (($method.DeclaringType -ne $sync -and $method.DeclaringType.DeclaringType -ne $sync) -or $keys -cnotcontains 'BCS.Config') { throw "Unexpected lobby metadata access in $method" }
            $callee.Name
        }
    }
    if (($accesses | Sort-Object) -join ',' -ne 'GetData,SetData') { throw 'Expected exactly one metadata read and one write site' }
    foreach ($reference in $assembly.MainModule.GetMemberReferences()) {
        if ($reference.DeclaringType.FullName -eq 'SteamLobbyManager' -and $reference.Name -eq 'instance') { [void]$reference.Resolve(); continue }
        if ($reference.DeclaringType.FullName -in @('SteamLobbyManager','MenuPageMain','MenuPageLobby','MenuPagePassword','NetworkConnect','GameManager','RunManager','NetworkManager','UnityEngine.GUIUtility')) { throw "Unexpected gameplay reference $reference" }
        if (!$reference.Resolve()) { throw "Unresolved member $reference" }
    }
    Write-Output "Verified $count Photon bindings and member references: $($seen -join ', ')"
}
finally { $assembly.Dispose(); $resolver.Dispose() }
