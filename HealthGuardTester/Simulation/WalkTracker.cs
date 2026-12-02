namespace HealthGuardTester.Simulation;

/// <summary>이동 범위: 중심 좌표와 반경(m)</summary>
public sealed record WalkArea(double CenterLatitude, double CenterLongitude, double RadiusMeters);

public readonly record struct GeoPoint(double Latitude, double Longitude);

/// <summary>
/// 근로자 한 명의 가상 이동. 범위 안의 임의 위치에서 시작해 방향과 속도를 조금씩 바꾸며 걷고,
/// 가끔 멈춰 선다. 도로나 지형은 고려하지 않는다.
/// 한 스레드에서만 사용한다.
/// </summary>
public sealed class WalkTracker
{
    private const double MaxTickSeconds = 5;      // 긴 대기는 나눠서 계산해야 경로가 자연스럽다.
    private const double MinSpeed = 0.3;          // m/s
    private const double MaxSpeed = 1.3;
    private const double GpsNoiseSigma = 0.5;     // 위도·경도 방향 각각의 GPS 오차 표준편차(m)
    private const double GpsNoiseLimit = 1.5;     // 오차 한계(m)
    private const double EdgeMargin = 3;          // GPS 오차를 더해도 반경을 넘지 않는 여유(m)
    private const double PauseChancePerSecond = 0.01;

    private readonly WalkArea _area;
    private readonly Random _random;
    private readonly double _limit;

    // 중심에서 동쪽·북쪽으로 떨어진 거리(m)
    private double _east;
    private double _north;
    private double _heading;                      // 라디안, 0 = 북쪽
    private double _speed;
    private double _pauseSeconds;

    public WalkTracker(WalkArea area, Random random)
    {
        _area = area;
        _random = random;
        // 지도마다 거리 계산 방식(구·타원체)이 달라 생기는 차이(약 0.5%)와 GPS 오차를 미리 뺀다.
        _limit = Math.Max(area.RadiusMeters * 0.995 - EdgeMargin, 1);

        // 원 안에 고르게 퍼지도록 반지름에는 제곱근을 사용한다.
        var distance = Math.Sqrt(random.NextDouble()) * _limit;
        var angle = random.NextDouble() * 2 * Math.PI;
        _east = distance * Math.Sin(angle);
        _north = distance * Math.Cos(angle);

        _heading = random.NextDouble() * 2 * Math.PI;
        _speed = Between(0.7, 1.1);
    }

    /// <summary>
    /// 지난 시간만큼 이동한다(이동 거리 = 속도 × 경과 시간). walking 이 false(근무 전·휴식)이면 움직이지 않는다.
    /// 실제로 이동한 거리(m)를 반환한다.
    /// </summary>
    public double Advance(TimeSpan duration, bool walking)
    {
        if (!walking) return 0;

        var moved = 0.0;
        var remaining = duration.TotalSeconds;

        while (remaining > 0)
        {
            var seconds = Math.Min(remaining, MaxTickSeconds);
            remaining -= seconds;

            if (_pauseSeconds > 0)
            {
                _pauseSeconds -= seconds;
                continue;
            }

            if (_random.NextDouble() < PauseChancePerSecond * seconds)
            {
                _pauseSeconds = Between(5, 20);
                continue;
            }

            // 변화량을 시간의 제곱근에 비례시켜 딜레이 길이에 덜 좌우되게 한다.
            var scale = Math.Sqrt(seconds);
            _heading += NextGaussian() * 0.15 * scale;
            _speed = Math.Clamp(_speed + NextGaussian() * 0.04 * scale, MinSpeed, MaxSpeed);

            moved += Move(_speed * seconds);
        }

        return moved;
    }

    /// <summary>GPS 오차를 포함한 현재 위치</summary>
    public GeoPoint ReadPosition()
    {
        var east = _east + GpsNoise();
        var north = _north + GpsNoise();

        // 중심 위도에서의 1도당 거리(m)
        var latitudeRadians = _area.CenterLatitude * Math.PI / 180;
        var metersPerLatitude = 111132.92 - 559.82 * Math.Cos(2 * latitudeRadians);
        var metersPerLongitude =
            111412.84 * Math.Cos(latitudeRadians) - 93.5 * Math.Cos(3 * latitudeRadians);

        return new GeoPoint(
            Math.Round(_area.CenterLatitude + north / metersPerLatitude, 6),
            Math.Round(_area.CenterLongitude + east / metersPerLongitude, 6));
    }

    private double Move(double meters)
    {
        var startEast = _east;
        var startNorth = _north;
        var east = _east + meters * Math.Sin(_heading);
        var north = _north + meters * Math.Cos(_heading);

        if (Length(east, north) > _limit)
        {
            // 경계에 닿으면 중심 쪽(±45도)으로 방향을 돌린다.
            _heading = Math.Atan2(-_east, -_north) + Between(-Math.PI / 4, Math.PI / 4);
            east = _east + meters * Math.Sin(_heading);
            north = _north + meters * Math.Cos(_heading);

            // 반경이 아주 작아 여전히 벗어나면 경계 위에 둔다.
            var length = Length(east, north);

            if (length > _limit)
            {
                east *= _limit / length;
                north *= _limit / length;
            }
        }

        _east = east;
        _north = north;
        return Length(east - startEast, north - startNorth);
    }

    private double GpsNoise() =>
        Math.Clamp(NextGaussian() * GpsNoiseSigma, -GpsNoiseLimit, GpsNoiseLimit);

    private static double Length(double east, double north) => Math.Sqrt(east * east + north * north);

    private double Between(double min, double max) => min + _random.NextDouble() * (max - min);

    /// <summary>평균 0, 표준편차 1 인 난수 (Box-Muller)</summary>
    private double NextGaussian() =>
        Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) *
        Math.Cos(2 * Math.PI * _random.NextDouble());
}
