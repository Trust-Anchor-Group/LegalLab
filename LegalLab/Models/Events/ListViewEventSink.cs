using LegalLab.Models.Items;
using System.Threading.Tasks;
using Waher.Events;

namespace LegalLab.Models.Events
{
	/// <summary>
	/// Event Sink, that outputs items to a ListView control.
	/// From the IoTGateway project, with permission.
	/// </summary>
	/// <param name="Items">Items shown in the ListView control.</param>
	public class ListViewEventSink(ItemFeed<LogItem> Items)
		: EventSink(string.Empty)
	{
		private readonly ItemFeed<LogItem> items = Items;

		public override Task Queue(Event Event)
		{
			this.items.Add(new LogItem(Event));
			return Task.CompletedTask;
		}
	}
}
