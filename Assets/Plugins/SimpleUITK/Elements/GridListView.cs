using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SimpleUITK.Elements
{
	[UxmlElement]
	public partial class GridListView : VisualElement
	{
		public GridListView()
		{
			_listView = new ListView
			{
				makeItem = MakeItem,
				bindItem = BindItem,
			};
			Add(_listView);
		}
		
		private Func<VisualElement> _makeCell;

		private Action<VisualElement, object> _bindCell;

		private readonly ListView _listView;
		
		public Func<VisualElement> MakeCell
		{
			get => _makeCell;
			set => _makeCell = value;
		}

		public Action<VisualElement, object> BindCell
		{
			get => _bindCell;
			set => _bindCell = value;
		}
		
		public void BindToGrid<T>(T[,] grid)
		{
			int height = grid.GetLength(0);

			var rowData = new List<GridRowData>();
			for (int i = 0; i < height; i++)
			{
				var data = new GridRowData(i, grid);
				rowData.Add(data);
			}

			_listView.itemsSource = rowData;
		}
		
		private VisualElement MakeItem()
		{
			return new GridRow(this);
		}

		private void BindItem(VisualElement ve, int index)
		{
			var rowData = (GridRowData)_listView.itemsSource[index];
			var gridRow = (GridRow)ve;
			gridRow.BindToGridRowData(rowData);
		}
		
		public readonly struct GridRowData
		{
			public readonly int Row;

			public readonly Array Grid;

			public GridRowData(int row, Array grid)
			{
				Row = row;
				Grid = grid;
			}

			public int GetWidth() => Grid.GetLength(1);
		}

		public sealed class GridRow : VisualElement
		{
			public GridRow(GridListView gridListView)
			{
				_gridView = gridListView;
				style.flexGrow = 1;
				style.flexDirection = FlexDirection.Row;
			}
			
			private readonly GridListView _gridView;

			private readonly List<VisualElement> _gridElements = new();
			
			public void BindToGridRowData(GridRowData rowData)
			{
				int width = rowData.GetWidth();
				if (_gridElements.Count < width)
				{
					int dif = width - _gridElements.Count;
					for (int i = 0; i < dif; i++)
					{
						VisualElement ve;

						if (_gridView.MakeCell != null)
						{
							ve = _gridView.MakeCell();
						}
						else
						{
							// default to label
							ve = new Label()
							{
								style =
								{
									flexGrow = 1,
								}
							};
						}
						_gridElements.Add(ve);
					}
				}

				Clear();
				for (int i = 0; i < width; i++)
				{
					var ve = _gridElements[i];
					Add(ve);
					object data = rowData.Grid.GetValue(rowData.Row, i);
					if (_gridView.BindCell != null)
					{
						_gridView.BindCell(ve, data);
					}
					else
					{
						if (ve is Label label)
						{
							string s = data.ToString();
							label.text = s;
						}
					}
				}
			}
		}
	}
}