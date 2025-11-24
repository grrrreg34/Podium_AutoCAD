using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Services;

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
        public ICommand NavSettingsViewCommand { get; }
        public ProjectViewModel(MainViewModel vm)
        {
            _mainVm = vm;
            _projService = new ProjectService(_mainVm);
            //OpenProjectCommand = new RelayCommand(OpenProject);
            //NavSettingsViewCommand = new RelayCommand(NavSettingsView);
        }

        public void Init(AuthDto auth, IAppConfig appConfig)
        {
            var orderedProjects = _projService.GetUserProjects().OrderByDescending(x => x.Updated);
            Projects = new ObservableCollection<Project>(orderedProjects);
        }

        //private void OpenProject(object parameter)
        //{
        //    _mainVm.NavProjectToScenario(SelectedProject);
        //}

        //private void NavSettingsView(object parameter)
        //{
        //    _mainVm.SwitchView(ViewType.Settings);
        //}
    }
}
