using LegalLab.Models.Items;
using System.Windows.Controls;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for WalletTab.xaml
	/// </summary>
	public partial class WalletTab : UserControl
	{
		public WalletTab()
		{
			this.InitializeComponent();

			this.AccountEventListView.SelectionChanged += SelectableItem.List_SelectionChanged;
		}
	}
}
