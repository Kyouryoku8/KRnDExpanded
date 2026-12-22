using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using KSP.IO;
using KSP;

namespace KRnD
{
    [KSPModule("R&D")]
    public partial class KRnDModule : PartModule, IPartCostModifier, IPartMassModifier
    {
        private KRnDUpgrade upgradeLevels = new KRnDUpgrade();
        // Version of this part (just for show):
        [KSPField(guiActive = true, guiName = "R&D", guiUnits = "", guiFormat = "", isPersistant = false)]
        public String moduleVersion;

        // Flag, which can be set by other mods to apply latest upgrades on load:
        [KSPField(isPersistant = true)]
        public int upgradeToLatest = 0;

        [KSPField(isPersistant = true)]
        public int jointStiffness_upgrades = 0;
        [KSPField]
        public int jointStiffness_scienceCost = 15;
        [KSPField]
        public float jointStiffness_costScale = 2f;
        [KSPField]
        public float jointStiffness_improvement = 0.1f;
        [KSPField]
        public float jointStiffness_improvementScale = 1f;

        private readonly Dictionary<ConfigurableJoint, float> appliedJointFactors =
            new Dictionary<ConfigurableJoint, float>();
        private PartJoint trackedAttachment;

        private void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || part == null ||
                (jointStiffness_upgrades <= 0 && appliedJointFactors.Count == 0))
                return;

            PartJoint attachment = part.attachJoint;
            if (trackedAttachment != attachment)
            {
                trackedAttachment = attachment;
                appliedJointFactors.Clear();
            }
            if (attachment == null || attachment.joints == null || part.parent == null || part.packed)
                return;

            float factor = jointStiffnessFactor;
            foreach (ConfigurableJoint joint in attachment.joints)
            {
                if (joint == null)
                    continue;

                float previousFactor;
                if (!appliedJointFactors.TryGetValue(joint, out previousFactor))
                    previousFactor = 1f;
                if (factor == previousFactor)
                    continue;

                float springRatio = factor / previousFactor;
                float damperRatio = Mathf.Sqrt(springRatio);
                joint.xDrive = ScaleDrive(joint.xDrive, springRatio, damperRatio);
                joint.yDrive = ScaleDrive(joint.yDrive, springRatio, damperRatio);
                joint.zDrive = ScaleDrive(joint.zDrive, springRatio, damperRatio);
                joint.angularXDrive = ScaleDrive(joint.angularXDrive, springRatio, damperRatio);
                joint.angularYZDrive = ScaleDrive(joint.angularYZDrive, springRatio, damperRatio);
                joint.slerpDrive = ScaleDrive(joint.slerpDrive, springRatio, damperRatio);
                joint.linearLimitSpring = ScaleLimitSpring(joint.linearLimitSpring, springRatio, damperRatio);
                joint.angularXLimitSpring = ScaleLimitSpring(joint.angularXLimitSpring, springRatio, damperRatio);
                joint.angularYZLimitSpring = ScaleLimitSpring(joint.angularYZLimitSpring, springRatio, damperRatio);

                if (factor == 1f)
                    appliedJointFactors.Remove(joint);
                else
                    appliedJointFactors[joint] = factor;
            }
        }

        private static JointDrive ScaleDrive(JointDrive drive, float springRatio, float damperRatio)
        {
            drive.positionSpring *= springRatio;
            drive.positionDamper *= damperRatio;
            return drive;
        }

        private static SoftJointLimitSpring ScaleLimitSpring(SoftJointLimitSpring spring, float springRatio, float damperRatio)
        {
            spring.spring *= springRatio;
            spring.damper *= damperRatio;
            return spring;
        }

        internal float jointStiffnessFactor = 1f;

        // ISP Vac
        [KSPField(isPersistant = true)]
        public int ispVac_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int ispVac_scienceCost = 15;
        [KSPField(isPersistant = false)]
        public float ispVac_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float ispVac_improvement = 0.05f;
        [KSPField(isPersistant = false)]
        public float ispVac_improvementScale = 1f;

        // ISP Atm
        [KSPField(isPersistant = true)]
        public int ispAtm_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int ispAtm_scienceCost = 15;
        [KSPField(isPersistant = false)]
        public float ispAtm_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float ispAtm_improvement = 0.05f;
        [KSPField(isPersistant = false)]
        public float ispAtm_improvementScale = 1f;

        // Dry Mass
        [KSPField(isPersistant = true)]
        public int dryMass_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int dryMass_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float dryMass_costScaleReference = 1f;
        [KSPField(isPersistant = false)]
        public float dryMass_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float dryMass_improvement = -0.1f;
        [KSPField(isPersistant = false)]
        public float dryMass_improvementScale = 1f;

        // Fuel Flow
        [KSPField(isPersistant = true)]
        public int fuelFlow_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int fuelFlow_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float fuelFlow_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float fuelFlow_improvement = 0.1f;
        [KSPField(isPersistant = false)]
        public float fuelFlow_improvementScale = 1f;

        // Torque
        [KSPField(isPersistant = true)]
        public int torque_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int torque_scienceCost = 5;
        [KSPField(isPersistant = false)]
        public float torque_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float torque_improvement = 0.25f;
        [KSPField(isPersistant = false)]
        public float torque_improvementScale = 1f;

        //Antenna Power [WIP]
        //[KSPField(isPersistant = true)]
        //public int antPower_upgrades = 0;
        //[KSPField(isPersistant = false)]
        //public int antPower_scienceCost = 50;
        //[KSPField(isPersistant = false)]
        //public float antPower_costScale = 2f;
        //[KSPField(isPersistant = false)]
        //public float antPower_improvement = 0.1f;
        //[KSPField(isPersistant = false)]
        //public float antPower_improvementScale = 1f;

        //Drill Efficiency
        [KSPField(isPersistant = true)]
        public int harvester_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int harvester_scienceCost = 100;
        [KSPField(isPersistant = false)]
        public float harvester_costScale = 1.75f;
        [KSPField(isPersistant = false)]
        public float harvester_improvement = 0.1f;
        [KSPField(isPersistant = false)]
        public float harvester_improvementScale = 1f;

        //Radiator Efficiency
        [KSPField(isPersistant = true)]
        public int radiatorEfficiency_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int radiatorEfficiency_scienceCost = 100;
        [KSPField(isPersistant = false)]
        public float radiatorEfficiency_costScale = 1.75f;
        [KSPField(isPersistant = false)]
        public float radiatorEfficiency_improvement = 0.1f;
        [KSPField(isPersistant = false)]
        public float radiatorEfficiency_improvementScale = 1f;

        // Charge Rate
        [KSPField(isPersistant = true)]
        public int chargeRate_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int chargeRate_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float chargeRate_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float chargeRate_improvement = 0.05f;
        [KSPField(isPersistant = false)]
        public float chargeRate_improvementScale = 1f;

        // Crash Tolerance
        [KSPField(isPersistant = true)]
        public int crashTolerance_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int crashTolerance_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float crashTolerance_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float crashTolerance_improvement = 0.15f;
        [KSPField(isPersistant = false)]
        public float crashTolerance_improvementScale = 1f;

        // Battery Charge
        [KSPField(isPersistant = true)]
        public int batteryCharge_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int batteryCharge_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float batteryCharge_costScaleReference = 500f;
        [KSPField(isPersistant = false)]
        public float batteryCharge_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float batteryCharge_improvement = 0.2f;
        [KSPField(isPersistant = false)]
        public float batteryCharge_improvementScale = 1f;

        // Generator Efficiency
        [KSPField(isPersistant = true)]
        public int generatorEfficiency_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int generatorEfficiency_scienceCost = 15;
        [KSPField(isPersistant = false)]
        public float generatorEfficiency_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float generatorEfficiency_improvement = 0.1f;
        [KSPField(isPersistant = false)]
        public float generatorEfficiency_improvementScale = 1f;

        // Converter Efficiency
        [KSPField(isPersistant = true)]
        public int converterEfficiency_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int converterEfficiency_scienceCost = 15;
        [KSPField(isPersistant = false)]
        public float converterEfficiency_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float converterEfficiency_improvement = 0.1f;
        [KSPField(isPersistant = false)]
        public float converterEfficiency_improvementScale = 1f;

        // Parachute Strength
        [KSPField(isPersistant = true)]
        public int parachuteStrength_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int parachuteStrength_scienceCost = 10;
        [KSPField(isPersistant = false)]
        public float parachuteStrength_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float parachuteStrength_improvement = 0.3f;
        [KSPField(isPersistant = false)]
        public float parachuteStrength_improvementScale = 1f;

        // Max Skin Temp
        [KSPField(isPersistant = true)]
        public int maxTemperature_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int maxTemperature_scienceCost = 5;
        [KSPField(isPersistant = false)]
        public float maxTemperature_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float maxTemperature_improvement = 0.2f;
        [KSPField(isPersistant = false)]
        public float maxTemperature_improvementScale = 1f;

        // Fuel Capacity
        [KSPField(isPersistant = true)]
        public int fuelCapacity_upgrades = 0;
        [KSPField(isPersistant = false)]
        public int fuelCapacity_scienceCost = 5;
        [KSPField(isPersistant = false)]
        public float fuelCapacity_costScaleReference = 1000f;
        [KSPField(isPersistant = false)]
        public float fuelCapacity_costScale = 2f;
        [KSPField(isPersistant = false)]
        public float fuelCapacity_improvement = 0.05f;
        [KSPField(isPersistant = false)]
        public float fuelCapacity_improvementScale = 1f;

        public static String ToRoman(int number)
        {
            if (number == 0) return "";
            if (number >= 1000) return "M" + ToRoman(number - 1000);
            if (number >= 900) return "CM" + ToRoman(number - 900);
            if (number >= 500) return "D" + ToRoman(number - 500);
            if (number >= 400) return "CD" + ToRoman(number - 400);
            if (number >= 100) return "C" + ToRoman(number - 100);
            if (number >= 90) return "XC" + ToRoman(number - 90);
            if (number >= 50) return "L" + ToRoman(number - 50);
            if (number >= 40) return "XL" + ToRoman(number - 40);
            if (number >= 10) return "X" + ToRoman(number - 10);
            if (number >= 9) return "IX" + ToRoman(number - 9);
            if (number >= 5) return "V" + ToRoman(number - 5);
            if (number >= 4) return "IV" + ToRoman(number - 4);
            if (number >= 1) return "I" + ToRoman(number - 1);
            return number.ToString();
        }

        public String getVersion()
        {
            int count = getCurrentUpgrades().UpgradeLevels.Values.Sum();
            return count == 0 ? "" : "Mk " + ToRoman(count + 1);
        }

        public int GetUpgradeLevel(string id)
        {
            MigrateLegacyFields();
            return upgradeLevels.GetLevel(id);
        }

        public void SetUpgradeLevels(KRnDUpgrade levels)
        {
            upgradeLevels = levels == null ? new KRnDUpgrade() : levels.clone();
            SyncLegacyFields();
            UpdateVersionField();
        }

        public KRnDUpgrade getCurrentUpgrades()
        {
            MigrateLegacyFields();
            return upgradeLevels.clone();
        }

        [KSPField(isPersistant = true)]
        public bool legacyDryMass = false;

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            MigrateLegacyFields();
            KRnDUpgrade stored = KRnDUpgrade.createFromConfigNode(node);
            upgradeLevels.MergeFrom(stored);
            if (!node.HasValue(nameof(legacyDryMass)))
                legacyDryMass = upgradeLevels.GetLevel(KRnDUpgrade.DRY_MASS) > 0;
            SyncLegacyFields();
        }

        public override void OnSave(ConfigNode node)
        {
            MigrateLegacyFields();
            SyncLegacyFields();
            base.OnSave(node);
            upgradeLevels.AddUpgradeNodes(node);
        }

        public override void OnStart(PartModule.StartState state)
        {
            base.OnStart(state);
            restoringEditorNodes = HighLogic.LoadedSceneIsEditor && partSize > 1;
            InitializePartSize();
            if (restoringEditorNodes) StartCoroutine(RestoreEditorNodesAfterLoad());
            UpdateVersionField();
        }

        public override string GetModuleDisplayName() { return "R & D Upgrades"; }

        public static string GetInfo(Part part)
        {
            if (part == null) return "No upgrades applied";
            KRnDModule module = KRnD.getKRnDModule(part);
            return FormatUpgradeInfo(part, KRnD.GetResearch(part).ForSize(module == null ? 1 : module.ResearchSize));
        }

        private static string FormatUpgradeInfo(Part part, KRnDUpgrade levels)
        {
            var lines = new List<string>();
            foreach (UpgradeDefinition stored in UpgradeRegistry.Instance.GetApplicableDefinitions(part))
            {
                int level = levels.GetLevel(stored.Id);
                if (level <= 0) continue;
                UpgradeDefinition definition = UpgradeRegistry.Instance.ResolveDefinition(part, stored);
                double improvement = definition.GetMultiplier(level) - 1d;
                lines.Add(definition.DisplayName + ": Level " + level + ", " + improvement.ToString("+0.##%;-0.##%;0%"));
            }
            return lines.Count == 0 ? "No upgrades applied" : String.Join("\n", lines.ToArray());
        }

        public override string GetInfo() { return part == null ? "No upgrades applied" : FormatUpgradeInfo(part, getCurrentUpgrades()); }

        private void UpdateVersionField()
        {
            moduleVersion = getVersion();
            if (Fields != null && Fields.Count > 0) Fields[nameof(moduleVersion)].guiActive = moduleVersion != "";
        }

        private void MigrateLegacyFields()
        {
            MergeLegacy(KRnDUpgrade.JOINT_STIFFNESS, jointStiffness_upgrades);
            MergeLegacy(KRnDUpgrade.ISP_VAC, ispVac_upgrades);
            MergeLegacy(KRnDUpgrade.ISP_ATM, ispAtm_upgrades);
            MergeLegacy(KRnDUpgrade.DRY_MASS, dryMass_upgrades);
            MergeLegacy(KRnDUpgrade.FUEL_FLOW, fuelFlow_upgrades);
            MergeLegacy(KRnDUpgrade.TORQUE, torque_upgrades);
            MergeLegacy(KRnDUpgrade.CHARGE_RATE, chargeRate_upgrades);
            MergeLegacy(KRnDUpgrade.CRASH_TOLERANCE, crashTolerance_upgrades);
            MergeLegacy(KRnDUpgrade.BATTERY_CHARGE, batteryCharge_upgrades);
            MergeLegacy(KRnDUpgrade.GENERATOR_EFFICIENCY, generatorEfficiency_upgrades);
            MergeLegacy(KRnDUpgrade.CONVERTER_EFFICIENCY, converterEfficiency_upgrades);
            MergeLegacy(KRnDUpgrade.PARACHUTE_STRENGTH, parachuteStrength_upgrades);
            MergeLegacy(KRnDUpgrade.MAX_TEMPERATURE, maxTemperature_upgrades);
            MergeLegacy(KRnDUpgrade.FUEL_CAPACITY, fuelCapacity_upgrades);
            MergeLegacy(KRnDUpgrade.DRILL_EFFICIENCY, harvester_upgrades);
            MergeLegacy(KRnDUpgrade.RADIATOR_EFFICIENCY, radiatorEfficiency_upgrades);
        }

        private void MergeLegacy(string id, int level)
        {
            if (level > upgradeLevels.GetLevel(id)) upgradeLevels.SetLevel(id, level);
        }

        private void SyncLegacyFields()
        {
            jointStiffness_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.JOINT_STIFFNESS);
            ispVac_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.ISP_VAC);
            ispAtm_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.ISP_ATM);
            dryMass_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.DRY_MASS);
            fuelFlow_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.FUEL_FLOW);
            torque_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.TORQUE);
            chargeRate_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.CHARGE_RATE);
            crashTolerance_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.CRASH_TOLERANCE);
            batteryCharge_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.BATTERY_CHARGE);
            generatorEfficiency_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.GENERATOR_EFFICIENCY);
            converterEfficiency_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.CONVERTER_EFFICIENCY);
            parachuteStrength_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.PARACHUTE_STRENGTH);
            maxTemperature_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.MAX_TEMPERATURE);
            fuelCapacity_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.FUEL_CAPACITY);
            harvester_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.DRILL_EFFICIENCY);
            radiatorEfficiency_upgrades = upgradeLevels.GetLevel(KRnDUpgrade.RADIATOR_EFFICIENCY);
        }
    }
}
