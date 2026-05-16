using System;
using UI.Base;
using UI.Views;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Managers
{
    public class MenuManager : UIManager
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private Camera _camera;
        
        protected override void RegisterViews()
        {
            var root = _document.rootVisualElement;
            Register(new StartMenuView(root.Q("start-menu-screen"), this), true);
            Register(new ExitGameView(root.Q("exit-game-screen"), this));
            Register(new SettingsView(root.Q("settings-screen"), this));
        }
    }
}