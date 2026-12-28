using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Waher.Content.Xml;
using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Events;

namespace LegalLab.Models.Roster
{
	/// <summary>
	/// Roster Model. Manages contacts and presence subscriptions for an XMPP client.
	/// </summary>
	public class RosterModel : Model, IDisposable
	{
		private readonly Property<bool> connected;
		private readonly Property<string> newJid;
		private readonly Property<string> newName;
		private readonly Property<string> editName;
		private readonly Property<string> editGroups;

		private readonly Command subscribeNew;
		private readonly Command saveContact;
		private readonly Command subscribe;
		private readonly Command unsubscribe;
		private readonly Command revoke;
		private readonly Command removeContact;

		private readonly XmppClient client;
		private ContactModel selectedContact = null;
		private bool disposed = false;

		/// <summary>
		/// Roster Model. Manages contacts and presence subscriptions for an XMPP client.
		/// </summary>
		/// <param name="Client">XMPP Client</param>
		public RosterModel(XmppClient Client)
			: base()
		{
			this.connected = new Property<bool>(nameof(this.Connected), false, this);
			this.newJid = new Property<string>(nameof(this.NewJid), string.Empty, this);
			this.newName = new Property<string>(nameof(this.NewName), string.Empty, this);
			this.editName = new Property<string>(nameof(this.EditName), string.Empty, this);
			this.editGroups = new Property<string>(nameof(this.EditGroups), string.Empty, this);

			this.subscribeNew = new Command(this.CanExecuteSubscribeNew, this.ExecuteSubscribeNew);
			this.saveContact = new Command(this.CanExecuteOnContact, this.ExecuteSaveContact);
			this.subscribe = new Command(this.CanExecuteSubscribe, this.ExecuteSubscribe);
			this.unsubscribe = new Command(this.CanExecuteUnsubscribe, this.ExecuteUnsubscribe);
			this.revoke = new Command(this.CanExecuteRevoke, this.ExecuteRevoke);
			this.removeContact = new Command(this.CanExecuteOnContact, this.ExecuteRemoveContact);

			this.client = Client;
			this.client.OnStateChanged += this.Client_OnStateChanged;
			this.client.OnPresence += this.Client_OnPresence;
			this.client.OnPresenceSubscribe += this.Client_OnPresence;
			this.client.OnPresenceSubscribed += this.Client_OnPresenceSubscribed;
			this.client.OnPresenceUnsubscribe += this.Client_OnPresenceUnsubscribe;
			this.client.OnPresenceUnsubscribed += this.Client_OnPresenceUnsubscribed;
			this.client.OnRosterItemAdded += this.Client_OnRosterItemChanged;
			this.client.OnRosterItemUpdated += this.Client_OnRosterItemChanged;
			this.client.OnRosterItemRemoved += this.Client_OnRosterItemChanged;
		}

		/// <inheritdoc/>
		public override Task Start()
		{
			// Not awaited, to avoid delaying the connection while the GUI is busy.

			MainWindow.UpdateGui(() =>
			{
				if (!this.disposed)
					MainWindow.currentInstance.RosterTab.DataContext = this;

				return Task.CompletedTask;
			});

			return base.Start();
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (this.disposed)
				return;

			this.disposed = true;

			this.client.OnStateChanged -= this.Client_OnStateChanged;
			this.client.OnPresence -= this.Client_OnPresence;
			this.client.OnPresenceSubscribe -= this.Client_OnPresence;
			this.client.OnPresenceSubscribed -= this.Client_OnPresenceSubscribed;
			this.client.OnPresenceUnsubscribe -= this.Client_OnPresenceUnsubscribe;
			this.client.OnPresenceUnsubscribed -= this.Client_OnPresenceUnsubscribed;
			this.client.OnRosterItemAdded -= this.Client_OnRosterItemChanged;
			this.client.OnRosterItemUpdated -= this.Client_OnRosterItemChanged;
			this.client.OnRosterItemRemoved -= this.Client_OnRosterItemChanged;

			MainWindow.UpdateGui(() =>
			{
				if (MainWindow.currentInstance.RosterTab.DataContext == this)
					MainWindow.currentInstance.RosterTab.DataContext = null;

				return Task.CompletedTask;
			});

			GC.SuppressFinalize(this);
		}

		#region Properties

		/// <summary>
		/// If the client is connected.
		/// </summary>
		public bool Connected
		{
			get => this.connected.Value;
			set => this.connected.Value = value;
		}

		/// <summary>
		/// Contacts in the roster, sorted by Bare JID.
		/// </summary>
		public ObservableCollection<ContactModel> Contacts { get; } = [];

		/// <summary>
		/// Subscription requests waiting for a response, sorted by Bare JID.
		/// </summary>
		public ObservableCollection<SubscriptionRequestModel> Requests { get; } = [];

		/// <summary>
		/// If there are subscription requests waiting for a response.
		/// </summary>
		public bool HasRequests => this.Requests.Count > 0;

		/// <summary>
		/// Header of tab. Includes number of subscription requests waiting for a response.
		/// </summary>
		public string TabHeader => this.HasRequests ? "Roster (" + this.Requests.Count.ToString() + ")" : "Roster";

		/// <summary>
		/// Bare JID of new contact to subscribe to.
		/// </summary>
		public string NewJid
		{
			get => this.newJid.Value;
			set
			{
				this.newJid.Value = value;
				this.subscribeNew.RaiseCanExecuteChanged();
			}
		}

		/// <summary>
		/// Optional name of new contact.
		/// </summary>
		public string NewName
		{
			get => this.newName.Value;
			set => this.newName.Value = value;
		}

		/// <summary>
		/// Editable name of selected contact.
		/// </summary>
		public string EditName
		{
			get => this.editName.Value;
			set => this.editName.Value = value;
		}

		/// <summary>
		/// Editable groups of selected contact, separated by commas.
		/// </summary>
		public string EditGroups
		{
			get => this.editGroups.Value;
			set => this.editGroups.Value = value;
		}

		/// <summary>
		/// Selected contact
		/// </summary>
		public ContactModel SelectedContact
		{
			get => this.selectedContact;
			set
			{
				if (this.selectedContact != value)
				{
					this.selectedContact = value;
					this.EditName = value?.Name ?? string.Empty;
					this.EditGroups = value?.Groups ?? string.Empty;

					this.RaisePropertyChanged(nameof(this.SelectedContact));
					this.RaiseCanExecuteChanged();
				}
			}
		}

		#endregion

		#region XMPP events

		private Task Client_OnStateChanged(object Sender, XmppState NewState)
		{
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		private Task Client_OnPresence(object Sender, PresenceEventArgs e)
		{
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		private Task Client_OnPresenceSubscribed(object Sender, PresenceEventArgs e)
		{
			MainWindow.ShowStatus(e.FromBareJID + " accepted your subscription request.");
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		private Task Client_OnPresenceUnsubscribe(object Sender, PresenceEventArgs e)
		{
			MainWindow.ShowStatus(e.FromBareJID + " unsubscribed from your presence.");
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		private Task Client_OnPresenceUnsubscribed(object Sender, PresenceEventArgs e)
		{
			MainWindow.ShowStatus(e.FromBareJID + " declined or ended your subscription.");
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		private Task Client_OnRosterItemChanged(object Sender, RosterItem Item)
		{
			this.QueueRefresh();
			return Task.CompletedTask;
		}

		#endregion

		#region Synchronization with client

		private void QueueRefresh()
		{
			// Not awaited, to avoid blocking the processing of incoming stanzas while the GUI is busy.

			MainWindow.UpdateGui(() =>
			{
				if (!this.disposed)
					this.Refresh();

				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Synchronizes the model with the client. Must be called from the GUI thread. Existing items are updated,
		/// not replaced, to keep the current selection, and any edits being made.
		/// </summary>
		private void Refresh()
		{
			this.Connected = this.client.State == XmppState.Connected;

			Synchronize(this.Contacts, this.client.Roster, Item => Item.BareJid, Contact => Contact.BareJid,
				Item => new ContactModel(Item), (Contact, Item) => Contact.Update(Item));

			Synchronize(this.Requests, this.client.SubscriptionRequests, Request => Request.FromBareJID, Request => Request.BareJid,
				Request => new SubscriptionRequestModel(Request, this.AcceptRequest, this.DeclineRequest),
				(Model, Request) => Model.Update(Request));

			this.RaisePropertyChanged(nameof(this.HasRequests));
			this.RaisePropertyChanged(nameof(this.TabHeader));
			this.RaiseCanExecuteChanged();
		}

		private static void Synchronize<TModel, TSource>(ObservableCollection<TModel> Models, TSource[] Sources,
			Func<TSource, string> SourceKey, Func<TModel, string> ModelKey, Func<TSource, TModel> Create, Action<TModel, TSource> Update)
		{
			SortedDictionary<string, TSource> Sorted = new(StringComparer.OrdinalIgnoreCase);

			foreach (TSource Source in Sources)
				Sorted[SourceKey(Source)] = Source;

			for (int i = Models.Count - 1; i >= 0; i--)
			{
				if (!Sorted.ContainsKey(ModelKey(Models[i])))
					Models.RemoveAt(i);
			}

			// Remaining models are sorted, and all have a corresponding source.

			int Index = 0;

			foreach (KeyValuePair<string, TSource> P in Sorted)
			{
				if (Index < Models.Count && string.Equals(ModelKey(Models[Index]), P.Key, StringComparison.OrdinalIgnoreCase))
					Update(Models[Index], P.Value);
				else
					Models.Insert(Index, Create(P.Value));

				Index++;
			}
		}

		private void RaiseCanExecuteChanged()
		{
			this.subscribeNew.RaiseCanExecuteChanged();
			this.saveContact.RaiseCanExecuteChanged();
			this.subscribe.RaiseCanExecuteChanged();
			this.unsubscribe.RaiseCanExecuteChanged();
			this.revoke.RaiseCanExecuteChanged();
			this.removeContact.RaiseCanExecuteChanged();
		}

		#endregion

		#region Commands

		private async Task AcceptRequest(PresenceEventArgs Request, bool Subscribe)
		{
			this.AssertConnected();

			await Request.Accept();

			if (Subscribe)
			{
				RosterItem Item = this.client.GetRosterItem(Request.FromBareJID);

				if (Item is null || Item.State is not (SubscriptionState.To or SubscriptionState.Both))
					await this.client.RequestPresenceSubscription(Request.FromBareJID);
			}

			this.QueueRefresh();
		}

		private async Task DeclineRequest(PresenceEventArgs Request)
		{
			this.AssertConnected();

			await Request.Decline();
			this.QueueRefresh();
		}

		private void AssertConnected()
		{
			if (this.client.State != XmppState.Connected)
				throw new InvalidOperationException("Not connected to the XMPP network.");
		}

		/// <summary>
		/// Command for subscribing to a new contact.
		/// </summary>
		public ICommand SubscribeNew => this.subscribeNew;

		private bool CanExecuteSubscribeNew() => this.Connected && !string.IsNullOrWhiteSpace(this.NewJid);

		private async Task ExecuteSubscribeNew()
		{
			this.AssertConnected();

			string Jid = this.NewJid.Trim();
			string Name = this.NewName.Trim();

			if (Jid.StartsWith("xmpp:", StringComparison.OrdinalIgnoreCase))
				Jid = Jid[5..];

			Jid = XmppClient.GetBareJID(Jid);

			if (!XmppClient.BareJidRegEx.IsMatch(Jid))
				throw new ArgumentException("Enter an address in the form account@domain.");

			if (string.Equals(Jid, this.client.BareJID, StringComparison.OrdinalIgnoreCase))
				throw new ArgumentException("You cannot subscribe to yourself.");

			if (!string.IsNullOrEmpty(Name))
				await this.SetRosterItem(Jid, Name, this.client.GetRosterItem(Jid)?.Groups ?? []);

			await this.client.RequestPresenceSubscription(Jid);

			this.NewJid = string.Empty;
			this.NewName = string.Empty;
			MainWindow.ShowStatus("Subscription request sent to " + Jid + ".");
			this.QueueRefresh();
		}

		private Task SetRosterItem(string BareJid, string Name, string[] Groups)
		{
			// XmppClient.AddRosterItem registers the item locally using the JID of the client itself, instead of the JID
			// of the contact. The roster is therefore updated on the server, which pushes the change back to the client.

			StringBuilder Xml = new();

			Xml.Append("<query xmlns='");
			Xml.Append(XmppClient.NamespaceRoster);
			Xml.Append("'>");
			new RosterItem(BareJid, Name, Groups).Serialize(Xml);
			Xml.Append("</query>");

			return this.client.IqSetAsync(string.Empty, Xml.ToString());
		}

		private bool CanExecuteOnContact() => this.Connected && this.SelectedContact is not null;

		/// <summary>
		/// Command for saving the name and groups of the selected contact.
		/// </summary>
		public ICommand SaveContact => this.saveContact;

		private async Task ExecuteSaveContact()
		{
			this.AssertConnected();

			string Jid = this.SelectedContact.BareJid;
			SortedSet<string> Groups = new(this.EditGroups.Split(',',
				StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

			await this.SetRosterItem(Jid, this.EditName.Trim(), [.. Groups]);

			MainWindow.ShowStatus("Saved " + Jid + ".");
			this.QueueRefresh();
		}

		/// <summary>
		/// Command for subscribing to the presence of the selected contact.
		/// </summary>
		public ICommand Subscribe => this.subscribe;

		private bool CanExecuteSubscribe() => this.CanExecuteOnContact() && !this.SelectedContact.SubscribedTo;

		private async Task ExecuteSubscribe()
		{
			this.AssertConnected();

			string Jid = this.SelectedContact.BareJid;
			await this.client.RequestPresenceSubscription(Jid);

			MainWindow.ShowStatus("Subscription request sent to " + Jid + ".");
			this.QueueRefresh();
		}

		/// <summary>
		/// Command for unsubscribing from the presence of the selected contact, or cancelling a sent request.
		/// </summary>
		public ICommand Unsubscribe => this.unsubscribe;

		private bool CanExecuteUnsubscribe() => this.CanExecuteOnContact() &&
			(this.SelectedContact.SubscribedTo || this.SelectedContact.IsPending);

		private async Task ExecuteUnsubscribe()
		{
			this.AssertConnected();

			await this.client.RequestPresenceUnsubscription(this.SelectedContact.BareJid);
			this.QueueRefresh();
		}

		/// <summary>
		/// Command for stopping the selected contact from receiving the presence of the user.
		/// </summary>
		public ICommand Revoke => this.revoke;

		private bool CanExecuteRevoke() => this.CanExecuteOnContact() && this.SelectedContact.SubscribedFrom;

		private async Task ExecuteRevoke()
		{
			this.AssertConnected();

			await this.client.RequestRevokePresenceSubscription(this.SelectedContact.BareJid);
			this.QueueRefresh();
		}

		/// <summary>
		/// Command for removing the selected contact from the roster.
		/// </summary>
		public ICommand RemoveContact => this.removeContact;

		private async Task ExecuteRemoveContact()
		{
			string Jid = this.SelectedContact.BareJid;

			if (await MainWindow.MessageBox("Remove " + Jid + " from your roster? This also ends subscriptions in both directions.",
				"Remove contact", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
			{
				return;
			}

			this.AssertConnected();

			await this.client.IqSetAsync(string.Empty, "<query xmlns='" + XmppClient.NamespaceRoster + "'><item jid='" +
				XML.Encode(Jid) + "' subscription='remove'/></query>");

			MainWindow.ShowStatus("Removed " + Jid + ".");
			this.QueueRefresh();
		}

		#endregion
	}
}
