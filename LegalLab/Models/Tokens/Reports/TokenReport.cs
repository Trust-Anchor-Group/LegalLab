using LegalLab.Extensions;
using LegalLab.Tabs;
using NeuroFeatures;
using NeuroFeatures.EventArguments;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Imaging;

namespace LegalLab.Models.Tokens.Reports
{
	/// <summary>
	/// Abstract base class for token reports.
	/// </summary>
	public abstract class TokenReport(NeuroFeaturesClient Client, string TokenId)
		: IDelayedAction
	{
		private readonly string tokenId = TokenId;
		private int lastReportNr = 0;
		private int shownReportNr = 0;

		/// <summary>
		/// Report tab
		/// </summary>
		protected ReportTab tab;

		/// <summary>
		/// Refernce to the Neuro-Features client.
		/// </summary>
		protected readonly NeuroFeaturesClient client = Client;

		/// <summary>
		/// Token ID associated with the state-machine.
		/// </summary>
		public string TokenId => this.tokenId;

		/// <summary>
		/// Gets the title of report.
		/// </summary>
		/// <returns>Title</returns>
		public abstract Task<string> GetTitle();

		/// <summary>
		/// Gets the XAML for the report.
		/// </summary>
		/// <returns>String-representation of XAML of report.</returns>
		public abstract Task<string> GetReportXaml();

		/// <summary>
		/// Extracts, and decodes, the images in report XAML.
		/// </summary>
		/// <param name="Xaml">String-representation of XAML</param>
		/// <param name="DynamicImages">Images found in the report.</param>
		/// <returns>String-representation of XAML, with references to the images.</returns>
		private static string ExtractImages(string Xaml, List<DynamicImageRef> DynamicImages)
		{
			StringBuilder sb = new();
			int i = 0;
			int c = Xaml.Length;

			while (i < c)
			{
				Match M = dynamicImage.Match(Xaml, i);
				if (!M.Success)
				{
					sb.Append(Xaml[i..c]);
					i = c;
				}
				else
				{
					sb.Append(Xaml[i..M.Index]);
					i = M.Index + M.Length;

					sb.Append("<InlineUIContainer><Image Name=\"DynamicImage");
					sb.Append(DynamicImages.Count);
					sb.Append("\"/></InlineUIContainer>");

					DynamicImages.Add(new DynamicImageRef()
					{
						Border = M.Groups["Border"].Value,
						Width = M.Groups["Width"].Value,
						Height = M.Groups["Height"].Value,
						ContentType = M.Groups["ContentType"].Value,
						Source = Convert.FromBase64String(M.Groups["Base64"].Value).ToBitmapImage(),
						Alt = M.Groups["Alt"].Value
					});
				}
			}

			return sb.ToString();
		}

		/// <summary>
		/// Parses report XAML
		/// </summary>
		/// <param name="Xaml">String-representation of XAML</param>
		/// <param name="DynamicImages">Images referenced in the XAML.</param>
		/// <returns>Parsed XAML</returns>
		private static UIElement ParseReport(string Xaml, List<DynamicImageRef> DynamicImages)
		{
			object Parsed = Xaml.ParseSimple();

			if (Parsed is Panel Panel)
			{
				LinkedList<Panel> ToProcess = [];
				LinkedList<Image> Images = [];
				ToProcess.AddLast(Panel);

				while (ToProcess.First is not null)
				{
					Panel = ToProcess.First.Value;
					ToProcess.RemoveFirst();

					if (Panel.Children is not null)
					{
						foreach (UIElement Element in Panel.Children)
						{
							if (Element is Panel Panel2)
								ToProcess.AddLast(Panel2);
							else if (Element is Image Image)
								Images.AddLast(Image);
							else if (Element is TextBlock TextBlock)
							{
								if (TextBlock.Inlines is not null)
								{
									foreach (Inline Inline in TextBlock.Inlines)
									{
										if (Inline is InlineUIContainer Container &&
											Container.Child is Image Image2)
										{
											Images.AddLast(Image2);
										}
									}
								}
							}
						}
					}
				}

				foreach (Image Image in Images)
				{
					if (Image.Name.StartsWith("DynamicImage") &&
						int.TryParse(Image.Name[12..], out int Nr) &&
						Nr >= 0 && Nr < DynamicImages.Count)
					{
						DynamicImageRef Ref = DynamicImages[Nr];

						if (int.TryParse(Ref.Border, out int Border))
							Image.Margin = new Thickness(Border);

						if (int.TryParse(Ref.Width, out int Width))
							Image.Width = Width;

						if (int.TryParse(Ref.Height, out int Height))
							Image.Height = Height;

						if (!string.IsNullOrEmpty(Ref.Alt))
							Image.ToolTip = Ref.Alt;

						Image.Source = Ref.Source;
					}
				}
			}

			return (UIElement)Parsed;
		}

		private static readonly Regex dynamicImage = new("<!--<img(\\s+((border=[\"'](?'Border'\\d+)[\"'])|(width=[\"'](?'Width'\\d+)[\"'])|(height=[\"'](?'Height'\\d+)[\"'])|(alt=[\"'](?'Alt'[^\"']*)[\"'])|(src=[\"']data:(?'ContentType'\\w+\\/\\w+);base64,(?'Base64'[A-Za-z0-9+-\\/_=]+)[\"'])))*\\s*\\/>-->", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

		private class DynamicImageRef
		{
			public string Border;
			public string Width;
			public string Height;
			public string Alt;
			public string ContentType;
			public BitmapImage Source;
		}

		/// <summary>
		/// Method called when the underlying state-machine has changed state.
		/// </summary>
		/// <param name="Sender">Sender of event.</param>
		/// <param name="e">Event arguments.</param>
		public virtual Task OnNewState(object Sender, NewStateEventArgs e)
		{
			this.ScheduleUpdate();
			return Task.CompletedTask;
		}

		/// <summary>
		/// Method called when variables in the underlying state-machine have been updated.
		/// </summary>
		/// <param name="Sender">Sender of event.</param>
		/// <param name="e">Event arguments.</param>
		public virtual Task OnVariablesUpdated(object Sender, VariablesUpdatedEventArgs e)
		{
			this.ScheduleUpdate();
			return Task.CompletedTask;
		}

		private void ScheduleUpdate()
		{
			// An update that has been scheduled is not postponed, as the report would not be updated if the state-machine is
			// updated continuously.

			if (this.ScheduledFor == DateTime.MinValue)
				DelayedActions.Add(this, DateTime.Now.AddSeconds(1));
		}

		/// <summary>
		/// When action is scheduled.
		/// </summary>
		public DateTime ScheduledFor { get; set; }

		/// <summary>
		/// Method called when it is time to execute action.
		/// </summary>
		public async Task Action()
		{
			if (this.tab is not null)
				await this.GenerateReport(this.tab);
		}

		/// <summary>
		/// Generates the report. The GUI thread only creates the controls of the report.
		/// </summary>
		/// <param name="Tab">Report Tab</param>
		public async Task GenerateReport(ReportTab Tab)
		{
			int Nr = Interlocked.Increment(ref this.lastReportNr);

			this.tab = Tab;

			Func<UIElement> CreateReport = await Task.Run(this.PrepareReport);

			await MainWindow.CallOnGuiThread(() =>
			{
				if (Nr > this.shownReportNr)        // A later version of the report might have been generated faster.
				{
					this.shownReportNr = Nr;
					Tab.UpdateReport(CreateReport());
				}

				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Does everything that has to be done to generate the report, except creating controls. It is not called by the GUI thread.
		/// </summary>
		/// <returns>Method that creates the controls of the report. It will be called by the GUI thread.</returns>
		protected virtual async Task<Func<UIElement>> PrepareReport()
		{
			List<DynamicImageRef> DynamicImages = [];
			string Xaml = ExtractImages(await this.GetReportXaml(), DynamicImages);

			return () => ParseReport(Xaml, DynamicImages);
		}
	}
}
