using System;
using BepInEx;
using BepInEx.Configuration;
using Core_BetterPenetration;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using KKAPI.Studio;
using KKAPI.Studio.UI;
using KKAPI.Chara;
using UniRx;
using System.Linq;
using System.Reflection;

namespace HS2_Studio_BetterPenetration
{
    [BepInPlugin(GUID, "HS2 Studio Better Penetration", VERSION)]
    [BepInDependency("com.deathweasel.bepinex.uncensorselector", "3.11.1")]
    [BepInDependency("com.rclcircuit.bepinex.modboneimplantor", "1.1.1")]
    [BepInDependency("com.joan6694.illusionplugins.nodesconstraints")]
    [BepInProcess("CharaStudio")]
    public class HS2_Studio_BetterPenetration : BaseUnityPlugin
    {
        public const string GUID = "com.animal42069.studiobetterpenetration";
        public const string VERSION = Constants.PluginVersion;
        internal const int MaleLimit = 2;
        internal const int FemaleLimit = 2;

        internal static readonly ConfigEntry<string>[] _danAutoTargetMode = new ConfigEntry<string>[MaleLimit];
        internal static readonly ConfigEntry<float>[] _danAutoTargetSensitivity = new ConfigEntry<float>[MaleLimit];
        internal static readonly ConfigEntry<float>[] _danAutoTargetSpeed = new ConfigEntry<float>[MaleLimit];

        internal static readonly ConfigEntry<string>[] _femaleAutoTargetMode = new ConfigEntry<string>[FemaleLimit];
        internal static readonly ConfigEntry<float>[] _femaleAutoTargetSensitivity = new ConfigEntry<float>[FemaleLimit];
        internal static readonly ConfigEntry<float>[] _femaleAutoTargetSpeed = new ConfigEntry<float>[FemaleLimit];

        internal const string BEHAVIOR = "BetterPenetrationController";
        internal const string StudioCategoryName = "Better Penetration";
        internal static Harmony harmony;
        internal static BaseUnityPlugin nodeConstraintPlugin;
        internal static bool reloadConstraints = false;
        internal static int updateCount = 0;
        internal static int resetDelay = 0;

        internal void Awake()
        {
            UnityEngine.Debug.Log("HS2_Studio_BetterPenetration: Awake called");
            
            // 註冊角色行為
            CharacterApi.RegisterExtraBehaviour<BetterPenetrationController>(BEHAVIOR);
            
            for (int maleNum = 0; maleNum < MaleLimit; maleNum++)
            {
                _danAutoTargetMode[maleNum] = Config.Bind("Male " + (maleNum + 1) + " Options", "Auto-Target Mode", "Off", 
                    new ConfigDescription("Auto-target mode: SD, Off, Vaginal, Anal, Oral", new AcceptableValueList<string>("SD", "Off", "Vaginal", "Anal", "Oral")));
                _danAutoTargetSensitivity[maleNum] = Config.Bind("Male " + (maleNum + 1) + " Options", "Auto-Target: Sensitivity", 1.0f, 
                    new ConfigDescription("How sensitive the auto-targeting system is", new AcceptableValueRange<float>(0.1f, 3.0f)));
                _danAutoTargetSpeed[maleNum] = Config.Bind("Male " + (maleNum + 1) + " Options", "Auto-Target: Speed", 0.5f, 
                    new ConfigDescription("How quickly the auto-targeting adjusts", new AcceptableValueRange<float>(0.1f, 2.0f)));
            }

            for (int femaleNum = 0; femaleNum < FemaleLimit; femaleNum++)
            {
                _femaleAutoTargetMode[femaleNum] = Config.Bind("Female " + (femaleNum + 1) + " Options", "Auto-Target Mode", "Off", 
                    new ConfigDescription("Auto-target mode: SD, Off, Vaginal, Anal, Oral", new AcceptableValueList<string>("SD", "Off", "Vaginal", "Anal", "Oral")));
                _femaleAutoTargetSensitivity[femaleNum] = Config.Bind("Female " + (femaleNum + 1) + " Options", "Auto-Target: Sensitivity", 1.0f, 
                    new ConfigDescription("How sensitive the auto-targeting system is", new AcceptableValueRange<float>(0.1f, 3.0f)));
                _femaleAutoTargetSpeed[femaleNum] = Config.Bind("Female " + (femaleNum + 1) + " Options", "Auto-Target: Speed", 0.5f, 
                    new ConfigDescription("How quickly the auto-targeting adjusts", new AcceptableValueRange<float>(0.1f, 2.0f)));
            }

            // 設定委託供BetterPenetrationController使用
            Studio_BetterPenetration.GetConfigAutoTarget = GetConfigAutoTarget;
            
            // 初始化Harmony和其他Studio功能
            InitializeStudioFeatures();
            
            UnityEngine.Debug.Log("HS2_Studio_BetterPenetration: Configuration loaded and delegate set");
            UnityEngine.Debug.Log($"HS2_Studio_BetterPenetration: GetConfigAutoTarget delegate is null: {Studio_BetterPenetration.GetConfigAutoTarget == null}");
        }


        internal static ControllerOptions.AutoTarget GetDefaultAutoTarget(int characterIndex, bool isMale)
        {
            if (characterIndex < 0)
                return ControllerOptions.AutoTarget.Off;

            string targetMode;
            if (isMale && characterIndex < MaleLimit)
            {
                targetMode = _danAutoTargetMode[characterIndex].Value;
            }
            else if (!isMale && characterIndex < FemaleLimit)
            {
                targetMode = _femaleAutoTargetMode[characterIndex].Value;
            }
            else
            {
                return ControllerOptions.AutoTarget.Off;
            }

            switch (targetMode)
            {
                case "SD":
                    return ControllerOptions.AutoTarget.None;
                case "Off":
                    return ControllerOptions.AutoTarget.Off;
                case "Vaginal":
                    return ControllerOptions.AutoTarget.Vaginal;
                case "Anal":
                    return ControllerOptions.AutoTarget.Anal;
                case "Oral":
                    return ControllerOptions.AutoTarget.Oral;
                default:
                    return ControllerOptions.AutoTarget.Off;
            }
        }

        // 簡化的靜態方法，使用預設索引0
        internal static ControllerOptions.AutoTarget GetConfigAutoTarget(bool isMale)
        {
            UnityEngine.Debug.Log($"BetterPenetration: GetConfigAutoTarget called with isMale={isMale}");
            
            // 直接從檔案讀取最新的配置值，避免 ConfigEntry 緩存問題
            string targetMode = ReadConfigValueFromFile(isMale);
            
            if (!string.IsNullOrEmpty(targetMode))
            {
                UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} cfg Auto-Target from file = '{targetMode}'");
                switch (targetMode)
                {
                    case "SD":
                        UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} returning SD (None)");
                        return ControllerOptions.AutoTarget.None;
                    case "Off":
                        UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} returning Off");
                        return ControllerOptions.AutoTarget.Off;
                    case "Vaginal":
                        UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} returning Vaginal");
                        return ControllerOptions.AutoTarget.Vaginal;
                    case "Anal":
                        UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} returning Anal");
                        return ControllerOptions.AutoTarget.Anal;
                    case "Oral":
                        UnityEngine.Debug.Log($"BetterPenetration: {(isMale ? "Male" : "Female")} returning Oral");
                        return ControllerOptions.AutoTarget.Oral;
                    default:
                        UnityEngine.Debug.LogWarning($"BetterPenetration: Unknown {(isMale ? "Male" : "Female")} target mode '{targetMode}', defaulting to Off");
                        return ControllerOptions.AutoTarget.Off;
                }
            }
            else
            {
                UnityEngine.Debug.LogWarning($"BetterPenetration: Failed to read {(isMale ? "Male" : "Female")} config from file, falling back to default Off");
                return ControllerOptions.AutoTarget.Off;
            }
        }
        
        // 直接從配置檔案讀取指定的配置值
        private static string ReadConfigValueFromFile(bool isMale)
        {
            try
            {
                var configPath = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "com.animal42069.hs2.studiobetterpenetration.cfg");
                
                if (!System.IO.File.Exists(configPath))
                {
                    UnityEngine.Debug.LogWarning($"HS2_Studio_BetterPenetration: Config file not found: {configPath}");
                    return null;
                }
                
                // 直接讀取檔案內容並解析
                var lines = System.IO.File.ReadAllLines(configPath);
                string targetSection = isMale ? "Male 1 Options" : "Female 1 Options";
                string targetKey = "Auto-Target Mode";
                
                bool inTargetSection = false;
                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();
                    
                    // 檢查是否進入目標區段
                    if (trimmedLine.Equals($"[{targetSection}]", System.StringComparison.OrdinalIgnoreCase))
                    {
                        inTargetSection = true;
                        continue;
                    }
                    
                    // 如果進入了其他區段，退出目標區段
                    if (inTargetSection && trimmedLine.StartsWith("[") && trimmedLine.EndsWith("]"))
                    {
                        inTargetSection = false;
                        continue;
                    }
                    
                    // 在目標區段中尋找目標鍵值
                    if (inTargetSection && trimmedLine.Contains(" = ") && !trimmedLine.StartsWith("#"))
                    {
                        var parts = trimmedLine.Split(new[] { " = " }, 2, System.StringSplitOptions.None);
                        if (parts.Length == 2 && parts[0].Trim().Equals(targetKey, System.StringComparison.OrdinalIgnoreCase))
                        {
                            return parts[1].Trim();
                        }
                    }
                }
                
                UnityEngine.Debug.LogWarning($"HS2_Studio_BetterPenetration: Could not find {targetKey} in section {targetSection}");
                return null;
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"HS2_Studio_BetterPenetration: Failed to read config file: {ex.Message}");
                return null;
            }
        }

        private void InitializeStudioFeatures()
        {
            UnityEngine.Debug.Log("HS2_Studio_BetterPenetration: Initializing Studio features");

            harmony = new Harmony("Studio_BetterPenetration");
            harmony.PatchAll(GetType());

            Chainloader.PluginInfos.TryGetValue("com.deathweasel.bepinex.uncensorselector", out PluginInfo pluginInfo);
            if (pluginInfo != null && pluginInfo.Instance != null)
            {
                Type nestedType = pluginInfo.Instance.GetType().GetNestedType("UncensorSelectorController", AccessTools.all);
                if (nestedType != null)
                {
                    MethodInfo methodInfo = AccessTools.Method(nestedType, "ReloadCharacterBody", null, null);
                    if (methodInfo != null)
                    {
                        harmony.Patch(methodInfo, prefix: new HarmonyMethod(GetType(), "BeforeCharacterReload"));
                        UnityEngine.Debug.Log("Studio_BetterPenetration: patched UncensorSelector::ReloadCharacterBody correctly");
                    }

                    methodInfo = AccessTools.Method(nestedType, "ReloadCharacterBalls", null, null);
                    if (methodInfo != null)
                    {
                        harmony.Patch(methodInfo, postfix: new HarmonyMethod(GetType(), "AfterTamaCharacterReload"));
                        UnityEngine.Debug.Log("Studio_BetterPenetration: patched UncensorSelectorController::ReloadCharacterBalls correctly");
                    }
                }
            }

            Chainloader.PluginInfos.TryGetValue("com.joan6694.illusionplugins.nodesconstraints", out pluginInfo);
            if (pluginInfo != null && pluginInfo.Instance != null)
            {
                nodeConstraintPlugin = pluginInfo.Instance;
                Type nodeConstraintType = nodeConstraintPlugin.GetType();
                if (nodeConstraintType != null)
                {
                    var methodInfo = AccessTools.GetDeclaredMethods(nodeConstraintType).Where(x => x.Name == "AddConstraint").OrderByDescending(x => x.GetParameters().Length).FirstOrDefault();
                    if (methodInfo != null)
                    {
                        harmony.Patch(methodInfo, postfix: new HarmonyMethod(GetType(), nameof(AfterAddConstraint)));
                        UnityEngine.Debug.Log("Studio_BetterPenetration: patched NodeConstraints::AddConstraint correctly");
                    }

                    methodInfo = AccessTools.Method(nodeConstraintType, "ApplyNodesConstraints", null, null);
                    if (methodInfo != null)
                    {
                        harmony.Patch(methodInfo, postfix: new HarmonyMethod(GetType(), nameof(AfterApplyNodesConstraints)));
                        UnityEngine.Debug.Log("Studio_BetterPenetration: patched NodeConstraints::ApplyNodesConstraints correctly");
                    }

                    methodInfo = AccessTools.Method(nodeConstraintType, "ApplyConstraints", null, null);
                    if (methodInfo != null)
                    {
                        harmony.Patch(methodInfo, postfix: new HarmonyMethod(GetType(), nameof(AfterApplyConstraints)));
                        UnityEngine.Debug.Log("Studio_BetterPenetration: patched NodeConstraints::ApplyConstraints correctly");
                    }
                }
            }

            RegisterStudioControls();
        }

        public static void RegisterStudioControls()
        {
            if (!StudioAPI.InsideStudio)
                return;

            UnityEngine.Debug.Log("HS2_Studio_BetterPenetration: Registering Studio controls");
            
            // Studio UI controls are already registered in Core_BetterPenetration/Studio_BetterPenetration.cs
            // via RegisterStudioControllerBasic(). No need to duplicate them here.
            
            UnityEngine.Debug.Log("HS2_Studio_BetterPenetration: Studio controls registration skipped (already handled by Core)");
        }

        internal static void BeforeCharacterReload()
        {
            foreach (var controller in BetterPenetrationController.controllers)
            { 
                if (controller == null)
                    continue;
                controller.ClearDanAgent();
            }
        }

        internal static void AfterTamaCharacterReload()
        {
            reloadConstraints = true;
        }

        internal static void AfterAddConstraint(bool enabled, Transform parentTransform, Transform childTransform,
            bool linkPosition, Vector3 positionOffset, bool linkRotation, Quaternion rotationOffset, bool linkScale,
            Vector3 scaleOffset, string alias)
        {
            // Implementation from Studio_BetterPenetration
        }

        internal static void AfterApplyConstraints()
        {
            if (!reloadConstraints)
                return;
            resetDelay = 60;
            reloadConstraints = false;
        }

        internal static void AfterApplyNodesConstraints()
        {
            if (!reloadConstraints)
                return;
            resetDelay = 60;
            reloadConstraints = false;
        }

        internal void Update()
        {
            if (nodeConstraintPlugin == null)
                return;

            if (resetDelay > 0 && --resetDelay <= 0)
                ReinitializeControllers();

            if (++updateCount < 60)
                return;

            updateCount = 0;

            foreach (var controller in BetterPenetrationController.controllers)
            {
                if (controller == null)
                    continue;
                controller.CheckAutoTarget(nodeConstraintPlugin);
            }           
        }

        internal static void ReinitializeControllers()
        {
            if (nodeConstraintPlugin == null)
                return;

            foreach (var controller in BetterPenetrationController.controllers)
            {
                if (controller == null)
                    continue;
                controller.InitializeDanAgent();
                controller.AddDanConstraints(nodeConstraintPlugin);
            }
        }
    }
}