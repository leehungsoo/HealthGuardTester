namespace HealthGuardTester.Models;

/// <summary>POST /api/test/workers 응답 항목 (서버의 TestWorkerDtos.WorkerResponse)</summary>
public sealed record TestWorker(
    int Idx,
    string? WorkerId,
    string? Password,
    string? Name,
    string? Gender,
    string? Birth,
    string? Phone,
    string? Address,
    string? Memo,
    string? TypeCode,
    string? TypeName,
    int? AllocationIdx,
    string? JobTitle,
    string? WorkLocation,
    string? AllocationStart,
    string? AllocationEnd);
