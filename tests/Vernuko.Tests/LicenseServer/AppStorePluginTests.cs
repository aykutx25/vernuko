using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Vernuko.Application.Services;
using Vernuko.Licensing;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.LicenseServer;

/// <summary>
/// iPhone/iPad purchases end to end: the client sends an App Store transaction id, the WordPress plugin checks it
/// with (a stand-in for) Apple's App Store Server API — signed like Apple, token checked — and answers with the same
/// signed document the desktop verifies. Skipped where PHP (openssl + pdo_sqlite) is not installed.
/// </summary>
public class AppStorePluginTests
{
    private const string Device = "0123456789abcdef0123456789abcdef";
    private const string Bundle = "com.vernuko.app";

    private sealed class FakeApple : IAsyncDisposable
    {
        private readonly Process _process;

        private FakeApple(Process process, string folder, Uri baseUri, string keyFile)
        {
            _process = process;
            Folder = folder;
            BaseUri = baseUri;
            KeyFile = keyFile;
        }

        public string Folder { get; }

        public Uri BaseUri { get; }

        public string KeyFile { get; }

        public static async Task<FakeApple> StartAsync()
        {
            var folder = Directory.CreateTempSubdirectory("vernuko-apple-").FullName;
            Directory.CreateDirectory(Path.Combine(folder, "production"));
            Directory.CreateDirectory(Path.Combine(folder, "sandbox"));
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var keyFile = Path.Combine(folder, "AuthKey_TEST.p8");
            await File.WriteAllTextAsync(keyFile, key.ExportPkcs8PrivateKeyPem());

            var script = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "wordpress", "vernuko-license", "tests", "fake-apple-server.php"));
            var port = PhpPluginServer.FreePort();
            var psi = new ProcessStartInfo(PhpPluginServer.Php!, $"-S 127.0.0.1:{port} \"{script}\"") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            psi.Environment["VK_FAKE_APPLE_DIR"] = folder;
            psi.Environment["VK_FAKE_APPLE_KEY"] = keyFile;
            var process = Process.Start(psi)!;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            var apple = new FakeApple(process, folder, new Uri($"http://127.0.0.1:{port}"), keyFile);
            using var http = new HttpClient();
            for (var i = 0; i < 50; i++)
            {
                try
                {
                    using var r = await http.GetAsync(apple.BaseUri);
                    if (r.IsSuccessStatusCode && File.Exists(Path.Combine(folder, "root.pem")))
                    {
                        return apple;
                    }
                }
                catch (HttpRequestException)
                {
                }

                await Task.Delay(100);
            }

            throw new InvalidOperationException("Fake Apple server did not start.");
        }

        public Dictionary<string, string> PluginEnvironment() => new()
        {
            ["VK_APPSTORE_ISSUER_ID"] = "57246542-96fe-1a63-e053-0824d011072a",
            ["VK_APPSTORE_KEY_ID"] = "TESTKEY123",
            ["VK_APPSTORE_PRIVATE_KEY"] = KeyFile,
            ["VK_APPSTORE_BUNDLE_ID"] = Bundle,
            ["VK_APPSTORE_API_BASE"] = BaseUri.AbsoluteUri.TrimEnd('/'),
            ["VK_APPSTORE_ROOT_CA"] = Path.Combine(Folder, "root.pem"),
        };

        /// <summary>A transaction as Apple would return it (production).</summary>
        public Task AddAsync(string id, string original, string productId, DateTimeOffset expires, string bundle = Bundle) =>
            File.WriteAllTextAsync(Path.Combine(Folder, "production", id + ".json"), JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["transactionId"] = id,
                ["originalTransactionId"] = original,
                ["bundleId"] = bundle,
                ["productId"] = productId,
                ["type"] = "Auto-Renewable Subscription",
                ["purchaseDate"] = expires.AddDays(-365).ToUnixTimeMilliseconds(),
                ["expiresDate"] = expires.ToUnixTimeMilliseconds(),
            }));

        public ValueTask DisposeAsync()
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            _process.Dispose();
            try
            {
                Directory.Delete(Folder, true);
            }
            catch (IOException)
            {
            }

            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task An_app_store_subscription_becomes_the_signed_license_renews_and_stays_with_its_program()
    {
        Assert.SkipWhen(PhpPluginServer.Php is null, "PHP (openssl + pdo_sqlite) yüklü değil");
        var time = new ManualTimeProvider(TestApp.DefaultNow);
        await using var apple = await FakeApple.StartAsync();
        await using var php = await PhpPluginServer.StartAsync(time.GetUtcNow(), apple.PluginEnvironment());
        var options = new LicensingOptions { PublicKeys = new Dictionary<string, byte[]> { ["test-php"] = php.PublicKey }, ServerUrl = php.BaseUri };
        await using var app = await TestApp.CreateAsync(time: time, device: new TestDevice(Device), licensing: options);
        await app.SetupBeautyAsync();
        var online = app.Get<LicenseOnlineService>();

        // First year bought in the app (Vernuko Randevu).
        var firstEnd = TestApp.DefaultNow.AddDays(365);
        await apple.AddAsync("2000000111", "2000000111", "vernuko.randevu.yillik", firstEnd);
        var bought = await online.ActivateAppStoreAsync("2000000111");
        Assert.True(bought.IsSuccess, bought.IsFailure ? bought.Error.ToString() : null);
        Assert.Equal(LicenseState.Active, bought.Value.State);
        var doc = (await app.Get<LicenseService>().GetDocumentAsync())!;
        Assert.Equal(Device, doc.DeviceHash);
        Assert.Equal(Seconds(firstEnd.UtcDateTime.AddDays(7)), Seconds(doc.ValidUntilUtc)); // Apple's end + the usual 7 offline days

        // Sent again (the app restarted before finishing the purchase): the same license.
        Assert.True((await online.ActivateAppStoreAsync("2000000111")).IsSuccess);
        Assert.Equal(doc.LicenseId, (await app.Get<LicenseService>().GetDocumentAsync())!.LicenseId);

        // The yearly renewal: a new transaction of the same subscription extends the same license.
        var secondEnd = firstEnd.AddDays(365);
        await apple.AddAsync("2000000222", "2000000111", "vernuko.randevu.yillik", secondEnd);
        Assert.True((await online.ActivateAppStoreAsync("2000000222")).IsSuccess);
        var renewed = (await app.Get<LicenseService>().GetDocumentAsync())!;
        Assert.Equal(doc.LicenseId, renewed.LicenseId);
        Assert.Equal(Seconds(secondEnd.UtcDateTime.AddDays(7)), Seconds(renewed.ValidUntilUtc));

        // A Vernuko Stok purchase does not license Vernuko Randevu.
        await apple.AddAsync("2000000333", "2000000333", "vernuko.stok.yillik", firstEnd);
        var wrong = await online.ActivateAppStoreAsync("2000000333");
        Assert.Equal("license.wrong_product", wrong.Error.Code);
        Assert.Contains("Vernuko Stok", wrong.Error.Message, StringComparison.Ordinal);

        // Another app's purchase, an unknown transaction and a malformed id are refused.
        await apple.AddAsync("2000000444", "2000000444", "vernuko.randevu.yillik", firstEnd, bundle: "com.example.other");
        Assert.Equal("appstore.bundle", (await online.ActivateAppStoreAsync("2000000444")).Error.Code);
        Assert.Equal("appstore.not_found", (await online.ActivateAppStoreAsync("2000000999")).Error.Code);
        Assert.Equal("license.appstore_transaction", (await online.ActivateAppStoreAsync("2000/../x")).Error.Code);
    }

    private static string Seconds(DateTime utc) => utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}
