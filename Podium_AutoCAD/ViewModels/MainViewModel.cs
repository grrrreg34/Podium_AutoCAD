using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace Podium_AutoCAD.ViewModels
{
    public class MainViewModel : BaseViewModel
    {
        //private readonly MapperService _mapperService;
        //public Document RvtDocument;
        //public ScenarioViewModel ScenarioVm { get; set; }
        public ProjectViewModel ProjectVm { get; set; }
        public LoginViewModel LoginVm { get; set; }
        //public SettingsViewModel SettingsVm { get; set; }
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
                //ViewType.Project => new ProjectView { DataContext = ProjectVm },
                //ViewType.Scenario => new ScenarioView { DataContext = ScenarioVm },
                //ViewType.Settings => new SettingsView { DataContext = SettingsVm },
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public AuthDto Auth { get; set; }

        public IAppConfig AppConfig => LoginVm.Config;
        public ICommand OpenUrlCommand { get; }
        public MainViewModel()
        {
            //RvtDocument = uidoc.Document;
            //_mapperService = new MapperService(uidoc);
            
            LoginVm = new LoginViewModel(this);
            ProjectVm = new ProjectViewModel(this);
            //ScenarioVm = new ScenarioViewModel(this);
            //SettingsVm = new SettingsViewModel(this);
            //OpenUrlCommand = new RelayCommand(OpenUrl);
            //SwitchView(ViewType.Login);
        }

        public void InitialLogin(AuthDto auth)
        {
            //SwitchView(ViewType.Project);
            //populate appconfig to store state???
            Auth = auth;
            ProjectVm.Init(Auth, AppConfig);
        }

        //public void NavProjectToScenario(Project project)
        //{
        //    SwitchView(ViewType.Scenario);

        //    ScenarioVm.InitScenario(Auth, AppConfig, project);
        //}

        //public void LoadCubsToRevit(CubsModel cubsModel)
        //{
        //    var mappingConfig = SettingsVm.GetMappingDictionary();
        //    _mapperService.MapCubsToRevit(cubsModel, mappingConfig);

        //    //close window after conversion
        //}

        //public void LoadCubsToRevitFamily(CubsModel cubsModel)
        //{
        //    var mappingConfig = SettingsVm.GetMappingDictionary();
        //    _mapperService.MapCubsToRevitFamily(cubsModel, mappingConfig);

        //    //close window after conversion
        //}


        //public void NavPreviousView()
        //{
        //    switch (PreviousView.Name)
        //    {
        //        case "ProjectView":
        //            SwitchView(ViewType.Project);
        //            break;
        //        case "ScenarioView":
        //            SwitchView(ViewType.Scenario);
        //            break;
        //        default:
        //            break;
        //    }
        //}

        //close window
        public event EventHandler OnRequestClose;
        public void CloseWindow()
        {
            OnRequestClose(this, new EventArgs());
        }

        private void OpenUrl(object parameter)
        {
            if (parameter is string url && !string.IsNullOrEmpty(url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = url,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    // Handle error
                    System.Windows.MessageBox.Show($"Error opening URL: {ex.Message}");
                }
            }
        }
    }
    
    
}
