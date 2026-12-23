using LegalLab.Extensions;
using LegalLab.Models.Design;
using System;
using System.Threading.Tasks;
using System.Windows.Controls;
using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Contracts;
using Waher.Networking.XMPP.Contracts.HumanReadable;

namespace LegalLab.Models.Legal.Items.Parameters
{
	/// <summary>
	/// Contains information about a contract reference parameter
	/// </summary>
	public class ContractReferenceParameterInfo : ParameterInfo
	{
		private readonly Property<string> contractId;
		private readonly Property<string> localName;
		private readonly Property<string> @namespace;
		private readonly Property<string> templateId;
		private readonly Property<string> provider;
		private readonly Property<string> creatorRole;
		private readonly Property<bool> required;

		private ContractReferenceParameter contractReferenceParameter;
		private object label = null;
		private string labelAsMarkdown = null;

		/// <summary>
		/// Contains information about a contract reference parameter
		/// </summary>
		/// <param name="Contract">Contract hosting the parameter</param>
		/// <param name="Parameter">Parameter</param>
		/// <param name="Control">Edit control</param>
		/// <param name="DesignModel">Design model</param>
		/// <param name="Parameters">Collection of parameters.</param>
		public ContractReferenceParameterInfo(Contract Contract, 
			ContractReferenceParameter Parameter, Control Control, DesignModel DesignModel,
			IProperty Parameters)
			: base(Contract, Parameter, Control, DesignModel, Parameters)
		{
			this.contractReferenceParameter = Parameter;

			this.contractId = new Property<string>(nameof(this.ContractId), Parameter.Value?.Value, this);
			this.localName = new Property<string>(nameof(this.LocalName), Parameter.LocalName, this);
			this.@namespace = new Property<string>(nameof(this.Namespace), Parameter.Namespace, this);
			this.templateId = new Property<string>(nameof(this.TemplateId), Parameter.TemplateId, this);
			this.provider = new Property<string>(nameof(this.Provider), Parameter.Provider, this);
			this.creatorRole = new Property<string>(nameof(this.CreatorRole), Parameter.CreatorRole, this);
			this.required = new Property<bool>(nameof(this.Required), Parameter.Required, this);
		}

		/// <summary>
		/// Label (formatted) of the parameter. It is rendered when it is shown.
		/// </summary>
		public object Label
		{
			get
			{
				string Language = this.Language;
				return this.label ??= XamlExtensions.RenderSimple(() => this.Contract.ToXAML(this.contractReferenceParameter.Labels, Language));
			}
		}

		/// <inheritdoc/>
		internal override void LanguageChanged()
		{
			this.label = null;
			this.labelAsMarkdown = null;

			this.RaisePropertyChanged(nameof(this.LabelAsMarkdown));
			this.RaisePropertyChanged(nameof(this.Label));

			base.LanguageChanged();
		}

		/// <summary>
		/// Label, as Markdown
		/// </summary>
		public string LabelAsMarkdown
		{
			get => this.labelAsMarkdown ??= this.Contract.ToMarkdown(this.contractReferenceParameter.Labels, this.Language, MarkdownType.ForEditing)?.Trim() ?? string.Empty;
			set
			{
				string Language = this.Language;
				Waher.Networking.XMPP.Contracts.HumanReadable.Label Label = Task.Run(() => value.ToHumanReadableLabel(Language)).Result;

				if (Label is null)
					this.contractReferenceParameter.Labels = this.contractReferenceParameter.Labels.Remove(Language);
				else
					this.contractReferenceParameter.Labels = this.contractReferenceParameter.Labels.Append(Label);

				this.labelAsMarkdown = value;
				this.label = null;

				this.RaisePropertyChanged(nameof(this.LabelAsMarkdown));
				this.RaisePropertyChanged(nameof(this.Label));
			}
		}

		/// <summary>
		/// ID of referenced contract.
		/// </summary>
		public string ContractId
		{
			get => this.contractId.Value;
			set
			{
				if (string.IsNullOrEmpty(value))
					this.contractId.Value = string.Empty;
				else if (!XmppClient.BareJidRegEx.IsMatch(value))
					throw new Exception("Invalid contract reference.");
				else
				{
					this.Parameter.SetValue(value);
					this.contractId.Value = value;
				}

				this.contractReferenceParameter.Value = value;
			}
		}

		/// <summary>
		/// Local name of root of machine-readable section.
		/// </summary>
		public string LocalName
		{
			get => this.localName.Value;
			set
			{
				this.contractReferenceParameter.LocalName = value;
				this.localName.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Namespace of root of machine-readable section.
		/// </summary>
		public string Namespace
		{
			get => this.@namespace.Value;
			set
			{
				this.contractReferenceParameter.Namespace = value;
				this.@namespace.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Contract ID of template used to create contract.
		/// </summary>
		public string TemplateId
		{
			get => this.templateId.Value;
			set
			{
				this.contractReferenceParameter.TemplateId = value;
				this.templateId.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Provider of contract.
		/// </summary>
		public string Provider
		{
			get => this.provider.Value;
			set
			{
				this.contractReferenceParameter.Provider = value;
				this.provider.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Role of creator of current contract, in referenced contract.
		/// </summary>
		public string CreatorRole
		{
			get => this.creatorRole.Value;
			set
			{
				this.contractReferenceParameter.CreatorRole = value;
				this.creatorRole.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// If property is required.
		/// </summary>
		public bool Required
		{
			get => this.required.Value;
			set
			{
				this.contractReferenceParameter.Required = value;
				this.required.Value = value;
				this.Revalidate();
			}
		}

		/// <inheritdoc/>
		public override void SetValue(string Value)
		{
			this.ContractId = Value;
		}

		/// <summary>
		/// Removes the parameter.
		/// </summary>
		public override Task ExecuteRemoveParameter()
		{
			this.designModel?.RemoveContractReferenceParameter(this);
			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public override void ContractUpdated(Contract Contract)
		{
			base.ContractUpdated(Contract);
			this.contractReferenceParameter = this.Parameter as ContractReferenceParameter;
		}
	}
}
