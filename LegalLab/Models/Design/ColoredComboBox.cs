using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace LegalLab.Models.Design
{
	/// <summary>
	/// Combo box that shows its background color. A normal combo box ignores its background color in Windows 8 and later.
	/// </summary>
	public class ColoredComboBox : ComboBox
	{
		private Border buttonBorder = null;

		/// <summary>
		/// Combo box that shows its background color. A normal combo box ignores its background color in Windows 8 and later.
		/// </summary>
		public ColoredComboBox()
			: base()
		{
		}

		/// <inheritdoc/>
		public override void OnApplyTemplate()
		{
			base.OnApplyTemplate();

			// The color is painted by the border of the button in the template. If a theme does not use these names, the combo box
			// looks as the theme wants it to look.

			ToggleButton Button = this.GetTemplateChild("toggleButton") as ToggleButton;
			Button?.ApplyTemplate();

			this.buttonBorder = Button?.Template?.FindName("templateRoot", Button) as Border;
			this.ShowBackground();
		}

		/// <inheritdoc/>
		protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
		{
			base.OnPropertyChanged(e);

			if (e.Property == BackgroundProperty)
				this.ShowBackground();
		}

		private void ShowBackground()
		{
			if (this.Background is null)
				this.buttonBorder?.ClearValue(Border.BackgroundProperty);	// Normal appearance
			else
				this.buttonBorder?.SetValue(Border.BackgroundProperty, this.Background);
		}
	}
}
