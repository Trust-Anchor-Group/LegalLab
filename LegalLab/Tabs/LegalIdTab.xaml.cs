using LegalLab.Models.Items;
using System.Windows.Controls;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for LegalIdTab.xaml
	/// </summary>
	public partial class LegalIdTab : UserControl
	{
		public LegalIdTab()
		{
			this.InitializeComponent();

			this.IdentityListView.SelectionChanged += SelectableItem.List_SelectionChanged;
		}
	}
}
