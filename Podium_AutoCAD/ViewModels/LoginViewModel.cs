using Podium_AutoCAD.Config;
using Podium_AutoCAD.Services.Auth;
using Podium_AutoCAD.Utils;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;
using static Podium_AutoCAD.Tenants;

namespace Podium_AutoCAD.ViewModels
{
    public class LoginViewModel : BaseViewModel
    {
        private readonly IAuthService _authService;
        private readonly MainViewModel _mainVm;

        private ObservableCollection<string> _tenants;
        public ObservableCollection<string> Tenants
        {
            get { return _tenants; }
            set
            {
                _tenants = value;
                OnPropertyChanged();
            }
        }
        
        private string _selectedTenant = PODIUM_QA_URL;
        public string SelectedTenant
        {
            get { return _selectedTenant; }
            set
            {
                _selectedTenant = value;
                OnPropertyChanged();
            }
        }
        private bool _doRembLogin = false;
        public bool DoRembLogin
        {
            get { return _doRembLogin; }
            set
            {
                _doRembLogin = value;
                OnPropertyChanged();
            }
        }
        private string _password;
        public string Password
        {
            get { return _password; }
            set
            {
                _password = value;
                OnPropertyChanged();
            }
        }
        private string _username;
        public string Username
        {
            get => _username;
            set
            {
                _username = value;
                OnPropertyChanged();
            }
        }
        private string _errorMessage;
        public string ErrorMessage
        {
            get => _errorMessage;
            set
            {
                _errorMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasError));
            }
        }

        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

        public IAppConfig Config { get; set; }
        public ICommand OpenUrlCommand { get; set; }
        public ICommand LoginCommand { get; set; }

        public LoginViewModel(MainViewModel vm)
        {
            _mainVm = vm;
            Config = AppConfig.LoadConfig();
            LoadTenants();

            OpenUrlCommand = new RelayCommand(OpenUrlExecute);
            LoginCommand = new RelayCommand(LoginExecute);

            var (username, loadedPassword, tenant) = CredentialManager.LoadCredentials();
            if (username != null && loadedPassword != null && tenant != null)
            {
                Username = username;
                DoRembLogin = true;
                Password = loadedPassword;
                SelectedTenant = tenant;
            }
        }

        public void LoginExecute(object parameter)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            Regex regex1 = new Regex(@"(?:https?://)?([^/]+)");
            Match match1 = regex1.Match(SelectedTenant);

            if (!match1.Success)
            {
                ErrorMessage = "Tenant Url does not exist. Please contact support.";
                return;
            }
            var regexUrl = match1.Groups[1].Value;
            var matchingUrl = Config.TenantUrls.Keys.FirstOrDefault(url => url.Contains(regexUrl));
            if (matchingUrl == null)
            {
                ErrorMessage = "Tenant Url does not exist. Please contact support.";
                return;
            }
            string tenantId = Config.TenantUrls[matchingUrl];
            string secret = "";
            if (matchingUrl.Contains(PODIUM_QA_URL))
            {
                secret = Config.Secrets["qa"];
            }
            else if (matchingUrl.Contains(PODIUM_DEV_URL))
            {
                secret = Config.Secrets["dev"];
            }
            else
            {
                secret = Config.Secrets["prod"];
            }

            Config.TenantId = tenantId;
            Config.PodiumUrl = matchingUrl;
            Config.GIPSecret = secret;

            var _authService = new AuthService(Config);
            var passwordBox = parameter as PasswordBox;
            string password = passwordBox?.Password;

            if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(password))
            {
                ErrorMessage = "Username and password are required";
                return;
            }

            var auth = _authService.Authenticate(Username, password);
            if (auth != null)
            {
                if (DoRembLogin)
                {
                    CredentialManager.SaveCredentials(Username, password, SelectedTenant);
                }
                else
                {
                    CredentialManager.DeleteCredentials();
                }

                _mainVm.InitialLogin(auth);
                ErrorMessage = null;
            }
            else
            {
                ErrorMessage = "Invalid username or password";
            }
        }

        private void LoadTenants()
        {
            var tenants = Config.TenantUrls.Keys;
            Tenants = new ObservableCollection<string>(tenants);
            SelectedTenant = tenants.FirstOrDefault();
        }

        private void OpenUrlExecute(object parameter)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            string url = parameter as string;

            if (!string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ed.WriteMessage($"\nError opening URL {url}: {ex.Message}");
                }
            }
        }
    }
}
