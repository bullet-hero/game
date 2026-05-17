using System;
using System.Collections.Generic;
using System.Linq;
using SimpleUITK.Interfaces;
using UnityEngine;

namespace SimpleUITK
{
	public class ViewManager : IViewManager, IDisposable
	{
		/// <summary> Список всех зарегистрированных видов </summary>
		private readonly Dictionary<Type, View> _registry = new();
		
		/// <summary> Список всех активных видов, состоит из списка существующих </summary>
		// ВАЖНО: по своему поведению это Stack, но из-за необычных модификаций он является List
		private readonly List<View> _stack = new();

		public ViewManagerConfig Config { get; }

		public IReadOnlyDictionary<Type, View> Registry => _registry;
		public int RegistryCount => _registry.Count;
		public bool RegistryIsEmpty => _registry.Count == 0;
		
		public IEnumerable<View> Stack => _stack;
		public int StackCount => _stack.Count;
		public bool StackIsEmpty => _stack.Count == 0;
		
		public ViewManager()
		{
			Config = new ViewManagerConfig();
		}
		public ViewManager(ViewManagerConfig config)
		{
			Config = config;
		}
		public void Dispose()
		{
			foreach (var view in Registry.Values)
				view.Dispose();
			_stack.Clear();
			_registry.Clear();
		}

		public void RegisterView(View view)
		{
			if (AssertEmptyView(view)) return;
			
			_registry.Add(view.GetType(), view);
			view.Manager = this;
			
			if (view.ManagedMode == ViewManagedMode.Always) // Всегда показывать вид если стоит Always
				view.ShowForce();
			else if (Config.HideViewOnRegistry) // Иначе закрыть вид при добавлении
				view.HideForce();
		}
		public void UnregisterView(View view)
		{
			if (view == null) return; // Деинициализация не должна выдавать ошибку
			UnregisterView(view.GetType());
		}
		public void UnregisterView(Type viewType)
		{
			// Удаляет из Registry
			if (_registry.Remove(viewType, out var view))
			{
				// Закрывает вид (не всегда) и удаляет вид из Stack
				InternalHide(view);
				
				// И только при этом случае закрывается вид с Always
				if (view.ManagedMode == ViewManagedMode.Always)
					view.HideForce();
				
				view.Manager = null;
			}
		}

		public bool InStack<TView>() where TView : View => InStack(typeof(TView));
		public bool InStack(Type viewType)
		{
			if (StackIsEmpty) return false;
			var view = FindInStack(viewType);
			return view != null;
		}
		
		public bool InRegistry<TView>() where TView : View => InRegistry(typeof(TView));
		public bool InRegistry(Type viewType)
		{
			if (RegistryIsEmpty) return false;
			var view = FindInRegistry(viewType);
			return view != null;
		}
		
		public bool InStackFront<TView>() where TView : View => InStackFront(typeof(TView));
		public bool InStackFront(Type viewType)
		{
			if (StackIsEmpty) return false;
			var view = _stack.Last();
			return view.ViewType == viewType;
		}
		
		public bool IsVisible<TView>() where TView : View => IsVisible(typeof(TView));
		public bool IsVisible(Type viewType)
		{
			var view = FindInRegistry(viewType);
			if (AssertEmptyView(view, viewType)) return false;

			return view.ManagedMode switch
			{
				ViewManagedMode.InStackFront => InStackFront(viewType),
				ViewManagedMode.InStack => InStack(viewType),
				ViewManagedMode.Always => true,
				_ => throw new ArgumentOutOfRangeException()
			};
		}
		
		public TView Show<TView>() where TView : View => (TView)Show(typeof(TView));
		public View Show(Type viewType)
		{
			var view = FindInRegistry(viewType);
			if (AssertEmptyView(view, viewType)) return null;
			
			InternalShow(view);
			return view;
		}

		public TView Hide<TView>() where TView : View => (TView)Hide(typeof(TView));
		public View Hide(Type viewType)
		{
			var view = FindInRegistry(viewType);
			if (AssertEmptyView(view, viewType)) return null;
			
			InternalHide(view);
			return view;
		}

		public void UpdateMode<TView>(ViewManagedMode mode) where TView : View => UpdateMode(typeof(TView), mode);
		public void UpdateMode(Type viewType, ViewManagedMode mode)
		{
			var view = FindInRegistry(viewType);
			if (AssertEmptyView(view, viewType)) return;

			// if (view.ManagedMode == mode) return;
			if (view.ManagedMode == ViewManagedMode.InStackFront)
			{
				if (mode == ViewManagedMode.InStack)
				{
					if (!view.IsVisible && InStack(viewType)) // upcast to stack
						view.ShowForce();
				}
				else if (mode == ViewManagedMode.Always)
				{
					if (!view.IsVisible) // upcast to always
						view.ShowForce();
				}
			}
			else if (view.ManagedMode == ViewManagedMode.InStack)
			{
				if (mode == ViewManagedMode.InStackFront)
				{
					if (view.IsVisible && !InStackFront(viewType)) // downcast to stack front
						view.HideForce();
				}
				else if (mode == ViewManagedMode.Always)
				{
					if (!view.IsVisible) // upcast to always
						view.ShowForce();
				}
			}
			else if (view.ManagedMode == ViewManagedMode.Always)
			{
				if (mode == ViewManagedMode.InStack)
				{
					if (view.IsVisible && !InStack(viewType)) // downcast to stack
						view.HideForce();
				}
				else if (mode == ViewManagedMode.InStackFront)
				{
					if (view.IsVisible && !InStackFront(viewType)) // downcast to stack front
						view.HideForce();
				}
			}
			view.ManagedMode = mode;
		}

		public void BackUntil<TView>(bool include = false) 
			where TView : View => BackUntil(typeof(TView), include);
		public void BackUntil(Type viewType, bool include = false)
		{
			while (!StackIsEmpty && _stack.Last().ViewType != viewType)
				InternalBack();
			if (include && !StackIsEmpty)
				InternalBack();
		}

		public void Back()
		{
			InternalBack();
		}
		public void HideAll()
		{
			while (!StackIsEmpty)
				InternalBack();
		}

		public TView FindInRegistry<TView>() where TView : View => (TView)FindInRegistry(typeof(TView));
		public View FindInRegistry(Type viewType) => _registry.GetValueOrDefault(viewType);
		public TView FindInStack<TView>() where TView : View => (TView)FindInStack(typeof(TView));
		public View FindInStack(Type viewType) => _stack.FirstOrDefault(view => view != null && view.ViewType == viewType);

		private bool AssertEmptyView(View view)
		{
			if (view == null)
			{
				const string message = "View has been destroyed or null";
				
				if (Config.ThrowException)
					throw new ArgumentNullException(nameof(view));
				
				Debug.LogError(message);
				return true;
			}
			return false;
		}
		private bool AssertEmptyView(View view, Type viewType)
		{
			if (view == null)
			{
				const string message = "View of type {0} has been destroyed or null";
				
				if (Config.ThrowException)
					throw new ArgumentNullException(viewType.Name);
				
				Debug.LogErrorFormat(message, viewType.Name);
				return true;
			}
			return false;
		}
		
		private void InternalShow(View toOpenView)
		{
			// Put in front of everyone, no other sorting needed
			toOpenView.Root.BringToFront();
			
			if (!StackIsEmpty)
			{
				var toCloseView = _stack.Last();
				
				// Закрываем front вид (только если он StackFront, так как он больше не front)
				if (toCloseView.ManagedMode == ViewManagedMode.InStackFront)
					toCloseView.HideForce();
			}
			
			// Открываем новый текущий вид (если он не активен)
			// А активен он только если Always
			if (toOpenView.ManagedMode != ViewManagedMode.Always)
				toOpenView.ShowForce();
			
			_stack.Add(toOpenView);
		}
		
		private void InternalHide(View toCloseView)
		{
			if (StackIsEmpty) return;
			
			var viewIndex = _stack.IndexOf(toCloseView);
			if (viewIndex == -1) return;

			// Удаляем из стэка (по индексу)
			_stack.RemoveAt(viewIndex);
			// И закрываем (только если он не Always)
			if (toCloseView.ManagedMode != ViewManagedMode.Always)
				toCloseView.HideForce();
			
			// Если вид стоял самым первым, то его надо открыть
			if (viewIndex == StackCount)
				InternalTryOpenLast();
		}

		private void InternalBack()
		{
			if (StackIsEmpty) return;

			// Удаляем из стэка (front)
			var lastIndex = _stack.Count - 1;
			var toCloseView = _stack[lastIndex];
			_stack.RemoveAt(lastIndex);
			
			// И закрываем (только если он не Always)
			if (toCloseView.ManagedMode != ViewManagedMode.Always)
				toCloseView.HideForce();
			
			InternalTryOpenLast();
		}
		
		/// <summary>
		/// Открываем новый текущий вид (возможно)
		/// </summary>
		private void InternalTryOpenLast()
		{
			if (StackIsEmpty) return;
			
			var toOpenView = _stack.Last();
			// Открывает последний вид (только при StackFront, так как он становиться последним)
			if (toOpenView.ManagedMode == ViewManagedMode.InStackFront)
				toOpenView.ShowForce();
		}
	}
}