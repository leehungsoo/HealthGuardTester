namespace HealthGuardTester.Simulation;

public enum ScenarioStep
{
    SendHealth,
    StartWork,
    StartRest,
    EndRest,
    EndWork
}

/// <summary>로그인 이후에 실행할 순서를 만든다.</summary>
public static class ScenarioPlanner
{
    /// <summary>휴식 2회를 서로 다른 위치에 넣을 수 있는 최소 전송 횟수</summary>
    public const int MinWorkSendCount = 3;

    /// <param name="workSendCount">근무 상태에서 건강정보를 보내는 횟수 (휴식 중 전송은 별도)</param>
    public static IReadOnlyList<ScenarioStep> Create(int workSendCount, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(workSendCount, MinWorkSendCount);

        // 휴식 1~2회. n번째 근무 전송 뒤에 시작하며, 근무 시작 직후나 종료 직전에는 넣지 않는다.
        var restCount = random.Next(1, 3);
        var restAfter = new HashSet<int>();

        while (restAfter.Count < restCount)
        {
            restAfter.Add(random.Next(1, workSendCount));
        }

        // 서버는 근무 시작 전에 저장된 건강 측정값이 있어야 시작을 허용한다.
        var steps = new List<ScenarioStep> { ScenarioStep.SendHealth, ScenarioStep.StartWork };

        for (var sent = 1; sent <= workSendCount; sent++)
        {
            steps.Add(ScenarioStep.SendHealth);

            if (!restAfter.Contains(sent)) continue;

            steps.Add(ScenarioStep.StartRest);

            var restSendCount = random.Next(1, 4); // 휴식 중 전송 1~3회

            for (var i = 0; i < restSendCount; i++)
            {
                steps.Add(ScenarioStep.SendHealth);
            }

            steps.Add(ScenarioStep.EndRest);
        }

        steps.Add(ScenarioStep.EndWork);
        return steps;
    }
}
