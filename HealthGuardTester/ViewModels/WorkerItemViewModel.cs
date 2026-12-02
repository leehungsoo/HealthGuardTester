using System.Globalization;
using HealthGuardTester.Models;

namespace HealthGuardTester.ViewModels;

/// <summary>근로자 목록의 한 행</summary>
public sealed class WorkerItemViewModel : ViewModelBase
{
    private bool _isSelected;
    private string _delayText;
    private string _status = "대기";
    private string _progress = string.Empty;
    private string _position = string.Empty;

    public WorkerItemViewModel(TestWorker worker, string delayText)
    {
        Worker = worker;
        _delayText = delayText;
    }

    public TestWorker Worker { get; }

    public int Idx => Worker.Idx;

    public string LoginId => Worker.WorkerId ?? string.Empty;

    public string Name => Worker.Name ?? string.Empty;

    /// <summary>M/F(또는 1/2) 를 남/여 로 표시한다. 알 수 없는 값은 그대로 보여준다.</summary>
    public string Gender => (Worker.Gender?.Trim().ToUpperInvariant()) switch
    {
        "M" or "MALE" or "1" or "남" => "남",
        "F" or "FEMALE" or "2" or "여" => "여",
        _ => Worker.Gender ?? string.Empty
    };

    public string Phone => Worker.Phone ?? string.Empty;

    /// <summary>DB 의 yyyyMMdd 를 yyyy-MM-dd 로 표시한다. 형식이 다르면 원래 값을 보여준다.</summary>
    public string BirthDate => DateTime.TryParseExact(
        Worker.Birth, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        : Worker.Birth ?? string.Empty;

    /// <summary>오늘 기준 만 나이. 생년월일을 해석할 수 없으면 빈 값이다.</summary>
    public string Age
    {
        get
        {
            if (!DateTime.TryParseExact(Worker.Birth, "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var birth))
            {
                return string.Empty;
            }

            var today = DateTime.Today;
            var age = today.Year - birth.Year;
            if (birth.Date > today.AddYears(-age)) age--;

            return age < 0 ? string.Empty : $"{age}세";
        }
    }

    /// <summary>모바일 로그인에 사용한다. 화면에는 표시하지 않는다.</summary>
    public string Password => Worker.Password ?? string.Empty;

    /// <summary>오늘 유효한 작업 배정이 있는지 여부</summary>
    public bool IsAssigned => Worker.AllocationIdx is not null;

    public string JobTitle => IsAssigned ? Worker.JobTitle ?? "-" : "미배정";

    public string WorkLocation => Worker.WorkLocation ?? string.Empty;

    public string AllocationPeriod => IsAssigned
        ? $"{Worker.AllocationStart ?? ""} ~ {Worker.AllocationEnd ?? ""}"
        : string.Empty;

    /// <summary>배정이 없는 근로자는 선택할 수 없다.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value && IsAssigned);
    }

    /// <summary>동작 사이의 대기 시간(초). 시작할 때 검사한다.</summary>
    public string DelayText
    {
        get => _delayText;
        set => SetProperty(ref _delayText, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    /// <summary>마지막으로 전송한 위치 (위도, 경도)</summary>
    public string Position
    {
        get => _position;
        set => SetProperty(ref _position, value);
    }

    public string Progress
    {
        get => _progress;
        set => SetProperty(ref _progress, value);
    }
}
