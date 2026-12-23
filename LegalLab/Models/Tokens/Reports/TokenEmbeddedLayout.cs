using LegalLab.Extensions;
using NeuroFeatures;
using SkiaSharp;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Waher.Script;

namespace LegalLab.Models.Tokens.Reports
{
	/// <summary>
	/// Represent the embedded layout of a token.
	/// </summary>
	public class TokenEmbeddedLayout(NeuroFeaturesClient Client, Token Token)
		: TokenReport(Client, Token.TokenId)
	{
		private readonly Token token = Token;

		/// <summary>
		/// Gets the title of report.
		/// </summary>
		/// <returns>Title</returns>
		public override Task<string> GetTitle() => Task.FromResult("Layout");

		/// <inheritdoc/>
		protected override async Task<Func<UIElement>> PrepareReport()
		{
			Variables Variables = [];
			using SKImage Image = await this.token.RenderEmbeddedLayout(Variables);
			using SKData Data = Image.Encode(SKEncodedImageFormat.Png, 100);
			BitmapImage BitmapImage = Data.ToArray().ToBitmapImage();

			return () => new Image()
			{
				Source = BitmapImage,
				Width = BitmapImage.Width,
				Height = BitmapImage.Height
			};
		}

		/// <summary>
		/// Gets the XAML for the report.
		/// </summary>
		/// <returns>String-representation of XAML of report.</returns>
		public override Task<string> GetReportXaml()
		{
			return Task.FromResult(string.Empty);
		}
	}
}
