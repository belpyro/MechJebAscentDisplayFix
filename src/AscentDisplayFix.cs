using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

[assembly: KSPAssembly("MechJebAscentDisplayFix", 1, 0)]
[assembly: KSPAssemblyDependency("HarmonyKSP", 1, 0)]

namespace MechJebAscentDisplayFix
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class AscentDisplayFix : MonoBehaviour
    {
        private const string Id = "belpyro.mechjeb.ascent-display";
        private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static Type phaseLabel;
        private static MethodInfo wrap;
        private static FieldInfo phaseLines, phaseCount, core, autopilot;
        private static PropertyInfo vesselState, met, solution;
        private static MethodInfo vgo;

        private void Start()
        {
            var harmony = new Harmony(Id);
            try
            {
                var ui = FindAssembly("MechJeb2.UI");
                var mj = FindAssembly("MechJeb2");
                var lib = FindAssembly("MechJebLib");
                var view = ui.GetType("MuMech.UI.AscentView", true);
                var window = ui.GetType("KodeKit.KodeWindow", true);
                var uiObject = ui.GetType("KodeUI.UIObject", true);
                var uiText = ui.GetType("KodeUI.UIText", true);
                var menu = mj.GetType("MuMech.MechJebModuleAscentMenu", true);
                phaseLabel = view.GetNestedTypes(BindingFlags.NonPublic).Single(t =>
                    t.GetMethods(Instance).Any(m => m.Name.StartsWith("<BuildGuidanceDetails>", StringComparison.Ordinal) &&
                        m.ReturnType == typeof(string) && m.GetMethodBody() != null) &&
                    t.GetField("k", Instance)?.FieldType == typeof(int));
                wrap = RequiredMethod(window, "Wrap", uiText);
                var bound = RequiredMethod(window, "BoundLabel", uiObject, typeof(Func<string>), typeof(bool));
                var update = RequiredMethod(menu, "UpdatePhaseLines");
                phaseLines = RequiredField(menu, "PhaseLines");
                phaseCount = RequiredField(menu, "PhaseLineCount");
                core = RequiredField(mj.GetType("MuMech.ComputerModule", true), "Core");
                autopilot = RequiredField(core.FieldType, "PSGAutopilot");
                solution = autopilot.FieldType.GetProperty("Solution", Instance)
                    ?? throw new MissingMemberException("PSGAutopilot.Solution");
                vesselState = mj.GetType("MuMech.ComputerModule", true).GetProperty("VesselState", Instance)
                    ?? throw new MissingMemberException("ComputerModule.VesselState");
                met = vesselState.PropertyType.GetProperty("MET", Instance)
                    ?? throw new MissingMemberException("VesselState.MET");
                vgo = RequiredMethod(lib.GetType("MechJebLib.PSG.Solution", true), "Vgo", typeof(double));
                harmony.Patch(bound, postfix: new HarmonyMethod(typeof(AscentDisplayFix), nameof(WrapPhaseLine)));
                harmony.Patch(update, postfix: new HarmonyMethod(typeof(AscentDisplayFix), nameof(AppendRemainingDeltaV)));
                Debug.Log("[MechJebAscentDisplayFix] PSG phase text wrapping and remaining delta-v enabled.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchAll(Id);
                Debug.LogWarning("[MechJebAscentDisplayFix] MechJeb UI layout unavailable: " + ex.Message);
            }
            Destroy(this);
        }

        private static void WrapPhaseLine(object __instance, Func<string> __1, object __result)
        {
            if (__result != null && __1?.Target?.GetType() == phaseLabel)
                wrap.Invoke(__instance, new[] { __result });
        }

        private static void AppendRemainingDeltaV(object __instance)
        {
            var lines = (string[])phaseLines.GetValue(__instance);
            var count = (int)phaseCount.GetValue(__instance);
            if (count < 1 || count > lines.Length)
                return;
            var currentCore = core.GetValue(__instance);
            if (currentCore == null) return;
            var currentAutopilot = autopilot.GetValue(currentCore);
            if (currentAutopilot == null) return;
            var currentSolution = solution.GetValue(currentAutopilot);
            if (currentSolution == null) return;
            var time = met.GetValue(vesselState.GetValue(__instance));
            var remaining = (double)vgo.Invoke(currentSolution, new[] { time });
            if (!double.IsNaN(remaining) && !double.IsInfinity(remaining))
                lines[count - 1] += "\nΔv remaining: " + Math.Max(0, remaining).ToString("F1", CultureInfo.InvariantCulture) + " m/s";
        }

        private static Assembly FindAssembly(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == name);

        private static MethodInfo RequiredMethod(Type type, string name, params Type[] parameters) =>
            type.GetMethod(name, Instance, null, parameters, null) ?? throw new MissingMethodException(type.FullName, name);

        private static FieldInfo RequiredField(Type type, string name) =>
            type.GetField(name, Instance) ?? throw new MissingFieldException(type.FullName, name);
    }
}
