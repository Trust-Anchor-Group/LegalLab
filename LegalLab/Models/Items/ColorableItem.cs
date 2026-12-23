using System.Windows.Media;

namespace LegalLab.Models.Items
{
	/// <summary>
	/// Abstract base class for selectable colorable item.
	/// From the IoTGateway project, with permission.
	/// </summary>
	/// <param name="Foreground">Foreground brush. Has to be frozen, as items are created by other threads than the GUI thread.</param>
	/// <param name="Background">Background brush. Has to be frozen, as items are created by other threads than the GUI thread.</param>
	public abstract class ColorableItem(Brush Foreground, Brush Background)
		: SelectableItem
	{
		private readonly Brush foreground = Foreground;
		private readonly Brush background = Background;

		/// <summary>
		/// Foreground brush
		/// </summary>
		public Brush Foreground => this.foreground;

		/// <summary>
		/// Background brush
		/// </summary>
		public Brush Background => this.background;
	}
}
