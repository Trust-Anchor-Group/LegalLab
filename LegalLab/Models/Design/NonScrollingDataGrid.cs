using LegalLab.Models.Items;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LegalLab.Models.Design
{
	/// <summary>
	/// Avalon editor that does not capture mouse wheel (scrolling) events.
	/// </summary>
	public class NonScrollingDataGrid : DataGrid
	{
		/// <summary>
		/// Items shown in the grid.
		/// </summary>
		public static readonly DependencyProperty RowsProperty = DependencyProperty.Register(nameof(Rows), typeof(IEnumerable),
			typeof(NonScrollingDataGrid), new PropertyMetadata(null, (Grid, e) => ((NonScrollingDataGrid)Grid).ShowRows(e.NewValue as IEnumerable)));

		/// <summary>
		/// Avalon editor that does not capture mouse wheel (scrolling) events.
		/// </summary>
		public NonScrollingDataGrid()
			: base()
		{
		}

		/// <summary>
		/// Items shown in the grid. When a new set of items is shown, only the rows that differ are updated. If
		/// <see cref="ItemsControl.ItemsSource"/> is used, all rows are created again, which takes time in large grids.
		/// </summary>
		public IEnumerable Rows
		{
			get => (IEnumerable)this.GetValue(RowsProperty);
			set => this.SetValue(RowsProperty, value);
		}

		private void ShowRows(IEnumerable Items)
		{
			List<object> NewRows = [];

			if (Items is not null)
			{
				foreach (object Item in Items)
					NewRows.Add(Item);
			}

			if (this.ItemsSource is ObservableCollection<object> Rows &&
				this.Items.SortDescriptions.Count == 0 &&
				this.CommitEdit(DataGridEditingUnit.Row, true) &&
				NewRows.Exists(Rows.Contains))
			{
				UpdateRows(Rows, NewRows);
			}
			else
			{
				// Rows are edited by the model, not by the grid.

				this.CanUserAddRows = false;
				this.CanUserDeleteRows = false;
				this.ItemsSource = new ObservableCollection<object>(NewRows);
			}

			foreach (object Item in NewRows)
			{
				if (Item is OrderedItem OrderedItem)
					OrderedItem.OrderChanged();
			}
		}

		private static void UpdateRows(ObservableCollection<object> Rows, List<object> NewRows)
		{
			HashSet<object> Keep = [.. NewRows];
			int i, j;

			for (i = Rows.Count - 1; i >= 0; i--)
			{
				if (!Keep.Contains(Rows[i]))
					Rows.RemoveAt(i);
			}

			for (i = 0; i < NewRows.Count; i++)
			{
				if (i < Rows.Count && Rows[i] == NewRows[i])
					continue;

				j = Rows.IndexOf(NewRows[i]);

				if (j < 0)
					Rows.Insert(i, NewRows[i]);
				else
					Rows.Move(j, i);
			}
		}

		/// <inheritdoc/>
		protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
		{
			if (!e.Handled)
			{
				e.Handled = true;
				MouseWheelEventArgs e2 = new(e.MouseDevice, e.Timestamp, e.Delta)
				{
					RoutedEvent = UIElement.MouseWheelEvent,
					Source = this
				};
				UIElement Parent = VisualTreeHelper.GetParent(this) as UIElement;
				
				while (Parent is not null && Parent is not ScrollViewer)
					Parent = VisualTreeHelper.GetParent(Parent) as UIElement;

				Parent?.RaiseEvent(e2);
			}
		}
	}
}
