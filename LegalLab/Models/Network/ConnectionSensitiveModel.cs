using System;
using System.Threading.Tasks;
using Waher.Events;
using Waher.Networking.XMPP;

namespace LegalLab.Models.Network
{
	/// <summary>
	/// A model that is sensitive to the connection state.
	/// </summary>
	public class ConnectionSensitiveModel : PersistedModel
	{
		private readonly Property<XmppState> connectionState;
		private readonly Property<bool> connected;
		private NetworkModel networkModel;

		/// <summary>
		/// A model that is sensitive to the connection state.
		/// </summary>
		public ConnectionSensitiveModel()
		{
			this.connected = new Property<bool>(nameof(this.Connected), false, this);
			this.connectionState = new Property<XmppState>(nameof(this.ConnectionState), XmppState.Offline, this);
		}

		/// <summary>
		/// If connected or not.
		/// </summary>
		public bool Connected => this.connected.Value;

		/// <summary>
		/// Network model
		/// </summary>
		public NetworkModel Network => this.networkModel;

		/// <summary>
		/// Current connection state.
		/// </summary>
		public XmppState ConnectionState
		{
			get => this.connectionState.Value;
			set
			{
				this.connectionState.Value = value;
				this.connected.Value = value == XmppState.Connected;
			}
		}

		/// <inheritdoc/>
		public override async Task Start()
		{
			await base.Start();

			this.networkModel = await MainWindow.InstantiateModel<NetworkModel>();
			this.networkModel.OnStateChanged += this.NetworkModel_OnStateChanged;

			await MainWindow.UpdateGui(() =>
			{
				this.ConnectionState = this.networkModel.State;
				return Task.CompletedTask;
			});
		}

		/// <inheritdoc/>
		public override async Task Stop()
		{
			if (this.networkModel is not null)
				this.networkModel.OnStateChanged -= this.NetworkModel_OnStateChanged;

			await base.Stop();
		}

		private async Task NetworkModel_OnStateChanged(object Sender, XmppState NewState)
		{
			await MainWindow.UpdateGui(() =>
			{
				this.ConnectionState = this.networkModel.State;
				return Task.CompletedTask;
			});

			await this.StateChanged(NewState);
		}

		/// <summary>
		/// Method called when connection state has changed.
		/// </summary>
		/// <param name="NewState">New connection state.</param>
		protected virtual Task StateChanged(XmppState NewState)
		{
			return this.OnStateChanged.Raise(this, NewState);
		}

		/// <summary>
		/// Event raised when connection state changes.
		/// </summary>
		public event EventHandlerAsync<XmppState> OnStateChanged;
	}
}
