using System;
using System.Collections.Generic;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    public class ButtonMaskGroupWrapper : IDisposable
    {
        private BitMask64 _mask;
        private readonly List<Entry> _entries;
        private readonly CompositeDisposable _disposables;
        
        public BitMask64 Mask => _mask;
        public int Length => _entries.Count;

        public ButtonMaskGroupWrapper(BitMask64 mask, int capacity = 8)
        {
            _mask = mask;
            _entries = new List<Entry>(capacity);
            _disposables = new CompositeDisposable(capacity);
        }

        public void Add(VisualElement root, string buttonName, View view)
        {
            var button = root.Q<Button>(buttonName);
            Add(button, _ => view.Show(), _ => view.Hide());
        }
        public void Add(VisualElement root, string buttonName, string viewName)
        {
            var button = root.Q<Button>(buttonName);
            var view = new View(root.Q<VisualElement>(viewName));
            Add(button, _ => view.Show(), _ => view.Hide());
        }
        public void Add(VisualElement root, string buttonName)
        {
            var button = root.Q<Button>(buttonName);
            Add(button);
        }
        public void Add(Button button, Action<Entry> onEnable = null, Action<Entry> onDisable = null)
        {
            var entry = new Entry(_entries.Count, button, onEnable, onDisable);
            var dispose = button.SubscribeCallback<ClickEvent>(OnButtonPressed);
            
            if (_mask.Get(entry.Index))
                entry.Enable();
            else entry.Disable();
            
            _entries.Add(entry);
            _disposables.Add(dispose);
            return;
            
            void OnButtonPressed(ClickEvent evt) => OnButtonPressedImpl(entry);
        }
        // Opening by NAME rather than by index: the index is registration order, which is a detail of
        // whoever built the group, while the button's name is what the UXML calls the tab. A caller
        // outside this screen (the search palette, sending the author to the tab a resource lives on)
        // can know the second and has no business knowing the first.
        //
        // Already-open is a no-op rather than a toggle. This group is a MASK - several tabs are open
        // at once - so "open this one" must not close it when it was already showing.

        /// <summary> Opens the entry whose button carries this name, if it is not open already. </summary>
        public bool Open(VisualElement root, string buttonName)
        {
            var button = root.Q<Button>(buttonName);
            if (button == null) return false;

            for (var index = 0; index < _entries.Count; index++)
            {
                if (_entries[index].Button != button) continue;
                if (_mask.Get(index)) return true;

                OnButtonPressedImpl(_entries[index]);
                return true;
            }
            return false;
        }

        public void Clear()
        {
            _mask = new BitMask64();
            _disposables.Clear();
            _entries.Clear();
        }
        public void Dispose()
        {
            Clear();
        }

        private void OnButtonPressedImpl(Entry entry)
        {
            var prev = _mask;
            var value = _mask.Get(entry.Index);
            _mask.Set(entry.Index, !value);
            
            var disableMask = BitMask64.GetDisableMask(prev, _mask);
            var enableMask = BitMask64.GetEnableMask(prev, _mask);
            using var disableEnumerator = disableMask.GetEnumerator();
            using var enableEnumerator = enableMask.GetEnumerator();
            
            for (var index = 0; index < BitMask64.Length; index++)
            {
                disableEnumerator.MoveNext();
                enableEnumerator.MoveNext();
                
                if (disableEnumerator.Current)
                {
                    var indexEntry = _entries[index];
                    indexEntry.Disable();
                    _entries[index] = indexEntry;
                    // Debug.Log($"Disable, index={index}");
                }
                if (enableEnumerator.Current)
                {
                    var indexEntry = _entries[index];
                    indexEntry.Enable();
                    _entries[index] = indexEntry;
                    // Debug.Log($"Enable, index={index}");
                }
            }
        }
        
        public readonly struct Entry
        {
            public readonly int Index;
            public readonly Button Button;
            public readonly Action<Entry> OnEnable;
            public readonly Action<Entry> OnDisable;

            public Entry(int index, Button button, Action<Entry> onEnable, Action<Entry> onDisable)
            {
                Index = index;
                Button = button;
                OnEnable = onEnable;
                OnDisable = onDisable;
            }
            public void Enable()
            {
                Button.SetCheckedPseudoState(true);
                OnEnable?.Invoke(this);
            }
            public void Disable()
            {
                Button.SetCheckedPseudoState(false);
                OnDisable?.Invoke(this);
            }
        }
    }
}