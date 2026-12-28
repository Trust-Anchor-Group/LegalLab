using LegalLab.Models.Items;
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Waher.Events;
using Waher.Networking.Sniffers;
using Waher.Networking.Sniffers.Model;

namespace LegalLab.Models.Network.Sniffer
{
	/// <summary>
	/// Sniffer, that outputs items to a ListView control.
	/// From the IoTGateway project, with permission.
	/// </summary>
	/// <param name="Items">Items shown in the ListView control.</param>
	public class ListViewSniffer(ItemFeed<SniffItem> Items)
		: SnifferBase("ListView sniffer")
	{
		private readonly ItemFeed<SniffItem> items = Items;

		public override BinaryPresentationMethod BinaryPresentationMethod => BinaryPresentationMethod.Hexadecimal;

		public void Add(SniffItem Item)
		{
			this.items.Add(Item);
		}

		public override Task Process(SnifferRxBinary Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.DataReceived,
				HexToString(Event.Data, Event.Offset, Event.Count),
				CloneSection(Event.Data, Event.Offset, Event.Count),
				Brushes.White, Brushes.Navy, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferTxBinary Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.DataTransmitted, 
				HexToString(Event.Data, Event.Offset, Event.Count), 
				CloneSection(Event.Data, Event.Offset, Event.Count),
				Brushes.Black, Brushes.White, this));
			
			return Task.CompletedTask;
		}

		internal static string HexToString(byte[] Data, int Offset, int Count)
		{
			StringBuilder Output = new();
			int i = 0;

			while (Count-- > 0)
			{
				byte b = Data[Offset++];

				if (i > 0)
					Output.Append(' ');

				Output.Append(b.ToString("X2"));

				i = (i + 1) & 31;
				if (i == 0)
					Output.AppendLine();
			}

			return Output.ToString().TrimEnd();
		}

		public override Task Process(SnifferRxText Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.TextReceived, 
				Event.Text, null, Brushes.White, Brushes.Navy, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferTxText Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.TextTransmitted, 
				Event.Text, null, Brushes.Black, Brushes.White, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferInformation Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.Information, 
				Event.Text, null, Brushes.Yellow, Brushes.DarkGreen, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferWarning Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.Warning, 
				Event.Text, null, Brushes.Black, Brushes.Yellow, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferError Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.Error, 
				Event.Text, null, Brushes.White, ColorableItem.ErrorBackground, this));

			return Task.CompletedTask;
		}

		public override Task Process(SnifferException Event, CancellationToken Cancel)
		{
			this.Add(new SniffItem(Event.Timestamp, SniffItemType.Exception, 
				Event.Text, null, Brushes.White, Brushes.DarkRed, this));

			return Task.CompletedTask;
		}

		public void RaiseSelectionChanged()
		{
			this.SelectionChanged.Raise(this, EventArgs.Empty);
		}

		/// <summary>
		/// Event raised when selection changed
		/// </summary>
		public event EventHandler SelectionChanged;
	}
}
