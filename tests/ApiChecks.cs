using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class ApiChecks
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Main(string[] arguments)
    {
        var directory = arguments[0];
        var ui = Assembly.LoadFrom(Path.Combine(directory, "MechJeb2.UI.dll"));
        var plugin = Assembly.LoadFrom(Path.Combine(directory, "MechJeb2.dll"));
        var library = Assembly.LoadFrom(Path.Combine(directory, "MechJebLib.dll"));
        var view = ui.GetType("MuMech.UI.AscentView", true);
        var window = ui.GetType("KodeKit.KodeWindow", true);
        var uiText = ui.GetType("KodeUI.UIText", true);
        var uiObject = ui.GetType("KodeUI.UIObject", true);
        Require(view.GetNestedTypes(BindingFlags.NonPublic).Count(type =>
            type.GetField("k", Members)?.FieldType == typeof(int) &&
            type.GetMethods(Members).Any(method => method.Name.StartsWith("<BuildGuidanceDetails>", StringComparison.Ordinal) &&
                method.ReturnType == typeof(string) && method.GetMethodBody() != null)) == 1,
            "The supported MechJeb phase label callback must be unambiguous.");
        Require(window.GetMethod("Wrap", Members, null, new[] { uiText }, null) != null,
            "MechJeb must expose phase label wrapping.");
        Require(window.GetMethod("BoundLabel", Members, null, new[] { uiObject, typeof(Func<string>), typeof(bool) }, null) != null,
            "MechJeb must expose the expected bound label signature.");
        var menu = plugin.GetType("MuMech.MechJebModuleAscentMenu", true);
        Require(menu.GetMethod("UpdatePhaseLines", Members, null, Type.EmptyTypes, null) != null &&
            menu.GetField("PhaseLines", Members)?.FieldType == typeof(string[]) &&
            menu.GetField("PhaseLineCount", Members)?.FieldType == typeof(int),
            "MechJeb must expose phase text and count.");
        var computer = plugin.GetType("MuMech.ComputerModule", true);
        var core = computer.GetField("Core", Members);
        var autopilot = core?.FieldType.GetField("PSGAutopilot", Members);
        Require(autopilot?.FieldType.GetProperty("Solution", Members) != null,
            "MechJeb must expose the current guidance solution.");
        Require(computer.GetProperty("VesselState", Members)?.PropertyType.GetProperty("MET", Members) != null,
            "MechJeb must expose mission elapsed time.");
        Require(library.GetType("MechJebLib.PSG.Solution", true).GetMethod("Vgo", Members, null,
            new[] { typeof(double) }, null)?.ReturnType == typeof(double),
            "MechJeb must expose remaining velocity as a function of time.");
        CheckRemainingDeltaV(directory);
        Console.WriteLine("Passed MechJeb reflection API metadata checks. No Harmony patch or Unity lifecycle method was executed.");
    }

    private static void CheckRemainingDeltaV(string directory)
    {
        var patch = Assembly.LoadFrom(Path.Combine(directory, "MechJebAscentDisplayFix.dll"))
            .GetType("MechJebAscentDisplayFix.AscentDisplayFix", true);
        const BindingFlags staticMembers = BindingFlags.Static | BindingFlags.NonPublic;
        Action<string, object> bind = (name, value) => patch.GetField(name, staticMembers).SetValue(null, value);
        bind("phaseLines", typeof(FakeMenu).GetField("PhaseLines"));
        bind("phaseCount", typeof(FakeMenu).GetField("PhaseLineCount"));
        bind("core", typeof(FakeMenu).GetField("Core"));
        bind("autopilot", typeof(FakeCore).GetField("PSGAutopilot"));
        bind("solution", typeof(FakeAutopilot).GetProperty("Solution"));
        bind("vesselState", typeof(FakeMenu).GetProperty("VesselState"));
        bind("met", typeof(FakeState).GetProperty("MET"));
        bind("vgo", typeof(FakeSolution).GetMethod("Vgo"));
        var append = patch.GetMethod("AppendRemainingDeltaV", staticMembers);
        Action<FakeMenu> update = menu => append.Invoke(null, new object[] { menu });
        var normal = new FakeMenu();
        update(normal);
        Require(normal.PhaseLines[1].EndsWith("90.0 m/s", StringComparison.Ordinal),
            "Remaining delta-v is appended without relying on an English orbit label.");
        var negative = new FakeMenu();
        negative.Core.PSGAutopilot.Solution.Remaining = 0;
        update(negative);
        Require(negative.PhaseLines[1].EndsWith("0.0 m/s", StringComparison.Ordinal),
            "Negative remaining velocity must be clamped to zero.");
        var unknown = new FakeMenu();
        unknown.Core.PSGAutopilot.Solution.Remaining = double.NaN;
        update(unknown);
        Require(unknown.PhaseLines[1] == "Terminal target", "Non-finite remaining velocity must not be displayed.");
        var unavailable = new FakeMenu();
        unavailable.Core.PSGAutopilot.Solution = null;
        update(unavailable);
        Require(unavailable.PhaseLines[1] == "Terminal target", "A missing guidance solution must be ignored.");
        var empty = new FakeMenu { PhaseLineCount = 0 };
        update(empty);
        Require(empty.PhaseLines[1] == "Terminal target", "An empty phase list must not be modified.");
        Console.WriteLine("Passed remaining delta-v formatting, unknown-state and label-independence regressions using plain managed fixtures.");
    }

    private sealed class FakeMenu
    {
        public string[] PhaseLines = { "Phase", "Terminal target" };
        public int PhaseLineCount = 2;
        public FakeCore Core = new FakeCore();
        public FakeState VesselState { get; } = new FakeState();
    }

    private sealed class FakeCore
    {
        public FakeAutopilot PSGAutopilot = new FakeAutopilot();
    }

    private sealed class FakeAutopilot
    {
        public FakeSolution Solution { get; set; } = new FakeSolution();
    }

    private sealed class FakeSolution
    {
        public double Remaining { get; set; } = 100;
        public double Vgo(double time) => Remaining - time;
    }

    private sealed class FakeState
    {
        public double MET => 10;
    }
}
