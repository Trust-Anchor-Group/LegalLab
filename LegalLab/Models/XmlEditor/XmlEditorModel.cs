using LegalLab.Extensions;
using LegalLab.Models.Script;
using Microsoft.Win32;
using SkiaSharp;
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using Waher.Content.Markdown;
using Waher.Content.Markdown.Model;
using Waher.Content.Markdown.Wpf;
using Waher.Events;
using Waher.Persistence;
using Waher.Runtime.Inventory;
using Waher.Runtime.IO;
using Waher.Script;
using Waher.Script.Graphs;

namespace LegalLab.Models.XmlEditor
{
	/// <summary>
	/// Interaction logic for the XML editor view.
	/// </summary>
	public class XmlEditorModel : PersistedModel
	{
		private readonly ScrollViewer scrollViewer;

		private readonly Property<string> xml;
		private readonly Property<string> fileName;
		private readonly Property<bool> changed;
		private readonly Property<object> visualization;
		private readonly Property<double> zoom;
		private readonly PersistedProperty<double> selectedZoom;
		private readonly PersistedProperty<double> editorWidth;

		private readonly Command newDocument;
		private readonly Command loadDocument;
		private readonly Command saveDocument;
		private readonly Command exportDatabase;

		private readonly SemaphoreSlim visualizing = new(1);
		private Timer timer = null;
		private int visualizationNr = 0;

		/// <summary>
		/// Interaction logic for the XML editor view.
		/// </summary>
		/// <param name="ScrollViewer">Scroll Viewer that will display visualization.</param>
		public XmlEditorModel(ScrollViewer ScrollViewer)
			: base()
		{
			this.scrollViewer = ScrollViewer;
			this.scrollViewer.SizeChanged += this.ScrollViewer_SizeChanged;

			this.xml = new Property<string>(nameof(this.Xml), string.Empty, this);
			this.fileName = new Property<string>(nameof(this.FileName), string.Empty, this);
			this.changed = new Property<bool>(nameof(this.Changed), false, this);
			this.visualization = new Property<object>(nameof(this.Visualization), null, this);
			this.zoom = new Property<double>(nameof(this.Zoom), 1, this);

			this.Add(this.selectedZoom = new PersistedProperty<double>("XML", nameof(this.SelectedZoom), true, 1, this));
			this.Add(this.editorWidth = new PersistedProperty<double>("XML", nameof(this.EditorWidth), true, 500, this));

			this.newDocument = new Command(this.ExecuteNewDocument);
			this.loadDocument = new Command(this.ExecuteLoadDocument);
			this.saveDocument = new Command(this.ExecuteSaveDocument);
			this.exportDatabase = new Command(this.ExecuteExportDatabase);
		}

		/// <summary>
		/// XML input
		/// </summary>
		public string Xml
		{
			get => this.xml.Value;
			set
			{
				this.xml.Value = value;
				this.ContentsChanged();
			}
		}

		/// <summary>
		/// Selected Visualization Zoom level
		/// </summary>
		public double SelectedZoom
		{
			get => this.selectedZoom.Value;
			set
			{
				this.selectedZoom.Value = value;
				this.CalcZoom();
			}
		}

		private void CalcZoom()
		{
			if (this.SelectedZoom > 0)
				this.Zoom = this.SelectedZoom;
			else if (this.Visualization is not FrameworkElement Element)
				this.Zoom = 1;
			else
			{
				// The size of an image is known, even if it has not been shown yet. The zoom is not changed, if the size is not known.

				double Width = double.IsNaN(Element.Width) ? Element.ActualWidth : Element.Width;
				double Height = double.IsNaN(Element.Height) ? Element.ActualHeight : Element.Height;

				if (Width > 0 && Height > 0 && this.scrollViewer.ActualWidth > 0 && this.scrollViewer.ActualHeight > 0)
					this.Zoom = Math.Min(this.scrollViewer.ActualWidth / Width, this.scrollViewer.ActualHeight / Height);
			}
		}

		private void ScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (this.SelectedZoom <= 0 && this.Visualization is Image)
				this.CalcZoom();
		}

		/// <summary>
		/// Visualization Zoom
		/// </summary>
		public double Zoom
		{
			get => this.zoom.Value;
			set => this.zoom.Value = value;
		}

		/// <summary>
		/// Visualization of XML input, if any.
		/// </summary>
		public object Visualization
		{
			get => this.visualization.Value;
			set
			{
				object Prev = this.visualization.Value;
				this.visualization.Value = value;

				if (Prev is IDisposable Disposable)
					Disposable.Dispose();
			}
		}

		private void ContentsChanged()
		{
			this.changed.Value = true;

			if (this.timer is not null)
			{
				this.timer.Dispose();
				this.timer = null;
			}

			this.timer = new Timer(this.UpdateVisualization, null, 1000, Timeout.Infinite);
		}

		public void UpdateVisualization()
		{
			this.UpdateVisualization(null);
		}

		private async void UpdateVisualization(object _)
		{
			try
			{
				int Nr = Interlocked.Increment(ref this.visualizationNr);

				// Visualizers may compare the document with the previous one. Documents are therefore visualized one at a time.

				await this.visualizing.WaitAsync();
				try
				{
					if (Nr != this.visualizationNr)
						return;     // The document has been changed again, while waiting.

					string Xml = this.Xml;
					Func<object> CreateVisualization = await Task.Run(() => PrepareVisualization(Xml));

					await MainWindow.UpdateGui(() =>
					{
						if (Nr == this.visualizationNr)
							this.ShowVisualization(CreateVisualization);

						return Task.CompletedTask;
					});
				}
				finally
				{
					this.visualizing.Release();
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		private void ShowVisualization(Func<object> CreateVisualization)
		{
			object Previous = this.Visualization;
			object Next;

			try
			{
				Next = CreateVisualization();
			}
			catch (Exception ex)
			{
				Next = CreateText(ex.Message, Brushes.Red, VerticalAlignment.Top);
			}

			if (Next != Previous)
			{
				this.Visualization = Next;

				// If images are scaled to fit, texts shown afterwards should still be readable.

				if (this.SelectedZoom <= 0 && (Next is TextBlock || (Previous is Image && Next is not Image)))
					this.Zoom = 1;
				else
					this.CalcZoom();
			}
		}

		/// <summary>
		/// Does everything that has to be done to visualize a document, except creating controls. It is not called by the GUI thread,
		/// as it can take time to parse and render large documents.
		/// </summary>
		/// <param name="Xml">XML document.</param>
		/// <returns>Method that creates the control visualizing the document. It will be called by the GUI thread.</returns>
		private static async Task<Func<object>> PrepareVisualization(string Xml)
		{
			if (string.IsNullOrWhiteSpace(Xml))
				return () => null;

			try
			{
				XmlDocument Doc = new()
				{
					PreserveWhitespace = true
				};

				Doc.LoadXml(Xml);

				IXmlVisualizer Visualizer = Types.FindBest<IXmlVisualizer, XmlDocument>(Doc);

				if (Visualizer is null)
					return () => CreateText("No visualizer available for this type of XML document.", null, VerticalAlignment.Center);

				Variables Variables = ScriptModel.Variables ?? [];
				object Visualization = await Visualizer.TransformXml(Doc, Variables);

				if (Visualization is PixelInformation Pixels)
					return ShowImage(Pixels);
				else if (Visualization is Graph Graph)
					return ShowImage(Graph.CreatePixels(Variables));
				else if (Visualization is SKImage Image)
				{
					Pixels = PixelInformation.FromImage(Image);
					Image.Dispose();
					return ShowImage(Pixels);
				}
				else if (Visualization is MarkdownDocument Markdown)
				{
					string Xaml = await Markdown.GenerateXAML();
					return () => XamlReader.Parse(Xaml);
				}
				else if (Visualization is string s)
					return () => CreateText(s, null, VerticalAlignment.Center);
				else
					return () => Visualization;
			}
			catch (Exception ex)
			{
				StringBuilder sb = new();

				if (ex is XmlException XmlException)
				{
					sb.Append("Line: ");
					sb.AppendLine(XmlException.LineNumber.ToString());
					sb.Append("Position: ");
					sb.AppendLine(XmlException.LinePosition.ToString());
					sb.AppendLine();
				}

				sb.Append(ex.Message);

				return () => CreateText(sb.ToString(), Brushes.Red, VerticalAlignment.Top);
			}
		}

		private static TextBlock CreateText(string Text, Brush Color, VerticalAlignment VerticalAlignment)
		{
			TextBlock Result = new()
			{
				Text = Text,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment
			};

			if (Color is not null)
				Result.Foreground = Color;

			return Result;
		}

		private static Func<object> ShowImage(PixelInformation Pixels)
		{
			BitmapImage BitmapImage = Pixels.EncodeAsPng().ToBitmapImage();

			return () => new Image()
			{
				Source = BitmapImage,
				Width = Pixels.Width,
				Height = Pixels.Height
			};
		}

		/// <summary>
		/// File Name
		/// </summary>
		public string FileName
		{
			get => this.fileName.Value;
			set => this.fileName.Value = value;
		}

		/// <summary>
		/// If the contents has been changed.
		/// </summary>
		public bool Changed
		{
			get => this.changed.Value;
			set => this.changed.Value = value;
		}

		/// <summary>
		/// File Name
		/// </summary>
		public double EditorWidth
		{
			get => this.editorWidth.Value;
			set
			{
				this.editorWidth.Value = Math.Max(value, 50);
				this.CalcZoom();
			}
		}

		/// <summary>
		/// Starts the model.
		/// </summary>
		public override Task Start()
		{
			MainWindow.currentInstance.XmlEditorTab.DataContext = this;
			return base.Start();
		}

		/// <summary>
		/// Command for creating a new document.
		/// </summary>
		public ICommand NewDocument => this.newDocument;

		/// <summary>
		/// Creates a new document.
		/// </summary>
		public async Task ExecuteNewDocument()
		{
			if (!this.Changed || await this.CanContinue())
			{
				this.Xml = string.Empty;
				this.FileName = string.Empty;
				this.Changed = false;
			}
		}

		private async Task<bool> CanContinue()
		{
			if (this.Changed)
			{
				switch (await MainWindow.MessageBox("Do you want to save your unsaved changes?",
					"Confirm", MessageBoxButton.YesNoCancel, MessageBoxImage.Question))
				{
					case MessageBoxResult.Yes:
						return await this.SaveXml();

					case MessageBoxResult.No:
						return true;

					case MessageBoxResult.Cancel:
					default:
						return false;
				}
			}
			else
				return true;
		}

		/// <summary>
		/// Command for loading an existing document.
		/// </summary>
		public ICommand LoadDocument => this.loadDocument;

		/// <summary>
		/// Loads an existing document.
		/// </summary>
		public async Task ExecuteLoadDocument()
		{
			try
			{
				if (!await this.CanContinue())
					return;

				OpenFileDialog Dialog = new()
				{
					AddExtension = true,
					CheckFileExists = true,
					CheckPathExists = true,
					DefaultExt = "xml",
					FileName = this.FileName,
					Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*",
					Title = "Load XML File"
				};

				bool? Result = Dialog.ShowDialog(MainWindow.currentInstance);
				if (Result.HasValue && Result.Value)
				{
					this.Xml = await Files.ReadAllTextAsync(Dialog.FileName);
					this.FileName = Dialog.FileName;
					this.Changed = false;
				}
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
		}

		/// <summary>
		/// Command for saving a document.
		/// </summary>
		public ICommand SaveDocument => this.saveDocument;

		/// <summary>
		/// Saves a document.
		/// </summary>
		public async Task ExecuteSaveDocument()
		{
			await this.SaveXml();
		}

		/// <summary>
		/// Saves the document.
		/// </summary>
		/// <returns>If the document was saved. It is not saved, if the user cancels, or if an error occurs.</returns>
		private async Task<bool> SaveXml()
		{
			try
			{
				SaveFileDialog Dialog = new()
				{
					AddExtension = true,
					CheckFileExists = false,
					CheckPathExists = true,
					CreatePrompt = false,
					DefaultExt = "xml",
					FileName = this.FileName,
					Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*",
					OverwritePrompt = true,
					Title = "Save XML File"
				};

				bool? Result = Dialog.ShowDialog(MainWindow.currentInstance);
				if (!Result.HasValue || !Result.Value)
					return false;

				string Xml = this.Xml;

				await Files.WriteAllTextAsync(Dialog.FileName, Xml);

				this.FileName = Dialog.FileName;

				if (this.Xml == Xml)
					this.Changed = false;

				return true;
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
				return false;
			}
		}

		/// <summary>
		/// Command for exporting the database.
		/// </summary>
		public ICommand ExportDatabase => this.exportDatabase;

		/// <summary>
		/// Exports the database to XML, which is shown in the editor.
		/// </summary>
		public async Task ExecuteExportDatabase()
		{
			try
			{
				if (!await this.CanContinue())
					return;

				MainWindow.MouseHourglass();
				try
				{
					this.Xml = await Task.Run(async () =>
					{
						StringBuilder sb = new();

						using (XmlDatabaseExport Output = new(sb, true, 256))
						{
							await Database.Export(Output);
						}

						return sb.ToString();
					});

					this.Changed = false;
				}
				finally
				{
					MainWindow.MouseDefault();
				}
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
		}

	}
}
