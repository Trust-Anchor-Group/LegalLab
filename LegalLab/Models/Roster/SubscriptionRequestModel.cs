using System;
using System.Threading.Tasks;
using System.Windows.Input;
using Waher.Networking.XMPP.Events;

namespace LegalLab.Models.Roster
{
	/// <summary>
	/// Presents a received presence subscription request.
	/// </summary>
	public class SubscriptionRequestModel : Model
	{
		private readonly Command accept;
		private readonly Command acceptAndSubscribe;
		private readonly Command decline;
		private PresenceEventArgs request;

		/// <summary>
		/// Presents a received presence subscription request.
		/// </summary>
		/// <param name="Request">Subscription request</param>
		/// <param name="Accept">Method called when request is accepted. Second argument determines if the
		/// user also wants to subscribe to the sender.</param>
		/// <param name="Decline">Method called when request is declined.</param>
		public SubscriptionRequestModel(PresenceEventArgs Request, Func<PresenceEventArgs, bool, Task> Accept,
			Func<PresenceEventArgs, Task> Decline)
		{
			this.request = Request;
			this.accept = new Command(() => Accept(this.request, false));
			this.acceptAndSubscribe = new Command(() => Accept(this.request, true));
			this.decline = new Command(() => Decline(this.request));
		}

		/// <summary>
		/// Updates the model, if the request has been resent.
		/// </summary>
		/// <param name="Request">Subscription request</param>
		public void Update(PresenceEventArgs Request)
		{
			if (this.request != Request)
			{
				this.request = Request;
				this.RaisePropertyChanged(string.Empty);	// All properties
			}
		}

		/// <summary>
		/// Bare JID of sender.
		/// </summary>
		public string BareJid => this.request.FromBareJID;

		/// <summary>
		/// Nickname provided by sender, if any.
		/// </summary>
		public string NickName => this.request.NickName;

		/// <summary>
		/// When the request was last received.
		/// </summary>
		public DateTime Received => this.request.Received;

		/// <summary>
		/// Accepts the request.
		/// </summary>
		public ICommand Accept => this.accept;

		/// <summary>
		/// Accepts the request, and subscribes to the sender.
		/// </summary>
		public ICommand AcceptAndSubscribe => this.acceptAndSubscribe;

		/// <summary>
		/// Declines the request.
		/// </summary>
		public ICommand Decline => this.decline;
	}
}
