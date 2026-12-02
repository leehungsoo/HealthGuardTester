# 헬스가드 테스트 프로그램 (C# WPF)

API 서버(health-guard-server)에 관리자 계정으로 로그인한 뒤, 선택한 근로자들의 근무를 동시에 시뮬레이션합니다.

## 준비 (Visual Studio Code)

- Windows (WPF 는 Windows 에서만 빌드·실행됩니다)
- .NET 10 SDK : `winget install Microsoft.DotNet.SDK.10`
- VS Code 확장 : C# Dev Kit (`ms-dotnettools.csdevkit`)
- 외부 NuGet 패키지는 사용하지 않습니다.

SDK 설치 후 VS Code 를 다시 시작하고 `dotnet --list-sdks` 에 10.x 가 있는지 확인합니다.

## 실행

1. API 서버 폴더(health-guard-server)에서 별도 터미널로 서버를 실행합니다. DB 접속 환경 변수가 필요합니다.

   PowerShell (VS Code 기본 터미널)

       $env:DB_USERNAME = "사용자"
       $env:DB_PASSWORD = "비밀번호"
       .\gradlew.bat bootRun

   명령 프롬프트(cmd)

       set DB_USERNAME=사용자
       set DB_PASSWORD=비밀번호
       gradlew.bat bootRun

2. VS Code 에서 이 폴더(`HealthGuardTester.sln` 이 있는 폴더)를 열고 F5 (디버깅) 를 누릅니다.
   디버깅 없이 실행하려면 터미널에서:

       dotnet run --project HealthGuardTester

3. 서버 주소(기본 `http://localhost:8080`), 아이디, 비밀번호를 입력합니다.

기본 서버 주소, 제한 시간, 근로자 딜레이·전송 횟수 기본값은 `HealthGuardTester/appsettings.json` 에서 바꿉니다.

VS Code 에는 XAML 디자이너(미리보기)가 없으므로 화면은 XAML 을 편집한 뒤 실행해서 확인합니다.

4. 배포

터미널에서:
       dotnet build -c Release

`HealthGuardTester\bin\Release\net10.0-windows` 위치에 배포용 실행파일이 생성 됩니다.

## 로그인 API

`POST /api/admin/login`

    요청  { "id": "...", "pwd": "..." }
    성공  { "result": "ok",   "admin": { "id": 1, "loginId": "...", "name": "...", ... } }
    실패  { "result": "none", "admin": null }

- ADMIN 테이블의 `STATUS = 1` 계정만 로그인됩니다.
- 서버에는 `/admin/login` 도 있지만 STATUS 를 확인하지 않고 권한 정보가 없어 사용하지 않습니다.
- 서버가 토큰이나 세션을 발급하지 않으므로, 로그인 상태는 프로그램 안에서만 유지됩니다.

## 근로자 시뮬레이션

1. 로그인하면 `POST /api/test/workers` 로 근로자 전체 정보를 가져옵니다.
   서버에 테스트 전용 API 를 추가하고 `test-tools` 프로필로 실행해야 합니다 (서버의 `docs/TEST_TOOL_API.md`).
2. 실행할 근로자를 선택합니다 (표 머리글의 "전체 선택").
   배정 기간에 오늘이 포함된 근로자만 선택할 수 있습니다.
3. 딜레이(초)를 행마다 입력하거나 "전체 적용" 합니다.
4. "시작" 을 누르면 근로자마다 전용 스레드가 만들어집니다.

### 근로자 한 명의 순서

각 단계 앞에서 딜레이만큼 기다립니다. 따라서 딜레이가 건강정보 전송 주기입니다.
여기에 "랜덤 추가 딜레이 최대(%)" 안의 임의 시간을 매번 더합니다.
예: 딜레이 10초, 최대 30% → 매번 10~13초 사이.

    로그인 → 근무 상태 확인 → 건강정보 전송(시작 전 1회) → 근무 시작
    → 건강정보 전송 N회, 그 사이에 휴식 1~2회
      (휴식 시작 → 휴식 중 전송 1~3회 → 휴식 종료)
    → 근무 종료 → 로그아웃

- N 은 "근무 중 전송 횟수" (3 이상) 입니다.
- 건강정보는 정상 범위의 임의 값입니다 (심박 65~90, 체온 36.0~36.9, 산소포화도 96~99).
- "중지" 를 누르면 휴식 종료와 근무 종료를 전송하고 로그아웃합니다.
- 근무 중 건강정보 전송은 3회 연속 실패하면 해당 근로자를 중단합니다.

| 호출 | 용도 |
|---|---|
| `POST /api/mobile/auth/login` | `{id, password}` → `token` |
| `GET /api/mobile/work/status` | 근무 상태, 배정 여부 |
| `POST /api/mobile/measurements` | 건강정보 전송 |
| `POST /api/mobile/work/events` | `START`, `REST`, `RESUME`, `END` |
| `POST /api/mobile/auth/logout` | 로그아웃 |

로그인 이후 호출은 `X-Mobile-Session` 헤더에 토큰을 넣습니다.

### 위치

- 근로자마다 중심(부산광역시청 부근, 35.1798, 129.0750)에서 반경 3km 안의 임의 위치에서 시작합니다.
- 근무 중에는 방향과 속도(0.3~1.3 m/s)를 조금씩 바꾸며 걷고 가끔 멈춥니다. 근무 전과 휴식 중에는 움직이지 않으며
  GPS 오차(몇 m)만 있습니다.
- 도로와 지형은 고려하지 않으므로 산이나 건물을 지날 수 있습니다.
- 위치는 `appsettings.json` 의 `CenterLatitude`, `CenterLongitude`, `RadiusMeters` 로 바꿉니다.
- 위치는 이전 전송 이후 실제 경과 시간 × 속도만큼 이동하며, `POST /api/mobile/measurements` 의 `latitude`, `longitude` 로 건강정보와 함께 보냅니다.
- 걸음수는 보내지 않습니다.

### 서버 데이터 조건

| 증상 | 확인할 것 |
|---|---|
| 근로자 목록 조회가 404 | 서버에 테스트 API 파일을 추가하고 `test-tools` 프로필로 실행했는지 |
| 선택할 수 있는 근로자가 없음 | `ALLOCATION_LIST` 의 배정 기간이 오늘을 포함하는지 |
| `HEALTH_BASE ... 3종 기준이 필요` | 성별·연령 구분(1/2/3)·상태(`WORK`/`REST`) 의 심박수·피부온도·산소포화도 기준 |
| 건강정보 전송이 HTTP 409/500 으로 실패 | `HEALTH_BASE` 에 `EMERGENCY_BASE_MIN`, `EMERGENCY_BASE_MAX` 컬럼이 있는지 (저장소의 `erd_schema.sql` 에는 없음) |
| 새 측정값이 필요하다는 오류 | 이 PC 와 서버의 시각 차이 (허용: 과거 120초, 미래 5초) |

근무 시작 API 는 가장 최근에 등록한 배정에 기록합니다. 미래 기간의 배정을 나중에 등록한 근로자는
근무 기록이 그 배정에 남을 수 있습니다.

`db/step2_complete_seed.sql` 은 연령 구분 50~90, 상태 `WORKING`/`RESTING` 을 사용해 현재 서버의 기본 설정과 다릅니다.

## 에러 로그

에러가 나면 날짜별 파일에 자동으로 저장합니다. 화면의 "로그 폴더 열기" 로 확인합니다.

- 파일 : `logs/error-yyyy-MM-dd.log` (UTF-8)
- 위치 : 실행 폴더. VS Code 에서 실행하면 `HealthGuardTester/bin/Debug/net10.0-windows/logs`
- 대상 : 관리자 로그인 실패, 근로자 목록 조회 실패, 시뮬레이션 에러, 입력값 오류, 처리하지 못한 예외
- 비밀번호와 로그인 토큰은 기록하지 않습니다.
- 폴더는 `appsettings.json` 의 `LogDirectory` 로 바꿉니다. 쓸 수 없는 위치면 `%LOCALAPPDATA%\HealthGuardTester\logs` 에 저장합니다.

## 구조

    Models/       API 요청·응답 형식
    Services/     ApiClient(관리자 API), MobileApiClient(근로자 API), AppSettings, ErrorLog
    Simulation/   ScenarioPlanner(실행 순서), WorkerSimulator(근로자 스레드), WalkTracker(이동 위치)
    ViewModels/   화면 로직
    Views/        LoginView, HomeView, WorkerListView
