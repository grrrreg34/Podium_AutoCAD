using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Views;
using System.Windows.Controls;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;

namespace Podium_AutoCAD.ViewModels
{
    public class MainViewModel : BaseViewModel, IViewSwitcher
    {
        public ScenarioViewModel ScenarioVm { get; set; }
        public ProjectViewModel ProjectVm { get; set; }
        public LoginViewModel LoginVm { get; set; }

        private System.Windows.Controls.UserControl _currentView;

        public System.Windows.Controls.UserControl CurrentView
        {
            get => _currentView;
            set { _currentView = value; OnPropertyChanged(); }
        }

        private Type PreviousView { get; set; }

        public void SwitchView(ViewType viewType)
        {
            PreviousView = CurrentView?.GetType();
            CurrentView = viewType switch
            {
                ViewType.Login => new LoginView { DataContext = LoginVm },
                ViewType.Project => new ProjectView { DataContext = ProjectVm },
                ViewType.Scenario => new ScenarioView { DataContext = ScenarioVm },
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public AuthDto Auth { get; set; }

        public IAppConfig AppConfig => LoginVm.Config;

        public MainViewModel(Editor ed)
        {
            LoginVm = new LoginViewModel(this);
            ProjectVm = new ProjectViewModel(this);
            ScenarioVm = new ScenarioViewModel(this);
            SwitchView(ViewType.Login);
        }

        public void InitialLogin(AuthDto auth)
        {
            SwitchView(ViewType.Project);
            Auth = auth;
            ProjectVm.Init(Auth, AppConfig);
        }

        public void NavProjectToScenario(Project project)
        {
            SwitchView(ViewType.Scenario);

            ScenarioVm.InitScenario(Auth, AppConfig, project);
        }

        public event EventHandler OnRequestClose;
        public void CloseWindow()
        {
            OnRequestClose(this, new EventArgs());
        }
    }
    
    
}
