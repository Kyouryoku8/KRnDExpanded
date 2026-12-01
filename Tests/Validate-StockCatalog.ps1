$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$configPath = Join-Path $repo 'GameData\KRnD\Configs\StockUpgrades.cfg'
$catalogPath = Join-Path $repo 'Source\StockAdapterCatalog.cs'
$projectPath = Join-Path $repo 'Source\KRnd.csproj'

$config = Get-Content -LiteralPath $configPath -Raw
$nodes = @([regex]::Split($config, '(?m)^KRND_UPGRADE\s*$') | Select-Object -Skip 1)
if ($nodes.Count -ne 56) { throw "Expected 56 stock definitions; found $($nodes.Count)." }

$ids = @()
$adapters = @()
$disabledIds = @()
foreach ($node in $nodes) {
    $id = [regex]::Match($node, '(?m)^\s*id\s*=\s*(\S+)\s*$').Groups[1].Value
    $adapter = [regex]::Match($node, '(?m)^\s*adapter\s*=\s*(\S+)\s*$').Groups[1].Value
    if (-not $id -or -not $adapter) { throw 'Every definition must declare id and adapter.' }
    $ids += $id
    $adapters += $adapter
    $direction = [regex]::Match($node, '(?m)^\s*direction\s*=\s*(\S+)\s*$').Groups[1].Value
    if ($direction -notin @('Increase', 'Decrease')) { throw "Definition '$id' has invalid direction '$direction'." }
    $enabled = [regex]::Match($node, '(?m)^\s*enabled\s*=\s*(\S+)\s*$').Groups[1].Value
    if ($enabled -eq 'false') { $disabledIds += $id }
}

$duplicateIds = $ids | Group-Object | Where-Object Count -gt 1
if ($duplicateIds) { throw "Duplicate IDs: $($duplicateIds.Name -join ', ')." }
if (($disabledIds -join ',') -ne 'wheelSafeSpeed') { throw "Only wheelSafeSpeed should be disabled; found: $($disabledIds -join ', ')." }

$newIds = @(
    'gimbalRange','gimbalResponse','engineResponse','engineThermalEfficiency','alternatorOutput',
    'reactionWheelPowerEfficiency','commandPowerEfficiency','antennaRange','transmissionRate',
    'transmissionPowerEfficiency','experimentTransmissionRecovery','labDataCapacity','labProcessingRate',
    'labScienceCapacity','labPowerEfficiency','converterThroughput','converterPowerEfficiency',
    'harvesterPowerEfficiency','radiatorPowerEfficiency','wingLift','controlSurfaceAuthority',
    'controlSurfaceResponse','airIntakePerformance','parachuteDrag','lowPressureDeployment',
    'parachuteDeploymentRate','ablatorEfficiency','heatShieldInsulation','wheelMotorOutput',
    'wheelPowerEfficiency','wheelSafeSpeed','brakeTorque','wheelStressTolerance','jointStrength',
    'manufacturingCost','separationForce','fairingEjectionForce','jointStiffness','partSize','experimentYield','labDataYield'
)
if ($newIds.Count -ne 41) { throw 'The expected new-ID list must contain exactly 41 entries.' }
foreach ($id in $newIds) { if ($id -notin $ids) { throw "Missing requested stock definition '$id'." } }

$catalog = Get-Content -LiteralPath $catalogPath -Raw
foreach ($adapter in ($adapters | Sort-Object -Unique)) {
    if ($catalog -notmatch [regex]::Escape('"' + $adapter + '"')) { throw "Adapter '$adapter' is not registered." }
}

$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $repo 'Source') -Filter '*.cs' -File
$project = Get-Content -LiteralPath $projectPath -Raw
foreach ($file in $sourceFiles) {
    if ($file.Name -in @('AssemblyVersion.tt')) { continue }
    if ($project -notmatch [regex]::Escape('Include="' + $file.Name + '"')) { throw "Source file '$($file.Name)' is missing from KRnd.csproj." }
}

Write-Output "Stock catalog validation passed: $($nodes.Count) definitions, $($adapters.Count) adapter bindings, no duplicate IDs."
