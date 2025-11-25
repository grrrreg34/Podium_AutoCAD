using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Models.CubsModel.CubsObject;
using Podium_AutoCAD.Services;
using Podium_AutoCAD.Utils;
using Podium_AutoCAD.Utils;
using Podium_AutoCAD.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Podium_AutoCAD.ViewModels
{
    public class ScenarioViewModel : BaseViewModel
    {
        private readonly ScenarioService _scenarioService;
        private readonly ModelService _modelService;
        private readonly MainViewModel _mainVm;
        public ObservableCollection<Scenario> Scenarios { get; set; }
        #region Selected Scenario
        public Project SelectedProject { get; set; }
        private bool _isScenarioSelected;
        public bool IsScenarioSelected
        {
            get  => _isScenarioSelected;
            set
            {
                _isScenarioSelected = value;
                OnPropertyChanged();
            }

        }

        private Scenario _selectedScenario;
        public Scenario SelectedScenario
        {
            get => _selectedScenario;
            set
            {
                _selectedScenario = value;
                OnPropertyChanged();
                IsScenarioSelected = value != null;
            }
        }
        #endregion

        #region Commands
        public ICommand NavSettingsViewCommand { get; }
        public ICommand NavProjectViewCommand { get; }
        public ICommand LoadModelCommand { get; }
        public ICommand LoadFamilyModelCommand { get; }
        public ICommand NavLogViewCommand { get; }

        #endregion
        public ScenarioViewModel(MainViewModel vm) 
        {
            _mainVm = vm;
            _scenarioService = new ScenarioService(vm);
            _modelService = new ModelService();
            NavProjectViewCommand = new RelayCommand(ReturnProject);
            LoadModelCommand = new RelayCommand(LoadModel);
        }

        public void InitScenario(AuthDto auth, IAppConfig appConfig, Project project)
        {
            SelectedProject = project;
            Scenarios = new ObservableCollection<Scenario>(_scenarioService.GetAllScenarios(project.Id.ToString() ));
        }

        private void ReturnProject(object parameter)
        {
            _mainVm.SwitchView(ViewType.Project);
        }

        private void NavSettingsView(object parameter)
        {

        }
        private void NavLogView(object parameter = null)
        {

        }
        private void LoadModel(object parameter)
        {
            JObject? data = null;
            data = _modelService.GetModel(SelectedScenario.ModelId.ToString(), _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);
            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.SolidCreationFilter, GenerationMode.Solid, data);
            //var cubsSiteModel = _modelService.GetModel(SelectedScenario.ModelId.ToString(), _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);

            //CubsObject buildingObj;
            //if (cubsSiteModel.IsBuildingModel(out buildingObj) && buildingObj.Proxy.ProxyInfo.Count > 0)
            //{
            //    var proxyBuildingId = buildingObj.Proxy.ProxyInfo.First().ModelId;
            //    var cubsBuildingModel = _modelService.GetModel(proxyBuildingId.ToString(), _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);
            //    //_mainVm.LoadCubsToRevit(cubsBuildingModel);
            //}
            //else
            //{
            //    //_mainVm.LoadCubsToRevit(cubsSiteModel);
            //}
            _mainVm.CloseWindow();
            NavLogView();
        }

        private void LoadFamilyModel(object parameter)
        {

        }
    }
}
