using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
