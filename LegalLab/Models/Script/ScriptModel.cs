using LegalLab.Extensions;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Waher.Content.Markdown;
using Waher.Content.Markdown.Rendering;
using Waher.Content.Markdown.Wpf;
using Waher.Events;
using Waher.Script;
using Waher.Script.Abstraction.Elements;
using Waher.Script.Exceptions;
using Waher.Script.Graphs;
using Waher.Script.Objects;
using Waher.Script.Objects.Matrices;

namespace LegalLab.Models.Script
{
	/// <summary>
	/// Interaction logic for the script view.
	/// From the IoTGateway project, with permission.
	/// </summary>
	public class ScriptModel : Model, IDisposable
	{
		private const int maxPendingOutput = 1000;

		private static readonly Variables variables = [];

		private readonly Property<string> referenceUri;
		private readonly Property<string> input;

		private readonly List<string> pendingOutput = [];
		private readonly StackPanel historyPanel;
		private readonly ScrollViewer historyScrollViewer;
		private readonly TextBox inputEdit;
		private bool outputUpdatePending = false;

		/// <summary>
		/// Interaction logic for the script view.
		/// From the IoTGateway project, with permission.
		/// </summary>
		/// <param name="HistoryPanel">History panel</param>
		/// <param name="InputEdit">Input editor.</param>
		public ScriptModel(StackPanel HistoryPanel, TextBox InputEdit)
		{
			this.referenceUri = new Property<string>(nameof(this.ReferenceUri), "https://lab.tagroot.io/Script.md", this);
			this.input = new Property<string>(nameof(this.Input), string.Empty, this);

			this.historyPanel = HistoryPanel;
			this.historyScrollViewer = (ScrollViewer)HistoryPanel.Parent;
			this.inputEdit = InputEdit;

			variables.ConsoleOut = new PrintOutput(this);
		}

		/// <summary>
		/// URI to reference documentation.
		/// </summary>
		public string ReferenceUri
		{
			get => this.referenceUri.Value;
			set => this.referenceUri.Value = value;
		}

		/// <summary>
		/// Script input
		/// </summary>
		public string Input
		{
			get => this.input.Value;
			set => this.input.Value = value;
		}

		/// <summary>
		/// Current set of variables.
		/// </summary>
		public static Variables Variables => variables;

		/// <summary>
		/// Event handler for the input PreviewKeyDown event.
		/// </summary>
		public void InputPreviewKeyDown(KeyEventArgs e)
		{
			try
			{
				if (e.Key == Key.Enter)
				{
					if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
					{
						this.ExecuteButton_Click(this, e);
						e.Handled = true;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				MainWindow.ErrorBox(ex.Message);
			}
		}

		private void ExecuteButton_Click(object sender, RoutedEventArgs e)
		{
			Waher.Script.Expression Exp;
			TextBlock ScriptBlock;
			UIElement ResultBlock = null;

			try
			{
				if (string.IsNullOrWhiteSpace(this.Input))
					return;

				Exp = new Waher.Script.Expression(this.Input);

				ScriptBlock = new TextBlock()
				{
					Text = this.Input,
					FontFamily = new FontFamily("Courier New"),
					TextWrapping = TextWrapping.Wrap
				};

				ScriptBlock.PreviewMouseDown += this.TextBlock_PreviewMouseDown;

				this.ShowPendingOutput();   // Text already printed is shown above the new script.
				this.historyPanel.Children.Add(ScriptBlock);
				this.historyScrollViewer.ScrollToBottom();

				this.Input = string.Empty;
			}
			catch (Exception ex)
			{
				ex = Log.UnnestException(ex);
				MainWindow.ErrorBox(ex.Message);
				return;
			}

			Task.Run(async () =>
			{
				try
				{
					IElement Ans;

					async Task ShowResult(IElement Result)
					{
						Func<UIElement> CreateBlock = await this.RenderResult(Result);

						await MainWindow.UpdateGui(() =>
						{
							ResultBlock = this.ShowResult(ScriptBlock, ResultBlock, CreateBlock);
							return Task.CompletedTask;
						});
					}

					Task Preview(object sender2, PreviewEventArgs e2)
					{
						return ShowResult(e2.Preview);
					}

					variables.OnPreview += Preview;
					try
					{
						Ans = await Exp.Root.EvaluateAsync(variables);
					}
					catch (ScriptReturnValueException ex)
					{
						Ans = ex.ReturnValue;
					}
					catch (Exception ex)
					{
						Ans = new ObjectValue(ex);
					}
					finally
					{
						variables.OnPreview -= Preview;
					}

					variables["Ans"] = Ans;

					await ShowResult(Ans);
				}
				catch (Exception ex)
				{
					ex = Log.UnnestException(ex);
					await MainWindow.MessageBox(ex.Message, "Unable to parse script.", MessageBoxButton.OK, MessageBoxImage.Error);
				}
			});
		}

		/// <summary>
		/// Renders a result. Rendering graphs and tables may take time. It is therefore done by the thread executing the script,
		/// and not by the GUI thread.
		/// </summary>
		/// <param name="Result">Result to render.</param>
		/// <returns>Method that creates the block showing the result. It has to be called from the GUI thread.</returns>
		private async Task<Func<UIElement>> RenderResult(IElement Result)
		{
			try
			{
				if (Result is Graph G)
				{
					PixelInformation Pixels = G.CreatePixels(variables, out object[] States);
					return this.RenderImage(Pixels, G, States);
				}
				else if (Result.AssociatedObjectValue is SKImage Img)
					return this.RenderImage(PixelInformation.FromImage(Img), null, null);
				else if (Result.AssociatedObjectValue is Exception ex)
					return () => this.CreateErrorBlock(ex);
				else if (Result.AssociatedObjectValue is ObjectMatrix M && M.ColumnNames is not null)
				{
					StringBuilder Markdown = new();

					foreach (string s2 in M.ColumnNames)
					{
						Markdown.Append("| ");
						Markdown.Append(MarkdownDocument.Encode(s2));
					}

					Markdown.AppendLine(" |");

					foreach (string _ in M.ColumnNames)
						Markdown.Append("|---");

					Markdown.AppendLine("|");

					int x, y;

					for (y = 0; y < M.Rows; y++)
					{
						for (x = 0; x < M.Columns; x++)
						{
							Markdown.Append("| ");

							object Item = M.GetElement(x, y).AssociatedObjectValue;
							if (Item is not null)
							{
								if (Item is not string s2)
									s2 = Waher.Script.Expression.ToExpressionString(Item);

								s2 = s2.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "<br/>");
								Markdown.Append(MarkdownDocument.Encode(s2));
							}
						}

						Markdown.AppendLine(" |");
					}

					MarkdownDocument Doc = await MarkdownDocument.CreateAsync(Markdown.ToString(), GetMarkdownSettings());
					string XAML = await Doc.GenerateXAML(GetXamlSettings());

					return () => (UIElement)XamlReader.Parse(XAML);
				}
				else
				{
					string s = Result.ToString();
					return () => this.CreateTextBlock(s, Colors.Red, FontWeights.Normal);
				}
			}
			catch (Exception ex)
			{
				return () => this.CreateErrorBlock(ex);
			}
		}

		private Func<UIElement> RenderImage(PixelInformation Pixels, Graph Graph, object[] States)
		{
			byte[] Bin = Pixels.EncodeAsPng();
			BitmapImage BitmapImage = Bin.ToBitmapImage();

			return () => this.CreateImageBlock(BitmapImage, Bin, Pixels.Width, Pixels.Height, Graph, States);
		}

		/// <summary>
		/// Shows a result below the script. Has to be called from the GUI thread.
		/// </summary>
		/// <param name="ScriptBlock">Block showing the script.</param>
		/// <param name="PreviewBlock">Block showing a preview of the result, if any. It is replaced by the result.</param>
		/// <param name="CreateBlock">Method that creates the block showing the result.</param>
		/// <returns>Block showing the result.</returns>
		private UIElement ShowResult(TextBlock ScriptBlock, UIElement PreviewBlock, Func<UIElement> CreateBlock)
		{
			UIElement ResultBlock;

			try
			{
				ResultBlock = CreateBlock();
			}
			catch (Exception ex)
			{
				ResultBlock = this.CreateErrorBlock(ex);
			}

			if (PreviewBlock is not null)
				this.historyPanel.Children.Remove(PreviewBlock);

			this.AddBlocks(this.historyPanel.Children.IndexOf(ScriptBlock) + 1, ResultBlock);

			return ResultBlock;
		}

		public static MarkdownSettings GetMarkdownSettings()
		{
			return new MarkdownSettings(null, false);
		}

		public static HtmlSettings GetHtmlSettings()
		{
			return new HtmlSettings()
			{
				XmlEntitiesOnly = true
			};
		}

		public static XamlSettings GetXamlSettings()
		{
			return new XamlSettings()
			{
				TableCellRowBackgroundColor1 = "#20404040",
				TableCellRowBackgroundColor2 = "#10808080",
				CodeBlockBackgroundColor = "LightYellow"
			};
		}

		private TextBlock CreateErrorBlock(Exception ex)
		{
			ex = Log.UnnestException(ex);

			if (ex is AggregateException ex2)
			{
				StringBuilder sb = new();

				foreach (Exception ex3 in ex2.InnerExceptions)
				{
					if (sb.Length > 0)
						sb.AppendLine();

					sb.Append(ex3.Message);
				}

				return this.CreateTextBlock(sb.ToString(), Colors.Red, FontWeights.Bold);
			}
			else
				return this.CreateTextBlock(ex.Message, Colors.Red, FontWeights.Bold);
		}

		private TextBlock CreateTextBlock(string s, Color cl, FontWeight Weight)
		{
			TextBlock TextBlock = new()
			{
				Text = s,
				FontFamily = new FontFamily("Courier New"),
				Foreground = new SolidColorBrush(cl),
				TextWrapping = TextWrapping.Wrap,
				FontWeight = Weight
			};

			TextBlock.PreviewMouseDown += this.TextBlock_PreviewMouseDown;

			return TextBlock;
		}

		private void AddBlocks(int Index, params UIElement[] Blocks)
		{
			bool AtEnd = this.historyScrollViewer.VerticalOffset >= this.historyScrollViewer.ScrollableHeight - 1;

			foreach (UIElement Block in Blocks)
				this.historyPanel.Children.Insert(Index++, Block);

			if (AtEnd)
				this.historyScrollViewer.ScrollToBottom();      // Otherwise, the user is viewing earlier results.
		}

		private void TextBlock_PreviewMouseDown(object sender, MouseButtonEventArgs e)
		{
			this.Input = ((TextBlock)sender).Text;
			this.inputEdit.Focus();
			e.Handled = true;
		}

		private Image CreateImageBlock(BitmapImage BitmapImage, byte[] Bin, int Width, int Height, Graph Graph, object[] States)
		{
			Image ImageBlock = new()
			{
				Source = BitmapImage,
				Width = Width,
				Height = Height,
				Tag = new Tuple<byte[], int, int, Graph, object[]>(Bin, Width, Height, Graph, States)
			};

			ImageBlock.PreviewMouseDown += this.ImageBlock_PreviewMouseDown;

			return ImageBlock;
		}

		private void ImageBlock_PreviewMouseDown(object sender, MouseButtonEventArgs e)
		{
			Image ImageBlock = (Image)sender;

			if (e.ChangedButton == MouseButton.Left)
			{
				Point P = e.GetPosition(ImageBlock);
				string Script;

				if (ImageBlock.Tag is Tuple<byte[], int, int, Graph, object[]> Image && Image.Item4 != null && Image.Item5 != null)
				{
					double X = ((double)P.X) * Image.Item2 / ImageBlock.ActualWidth;
					double Y = ((double)P.Y) * Image.Item3 / ImageBlock.ActualHeight;

					Script = Image.Item4.GetBitmapClickScript(X, Y, Image.Item5);
				}
				else
					Script = "[" + P.X.ToString() + "," + P.Y.ToString() + "]";

				this.Input = Script;
				this.ExecuteButton_Click(this, e);
			}
		}

		/// <summary>
		/// Shows printed text. The method can be called from any thread. Text is collected, and shown about 100 ms later, so the GUI
		/// is not updated once for every text printed. If text is printed faster than it can be shown, the script has to wait.
		/// </summary>
		/// <param name="Output">Text to show.</param>
		internal void Print(string Output)
		{
			lock (this.pendingOutput)
			{
				while (this.pendingOutput.Count >= maxPendingOutput && !this.historyPanel.Dispatcher.CheckAccess())
					Monitor.Wait(this.pendingOutput);

				this.pendingOutput.Add(Output);

				if (this.outputUpdatePending)
					return;

				this.outputUpdatePending = true;
			}

			Task.Delay(100).ContinueWith((_) => MainWindow.UpdateGui(() =>
			{
				this.ShowPendingOutput();
				return Task.CompletedTask;
			}), TaskScheduler.Default);
		}

		private void ShowPendingOutput()
		{
			string[] Output;

			lock (this.pendingOutput)
			{
				Output = [.. this.pendingOutput];
				this.pendingOutput.Clear();
				this.outputUpdatePending = false;

				Monitor.PulseAll(this.pendingOutput);
			}

			if (Output.Length > 0)
			{
				this.AddBlocks(this.historyPanel.Children.Count,
					Array.ConvertAll(Output, (s) => this.CreateTextBlock(s, Colors.Blue, FontWeights.Normal)));
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			this.historyPanel.Children.Clear();
		}

		/// <summary>
		/// Starts the model.
		/// </summary>
		public override Task Start()
		{
			MainWindow.currentInstance.ScriptTab.DataContext = this;
			return base.Start();
		}
	}
}
