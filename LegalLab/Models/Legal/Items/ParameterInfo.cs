using LegalLab.Extensions;
using LegalLab.Models.Design;
using LegalLab.Models.Items;
using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Waher.Content.Markdown;
using Waher.Events;
using Waher.Networking.XMPP.Contracts;
using Waher.Networking.XMPP.Contracts.HumanReadable;
using Waher.Script;

namespace LegalLab.Models.Legal.Items
{
	/// <summary>
	/// Contains information about a parameter
	/// </summary>
	public abstract class ParameterInfo : OrderedItem, INamedItem, ITranslatable
	{
		private readonly Property<string> name;
		protected readonly Property<object> @value;
		private readonly Property<string> expression;
		private readonly Property<string> guide;
		private readonly Property<ProtectionLevel> protection;
		private readonly Property<ParameterErrorReason?> errorReason;
		private readonly Property<string> errorText;

		private readonly Command removeParameter;
		protected readonly DesignModel designModel;

		private Parameter parameter;
		private Control control = null;
		private object description = null;
		private string descriptionAsMarkdown = null;
		private string language = null;
		private string errorMessage = null;

		/// <summary>
		/// Contains information about a parameter
		/// </summary>
		/// <param name="Contract">Contract hosting the parameter</param>
		/// <param name="Parameter">Parameter</param>
		/// <param name="Control">Edit control</param>
		/// <param name="DesignModel">Design model</param>
		/// <param name="Parameters">Collection of parameters.</param>
		public ParameterInfo(Contract Contract, Parameter Parameter, Control Control, 
			DesignModel DesignModel, IProperty Parameters)
			: base(Parameters)
		{
			this.parameter = Parameter;
			this.designModel = DesignModel;
			this.name = new Property<string>(nameof(this.Name), Parameter.Name, this);

			this.@value = new Property<object>(nameof(this.Value), Parameter.ObjectValue, this);
			this.expression = new Property<string>(nameof(this.Expression), Parameter.Expression, this);
			this.guide = new Property<string>(nameof(this.Guide), Parameter.Guide, this);
			this.protection = new Property<ProtectionLevel>(nameof(this.Protection), Parameter.Protection, this);
			this.errorReason = new Property<ParameterErrorReason?>(nameof(this.ErrorReason), Parameter.ErrorReason, this);
			this.errorText = new Property<string>(nameof(this.ErrorText), Parameter.ErrorText, this);

			this.Parameter = Parameter;
			this.Control = Control;
			this.Contract = Contract;
			this.designModel = DesignModel;

			this.removeParameter = new Command(this.CanExecuteRemoveParameter, this.ExecuteRemoveParameter);
		}

		/// <summary>
		/// Original parameter object in contract
		/// </summary>
		public Contract Contract
		{
			get;
			private set;
		}

		/// <summary>
		/// Original parameter object in contract
		/// </summary>
		public Parameter Parameter 
		{
			get => this.parameter;
			private set
			{
				if (this.parameter != value)
				{
					this.parameter = value;
					this.ParameterObjectUpdated();
				}
			}
		}

		/// <summary>
		/// Updates properties to match the values of the new parameter object.
		/// </summary>
		protected virtual void ParameterObjectUpdated()
		{
			this.@value.Value = this.parameter.ObjectValue;		// The parameter object already has the value, which can be null.
			this.ErrorReason = this.parameter.ErrorReason;
			this.ErrorText = this.parameter.ErrorText;
		}

		/// <summary>
		/// Generated control. The description of the parameter is shown in its tooltip.
		/// </summary>
		public Control Control
		{
			get => this.control;
			internal set
			{
				if (this.control is not null)
					this.control.ToolTipOpening -= this.Control_ToolTipOpening;

				this.control = value;

				if (this.control is not null)
				{
					this.control.ToolTip = this.Name;	// The event is only raised if there is a tooltip.
					this.control.ToolTipOpening += this.Control_ToolTipOpening;
				}
			}
		}

		/// <summary>
		/// Renders the tooltip when it is shown. All tooltips would have to be rendered every time a value changes, otherwise.
		/// </summary>
		private void Control_ToolTipOpening(object sender, ToolTipEventArgs e)
		{
			try
			{
				string Language = this.Language;
				string Error = string.IsNullOrEmpty(this.errorMessage) ? null : MarkdownDocument.Encode(this.errorMessage);
				object ToolTip = XamlExtensions.RenderSimple(() => this.Parameter.ToXAML(Language, this.Contract, Error)) ?? this.errorMessage;

				if (ToolTip is null)
					e.Handled = true;	// Nothing to show.
				else
					this.control.ToolTip = ToolTip;
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Shows if the value of the parameter is valid or not.
		/// </summary>
		/// <param name="ErrorMessage">Describes why the value is not valid, or null if it is valid.</param>
		/// <returns>If the status of the parameter has changed.</returns>
		internal bool ShowStatus(string ErrorMessage)
		{
			bool Changed = ErrorMessage != this.errorMessage;

			this.errorMessage = ErrorMessage;
			this.control.Background = ErrorMessage is null ? this.Protection.DefaultBrush() : Brushes.Salmon;

			return Changed;
		}

		/// <summary>
		/// Describes why the text entered by the user cannot be used as value, or null if it can.
		/// </summary>
		internal string InputError { get; set; }

		/// <summary>
		/// Describes why the value of the parameter is not valid. To be called after a failed validation.
		/// </summary>
		/// <returns>Error message.</returns>
		internal string GetErrorMessage()
		{
			StringBuilder Msg = new();

			Msg.Append("Parameter ");
			Msg.Append(this.Name);
			Msg.Append(" contains errors.");

			if (!string.IsNullOrEmpty(this.InputError))
			{
				Msg.Append(' ');
				Msg.Append(this.InputError);
			}
			else
			{
				if (this.ErrorReason.HasValue)
				{
					Msg.Append(" Reason: ");
					Msg.Append(this.ErrorReason.Value.ToString());
				}

				if (!string.IsNullOrEmpty(this.ErrorText))
				{
					Msg.Append(", Text: ");
					Msg.Append(this.ErrorText);
				}
			}

			return Msg.ToString();
		}

		/// <summary>
		/// Name
		/// </summary>
		public string Name
		{
			get => this.name.Value;
			set
			{
				this.Parameter.Name = value;
				this.name.Value = value;
			}
		}

		/// <summary>
		/// Language used for texts.
		/// </summary>
		public string Language
		{
			get => this.language ?? this.designModel?.Language ?? this.Contract.DefaultLanguage;
			internal set
			{
				this.language = value;
				this.LanguageChanged();
			}
		}

		/// <summary>
		/// Shows texts in the current language.
		/// </summary>
		internal virtual void LanguageChanged()
		{
			this.description = null;
			this.descriptionAsMarkdown = null;

			this.RaisePropertyChanged(nameof(this.DescriptionAsMarkdown));
			this.RaisePropertyChanged(nameof(this.Description));
		}

		/// <summary>
		/// Description (formatted) of the parameter. It is rendered when it is shown.
		/// </summary>
		public object Description
		{
			get
			{
				string Language = this.Language;
				return this.description ??= XamlExtensions.RenderSimple(() => this.Parameter.ToXAML(Language, this.Contract));
			}
		}

		/// <summary>
		/// Description, as Markdown
		/// </summary>
		public string DescriptionAsMarkdown
		{
			get
			{
				string Language = this.Language;
				return this.descriptionAsMarkdown ??= Task.Run(() => this.Parameter.ToMarkdown(Language, this.Contract, MarkdownType.ForEditing)).Result?.Trim() ?? string.Empty;
			}

			set
			{
				string Language = this.Language;
				HumanReadableText Text = Task.Run(() => value.ToHumanReadableText(Language)).Result;

				if (Text is null)
					this.Parameter.Descriptions = this.Parameter.Descriptions.Remove(Language);
				else
					this.Parameter.Descriptions = this.Parameter.Descriptions.Append(Text);

				this.descriptionAsMarkdown = value;
				this.description = null;

				this.RaisePropertyChanged(nameof(this.DescriptionAsMarkdown));
				this.RaisePropertyChanged(nameof(this.Description));
			}
		}

		/// <summary>
		/// Parameter value
		/// </summary>
		public virtual object Value
		{
			get => this.@value.Value;
			set
			{
				this.Parameter.SetValue(value);
				this.@value.Value = value;
			}
		}

		/// <summary>
		/// Error reason enumeration.
		/// </summary>
		public ParameterErrorReason? ErrorReason
		{
			get => this.errorReason.Value;
			set => this.errorReason.Value = value;
		}

		/// <summary>
		/// Error text specification, in case <see cref="ErrorReason"/> dictates so.
		/// </summary>
		public string ErrorText
		{
			get => this.errorText.Value;
			set => this.errorText.Value = value;
		}

		/// <summary>
		/// Optional Validation expression
		/// </summary>
		public string Expression
		{
			get => this.expression.Value;
			set
			{
				if (!string.IsNullOrEmpty(value))
				{
					Expression _ = new(value);
				}

				this.Parameter.Expression = value;
				this.expression.Value = value;

				this.Revalidate();
			}
		}

		/// <summary>
		/// Revalidates the parameter value, when all changes being made have been made.
		/// </summary>
		public void Revalidate()
		{
			this.designModel?.ParametersUpdated(false);
		}

		/// <summary>
		/// Method called when the parameter needs to be validated.
		/// </summary>
		public virtual async Task<bool> ValidateParameter(Variables Variables)
		{
			bool Result = await this.Parameter.IsParameterValid(Variables, this.ContractsClient);

			this.ErrorReason = this.Parameter.ErrorReason;
			this.ErrorText = this.Parameter.ErrorText;
			
			return Result;
		}

		/// <summary>
		/// Contracts client, or null if not connected.
		/// </summary>
		protected ContractsClient ContractsClient => this.designModel?.Network?.Legal?.Contracts;

		/// <summary>
		/// Guiding text.
		/// </summary>
		public string Guide
		{
			get => this.guide.Value;
			set
			{
				this.Parameter.Guide = value;
				this.guide.Value = value;
			}
		}

		/// <summary>
		/// Parameter protection level
		/// </summary>
		public ProtectionLevel Protection
		{
			get => this.protection.Value;
			set
			{
				this.Parameter.Protection = value;
				this.protection.Value = value;

				this.Revalidate();  // The background of the control shows the protection level.
			}
		}

		/// <summary>
		/// Protection levels
		/// </summary>
		public static string[] ProtectionLevels => Enum.GetNames(typeof(ProtectionLevel));

		/// <summary>
		/// Control for editing Minimum value
		/// </summary>
		public virtual object MinControl => null;

		/// <summary>
		/// Control for defining if Minimum value is included or not
		/// </summary>
		public virtual object MinIncludedControl => null;

		/// <summary>
		/// Control for editing Maximum value
		/// </summary>
		public virtual object MaxControl => null;

		/// <summary>
		/// Control for defining if Maximum value is included or not
		/// </summary>
		public virtual object MaxIncludedControl => null;

		/// <summary>
		/// Control for editing the Minimum length of the parameter
		/// </summary>
		public virtual Control MinLengthControl => null;

		/// <summary>
		/// Control for editing the Maximum length of the parameter
		/// </summary>
		public virtual Control MaxLengthControl => null;

		/// <summary>
		/// Control for editing a regular expression for validating parameter values.
		/// </summary>
		public virtual Control RegExControl => null;

		/// <summary>
		/// Remove parameter command
		/// </summary>
		public ICommand RemoveParameter => this.removeParameter;

		/// <summary>
		/// If the remove parameter command can be exeucted.
		/// </summary>
		/// <returns>If command can be executed.</returns>
		public bool CanExecuteRemoveParameter()
		{
			return this.designModel is not null;
		}

		/// <summary>
		/// Removes the parameter.
		/// </summary>
		public virtual Task ExecuteRemoveParameter()
		{
			this.designModel?.RemoveParameter(this);
			return Task.CompletedTask;
		}

		/// <summary>
		/// Sets the value.
		/// </summary>
		/// <param name="Value">Text representation of value.</param>
		public abstract void SetValue(string Value);

		/// <summary>
		/// Gets associated texts to translate.
		/// </summary>
		/// <param name="Language">Language to translate from.</param>
		/// <returns>Array of translatable texts, or null if none.</returns>
		public async Task<string[]> GetTranslatableTexts(string Language)
		{
			HumanReadableText Text = this.Parameter.Descriptions.Find(Language, null);
			if (Text is null)
				return null;
			else
				return [await Text.GenerateMarkdown(this.Contract, MarkdownType.ForEditing)];
		}

		/// <summary>
		/// Sets translated texts.
		/// </summary>
		/// <param name="Texts">Available translated texts.</param>
		/// <param name="Language">Language translated to.</param>
		public void SetTranslatableTexts(string[] Texts, string Language)
		{
			if (Texts.Length > 0)
				this.DescriptionAsMarkdown = Texts[0].Trim();
		}

		/// <summary>
		/// Called when the contract has been updated.
		/// </summary>
		/// <param name="Contract">Updated contract.</param>
		public virtual void ContractUpdated(Contract Contract)
		{
			this.Contract = Contract;

			foreach (Parameter P in Contract.Parameters)
			{
				if (P.Name == this.name.Value)
				{
					this.Parameter = P;
					break;
				}
			}
		}
	}
}
