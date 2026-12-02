using System.Reflection;
using Vernuko.Application.Services;

namespace Vernuko.Desktop.Services;

/// <summary>
/// Values baked into the build by the release pipeline (assembly metadata), so a local setting cannot point the
/// app at another license server or make it trust another signing key.
/// </summary>
internal static class BuildSettings
{
    public static LicensingOptions Licensing() => LicensingOptions.FromBuild(Metadata("VernukoLicenseServerUrl"), Metadata("VernukoLicenseKeys"));

    /// <summary>"kid:base64|kid2:base64" → key id → SubjectPublicKeyInfo bytes. Malformed entries are skipped.</summary>
    public static IReadOnlyDictionary<string, byte[]> LicenseKeys() => LicensingOptions.FromBuild(null, Metadata("VernukoLicenseKeys")).PublicKeys;

    private static string? Metadata(string key) =>
        typeof(BuildSettings).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}
