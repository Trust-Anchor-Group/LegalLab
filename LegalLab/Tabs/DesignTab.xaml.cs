using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using LegalLab.Models.Design;
using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Xml;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for DesignTab.xaml
	/// </summary>
	public partial class DesignTab : UserControl
	{
		private DesignModel model = null;

		public DesignTab()
		{
			// Register AvalonEdit Syntax Highlighting for Smart Contract Markdown documents:

			byte[] Bin = Waher.Runtime.IO.Resources.LoadResource(typeof(DesignModel).Namespace + ".AvalonExtensions.SmartContractMarkdown.xshd", typeof(App).Assembly);
			using MemoryStream ms = new(Bin);
			using XmlReader r = XmlReader.Create(ms);
			IHighlightingDefinition Def = HighlightingLoader.Load(r, HighlightingManager.Instance);
			HighlightingManager.Instance.RegisterHighlighting(Def.Name, [], Def);

			this.InitializeComponent();

			this.DataContextChanged += this.DesignTab_DataContextChanged;
		}

		private void DesignTab_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
		{
			if (this.model is not null)
				this.model.PropertyChanged -= this.Model_PropertyChanged;

			this.model = e.NewValue as DesignModel;

			if (this.model is not null)
			{
				this.model.PropertyChanged += this.Model_PropertyChanged;

				this.ShowHumanReadableMarkdown();
				this.ShowMachineReadableXml();
			}
		}

		private void Model_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			switch (e.PropertyName)
			{
				case nameof(DesignModel.HumanReadableMarkdown):
					this.ShowHumanReadableMarkdown();
					break;

				case nameof(DesignModel.MachineReadable):
					this.ShowMachineReadableXml();
					break;
			}
		}

		private void ShowHumanReadableMarkdown()
		{
			string Markdown = this.model.HumanReadableMarkdown;
			if (Markdown != this.HumanReadableMarkdownEditor.Text)
				this.HumanReadableMarkdownEditor.Text = Markdown;
		}

		private void ShowMachineReadableXml()
		{
			string Xml = this.model.MachineReadable;
			if (Xml != this.MachineReadableXmlEditor.Text)
				this.MachineReadableXmlEditor.Text = Xml;
		}

		private void OpenAiKey_PasswordChanged(object sender, RoutedEventArgs e)
		{
			if (this.model is not null)
				this.model.OpenAiKey = this.OpenAiKey.Password;
		}

		private void HumanReadableMarkdownEditor_TextChanged(object sender, EventArgs e)
		{
			if (this.model is not null)
				this.model.HumanReadableMarkdown = this.HumanReadableMarkdownEditor.Text;
		}

		private void MachineReadableXmlEditor_TextChanged(object sender, EventArgs e)
		{
			if (this.model is not null)
				this.model.MachineReadable = this.MachineReadableXmlEditor.Text;
		}
	}
}
