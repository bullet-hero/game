using BH.Core;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites
{
    public class FloatCompositeField : BaseCompositeField<IFloat>
    {
        private readonly DropdownField _type;
        private readonly FloatField _value1;
        private readonly FloatField _value2;
        private readonly FloatField _value3;
        
        public FloatCompositeField(LevelEditor editor, OperationPool pool, VisualElement root)
            : base(editor, pool, root)
        {
            _type = root.Q<DropdownField>("type");
            _value1 = root.Q<FloatField>("value1");
            _value2 = root.Q<FloatField>("value2");
            _value3 = root.Q<FloatField>("value3");
        }

        protected override void BindImpl(Level level, LevelMeta meta, ref LevelState state)
        {
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(Disposables);
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            // TODO operation
            // Pool.Get<>()
        }
    }
}