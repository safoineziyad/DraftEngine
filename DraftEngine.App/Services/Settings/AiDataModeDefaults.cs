using System.Globalization;
using DraftEngine.Core.Enums;

namespace DraftEngine.App.Services.Settings;

public static class AiDataModeDefaults
{
    public static AiDataMode ForCurrentWindowsRegion(bool useMoroccoDataProtectionDefaults = false) =>
        GetDefault(RegionInfo.CurrentRegion.TwoLetterISORegionName, useMoroccoDataProtectionDefaults);

    public static AiDataMode GetDefault(string? windowsRegionCode, bool useMoroccoDataProtectionDefaults = false) =>
        useMoroccoDataProtectionDefaults ||
        string.Equals(windowsRegionCode, "MA", StringComparison.OrdinalIgnoreCase)
            ? AiDataMode.Disabled
            : AiDataMode.CloudWithConsent;
}
