using System.IO;
using System.Text.Json;

namespace HealthGuardTester.Services;

/// <summary>실행 폴더의 appsettings.json 설정</summary>
public sealed class AppSettings
{
    public string ServerUrl { get; set; } = "http://localhost:8080";

    public int TimeoutSeconds { get; set; } = 10;

    public int DefaultDelaySeconds { get; set; } = 5;

    public int DefaultWorkSendCount { get; set; } = 10;

    /// <summary>딜레이에 임의로 더하는 시간의 최대 비율(%)</summary>
    public int DefaultMaxExtraDelayPercent { get; set; } = 30;

    /// <summary>가상 이동의 중심 (기본: 부산광역시청 부근)</summary>
    public double CenterLatitude { get; set; } = 35.1798;

    public double CenterLongitude { get; set; } = 129.0750;

    /// <summary>중심에서 벗어날 수 있는 최대 거리(m)</summary>
    public double RadiusMeters { get; set; } = 3000;

    /// <summary>에러 로그 폴더. 상대 경로는 실행 폴더 기준.</summary>
    public string LogDirectory { get; set; } = "logs";

    public static AppSettings Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        try
        {
            if (File.Exists(path))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));

                if (settings is not null)
                {
                    if (settings.TimeoutSeconds <= 0) settings.TimeoutSeconds = 10;
                    settings.ValidateLocation();
                    return settings;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 설정 파일을 읽지 못하면 기본값을 사용한다.
            ErrorLog.Write("설정", "appsettings.json 을 읽지 못해 기본값을 사용합니다.", ex);
        }

        return new AppSettings();
    }

    /// <summary>위치 설정이 범위를 벗어나면 기본값으로 되돌린다.</summary>
    private void ValidateLocation()
    {
        if (CenterLatitude is >= -80 and <= 80 &&
            CenterLongitude is >= -180 and <= 180 &&
            RadiusMeters is >= 10 and <= 50000)
        {
            return;
        }

        ErrorLog.Write("설정", "위치 설정(중심 좌표·반경)이 잘못되어 기본값을 사용합니다.");

        var defaults = new AppSettings();
        CenterLatitude = defaults.CenterLatitude;
        CenterLongitude = defaults.CenterLongitude;
        RadiusMeters = defaults.RadiusMeters;
    }
}
