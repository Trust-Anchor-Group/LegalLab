using System;
using System.Threading.Tasks;
using Waher.Networking.XMPP;

namespace LegalLab.Models.Network
{
	/// <summary>
	/// Abstract base class for models based on a component on the network. Commands are updated when the connection is made or lost.
	/// </summary>
	public abstract class ComponentModel : PersistedModel, IDisposable
	{
		private readonly XmppClient client;
		private bool disposed = false;

		/// <summary>
		/// Abstract base class for models based on a component on the network. Commands are updated when the connection is made or lost.
		/// </summary>
		/// <param name="Client">XMPP Client</param>
		public ComponentModel(XmppClient Client)
			: base()
		{
			this.client = Client;
			this.client.OnStateChanged += this.Client_OnStateChanged;
		}

		/// <summary>
		/// If the component can be reached. A client that has been disposed never responds to requests.
		/// </summary>
		public bool IsConnected => !this.disposed && this.client.State == XmppState.Connected;

		private Task Client_OnStateChanged(object Sender, XmppState NewState)
		{
			this.ConnectionUpdated();
			return Task.CompletedTask;
		}

		private void ConnectionUpdated()
		{
			MainWindow.UpdateGui(() =>
			{
				this.RaisePropertyChanged(nameof(this.IsConnected));
				this.UpdateCommands();

				return Task.CompletedTask;
			});
		}

		/// <summary>
		/// Updates commands that require a connection. Is called from the GUI thread.
		/// </summary>
		protected abstract void UpdateCommands();

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			this.client.OnStateChanged -= this.Client_OnStateChanged;
			this.disposed = true;

			this.ConnectionUpdated();
		}
	}
}