using LegalLab.Converters;
using LegalLab.Dialogs.AddLanguage;
using LegalLab.Extensions;
using LegalLab.Models.Items;
using LegalLab.Models.Legal;
using LegalLab.Models.Legal.Items;
using LegalLab.Models.Legal.Items.Parameters;
using LegalLab.Models.Network;
using LegalLab.Models.Standards;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml;
using TAG.Content.Microsoft;
using Waher.Content;
using Waher.Content.Xml;
using Waher.Events;
using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Contracts;
using Waher.Networking.XMPP.Contracts.HumanReadable;
using Waher.Runtime.Inventory;
using Waher.Runtime.Settings;
using Waher.Script;

namespace LegalLab.Models.Design
{
	/// <summary>
	/// Contract model
	/// </summary>
	[Singleton]
	public class DesignModel : ConnectionSensitiveModel, IPartsModel, ITranslatable
	{
		private const string defaultParameterDescription = "Enter parameter description as **Markdown**";
		private const string defaultParameterLabel = "Enter label as **Markdown**";
		private const int renderDelay = 250;	// Milliseconds

		private readonly Property<Waher.Content.Duration?> archiveOptional;
		private readonly Property<Waher.Content.Duration?> archiveRequired;
		private readonly Property<Waher.Content.Duration?> duration;
		private readonly Property<ContractVisibility> visibility;
		private readonly Property<ContractParts> partsMode;
		private readonly Property<string> language;
		private readonly Property<Iso__639_1.Record[]> languages;
		private readonly Property<DateTime?> signBefore;
		private readonly Property<DateTime?> signAfter;
		private readonly Property<string> contractId;
		private readonly Property<bool> parametersOk;
		private readonly Property<RoleInfo[]> roles;
		private readonly Property<PartInfo[]> parts;
		private readonly Property<ParameterInfo[]> parameters;
		private readonly Property<RoleReferenceParameterInfo[]> roleReferenceParameters;
		private readonly Property<ContractReferenceParameterInfo[]> contractReferenceParameters;
		private readonly Property<AttachmentReferenceParameterInfo[]> attachmentReferenceParameters;
		private readonly DelayedActionProperty<string> machineReadable;
		private readonly Property<string> forMachinesLocalName;
		private readonly Property<string> forMachinesNamespace;
		private readonly Property<XmlElement> forMachines;
		private readonly DelayedActionProperty<string> humanReadableMarkdown;
		private readonly Property<object> humanReadable;
		private readonly PersistedProperty<string> openAiKey;

		private readonly Command addRole;
		private readonly Command addPart;
		private readonly Command addNumericParameter;
		private readonly Command addStringParameter;
		private readonly Command addBooleanParameter;
		private readonly Command addDateParameter;
		private readonly Command addDateTimeParameter;
		private readonly Command addTimeParameter;
		private readonly Command addDurationParameter;
		private readonly Command addGeoParameter;
		private readonly Command addCalcParameter;
		private readonly Command addRoleReference;
		private readonly Command addContractReference;
		private readonly Command addAttachmentReference;
		private readonly Command @new;
		private readonly Command load;
		private readonly Command import;
		private readonly Command save;
		private readonly Command propose;
		private readonly Command addLanguage;
		private readonly Command removeLanguage;

		private Contract contract;
		private string lastLanguage = string.Empty;
		private Contract textContract = null;       // Contract the text being edited belongs to.
		private string textLanguage = null;         // Language of the text being edited.
		private string humanReadableXaml = null;
		private int renderNr = 0;
		private int renderedNr = 0;
		private int validationNr = 0;
		private bool validationPending = false;
		private bool valuesChanged = false;
		private TextBox typing = null;              // Text box a value is being set from, while the user types.

		/// <summary>
		/// Design model
		/// </summary>
		public DesignModel()
		{
			this.visibility = new Property<ContractVisibility>(nameof(this.Visibility), ContractVisibility.Public, this);
			this.partsMode = new Property<ContractParts>(nameof(this.PartsMode), ContractParts.TemplateOnly, this);
			this.archiveOptional = new Property<Waher.Content.Duration?>(nameof(this.ArchiveOptional), Waher.Content.Duration.Zero, this);
			this.archiveRequired = new Property<Waher.Content.Duration?>(nameof(this.ArchiveRequired), Waher.Content.Duration.Zero, this);
			this.duration = new Property<Waher.Content.Duration?>(nameof(this.Duration), Waher.Content.Duration.Zero, this);
			this.language = new Property<string>(nameof(this.Language), "en", this);
			this.languages = new Property<Iso__639_1.Record[]>(nameof(this.Languages), [], this);
			this.signBefore = new Property<DateTime?>(nameof(this.SignBefore), null, this);
			this.signAfter = new Property<DateTime?>(nameof(this.SignAfter), null, this);
			this.parametersOk = new Property<bool>(nameof(this.ParametersOk), false, this);
			this.roles = new Property<RoleInfo[]>(nameof(this.Roles), [], this);
			this.parts = new Property<PartInfo[]>(nameof(this.Parts), [], this);
			this.parameters = new Property<ParameterInfo[]>(nameof(this.Parameters), [], this);
			this.roleReferenceParameters = new Property<RoleReferenceParameterInfo[]>(nameof(this.RoleReferenceParameters), [], this);
			this.contractReferenceParameters = new Property<ContractReferenceParameterInfo[]>(nameof(this.ContractReferenceParameters), [], this);
			this.attachmentReferenceParameters = new Property<AttachmentReferenceParameterInfo[]>(nameof(this.AttachmentReferenceParameters), [], this);
			this.machineReadable = new DelayedActionProperty<string>(nameof(this.MachineReadable), TimeSpan.FromSeconds(1), string.Empty, this);
			this.forMachines = new Property<XmlElement>(nameof(this.ForMachines), null, this);
			this.forMachinesLocalName = new Property<string>(nameof(this.ForMachinesLocalName), string.Empty, this);
			this.forMachinesNamespace = new Property<string>(nameof(this.ForMachinesNamespace), string.Empty, this);
			this.contractId = new Property<string>(nameof(this.ContractId), string.Empty, this);
			this.humanReadableMarkdown = new DelayedActionProperty<string>(nameof(this.HumanReadableMarkdown), TimeSpan.FromSeconds(1), true, string.Empty, this);
			this.humanReadable = new Property<object>(nameof(this.HumanReadable), null, this);

			this.roles.PropertyChanged += this.Roles_PropertyChanged;
			this.parameters.PropertyChanged += this.Parameters_PropertyChanged;
			this.roleReferenceParameters.PropertyChanged += this.Parameters_PropertyChanged;
			this.contractReferenceParameters.PropertyChanged += this.Parameters_PropertyChanged;
			this.attachmentReferenceParameters.PropertyChanged += this.Parameters_PropertyChanged;
			this.parts.PropertyChanged += this.Parts_PropertyChanged;

			this.Add(this.openAiKey = new PersistedProperty<string>("Design", nameof(this.OpenAiKey), true, string.Empty, this));

			this.machineReadable.OnAction += this.MachineReadable_Changed;
			this.humanReadableMarkdown.OnAction += this.HumanReadableMarkdown_Changed;

			this.addRole = new Command(this.ExecuteAddRole);
			this.addPart = new Command(this.ExecuteAddPart);
			this.addNumericParameter = new Command(this.ExecuteAddNumericParameter);
			this.addStringParameter = new Command(this.ExecuteAddStringParameter);
			this.addBooleanParameter = new Command(this.ExecuteAddBooleanParameter);
			this.addDateParameter = new Command(this.ExecuteAddDateParameter);
			this.addDateTimeParameter = new Command(this.ExecuteAddDateTimeParameter);
			this.addTimeParameter = new Command(this.ExecuteAddTimeParameter);
			this.addDurationParameter = new Command(this.ExecuteAddDurationParameter);
			this.addGeoParameter = new Command(this.ExecuteAddGeoParameter);
			this.addCalcParameter = new Command(this.ExecuteAddCalcParameter);
			this.addRoleReference = new Command(this.ExecuteAddRoleReference);
			this.addContractReference = new Command(this.ExecuteAddContractReference);
			this.addAttachmentReference = new Command(this.ExecuteAddAttachmentReference);
			this.@new = new Command(this.ExecuteNewContract);
			this.load = new Command(this.ExecuteLoadContract);
			this.import = new Command(this.ExecuteImportContract);
			this.save = new Command(this.ExecuteSaveContract);
			this.propose = new Command(this.CanExecuteProposeContract, this.ExecuteProposeContract);
			this.addLanguage = new Command(this.ExecuteAddLanguage);
			this.removeLanguage = new Command(this.CanExecuteRemoveLanguage, this.ExecuteRemoveLanguage);
		}

		private async Task GenerateContract()
		{
			await this.SetContract(new Contract()
			{
				ArchiveOptional = this.ArchiveOptional,
				ArchiveRequired = this.ArchiveRequired,
				Attachments = [],
				CanActAsTemplate = true,
				ClientSignatures = [],
				ContractId = this.ContractId,
				Duration = this.Duration,
				ForHumans = [],
				ForMachines = this.ForMachines,
				Parameters = [],
				Parts = [],
				PartsMode = ContractParts.TemplateOnly,
				Roles = [],
				ServerSignature = null,
				SignAfter = this.SignAfter,
				SignBefore = this.SignBefore,
				TemplateId = string.Empty,
				Visibility = ContractVisibility.PublicSearchable
			});
		}

		public async Task SetContract(Contract Contract)
		{
			this.contract = Contract;
			
			this.ContractId = Contract.ContractId;
			this.ArchiveOptional = Contract.ArchiveOptional;
			this.ArchiveRequired = Contract.ArchiveRequired;
			this.Duration = Contract.Duration;
			this.SignBefore = Contract.SignBefore;
			this.SignAfter = Contract.SignAfter;
			this.Visibility = Contract.Visibility;
			this.PartsMode = Contract.PartsMode;

			List<PartInfo> Parts = [];

			if (Contract.Parts is not null)
			{
				foreach (Part Part in Contract.Parts)
					Parts.Add(new PartInfo(Part, this, this.parts));
			}

			this.Parts = [.. Parts];

			List<RoleInfo> Roles = [];

			if (Contract.Roles is not null)
			{
				foreach (Role Role in Contract.Roles)
					Roles.Add(new RoleInfo(this, Role, this.roles));
			}

			this.Roles = [.. Roles];

			List<ParameterInfo> ParameterList = [];
			List<RoleReferenceParameterInfo> RoleReferenceParameterList = [];
			List<ContractReferenceParameterInfo> ContractReferenceParameterList = [];
			List<AttachmentReferenceParameterInfo> AttachmentReferenceParameterList = [];
			ParameterInfo ParameterInfo;

			foreach (Parameter Parameter in this.contract.Parameters)
			{
				if (Parameter is BooleanParameter BP)
					ParameterInfo = this.GetParameterInfo(BP);
				else if (Parameter is NumericalParameter NP)
					ParameterInfo = this.GetParameterInfo(NP);
				else if (Parameter is StringParameter SP)
					ParameterInfo = this.GetParameterInfo(SP);
				else if (Parameter is DateParameter DP)
					ParameterInfo = this.GetParameterInfo(DP);
				else if (Parameter is DateTimeParameter DTP)
					ParameterInfo = this.GetParameterInfo(DTP);
				else if (Parameter is TimeParameter TP)
					ParameterInfo = this.GetParameterInfo(TP);
				else if (Parameter is DurationParameter DrP)
					ParameterInfo = this.GetParameterInfo(DrP);
				else if (Parameter is CalcParameter CP)
					ParameterInfo = this.GetParameterInfo(CP);
				else if (Parameter is RoleParameter RP)
				{
					RoleReferenceParameterList.Add(this.GetParameterInfo(RP));
					continue;
				}
				else if (Parameter is ContractReferenceParameter CRP)
				{
					ContractReferenceParameterList.Add(this.GetParameterInfo(CRP));
					continue;
				}
				else if (Parameter is AttachmentParameter ARP)
				{
					AttachmentReferenceParameterList.Add(this.GetParameterInfo(ARP));
					continue;
				}
				else if (Parameter is GeoParameter GP)
					ParameterInfo = this.GetParameterInfo(GP);
				else
					continue;

				ParameterList.Add(ParameterInfo);
			}

			this.Parameters = [.. ParameterList];
			this.RoleReferenceParameters = [.. RoleReferenceParameterList];
			this.ContractReferenceParameters = [.. ContractReferenceParameterList];
			this.AttachmentReferenceParameters = [.. AttachmentReferenceParameterList];

			(string s, XmlElement E) = Contract.ForMachines.ToPrettyXml();

			this.MachineReadable = s.Replace("\n\t", "\n");
			this.ForMachines = E;

			this.lastLanguage = string.Empty;   // Texts are not translated when a contract is loaded.
			this.Languages = Contract.GetLanguages().ToIso639_1();
			this.Language = Contract.DefaultLanguage;

			if (string.IsNullOrEmpty(this.Language) && this.Languages.Length == 0)
			{
				this.Languages = English;
				this.Language = "en";
			}

			string Language = this.Language;
			string Markdown = await Task.Run(() => Contract.ToMarkdown(Language, MarkdownType.ForEditing));

			if (this.contract != Contract || this.Language != Language)
				return;

			this.ShowText(Contract, Language, Markdown?.Trim() ?? string.Empty);

			// Calculated values are shown in the text.

			await this.ValidateParameters();
			await this.UpdateHumanReadable(0);
		}

		public static readonly Iso__639_1.Record[] English = new string[] { "en" }.ToIso639_1();

		/// <summary>
		/// Current contract
		/// </summary>
		public Contract Contract => this.contract;

		/// <inheritdoc/>
		public override async Task Start()
		{
			await this.GenerateContract();
			await base.Start();

			MainWindow.currentInstance.DesignTab.DataContext = this;
			MainWindow.currentInstance.DesignTab.OpenAiKey.Password = this.OpenAiKey;
		}

		/// <summary>
		/// Contract visibility
		/// </summary>
		public ContractVisibility Visibility
		{
			get => this.visibility.Value;
			set
			{
				this.visibility.Value = value;
				this.contract.Visibility = value;
			}
		}

		/// <summary>
		/// Contract visibilities.
		/// </summary>
		public static string[] Visibilities => Enum.GetNames(typeof(ContractVisibility));

		/// <summary>
		/// Contract parts mode
		/// </summary>
		public ContractParts PartsMode
		{
			get => this.partsMode.Value;
			set
			{
				this.partsMode.Value = value;
				this.contract.PartsMode = value;

				this.propose.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// Contract parts modes
		/// </summary>
		public static string[] PartsModes => Enum.GetNames(typeof(ContractParts));

		/// <summary>
		/// Optional archiving time
		/// </summary>
		public Waher.Content.Duration? ArchiveOptional
		{
			get => this.archiveOptional.Value;
			set
			{
				this.archiveOptional.Value = value;
				this.contract.ArchiveOptional = value;
			}
		}

		/// <summary>
		/// Required archiving time
		/// </summary>
		public Waher.Content.Duration? ArchiveRequired
		{
			get => this.archiveRequired.Value;
			set
			{
				this.archiveRequired.Value = value;
				this.contract.ArchiveRequired = value;
			}
		}

		/// <summary>
		/// Duration of contract, once signed
		/// </summary>
		public Waher.Content.Duration? Duration
		{
			get => this.duration.Value;
			set
			{
				this.duration.Value = value;
				this.contract.Duration = value;
			}
		}

		/// <summary>
		/// Currently selected language.
		/// </summary>
		public string Language
		{
			get => this.language.Value;
			set => this.SetLanguage(value);
		}

		private async void SetLanguage(string Language)
		{
			try
			{
				this.language.Value = Language;
				this.removeLanguage.RaiseCanExecuteChanged();

				string FromLanguage = this.lastLanguage;
				if (FromLanguage == Language || string.IsNullOrEmpty(Language))
					return;

				this.lastLanguage = Language;

				foreach (ParameterInfo PI in this.AllParameterInfos)
					PI.LanguageChanged();

				foreach (RoleInfo RI in this.Roles)
					RI.LanguageChanged();

				// Changes made to the text just before are kept.

				Contract Contract = this.contract;

				if (this.textContract == Contract && (this.humanReadableMarkdown.Changed || this.renderNr != this.renderedNr))
				{
					await this.UpdateHumanReadable(0);

					if (this.contract != Contract || this.Language != Language)
						return;
				}

				List<TranslationItem> Items = [];
				string[] Texts = await this.GetTranslatableTexts(Language);
				bool NoText = Texts is null &&
					(string.IsNullOrEmpty(FromLanguage) || await this.GetTranslatableTexts(FromLanguage) is null);

				if (this.contract != Contract || this.Language != Language)
					return;

				// When a document is imported, its text might already be shown.

				if (this.textContract != Contract || this.textLanguage != Language)
				{
					if (Texts is not null)
						this.SetTranslatableTexts(Texts, Language);
					else if (NoText)
						this.ShowText(Contract, Language, string.Empty);
				}

				if (string.IsNullOrEmpty(FromLanguage))
					return;

				foreach (ParameterInfo PI in this.AllParameterInfos)
					await AddIfMissing(Items, PI, FromLanguage, Language);

				foreach (RoleInfo RI in this.Roles)
					await AddIfMissing(Items, RI, FromLanguage, Language);

				await AddIfMissing(Items, this, FromLanguage, Language);

				if (Items.Count == 0)
					return;

				List<string> AllTexts = [];
				string[] AllTranslated;

				foreach (TranslationItem Item in Items)
					AllTexts.AddRange(Item.Original);

				try
				{
					MainWindow.MouseHourglass();
					AllTranslated = await Translator.Translate([.. AllTexts], FromLanguage, Language, this.OpenAiKey);
				}
				finally
				{
					MainWindow.MouseDefault();
				}

				if (this.contract != Contract || this.Language != Language)
					return;     // The translations belong to texts that are not shown any more.

				int i = 0;
				int c;

				foreach (TranslationItem Item in Items)
				{
					string[] Translated = new string[c = Item.Original.Length];
					Array.Copy(AllTranslated, i, Translated, 0, c);
					i += c;

					Item.Object.SetTranslatableTexts(Translated, Language);
				}

				this.removeLanguage.RaiseCanExecuteChanged();
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				MainWindow.ErrorBox(ex.Message);
			}
		}

		private static async Task AddIfMissing(List<TranslationItem> Items, ITranslatable Translatable, string From, string To)
		{
			if (await Translatable.GetTranslatableTexts(To) is not null)
				return;

			string[] Texts = await Translatable.GetTranslatableTexts(From);
			if (Texts is not null)
			{
				Items.Add(new TranslationItem()
				{
					Object = Translatable,
					Original = Texts
				});
			}
		}

		private class TranslationItem
		{
			public ITranslatable Object;
			public string[] Original;
		}

		/// <summary>
		/// Gets associated texts to translate.
		/// </summary>
		/// <param name="Language">Language to translate from.</param>
		/// <returns>Array of translatable texts, or null if none.</returns>
		public async Task<string[]> GetTranslatableTexts(string Language)
		{
			HumanReadableText Text = this.contract.ForHumans.Find(Language, null);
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
				this.ShowText(this.contract, Language, Texts[0].Trim());
		}

		/// <summary>
		/// Shows a human-readable text in the editor.
		/// </summary>
		/// <param name="Contract">Contract the text belongs to.</param>
		/// <param name="Language">Language of text.</param>
		/// <param name="Markdown">Text, as Markdown.</param>
		private void ShowText(Contract Contract, string Language, string Markdown)
		{
			this.textContract = Contract;
			this.textLanguage = Language;
			this.HumanReadableMarkdown = Markdown;
		}

		/// <summary>
		/// Available languages.
		/// </summary>
		public Iso__639_1.Record[] Languages
		{
			get => this.languages.Value;
			set
			{
				this.languages.Value = value;
				this.removeLanguage.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// If contract must be signed before a spceific time.
		/// </summary>
		public DateTime? SignBefore
		{
			get => this.signBefore.Value;
			set
			{
				this.signBefore.Value = value;
				this.contract.SignBefore = value;
			}
		}

		/// <summary>
		/// If contract must be signed after a spceific time.
		/// </summary>
		public DateTime? SignAfter
		{
			get => this.signAfter.Value;
			set
			{
				this.signAfter.Value = value;
				this.contract.SignAfter = value;
			}
		}

		/// <summary>
		/// If all parameters are OK or not
		/// </summary>
		public bool ParametersOk
		{
			get => this.parametersOk.Value;
			set
			{
				this.parametersOk.Value = value;
				this.propose.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// Machine-Readable XML in the contract
		/// </summary>
		public string MachineReadable
		{
			get => this.machineReadable.Value;
			set => this.machineReadable.Value = value;
		}

		private void MachineReadable_Changed(object sender, EventArgs e)
		{
			_ = MainWindow.CallOnGuiThread(this.NormalizeMachineReadableXml);
		}

		/// <summary>
		/// Updates the machine-readable part of the contract. Must be called from the main UI thread.
		/// </summary>
		private async Task NormalizeMachineReadableXml()
		{
			Contract Contract = this.contract;
			string Xml = this.MachineReadable;
			XmlElement ForMachines = null;

			try
			{
				ForMachines = await Task.Run(() => Xml.NormalizeXml());
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}

			if (Contract == this.contract && Xml == this.MachineReadable)
			{
				Contract.ForMachines = ForMachines;
				this.ForMachines = ForMachines;
				this.propose.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// Parsed Machine-Readable XML in the contract
		/// </summary>
		public XmlElement ForMachines
		{
			get => this.forMachines.Value;
			set
			{
				this.forMachines.Value = value;
				this.forMachinesLocalName.Value = value?.LocalName;
				this.forMachinesNamespace.Value = value?.NamespaceURI;
			}
		}

		/// <summary>
		/// Local Name of top element of Machine-Readable XML in the contract
		/// </summary>
		public string ForMachinesLocalName
		{
			get => this.forMachinesLocalName.Value;
		}

		/// <summary>
		/// Namespace of top element of Machine-Readable XML in the contract
		/// </summary>
		public string ForMachinesNamespace
		{
			get => this.forMachinesNamespace.Value;
		}

		/// <summary>
		/// ID of contract
		/// </summary>
		public string ContractId
		{
			get => this.contractId.Value;
			set
			{
				this.contractId.Value = value;
				this.contract.ContractId = value;

				this.propose.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// Human-readable markdown
		/// </summary>
		public string HumanReadableMarkdown
		{
			get => this.humanReadableMarkdown.Value;
			set => this.humanReadableMarkdown.Value = value;
		}

		/// <summary>
		/// Human-readable markdown
		/// </summary>
		public object HumanReadable
		{
			get => this.humanReadable.Value;
			set => this.humanReadable.Value = value;
		}

		private void HumanReadableMarkdown_Changed(object sender, EventArgs e)
		{
			_ = MainWindow.CallOnGuiThread(() => this.UpdateHumanReadable(0));
		}

		/// <summary>
		/// Updates the human-readable part of the contract with the text being edited, and shows how it is rendered. Must be
		/// called from the main UI thread. The text is processed by another thread, as it takes time if it is long.
		/// </summary>
		/// <param name="Delay">Milliseconds to wait for more changes, before the text is processed.</param>
		private async Task UpdateHumanReadable(int Delay)
		{
			try
			{
				int Nr = ++this.renderNr;

				if (Delay > 0)
				{
					await Task.Delay(Delay);

					if (Nr != this.renderNr)
						return;
				}

				Contract Contract = this.textContract;
				string Language = this.textLanguage;
				string Markdown = this.HumanReadableMarkdown;
				HumanReadableText Text = null;
				string Xaml = null;

				await Task.Run(async () =>
				{
					Text = await Markdown.ToHumanReadableText(Language);

					if (Text is not null)
						Xaml = await Text.GenerateXAML(Contract);
				});

				if (Nr < this.renderedNr || Contract != this.textContract || Language != this.textLanguage)
					return;     // Another text is being shown.

				if (Text is null)
					Contract.ForHumans = Contract.ForHumans.Remove(Language);
				else
					Contract.ForHumans = Contract.ForHumans.Append(Text);

				this.renderedNr = Nr;

				if (Xaml != this.humanReadableXaml)
				{
					this.HumanReadable = Xaml is null ? null : XamlReader.Parse(Xaml);
					this.humanReadableXaml = Xaml;
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Called when parameters have been changed. Parameters are validated once, when all changes being made have been made.
		/// When parameters are shown, for instance, all their controls report changes.
		/// </summary>
		/// <param name="ValuesChanged">If values have changed. They are shown in the human-readable text.</param>
		internal void ParametersUpdated(bool ValuesChanged)
		{
			this.valuesChanged |= ValuesChanged;

			if (!this.validationPending)
			{
				this.validationPending = true;
				MainWindow.currentInstance.Dispatcher.BeginInvoke(new Action(this.ValidateChanges));
			}
		}

		private async void ValidateChanges()
		{
			try
			{
				bool ValuesChanged = this.valuesChanged;

				this.validationPending = false;
				this.valuesChanged = false;

				await this.ValidateParameters();

				if (ValuesChanged)
					await this.UpdateHumanReadable(renderDelay);
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Validates parameters.
		/// </summary>
		public async Task ValidateParameters()
		{
			int Nr = ++this.validationNr;
			ParameterInfo[] Parameters = this.AllParameterInfos;
			Variables Variables = [];
			bool Ok = true;

			Variables["Duration"] = this.Duration;

			DateTime? FirstSignature = this.Contract.FirstSignatureAt;
			if (FirstSignature.HasValue)
			{
				Variables["Now"] = FirstSignature.Value.ToLocalTime();
				Variables["NowUtc"] = FirstSignature.Value.ToUniversalTime();
			}

			foreach (ParameterInfo P in Parameters)
				P.Parameter.Populate(Variables);

			foreach (ParameterInfo P in Parameters)
			{
				string Error = null;

				if (!await P.ValidateParameter(Variables) || P.InputError is not null)
				{
					Error = P.GetErrorMessage();
					Ok = false;
				}

				// Referenced contracts may have to be loaded. If values have changed since, the result of a later validation is shown.

				if (Nr == this.validationNr)
					P.ShowStatus(Error);
			}

			if (Nr == this.validationNr)
				this.ParametersOk = Ok;
		}

		/// <summary>
		/// Roles defined the contract.
		/// </summary>
		public RoleInfo[] Roles
		{
			get => this.roles.Value;
			set => this.roles.Value = value;
		}

		/// <summary>
		/// Role names
		/// </summary>
		public string[] RoleNames
		{
			get
			{
				RoleInfo[] Roles = this.Roles;

				if (Roles is null)
					return [];

				int i, c = Roles.Length;
				string[] Result = new string[c];

				for (i = 0; i < c; i++)
					Result[i] = Roles[i].Name;

				return Result;
			}
		}

		/// <summary>
		/// Tries to get information about a given role.
		/// </summary>
		/// <param name="Name">Name of role.</param>
		/// <param name="Role">Role reference, if found, null otherwise.</param>
		/// <returns>If a role was found with the given name.</returns>
		public bool TryGetRole(string Name, out RoleInfo Role)
		{
			Role = null;

			if (this.roles?.Value is null)
				return false;

			foreach (RoleInfo R in this.roles.Value)
			{
				if (R.Name == Name)
				{
					Role = R;
					return true;
				}
			}

			return false;
		}

		private void Roles_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			this.contract.Roles = this.roles.Value.ToRoles();
		}

		/// <summary>
		/// Parts defined the contract.
		/// </summary>
		public PartInfo[] Parts
		{
			get => this.parts.Value;
			set => this.parts.Value = value;
		}

		private void Parts_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			this.contract.Parts = this.parts.Value.ToParts();
		}

		/// <summary>
		/// Parameters defined the contract.
		/// </summary>
		public ParameterInfo[] Parameters
		{
			get => this.parameters.Value;
			set => this.parameters.Value = value;
		}

		/// <summary>
		/// Role reference Parameters defined the contract.
		/// </summary>
		public RoleReferenceParameterInfo[] RoleReferenceParameters
		{
			get => this.roleReferenceParameters.Value;
			set => this.roleReferenceParameters.Value = value;
		}

		/// <summary>
		/// Contract reference Parameters defined the contract.
		/// </summary>
		public ContractReferenceParameterInfo[] ContractReferenceParameters
		{
			get => this.contractReferenceParameters.Value;
			set => this.contractReferenceParameters.Value = value;
		}

		/// <summary>
		/// Attachment reference Parameters defined the contract.
		/// </summary>
		public AttachmentReferenceParameterInfo[] AttachmentReferenceParameters
		{
			get => this.attachmentReferenceParameters.Value;
			set => this.attachmentReferenceParameters.Value = value;
		}

		/// <summary>
		/// An array of both <see cref="Parameters"/> and <see cref="RoleReferenceParameters"/>.
		/// </summary>
		public ParameterInfo[] AllParameterInfos
		{
			get
			{
				List<ParameterInfo> Parameters = [];

				Parameters.AddRange(this.contractReferenceParameters.Value);
				Parameters.AddRange(this.attachmentReferenceParameters.Value);
				Parameters.AddRange(this.parameters.Value);
				Parameters.AddRange(this.roleReferenceParameters.Value);

				return [.. Parameters];
			}
		}

		/// <summary>
		/// An array of both <see cref="Parameters"/> and <see cref="RoleReferenceParameters"/>.
		/// </summary>
		public Parameter[] AllParameters
		{
			get
			{
				List<Parameter> Parameters = [];

				Parameters.AddRange(this.contractReferenceParameters.Value.ToParameters());
				Parameters.AddRange(this.parameters.Value.ToParameters());
				Parameters.AddRange(this.roleReferenceParameters.Value.ToParameters());
				Parameters.AddRange(this.attachmentReferenceParameters.Value.ToParameters());

				return [.. Parameters];
			}
		}

		private void Parameters_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			this.contract.Parameters = this.AllParameters;
		}

		/// <summary>
		/// Command for adding a role to the design.
		/// </summary>
		public ICommand AddRole => this.addRole;

		/// <summary>
		/// Adds a role to the design.
		/// </summary>
		public async Task ExecuteAddRole()
		{
			RoleInfo[] Roles = this.Roles;
			int c = Roles.Length;

			Array.Resize(ref Roles, c + 1);
			Roles[c] = new RoleInfo(this, new Role()
			{
				Name = FindNewName("Role", this.Roles),
				Descriptions = [await "Enter role description as **Markdown**".ToHumanReadableText("en")],
				MinCount = 1,
				MaxCount = 1,
				CanRevoke = false
			}, this.roles);

			this.Roles = Roles;

			foreach (ParameterInfo RoleRef in this.roleReferenceParameters.Value)
			{
				if (RoleRef is RoleReferenceParameterInfo RoleRefInfo)
					RoleRefInfo.RaisePropertyChanged(nameof(RoleRefInfo.Roles));
			}
		}

		private static string FindNewName(string ProposedName, INamedItem[] NamedItems)
		{
			int i = 1;
			string Result;

			while (true)
			{
				string Suffix = i.ToString();
				bool Found = false;

				Result = ProposedName + Suffix;

				foreach (INamedItem Item in NamedItems)
				{
					if (Item.Name == Result)
					{
						Found = true;
						break;
					}
				}

				if (Found)
					i++;
				else
					return Result;
			}
		}

		/// <summary>
		/// Removes a role from the design
		/// </summary>
		/// <param name="Role">Role to remove</param>
		public void RemoveRole(RoleInfo Role)
		{
			RoleInfo[] Roles = this.Roles;
			int i = Array.IndexOf(Roles, Role);
			if (i < 0)
				return;

			int c = Roles.Length;

			if (i < c - 1)
				Array.Copy(Roles, i + 1, Roles, i, c - i - 1);

			Array.Resize(ref Roles, c - 1);

			this.Roles = Roles;
		}

		/// <summary>
		/// Command for adding a part to the design.
		/// </summary>
		public ICommand AddPart => this.addPart;

		/// <summary>
		/// Adds a part to the design.
		/// </summary>
		public Task ExecuteAddPart()
		{
			PartInfo[] Parts = this.Parts;
			int c = Parts.Length;

			Array.Resize(ref Parts, c + 1);
			Parts[c] = new PartInfo(new Part()
			{
				LegalId = string.Empty,
				Role = string.Empty
			}, this, this.parts);

			this.Parts = Parts;
			this.PartsMode = ContractParts.ExplicitlyDefined;

			return Task.CompletedTask;
		}

		/// <summary>
		/// Removes a part from the design
		/// </summary>
		/// <param name="Part">Part to remove</param>
		public void RemovePart(PartInfo Part)
		{
			PartInfo[] Parts = this.Parts;
			int i = Array.IndexOf(Parts, Part);
			if (i < 0)
				return;

			int c = Parts.Length;

			if (i < c - 1)
				Array.Copy(Parts, i + 1, Parts, i, c - i - 1);

			Array.Resize(ref Parts, c - 1);

			this.Parts = Parts;
		}

		/// <summary>
		/// Command for adding a numeric parameter
		/// </summary>
		public ICommand AddNumericParameter => this.addNumericParameter;

		/// <summary>
		/// Adds a numeric parameter to the design.
		/// </summary>
		public Task ExecuteAddNumericParameter()
		{
			return this.ExecuteAddNumericParameter("Numeric", null, defaultParameterDescription);
		}

		private async Task ExecuteAddNumericParameter(string Name, decimal? Value, params string[] MarkdownDescription)
		{
			NumericalParameter NP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = Value,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(NP));
		}

		private ParameterInfo GetParameterInfo(NumericalParameter NP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", null, this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", null, this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", null, this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new NumericalParameterInfo(this.contract, NP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a string parameter
		/// </summary>
		public ICommand AddStringParameter => this.addStringParameter;

		/// <summary>
		/// Adds a string parameter to the design.
		/// </summary>
		public Task ExecuteAddStringParameter()
		{
			return this.ExecuteAddStringParameter("String", null, null, defaultParameterDescription);
		}

		private async Task ExecuteAddStringParameter(string Name, string RegEx, int? MaxLength, params string[] MarkdownDescription)
		{
			StringParameter SP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = null,
				MinLength = null,
				MaxLength = MaxLength,
				RegEx = RegEx,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(SP));
		}

		private ParameterInfo GetParameterInfo(StringParameter SP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", null, this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", null, this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", null, this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			TextBox MinLengthControl = this.CreateTextBox("MinLength", null, this.Parameter_MinLengthTextChanged);
			TextBox MaxLengthControl = this.CreateTextBox("MaxLength", null, this.Parameter_MaxLengthTextChanged);
			TextBox RegExControl = this.CreateTextBox("RegEx", null, this.Parameter_RegExTextChanged);

			ParameterInfo ParameterInfo = new StringParameterInfo(this.contract, SP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, MinLengthControl, MaxLengthControl, RegExControl, this, this.parameters);

			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;
			MinLengthControl.Tag = ParameterInfo;
			MaxLengthControl.Tag = ParameterInfo;
			RegExControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Creates a text box for a value of a parameter. The value is set while the user types.
		/// </summary>
		/// <param name="PropertyName">Name of the property containing the value.</param>
		/// <param name="Converter">Converts values to and from text. Can be null, if no special conversion is needed.</param>
		/// <param name="TextChanged">Event handler that sets the value.</param>
		private TextBox CreateTextBox(string PropertyName, IValueConverter Converter, TextChangedEventHandler TextChanged)
		{
			TextBox TextBox = new();

			TextBox.SetBinding(TextBox.TextProperty, new Binding(PropertyName)
			{
				Converter = new TypedTextConverter(this, TextBox, Converter)
			});

			TextBox.TextChanged += TextChanged;

			return TextBox;
		}

		/// <summary>
		/// Shows values in a text box. The text is not replaced by the formatted value while the user types, as the rest of the text
		/// would be entered in the wrong place.
		/// </summary>
		/// <param name="Model">Design model</param>
		/// <param name="TextBox">Text box showing the value.</param>
		/// <param name="Converter">Converts values to and from text. Can be null, if no special conversion is needed.</param>
		private class TypedTextConverter(DesignModel Model, TextBox TextBox, IValueConverter Converter) : IValueConverter
		{
			private readonly DesignModel model = Model;
			private readonly TextBox textBox = TextBox;
			private readonly IValueConverter converter = Converter;

			public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
			{
				if (this.model.typing == this.textBox)
					return Binding.DoNothing;
				else if (this.converter is null)
					return value;
				else
					return this.converter.Convert(value, targetType, parameter, culture);
			}

			public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
			{
				if (this.converter is null)
					return value;
				else
					return this.converter.ConvertBack(value, targetType, parameter, culture);
			}
		}

		private void Parameter_TextChanged(object sender, RoutedEventArgs e)
		{
			if (sender is not TextBox TextBox || TextBox.Tag is not ParameterInfo ParameterInfo)
				return;

			this.typing = TextBox;
			try
			{
				ParameterInfo.SetValue(TextBox.Text);
				ParameterInfo.InputError = null;
			}
			catch (Exception ex)
			{
				// The parameter is not valid until the text can be used as value, even if other parameters are changed.

				ParameterInfo.InputError = ex.Message;
			}
			finally
			{
				this.typing = null;
			}

			this.ParametersUpdated(true);
		}

		private void Parameter_MinTextChanged(object sender, RoutedEventArgs e)
		{
			this.SetLimit<RangedParameterInfo>(sender, (ParameterInfo, Text) => ParameterInfo.SetMin(Text));
		}

		private void Parameter_MaxTextChanged(object sender, RoutedEventArgs e)
		{
			this.SetLimit<RangedParameterInfo>(sender, (ParameterInfo, Text) => ParameterInfo.SetMax(Text));
		}

		private void Parameter_MinLengthTextChanged(object sender, RoutedEventArgs e)
		{
			this.SetLimit<StringParameterInfo>(sender, (ParameterInfo, Text) =>
				ParameterInfo.MinLength = string.IsNullOrEmpty(Text) ? null : int.Parse(Text));
		}

		private void Parameter_MaxLengthTextChanged(object sender, RoutedEventArgs e)
		{
			this.SetLimit<StringParameterInfo>(sender, (ParameterInfo, Text) =>
				ParameterInfo.MaxLength = string.IsNullOrEmpty(Text) ? null : int.Parse(Text));
		}

		private void Parameter_RegExTextChanged(object sender, RoutedEventArgs e)
		{
			this.SetLimit<StringParameterInfo>(sender, (ParameterInfo, Text) => ParameterInfo.RegEx = Text);
		}

		/// <summary>
		/// Sets a limit of a parameter to the text entered by the user.
		/// </summary>
		/// <typeparam name="T">Type of parameter</typeparam>
		/// <param name="Sender">Control the text has been entered in.</param>
		/// <param name="Set">Method that sets the limit. It throws an exception if the text cannot be used.</param>
		private void SetLimit<T>(object Sender, Action<T, string> Set)
			where T : ParameterInfo
		{
			if (Sender is not TextBox TextBox || TextBox.Tag is not T ParameterInfo)
				return;

			this.typing = TextBox;
			try
			{
				Set(ParameterInfo, TextBox.Text);
				TextBox.ClearValue(Control.BackgroundProperty);	// Shows the protection level, as the row does.
			}
			catch (Exception)
			{
				TextBox.Background = Brushes.Salmon;
			}
			finally
			{
				this.typing = null;
			}

			this.ParametersUpdated(false);
		}

		/// <summary>
		/// Command for adding a boolean parameter
		/// </summary>
		public ICommand AddBooleanParameter => this.addBooleanParameter;

		/// <summary>
		/// Adds a boolean parameter to the design.
		/// </summary>
		public Task ExecuteAddBooleanParameter()
		{
			return this.ExecuteAddBooleanParameter("Boolean", null, defaultParameterDescription);
		}

		private async Task ExecuteAddBooleanParameter(string Name, bool? Value, params string[] MarkdownDescription)
		{
			BooleanParameter BP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Value = Value,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(BP));
		}

		private ParameterInfo GetParameterInfo(BooleanParameter BP)
		{
			CheckBox CheckBox = new()
			{
				VerticalContentAlignment = VerticalAlignment.Center,
				HorizontalContentAlignment = HorizontalAlignment.Center
			};

			CheckBox.SetBinding(ToggleButton.IsCheckedProperty, "Value");
			CheckBox.Checked += this.Parameter_CheckedChanged;
			CheckBox.Unchecked += this.Parameter_CheckedChanged;

			ParameterInfo ParameterInfo = new BooleanParameterInfo(this.contract, BP, CheckBox, this, this.parameters);
			CheckBox.Tag = ParameterInfo;

			return ParameterInfo;
		}

		private void Parameter_CheckedChanged(object sender, RoutedEventArgs e)
		{
			if (sender is not CheckBox CheckBox || CheckBox.Tag is not ParameterInfo ParameterInfo)
				return;

			ParameterInfo.Value = CheckBox.IsChecked;
			this.ParametersUpdated(true);
		}

		private void Parameter_MinIncludedCheckedChanged(object sender, RoutedEventArgs e)
		{
			if (sender is not CheckBox CheckBox || CheckBox.Tag is not RangedParameterInfo ParameterInfo)
				return;

			ParameterInfo.MinIncluded = CheckBox.IsChecked ?? false;
			this.ParametersUpdated(false);
		}

		private void Parameter_MaxIncludedCheckedChanged(object sender, RoutedEventArgs e)
		{
			if (sender is not CheckBox CheckBox || CheckBox.Tag is not RangedParameterInfo ParameterInfo)
				return;

			ParameterInfo.MaxIncluded = CheckBox.IsChecked ?? false;
			this.ParametersUpdated(false);
		}

		/// <summary>
		/// Command for adding a date parameter
		/// </summary>
		public ICommand AddDateParameter => this.addDateParameter;

		/// <summary>
		/// Adds a date parameter to the design.
		/// </summary>
		public Task ExecuteAddDateParameter()
		{
			return this.ExecuteAddDateParameter("Date", null, defaultParameterDescription);
		}

		private async Task ExecuteAddDateParameter(string Name, DateTime? Value, params string[] MarkdownDescription)
		{
			DateParameter DP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = Value,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(DP));
		}

		private ParameterInfo GetParameterInfo(DateParameter DP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", new DateToXmlString(), this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", new DateToXmlString(), this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", new DateToXmlString(), this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new DateParameterInfo(this.contract, DP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a date and time parameter
		/// </summary>
		public ICommand AddDateTimeParameter => this.addDateTimeParameter;

		/// <summary>
		/// Adds a date and time parameter to the design.
		/// </summary>
		public Task ExecuteAddDateTimeParameter()
		{
			return this.ExecuteAddDateTimeParameter("DateTime", null, defaultParameterDescription);
		}

		private async Task ExecuteAddDateTimeParameter(string Name, DateTime? Value, params string[] MarkdownDescription)
		{
			DateTimeParameter DP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = Value,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(DP));
		}

		private ParameterInfo GetParameterInfo(DateTimeParameter DP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", new DateTimeToXmlString(), this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", new DateTimeToXmlString(), this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", new DateTimeToXmlString(), this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new DateTimeParameterInfo(this.contract, DP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a time parameter
		/// </summary>
		public ICommand AddTimeParameter => this.addTimeParameter;

		/// <summary>
		/// Adds a time parameter to the design.
		/// </summary>
		public Task ExecuteAddTimeParameter()
		{
			return this.ExecuteAddTimeParameter("Time", null, defaultParameterDescription);
		}

		private async Task ExecuteAddTimeParameter(string Name, TimeSpan? Value, params string[] MarkdownDescription)
		{
			TimeParameter DP = new()
			{
				Name = FindNewName(Name, this.AllParameterInfos),
				Descriptions = await MarkdownDescription.ToHumanReadableText("en"),
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = Value,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(DP));
		}

		private ParameterInfo GetParameterInfo(TimeParameter DP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", new TimeToXmlString(), this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", new TimeToXmlString(), this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", new TimeToXmlString(), this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new TimeParameterInfo(this.contract, DP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a duration parameter
		/// </summary>
		public ICommand AddDurationParameter => this.addDurationParameter;

		/// <summary>
		/// Adds a duration parameter to the design.
		/// </summary>
		public async Task ExecuteAddDurationParameter()
		{
			DurationParameter DP = new()
			{
				Name = FindNewName("Duration", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = null,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(DP));
		}

		private ParameterInfo GetParameterInfo(DurationParameter DP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", new DurationToXmlString(), this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", new DurationToXmlString(), this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", new DurationToXmlString(), this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new DurationParameterInfo(this.contract, DP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a calculation parameter
		/// </summary>
		public ICommand AddCalcParameter => this.addCalcParameter;

		/// <summary>
		/// Adds a calculation parameter to the design.
		/// </summary>
		public async Task ExecuteAddCalcParameter()
		{
			CalcParameter CP = new()
			{
				Name = FindNewName("Calc", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				Expression = string.Empty,
				Guide = string.Empty,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(CP));
		}

		/// <summary>
		/// Command for adding a role reference parameter
		/// </summary>
		public ICommand AddRoleReference => this.addRoleReference;

		/// <summary>
		/// Adds a role reference parameter to the design.
		/// </summary>
		public async Task ExecuteAddRoleReference()
		{
			RoleParameter RP = new()
			{
				Name = FindNewName("RoleRef", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				Expression = string.Empty,
				Guide = string.Empty,
				Index = 1,
				Property = string.Empty,
				Role = string.Empty,
				Required = false,
				Protection = ProtectionLevel.Normal
			};

			this.AddRoleReferenceParameter(this.GetParameterInfo(RP));
		}

		private RoleReferenceParameterInfo GetParameterInfo(RoleParameter RP)
		{
			TextBox ValueControl = new()
			{
				IsReadOnly = true
			};

			RoleReferenceParameterInfo ParameterInfo = new(this.contract, RP, ValueControl, this, this.roleReferenceParameters);
			ValueControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a contract reference parameter
		/// </summary>
		public ICommand AddContractReference => this.addContractReference;

		/// <summary>
		/// Adds a contract reference parameter to the design.
		/// </summary>
		public async Task ExecuteAddContractReference()
		{
			ContractReferenceParameter CRP = new()
			{
				Name = FindNewName("ContractRef", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				Labels = [await defaultParameterLabel.ToHumanReadableLabel("en")],
				Expression = string.Empty,
				Guide = string.Empty,
				CreatorRole = string.Empty,
				LocalName = string.Empty,
				Namespace = string.Empty,
				Provider = string.Empty,
				Required = false,
				TemplateId = string.Empty,
				Protection = ProtectionLevel.Normal,
				Value = string.Empty
			};

			this.AddContractReferenceParameter(this.GetParameterInfo(CRP));
		}

		private ContractReferenceParameterInfo GetParameterInfo(ContractReferenceParameter CRP)
		{
			TextBox ValueControl = this.CreateTextBox("ContractId", null, this.Parameter_TextChanged);

			ContractReferenceParameterInfo ParameterInfo = new(this.contract, CRP, ValueControl, this, this.contractReferenceParameters);
			ValueControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a attachment reference parameter
		/// </summary>
		public ICommand AddAttachmentReference => this.addAttachmentReference;

		/// <summary>
		/// Adds a attachment reference parameter to the design.
		/// </summary>
		public async Task ExecuteAddAttachmentReference()
		{
			AttachmentParameter ARP = new()
			{
				Name = FindNewName("AttachmentRef", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				ContentType = string.Empty,
				Expression = string.Empty,
				Required = false,
				Guide = string.Empty,
				MinSize = null,
				MaxSize = null,
				MinWidth = null,
				MaxWidth = null,
				MinHeight = null,
				MaxHeight = null,
				Protection = ProtectionLevel.Normal,
				Value = string.Empty
			};

			this.AddAttachmentReferenceParameter(this.GetParameterInfo(ARP));
		}

		private AttachmentReferenceParameterInfo GetParameterInfo(AttachmentParameter ARP)
		{
			TextBox ValueControl = new()
			{
				IsReadOnly = true
			};

			AttachmentReferenceParameterInfo ParameterInfo = new(this.contract, ARP, 
				ValueControl, this, this.attachmentReferenceParameters);
			ValueControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		private ParameterInfo GetParameterInfo(CalcParameter CP)
		{
			TextBox ValueControl = new()
			{
				IsReadOnly = true
			};
			Binding Binding = new("Value")
			{
				Converter = new MoneyToString()
			};
			ValueControl.SetBinding(TextBox.TextProperty, Binding);

			ParameterInfo ParameterInfo = new CalcParameterInfo(this.contract, CP, ValueControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		/// <summary>
		/// Command for adding a geo-spatial parameter
		/// </summary>
		public ICommand AddGeoParameter => this.addGeoParameter;

		/// <summary>
		/// Adds a geo-spatial parameter to the design.
		/// </summary>
		public async Task ExecuteAddGeoParameter()
		{
			GeoParameter GP = new()
			{
				Name = FindNewName("Geo", this.AllParameterInfos),
				Descriptions = [await defaultParameterDescription.ToHumanReadableText("en")],
				Expression = string.Empty,
				Guide = string.Empty,
				Max = null,
				MaxIncluded = false,
				Min = null,
				MinIncluded = false,
				Value = null,
				Protection = ProtectionLevel.Normal
			};

			this.AddParameter(this.GetParameterInfo(GP));
		}

		private ParameterInfo GetParameterInfo(GeoParameter GP)
		{
			TextBox ValueControl = this.CreateTextBox("Value", new GeoPositionToGpsString(), this.Parameter_TextChanged);
			TextBox MinControl = this.CreateTextBox("Min", new GeoPositionToGpsString(), this.Parameter_MinTextChanged);
			TextBox MaxControl = this.CreateTextBox("Max", new GeoPositionToGpsString(), this.Parameter_MaxTextChanged);

			CheckBox MinIncludedControl = new();
			MinIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MinIncluded");
			MinIncludedControl.Checked += this.Parameter_MinIncludedCheckedChanged;
			MinIncludedControl.Unchecked += this.Parameter_MinIncludedCheckedChanged;

			CheckBox MaxIncludedControl = new();
			MaxIncludedControl.SetBinding(ToggleButton.IsCheckedProperty, "MaxIncluded");
			MaxIncludedControl.Checked += this.Parameter_MaxIncludedCheckedChanged;
			MaxIncludedControl.Unchecked += this.Parameter_MaxIncludedCheckedChanged;

			ParameterInfo ParameterInfo = new GeoParameterInfo(this.contract, GP, ValueControl, MinControl, MinIncludedControl,
				MaxControl, MaxIncludedControl, this, this.parameters);
			ValueControl.Tag = ParameterInfo;
			MinControl.Tag = ParameterInfo;
			MaxControl.Tag = ParameterInfo;
			MinIncludedControl.Tag = ParameterInfo;
			MaxIncludedControl.Tag = ParameterInfo;

			return ParameterInfo;
		}

		private void AddParameter(ParameterInfo Parameter)
		{
			ParameterInfo[] Parameters = this.Parameters;
			int c = Parameters.Length;

			Array.Resize(ref Parameters, c + 1);
			Parameters[c] = Parameter;

			this.Parameters = Parameters;
		}

		/// <summary>
		/// Removes a parameter from the design
		/// </summary>
		/// <param name="Parameter">Parameter to remove</param>
		public void RemoveParameter(ParameterInfo Parameter)
		{
			ParameterInfo[] Parameters = this.Parameters;
			int i = Array.IndexOf(Parameters, Parameter);
			if (i < 0)
				return;

			int c = Parameters.Length;

			if (i < c - 1)
				Array.Copy(Parameters, i + 1, Parameters, i, c - i - 1);

			Array.Resize(ref Parameters, c - 1);

			this.Parameters = Parameters;
		}

		private void AddRoleReferenceParameter(RoleReferenceParameterInfo Parameter)
		{
			RoleReferenceParameterInfo[] Parameters = this.RoleReferenceParameters;
			int c = Parameters.Length;

			Array.Resize(ref Parameters, c + 1);
			Parameters[c] = Parameter;

			this.RoleReferenceParameters = Parameters;
		}

		/// <summary>
		/// Removes a role reference parameter from the design
		/// </summary>
		/// <param name="Parameter">Parameter to remove</param>
		public void RemoveRoleReferenceParameter(RoleReferenceParameterInfo Parameter)
		{
			RoleReferenceParameterInfo[] Parameters = this.RoleReferenceParameters;
			int i = Array.IndexOf(Parameters, Parameter);
			if (i < 0)
				return;

			int c = Parameters.Length;

			if (i < c - 1)
				Array.Copy(Parameters, i + 1, Parameters, i, c - i - 1);

			Array.Resize(ref Parameters, c - 1);

			this.RoleReferenceParameters = Parameters;
		}

		private void AddContractReferenceParameter(ContractReferenceParameterInfo Parameter)
		{
			ContractReferenceParameterInfo[] Parameters = this.ContractReferenceParameters;
			int c = Parameters.Length;

			Array.Resize(ref Parameters, c + 1);
			Parameters[c] = Parameter;

			this.ContractReferenceParameters = Parameters;
		}

		/// <summary>
		/// Removes a contract reference parameter from the design
		/// </summary>
		/// <param name="Parameter">Parameter to remove</param>
		public void RemoveContractReferenceParameter(ContractReferenceParameterInfo Parameter)
		{
			ContractReferenceParameterInfo[] Parameters = this.ContractReferenceParameters;
			int i = Array.IndexOf(Parameters, Parameter);
			if (i < 0)
				return;

			int c = Parameters.Length;

			if (i < c - 1)
				Array.Copy(Parameters, i + 1, Parameters, i, c - i - 1);

			Array.Resize(ref Parameters, c - 1);

			this.ContractReferenceParameters = Parameters;
		}

		private void AddAttachmentReferenceParameter(AttachmentReferenceParameterInfo Parameter)
		{
			AttachmentReferenceParameterInfo[] Parameters = this.AttachmentReferenceParameters;
			int c = Parameters.Length;

			Array.Resize(ref Parameters, c + 1);
			Parameters[c] = Parameter;

			this.AttachmentReferenceParameters = Parameters;
		}

		/// <summary>
		/// Removes a contract reference parameter from the design
		/// </summary>
		/// <param name="Parameter">Parameter to remove</param>
		public void RemoveAttachmentReferenceParameter(AttachmentReferenceParameterInfo Parameter)
		{
			AttachmentReferenceParameterInfo[] Parameters = this.AttachmentReferenceParameters;
			int i = Array.IndexOf(Parameters, Parameter);
			if (i < 0)
				return;

			int c = Parameters.Length;

			if (i < c - 1)
				Array.Copy(Parameters, i + 1, Parameters, i, c - i - 1);

			Array.Resize(ref Parameters, c - 1);

			this.AttachmentReferenceParameters = Parameters;
		}

		/// <summary>
		/// New command
		/// </summary>
		public ICommand New => this.@new;

		private Task ExecuteNewContract()
		{
			return this.ExecuteNewContract(true);
		}

		private async Task ExecuteNewContract(bool QueryUser)
		{
			try
			{
				if (QueryUser && !await MainWindow.Confirm("Are you sure you want clear the form and lose all data that has not been saved?"))
					return;

				this.Visibility = ContractVisibility.Public;
				this.PartsMode = ContractParts.TemplateOnly;
				this.ArchiveOptional = Waher.Content.Duration.Zero;
				this.ArchiveRequired = Waher.Content.Duration.Zero;
				this.Duration = Waher.Content.Duration.Zero;
				this.SignBefore = null;
				this.SignAfter = null;
				this.Roles = [];
				this.Parts = [];
				this.Parameters = [];
				this.RoleReferenceParameters = [];
				this.ContractReferenceParameters = [];
				this.AttachmentReferenceParameters = [];
				this.MachineReadable = string.Empty;
				this.ForMachines = null;
				this.ContractId = string.Empty;

				await this.GenerateContract();	// Also resets languages and texts.
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Load command
		/// </summary>
		public ICommand LoadCommand => this.load;

		private async Task ExecuteLoadContract()
		{
			try
			{
				OpenFileDialog Dialog = new()
				{
					CheckFileExists = true,
					CheckPathExists = true,
					DefaultExt = "xml",
					Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*",
					Multiselect = false,
					ShowReadOnly = true,
					Title = "Load Smart Contract"
				};

				bool? Result = Dialog.ShowDialog(MainWindow.currentInstance);
				if (!Result.HasValue || !Result.Value)
					return;

				MainWindow.MouseHourglass();

				string FileName = Dialog.FileName;
				ContractsClient Client = this.Network?.Legal?.Contracts;
				ParsedContract Parsed = await Task.Run(() =>
				{
					XmlDocument Doc = new()
					{
						PreserveWhitespace = true
					};

					Doc.Load(FileName);

					return Waher.Networking.XMPP.Contracts.Contract.Parse(Doc, Client);
				});

				Contract Contract = Parsed?.Contract
					?? throw new InvalidOperationException("Not a valid Smart Contract file.");

				if (!Contract.CanActAsTemplate)
					throw new InvalidOperationException("Contract is not a template.");

				await this.SetContract(Contract);
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
			finally
			{
				MainWindow.MouseDefault();
			}
		}

		/// <summary>
		/// Includes texts in the contract, that have been edited just before.
		/// </summary>
		private async Task UpdateContract()
		{
			await this.NormalizeMachineReadableXml();
			await this.UpdateHumanReadable(0);
		}

		/// <summary>
		/// Save command
		/// </summary>
		public ICommand SaveCommand => this.save;

		private async Task ExecuteSaveContract()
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
					Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*",
					OverwritePrompt = true,
					Title = "Save Smart Contract"
				};

				bool? Result = Dialog.ShowDialog(MainWindow.currentInstance);
				if (!Result.HasValue || !Result.Value)
					return;

				await this.UpdateContract();

				string Xml = this.contract.ToXml();
				(string Pretty, _) = Xml.ToPrettyXml();

				await File.WriteAllTextAsync(Dialog.FileName, Pretty);
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
		}

		/// <summary>
		/// Import command
		/// </summary>
		public ICommand ImportCommand => this.import;

		private async Task ExecuteImportContract()
		{
			try
			{
				OpenFileDialog Dialog = new()
				{
					CheckFileExists = true,
					CheckPathExists = true,
					DefaultExt = "docx",
					Filter = "Microsoft Word Files (*.docx)|*.docx",
					Multiselect = false,
					ShowReadOnly = true,
					Title = "Import from Microsoft Word"
				};

				bool? Result = Dialog.ShowDialog(MainWindow.currentInstance);
				if (!Result.HasValue || !Result.Value)
					return;

				MainWindow.MouseHourglass();

				string FileName = Dialog.FileName;
				string Language = null;
				string Markdown = await Task.Run(() =>
				{
					string TempFileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString().Replace("-", string.Empty)) + ".docx";

					try
					{
						File.Copy(FileName, TempFileName, true);
						return WordUtilities.ExtractAsMarkdown(TempFileName, true, out Language);
					}
					finally
					{
						File.Delete(TempFileName);
					}
				});

				await this.ExecuteNewContract(false);

				if (ContractUtilities.ExtractParameters(ref Markdown, out Dictionary<string, ParameterInformation> HeaderInfo))
				{
					foreach (KeyValuePair<string, ParameterInformation> P in HeaderInfo)
					{
						switch (P.Value.Type)
						{
							case ParameterType.String:
							default:
								await this.ExecuteAddStringParameter(P.Value.Name, null, P.Value.MaxLength,
									GetDescriptions(P.Value.Values));
								break;

							case ParameterType.Boolean:
								if ((P.Value.Values?.Count ?? 0) > 0 && CommonTypes.TryParse(P.Value.Values[0], out bool b))
									await this.ExecuteAddBooleanParameter(P.Value.Name, b, defaultParameterDescription);
								else
									await this.ExecuteAddBooleanParameter(P.Value.Name, null, defaultParameterDescription);
								break;

							case ParameterType.StringWithOptions:
								StringBuilder RegEx = new();
								bool First = true;

								foreach (OptionInformation Option in P.Value.Options)
								{
									if (First)
										First = false;
									else
										RegEx.Append('|');

									RegEx.Append(CommonTypes.RegexStringEncode(Option.Value));
									RegEx.Append(".*");
								}

								RegEx.Append("|.*");

								await this.ExecuteAddStringParameter(P.Value.Name, RegEx.ToString(), P.Value.MaxLength,
									GetDescriptions(P.Value.Values));
								break;

							case ParameterType.ListOfOptions:
								RegEx = new();
								First = true;

								RegEx.Append("^(");

								foreach (OptionInformation Option in P.Value.Options)
								{
									if (First)
										First = false;
									else
										RegEx.Append('|');

									RegEx.Append(CommonTypes.RegexStringEncode(Option.Value));
								}

								RegEx.Append(")$");

								await this.ExecuteAddStringParameter(P.Value.Name, RegEx.ToString(), P.Value.MaxLength,
									GetDescriptions(P.Value.Values));
								break;

							case ParameterType.Date:
								if ((P.Value.Values?.Count ?? 0) > 0 &&
									(DateTime.TryParseExact(P.Value.Values[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime TP) ||
									P.Value.Values[0].TryParseDate(out TP)))
								{
									await this.ExecuteAddDateParameter(P.Value.Name, TP, defaultParameterDescription);
								}
								else
									await this.ExecuteAddDateParameter(P.Value.Name, null, defaultParameterDescription);
								break;

							case ParameterType.DateTime:
								if ((P.Value.Values?.Count ?? 0) > 0 && P.Value.Values[0].TryParseXmlTZ(out TP))
									await this.ExecuteAddDateTimeParameter(P.Value.Name, TP, defaultParameterDescription);
								else
									await this.ExecuteAddDateTimeParameter(P.Value.Name, null, defaultParameterDescription);
								break;

							case ParameterType.Time:
								if ((P.Value.Values?.Count ?? 0) > 0 && TimeSpan.TryParse(P.Value.Values[0], out TimeSpan TS))
									await this.ExecuteAddTimeParameter(P.Value.Name, TS, defaultParameterDescription);
								else
									await this.ExecuteAddTimeParameter(P.Value.Name, null, defaultParameterDescription);
								break;

							case ParameterType.Number:
								if ((P.Value.Values?.Count ?? 0) > 0 && CommonTypes.TryParse(P.Value.Values[0], out decimal d))
									await this.ExecuteAddNumericParameter(P.Value.Name, d, defaultParameterDescription);
								else
									await this.ExecuteAddNumericParameter(P.Value.Name, null, defaultParameterDescription);
								break;
						}
					}
				}

				if (string.IsNullOrEmpty(Language))
					Language = this.Language;
				else
				{
					this.Languages = new string[] { Language }.ToIso639_1();
					this.Language = Language;
				}

				HumanReadableText Text = await Markdown.ToHumanReadableText(Language)
					?? throw new InvalidOperationException("The document does not contain any text.");

				Markdown = await Text.GenerateMarkdown(this.Contract);

				StringBuilder sb = new();
				Text.Serialize(sb);

				XmlDocument Doc = [];
				Doc.LoadXml(sb.ToString());

				LinkedList<XmlElement> Elements = [];
				Elements.AddLast(Doc.DocumentElement);

				while (Elements.First is not null)
				{
					XmlElement E = Elements.First.Value;
					Elements.RemoveFirst();

					if (E.LocalName == "parameter")
					{
						string ParameterName = XML.Attribute(E, "name");
						if (!string.IsNullOrEmpty(ParameterName))
							Markdown = Markdown.Replace("`" + ParameterName + "`", "[%" + ParameterName + "]");
					}

					foreach (XmlNode N in E.ChildNodes)
					{
						if (N is XmlElement E2)
							Elements.AddLast(E2);
					}
				}

				this.ShowText(this.contract, Language, Markdown);
				this.MachineReadable = "<Nop xmlns=\"https://paiwise.tagroot.io/Schema/PaymentInstructions.xsd\" />";
				this.ContractId = Path.GetFileNameWithoutExtension(FileName);

				await this.ValidateParameters();
				await this.UpdateContract();
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
			finally
			{
				MainWindow.MouseDefault();
			}
		}

		private static string[] GetDescriptions(List<string> Descriptions)
		{
			if (Descriptions is null || Descriptions.Count == 0 ||
				(Descriptions.Count == 1 && string.IsNullOrEmpty(Descriptions[0])))
			{
				return [defaultParameterDescription];
			}
			else
				return [.. Descriptions];
		}

		/// <summary>
		/// Command for adding languages
		/// </summary>
		public ICommand AddLanguage => this.addLanguage;

		private Task ExecuteAddLanguage()
		{
			AddLanguageDialog Dialog = new()
			{
				Owner = MainWindow.DialogOwner,
				WindowStartupLocation = WindowStartupLocation.CenterOwner
			};
			AddLanguageModel Model = new(Dialog);

			bool? Result = Dialog.ShowDialog();
			if (!Result.HasValue || !Result.Value)
				return Task.CompletedTask;

			string Language = Model.SelectedLanguage;
			if (string.IsNullOrEmpty(Language))
				return Task.CompletedTask;

			this.Languages = this.Languages.ToCodes().Append(Language).ToIso639_1();
			this.Language = Language.ToLower();

			return Task.CompletedTask;
		}

		/// <summary>
		/// Command for removing languages
		/// </summary>
		public ICommand RemoveLanguage => this.removeLanguage;

		private bool CanExecuteRemoveLanguage()
		{
			return !string.IsNullOrEmpty(this.Language) && this.Languages.Length >= 2;
		}

		private async Task ExecuteRemoveLanguage()
		{
			string Language = this.Language;

			if (!await MainWindow.Confirm("Are you sure you want to remove language " + Language + " from the contract?"))
				return;

			foreach (ParameterInfo PI in this.AllParameterInfos)
				PI.Parameter.Descriptions = PI.Parameter.Descriptions.Remove(Language);

			foreach (RoleInfo RI in this.Roles)
				RI.Role.Descriptions = RI.Role.Descriptions.Remove(Language);

			this.contract.ForHumans = this.contract.ForHumans.Remove(Language);

			// The texts removed are neither stored again, nor translated.

			this.textContract = null;
			this.lastLanguage = string.Empty;

			this.Languages = this.Languages.ToCodes().Remove(Language).ToIso639_1();
			this.Language = this.contract.DefaultLanguage;
		}

		/// <summary>
		/// Key to use when calling the OpenAI service.
		/// </summary>
		public string OpenAiKey
		{
			get => this.openAiKey.Value;
			set => this.openAiKey.Value = value;
		}

		/// <summary>
		/// Propose command
		/// </summary>
		public ICommand Propose => this.propose;

		private bool CanExecuteProposeContract()
		{
			return this.Connected &&
				(this.ParametersOk || this.PartsMode == ContractParts.TemplateOnly) &&
				!string.IsNullOrEmpty(this.ContractId) &&
				this.contract.ForMachines is not null;
		}

		/// <inheritdoc/>
		protected override Task StateChanged(XmppState NewState)
		{
			this.propose.RaiseCanExecuteChanged();
			return base.StateChanged(NewState);
		}

		private async Task ExecuteProposeContract()
		{
			try
			{
				LegalModel LegalModel = this.Network.Legal;

				if (!await MainWindow.Confirm("Are you sure you want to propose the designed template to " + LegalModel.Contracts.ComponentAddress + "?"))
					return;

				MainWindow.MouseHourglass();

				await this.UpdateContract();

				Contract Contract = await LegalModel.Contracts.CreateContractAsync(this.contract.ForMachines, this.contract.ForHumans, this.contract.Roles,
					this.contract.Parts, this.contract.Parameters, this.contract.Visibility, this.contract.PartsMode, this.contract.Duration,
					this.contract.ArchiveRequired, this.contract.ArchiveOptional, this.contract.SignAfter, this.contract.SignBefore,
					this.contract.CanActAsTemplate);

				await RuntimeSettings.SetAsync("Contract.Template." + this.ContractId, Contract.ContractId);
				LegalModel.ContractTemplateAdded(this.ContractId, Contract);

				MainWindow.SuccessBox("Template successfully proposed. The template ID, which has been copied to the clipboard, is: " + Contract.ContractId);
				Clipboard.SetText(Contract.ContractId);

				StringBuilder Url = new();

				Url.Append("https://");
				Url.Append(this.Network.XmppServer);
				Url.Append("/Contract.md?ID=");
				Url.Append(Contract.ContractId);

				MainWindow.OpenUrl(Url.ToString());
			}
			catch (Exception ex)
			{
				MainWindow.ErrorBox(ex.Message);
			}
		}
	}
}
