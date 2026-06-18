using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Utils;
using BH.Services.Shared.Utils;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.GameEditor
{
    public class GameEditorScope : RootChildLifetimeScope
    {
        [SerializeField] private GameEditorSettings _gameEditorSettings;
        [SerializeField] private LevelEditorSettings _levelEditorSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_gameEditorSettings);
            builder.RegisterInstance(_levelEditorSettings);
            
            builder.Register<OperationPool>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<OperationBuffer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelEditor>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureUI(builder, document);

            builder.Register<GameEditorEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, UIDocument document)
        {
            var root = document.rootVisualElement;
            builder.RegisterView<GameEditorView>(root, "editor-screen");
            builder.RegisterView<GameEditorSettingsView>(root, "editor-settings-screen");
            builder.RegisterView<LevelSettingsView>(root, "level-settings-screen");
        }
    }
}