using System.Reflection;
using Vernuko.Application.Common;

namespace Vernuko.Infrastructure;

/// <summary>
/// Data lives under %LOCALAPPDATA%\Vernuko (per Windows user, not roaming). Demo mode uses a separate folder so
/// demo data can never mix with real records. On iPhone/iPad the app passes its own folders (Library for data,
/// Documents for backups so they show in the Files app).
/// </summary>
public sealed class AppEnvironment : IAppEnvironment
{
    private readonly string? _backupDirectory;

    public AppEnvironment(string dataDirectory, bool isDemo, string? backupDirectory = null)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        IsDemo = isDemo;
        _backupDirectory = backupDirectory is null ? null : Path.GetFullPath(backupDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(SafetyDirectory);
        Directory.CreateDirectory(TempDirectory);
        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(AttachmentsDirectory);
    }

    public string AttachmentsDirectory => Path.Combine(DataDirectory, "attachments");

    public string DataDirectory { get; }

    public bool IsDemo { get; }

    public string DatabasePath => Path.Combine(DataDirectory, IsDemo ? "vernuko-demo.db" : "vernuko.db");

    public string SafetyDirectory => Path.Combine(DataDirectory, "safety");

    public string TempDirectory => Path.Combine(DataDirectory, "temp");

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public string DefaultBackupDirectory => _backupDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify) is { Length: > 0 } docs ? docs : DataDirectory,
        IsDemo ? "Vernuko Demo Yedekler" : "Vernuko Yedekler");

    /// <inheritdoc />
    public bool BackupFolderIsFixed { get; init; }

    public string AppVersion => typeof(AppEnvironment).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>The demo of Vernuko Stok or Vernuko Teknik Servis: its own folder next to Randevu's "Demo".</summary>
    public static AppEnvironment CreateDemo(string folderName)
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        return new AppEnvironment(Path.Combine(root, AppIdentity.DataFolderName, folderName), isDemo: true);
    }

    public static AppEnvironment CreateDefault(bool isDemo)
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        return new AppEnvironment(Path.Combine(root, AppIdentity.DataFolderName, isDemo ? "Demo" : "Data"), isDemo);
    }

    /// <summary>Removes temp leftovers of interrupted operations (may contain decrypted copies).</summary>
    public void CleanTemp()
    {
        foreach (var dir in Directory.EnumerateDirectories(TempDirectory))
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
