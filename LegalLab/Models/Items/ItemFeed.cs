using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace LegalLab.Models.Items
{
	/// <summary>
	/// Adds items to the end of a list view. Items can be added from any thread. They are collected, and added together, so the
	/// list view is not updated once for every item. The last item is scrolled into view, unless the user has scrolled up, to
	/// view earlier items. The last column of the list view is given the width not used by the other columns.
	/// </summary>
	/// <typeparam name="T">Type of items shown in the list view.</typeparam>
	public class ItemFeed<T>
	{
		private const int minLastColumnWidth = 200;

		private readonly List<T> pendingItems = [];
		private readonly ListView listView;
		private readonly int maxCount;
		private ScrollViewer scrollViewer = null;
		private bool updatePending = false;
		private bool atEnd = true;

		/// <summary>
		/// Adds items to the end of a list view. Has to be created by the GUI thread.
		/// </summary>
		/// <param name="ListView">List view</param>
		/// <param name="MaxCount">Maximum number of items to show. The oldest items are removed first. While the user views earlier
		/// items, up to twice as many are kept, so that the items the user views do not move.</param>
		public ItemFeed(ListView ListView, int MaxCount)
		{
			this.listView = ListView;
			this.maxCount = MaxCount;

			this.listView.SizeChanged += this.ListView_SizeChanged;
			this.listView.IsVisibleChanged += this.ListView_IsVisibleChanged;
			this.listView.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(this.ListView_ScrollChanged));
		}

		private void ListView_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (e.WidthChanged && this.listView.View is GridView GridView)
			{
				double Width = this.listView.ActualWidth - SystemParameters.VerticalScrollBarWidth - 8;
				int i, c = GridView.Columns.Count - 1;

				for (i = 0; i < c; i++)
					Width -= GridView.Columns[i].ActualWidth;

				GridView.Columns[c].Width = Math.Max(Width, minLastColumnWidth);
			}
		}

		private void ListView_ScrollChanged(object sender, ScrollChangedEventArgs e)
		{
			if (e.OriginalSource is not ScrollViewer ScrollViewer || ScrollViewer.TemplatedParent != this.listView)
				return;     // Column headers have a scroll viewer of their own.

			this.scrollViewer = ScrollViewer;

			if (e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 1)
				this.atEnd = true;
			else if (e.VerticalChange < 0)
				this.atEnd = false;
		}

		private void ListView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
		{
			// Items cannot be scrolled into view while the list view is hidden, for instance when another tab is selected.

			if (this.listView.IsVisible)
				this.listView.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(this.ScrollToEnd));
		}

		/// <summary>
		/// Adds an item to the list view. It is shown about 100 ms later, together with other items added in the meantime. The GUI
		/// is thereby not updated more than ten times a second, regardless of how many items are added.
		/// </summary>
		/// <param name="Item">Item to add.</param>
		public void Add(T Item)
		{
			lock (this.pendingItems)
			{
				this.pendingItems.Add(Item);

				if (this.updatePending)
					return;

				this.updatePending = true;
			}

			Task.Delay(100).ContinueWith((_) =>
				this.listView.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(this.AddPendingItems)), TaskScheduler.Default);
		}

		private void AddPendingItems()
		{
			T[] Items;

			lock (this.pendingItems)
			{
				Items = this.pendingItems.Count <= this.maxCount ? [.. this.pendingItems] : [.. this.pendingItems[^this.maxCount..]];
				this.pendingItems.Clear();
				this.updatePending = false;
			}

			int NrToRemove = this.listView.Items.Count + Items.Length - this.maxCount;

			if (this.atEnd || NrToRemove >= this.maxCount)
			{
				while (NrToRemove-- > 0 && this.listView.Items.Count > 0)
					this.listView.Items.RemoveAt(0);
			}

			foreach (T Item in Items)
				this.listView.Items.Add(Item);

			this.ScrollToEnd();
		}

		private void ScrollToEnd()
		{
			if (this.atEnd)
				this.scrollViewer?.ScrollToEnd();
		}

		/// <summary>
		/// Removes an item from the list view. Has to be called from the GUI thread.
		/// </summary>
		/// <param name="Item">Item to remove.</param>
		public void Remove(T Item)
		{
			this.listView.Items.Remove(Item);
		}

		/// <summary>
		/// Removes all items from the list view. Has to be called from the GUI thread.
		/// </summary>
		public void Clear()
		{
			lock (this.pendingItems)
			{
				this.pendingItems.Clear();
			}

			this.listView.Items.Clear();
			this.atEnd = true;
		}
	}
}
