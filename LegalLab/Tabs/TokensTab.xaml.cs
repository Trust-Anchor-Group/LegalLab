using LegalLab.Models.Items;
using System.Windows.Controls;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for TokensTab.xaml
	/// </summary>
	public partial class TokensTab : UserControl
	{
		public TokensTab()
		{
			this.InitializeComponent();

			this.TokenListView.SelectionChanged += SelectableItem.List_SelectionChanged;
		}
	}
}
