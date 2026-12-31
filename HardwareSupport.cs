namespace Gyro2stick;

internal static class HardwareSupport
{
    public static string Name(string maker, string model)
    {
        if (!maker.Contains("GPD", StringComparison.OrdinalIgnoreCase)) return "Built-in";
        return model.ToUpperInvariant() switch
        {
            "G1618-04" => "GPD Win 4",
            "G1619-04" => "GPD Win Max 2",
            _ => "GPD built-in",
        };
    }

    public static bool SupportsPower(string cpu) => System.Text.RegularExpressions.Regex.IsMatch(cpu,
        @"Ryzen\s+\d\s+(PRO\s+)?(6\d{2}0(U|H|HS|HX)|7\d35(U|H|HS))\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static bool SupportsFan(string device, string cpu) =>
        device == "GPD Win 4" && cpu.Contains("6800U", StringComparison.OrdinalIgnoreCase);
}
