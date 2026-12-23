using LegalLab.Extensions;
using LegalLab.Models.Network;
using LegalLab.Models.Standards;
using LegalLab.Tabs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Waher.Content.Markdown;
using Waher.Events;
using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Contracts;
using Waher.Networking.XMPP.Contracts.EventArguments;
using Waher.Networking.XMPP.Contracts.HumanReadable;
using Waher.Networking.XMPP.Contracts.HumanReadable.BlockElements;
using Waher.Networking.XMPP.Contracts.HumanReadable.InlineElements;
using Waher.Networking.XMPP.HttpFileUpload;
using Waher.Persistence;
using Waher.Runtime.Collections;
using Waher.Runtime.Inventory;
using Waher.Runtime.Language;
using Waher.Runtime.Settings;
using Waher.Security;

namespace LegalLab.Models.Legal
{
	/// <summary>
	/// Legal ID Model
	/// </summary>
	[Singleton]
	public class LegalModel : ComponentModel
	{
		private readonly PersistedProperty<string> firstName;
		private readonly PersistedProperty<string> middleName;
		private readonly PersistedProperty<string> lastName;
		private readonly PersistedProperty<string> personalNumber;
		private readonly PersistedProperty<string> address;
		private readonly PersistedProperty<string> address2;
		private readonly PersistedProperty<string> zip;
		private readonly PersistedProperty<string> area;
		private readonly PersistedProperty<string> city;
		private readonly PersistedProperty<string> region;
		private readonly PersistedProperty<string> country;
		private readonly PersistedProperty<string> nationality;
		private readonly PersistedProperty<string> gender;
		private readonly PersistedProperty<string> eMail;
		private readonly PersistedProperty<DateTime?> birthDate;

		private readonly PersistedProperty<string> orgName;
		private readonly PersistedProperty<string> orgDepartment;
		private readonly PersistedProperty<string> orgRole;
		private readonly PersistedProperty<string> orgNumber;
		private readonly PersistedProperty<string> orgAddress;
		private readonly PersistedProperty<string> orgAddress2;
		private readonly PersistedProperty<string> orgZip;
		private readonly PersistedProperty<string> orgArea;
		private readonly PersistedProperty<string> orgCity;
		private readonly PersistedProperty<string> orgRegion;
		private readonly PersistedProperty<string> orgCountry;

		private readonly PersistedProperty<string> previewId;
		private readonly PersistedProperty<bool> autoSignProposals;

		private readonly Property<Contract> template;
		private readonly Property<TemplateReferenceModel[]> templates;
		private readonly Property<ContractReferenceModel[]> existingContracts;
		private readonly Property<string> contractTemplateName;
		private readonly Property<string> existingContractId;
		private readonly Property<bool> isTemplate;
		private readonly Property<bool> isContract;

		private readonly ObservableCollection<IdentityWrapper> identities = [];     // Only used by the GUI thread.

		private readonly Command preview;
		private readonly Command apply;

		private readonly ContractsClient contracts;
		private readonly HttpFileUploadClient httpFileUploadClient;
		private ContractModel currentContract;
		private int loadNr = 0;

		/// <summary>
		/// Legal ID Model
		/// </summary>
		/// <param name="Client">XMPP Client</param>
		/// <param name="ComponentJid">Component JID</param>
		/// <param name="FileUploadJid">HTTP File Upload JID.</param>
		/// <param name="MaxFileSize">Maximum file size for file uploads.</param>
		public LegalModel(XmppClient Client, string ComponentJid, string FileUploadJid, long? MaxFileSize)
			: base(Client)
		{
			this.Add(this.firstName = new PersistedProperty<string>("Legal", nameof(this.FirstName), true, string.Empty, this));
			this.Add(this.middleName = new PersistedProperty<string>("Legal", nameof(this.MiddleName), true, string.Empty, this));
			this.Add(this.lastName = new PersistedProperty<string>("Legal", nameof(this.LastName), true, string.Empty, this));
			this.Add(this.personalNumber = new PersistedProperty<string>("Legal", nameof(this.PersonalNumber), true, string.Empty, this));
			this.Add(this.address = new PersistedProperty<string>("Legal", nameof(this.Address), true, string.Empty, this));
			this.Add(this.address2 = new PersistedProperty<string>("Legal", nameof(this.Address2), true, string.Empty, this));
			this.Add(this.zip = new PersistedProperty<string>("Legal", nameof(this.Zip), true, string.Empty, this));
			this.Add(this.area = new PersistedProperty<string>("Legal", nameof(this.Area), true, string.Empty, this));
			this.Add(this.city = new PersistedProperty<string>("Legal", nameof(this.City), true, string.Empty, this));
			this.Add(this.region = new PersistedProperty<string>("Legal", nameof(this.Region), true, string.Empty, this));
			this.Add(this.country = new PersistedProperty<string>("Legal", nameof(this.Country), true, string.Empty, this));
			this.Add(this.nationality = new PersistedProperty<string>("Legal", nameof(this.Nationality), true, string.Empty, this));
			this.Add(this.gender = new PersistedProperty<string>("Legal", nameof(this.Gender), true, string.Empty, this));
			this.Add(this.eMail = new PersistedProperty<string>("Legal", nameof(this.EMail), true, string.Empty, this));
			this.Add(this.birthDate = new PersistedProperty<DateTime?>("Legal", nameof(this.BirthDate), true, null, this));

			this.Add(this.orgName = new PersistedProperty<string>("Legal", nameof(this.OrgName), true, string.Empty, this));
			this.Add(this.orgDepartment = new PersistedProperty<string>("Legal", nameof(this.OrgDepartment), true, string.Empty, this));
			this.Add(this.orgRole = new PersistedProperty<string>("Legal", nameof(this.OrgRole), true, string.Empty, this));
			this.Add(this.orgNumber = new PersistedProperty<string>("Legal", nameof(this.OrgNumber), true, string.Empty, this));
			this.Add(this.orgAddress = new PersistedProperty<string>("Legal", nameof(this.OrgAddress), true, string.Empty, this));
			this.Add(this.orgAddress2 = new PersistedProperty<string>("Legal", nameof(this.OrgAddress2), true, string.Empty, this));
			this.Add(this.orgZip = new PersistedProperty<string>("Legal", nameof(this.OrgZip), true, string.Empty, this));
			this.Add(this.orgArea = new PersistedProperty<string>("Legal", nameof(this.OrgArea), true, string.Empty, this));
			this.Add(this.orgCity = new PersistedProperty<string>("Legal", nameof(this.OrgCity), true, string.Empty, this));
			this.Add(this.orgRegion = new PersistedProperty<string>("Legal", nameof(this.OrgRegion), true, string.Empty, this));
			this.Add(this.orgCountry = new PersistedProperty<string>("Legal", nameof(this.OrgCountry), true, string.Empty, this));

			this.Add(this.previewId = new PersistedProperty<string>("Legal", nameof(this.PreviewId), true, string.Empty, this));
			this.Add(this.autoSignProposals = new PersistedProperty<bool>("Legal", nameof(this.AutoSignProposals), true, false, this));

			this.template = new Property<Contract>(nameof(this.Template), null, this);
			this.templates = new Property<TemplateReferenceModel[]>(nameof(this.Templates), [], this);
			this.contractTemplateName = new Property<string>(nameof(this.ContractTemplateName), string.Empty, this);
			this.existingContracts = new Property<ContractReferenceModel[]>(nameof(this.ExistingContracts), [], this);
			this.existingContractId = new Property<string>(nameof(this.ExistingContractId), string.Empty, this);
			this.isTemplate = new Property<bool>(nameof(this.IsTemplate), false, this);
			this.isContract = new Property<bool>(nameof(this.IsContract), false, this);

			this.preview = new Command(this.CanExecuteApply, this.ExecutePreview);
			this.apply = new Command(this.CanExecuteApply, this.ExecuteApply);

			this.contracts = new ContractsClient(Client, ComponentJid);
			this.contracts.EnableE2eEncryption();
			this.contracts.IdentityUpdated += this.Contracts_IdentityUpdated;
			this.contracts.ContractCreated += this.Contracts_ContractCreated;
			this.contracts.ContractDeleted += this.Contracts_ContractDeleted;
			this.contracts.PetitionForIdentityReceived += this.Contracts_PetitionForIdentityReceived;
			this.contracts.ClientMessage += this.Contracts_ClientMessage;
			this.contracts.ContractProposalReceived += this.Contracts_ContractProposalReceived;
			this.contracts.IdentityReview += this.Contracts_IdentityReview;
			this.contracts.PetitionClientUrlReceived += this.Contracts_PetitionClientUrlReceived;
			this.contracts.PetitionForContractReceived += this.Contracts_PetitionForContractReceived;
			this.contracts.PetitionForPeerReviewIDReceived += this.Contracts_PetitionForPeerReviewIDReceived;
			this.contracts.PetitionForSignatureReceived += this.Contracts_PetitionForSignatureReceived;

			// ContractUpdated and ContractSigned are handled in the ContractModel

			this.httpFileUploadClient = new HttpFileUploadClient(Client, FileUploadJid, MaxFileSize);
		}

		private Task Contracts_PetitionForSignatureReceived(object Sender, SignaturePetitionEventArgs e)
		{
			PersonalInformation PersonalInfo = e.RequestorIdentity.GetPersonalInformation();
			StringBuilder Question = new();

			Question.Append("A petition for your signature has been received for the following purpose: ");
			Question.Append(e.Purpose);
			Question.Append(" The petition was sent by");

			AppendPersonalInfo(Question, PersonalInfo);

			Append(Question, e.RequestorBareJid, ", from ", string.Empty);
			Question.Append(". Do you want to sign?");

			return AnswerPetition(Question.ToString(), async (Accept) =>
			{
				byte[] Signature = Accept ? await this.contracts.SignAsync(e.ContentToSign, SignWith.CurrentKeys) : [];

				await this.contracts.PetitionSignatureResponseAsync(e.SignatoryIdentityId,
					e.ContentToSign, Signature, e.PetitionId, e.RequestorBareJid, Accept);
			});
		}

		/// <summary>
		/// Lets the user answer a petition. No response is sent, if the user cancels.
		/// </summary>
		/// <param name="Question">Question to ask</param>
		/// <param name="Respond">Method sending the response.</param>
		private static async Task AnswerPetition(string Question, Func<bool, Task> Respond)
		{
			try
			{
				switch (await MainWindow.MessageBox(Question, "Petition received", MessageBoxButton.YesNoCancel,
					MessageBoxImage.Question, MessageBoxResult.No))
				{
					case MessageBoxResult.Yes:
						await Respond(true);
						break;

					case MessageBoxResult.No:
						await Respond(false);
						break;
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				MainWindow.ErrorBox(ex.Message);
			}
		}

		private Task Contracts_PetitionForPeerReviewIDReceived(object Sender, SignaturePetitionEventArgs e)
		{
			return Task.CompletedTask;  // TODO
		}

		private Task Contracts_PetitionForContractReceived(object Sender, ContractPetitionEventArgs e)
		{
			PersonalInformation PersonalInfo = e.RequestorIdentity.GetPersonalInformation();
			StringBuilder Question = new();

			Question.Append("A petition for your contract with ID ");
			Question.Append(e.RequestedContractId);
			Question.Append(" has been received for the following purpose: ");
			Question.Append(e.Purpose);
			Question.Append(" The petition was sent by");

			AppendPersonalInfo(Question, PersonalInfo);

			Append(Question, e.RequestorBareJid, ", from ", string.Empty);
			Question.Append(". Do you want to give access to the contract?");

			return AnswerPetition(Question.ToString(), (Accept) => this.contracts.PetitionContractResponseAsync(
				e.RequestedContractId, e.PetitionId, e.RequestorBareJid, Accept));
		}

		private static void AppendPersonalInfo(StringBuilder Question, PersonalInformation PersonalInfo)
		{
			Append(Question, PersonalInfo.FullName, " ", string.Empty);
			Append(Question, PersonalInfo.PersonalNumber, " (", ")");

			Question.Append(", at");

			Append(Question, PersonalInfo.Address, " ", string.Empty);
			Append(Question, PersonalInfo.Address2, " ", string.Empty);
			Append(Question, PersonalInfo.PostalCode, " ", string.Empty);
			Append(Question, PersonalInfo.Area, " ", string.Empty);
			Append(Question, PersonalInfo.City, " ", string.Empty);
			Append(Question, PersonalInfo.Region, " ", string.Empty);

			string s = PersonalInfo.Country;
			if (!string.IsNullOrEmpty(s))
			{
				if (Iso_3166_1.CodeToCountry(s, out string Country))
					s = Country;

				Append(Question, s, " ", string.Empty);
			}
		}

		private Task Contracts_PetitionClientUrlReceived(object Sender, PetitionClientUrlEventArgs e)
		{
			MainWindow.OpenUrl(e.ClientUrl);
			return Task.CompletedTask;
		}

		private Task Contracts_IdentityReview(object Sender, IdentityReviewEventArgs e)
		{
			return Task.CompletedTask;  // TODO
		}

		private async Task Contracts_ContractProposalReceived(object Sender, ContractProposalEventArgs e)
		{
			if (!this.AutoSignProposals &&
				!await MainWindow.Confirm("You have received a proposal to sign a contract as " +
				e.Role + ", with the following message:\r\n\r\n" + e.MessageText +
				"\r\n\r\nDo you want to review the contract?"))
			{
				return;
			}

			await MainWindow.CallOnGuiThread(async () =>
			{
				MainWindow.SelectTab(MainWindow.currentInstance.ContractsTab);

				this.contractTemplateName.Value = string.Empty;
				this.existingContractId.Value = e.ContractId;

				await this.LoadContract(e.ContractId, false, null);

				// If the proposed contract could not be loaded, another contract is shown.

				if (this.AutoSignProposals && this.currentContract?.ContractId == e.ContractId)
					await this.currentContract.SignAsRole(e.Role, false);
			});
		}

		private async Task Contracts_ContractCreated(object Sender, ContractReferenceEventArgs e)
		{
			Contract Contract = await this.contracts.GetContractAsync(e.ContractId);
			await this.UpdateContactReference(Contract);
		}

		private Task Contracts_ContractDeleted(object Sender, ContractReferenceEventArgs e)
		{
			return this.RemoveContract(e.ContractId);
		}

		internal async Task Contracts_ContractUpdated(object _, ContractReferenceEventArgs e,
			Contract Contract)
		{
			try
			{
				switch (Contract.State)
				{
					case ContractState.Failed:
					case ContractState.Obsoleted:
					case ContractState.Deleted:
					case ContractState.Rejected:
						await this.RemoveContract(e.ContractId);
						break;

					default:
						await this.UpdateContactReference(Contract);
						break;
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		private async Task UpdateContactReference(Contract Contract)
		{
			StringBuilder sb = new();

			sb.Append(Contract.Created.ToShortDateString());
			sb.Append(", ");
			sb.Append(Contract.Created.ToLongTimeString());
			sb.Append(", ");
			sb.Append(await GetCategory(Contract));

			await RuntimeSettings.SetAsync("Contract.Id." + Contract.ContractId, sb.ToString());

			await MainWindow.UpdateGui(() =>
			{
				this.ContractAdded(sb.ToString(), Contract);
				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Gets the category of a contract
		/// </summary>
		/// <param name="Contract">Contract</param>
		/// <returns>Contract Category</returns>
		public static async Task<string> GetCategory(Contract Contract)
		{
			HumanReadableText[] Localizations = Contract.ForHumans;
			string Language = MainWindow.DesignModel?.Language ?? Translator.DefaultLanguageCode;

			foreach (HumanReadableText Localization in Localizations)
			{
				if (!string.Equals(Localization.Language, Language, StringComparison.OrdinalIgnoreCase))
					continue;

				foreach (BlockElement Block in Localization.Body)
				{
					if (Block is Section Section)
					{
						MarkdownOutput Markdown = new();

						foreach (InlineElement Item in Section.Header)
							await Item.GenerateMarkdown(Markdown, 1, 0, new Waher.Networking.XMPP.Contracts.HumanReadable.MarkdownSettings(Contract, MarkdownType.ForRendering));

						MarkdownDocument Doc = await MarkdownDocument.CreateAsync(Markdown.ToString());

						return (await Doc.GeneratePlainText()).Trim();
					}
				}
			}

			return null;
		}

		public async Task RemoveContract(string ContractId)
		{
			ChunkedList<string> Keys = [];

			await MainWindow.UpdateGui(() =>
			{
				ChunkedList<TemplateReferenceModel> TemplatesToKeep = [];
				ChunkedList<ContractReferenceModel> ExistingContractsToKeep = [];

				foreach (TemplateReferenceModel Model in this.Templates)
				{
					if (Model.ContractId == ContractId)
						Keys.Add("Contract.Template." + Model.TemplateName);
					else
						TemplatesToKeep.Add(Model);
				}

				foreach (ContractReferenceModel Model in this.ExistingContracts)
				{
					if (Model.ContractId == ContractId)
						Keys.Add("Contract.Id." + ContractId);
					else
						ExistingContractsToKeep.Add(Model);
				}

				if (TemplatesToKeep.Count < this.Templates.Length)
					this.Templates = [.. TemplatesToKeep];

				if (ExistingContractsToKeep.Count < this.ExistingContracts.Length)
					this.ExistingContracts = [.. ExistingContractsToKeep];

				if (this.Template?.ContractId == ContractId)
				{
					// The contract is still shown, but there is no longer a reference that can be removed.

					this.IsTemplate = false;
					this.IsContract = false;

					this.currentContract?.UpdateCommands();
				}

				return Task.CompletedTask;
			});

			foreach (string Key in Keys)
				await RuntimeSettings.DeleteAsync(Key);
		}

		private Task Contracts_ClientMessage(object Sender, ClientMessageEventArgs e)
		{
			StringBuilder sb = new();

			sb.Append("Identity application processed.");

			if (e.IsValid.HasValue)
			{
				if (e.IsValid.Value)
					sb.AppendLine(" Application has been validated.");
				else
					sb.AppendLine(" Application has been rejected.");
			}
			else
				sb.AppendLine(" Application could not be validated or rejected.");

			AppendList(sb, "Valid claims: ", e.ValidClaims, (Claim) => Claim.Claim, null);
			AppendList(sb, "Valid photos: ", e.ValidPhotos, (Photo) => Photo.FileName, null);
			AppendList(sb, "Invalid claims: ", e.InvalidClaims, (Claim) => Claim.Claim, (Claim) => Claim.Reason);
			AppendList(sb, "Invalid photos: ", e.InvalidPhotos, (Photo) => Photo.FileName, (Photo) => Photo.Reason);
			AppendList(sb, "Unvalidated claims: ", e.UnvalidatedClaims, (Claim) => Claim, null);
			AppendList(sb, "Unvalidated photos: ", e.UnvalidatedPhotos, (Photo) => Photo, null);

			MainWindow.MessageBox(sb.ToString(), "Identity Application Validation Result",
				MessageBoxButton.OK, MessageBoxImage.Information);

			return Task.CompletedTask;
		}

		private static void AppendList<T>(StringBuilder sb, string Title, T[] Items, Func<T, string> GetName, Func<T, string> GetReason)
		{
			int i, c = Items.Length;
			if (c == 0)
				return;

			sb.AppendLine();
			sb.Append(Title);

			for (i = 0; i < c; i++)
			{
				if (i > 0)
					sb.Append(i == c - 1 ? " and " : ", ");

				sb.Append(GetName(Items[i]));

				string Reason = GetReason?.Invoke(Items[i]);
				if (!string.IsNullOrEmpty(Reason))
				{
					sb.Append(" (");
					sb.Append(Reason);
					sb.Append(')');
				}
			}

			sb.AppendLine();
		}

		/// <inheritdoc/>
		public override async Task Stop()
		{
			if (this.currentContract is not null)
				await this.currentContract.Stop();

			await base.Stop();
		}

		/// <inheritdoc/>
		public override void Dispose()
		{
			base.Dispose();

			this.contracts.Dispose();
			this.httpFileUploadClient.Dispose();
		}

		/// <inheritdoc/>
		protected override void UpdateCommands()
		{
			this.preview.RaiseCanExecuteChanged();
			this.apply.RaiseCanExecuteChanged();

			foreach (IdentityWrapper Identity in this.identities)
				Identity.UpdateCommands();

			this.currentContract?.UpdateCommands();
		}

		/// <summary>
		/// Contracts client.
		/// </summary>
		public ContractsClient Contracts => this.contracts;

		/// <summary>
		/// HTTP File Upload client.
		/// </summary>
		public HttpFileUploadClient FileUpload => this.httpFileUploadClient;

		/// <summary>
		/// Current contract model.
		/// </summary>
		public ContractModel CurrentContract => this.currentContract;

		/// <inheritdoc/>
		public override async Task Start()
		{
			await this.contracts.LoadKeys(true);

			LegalIdentity[] Identities = await this.contracts.GetLegalIdentitiesAsync();

			Dictionary<string, object> Settings = await RuntimeSettings.GetWhereKeyLikeAsync("Contract.Template.*", "*");
			SortedDictionary<string, TemplateReferenceModel> Templates = [];
			string Name;

			foreach (KeyValuePair<string, object> Setting in Settings)
			{
				if (Setting.Value is string ContractId)
				{
					Name = Setting.Key[18..];
					Templates[Name] = new TemplateReferenceModel(Name, ContractId);
				}
			}

			this.Templates = Templates.ToValueArray();

			Settings = await RuntimeSettings.GetWhereKeyLikeAsync("Contract.Id.*", "*");
			SortedDictionary<string, ContractReferenceModel> ExistingContracts = new(new ReverseOrder<string>());

			foreach (KeyValuePair<string, object> Setting in Settings)
			{
				if (Setting.Value is string Name2)
					ExistingContracts[Name2] = new ContractReferenceModel(Name2, Setting.Key[12..]);
			}

			this.ExistingContracts = ExistingContracts.ToValueArray();

			await MainWindow.UpdateGui(() =>
			{
				ContractsTab ContractsTab = MainWindow.currentInstance.ContractsTab;

				foreach (LegalIdentity Identity in Identities)
				{
					if (this.GetIdentityWrapper(Identity.Id) is null)   // Otherwise updated in the meantime.
						this.identities.Add(new IdentityWrapper(this.contracts.Client.Domain, Identity, this));
				}

				MainWindow.currentInstance.LegalIdTab.DataContext = this;
				ContractsTab.DataContext = this;
				ContractsTab.ContractCommands.DataContext = this;

				// A contract loaded using a previous connection cannot be used any more.

				ContractsTab.CreateParameters.Children.Clear();
				ContractsTab.TemplateCommands.Visibility = Visibility.Hidden;
				ContractsTab.ContractToCreate.Visibility = Visibility.Hidden;

				return Task.CompletedTask;
			});

			await base.Start();
		}

		#region Legal Identity properties

		/// <summary>
		/// First name of person
		/// </summary>
		public string FirstName
		{
			get => this.firstName.Value;
			set => this.firstName.Value = value;
		}

		/// <summary>
		/// Middle name of person
		/// </summary>
		public string MiddleName
		{
			get => this.middleName.Value;
			set => this.middleName.Value = value;
		}

		/// <summary>
		/// Last name of person
		/// </summary>
		public string LastName
		{
			get => this.lastName.Value;
			set => this.lastName.Value = value;
		}

		/// <summary>
		/// Personal number
		/// </summary>
		public string PersonalNumber
		{
			get => this.personalNumber.Value;
			set => this.personalNumber.Value = value;
		}

		/// <summary>
		/// Address
		/// </summary>
		public string Address
		{
			get => this.address.Value;
			set => this.address.Value = value;
		}

		/// <summary>
		/// Address, second row
		/// </summary>
		public string Address2
		{
			get => this.address2.Value;
			set => this.address2.Value = value;
		}

		/// <summary>
		/// ZIP or postal code
		/// </summary>
		public string Zip
		{
			get => this.zip.Value;
			set => this.zip.Value = value;
		}

		/// <summary>
		/// Area
		/// </summary>
		public string Area
		{
			get => this.area.Value;
			set => this.area.Value = value;
		}

		/// <summary>
		/// City
		/// </summary>
		public string City
		{
			get => this.city.Value;
			set => this.city.Value = value;
		}

		/// <summary>
		/// Region
		/// </summary>
		public string Region
		{
			get => this.region.Value;
			set => this.region.Value = value;
		}

		/// <summary>
		/// Country
		/// </summary>
		public string Country
		{
			get => this.country.Value;
			set => this.country.Value = value;
		}

		/// <summary>
		/// ISO 3166-1 country codes
		/// </summary>
		public static Iso_3166_1.Record[] CountryCodes => Iso_3166_1.Data;

		/// <summary>
		/// ISO 5218 gender codes
		/// </summary>
		public static Iso_5218.Record[] GenderCodes => Iso_5218.Data;

		/// <summary>
		/// Nationality
		/// </summary>
		public string Nationality
		{
			get => this.nationality.Value;
			set => this.nationality.Value = value;
		}

		/// <summary>
		/// Gender
		/// </summary>
		public string Gender
		{
			get => this.gender.Value;
			set => this.gender.Value = value;
		}

		/// <summary>
		/// Birth Date
		/// </summary>
		public DateTime? BirthDate
		{
			get => this.birthDate.Value;
			set => this.birthDate.Value = value;
		}

		/// <summary>
		/// e-Mail address
		/// </summary>
		public string EMail
		{
			get => this.eMail.Value;
			set => this.eMail.Value = value;
		}

		/// <summary>
		/// Organization name
		/// </summary>
		public string OrgName
		{
			get => this.orgName.Value;
			set => this.orgName.Value = value;
		}

		/// <summary>
		/// Organization Department
		/// </summary>
		public string OrgDepartment
		{
			get => this.orgDepartment.Value;
			set => this.orgDepartment.Value = value;
		}

		/// <summary>
		/// Organization Role
		/// </summary>
		public string OrgRole
		{
			get => this.orgRole.Value;
			set => this.orgRole.Value = value;
		}

		/// <summary>
		/// Organization number
		/// </summary>
		public string OrgNumber
		{
			get => this.orgNumber.Value;
			set => this.orgNumber.Value = value;
		}

		/// <summary>
		/// Organization Address
		/// </summary>
		public string OrgAddress
		{
			get => this.orgAddress.Value;
			set => this.orgAddress.Value = value;
		}

		/// <summary>
		/// Organization Address, second row
		/// </summary>
		public string OrgAddress2
		{
			get => this.orgAddress2.Value;
			set => this.orgAddress2.Value = value;
		}

		/// <summary>
		/// Organization ZIP or postal code
		/// </summary>
		public string OrgZip
		{
			get => this.orgZip.Value;
			set => this.orgZip.Value = value;
		}

		/// <summary>
		/// Organization Area
		/// </summary>
		public string OrgArea
		{
			get => this.orgArea.Value;
			set => this.orgArea.Value = value;
		}

		/// <summary>
		/// Organization City
		/// </summary>
		public string OrgCity
		{
			get => this.orgCity.Value;
			set => this.orgCity.Value = value;
		}

		/// <summary>
		/// Organization Region
		/// </summary>
		public string OrgRegion
		{
			get => this.orgRegion.Value;
			set => this.orgRegion.Value = value;
		}

		/// <summary>
		/// Organization Country
		/// </summary>
		public string OrgCountry
		{
			get => this.orgCountry.Value;
			set => this.orgCountry.Value = value;
		}

		/// <summary>
		/// Preview ID of legal identity application
		/// </summary>
		public string PreviewId
		{
			get => this.previewId.Value;
			set => this.previewId.Value = value;
		}

		/// <summary>
		/// If contract proposals should be auto-signed.
		/// </summary>
		public bool AutoSignProposals
		{
			get => this.autoSignProposals.Value;
			set => this.autoSignProposals.Value = value;
		}

		#endregion

		#region Legal Identities

		/// <summary>
		/// Legal Identities registered on the account.
		/// </summary>
		public ObservableCollection<IdentityWrapper> Identities => this.identities;

		private Task Contracts_IdentityUpdated(object Sender, LegalIdentityEventArgs e)
		{
			return this.IdentityUpdated(e.Identity);
		}

		/// <summary>
		/// Shows a new or updated identity.
		/// </summary>
		/// <param name="Identity">Identity</param>
		private Task IdentityUpdated(LegalIdentity Identity)
		{
			return MainWindow.UpdateGui(() =>
			{
				IdentityWrapper Wrapper = this.GetIdentityWrapper(Identity.Id);

				if (Wrapper is null)
					this.identities.Add(new IdentityWrapper(this.contracts.Client.Domain, Identity, this));
				else
					Wrapper.Update(Identity);

				return Task.CompletedTask;
			});
		}

		private IdentityWrapper GetIdentityWrapper(string Id)
		{
			foreach (IdentityWrapper Wrapper in this.identities)
			{
				if (Wrapper.Id == Id)
					return Wrapper;
			}

			return null;
		}

		#endregion

		#region Apply for new Legal Identity

		/// <summary>
		/// Preview command
		/// </summary>
		public ICommand Preview => this.preview;

		/// <summary>
		/// Apply command
		/// </summary>
		public ICommand Apply => this.apply;

		private bool CanExecuteApply()
		{
			return this.IsConnected;
		}

		private Task ExecuteApply()
		{
			return this.ExecuteApply(false);
		}

		private Task ExecutePreview()
		{
			return this.ExecuteApply(true);
		}

		private async Task ExecuteApply(bool Preview)
		{
			try
			{
				MainWindow.MouseHourglass();

				if (!Preview)
				{
					LegalIdentity[] Identities = await this.contracts.GetLegalIdentitiesAsync();

					foreach (LegalIdentity OldIdentity in Identities)
					{
						if (OldIdentity.State == IdentityState.Approved ||
							OldIdentity.State == IdentityState.Created)
						{
							try
							{
								await this.contracts.ObsoleteLegalIdentityAsync(OldIdentity.Id);
							}
							catch (Exception ex)
							{
								MainWindow.ErrorBox(ex.Message);
							}
						}
					}
				}

				List<Property> Properties = [];

				AddProperty(Properties, "FIRST", this.FirstName);
				AddProperty(Properties, "MIDDLE", this.MiddleName);
				AddProperty(Properties, "LAST", this.LastName);
				AddProperty(Properties, "PNR", this.PersonalNumber);
				AddProperty(Properties, "ADDR", this.Address);
				AddProperty(Properties, "ADDR2", this.Address2);
				AddProperty(Properties, "ZIP", this.Zip);
				AddProperty(Properties, "AREA", this.Area);
				AddProperty(Properties, "CITY", this.City);
				AddProperty(Properties, "REGION", this.Region);
				AddProperty(Properties, "COUNTRY", this.Country);
				AddProperty(Properties, "NATIONALITY", this.Nationality);
				AddProperty(Properties, "GENDER", this.Gender);
				AddProperty(Properties, "EMAIL", this.EMail);

				if (this.BirthDate.HasValue)
				{
					AddProperty(Properties, "BDAY", this.BirthDate.Value.Day.ToString());
					AddProperty(Properties, "BMONTH", this.BirthDate.Value.Month.ToString());
					AddProperty(Properties, "BYEAR", this.BirthDate.Value.Year.ToString());
				}

				AddProperty(Properties, "ORGNAME", this.OrgName);
				AddProperty(Properties, "ORGDEPT", this.OrgDepartment);
				AddProperty(Properties, "ORGROLE", this.OrgRole);
				AddProperty(Properties, "ORGNR", this.OrgNumber);
				AddProperty(Properties, "ORGADDR", this.OrgAddress);
				AddProperty(Properties, "ORGADDR2", this.OrgAddress2);
				AddProperty(Properties, "ORGZIP", this.OrgZip);
				AddProperty(Properties, "ORGAREA", this.OrgArea);
				AddProperty(Properties, "ORGCITY", this.OrgCity);
				AddProperty(Properties, "ORGREGION", this.OrgRegion);
				AddProperty(Properties, "ORGCOUNTRY", this.OrgCountry);

				AddProperty(Properties, "PREVIEW", this.PreviewId);
				AddProperty(Properties, "JID", this.contracts.Client.BareJID);

				LegalIdentity Identity = await this.contracts.ApplyAsync([.. Properties], Preview);

				if (Preview)
				{
					string s = Identity.Id;
					int i = s.IndexOf('@');
					if (i > 0)
						s = s[..i];

					this.PreviewId = s;
				}
				else
				{
					await this.IdentityUpdated(Identity);
					this.PreviewId = string.Empty;
				}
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

		private static void AddProperty(List<Property> Properties, string Name, string Value)
		{
			if (!string.IsNullOrEmpty(Value))
				Properties.Add(new Property(Name, Value));
		}

		#endregion

		#region Legal Identity Petitions

		private Task Contracts_PetitionForIdentityReceived(object Sender, LegalIdentityPetitionEventArgs e)
		{
			PersonalInformation PersonalInfo = e.RequestorIdentity.GetPersonalInformation();
			StringBuilder Question = new();

			Question.Append("A petition for your legal identity has been received for the following purpose: ");
			Question.Append(e.Purpose);
			Question.Append(" The petition was sent by");

			AppendPersonalInfo(Question, PersonalInfo);

			Append(Question, e.RequestorBareJid, ", from ", string.Empty);
			Question.Append(". Do you want to return your identity information?");

			return AnswerPetition(Question.ToString(), (Accept) => this.contracts.PetitionIdentityResponseAsync(
				e.RequestedIdentityId, e.PetitionId, e.RequestorBareJid, Accept));
		}

		private static void Append(StringBuilder Question, string Value, string PrefixIfNotEmpty, string SuffixIfNotEmpty)
		{
			if (!string.IsNullOrEmpty(Value))
			{
				Question.Append(PrefixIfNotEmpty);
				Question.Append(Value);
				Question.Append(SuffixIfNotEmpty);
			}
		}

		#endregion

		#region Create Contracts

		/// <summary>
		/// Template References
		/// </summary>
		public TemplateReferenceModel[] Templates
		{
			get => this.templates.Value;
			set => this.templates.Value = value;
		}

		/// <summary>
		/// Contract Template Name
		/// </summary>
		public string ContractTemplateName
		{
			get => this.contractTemplateName.Value;
			set
			{
				this.contractTemplateName.Value = value;
				this.existingContractId.Value = string.Empty;

				_ = this.LoadTemplate(value, null);
			}
		}

		/// <summary>
		/// Existing Contract References
		/// </summary>
		public ContractReferenceModel[] ExistingContracts
		{
			get => this.existingContracts.Value;
			set => this.existingContracts.Value = value;
		}

		/// <summary>
		/// Existing Contract Id
		/// </summary>
		public string ExistingContractId
		{
			get => this.existingContractId.Value;
			set
			{
				this.existingContractId.Value = value;
				this.contractTemplateName.Value = string.Empty;

				_ = this.LoadContract(value, false, null);
			}
		}

		/// <summary>
		/// Selects the template to use.
		/// </summary>
		/// <param name="Name">Name of contract template to select.</param>
		/// <param name="PresetValues">Optional preset values. Can be null.</param>
		public async Task SetContractTemplateName(string Name, Dictionary<CaseInsensitiveString, object> PresetValues)
		{
			this.contractTemplateName.Value = Name;
			this.existingContractId.Value = string.Empty;

			await this.LoadTemplate(Name, PresetValues);
		}

		/// <summary>
		/// Template selected as basis for new contracts
		/// </summary>
		public Contract Template
		{
			get => this.template.Value;
			set => this.template.Value = value;
		}

		/// <summary>
		/// If the currently loaded contract is a template.
		/// </summary>
		public bool IsTemplate
		{
			get => this.isTemplate.Value;
			set => this.isTemplate.Value = value;
		}

		/// <summary>
		/// If the currently loaded contract is a contract.
		/// </summary>
		public bool IsContract
		{
			get => this.isContract.Value;
			set => this.isContract.Value = value;
		}

		/// <summary>
		/// A contract template has been added.
		/// </summary>
		/// <param name="TemplateName">Template name</param>
		/// <param name="Contract">Contract</param>
		public void ContractTemplateAdded(string TemplateName, Contract Contract)
		{
			SortedDictionary<string, TemplateReferenceModel> Templates = [];
			string Selected = this.ContractTemplateName;

			foreach (TemplateReferenceModel Ref in this.Templates)
			{
				if (Ref.TemplateName != TemplateName)
					Templates[Ref.TemplateName] = Ref;
				else if (Ref.ContractId == Contract.ContractId)
					return;     // Already in the list.
			}

			Templates[TemplateName] = new TemplateReferenceModel(TemplateName, Contract.ContractId);

			this.Templates = Templates.ToValueArray();
			this.contractTemplateName.Value = Selected;     // The selection is lost, if the reference selected was replaced.
		}

		/// <summary>
		/// A contract has been added.
		/// </summary>
		/// <param name="Name">Contract name</param>
		/// <param name="Contract">Contract</param>
		public void ContractAdded(string Name, Contract Contract)
		{
			SortedDictionary<string, ContractReferenceModel> ExistingContracts = new(new ReverseOrder<string>());
			string Selected = this.ExistingContractId;

			foreach (ContractReferenceModel Ref in this.ExistingContracts)
			{
				if (Ref.ContractId != Contract.ContractId)
					ExistingContracts[Ref.ContractName] = Ref;
				else if (Ref.ContractName == Name)
					return;     // Already in the list.
			}

			ExistingContracts[Name] = new ContractReferenceModel(Name, Contract.ContractId);

			this.ExistingContracts = ExistingContracts.ToValueArray();
			this.existingContractId.Value = Selected;     // The selection is lost, if the reference selected was replaced.
		}

		private async Task LoadTemplate(string TemplateName, Dictionary<CaseInsensitiveString, object> PresetValues)
		{
			if (string.IsNullOrEmpty(TemplateName))
				return;

			try
			{
				string ContractId = await RuntimeSettings.GetAsync("Contract.Template." + TemplateName, string.Empty);

				await this.LoadContract(ContractId, true, PresetValues);
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
				MainWindow.ErrorBox(ex.Message);
			}
		}

		/// <summary>
		/// Loads and shows a contract or a template. Must be called from the main UI thread.
		/// </summary>
		/// <param name="ContractId">ID of contract</param>
		/// <param name="IsTemplate">If the contract is to be used as a template for new contracts.</param>
		/// <param name="PresetValues">Optional preset values. Can be null.</param>
		private async Task LoadContract(string ContractId, bool IsTemplate, Dictionary<CaseInsensitiveString, object> PresetValues)
		{
			if (string.IsNullOrEmpty(ContractId))
				return;

			int Nr = ++this.loadNr;

			try
			{
				MainWindow.MouseHourglass();

				Contract Contract = await this.contracts.GetContractAsync(ContractId);

				if (Nr != this.loadNr)
					return;     // Another contract has been selected.

				ContractsTab Tab = MainWindow.currentInstance.ContractsTab;
				ContractModel Model = await ContractModel.CreateAsync(this.contracts, Contract, MainWindow.DesignModel, Tab.MachineReadableXmlEditor);

				if (Nr != this.loadNr)
					return;

				this.Template = Contract;
				this.IsTemplate = IsTemplate;
				this.IsContract = !IsTemplate;

				if (this.currentContract is not null)
					await this.currentContract.Stop();

				this.currentContract = Model;

				await Model.Start();
				await Model.PopulateParameters(Tab.LanguageOptions, Tab.CreateParameters, Tab.TemplateCommands, PresetValues);

				if (Nr == this.loadNr)
					await Model.PopulateContract(Tab.ContractToCreate, Tab.ContractToCreateHumanReadable);
			}
			catch (Exception ex)
			{
				if (Nr == this.loadNr &&
					await MainWindow.MessageBox("Unable to load " + (IsTemplate ? "template" : "contract") +
					". Do you want to remove it?\r\n\r\nError returned: " + ex.Message, "Error",
					MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
				{
					await this.RemoveContract(ContractId);
				}
			}
			finally
			{
				if (Nr == this.loadNr)
					MainWindow.MouseDefault();
			}
		}

		#endregion
	}
}
