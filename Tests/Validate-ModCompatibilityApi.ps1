param(
    [string]$KspDir = $env:KSPDIR
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($KspDir)) {
    throw 'Pass -KspDir or set KSPDIR to the Kerbal Space Program installation root.'
}

$repo = Split-Path -Parent $PSScriptRoot
$managed = Join-Path $KspDir 'KSP_x64_Data\Managed'
Get-ChildItem -LiteralPath $managed -Filter 'UnityEngine*.dll' | ForEach-Object {
    try { [void][Reflection.Assembly]::LoadFrom($_.FullName) } catch { }
}
[void][Reflection.Assembly]::LoadFrom((Join-Path $managed 'Assembly-CSharp.dll'))

$modSpecs = @(
    @{
        Name = 'RemoteTech'; Path = 'GameData\RemoteTech\Plugins\RemoteTech.dll';
        Types = @{
            'RemoteTech.Modules.ModuleRTAntenna' = @('Mode0OmniRange','Mode1OmniRange','Mode0DishRange','Mode1DishRange','DishAngle','EnergyCost','MaxQ','RTPacketInterval','RTPacketSize','RTPacketResourceCost','RTDishCosAngle','mTransmitterConfig','mTransmitter')
            'RemoteTech.Modules.ModuleRTAntennaPassive' = @('OmniRange','RTPacketInterval','RTPacketSize','RTPacketResourceCost','mTransmitterConfig','mTransmitter')
        }
    },
    @{
        Name = 'SCANsat'; Path = 'GameData\SCANsat\Plugins\SCANsat.dll';
        Types = @{
            'SCANsat.SCAN_PartModules.SCANsat' = @('fov','min_alt','best_alt','max_alt')
            'SCANsat.SCAN_PartModules.ModuleSCANresourceScanner' = @('fov','min_alt','best_alt','max_alt')
        }
    },
    @{
        Name = 'RealChute'; Path = 'GameData\RealChute\Plugins\RealChute.dll';
        Types = @{
            'RealChute.RealChuteModule' = @('parachutes','spareChutes')
            'RealChute.Parachute' = @('minPressure','preDeploymentSpeed','deploymentSpeed','preDeployedDiameter','deployedDiameter')
        }
    }
)

$flags = [Reflection.BindingFlags]'Instance,Public,NonPublic,FlattenHierarchy'
$memberCount = 0
foreach ($spec in $modSpecs) {
    $assemblyPath = Join-Path $KspDir $spec.Path
    if (-not (Test-Path -LiteralPath $assemblyPath)) { throw "$($spec.Name) assembly was not found at '$assemblyPath'." }
    $assembly = [Reflection.Assembly]::LoadFrom($assemblyPath)
    foreach ($entry in $spec.Types.GetEnumerator()) {
        $type = $assembly.GetType($entry.Key, $false)
        if ($null -eq $type) { throw "$($spec.Name) type '$($entry.Key)' was not found." }
        foreach ($memberName in $entry.Value) {
            $member = $type.GetField($memberName, $flags)
            if ($null -eq $member) { $member = $type.GetProperty($memberName, $flags) }
            if ($null -eq $member) { throw "$($spec.Name) member '$($entry.Key).$memberName' was not found." }
            $memberCount++
        }
    }
}

$configPath = Join-Path $repo 'GameData\KRnD\Configs\ModCompatibilityUpgrades.cfg'
$config = Get-Content -LiteralPath $configPath -Raw
$nodes = @([regex]::Matches($config, '(?m)^KRND_UPGRADE:NEEDS\[(RemoteTech|SCANsat)\]\s*$'))
if ($nodes.Count -ne 6) { throw "Expected six conditional mod definitions; found $($nodes.Count)." }
$definitionIds = @('remoteTechOperatingEfficiency','remoteTechDishBeamWidth','remoteTechDeploymentStrength','scanSatFieldOfView','scanSatPowerEfficiency','scanSatAltitudeEnvelope')
foreach ($id in $definitionIds) {
    if ($config -notmatch "(?m)^\s*id\s*=\s*$([regex]::Escape($id))\s*$") { throw "Missing conditional definition '$id'." }
}
foreach ($dependency in @('RemoteTech','SCANsat','RealChute')) {
    if ($config -notmatch ":NEEDS\[$dependency\]") { throw "No ModuleManager condition exists for '$dependency'." }
}

$adapterSource = Get-Content -LiteralPath (Join-Path $repo 'Source\ModCompatibilityAdapters.cs') -Raw
foreach ($id in $definitionIds) {
    if ($adapterSource -notmatch [regex]::Escape('"' + $id + '"')) { throw "Adapter '$id' is not registered." }
}
foreach ($forbidden in @('preDeployedDiameter','deployedDiameter','spareChutes','DragCoefficient','MaxTemp')) {
    if ($adapterSource -match [regex]::Escape('"' + $forbidden + '"')) {
        throw "Safety boundary violated: adapter writes or reads '$forbidden'."
    }
}

$projectSource = Get-Content -LiteralPath (Join-Path $repo 'Source\KRnd.csproj') -Raw
foreach ($assemblyName in @('RemoteTech.dll','SCANsat.dll','RealChute.dll')) {
    if ($projectSource -match [regex]::Escape($assemblyName)) { throw "Optional assembly '$assemblyName' must not be a compile-time project reference." }
}

$cache = Join-Path $KspDir 'GameData\ModuleManager.ConfigCache'
if (-not (Test-Path -LiteralPath $cache)) { throw 'ModuleManager.ConfigCache is required for representative-part validation.' }
$cacheText = Get-Content -LiteralPath $cache -Raw
foreach ($moduleName in @('ModuleRTAntenna','ModuleRTAntennaPassive','SCANsat','ModuleSCANresourceScanner','RealChuteModule')) {
    if ($cacheText -notmatch "(?m)^\s*name\s*=\s*$moduleName\s*$") { throw "No representative '$moduleName' part module was found in ModuleManager.ConfigCache." }
}

Write-Output "Mod compatibility API validation passed: $memberCount verified members, six conditional definitions, and all representative module types."
