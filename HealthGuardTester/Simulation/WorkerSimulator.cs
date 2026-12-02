using HealthGuardTester.Models;
using HealthGuardTester.Services;

namespace HealthGuardTester.Simulation;

/// <summary>
/// 근로자 한 명의 동작을 전용 스레드에서 실행한다.
/// 로그인 → 건강정보 전송 → 근무 시작 → 주기 전송(중간에 휴식 1~2회) → 근무 종료 → 로그아웃
/// </summary>
public sealed class WorkerSimulator
{
    private const int MaxConsecutiveHealthFailures = 3;

    private readonly MobileApiClient _api;
    private readonly SimulationOptions _options;
    private readonly Action<SimulationUpdate> _report;

    private string _status = "대기";
    private int _doneSteps;
    private int _totalSteps;
    private int _healthFailures;
    private readonly WalkTracker _walker;
    private bool _walking;               // 근무 중(휴식 제외)일 때만 이동한다.
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private TimeSpan _lastSync;          // 마지막으로 이동을 계산한 시각
    private TimeSpan _lastElapsed;       // 직전 계산에 쓴 경과 시간
    private double _lastMoved;           // 직전 계산에서 이동한 거리(m)
    private GeoPoint? _lastPosition;

    /// <param name="report">근로자 스레드에서 호출되므로 UI 갱신은 받는 쪽에서 전환해야 한다.</param>
    public WorkerSimulator(MobileApiClient api, SimulationOptions options, Action<SimulationUpdate> report)
    {
        _api = api;
        _options = options;
        _report = report;
        _walker = new WalkTracker(options.Area, Random.Shared);
    }

    /// <summary>새 스레드를 시작한다. 반환한 Task 는 스레드의 작업이 끝나면 완료된다.</summary>
    public Task<SimulationOutcome> Start(CancellationToken stopToken)
    {
        var completion = new TaskCompletionSource<SimulationOutcome>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(Run(stopToken));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = $"worker-{_options.WorkerIdx}"
        };

        thread.Start();
        return completion.Task;
    }

    private SimulationOutcome Run(CancellationToken stopToken)
    {
        var outcome = SimulationOutcome.Completed;
        string? token = null;
        var shiftOpen = false; // 이 실행에서 시작한 근무가 서버에 남아 있을 수 있는지 여부

        try
        {
            stopToken.ThrowIfCancellationRequested();

            var steps = ScenarioPlanner.Create(_options.WorkSendCount, Random.Shared);
            _totalSteps = steps.Count;

            Report("로그인 중", $"로그인 시도 (스레드 {Environment.CurrentManagedThreadId})");
            token = _api.Login(_options.LoginId, _options.Password);
            Report("로그인", "로그인 성공");

            PrepareWorkStatus(token);

            foreach (var step in steps)
            {
                // 대기하는 동안의 상태(근무 중이면 이동)를 다음 동작 전에 반영한다.
                Wait(stopToken, NextDelay());
                SyncWalk();

                switch (step)
                {
                    case ScenarioStep.SendHealth:
                        SendHealth(token, shiftOpen);
                        break;

                    case ScenarioStep.StartWork:
                        // 응답을 받지 못해도 서버에는 저장됐을 수 있으므로 먼저 표시한다.
                        shiftOpen = true;
                        try
                        {
                            SendWorkEvent(token, "START", "근무 중", "근무 시작");
                            _walking = true;
                        }
                        catch (ApiException ex) when (ex.StatusCode is >= 400 and < 500)
                        {
                            shiftOpen = false; // 서버가 거절했으므로 시작되지 않았다.
                            throw;
                        }
                        break;

                    case ScenarioStep.StartRest:
                        SendWorkEvent(token, "REST", "휴식 중", "휴식 시작");
                        _walking = false;
                        break;

                    case ScenarioStep.EndRest:
                        SendWorkEvent(token, "RESUME", "근무 중", "휴식 종료");
                        _walking = true;
                        break;

                    case ScenarioStep.EndWork:
                        SendWorkEvent(token, "END", "근무 종료", "근무 종료");
                        _walking = false;
                        shiftOpen = false;
                        break;
                }

                _doneSteps++;
                Report(_status, null);
            }
        }
        catch (OperationCanceledException)
        {
            outcome = SimulationOutcome.Stopped;
            Report("중지 중", "중지 요청을 받았습니다.");
        }
        catch (Exception ex)
        {
            outcome = SimulationOutcome.Failed;
            Report("오류", ex.Message, ex);
        }

        // 중지하거나 오류가 나도 근무를 끝내고 로그아웃한다.
        if (token is not null)
        {
            if (shiftOpen && !TryEndOpenShift(token))
            {
                outcome = SimulationOutcome.Failed;
            }

            TryLogout(token);
        }

        var finalStatus = outcome switch
        {
            SimulationOutcome.Completed => "완료",
            SimulationOutcome.Stopped => "중지됨",
            _ => "실패"
        };

        // 실패 원인은 앞에서 이미 에러로 알렸으므로 마지막 상태는 일반 로그로 남긴다.
        Report(finalStatus, finalStatus);
        return outcome;
    }

    /// <summary>배정 여부를 확인하고, 이전에 끝내지 않은 근무가 있으면 설정에 따라 종료한다.</summary>
    private void PrepareWorkStatus(string token)
    {
        var work = _api.GetWorkStatus(token);

        // 배정이 여러 개면 끝나지 않은 근무도 여러 건일 수 있다.
        for (var attempt = 0; work.Phase != "READY" && attempt < 5; attempt++)
        {
            if (!_options.EndLeftoverWork)
            {
                throw new ApiException($"이미 진행 중인 근무가 있습니다. (상태: {work.Phase})");
            }

            Wait(CancellationToken.None, TimeSpan.FromSeconds(1));
            _api.SendWorkEvent(token, "END");
            Report("로그인", $"남아 있던 근무를 종료했습니다. (이전 상태: {work.Phase})");

            // 서버는 근무 종료 이후에 측정한 값만 다음 근무 시작에 인정한다.
            Wait(CancellationToken.None, TimeSpan.FromSeconds(1));
            work = _api.GetWorkStatus(token);
        }

        if (work.Phase != "READY")
        {
            throw new ApiException($"진행 중인 근무를 종료하지 못했습니다. (상태: {work.Phase})");
        }

        if (work.HasAllocation == false)
        {
            throw new ApiException("근로자에게 배정된 일자리가 없어 근무를 시작할 수 없습니다.");
        }
    }

    private void SendHealth(string token, bool working)
    {
        var random = Random.Shared;

        var position = _walker.ReadPosition();

        // 정상 범위의 가상 측정값
        var measurement = new MeasurementRequest(
            Bpm: random.Next(65, 91),
            SkinTemperature: random.Next(360, 370) / 10m,
            Spo2: random.Next(96, 100),
            FallDetected: false,
            SampleId: $"sim-{_options.WorkerIdx}-{Guid.NewGuid():N}",
            MeasuredAt: DateTimeOffset.UtcNow,
            Latitude: position.Latitude,
            Longitude: position.Longitude);

        try
        {
            var result = _api.SendMeasurement(token, measurement);
            _healthFailures = 0;
            _lastPosition = position;

            Report(
                working ? _status : "측정 전송",
                $"건강정보 전송: 심박 {measurement.Bpm}, 체온 {measurement.SkinTemperature:0.0}, " +
                $"산소포화도 {measurement.Spo2}, " +
                $"위치 {position.Latitude:F6}, {position.Longitude:F6} " +
                $"(이전 전송 후 {_lastElapsed.TotalSeconds:0.0}초, 이동 {_lastMoved:0.0}m) → {result.Status ?? "-"}");
        }
        // 근무 중의 일시적인 실패는 다음 주기에 새 값으로 다시 시도한다.
        catch (ApiException ex) when (working && ex.StatusCode != 401)
        {
            if (++_healthFailures >= MaxConsecutiveHealthFailures) throw;

            Report(_status, $"건강정보 전송 실패 ({_healthFailures}회 연속): {ex.Message}", ex);
        }
    }

    private void SendWorkEvent(string token, string eventName, string status, string description)
    {
        _api.SendWorkEvent(token, eventName);
        Report(status, description);
    }

    private bool TryEndOpenShift(string token)
    {
        try
        {
            var phase = _api.GetWorkStatus(token).Phase;

            if (phase == "READY") return true;

            if (phase == "RESTING")
            {
                _api.SendWorkEvent(token, "RESUME");
                Report("중지 중", "휴식 종료");
            }

            _api.SendWorkEvent(token, "END");
            Report("중지 중", "근무 종료");
            return true;
        }
        catch (Exception ex)
        {
            Report("오류", $"근무 종료 처리 실패. 서버의 근무 상태를 확인해 주세요: {ex.Message}", ex);
            return false;
        }
    }

    private void TryLogout(string token)
    {
        try
        {
            _api.Logout(token);
            Report(_status, "로그아웃");
        }
        catch (Exception ex)
        {
            Report(_status, $"로그아웃 실패: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 마지막 계산 이후 실제로 흐른 시간(대기 + 서버 호출 시간)만큼 이동한다.
    /// 상태(근무 중/휴식)가 바뀌기 전에 호출하므로 그 시간 동안의 상태가 그대로 반영된다.
    /// </summary>
    private void SyncWalk()
    {
        var now = _clock.Elapsed;
        _lastElapsed = now - _lastSync;
        _lastSync = now;
        _lastMoved = _walker.Advance(_lastElapsed, _walking);
    }

    /// <summary>설정한 딜레이에 0~최대 비율의 임의 시간을 더한다. 호출할 때마다 달라진다.</summary>
    private TimeSpan NextDelay() =>
        _options.Delay * (1 + Random.Shared.NextDouble() * _options.MaxExtraDelayPercent / 100.0);

    /// <summary>이 스레드를 지정 시간 동안 멈춘다. 중지 요청이 오면 바로 깨어난다.</summary>
    private static void Wait(CancellationToken stopToken, TimeSpan duration)
    {
        if (!stopToken.CanBeCanceled)
        {
            Thread.Sleep(duration);
            return;
        }

        if (stopToken.WaitHandle.WaitOne(duration))
        {
            throw new OperationCanceledException(stopToken);
        }
    }

    /// <param name="message">null 이면 로그 없이 상태와 진행률만 갱신한다.</param>
    /// <param name="error">있으면 에러로 표시하고 로그 파일에 저장한다.</param>
    private void Report(string status, string? message, Exception? error = null)
    {
        _status = status;
        _report(new SimulationUpdate(
            status, message ?? string.Empty, _doneSteps, _totalSteps, error is not null, error,
            _lastPosition));
    }
}
