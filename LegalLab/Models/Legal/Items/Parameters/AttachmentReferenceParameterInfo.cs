using LegalLab.Models.Design;
using System;
using System.Threading.Tasks;
using System.Windows.Controls;
using Waher.Networking.XMPP.Contracts;

namespace LegalLab.Models.Legal.Items.Parameters
{
	/// <summary>
	/// Contains information about a attachment reference parameter
	/// </summary>
	public class AttachmentReferenceParameterInfo : ParameterInfo
	{
		private readonly Property<string> contentType;
		private readonly Property<bool> required;
		private readonly Property<int?> maxSize;
		private readonly Property<int?> minSize;
		private readonly Property<int?> maxWidth;
		private readonly Property<int?> minWidth;
		private readonly Property<int?> maxHeight;
		private readonly Property<int?> minHeight;

		private AttachmentParameter attachmentParameter;


		/// <summary>
		/// Contains information about a attachment reference parameter
		/// </summary>
		/// <param name="Contract">Contract hosting the parameter</param>
		/// <param name="Parameter">Parameter</param>
		/// <param name="Control">Edit control</param>
		/// <param name="DesignModel">Design model</param>
		/// <param name="Parameters">Collection of parameters.</param>
		/// <param name="ContentTypeControl">Content-Type control</param>
		/// <param name="ContentTypeRegExControl">Content-Type regular expression control</param>
		/// <param name="MinSizeControl">Minimum size control</param>
		/// <param name="MaxSizeControl">Maximum size control</param>
		/// <param name="MinWidthControl">Minimum width control</param>
		/// <param name="MaxWidthControl">Maximum width control</param>
		/// <param name="MinHeightControl">Minimum height control</param>
		/// <param name="MaxHeightControl">Maximum height control</param>
		/// <param name="RequiredControl">Required control</param>
		public AttachmentReferenceParameterInfo(Contract Contract,
			AttachmentParameter Parameter, Control Control, DesignModel DesignModel,
			Property<AttachmentReferenceParameterInfo[]> Parameters)
			: base(Contract, Parameter, Control, DesignModel, Parameters)
		{
			this.attachmentParameter = Parameter;

			this.contentType = new Property<string>(nameof(this.ContentType), Parameter.ContentType, this);
			this.required = new Property<bool>(nameof(this.Required), Parameter.Required, this);
			this.minSize = new Property<int?>(nameof(this.MinSize), Parameter.MinSize, this);
			this.maxSize = new Property<int?>(nameof(this.MaxSize), Parameter.MaxSize, this);
			this.minWidth = new Property<int?>(nameof(this.MinWidth), Parameter.MinWidth, this);
			this.maxWidth = new Property<int?>(nameof(this.MaxWidth), Parameter.MaxWidth, this);
			this.minHeight = new Property<int?>(nameof(this.MinHeight), Parameter.MinHeight, this);
			this.maxHeight = new Property<int?>(nameof(this.MaxHeight), Parameter.MaxHeight, this);
		}

		/// <summary>
		/// Content-Type of expected attachment.
		/// </summary>
		public string ContentType
		{
			get => this.contentType.Value;
			set
			{
				this.attachmentParameter.ContentType = value;
				this.contentType.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Name of the referenced attachment.
		/// </summary>
		public bool Required
		{
			get => this.required.Value;
			set
			{
				this.attachmentParameter.Required = value;
				this.required.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Minimum size of expected attachment.
		/// </summary>
		public int? MinSize
		{
			get => this.minSize.Value;
			set
			{
				this.attachmentParameter.MinSize = value;
				this.minSize.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Maximum size of expected attachment.
		/// </summary>
		public int? MaxSize
		{
			get => this.maxSize.Value;
			set
			{
				this.attachmentParameter.MaxSize = value;
				this.maxSize.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Minimum width of expected attachment.
		/// </summary>
		public int? MinWidth
		{
			get => this.minWidth.Value;
			set
			{
				this.attachmentParameter.MinWidth = value;
				this.minWidth.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Maximum width of expected attachment.
		/// </summary>
		public int? MaxWidth
		{
			get => this.maxWidth.Value;
			set
			{
				this.attachmentParameter.MaxWidth = value;
				this.maxWidth.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Minimum height of expected attachment.
		/// </summary>
		public int? MinHeight
		{
			get => this.minHeight.Value;
			set
			{
				this.attachmentParameter.MinHeight = value;
				this.minHeight.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Maximum height of expected attachment.
		/// </summary>
		public int? MaxHeight
		{
			get => this.maxHeight.Value;
			set
			{
				this.attachmentParameter.MaxHeight = value;
				this.maxHeight.Value = value;
				this.Revalidate();
			}
		}

		/// <inheritdoc/>
		public override void SetValue(string Value)
		{
			throw new Exception("Attachment reference parameter cannot be set.");
		}

		/// <summary>
		/// Removes the parameter.
		/// </summary>
		public override Task ExecuteRemoveParameter()
		{
			this.designModel?.RemoveAttachmentReferenceParameter(this);
			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public override void ContractUpdated(Contract Contract)
		{
			base.ContractUpdated(Contract);
			this.attachmentParameter = this.Parameter as AttachmentParameter;
		}
	}
}
