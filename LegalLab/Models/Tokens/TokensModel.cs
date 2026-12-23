using LegalLab.Dialogs.AddXmlNote;
using LegalLab.Extensions;
using LegalLab.Models.Network;
using LegalLab.Models.Tokens.Events;
using LegalLab.Models.Tokens.Reports;
using LegalLab.Tabs;
using NeuroFeatures;
using NeuroFeatures.EventArguments;
using NeuroFeatures.Events;
using NeuroFeatures.NoteCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;
using Waher.Content.Xml;
using Waher.Events;
using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Contracts;
using Waher.Runtime.Inventory;

namespace LegalLab.Models.Tokens
{
	/// <summary>
	/// Tokens Model
	/// </summary>
	[Singleton]
	public class TokensModel : ComponentModel
	{
		private readonly ObservableCollection<TokenModel> tokens = [];      // Only used by the GUI thread.

		private readonly NeuroFeaturesClient neuroFeaturesClient;

		private TokenModel selectedItem = null;
		private TokenEventDetail[] events = null;
		private TokenTotal[] totals = [];
		private Control[] tokenMenuItems = null;

		private readonly Command addTextNote;
		private readonly Command addXmlNote;

		/// <summary>
		/// Tokens Model
		/// </summary>
		/// <param name="Client">XMPP Client</param>
		/// <param name="Contracts">Contracts Client</param>
		/// <param name="ComponentJid">Component JID</param>
		public TokensModel(XmppClient Client, ContractsClient Contracts, string ComponentJid)
			: base(Client)
		{
			this.neuroFeaturesClient = new NeuroFeaturesClient(Client, Contracts, ComponentJid);

			this.neuroFeaturesClient.TokenAdded += this.NeuroFeaturesClient_TokenAdded;
			this.neuroFeaturesClient.TokenRemoved += this.NeuroFeaturesClient_TokenRemoved;

			this.neuroFeaturesClient.StateUpdated += this.NeuroFeaturesClient_StateUpdated;
			this.neuroFeaturesClient.VariablesUpdated += this.NeuroFeaturesClient_VariablesUpdated;

			this.addTextNote = new Command(this.CanExecuteAddNote, this.ExecuteAddTextNote);
			this.addXmlNote = new Command(this.CanExecuteAddNote, this.ExecuteAddXmlNote);
		}

		private async Task NeuroFeaturesClient_TokenAdded(object Sender, TokenEventArgs e)
		{
			await MainWindow.UpdateGui(() =>
			{
				this.RemoveToken(e.Token.TokenId);      // If the token was known already, it has been updated.
				this.tokens.Insert(0, this.CreateModel(e.Token));

				return Task.CompletedTask;
			});

			await this.LoadTotals();
		}

		private async Task NeuroFeaturesClient_TokenRemoved(object Sender, TokenEventArgs e)
		{
			await MainWindow.UpdateGui(() =>
			{
				this.RemoveToken(e.Token.TokenId);
				return Task.CompletedTask;
			});

			await this.LoadTotals();
		}

		private TokenModel CreateModel(Token Token)
		{
			TokenModel Result = new(this, this.neuroFeaturesClient, Token, "en", MainWindow.DesignModel);

			Result.Selected += this.Token_Selected;
			Result.Deselected += this.Token_Deselected;
			Result.NoteAdded += this.Token_NoteAdded;

			return Result;
		}

		private TokenModel FindToken(string TokenId)
		{
			foreach (TokenModel Token in this.tokens)
			{
				if (Token.TokenId == TokenId)
					return Token;
			}

			return null;
		}

		private void RemoveToken(string TokenId)
		{
			TokenModel Token = this.FindToken(TokenId);

			if (Token is not null)
			{
				Token.IsSelected = false;
				this.tokens.Remove(Token);
			}
		}

		private void Token_NoteAdded(object sender, EventArgs e)
		{
			MainWindow.UpdateGui(() =>
			{
				if (this.selectedItem == sender)
					_ = this.LoadEvents();

				return Task.CompletedTask;
			});
		}

		private void Token_Deselected(object sender, EventArgs e)
		{
			if (this.selectedItem == sender)
			{
				this.selectedItem = null;
				this.RaisePropertyChanged(nameof(this.SelectedItem));

				this.events = null;
				this.RaisePropertyChanged(nameof(this.Events));

				this.tokenMenuItems = null;
				this.RaisePropertyChanged(nameof(this.TokenMenuItems));
			}
		}

		private async void Token_Selected(object sender, EventArgs e)
		{
			try
			{
				TokenModel Token = (TokenModel)sender;

				this.selectedItem = Token;
				this.RaisePropertyChanged(nameof(this.SelectedItem));

				this.events = [];
				this.RaisePropertyChanged(nameof(this.Events));

				// The menu is available at once. Note commands are updated when the state of the token is known.

				this.PrepareTokenMenuItems();
				_ = this.LoadEvents();

				await this.UpdateNoteCommands(Token);

				if (Token.Token.HasStateMachine && (Token.CurrentState is null || Token.CurrentVariables is null))
				{
					CurrentStateEventArgs e2 = await this.neuroFeaturesClient.GetCurrentStateAsync(Token.TokenId);

					Token.StateUpdated(e2.CurrentState);
					Token.VariablesUpdated(e2.Variables);

					await this.UpdateNoteCommands(Token);
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		private async Task UpdateNoteCommands(TokenModel Token)
		{
			try
			{
				if (await Token.UpdateNoteCommands() && Token == this.selectedItem)
					this.PrepareTokenMenuItems();
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Loads the events of the selected token. Has to be called from the GUI thread.
		/// </summary>
		private async Task LoadEvents()
		{
			TokenModel Token = this.selectedItem;

			if (Token is null)
				return;

			try
			{
				TokenEvent[] Events = await this.neuroFeaturesClient.GetEventsAsync(Token.TokenId, 0, 100);

				if (Token == this.selectedItem)     // Another token might have been selected in the meantime.
				{
					List<TokenEventDetail> Details = [];

					foreach (TokenEvent Event in Events)
					{
						TokenEventDetail Detail = TokenEventDetail.Create(Event);
						if (Detail is not null)
							Details.Add(Detail);
					}

					this.events = [.. Details];
					this.RaisePropertyChanged(nameof(this.Events));
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		private void PrepareTokenMenuItems()
		{
			List<Control> Items = [];
			TokenModel Model = this.selectedItem;

			if (Model is not null)
			{
				Items.Add(new MenuItem()
				{
					Header = "Add Text Note...",
					Command = this.addTextNote
				});

				Items.Add(new MenuItem()
				{
					Header = "Add XML Note...",
					Command = this.addXmlNote
				});

				if (Model.Token.HasStateMachine)
				{
					Items.Add(new Separator());

					Items.Add(new MenuItem()
					{
						Header = "Present State...",
						Command = Model.ViewPresentReport
					});

					Items.Add(new MenuItem()
					{
						Header = "History...",
						Command = Model.ViewHistoryReport
					});

					Items.Add(new MenuItem()
					{
						Header = "State Diagram...",
						Command = Model.ViewStateDiagramReport
					});

					Items.Add(new MenuItem()
					{
						Header = "Profiling...",
						Command = Model.ViewProfilingReport
					});
				}

				if (Model.HasEmbeddedLayout)
				{
					Items.Add(new Separator());

					Items.Add(new MenuItem()
					{
						Header = "Layout...",
						Command = Model.ViewEmbeddedLayout
					});
				}

				if (Model.VisibleNoteCommands.Length > 0)
				{
					Items.Add(new Separator());

					foreach (KeyValuePair<NoteCommand, int> P in Model.VisibleNoteCommands)
					{
						NoteCommand Command = P.Key;
						int i = P.Value;

						Items.Add(new MenuItem()
						{
							Header = Command.Title?.Find("en"),
							ToolTip = Command.ToolTip?.Find("en"),
							Command = Model.NoteCommand,
							CommandParameter = i
						});
					}
				}
			}

			this.tokenMenuItems = [.. Items];
			this.RaisePropertyChanged(nameof(this.TokenMenuItems));
		}

		/// <inheritdoc/>
		public override void Dispose()
		{
			base.Dispose();
			this.neuroFeaturesClient.Dispose();
		}

		/// <inheritdoc/>
		protected override void UpdateCommands()
		{
			this.addTextNote.RaiseCanExecuteChanged();
			this.addXmlNote.RaiseCanExecuteChanged();
			this.selectedItem?.UpdateCommands();
		}

		/// <summary>
		/// Neuro-Features client
		/// </summary>
		public NeuroFeaturesClient NeuroFeaturesClient => this.neuroFeaturesClient;

		/// <summary>
		/// Tokens of the account.
		/// </summary>
		public ObservableCollection<TokenModel> Tokens => this.tokens;

		/// <summary>
		/// Selected item
		/// </summary>
		public TokenModel SelectedItem
		{
			get => this.selectedItem;
			set => this.selectedItem = value;
		}

		/// <summary>
		/// Events of selected item.
		/// </summary>
		public TokenEventDetail[] Events => this.events;

		/// <summary>
		/// Context-menu items for selected token.
		/// </summary>
		public Control[] TokenMenuItems => this.tokenMenuItems;

		/// <summary>
		/// Number of tokens, and total value of tokens, for each currency.
		/// </summary>
		public TokenTotal[] Totals => this.totals;

		private async Task LoadTotals()
		{
			try
			{
				TokenTotalsEventArgs e = await this.neuroFeaturesClient.GetTotalsAsync();
				if (e.Ok)
				{
					this.totals = e.Totals;
					this.RaisePropertyChanged(nameof(this.Totals));
				}
			}
			catch (Exception ex)
			{
				Log.Exception(ex);
			}
		}

		/// <summary>
		/// Command for adding a text note to a token.
		/// </summary>
		public ICommand AddTextNote => this.addTextNote;

		/// <summary>
		/// Command for adding an XML note to a token.
		/// </summary>
		public ICommand AddXmlNote => this.addXmlNote;

		private bool CanExecuteAddNote()
		{
			return this.selectedItem is not null && this.IsConnected;
		}

		private async Task ExecuteAddTextNote()
		{
			string s = MainWindow.PromptUser("Add Text Note", "Enter text note to add to token:");

			if (!string.IsNullOrEmpty(s))
			{
				if (this.selectedItem is null)
					MainWindow.ErrorBox("No token selected.");
				else
				{
					try
					{
						await this.neuroFeaturesClient.AddTextNoteAsync(this.selectedItem.TokenId, s);
						await this.LoadEvents();
					}
					catch (Exception ex)
					{
						MainWindow.ErrorBox(ex.Message);
					}
				}
			}
		}

		private async Task ExecuteAddXmlNote()
		{
			string s = string.Empty;

			do
			{
				AddXmlNoteDialog Dialog = new()
				{
					Owner = MainWindow.DialogOwner
				};
				AddXmlNoteModel Model = new(Dialog)
				{
					XmlInput = s
				};

				bool? Result = Dialog.ShowDialog();
				if (!Result.HasValue || !Result.Value)
					return;

				s = Model.XmlInput;
				if (string.IsNullOrEmpty(s))
					return;
			}
			while (!XML.IsValidXml(s));

			if (this.selectedItem is null)
				MainWindow.ErrorBox("No token selected.");
			else
			{
				try
				{
					await this.neuroFeaturesClient.AddXmlNoteAsync(this.selectedItem.TokenId, s);
					await this.LoadEvents();
				}
				catch (Exception ex)
				{
					MainWindow.ErrorBox(ex.Message);
				}
			}
		}

		/// <inheritdoc/>
		public override async Task Start()
		{
			await MainWindow.UpdateGui(() =>
			{
				MainWindow.currentInstance.TokensTab.DataContext = this;
				return Task.CompletedTask;
			});

			await this.LoadTotals();

			int Offset = 0;
			int c = 20;

			TokensEventArgs e = await this.neuroFeaturesClient.GetTokensAsync(Offset, c);
			while (e.Ok && e.Tokens.Length > 0)
			{
				Token[] Tokens = e.Tokens;

				await MainWindow.UpdateGui(() =>
				{
					foreach (Token Token in Tokens)
					{
						if (this.FindToken(Token.TokenId) is null)      // Tokens may be added while tokens are being loaded.
							this.tokens.Add(this.CreateModel(Token));
					}

					return Task.CompletedTask;
				});

				Offset += Tokens.Length;
				e = await this.neuroFeaturesClient.GetTokensAsync(Offset, c);
			}

			await base.Start();
		}

		private Task NeuroFeaturesClient_VariablesUpdated(object Sender, VariablesUpdatedEventArgs e)
		{
			return this.StateMachineUpdated(e.TokenId,
				(Token) => Token.VariablesUpdated(e.Variables),
				(Report) => Report.OnVariablesUpdated(Sender, e));
		}

		private Task NeuroFeaturesClient_StateUpdated(object Sender, NewStateEventArgs e)
		{
			return this.StateMachineUpdated(e.TokenId,
				(Token) => Token.StateUpdated(e.NewState),
				(Report) => Report.OnNewState(Sender, e));
		}

		private async Task StateMachineUpdated(string TokenId, Action<TokenModel> UpdateToken, Func<TokenReport, Task> UpdateReport)
		{
			List<TokenReport> Reports = [];

			await MainWindow.UpdateGui(() =>
			{
				TokenModel Token = this.FindToken(TokenId);

				if (Token is not null)
				{
					UpdateToken(Token);

					// The note commands of other tokens are updated when the tokens are selected.

					if (Token == this.selectedItem)
						_ = this.UpdateNoteCommands(Token);
				}

				foreach (object Item in MainWindow.currentInstance.TabControl.Items)
				{
					if (Item is TabItem { Content: ReportTab ReportTab } && ReportTab.Report.TokenId == TokenId)
						Reports.Add(ReportTab.Report);
				}

				return Task.CompletedTask;
			});

			foreach (TokenReport Report in Reports)
				await UpdateReport(Report);
		}

	}
}
