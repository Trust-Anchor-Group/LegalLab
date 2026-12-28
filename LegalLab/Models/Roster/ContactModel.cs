using Waher.Networking.XMPP;
using Waher.Networking.XMPP.Events;

namespace LegalLab.Models.Roster
{
	/// <summary>
	/// Presents a contact in the roster.
	/// </summary>
	/// <param name="Item">Roster item</param>
	public class ContactModel(RosterItem Item)
		: Model
	{
		private RosterItem item = Item;

		/// <summary>
		/// Updates the contact with new information.
		/// </summary>
		/// <param name="Item">Roster item</param>
		public void Update(RosterItem Item)
		{
			this.item = Item;
			this.RaisePropertyChanged(string.Empty);	// All properties
		}

		/// <summary>
		/// Bare JID of contact.
		/// </summary>
		public string BareJid => this.item.BareJid;

		/// <summary>
		/// Name of contact.
		/// </summary>
		public string Name => this.item.Name;

		/// <summary>
		/// Groups the contact belongs to.
		/// </summary>
		public string Groups => string.Join(", ", this.item.Groups ?? []);

		/// <summary>
		/// If the user receives presence from the contact.
		/// </summary>
		public bool SubscribedTo => this.item.State is SubscriptionState.To or SubscriptionState.Both;

		/// <summary>
		/// If the contact receives presence from the user.
		/// </summary>
		public bool SubscribedFrom => this.item.State is SubscriptionState.From or SubscriptionState.Both;

		/// <summary>
		/// If a subscription request has been sent, but not answered.
		/// </summary>
		public bool IsPending => this.item.PendingSubscription == PendingSubscription.Subscribe;

		/// <summary>
		/// Subscription state, as text.
		/// </summary>
		public string Subscription
		{
			get
			{
				string Result = this.item.State switch
				{
					SubscriptionState.Both => "Mutual",
					SubscriptionState.To => "You see them",
					SubscriptionState.From => "They see you",
					SubscriptionState.None => "None",
					_ => this.item.State.ToString()
				};

				return this.item.PendingSubscription switch
				{
					PendingSubscription.Subscribe => Result + " (request sent)",
					PendingSubscription.Unsubscribe => Result + " (unsubscribing)",
					_ => Result
				};
			}
		}

		/// <summary>
		/// Presence of contact, as text. Empty if presence is not known.
		/// </summary>
		public string Presence
		{
			get
			{
				PresenceEventArgs Last = this.LastPresence;
				if (Last is null)
					return this.SubscribedTo ? "Offline" : string.Empty;

				return Last.Availability switch
				{
					Availability.DoNotDisturb => "Do not disturb",
					Availability.ExtendedAway => "Extended away",
					_ => Last.Availability.ToString()
				};
			}
		}

		/// <summary>
		/// Status message of contact.
		/// </summary>
		public string Status => this.LastPresence?.Status;

		private PresenceEventArgs LastPresence
		{
			get
			{
				if (this.item.LastPresence is not null)
					return this.item.LastPresence;

				PresenceEventArgs[] Resources = this.item.Resources;
				return Resources.Length > 0 ? Resources[^1] : null;
			}
		}
	}
}
