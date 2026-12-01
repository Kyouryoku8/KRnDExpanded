using System;
using System.Linq;

namespace KRnD
{
    internal static class StockAdapterCatalog
    {
        public static void RegisterAll(UpgradeRegistry registry)
        {
            registry.RegisterAdapter(new PartSizeResearchAdapter("stockPartSize"));
            registry.RegisterAdapter(new JointStiffnessAdapter("stockJointStiffness"));

            // Existing KRnD behavior.
            registry.RegisterAdapter(new EngineIspAdapter("stockEngineIsp"));
            registry.RegisterAdapter(new CompositeAdapter("stockThrust",
                new TypedModuleScalarAdapter<ModuleEngines>("engineThrust", new[]
                {
                    Scalar<ModuleEngines>("maxFuelFlow", m => m.maxFuelFlow, (m, v) => m.maxFuelFlow = (float)v, sizeExponent: 3)
                }),
                new TypedModuleScalarAdapter<ModuleRCS>("rcsThrust", new[]
                {
                    Scalar<ModuleRCS>("thrusterPower", m => m.thrusterPower, (m, v) => m.thrusterPower = (float)v, sizeExponent: 3)
                })));
            registry.RegisterAdapter(new DryMassAdapter("stockDryMass"));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleReactionWheel>("stockReactionWheelTorque", new[]
            {
                Scalar<ModuleReactionWheel>("PitchTorque", m => m.PitchTorque, (m, v) => m.PitchTorque = (float)v, sizeExponent: 3),
                Scalar<ModuleReactionWheel>("YawTorque", m => m.YawTorque, (m, v) => m.YawTorque = (float)v, sizeExponent: 3),
                Scalar<ModuleReactionWheel>("RollTorque", m => m.RollTorque, (m, v) => m.RollTorque = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new SolarOutputAdapter("stockSolarOutput"));
            registry.RegisterAdapter(new PartValueAdapter("stockLandingLegCrashTolerance",
                new[] { "crashTolerance" }, new Func<Part, double>[] { p => p.crashTolerance },
                new Action<Part, double>[] { (p, v) => p.crashTolerance = (float)v }, IsLandingLeg));
            registry.RegisterAdapter(new PartResourceCapacityAdapter("stockElectricChargeCapacity", true));
            registry.RegisterAdapter(new PartResourceCapacityAdapter("stockResourceCapacity", false));
            registry.RegisterAdapter(new CompositeAdapter("stockGeneratorOutput",
                new TypedModuleResourceAdapter<ModuleGenerator>("generatorResources", new[]
                {
                    ModuleResources<ModuleGenerator>("outputResources", m => m.resHandler == null ? null : m.resHandler.outputResources)
                }),
                new LegacyReflectionScalarAdapter("legacyFissionGenerator", new[] { "FissionGenerator" }, new[] { "PowerGeneration" })));
            registry.RegisterAdapter(new ConverterRatioAdapter("stockConverterYield", ConverterRatioMode.Yield));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleResourceHarvester>("stockHarvesterOutput", new[]
            {
                Scalar<ModuleResourceHarvester>("Efficiency", m => m.Efficiency, (m, v) => m.Efficiency = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleActiveRadiator>("stockRadiatorHeatRejection", new[]
            {
                Scalar<ModuleActiveRadiator>("maxEnergyTransfer", m => m.maxEnergyTransfer, (m, v) => m.maxEnergyTransfer = v, sizeExponent: 2)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleParachute>("stockParachuteHeatStrength", new[]
            {
                Scalar<ModuleParachute>("chuteMaxTemp", m => m.chuteMaxTemp, (m, v) => m.chuteMaxTemp = v)
            }));
            registry.RegisterAdapter(new PartValueAdapter("stockMaxTemperature",
                new[] { "internal", "skin" },
                new Func<Part, double>[] { p => p.maxTemp, p => p.skinMaxTemp },
                new Action<Part, double>[] { (p, v) => p.maxTemp = v, (p, v) => p.skinMaxTemp = v }));

            // Propulsion and command.
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleGimbal>("stockGimbalRange", new[]
            {
                Scalar<ModuleGimbal>("gimbalRange", m => m.gimbalRange, (m, v) => m.gimbalRange = (float)v)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleGimbal>("stockGimbalResponse", new[]
            {
                Scalar<ModuleGimbal>("gimbalResponseSpeed", m => m.gimbalResponseSpeed, (m, v) => m.gimbalResponseSpeed = (float)v)
            }, m => m.useGimbalResponseSpeed));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleEngines>("stockEngineResponse", new[]
            {
                Scalar<ModuleEngines>("engineAccelerationSpeed", m => m.engineAccelerationSpeed, (m, v) => m.engineAccelerationSpeed = (float)v),
                Scalar<ModuleEngines>("engineDecelerationSpeed", m => m.engineDecelerationSpeed, (m, v) => m.engineDecelerationSpeed = (float)v)
            }, m => m.useEngineResponseTime));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleEngines>("stockEngineHeatProduction", new[]
            {
                Scalar<ModuleEngines>("heatProduction", m => m.heatProduction, (m, v) => m.heatProduction = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleResourceAdapter<ModuleAlternator>("stockAlternatorOutput", new[]
            {
                ModuleResources<ModuleAlternator>("outputResources", m => m.resHandler == null ? null : m.resHandler.outputResources)
            }, "ElectricCharge"));
            registry.RegisterAdapter(new TypedModuleResourceAdapter<ModuleReactionWheel>("stockReactionWheelPower", new[]
            {
                ModuleResources<ModuleReactionWheel>("inputResources", m => m.resHandler == null ? null : m.resHandler.inputResources)
            }, "ElectricCharge"));
            registry.RegisterAdapter(new TypedModuleResourceAdapter<ModuleCommand>("stockCommandPower", new[]
            {
                ModuleResources<ModuleCommand>("inputResources", m => m.resHandler == null ? null : m.resHandler.inputResources)
            }, "ElectricCharge"));

            // Communications and science.
            registry.RegisterAdapter(new ExperimentYieldAdapter("stockExperimentYield"));
            registry.RegisterAdapter(new CompositeAdapter("stockAntennaPower",
                new TypedModuleScalarAdapter<ModuleDataTransmitter>("stockAntennaPower", new[]
                {
                    Scalar<ModuleDataTransmitter>("antennaPower", m => m.antennaPower, (m, v) => m.antennaPower = v, sizeExponent: 2)
                }),
                ModCompatibilityAdapterCatalog.RemoteTechRange()));
            registry.RegisterAdapter(new CompositeAdapter("stockTransmitterRate",
                new TypedModuleScalarAdapter<ModuleDataTransmitter>("stockTransmitterRate", new[]
                {
                    Scalar<ModuleDataTransmitter>("packetInterval", m => m.packetInterval, (m, v) => m.packetInterval = (float)v, sizeExponent: -2)
                }),
                ModCompatibilityAdapterCatalog.RemoteTechPacketInterval()));
            registry.RegisterAdapter(new CompositeAdapter("stockTransmitterEfficiency",
                new TypedModuleScalarAdapter<ModuleDataTransmitter>("stockTransmitterEfficiency", new[]
                {
                    Scalar<ModuleDataTransmitter>("packetResourceCost", m => m.packetResourceCost, (m, v) => m.packetResourceCost = v)
                }),
                ModCompatibilityAdapterCatalog.RemoteTechPacketCost()));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleScienceExperiment>("stockExperimentTransmission", new[]
            {
                Scalar<ModuleScienceExperiment>("xmitDataScalar", m => m.xmitDataScalar, (m, v) => m.xmitDataScalar = (float)v)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleScienceLab>("stockLabDataCapacity", new[]
            {
                Scalar<ModuleScienceLab>("dataStorage", m => m.dataStorage, (m, v) => m.dataStorage = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleScienceConverter>("stockLabProcessingRate", new[]
            {
                Scalar<ModuleScienceConverter>("dataProcessingMultiplier", m => m.dataProcessingMultiplier, (m, v) => m.dataProcessingMultiplier = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleScienceConverter>("stockLabScienceCapacity", new[]
            {
                Scalar<ModuleScienceConverter>("scienceCap", m => m.scienceCap, (m, v) => m.scienceCap = (int)v, Math.Round, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleScienceConverter>("stockLabPower", new[]
            {
                Scalar<ModuleScienceConverter>("powerRequirement", m => m.powerRequirement, (m, v) => m.powerRequirement = (float)v, sizeExponent: 3)
            }));

            // Processing and thermal.
            registry.RegisterAdapter(new ConverterRatioAdapter("stockConverterThroughput", ConverterRatioMode.Throughput));
            registry.RegisterAdapter(new ConverterRatioAdapter("stockConverterPower", ConverterRatioMode.Power));
            registry.RegisterAdapter(new TypedResourceRatioAdapter<ModuleResourceHarvester>("stockHarvesterPower", new[]
            {
                Ratios<ModuleResourceHarvester>("inputList", m => m.inputList)
            }, "ElectricCharge"));
            registry.RegisterAdapter(new TypedModuleResourceAdapter<ModuleActiveRadiator>("stockRadiatorPower", new[]
            {
                ModuleResources<ModuleActiveRadiator>("inputResources", m => m.resHandler == null ? null : m.resHandler.inputResources)
            }, "ElectricCharge"));

            // Aerodynamics, parachutes, and reentry.
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleLiftingSurface>("stockWingLift", new[]
            {
                Scalar<ModuleLiftingSurface>("deflectionLiftCoeff", m => m.deflectionLiftCoeff, (m, v) => m.deflectionLiftCoeff = (float)v, sizeExponent: 2)
            }, m => String.Equals(m.moduleName, "ModuleLiftingSurface", StringComparison.OrdinalIgnoreCase)));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleControlSurface>("stockControlAuthority", new[]
            {
                Scalar<ModuleControlSurface>("ctrlSurfaceRange", m => m.ctrlSurfaceRange, (m, v) => m.ctrlSurfaceRange = (float)v)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleControlSurface>("stockControlResponse", new[]
            {
                Scalar<ModuleControlSurface>("actuatorSpeed", m => m.actuatorSpeed, (m, v) => m.actuatorSpeed = (float)v)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleResourceIntake>("stockIntakePerformance", new[]
            {
                Scalar<ModuleResourceIntake>("area", m => m.area, (m, v) => m.area = (float)v, sizeExponent: 2)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleParachute>("stockParachuteDrag", new[]
            {
                Scalar<ModuleParachute>("semiDeployedDrag", m => m.semiDeployedDrag, (m, v) => m.semiDeployedDrag = (float)v),
                Scalar<ModuleParachute>("fullyDeployedDrag", m => m.fullyDeployedDrag, (m, v) => m.fullyDeployedDrag = (float)v)
            }));
            registry.RegisterAdapter(new CompositeAdapter("stockParachutePressure",
                new TypedModuleScalarAdapter<ModuleParachute>("stockParachutePressure", new[]
                {
                    Scalar<ModuleParachute>("minAirPressureToOpen", m => m.minAirPressureToOpen, (m, v) => m.minAirPressureToOpen = (float)v)
                }),
                ModCompatibilityAdapterCatalog.RealChutePressure()));
            registry.RegisterAdapter(new CompositeAdapter("stockParachuteDeployment",
                new TypedModuleScalarAdapter<ModuleParachute>("stockParachuteDeployment", new[]
                {
                    Scalar<ModuleParachute>("deploymentSpeed", m => m.deploymentSpeed, (m, v) => m.deploymentSpeed = (float)v),
                    Scalar<ModuleParachute>("semiDeploymentSpeed", m => m.semiDeploymentSpeed, (m, v) => m.semiDeploymentSpeed = (float)v)
                }),
                ModCompatibilityAdapterCatalog.RealChuteDeploymentTime()));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleAblator>("stockAblatorEfficiency", new[]
            {
                Scalar<ModuleAblator>("lossConst", m => m.lossConst, (m, v) => m.lossConst = v)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleAblator>("stockHeatShieldInsulation", new[]
            {
                Scalar<ModuleAblator>("reentryConductivity", m => m.reentryConductivity, (m, v) => m.reentryConductivity = v)
            }));

            // Wheels and surface mobility.
            registry.RegisterAdapter(new TypedFloatCurveAdapter<ModuleWheels.ModuleWheelMotor>("stockWheelMotorOutput",
                "torqueCurve", m => m.torqueCurve, (m, v) => m.torqueCurve = v));
            registry.RegisterAdapter(new TypedModuleResourceAdapter<ModuleWheels.ModuleWheelMotor>("stockWheelPower", new[]
            {
                ModuleResources<ModuleWheels.ModuleWheelMotor>("inputResources", m => m.resHandler == null ? null : m.resHandler.inputResources)
            }, "ElectricCharge"));
            registry.RegisterAdapter(new UnsupportedStockAdapter("stockWheelSafeSpeed",
                "KSP 1.12 exposes no verified, independent per-wheel damage-speed threshold."));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleWheels.ModuleWheelBrakes>("stockBrakeTorque", new[]
            {
                Scalar<ModuleWheels.ModuleWheelBrakes>("maxBrakeTorque", m => m.maxBrakeTorque, (m, v) => m.maxBrakeTorque = (float)v, sizeExponent: 3)
            }));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleWheels.ModuleWheelDamage>("stockWheelStress", new[]
            {
                Scalar<ModuleWheels.ModuleWheelDamage>("stressTolerance", m => m.stressTolerance, (m, v) => m.stressTolerance = (float)v, sizeExponent: 2)
            }));

            // Structural, economic, and staging.
            registry.RegisterAdapter(new PartValueAdapter("stockJointStrength",
                new[] { "breakingForce", "breakingTorque" },
                new Func<Part, double>[] { p => p.breakingForce, p => p.breakingTorque },
                new Action<Part, double>[] { (p, v) => p.breakingForce = (float)v, (p, v) => p.breakingTorque = (float)v }));
            registry.RegisterAdapter(new ManufacturingCostAdapter("stockManufacturingCost"));
            registry.RegisterAdapter(new CompositeAdapter("stockSeparationForce",
                new TypedModuleScalarAdapter<ModuleDecouple>("stackSeparationForce", new[]
                {
                    Scalar<ModuleDecouple>("ejectionForce", m => m.ejectionForce, (m, v) => m.ejectionForce = (float)v, sizeExponent: 3)
                }),
                new TypedModuleScalarAdapter<ModuleAnchoredDecoupler>("radialSeparationForce", new[]
                {
                    Scalar<ModuleAnchoredDecoupler>("ejectionForce", m => m.ejectionForce, (m, v) => m.ejectionForce = (float)v, sizeExponent: 3)
                })));
            registry.RegisterAdapter(new TypedModuleScalarAdapter<ModuleProceduralFairing>("stockFairingEjection", new[]
            {
                Scalar<ModuleProceduralFairing>("ejectionForce", m => m.ejectionForce, (m, v) => m.ejectionForce = (float)v, sizeExponent: 3)
            }));

            // Optional third-party definitions use reflection-only adapters and remain inert when absent.
            ModCompatibilityAdapterCatalog.RegisterAll(registry);
        }

        private static bool IsLandingLeg(Part part)
        {
            if (part == null || part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ModuleWheelBase wheel = part.Modules[i] as ModuleWheelBase;
                if (wheel != null && String.Equals(wheel.wheelType.ToString(), "LEG", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static TypedScalarBinding<TModule> Scalar<TModule>(string name, Func<TModule, double> get,
            Action<TModule, double> set, Func<double, double> normalize = null, int sizeExponent = 0) where TModule : PartModule
        {
            return new TypedScalarBinding<TModule>(name, get, set, normalize, sizeExponent);
        }

        private static ModuleResourceListBinding<TModule> ModuleResources<TModule>(string name,
            Func<TModule, System.Collections.Generic.IList<ModuleResource>> get) where TModule : PartModule
        {
            return new ModuleResourceListBinding<TModule>(name, get);
        }

        private static ResourceRatioListBinding<TModule> Ratios<TModule>(string name,
            Func<TModule, System.Collections.Generic.IList<ResourceRatio>> get) where TModule : PartModule
        {
            return new ResourceRatioListBinding<TModule>(name, get);
        }
    }
}
