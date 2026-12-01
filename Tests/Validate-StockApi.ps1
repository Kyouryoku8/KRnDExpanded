param(
    [string]$KspDir = $env:KSPDIR
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($KspDir)) {
    throw 'Pass -KspDir or set KSPDIR to the Kerbal Space Program installation root.'
}

$managed = Join-Path $KspDir 'KSP_x64_Data\Managed'
$assemblyPath = Join-Path $managed 'Assembly-CSharp.dll'
if (-not (Test-Path -LiteralPath $assemblyPath)) {
    throw "Assembly-CSharp.dll was not found under '$managed'."
}

Get-ChildItem -LiteralPath $managed -Filter 'UnityEngine*.dll' | ForEach-Object {
    try { [void][Reflection.Assembly]::LoadFrom($_.FullName) } catch { }
}
$assembly = [Reflection.Assembly]::LoadFrom($assemblyPath)
$flags = [Reflection.BindingFlags]'Instance,Public,FlattenHierarchy'

function Resolve-Type([string]$name) {
    $type = $assembly.GetType($name)
    if ($null -eq $type) {
        $type = $assembly.GetTypes() | Where-Object FullName -eq $name | Select-Object -First 1
    }
    if ($null -eq $type) { throw "Stock type '$name' was not found." }
    return $type
}

function Assert-Member([string]$typeName, [string]$memberName) {
    $type = Resolve-Type $typeName
    $member = $type.GetField($memberName, $flags)
    if ($null -eq $member) { $member = $type.GetProperty($memberName, $flags) }
    if ($null -eq $member) { throw "Stock member '$typeName.$memberName' was not found." }
}

$members = [ordered]@{
    'Part' = @('mass','prefabMass','crashTolerance','maxTemp','skinMaxTemp','breakingForce','breakingTorque')
    'AvailablePart' = @('cost','Variants')
    'PartVariant' = @('Mass','Cost','Name')
    'ModuleEngines' = @('maxFuelFlow','atmosphereCurve','engineAccelerationSpeed','engineDecelerationSpeed','heatProduction','useEngineResponseTime')
    'ModuleRCS' = @('thrusterPower','atmosphereCurve')
    'ModuleGimbal' = @('gimbalRange','gimbalResponseSpeed','useGimbalResponseSpeed')
    'ModuleReactionWheel' = @('PitchTorque','YawTorque','RollTorque','resHandler')
    'ModuleCommand' = @('resHandler')
    'ModuleDeployableSolarPanel' = @('chargeRate','efficiencyMult')
    'ModuleAlternator' = @('resHandler')
    'ModuleGenerator' = @('resHandler')
    'ModuleDataTransmitter' = @('antennaPower','packetInterval','packetResourceCost')
    'ModuleScienceExperiment' = @('xmitDataScalar')
    'ModuleScienceLab' = @('dataStorage')
    'ModuleScienceConverter' = @('dataProcessingMultiplier','scienceCap','powerRequirement')
    'ModuleResourceConverter' = @('inputList','outputList')
    'ModuleResourceHarvester' = @('Efficiency','inputList')
    'ModuleActiveRadiator' = @('maxEnergyTransfer','resHandler')
    'ModuleLiftingSurface' = @('deflectionLiftCoeff')
    'ModuleControlSurface' = @('ctrlSurfaceRange','actuatorSpeed')
    'ModuleResourceIntake' = @('area')
    'ModuleParachute' = @('chuteMaxTemp','semiDeployedDrag','fullyDeployedDrag','minAirPressureToOpen','deploymentSpeed','semiDeploymentSpeed')
    'ModuleAblator' = @('lossConst','reentryConductivity')
    'ModuleWheels.ModuleWheelMotor' = @('torqueCurve','resHandler')
    'ModuleWheels.ModuleWheelMotorSteering' = @('torqueCurve','resHandler')
    'ModuleWheels.ModuleWheelBrakes' = @('maxBrakeTorque')
    'ModuleWheels.ModuleWheelDamage' = @('stressTolerance')
    'ModuleDecouple' = @('ejectionForce')
    'ModuleAnchoredDecoupler' = @('ejectionForce')
    'ModuleProceduralFairing' = @('UnitAreaMass','ejectionForce')
    'ModuleResourceHandler' = @('inputResources','outputResources')
    'ModuleResource' = @('name','rate')
    'ResourceRatio' = @('ResourceName','Ratio')
}

$count = 0
foreach ($entry in $members.GetEnumerator()) {
    foreach ($member in $entry.Value) {
        Assert-Member $entry.Key $member
        $count++
    }
}

$stockParts = Join-Path $KspDir 'GameData\Squad\Parts'
if (-not (Test-Path -LiteralPath $stockParts)) { throw "Stock part configs were not found under '$stockParts'." }
$representatives = @(
    'SSME','JetEngine','liquidEngine','RCSBlock_v2','probeCoreHex','solarPanels5','batteryPack','rtg',
    'miniLandingLeg','fuelTankSmall','longAntenna','RelayAntenna5','GooExperiment','Large_Crewed_Lab',
    'ISRU','FuelCell','RadialDrill','radPanelSm','deltaWing','smallCtrlSrf',
    'ramAirIntake','parachuteRadial','HeatShield2','roverWheel3','wheelMed','GearSmall','strutCube',
    'Decoupler_1','radialDecoupler','fairingSize1'
)
$stockConfig = (Get-ChildItem -LiteralPath $stockParts -Recurse -Filter '*.cfg' -File |
    ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
foreach ($partName in $representatives) {
    if ($stockConfig -notmatch "(?m)^\s*name\s*=\s*$([regex]::Escape($partName))\s*$") {
        throw "Representative stock part '$partName' was not found in GameData/Squad/Parts."
    }
}

Write-Output "Stock API validation passed: $count public stock members and $($representatives.Count) representative internal part names."
