using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Backups;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Services;
using Vernuko.Presentation;

namespace Vernuko.Mobile;

public sealed record SelfCheckStep(string Name, bool Ok, long Milliseconds, string? Error);

public sealed record SelfCheckReport(bool Ok, string Device, IReadOnlyList<SelfCheckStep> Steps)
{
    /// <summary>Source-generated (the trimmed iOS build has no reflection-based JSON).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, SelfCheckJson.Default.SelfCheckReport);
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SelfCheckReport))]
internal sealed partial class SelfCheckJson : JsonSerializerContext;

/// <summary>
/// Runs on the device (iOS simulator in CI: launch with --self-check) the chain that depends on the platform:
/// database and migrations, password hashing, the Keychain, encryption, the App Store library (StoreKit), writing a
/// backup to the Files folder and restoring it into a second, empty installation with the recovery key. Leaves
/// nothing behind.
/// </summary>
public static class MobileSelfCheck
{
    public const string ReportFileName = "vernuko-self-check.json";

    public static async Task<SelfCheckReport> RunAsync(IMobilePlatform platform, CancellationToken ct = default)
    {
        var steps = new List<SelfCheckStep>();
        // A technical check that writes records: it runs without the subscription the real app needs.
        var first = new MobileStartOptions(DataFolder: "SelfCheckA") { AppTrialDays = 1 };
        var second = new MobileStartOptions(DataFolder: "SelfCheckB") { AppTrialDays = 1 };
        Clean(platform, first);
        Clean(platform, second);
        MobileHost? a = null;
        MobileHost? b = null;
        string? recoveryKey = null;
        string? backupPath = null;
        const string Password = "Oz-Denetim-2026!";

        async Task<bool> Step(string name, Func<Task> work)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                await work();
                steps.Add(new SelfCheckStep(name, true, watch.ElapsedMilliseconds, null));
                return true;
            }
            catch (Exception ex)
            {
                steps.Add(new SelfCheckStep(name, false, watch.ElapsedMilliseconds, $"{ex.GetType().Name}: {ex.Message}"));
                return false;
            }
        }

        try
        {
            var ok = await Step("Şifreleme (AES-GCM)", () =>
            {
                if (!AesGcm.IsSupported)
                {
                    throw new PlatformNotSupportedException("AesGcm is not supported.");
                }

                return Task.CompletedTask;
            });
            ok = ok && await Step("Anahtar saklama (Keychain)", () =>
            {
                var protector = platform.CreateSecretProtector(Path.Combine(platform.DataRoot, "SelfCheckKey"));
                var secret = RandomNumberGenerator.GetBytes(48);
                var back = protector.Unprotect(protector.Protect(secret));
                return back.AsSpan().SequenceEqual(secret) ? Task.CompletedTask : throw new InvalidOperationException("Round trip differs.");
            });
            ok = ok && await Step("App Store bağlantısı (StoreKit)", async () =>
            {
                // The store's native side answers: can this device buy, what does the App Store say about a
                // subscription (nothing on a simulator without an Apple Account), and a product request that comes
                // back, with or without products. Where there is no store (tests on a computer) nothing is asked.
                if (platform.Store is { } store)
                {
                    _ = store.CanPurchase;
                    _ = await store.GetSubscriptionAsync(Store.AppStoreProducts.Randevu, ct);
                    _ = await store.LoadProductsAsync([Store.AppStoreProducts.Randevu], ct);
                }
            });
            ok = ok && await Step("Veritabanı açılışı (SQLite, EF Core)", async () =>
            {
                a = await MobileHost.StartAsync(platform, first, ct);
                if (a.Root.Screen is not SetupWizardViewModel)
                {
                    throw new InvalidOperationException("A new installation must start with the setup wizard.");
                }
            });
            ok = ok && await Step("Kurulum sihirbazı (yönetici, yedek anahtarı)", async () =>
            {
                var wizard = (SetupWizardViewModel)a!.Root.Screen!;
                wizard.SelectProfileCommand.Execute(wizard.Profiles.First(p => p.Profile.Mode == BusinessMode.Randevu));
                wizard.BusinessName = "Öz Denetim";
                wizard.AdminDisplayName = "Öz Denetim";
                wizard.AdminUsername = "ozdenetim";
                wizard.AdminPassword = Password;
                wizard.AdminPasswordConfirm = Password;
                wizard.EnableBackup = true;
                await wizard.FinishCommand.ExecuteAsync(null);
                recoveryKey = wizard.RecoveryKey ?? throw new InvalidOperationException(wizard.ErrorMessage ?? "No recovery key.");
                wizard.RecoveryKeyWrittenDown = true;
                await wizard.StartUsingCommand.ExecuteAsync(null);
                await a.Root.LastScreenChange;
                if (a.Root.Shell is null)
                {
                    throw new InvalidOperationException(wizard.ErrorMessage ?? "Not signed in after setup.");
                }
            });
            ok = ok && await Step("Kayıt yazma (müşteri)", async () =>
            {
                var created = await a!.Services.GetRequiredService<CustomerService>().CreateAsync(new Customers.CustomerDetails("Deneme", "Müşteri", "0532 000 00 00"), allowDuplicates: true, ct);
                if (created.IsFailure)
                {
                    throw new InvalidOperationException(created.Error.Message);
                }
            });
            ok = ok && await Step("Şifreli yedek (Dosyalar klasörüne)", async () =>
            {
                var run = await a!.Services.GetRequiredService<IBackupService>().CreateBackupAsync(BackupTrigger.Manual, ct);
                if (run.IsFailure)
                {
                    throw new InvalidOperationException(run.Error.Message);
                }

                var status = await a.Services.GetRequiredService<IBackupService>().GetStatusAsync(ct);
                backupPath = Path.Combine(status.Folder, run.Value.FileName);
                if (!File.Exists(backupPath))
                {
                    var seen = Directory.Exists(status.Folder) ? string.Join(", ", Directory.EnumerateFiles(status.Folder, "*", SearchOption.AllDirectories)) : "(no folder)";
                    throw new FileNotFoundException($"Backup file missing in {status.Folder}: {seen}", backupPath);
                }
            });
            ok = ok && await Step("Yedeği yeni kuruluma geri yükleme", async () =>
            {
                await a!.DisposeAsync();
                a = null;
                b = await MobileHost.StartAsync(platform, second, ct);
                var restored = await b.Services.GetRequiredService<IBackupService>().RestoreIntoNewInstallationAsync(backupPath!, recoveryKey!, ct);
                if (restored.IsFailure)
                {
                    throw new InvalidOperationException(restored.Error.Message);
                }
            });
            _ = ok && await Step("Geri yüklenen kayıtlarla giriş", async () =>
            {
                var login = await b!.Services.GetRequiredService<IAuthService>().LoginAsync("ozdenetim", Password, ct);
                if (login.IsFailure)
                {
                    throw new InvalidOperationException(login.Error.Message);
                }

                var found = await b.Services.GetRequiredService<CustomerService>().SearchAsync("Deneme", ct: ct);
                if (found.IsFailure || found.Value.Count != 1)
                {
                    throw new InvalidOperationException("The restored customer was not found.");
                }
            });
        }
        finally
        {
            if (a is not null)
            {
                await a.DisposeAsync();
            }

            if (b is not null)
            {
                await b.DisposeAsync();
            }

            Clean(platform, first);
            Clean(platform, second);
        }

        return new SelfCheckReport(steps.Count > 0 && steps.All(s => s.Ok) && steps.Count == 9, platform.DeviceWord, steps);
    }

    private static void Clean(IMobilePlatform platform, MobileStartOptions options)
    {
        var env = MobileHost.CreateEnvironment(platform, options);
        foreach (var dir in new[] { env.DataDirectory, env.DefaultBackupDirectory })
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, recursive: true);
                }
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
