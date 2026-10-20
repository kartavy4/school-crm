using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SchoolCRM.Api.Authentication;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class DataProtectionConfigurationTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "schoolcrm-keys-test-" + Guid.NewGuid().ToString("N"));

    public DataProtectionConfigurationTests() => Directory.CreateDirectory(directory);

    [Fact]
    public void ProductionRejectsMissingPersistenceOrEncryptionConfiguration()
    {
        var environment = CreateEnvironment(Environments.Production);
        var missingPath = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSchoolCrmDataProtection(CreateConfiguration(), environment));
        Assert.Contains("KeysPath", missingPath.Message);

        var missingCertificate = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSchoolCrmDataProtection(CreateConfiguration(("DataProtection:KeysPath", KeysPath)), environment));
        Assert.Contains("CertificatePath", missingCertificate.Message);
        Assert.False(Directory.Exists(KeysPath));
    }

    [Theory]
    [InlineData("relative-keys")]
    [InlineData("inside-application")]
    public void ProductionRejectsUnsafeKeyLocations(string location)
    {
        var environment = CreateEnvironment(Environments.Production);
        var keysPath = location == "inside-application"
            ? Path.Combine(environment.ContentRootPath, "keys")
            : location;

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSchoolCrmDataProtection(CreateConfiguration(("DataProtection:KeysPath", keysPath)), environment));
    }

    [Fact]
    public void DevelopmentPersistsKeysInPrivateLocalDirectory()
    {
        var environment = CreateEnvironment(Environments.Development);
        using var services = BuildProvider(CreateConfiguration(), environment);
        var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector("configuration-test");
        var protectedText = protector.Protect("fictional test data");
        var keysPath = Path.Combine(environment.ContentRootPath, ".local", "data-protection");

        Assert.Single(Directory.GetFiles(keysPath, "*.xml"));
        Assert.Equal("fictional test data", protector.Unprotect(protectedText));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(keysPath));
        }
    }

    [Fact]
    public void EncryptedProductionKeysRemainUsableAfterProviderRecreation()
    {
        var environment = CreateEnvironment(Environments.Production);
        var certificatePath = Path.Combine(directory, "protection.pfx");
        var passwordPath = Path.Combine(directory, "certificate-password");
        var password = Guid.NewGuid().ToString("N");
        using (var rsa = RSA.Create(2048))
        {
            var request = new CertificateRequest("CN=SchoolCRM fictional integration test", rsa,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(7));
            File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, password));
        }
        File.WriteAllText(passwordPath, password + "\n");
        var configuration = CreateConfiguration(
            ("DataProtection:KeysPath", KeysPath),
            ("DataProtection:CertificatePath", certificatePath),
            ("DataProtection:CertificatePasswordFile", passwordPath));

        string protectedText;
        using (var originalServices = BuildProvider(configuration, environment))
        {
            protectedText = originalServices.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("configuration-test").Protect("fictional test data");
        }

        var xml = File.ReadAllText(Assert.Single(Directory.GetFiles(KeysPath, "*.xml")));
        Assert.Contains("EncryptedData", xml);
        Assert.DoesNotContain("<masterKey", xml);
        using var recreatedServices = BuildProvider(configuration, environment);
        Assert.Equal("fictional test data", recreatedServices.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("configuration-test").Unprotect(protectedText));
    }

    [Fact]
    public void CertificateFailureDoesNotRevealPrivateFileDetails()
    {
        var privatePath = Path.Combine(directory, Guid.NewGuid().ToString("N"));
        var configuration = CreateConfiguration(
            ("DataProtection:KeysPath", KeysPath),
            ("DataProtection:CertificatePath", privatePath));
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSchoolCrmDataProtection(configuration, CreateEnvironment(Environments.Production)));

        Assert.DoesNotContain(privatePath, exception.ToString());
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void ProductionRejectsReusedDevelopmentKeys()
    {
        var configuration = CreateConfiguration(("DataProtection:KeysPath", KeysPath));
        using (var developmentServices = BuildProvider(configuration, CreateEnvironment(Environments.Development)))
        {
            developmentServices.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("configuration-test").Protect("fictional test data");
        }
        Assert.Single(Directory.GetFiles(KeysPath, "key-*.xml"));

        var productionConfiguration = CreateConfiguration(
            ("DataProtection:KeysPath", KeysPath),
            ("DataProtection:CertificatePath", Path.Combine(directory, "production-certificate.pfx")));
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSchoolCrmDataProtection(productionConfiguration, CreateEnvironment(Environments.Production)));

        Assert.Contains("зашифрованные ключи", exception.Message);
        Assert.DoesNotContain(KeysPath, exception.ToString());
    }

    [Fact]
    public void SymbolicLinkKeyDirectoryIsRejected()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var target = Path.Combine(directory, "target");
        Directory.CreateDirectory(target);
        Directory.CreateSymbolicLink(KeysPath, target);

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddSchoolCrmDataProtection(
            CreateConfiguration(("DataProtection:KeysPath", KeysPath)), CreateEnvironment(Environments.Development)));
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private string KeysPath => Path.Combine(directory, "keys");

    private TestEnvironment CreateEnvironment(string name)
    {
        var contentRoot = Path.Combine(directory, "application");
        Directory.CreateDirectory(contentRoot);
        return new TestEnvironment { EnvironmentName = name, ContentRootPath = contentRoot };
    }

    private static IConfiguration CreateConfiguration(params (string Key, string Value)[] entries) =>
        new ConfigurationBuilder().AddInMemoryCollection(entries.Select(entry =>
            new KeyValuePair<string, string?>(entry.Key, entry.Value))).Build();

    private static ServiceProvider BuildProvider(IConfiguration configuration, IHostEnvironment environment) =>
        new ServiceCollection().AddLogging().AddSchoolCrmDataProtection(configuration, environment).BuildServiceProvider();

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = "SchoolCRM.Api";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
