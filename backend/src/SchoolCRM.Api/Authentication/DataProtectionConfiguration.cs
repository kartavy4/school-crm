using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;

namespace SchoolCRM.Api.Authentication;

public static class DataProtectionConfiguration
{
    public static IServiceCollection AddSchoolCrmDataProtection(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var development = environment.IsDevelopment();
        var configuredKeysPath = configuration["DataProtection:KeysPath"];
        if (!development && string.IsNullOrWhiteSpace(configuredKeysPath))
        {
            throw new InvalidOperationException("Настройте постоянный DataProtection:KeysPath вне каталога приложения.");
        }

        var keysPath = ResolveKeysPath(configuredKeysPath, environment, development);
        var certificatePath = configuration["DataProtection:CertificatePath"];
        if (!development && string.IsNullOrWhiteSpace(certificatePath))
        {
            throw new InvalidOperationException("Настройте DataProtection:CertificatePath для шифрования ключей в production.");
        }

        var keysDirectory = PrepareKeysDirectory(keysPath);
        if (!development)
        {
            RequireEncryptedExistingKeys(keysDirectory);
        }

        var dataProtection = services.AddDataProtection()
            .SetApplicationName("SchoolCRM")
            .PersistKeysToFileSystem(keysDirectory);

        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            dataProtection.ProtectKeysWithCertificate(LoadCertificate(
                certificatePath,
                configuration["DataProtection:CertificatePasswordFile"]));
        }

        return services;
    }

    private static string ResolveKeysPath(string? configuredPath, IHostEnvironment environment, bool development)
    {
        try
        {
            var path = string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(environment.ContentRootPath, ".local", "data-protection")
                : configuredPath;

            if (!development && !Path.IsPathFullyQualified(path))
            {
                throw new InvalidOperationException("DataProtection:KeysPath должен быть абсолютным путём вне каталога приложения.");
            }

            var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, environment.ContentRootPath));
            var contentRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(environment.ContentRootPath));
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            if (fullPath == Path.GetPathRoot(fullPath)
                || (!development && (fullPath.Equals(contentRoot, comparison)
                    || fullPath.StartsWith(contentRoot + Path.DirectorySeparatorChar, comparison))))
            {
                throw new InvalidOperationException("DataProtection:KeysPath должен указывать на отдельный постоянный каталог вне приложения.");
            }

            return fullPath;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new InvalidOperationException("Некорректный DataProtection:KeysPath.");
        }
    }

    private static DirectoryInfo PrepareKeysDirectory(string keysPath)
    {
        try
        {
            var directory = new DirectoryInfo(keysPath);
            if (directory.LinkTarget is not null)
            {
                throw new InvalidOperationException("Каталог ключей Data Protection не должен быть символической ссылкой.");
            }

            if (OperatingSystem.IsWindows())
            {
                directory.Create();
            }
            else
            {
                const UnixFileMode privateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
                Directory.CreateDirectory(keysPath, privateDirectory);
                File.SetUnixFileMode(keysPath, privateDirectory);
            }

            return directory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException("Не удалось подготовить защищённый постоянный каталог ключей Data Protection.");
        }
    }

    private static X509Certificate2 LoadCertificate(string certificatePath, string? passwordFile)
    {
        try
        {
            var password = string.IsNullOrWhiteSpace(passwordFile)
                ? null
                : File.ReadAllText(passwordFile).TrimEnd('\r', '\n');
            // macOS imports PFX keys into a temporary keychain and does not support EphemeralKeySet.
            var storageFlags = OperatingSystem.IsMacOS()
                ? X509KeyStorageFlags.DefaultKeySet
                : X509KeyStorageFlags.EphemeralKeySet;
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                certificatePath, password, storageFlags);

            using var privateKey = certificate.GetRSAPrivateKey();
            if (privateKey is null || privateKey.KeySize < 2048)
            {
                certificate.Dispose();
                throw new InvalidOperationException("Сертификат Data Protection должен содержать закрытый RSA-ключ размером не менее 2048 бит.");
            }

            return certificate;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or CryptographicException or ArgumentException or PlatformNotSupportedException)
        {
            throw new InvalidOperationException("Не удалось загрузить сертификат Data Protection. Проверьте сертификат, файл пароля и права доступа.");
        }
    }

    private static void RequireEncryptedExistingKeys(DirectoryInfo keysDirectory)
    {
        try
        {
            foreach (var keyFile in keysDirectory.EnumerateFiles("key-*.xml"))
            {
                using var stream = keyFile.OpenRead();
                using var reader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = 1_048_576,
                });
                var document = XDocument.Load(reader);
                if (!document.Descendants().Any(element => element.Name.LocalName == "encryptedSecret")
                    || document.Descendants().Any(element => element.Name.LocalName == "masterKey"))
                {
                    throw new InvalidOperationException("Production требует зашифрованные ключи Data Protection. Используйте отдельный защищённый каталог, не каталог Development.");
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
        {
            throw new InvalidOperationException("Не удалось безопасно проверить существующие ключи Data Protection.");
        }
    }
}
