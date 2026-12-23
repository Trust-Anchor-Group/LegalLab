using LegalLab.Models.XmlEditor;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace LegalLab.Tabs
{
	/// <summary>
	/// Interaction logic for XmlEditorTab.xaml
	/// </summary>
	public partial class XmlEditorTab : UserControl, ISelectableTab
	{
		private XmlEditorModel xmlEditorModel = null;
		private bool updatingFromModel = false;
		private bool updatingFromEditor = false;

		public XmlEditorTab()
		{
			this.InitializeComponent();

			this.DataContextChanged += this.XmlEditorTab_DataContextChanged;
			this.EditorPanel.SizeChanged += this.EditorPanel_SizeChanged;
		}

		private void XmlEditorTab_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
		{
			if (this.xmlEditorModel is not null)
				this.xmlEditorModel.PropertyChanged -= this.XmlEditorModel_PropertyChanged;

			this.xmlEditorModel = e.NewValue as XmlEditorModel;

			if (this.xmlEditorModel is not null)
				this.xmlEditorModel.PropertyChanged += this.XmlEditorModel_PropertyChanged;
		}

		private void EditorPanel_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			// ActualWidth does not get updated until after all events have been raised.

			if (e.WidthChanged && this.xmlEditorModel is not null)
			{
				this.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
				{
					this.xmlEditorModel.EditorWidth = this.EditorColumn.ActualWidth;
				});
			}
		}

		private void XmlEditorModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			switch (e.PropertyName)
			{
				case nameof(XmlEditorModel.Xml):
					if (!this.updatingFromEditor)
					{
						this.updatingFromModel = true;
						try
						{
							this.XmlEditor.Text = this.xmlEditorModel.Xml;
						}
						finally
						{
							this.updatingFromModel = false;
						}
					}
					break;
			}
		}

		private void XmlEditor_TextChanged(object sender, EventArgs e)
		{
			if (!this.updatingFromModel && this.xmlEditorModel is not null)
			{
				this.updatingFromEditor = true;
				try
				{
					this.xmlEditorModel.Xml = this.XmlEditor.Text;
				}
				finally
				{
					this.updatingFromEditor = false;
				}
			}
		}

		public void Selected()
		{
			this.xmlEditorModel?.UpdateVisualization();
		}
	}
}
