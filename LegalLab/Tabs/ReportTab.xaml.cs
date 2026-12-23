using LegalLab.Models.Tokens.Reports;
using System;
using System.Windows;
using System.Windows.Controls;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for ReportTab.xaml
	/// </summary>
	public partial class ReportTab : UserControl
	{
		public ReportTab(TokenReport Report)
		{
			this.Report = Report;

			this.InitializeComponent();

			this.ReportPanel.LayoutUpdated += this.ReportPanel_LayoutUpdated;
		}

		/// <summary>
		/// Reference to underlying report model.
		/// </summary>
		public TokenReport Report { get; }

		/// <summary>
		/// Updates the report displayed in the tab.
		/// </summary>
		/// <param name="Report">Parsed report</param>
		public void UpdateReport(UIElement Report)
		{
			this.ReportPanel.Children.Clear();

			if (Report is not null)
				this.ReportPanel.Children.Add(Report);

			this.ReportPanel.UpdateLayout();
		}

		private void ReportPanel_LayoutUpdated(object sender, EventArgs e)
		{
			if (this.ReportPanel.Children.Count == 0)
				return;

			// The width available to the report is not limited when it is measured. The width the report needs is therefore not
			// affected by the current scale, and the report can be enlarged again, when the window is.

			Thickness Margin = this.ReportPanel.Margin;
			double AvailableWidth = this.ReportScrollView.ViewportWidth - Margin.Left - Margin.Right;
			double ContentWidth = this.ReportPanel.Children[0].DesiredSize.Width;

			if (AvailableWidth > 0 && ContentWidth > 0)
			{
				double Scale = Math.Min(1.0, AvailableWidth / ContentWidth);

				if (Math.Abs(Scale - this.ReportScaleTransform.ScaleX) > 1e-6)
				{
					this.ReportScaleTransform.ScaleX = Scale;
					this.ReportScaleTransform.ScaleY = Scale;
				}
			}
		}
	}
}
