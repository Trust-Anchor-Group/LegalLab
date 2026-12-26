using LegalLab.Dialogs.Parameters;
using LegalLab.Extensions;
using LegalLab.Models.Design;
using LegalLab.Models.Items;
using LegalLab.Models.Legal;
using LegalLab.Models.Tokens.Reports;
using LegalLab.Tabs;
using NeuroFeatures;
using NeuroFeatures.NoteCommands;
using NeuroFeatures.Tags;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Xml;
using Waher.Content.Markdown;
using Waher.Content.Markdown.Wpf;
using Waher.Events;
using Waher.Networking.XMPP.Contracts;
using Waher.Script;
using Waher.Script.Model;

namespace LegalLab.Models.Tokens
{
	/// <summary>
	/// Token model.
	/// </summary>
	public class TokenModel : SelectableItem
	{
		private const int maxGlyphWidth = 64;       // Pixels

		private readonly DesignModel designModel;
		private readonly TokensModel tokensModel;
		private readonly NeuroFeaturesClient client;
		private readonly Token token;
		private readonly string language;
		private NoteCommand[] noteCommands = null;
		private KeyValuePair<NoteCommand, int>[] visibleNoteCommands = [];
		private ObservableCollection<TokenDetail> details = null;
		private BitmapImage glyph = null;
		private bool glyphDecoded = false;
		private string currentState = null;
		private Variables currentVariables = null;
		private int noteCommandsNr = 0;

		private readonly Command viewPresentReport;
		private readonly Command viewHistoryReport;
		private readonly Command viewStateDiagramReport;
		private readonly Command viewProfilingReport;
		private readonly Command viewEmbeddedLayout;
		private readonly ParametrizedCommand executeNoteCommand;

		/// <summary>
		/// Token model.
		/// </summary>
		/// <param name="TokensModel">Model of the tokens of the account.</param>
		/// <param name="Client">Client</param>
		/// <param name="Token">Neuro-Feature token</param>
		/// <param name="Language">Language</param>
		/// <param name="DesignModel">Reference to the design model.</param>
		public TokenModel(TokensModel TokensModel, NeuroFeaturesClient Client, Token Token, string Language, DesignModel DesignModel)
		{
			this.designModel = DesignModel;
			this.tokensModel = TokensModel;
			this.client = Client;
			this.token = Token;
			this.language = Language;

			this.viewPresentReport = new Command(this.CanExecuteViewStateMachineReport, this.ExecuteViewPresentReport);
			this.viewHistoryReport = new Command(this.CanExecuteViewStateMachineReport, this.ExecuteViewHistoryReport);
			this.viewStateDiagramReport = new Command(this.CanExecuteViewStateMachineReport, this.ExecuteViewStateDiagramReport);
			this.viewProfilingReport = new Command(this.CanExecuteViewStateMachineReport, this.ExecuteViewProfilingReport);
			this.viewEmbeddedLayout = new Command(this.CanExecuteViewEmbeddedLayout, this.ExecuteViewEmbeddedLayout);
			this.executeNoteCommand = new ParametrizedCommand(this.CanExecuteNoteCommand, this.ExecuteNoteCommand);
		}

		/// <summary>
		/// Updates commands, when the connection has changed.
		/// </summary>
		internal void UpdateCommands()
		{
			this.viewPresentReport.RaiseCanExecuteChanged();
			this.viewHistoryReport.RaiseCanExecuteChanged();
			this.viewStateDiagramReport.RaiseCanExecuteChanged();
			this.viewProfilingReport.RaiseCanExecuteChanged();
			this.viewEmbeddedLayout.RaiseCanExecuteChanged();
			this.executeNoteCommand.RaiseCanExecuteChanged();
		}

		/// <summary>
		/// Referenced token.
		/// </summary>
		public Token Token => this.token;

		/// <summary>
		/// Available note commands. They are loaded when the token is selected.
		/// </summary>
		public NoteCommand[] NoteCommands => this.noteCommands;

		/// <summary>
		/// Note commands available to the owner in the current context, together with their indices.
		/// </summary>
		public KeyValuePair<NoteCommand, int>[] VisibleNoteCommands => this.visibleNoteCommands;

		/// <summary>
		/// Command for showing the present report.
		/// </summary>
		public Command ViewPresentReport => this.viewPresentReport;

		/// <summary>
		/// Command for showing the history report.
		/// </summary>
		public Command ViewHistoryReport => this.viewHistoryReport;

		/// <summary>
		/// Command for showing the state diagram.
		/// </summary>
		public Command ViewStateDiagramReport => this.viewStateDiagramReport;

		/// <summary>
		/// Command for showing the profiling report.
		/// </summary>
		public Command ViewProfilingReport => this.viewProfilingReport;

		/// <summary>
		/// Command for showing the embedded layout.
		/// </summary>
		public Command ViewEmbeddedLayout => this.viewEmbeddedLayout;

		/// <summary>
		/// Command for executing a note command.
		/// </summary>
		public ParametrizedCommand NoteCommand => this.executeNoteCommand;

		/// <summary>
		/// Token details. They are created when they are shown, as most tokens are only shown in the list of tokens.
		/// </summary>
		public ObservableCollection<TokenDetail> Details => this.details ??= this.CreateDetails();

		private ObservableCollection<TokenDetail> CreateDetails()
		{
			ObservableCollection<TokenDetail> Details =
			[
				new TokenDetail("Token ID", this.token.TokenId, false),
				new TokenDetail("Token ID Method", this.token.TokenIdMethod, false),
				new TokenDetail("Short ID", this.token.ShortId, false),
				new TokenDetail("Ordinal", this.token.Ordinal, false),
				new TokenDetail("Batch Size", this.token.BatchSize, false),
				new TokenDetail("Created", this.token.Created, false),
				new TokenDetail("Updated", this.token.Updated, false),
				new TokenDetail("Value", this.token.Value, false),
				new TokenDetail("Currency", this.token.Currency, false),
				new TokenDetail("Expires", this.token.Expires, false),
				new TokenDetail("Archiving time (Required)", this.token.ArchiveRequired, false),
				new TokenDetail("Archiving time (Optional)", this.token.ArchiveOptional, false),
				new TokenDetail("Signature Timestamp", this.token.SignatureTimestamp, false),
				new TokenDetail("Signature", ToBase64(this.token.Signature), false),
				new TokenDetail("Definition Schema Digest", ToBase64(this.token.DefinitionSchemaDigest), false),
				new TokenDetail("Definition Schema Hash Function", this.token.DefinitionSchemaHashFunction, false),
				new TokenDetail("Creator Can Destroy", this.token.CreatorCanDestroy, false),
				new TokenDetail("Owner Can Destroy Batch", this.token.OwnerCanDestroyBatch, false),
				new TokenDetail("Owner Can Destroy Individual", this.token.OwnerCanDestroyIndividual, false),
				new TokenDetail("Certifier Can Destroy", this.token.CertifierCanDestroy, false),
				new TokenDetail("Friendly Name", this.token.FriendlyName, false),
				new TokenDetail("Category", this.token.Category, false)
			];

			if (!string.IsNullOrEmpty(this.token.Description))
				_ = this.RenderDescription(Details, Details.Count);

			Details.Add(new TokenDetail("Description", this.token.Description, false));
			Details.Add(new TokenDetail("Glyph", ToBase64(this.token.Glyph), false));
			Details.Add(new TokenDetail("Glyph Content Type", this.token.GlyphContentType, false));
			Details.Add(new TokenDetail("Glyph Width", this.token.GlyphWidth, false));
			Details.Add(new TokenDetail("Glyph Height", this.token.GlyphHeight, false));
			Details.Add(new TokenDetail("Visibility", this.token.Visibility, false));
			Details.Add(new TokenDetail("Creator", this.token.Creator, false));
			Details.Add(new TokenDetail("CreatorJid", this.token.CreatorJid, false));
			Details.Add(new TokenDetail("Owner", this.token.Owner, false));
			Details.Add(new TokenDetail("OwnerJid", this.token.OwnerJid, false));
			Details.Add(new TokenDetail("TrustProvider", this.token.TrustProvider, false));
			Details.Add(new TokenDetail("TrustProviderJid", this.token.TrustProviderJid, false));
			Details.Add(new TokenDetail("Reference", this.token.Reference, false));
			Details.Add(new TokenDetail("Definition", this.token.Definition, false));
			Details.Add(new TokenDetail("DefinitionLocalName", string.IsNullOrEmpty(this.token.Definition) ? null :
				this.token.DefinitionParsed?.DocumentElement?.LocalName, false));
			Details.Add(new TokenDetail("DefinitionNamespace", this.token.DefinitionNamespace, false));
			Details.Add(new TokenDetail("CreationContract", this.token.CreationContract, false));
			Details.Add(new TokenDetail("CreationContractTemplate", this.token.CreationContractTemplate, false));
			Details.Add(new TokenDetail("OwnershipContract", this.token.OwnershipContract, false));

			AddDetails(Details, "Witness", this.token.Witness);
			AddDetails(Details, "CertifierJid", this.token.CertifierJids);
			AddDetails(Details, "Certifier", this.token.Certifier);
			AddDetails(Details, "Valuator", this.token.Valuator);
			AddDetails(Details, "Assessor", this.token.Assessor);

			if (this.token.Tags is not null)
			{
				foreach (TokenTag Tag in this.token.Tags)
					Details.Add(new TokenDetail(Tag.Name, Tag.Value, false));
			}

			if (this.token.HasStateMachine)
			{
				Details.Add(new TokenDetail("State-Machine Present State", CreateButton("Present State...", this.viewPresentReport, null), false));
				Details.Add(new TokenDetail("State-Machine History", CreateButton("History...", this.viewHistoryReport, null), false));
				Details.Add(new TokenDetail("State-Machine State Diagram", CreateButton("State Diagram...", this.viewStateDiagramReport, null), false));
				Details.Add(new TokenDetail("State-Machine Profiling", CreateButton("Profiling...", this.viewProfilingReport, null), false));
			}

			if (this.HasEmbeddedLayout)
				Details.Add(new TokenDetail("Embedded Layout", CreateButton("Layout...", this.viewEmbeddedLayout, null), false));

			this.AddNoteCommands(Details);

			return Details;
		}

		private static string ToBase64(byte[] Data)
		{
			return Data is null ? null : Convert.ToBase64String(Data);
		}

		private static void AddDetails(ObservableCollection<TokenDetail> Details, string Name, string[] Values)
		{
			if (Values is not null)
			{
				foreach (string Value in Values)
					Details.Add(new TokenDetail(Name, Value, false));
			}
		}

		private static Button CreateButton(string Text, ICommand Command, object Parameter)
		{
			return new Button()
			{
				Command = Command,
				CommandParameter = Parameter,
				Content = Text,
				Margin = new Thickness(10, 2, 10, 2),
				MinWidth = 150
			};
		}

		/// <summary>
		/// Renders the description of the token. The Markdown is shown until it has been rendered.
		/// </summary>
		/// <param name="Details">Token details.</param>
		/// <param name="Index">Index of the description.</param>
		private async Task RenderDescription(ObservableCollection<TokenDetail> Details, int Index)
		{
			try
			{
				string Xaml = await Task.Run(async () =>
				{
					MarkdownDocument Doc = await MarkdownDocument.CreateAsync(this.token.Description);
					return await Doc.GenerateXAML();
				});

				Details[Index] = new TokenDetail("Description", Xaml.ParseSimple(), false);
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Updates visible note commands, based on the current context. Has to be called from the GUI thread.
		/// </summary>
		/// <returns>If the visible note commands have changed.</returns>
		public async Task<bool> UpdateNoteCommands()
		{
			if (!this.token.HasStateMachine)
				return false;

			int Nr = ++this.noteCommandsNr;

			KeyValuePair<NoteCommand, int>[] Commands = await Task.Run(() => this.GetContextSpecificNoteCommands(true));

			// If the context has changed since, the commands are being evaluated again.

			if (Nr != this.noteCommandsNr || Commands.SequenceEqual(this.visibleNoteCommands))
				return false;

			this.visibleNoteCommands = Commands;

			if (this.details is not null)
			{
				for (int i = this.details.Count - 1; i >= 0 && this.details[i].NoteCommand; i--)
					this.details.RemoveAt(i);

				this.AddNoteCommands(this.details);
			}

			return true;
		}

		/// <summary>
		/// Gets the note commands available in the current context.
		/// </summary>
		/// <param name="IsOwner">If the commands are to be used by the owner of the token.</param>
		/// <returns>Available note commands, together with their indices.</returns>
		public async Task<KeyValuePair<NoteCommand, int>[]> GetContextSpecificNoteCommands(bool IsOwner)
		{
			this.noteCommands ??= await this.token.GetNoteCommands();

			Variables v = new()
			{
				["State"] = this.currentState,
				["<State>"] = this.currentState
			};
			int i, c = this.noteCommands?.Length ?? 0;
			List<KeyValuePair<NoteCommand, int>> Result = [];

			this.currentVariables?.CopyTo(v);

			for (i = 0; i < c; i++)
			{
				NoteCommand NoteCommand = this.noteCommands[i];

				if (IsOwner)
				{
					if (!NoteCommand.OwnerNote)
						continue;
				}
				else
				{
					if (!NoteCommand.ExternalNote)
						continue;
				}

				if (NoteCommand.HasNoteContextScript)
				{
					try
					{
						Waher.Script.Expression Exp = NoteCommand.ParsedNoteContextScript;

						if (!Exp.CheckExpressionSafe(out ScriptNode Prohibited))
							throw new Exception("Command hidden. Unsafe portion of script: " + Prohibited.SubExpression);

						object Obj = await Exp.EvaluateAsync(v);
						if (Obj is not bool b || !b)
							continue;
					}
					catch (Exception ex)
					{
						Log.Exception(ex);
						continue;
					}
				}

				Result.Add(new KeyValuePair<NoteCommand, int>(NoteCommand, i));
			}

			return [.. Result];
		}

		private void AddNoteCommands(ObservableCollection<TokenDetail> Details)
		{
			foreach (KeyValuePair<NoteCommand, int> P in this.visibleNoteCommands)
			{
				Details.Add(new TokenDetail(P.Key.ToolTip?.Find(this.language),
					CreateButton(P.Key.Title?.Find(this.language), this.executeNoteCommand, P.Value), true));
			}
		}

		/// <summary>
		/// Token glyph. It is decoded when it is shown, and can be decoded by another thread than the GUI thread.
		/// </summary>
		public BitmapImage Glyph
		{
			get
			{
				if (!this.glyphDecoded)
				{
					byte[] Encoded = this.token.Glyph;

					if (Encoded is not null && Encoded.Length > 0)
					{
						try
						{
							this.glyph = Encoded.ToBitmapImage(this.token.GlyphWidth > maxGlyphWidth ? maxGlyphWidth : 0);
						}
						catch (Exception ex)
						{
							Log.Warning("Unable to show glyph of token: " + ex.Message, this.token.TokenId);
						}
					}

					this.glyphDecoded = true;
				}

				return this.glyph;
			}
		}

		/// <summary>
		/// Friendly Name of token
		/// </summary>
		public string FriendlyName => this.token.FriendlyName;

		/// <summary>
		/// Category of token
		/// </summary>
		public string Category => this.token.Category;

		/// <summary>
		/// Description of token
		/// </summary>
		public string Description => this.token.Description;

		/// <summary>
		/// ID of token
		/// </summary>
		public string TokenId => this.token.TokenId;

		/// <summary>
		/// When token expires
		/// </summary>
		public DateTime Expires => this.token.Expires;

		/// <summary>
		/// Current value of token
		/// </summary>
		public decimal Value => this.token.Value;

		/// <summary>
		/// Currency
		/// </summary>
		public string Currency => this.token.Currency;

		/// <summary>
		/// When Token was last updated (or created)
		/// </summary>
		public DateTime Updated => this.token.Updated;

		/// <summary>
		/// Creator of token
		/// </summary>
		public string Creator => this.token.Creator;

		/// <summary>
		/// Visibility of token
		/// </summary>
		public ContractVisibility Visibility => this.token.Visibility;

		/// <summary>
		/// If the token has an embedded layout.
		/// </summary>
		public bool HasEmbeddedLayout => !string.IsNullOrEmpty(this.token.Definition) && this.token.HasEmbeddedLayout;

		private bool CanExecuteViewStateMachineReport()
		{
			return this.token.HasStateMachine && this.tokensModel.IsConnected;
		}

		private async Task ExecuteViewPresentReport()
		{
			if (!string.IsNullOrEmpty(this.TokenId))
				await AddReport(new TokenPresentReport(this.client, this.TokenId));
		}

		private async Task ExecuteViewHistoryReport()
		{
			if (!string.IsNullOrEmpty(this.TokenId))
				await AddReport(new TokenHistoryReport(this.client, this.TokenId));
		}

		private async Task ExecuteViewStateDiagramReport()
		{
			if (!string.IsNullOrEmpty(this.TokenId))
				await AddReport(new TokenStateDiagramReport(this.client, this.TokenId));
		}

		private async Task ExecuteViewProfilingReport()
		{
			if (!string.IsNullOrEmpty(this.TokenId))
				await AddReport(new TokenProfilingReport(this.client, this.TokenId));
		}

		private static async Task AddReport(TokenReport Report)
		{
			MainWindow.MouseHourglass();
			try
			{
				ReportTab ReportTab = new(Report);
				string Title = await Report.GetTitle();

				await Report.GenerateReport(ReportTab);

				TabItem Tab = MainWindow.NewTab(Title);
				Tab.Content = ReportTab;

				MainWindow.currentInstance.TabControl.Items.Add(Tab);
				MainWindow.currentInstance.TabControl.SelectedItem = Tab;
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

		private bool CanExecuteViewEmbeddedLayout()
		{
			return this.HasEmbeddedLayout && this.tokensModel.IsConnected;
		}

		private async Task ExecuteViewEmbeddedLayout()
		{
			if (this.token is not null)
				await AddReport(new TokenEmbeddedLayout(this.client, this.token));
		}

		private bool CanExecuteNoteCommand(object Parameter)
		{
			return
				this.token.HasStateMachine &&
				this.tokensModel.IsConnected &&
				this.noteCommands is not null &&
				(Parameter is null ||
				(Parameter is int i &&
				i >= 0 &&
				i < this.noteCommands.Length));
		}

		private async void ExecuteNoteCommand(object Parameter)
		{
			try
			{
				if (this.token.HasStateMachine &&
					this.noteCommands is not null &&
					Parameter is int i &&
					i >= 0 &&
					i < this.noteCommands.Length)
				{
					NoteCommand Command = this.noteCommands[i];
					Variables NoteParameters;
					string Msg;

					try
					{
						if (Command.HasParameters)
						{
							ContractParametersModel Model = new(Command.Parameters, null, this.language, this.designModel);
							ParametersDialog Dialog = new(Command.Title.Find(this.language), Model)
							{
								Owner = MainWindow.DialogOwner
							};

							await Model.Start();
							Control First = await Model.PopulateParameters(null, Dialog.ParametersPanel, null, null);

							if (First is not null)
							{
								First.Focus();

								bool? Result = Dialog.ShowDialog();
								if (!Result.HasValue || !Result.Value)
									return;

								NoteParameters = await Model.ValidateParameters()
									?? throw new Exception("Invalid parameters.");
							}
							else
								NoteParameters = [];
						}
						else
							NoteParameters = [];

						Msg = Command.Confirmation?.Find(this.language);
						if (!string.IsNullOrEmpty(Msg))
						{
							MessageBoxResult Confirmation = await MainWindow.MessageBox(Msg, "Confirmation",
								MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

							if (Confirmation != MessageBoxResult.Yes)
								return;
						}

						Waher.Script.Expression Exp = Command.ParsedNoteGenerationScript
							?? (string.IsNullOrEmpty(Command.NoteGenerationScript) ?
							throw new Exception("Missing note script.")
							: new Waher.Script.Expression(Command.NoteGenerationScript));

						if (!Exp.CheckExpressionSafe(out ScriptNode Prohibited))
							throw new Exception("Command blocked. Unsafe portion of script: " + Prohibited.SubExpression);

						Task _ = Task.Run(async () =>
						{
							try
							{
								object Obj = await Exp.EvaluateAsync(NoteParameters);

								if (Obj is string s)
									await this.client.AddTextNoteAsync(this.TokenId, s, Command.Personal);
								else if (Obj is XmlDocument Xml)
									await this.client.AddXmlNoteAsync(this.TokenId, Xml.DocumentElement.OuterXml, Command.Personal);
								else if (Obj is XmlElement E)
									await this.client.AddXmlNoteAsync(this.TokenId, E.OuterXml, Command.Personal);
								else if (Obj is null)
									throw new Exception("Note command returned null.");
								else
									throw new Exception("Command generated note of uncompatible type: " + Obj.GetType().FullName);

								this.NoteAdded.Raise(this, EventArgs.Empty);

								Msg = Command.Success?.Find(this.language);
								if (!string.IsNullOrEmpty(Msg))
									await MainWindow.MessageBox(Msg, "Success", MessageBoxButton.OK, MessageBoxImage.Information);
							}
							catch (Exception ex)
							{
								Msg = Command.Failure?.Find(this.language);
								MainWindow.ErrorBox(string.IsNullOrEmpty(Msg) ? ex.Message : Msg);
							}
						});
					}
					catch (Exception ex)
					{
						Msg = Command.Failure?.Find(this.language);
						MainWindow.ErrorBox(string.IsNullOrEmpty(Msg) ? ex.Message : Msg);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Event raised when a note has been added. It is not raised by the GUI thread.
		/// </summary>
		public event EventHandler NoteAdded;

		/// <summary>
		/// Gets called when a new state has been reported.
		/// </summary>
		/// <param name="NewState">New state.</param>
		public void StateUpdated(string NewState)
		{
			this.currentState = NewState;
		}

		/// <summary>
		/// Gets called when the variables of a state-machine has been reported.
		/// </summary>
		/// <param name="NewVariables">New set of variables.</param>
		public void VariablesUpdated(Variables NewVariables)
		{
			this.currentVariables = NewVariables;
		}

		/// <summary>
		/// Current state of state-machine (if known).
		/// </summary>
		public string CurrentState => this.currentState;

		/// <summary>
		/// Current variables of state-machine (if known).
		/// </summary>
		public Variables CurrentVariables => this.currentVariables;
	}
}
