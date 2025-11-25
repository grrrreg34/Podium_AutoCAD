namespace Podium_AutoCAD.ViewModels
{
    public interface IViewSwitcher
    {
        void SwitchView(ViewType viewType);
    }

    public enum ViewType { 
        Login,
        Project,
        Scenario,
        Model,
        Settings
    }
}
