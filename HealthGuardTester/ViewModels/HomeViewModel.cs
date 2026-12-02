using System.Windows.Input;
using HealthGuardTester.Models;

namespace HealthGuardTester.ViewModels;

/// <summary>로그인 후 화면</summary>
public sealed class HomeViewModel : ViewModelBase
{
    public HomeViewModel(AdminInfo admin, Uri serverUrl, WorkerListViewModel workerList, Action logout)
    {
        Admin = admin;
        ServerUrl = serverUrl;
        WorkerList = workerList;
        LogoutCommand = new RelayCommand(logout, () => !WorkerList.IsRunning);
    }

    public AdminInfo Admin { get; }

    public Uri ServerUrl { get; }

    public WorkerListViewModel WorkerList { get; }

    public string AdminSummary =>
        $"{Admin.Name} ({Admin.LoginId}) · {Admin.Department ?? "-"} · " +
        $"{Admin.Position ?? "-"} · {Admin.Permission ?? "-"}";

    public ICommand LogoutCommand { get; }
}
