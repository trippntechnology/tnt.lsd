using LandscapeSprinklerDesigner.Utils;
using TNT.Reactive;
using TNT.Services.Client;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace LandscapeSprinklerDesigner.Service;

public static class TntService
{
    private static MutableStateFlow<LicenseeInfoDto?>? _LicenseeInfoFlow = null;

    private static LicenseKey? LicenseKey => FileUtil.GetLicenseKey();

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
}
