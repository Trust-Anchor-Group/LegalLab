using LegalLab.Models.Design;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Controls;
using Waher.Networking.XMPP.Contracts;

namespace LegalLab.Models.Legal.Items.Parameters
{
	/// <summary>
	/// Contains information about a role reference parameter
	/// </summary>
	public class RoleReferenceParameterInfo : ParameterInfo
	{
		private readonly Property<string> role;
		private readonly Property<string> property;
		private readonly Property<int> index;
		private readonly Property<bool> required;

		private RoleParameter roleParameter;

		/// <summary>
		/// Contains information about a role reference parameter
		/// </summary>
		/// <param name="Contract">Contract hosting the parameter</param>
		/// <param name="Parameter">Parameter</param>
		/// <param name="Control">Edit control</param>
		/// <param name="DesignModel">Design model</param>
		/// <param name="Parameters">Collection of parameters.</param>
		public RoleReferenceParameterInfo(Contract Contract, RoleParameter Parameter,
			Control Control, DesignModel DesignModel, Property<RoleReferenceParameterInfo[]> Parameters)
			: base(Contract, Parameter, Control, DesignModel, Parameters)
		{
			this.roleParameter = Parameter;

			this.role = new Property<string>(nameof(this.Role), Parameter.Role, this);
			this.property = new Property<string>(nameof(this.Property), Parameter.Property, this);
			this.index = new Property<int>(nameof(this.Index), Parameter.Index, this);
			this.required = new Property<bool>(nameof(this.Required), Parameter.Required, this);

			// The design model outlives the parameters of the contracts it shows.

			if (this.designModel is not null)
				PropertyChangedEventManager.AddHandler(this.designModel, this.DesignModel_PropertyChanged, nameof(DesignModel.Roles));
		}

		/// <summary>
		/// Name of the referenced role.
		/// </summary>
		public string Role
		{
			get => this.role.Value;
			set
			{
				this.roleParameter.Role = value;
				this.role.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Role index.
		/// </summary>
		public int Index
		{
			get => this.index.Value;
			set
			{
				if (value <= 0)
					throw new ArgumentOutOfRangeException(nameof(this.Index), "Role index must be positive.");

				this.roleParameter.Index = value;
				this.index.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Property name.
		/// </summary>
		public string Property
		{
			get => this.property.Value;
			set
			{
				if (string.IsNullOrEmpty(value))
					throw new ArgumentOutOfRangeException(nameof(this.Property), "The property reference cannot be empty.");

				this.roleParameter.Property = value;
				this.property.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// If property is required.
		/// </summary>
		public bool Required
		{
			get => this.required.Value;
			set
			{
				this.roleParameter.Required = value;
				this.required.Value = value;
				this.Revalidate();
			}
		}

		/// <summary>
		/// Available role names.
		/// </summary>
		public string[] Roles => this.designModel.RoleNames;

		private void DesignModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			this.RaisePropertyChanged(nameof(this.Roles));
		}

		/// <inheritdoc/>
		public override void SetValue(string Value)
		{
			throw new Exception("Role reference parameter cannot be set.");
		}

		/// <summary>
		/// Removes the parameter.
		/// </summary>
		public override Task ExecuteRemoveParameter()
		{
			this.designModel?.RemoveRoleReferenceParameter(this);
			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public override void ContractUpdated(Contract Contract)
		{
			base.ContractUpdated(Contract);
			this.roleParameter = this.Parameter as RoleParameter;
		}
	}
}
