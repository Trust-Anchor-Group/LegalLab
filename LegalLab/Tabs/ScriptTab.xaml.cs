using LegalLab.Models.Script;
using System.Windows.Controls;
using System.Windows.Input;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for ScriptTab.xaml
	/// </summary>
	public partial class ScriptTab : UserControl
	{
		public ScriptTab()
		{
			this.InitializeComponent();
		}

		private void InputPreviewKeyDown(object sender, KeyEventArgs e)
		{
			(this.DataContext as ScriptModel)?.InputPreviewKeyDown(e);
		}
	}
}
