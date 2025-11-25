using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Services;
using Podium_AutoCAD.Utils;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Podium_AutoCAD.ViewModels
{
    public class ProjectViewModel : BaseViewModel
    {
        private readonly ProjectService _projService;
        private readonly MainViewModel _mainVm;
        public ObservableCollection<Project> Projects { get; set; }

        private Project _selectedProject;
        public Project SelectedProject
        {
            get => _selectedProject;
            set
            {
                _selectedProject = value;
                OnPropertyChanged();
            }
        }
        public ICommand OpenProjectCommand { get; }

        public ProjectViewModel(MainViewModel vm)
        {
            _mainVm = vm;

            if (_mainVm.Auth != null)
            {
                _mainVm.InitialLogin(_mainVm.Auth);
            }

            _projService = new ProjectService(_mainVm);

            OpenProjectCommand = new RelayCommand(OpenProject);
        }

        public void Init(AuthDto auth, IAppConfig appConfig)
        {
            var orderedProjects = _projService.GetUserProjects().OrderByDescending(x => x.Updated);
            Projects = new ObservableCollection<Project>(orderedProjects);
        }

        private void OpenProject(object parameter)
        {
            _mainVm.NavProjectToScenario(SelectedProject);
        }

    }
}
