using System.Windows;
using System.Windows.Controls;
using HealthGuardTester.ViewModels;

namespace HealthGuardTester.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 로그아웃 후 아이디가 남아 있으면 비밀번호 입력란에 포커스를 둔다.
        if (string.IsNullOrEmpty(LoginIdBox.Text))
        {
            LoginIdBox.Focus();
        }
        else
        {
            PasswordInput.Focus();
        }
    }

    private void PasswordInput_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel viewModel)
        {
            viewModel.Password = PasswordInput.Password;
        }
    }
}
