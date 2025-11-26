using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Services;
using Podium_AutoCAD.Services.Data;
using Podium_AutoCAD.Utils;
using System.Collections.ObjectModel;
using System.Windows.Input;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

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

        private class ElementIdentifier
        {
            [JsonProperty("type")]
            public string Type { get; set; }

            [JsonProperty("proxy")]
            public ProxyContainer Proxy { get; set; }
        }

        public class ProxyContainer
        {
            [JsonProperty("proxyInfo")]
            public List<ProxyInfoItem> ProxyInfo { get; set; }
        }

        public class ProxyInfoItem
        {
            [JsonProperty("modelId")]
            public string ModelId { get; set; }
        }

        private void LoadModel(object parameter)
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? siteModelData = null;
            siteModelData = _modelService.GetModel(SelectedScenario.ModelId.ToString(), _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);

            if (siteModelData == null)
            {
                return;
            }
            JArray elementsArray = (JArray)siteModelData["elements"];

            List<ElementIdentifier>? identifiers = elementsArray.ToObject<List<ElementIdentifier>>();

            string? proxyBuildingId = identifiers
                .FirstOrDefault(e => e.Type?.Equals("building", StringComparison.OrdinalIgnoreCase) == true)?
                .Proxy?
                .ProxyInfo?
                .FirstOrDefault()?
                .ModelId;

            if (!string.IsNullOrEmpty(proxyBuildingId))
            {
                DataService.Instance.SelectedModelId = proxyBuildingId;
                ed.WriteMessage($"\nPodium Model ID set successfully: {proxyBuildingId}");

                JObject? buildingModelData = null;
                buildingModelData = _modelService.GetModel(proxyBuildingId, _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);
                DataService.Instance.LoadModelData(buildingModelData);
                ed.WriteMessage($"\nPodium Model Data retrieved successfully");
            }
            else
            {
                DataService.Instance.SelectedModelId = SelectedScenario.ModelId.ToString();
                ed.WriteMessage($"\nPodium Model ID set successfully: {SelectedScenario.ModelId.ToString()}");

                JObject? buildingModelData = null;
                buildingModelData = _modelService.GetModel(SelectedScenario.ModelId.ToString(), _mainVm.AppConfig.PodiumUrl, _mainVm.Auth.IdToken);
                DataService.Instance.LoadModelData(buildingModelData);
                ed.WriteMessage($"\nPodium Model Data retrieved successfully");
            }

            _mainVm.CloseWindow();
        }
    }
}
