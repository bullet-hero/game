using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BH.Shared.Collections
{
    /// <summary>
    /// Пул VisualElement'ов для отрисовщиков таймлайна.
    ///
    /// Ключевой принцип: элемент добавляется в иерархию РОВНО ОДИН РАЗ (в момент создания,
    /// внутри фабрики) и больше никогда из неё не удаляется. "Освобождение" — это
    /// display:none, "аренда" — display:flex. Add/Remove в UI Toolkit дорогие
    /// (перестройка иерархии, пересчёт стилей и layout), display-переключение — дешёвое.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public sealed class TimelineElementPool<T> where T : VisualElement
    {
        private readonly Func<T> _create; // фабрика: создать элемент И добавить его в контейнер view
        private readonly Stack<T> _free = new();
        private int _totalCreated;

        public int FreeCount => _free.Count;
        public int TotalCreated => _totalCreated;

        public TimelineElementPool(Func<T> create, int warmupCount = 0)
        {
            _create = create;
            for (var i = 0; i < warmupCount; i++)
                Release(CreateNew());
        }

        public T Rent()
        {
            var element = _free.Count > 0 ? _free.Pop() : CreateNew();
            element.style.display = DisplayStyle.Flex;
            return element;
        }

        public void Release(T element)
        {
            element.style.display = DisplayStyle.None;
            _free.Push(element);
        }

        private T CreateNew()
        {
            _totalCreated++;
            return _create();
        }
    }
}