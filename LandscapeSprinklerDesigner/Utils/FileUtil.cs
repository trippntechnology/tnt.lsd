using System.Text.Json;
using TNT.Commons;
using TNT.Cryptography;
using TNT.Services.Client;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace LandscapeSprinklerDesigner.Utils;

internal static class FileUtil
{
  private static readonly Lock _fileLock = new();
  private static readonly string LICENSE_KEY_FILE = Path.Combine(AppContext.BaseDirectory, "License.key");
  private static readonly string LICENSE_FILE = Path.Combine(AppContext.BaseDirectory, "License.txt");

  private static readonly CipherAttributes? CipherAttrs =
    JsonSerializer.Deserialize<CipherAttributes>(Resource.cipher_attributes);

  private static readonly SymmetricCipher? Cipher =
    CipherAttrs?.Let(attrs => new SymmetricCipher(attrs));

  public static LicenseKey DecryptLicenseKey(string encryptedLicenseKey)
  {
    if (CipherAttrs == null)
      throw new InvalidOperationException("Cipher attributes are not configured.");

    return LicenseKeyHelper.Decrypt(encryptedLicenseKey, CipherAttrs);
  }

  public static LicenseKey? GetLicenseKey()
  {
    lock (_fileLock)
    {
      if (!File.Exists(LICENSE_KEY_FILE)) return null;

      try
      {
        return DecryptLicenseKey(File.ReadAllText(LICENSE_KEY_FILE));
      }
      catch
      {
        return null;
      }
    }
  }

  public static void SaveLicenseKey(string encryptedLicenseKey)
  {
    lock (_fileLock)
    {
      File.WriteAllText(LICENSE_KEY_FILE, encryptedLicenseKey.Trim());
    }
  }

  public static LicenseeInfoDto? GetLicenseeInfo()
  {
    lock (_fileLock)
    {
      if (!File.Exists(LICENSE_FILE) || Cipher == null) return null;

      try
      {
        using var stream = new FileStream(LICENSE_FILE, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        var licenseJson = reader.ReadToEnd();
        return Cipher.Decrypt<LicenseeInfoDto>(licenseJson);
      }
      catch
      {
        return null;
      }
    }
  }

  public static void SaveLicenseInfo(LicenseeInfoDto licenseInfo)
  {
    if (Cipher == null) return;
    lock (_fileLock)
    {
      File.WriteAllText(LICENSE_FILE, Cipher.Encrypt(licenseInfo));
    }
  }

  public static bool IsLicenseValid(LicenseeInfoDto? licenseeInfo) =>
    licenseeInfo != null && DateTimeOffset.UtcNow < licenseeInfo.ValidUntil;

  public static bool HasValidLicense() => IsLicenseValid(GetLicenseeInfo());
}
