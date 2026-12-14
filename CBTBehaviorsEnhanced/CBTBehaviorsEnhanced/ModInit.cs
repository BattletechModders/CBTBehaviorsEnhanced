using CBTBehaviorsEnhanced.Move;
using CBTBehaviorsEnhanced.Patches.AI.InfluenceMap;
using IRBTModUtils.CustomInfluenceMap;
using IRBTModUtils.Logging;
using HBS.Logging;
using ModTek.Public;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace CBTBehaviorsEnhanced
{
    public static class Mod
    {

        public const string HarmonyPackage = "us.frostraptor.CBTBehaviorsEnhanced";

        public static NullableLogger Log = NullableLogger.GetLogger("CBTBE", NullableLogger.TraceLogLevel);
        public static NullableLogger HeatLog = NullableLogger.GetLogger("CBTBE-Heat", NullableLogger.TraceLogLevel);
        public static NullableLogger MeleeLog = NullableLogger.GetLogger("CBTBE-Melee", NullableLogger.TraceLogLevel);
        public static NullableLogger MeleeDamageLog = NullableLogger.GetLogger("CBTBE-MeleeDMG", NullableLogger.TraceLogLevel);
        public static NullableLogger ActivationLog = NullableLogger.GetLogger("CBTBE-Activation", NullableLogger.TraceLogLevel);
        public static NullableLogger HullBreachLog = NullableLogger.GetLogger("CBTBE-Breach", NullableLogger.TraceLogLevel);
        public static NullableLogger MoveLog = NullableLogger.GetLogger("CBTBE-Move", NullableLogger.TraceLogLevel);
        public static NullableLogger AILog = NullableLogger.GetLogger("CBTBE-AI", NullableLogger.TraceLogLevel);
        public static NullableLogger UILog = NullableLogger.GetLogger("CBTBE-UI", NullableLogger.TraceLogLevel);

        public static string ModDir;
        public static ModConfig Config;
        public static ModText LocalizedText;

        public static readonly Random Random = new();

        public static void Init(string modDirectory, string settingsJSON)
        {
            ModDir = modDirectory;
            Log.Debug?.Log($"ModDir is:{modDirectory}");

            try
            {
                string settingsFile = Path.Combine(modDirectory, "settings.json");
                using StreamReader reader = new(settingsFile);
                string settingsText = reader.ReadToEnd();
                Mod.Config = JsonConvert.DeserializeObject<ModConfig>(settingsText);
            }
            catch (Exception e)
            {
                Mod.Config = new ModConfig();
                Log.Warning?.Log($"Failed to read settings file!", e);
            }
            Mod.Config.InitUnsetValues();

            // Read localization
            string localizationPath = Path.Combine(ModDir, "./localized_text.json");
            try
            {
                string jsonS = File.ReadAllText(localizationPath);
                Mod.LocalizedText = JsonConvert.DeserializeObject<ModText>(jsonS);
            }
            catch (Exception e)
            {
                Mod.LocalizedText = new ModText();
                Log.Error?.Log($"Failed to read localizations from: {localizationPath} due to error!", e);
            }
            Mod.LocalizedText.InitUnsetValues();

            Assembly asm = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(asm.Location);
            Log.Info?.Log($"File version: {fvi.FileVersion}");

            Mod.Config.LogConfig();
            Mod.LocalizedText.LogConfig();

            // Initialize custom components
            CustomComponents.Registry.RegisterSimpleCustomComponents(Assembly.GetExecutingAssembly());

            Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), HarmonyPackage);
        }

        public static void FinishedLoading(List<string> loadOrder)
        {
            Mod.Log.Info?.Log("==== ModInit::FinishedLoading invoked.");

            // Check for RolePlayer and use it's BehaviorVar link instead
            //InitRoleplayerLink();

            foreach (string name in loadOrder)
            {
                if (name.Equals("MechEngineer"))
                {
                    Mod.Log.Info?.Log($"Enabling MechEngineer functionality");
                    ModState.MEIsLoaded = true;
                }

                if (name.Equals("IRBTModUtils", StringComparison.InvariantCultureIgnoreCase))
                {
                    Mod.Log.Info?.Log($"Initializing IRBTModUtils movement feature modifiers.");
                    List<IRBTModUtilMoveModifier> moveMods = new List<IRBTModUtilMoveModifier>()
                    {
                        new TTReset_MoveModifier(),
                        new CBTBE_RunMultiMod_MoveModifier(),
                        new Heat_MoveModifier(),
                        new Legged_MoveModifier()
                    };
                    foreach (IRBTModUtilMoveModifier moveMod in moveMods)
                    {
                        IRBTModUtils.Feature.MovementFeature.RegisterMoveDistanceModifier(moveMod.Name, moveMod.Priority, moveMod.WalkMod, moveMod.RunMod);
                    }
                }

                if (name.Equals("CleverGirl"))
                {
                    Mod.Log.Info?.Log($"Initializing CleverGirl extensions");
                    List<CustomInfluenceMapPositionFactor> customPositionFactors = new List<CustomInfluenceMapPositionFactor>()
                    {
                        new PreferAvoidMeleeWhenOutTonned(),
                        new PreferStationaryWithMeleeWeapon()

                    };
                    CustomFactors.Register("CBTBE", customPositionFactors);
                    // no ally factors to register
                    // no hostile factors to register
                }

                if (name.Equals("RolePlayer", StringComparison.InvariantCultureIgnoreCase))
                {
                    InitRoleplayerLink();
                }

            }
        }

        private static void InitRoleplayerLink()
        {
            try
            {
                Mod.Log.Info?.Log(" -- Checking for RolePlayer and MechEngineer Integration -- ");
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (Assembly assembly in assemblies)
                {
                    Mod.Log.Trace?.Log($"  -- found assembly : {assembly.FullName}");
                    if (assembly.FullName.StartsWith("RolePlayer"))
                    {
                        // Find the manager and pull it's singleton instance
                        Type managerType = assembly.GetType("RolePlayer.BehaviorVariableManager");
                        if (managerType == null)
                        {
                            Mod.Log.Warning?.Log("  Failed to find RolePlayer.BehaviorVariableManager.getBehaviourVariable - RP behavior variables will be ignored!");
                            continue;
                        }

                        PropertyInfo instancePropertyType = managerType.GetProperty("Instance");
                        ModState.RolePlayerBehaviorVarManager = instancePropertyType.GetValue(null);
                        if (ModState.RolePlayerBehaviorVarManager == null)
                        {
                            Mod.Log.Warning?.Log("  Failed to get RolePlayer.BehaviorVariableManager instance!");
                            continue;
                        }

                        // Find the method
                        ModState.RolePlayerGetBehaviorVar = managerType.GetMethod("getBehaviourVariable", new Type[] { typeof(AbstractActor), typeof(BehaviorVariableName) });

                        if (ModState.RolePlayerGetBehaviorVar != null)
                            Mod.Log.Info?.Log("  Successfully linked with RolePlayer");
                        else
                            Mod.Log.Warning?.Log("  Failed to find RolePlayer.BehaviorVariableManager.getBehaviourVariable - RP behavior variables will be ignored!");

                    }
                }
                Mod.Log.Info?.Log(" -- Done");
            }
            catch (Exception e)
            {
                Mod.Log.Error?.Log("Error trying to find RolePlayer and ME types!", e);
            }
        }
    }
}
