using LandscapeSprinklerDesigner.Utils;
using System.Diagnostics;
using TNT.Reactive;
using TNT.Services.Client;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace LandscapeSprinklerDesigner.Service;

public static class TntService
{
    private static readonly Lock _authLock = new();
    private static AuthenticatedClient? _AuthClient = null;
    private static DateTime _authExpiresAtUtc = DateTime.MinValue;
    private static Guid _authAppId = Guid.Empty;
    private static string _authServiceUrl = string.Empty;

    private static MutableStateFlow<LicenseeInfoDto?>? _LicenseeInfoFlow = null;

    private static LicenseKey? LicenseKey => FileUtil.GetLicenseKey();

    public static void ResetAuthClient()
    {
        lock (_authLock)
        {
            _AuthClient = null;
            _authExpiresAtUtc = DateTime.MinValue;
            _authAppId = Guid.Empty;
            _authServiceUrl = string.Empty;
        }
    }

    private static AuthenticatedClient? GetAuthenticatedClient(LicenseKey licenseKey)
    {
        lock (_authLock)
        {
            var now = DateTime.UtcNow;
            if (_AuthClient != null &&
                now < _authExpiresAtUtc &&
                _authAppId == licenseKey.ApplicationId &&
                string.Equals(_authServiceUrl, licenseKey.ServiceUrl, StringComparison.OrdinalIgnoreCase))
            {
                return _AuthClient;
            }

            if (!Uri.TryCreate(licenseKey.ServiceUrl, UriKind.Absolute, out var baseUri))
            {
                return null;
            }

            var client = new Client(baseUri);
            var jwtResponse = client.Authorize(licenseKey.ApplicationId, licenseKey.ApplicationSecret);
            if (!jwtResponse.IsSuccess || jwtResponse.Data == null)
            {
                return null;
            }

            _AuthClient = new AuthenticatedClient(baseUri, jwtResponse.Data);
            _authExpiresAtUtc = now.AddSeconds(45);
            _authAppId = licenseKey.ApplicationId;
            _authServiceUrl = licenseKey.ServiceUrl;
            return _AuthClient;
        }
    }

    public static DtoResponse<LicenseeInfoDto>? GetLicenseInfoResponse(LicenseKey? licenseKey = null)
    {
        var key = licenseKey ?? LicenseKey;
        if (key == null) return null;

        try
        {
            return LicenseKeyHelper.GetLicenseeInfo(key);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    public static DtoResponse<LicenseeInfoDto>? RegisterLicenseResponse(LicenseKey? licenseKey = null)
    {
        var key = licenseKey ?? LicenseKey;
        if (key == null) return null;

        try
        {
            return LicenseKeyHelper.RegisterLicense(key);
        }
        catch (Exception ex)
        {
            return new DtoResponse<LicenseeInfoDto>(ex);
        }
    }

    public static void PublishLicenseeInfo(LicenseeInfoDto? licenseeInfo)
    {
        if (_LicenseeInfoFlow != null)
        {
            _LicenseeInfoFlow.value = licenseeInfo;
        }
    }

    public static Flow<LicenseeInfoDto?> GetLicenseeInfoFlow()
    {
        var cachedInfo = FileUtil.GetLicenseeInfo();
        _LicenseeInfoFlow ??= new MutableStateFlow<LicenseeInfoDto?>(cachedInfo);
        _LicenseeInfoFlow.value = cachedInfo;

        Task.Run(() =>
        {
            var licenseInfoResponse = GetLicenseInfoResponse();
            if (licenseInfoResponse != null && licenseInfoResponse.IsSuccess && licenseInfoResponse.Data != null)
            {
                FileUtil.SaveLicenseInfo(licenseInfoResponse.Data);
                _LicenseeInfoFlow.value = licenseInfoResponse.Data;
            }
        });

        return _LicenseeInfoFlow;
    }

    public static void TrackApplicationStart()
    {
        TrackAnalytic("ApplicationStart", new Dictionary<string, string>
        {
            ["os"] = "Windows",
            ["osVersion"] = Environment.OSVersion.VersionString
        });
    }

    public static void TrackFeatureUsed(string featureName, string category, Dictionary<string, string>? additionalMetadata = null)
    {
        var metadata = new Dictionary<string, string>
        {
            ["featureName"] = featureName,
            ["category"] = category
        };

        if (additionalMetadata != null)
        {
            foreach (var kvp in additionalMetadata)
            {
                metadata[kvp.Key] = kvp.Value;
            }
        }

        TrackAnalytic("FeatureUsed", metadata);
    }

    private static void TrackAnalytic(string eventType, Dictionary<string, string> metadata)
    {
        Task.Run(() =>
        {
            try
            {
                var licenseKey = LicenseKey;
                if (licenseKey == null) return;

                metadata["appVersion"] = Global.getVersion();

                var dto = new AnalyticDto(eventType, licenseKey.ApplicationId, licenseKey.LicenseeId)
                {
                    Metadata = metadata
                };

                var authClient = GetAuthenticatedClient(licenseKey);
                if (authClient == null)
                {
                    new AnalyticQueue(licenseKey.ApplicationId).Enqueue(dto);
                    return;
                }

                var response = authClient.AddAnalytic(dto);
                if (!response.IsSuccess)
                {
                    Debug.WriteLine($"Failed to log analytic '{eventType}': {response.Message}");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error logging analytic '{eventType}': {ex.Message}");
            }
        });
    }
}
