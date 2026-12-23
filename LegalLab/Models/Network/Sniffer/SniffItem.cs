using LegalLab.Models.Items;
using System;
using System.Windows.Media;

namespace LegalLab.Models.Network.Sniffer
{
	public enum SniffItemType
	{
		DataReceived,
		DataTransmitted,
		TextReceived,
		TextTransmitted,
		Information,
		Warning,
		Error,
		Exception
	}

	/// <summary>
	/// Represents one item in a sniffer output.
	/// From the IoTGateway project, with permission.
	/// </summary>
	/// <param name="Timestamp">Timestamp of event.</param>
	/// <param name="Type">Type of sniff record.</param>
	/// <param name="Message">Message</param>
	/// <param name="Data">Optional binary data.</param>
	/// <param name="Foreground">Foreground brush</param>
	/// <param name="Background">Background brush</param>
	/// <param name="Sniffer">Sniffer owning the item.</param>
	public class SniffItem(DateTime Timestamp, SniffItemType Type, string Message,
		byte[] Data, Brush Foreground, Brush Background, ListViewSniffer Sniffer)
		: ColorableItem(Foreground, Background)
	{
		private readonly SniffItemType type = Type;
		private readonly DateTime timestamp = Timestamp;
		private readonly string message = Message;
		private readonly byte[] data = Data;
		private readonly ListViewSniffer sniffer = Sniffer;

		/// <summary>
		/// Timestamp of event.
		/// </summary>
		public DateTime Timestamp => this.timestamp;

		/// <summary>
		/// Sniff item type.
		/// </summary>
		public SniffItemType Type => this.type;

		/// <summary>
		/// Time of day of event, as a string.
		/// </summary>
		public string Time => this.timestamp.ToLongTimeString();

		/// <summary>
		/// Message
		/// </summary>
		public string Message => this.message;

		/// <summary>
		/// Optional binary data.
		/// </summary>
		public byte[] Data => this.data;

		/// <summary>
		/// Sniffer owning the item.
		/// </summary>
		public ListViewSniffer Sniffer => this.sniffer;

		/// <inheritdoc/>
		protected override void OnDeselected()
		{
			base.OnDeselected();
			this.sniffer?.RaiseSelectionChanged();
		}

		/// <inheritdoc/>
		protected override void OnSelected()
		{
			base.OnSelected();
			this.sniffer?.RaiseSelectionChanged();
		}
	}
}
