using System;
using System.ComponentModel;
using Waher.Events;

namespace LegalLab.Models
{
	/// <summary>
	/// Generic class for properties
	/// </summary>
	/// <param name="Category">Property category</param>
	/// <param name="Name">Property name</param>
	/// <param name="LiveUpdates">If updates to the parameter should be persisted live.</param>
	/// <param name="DefaultValue">Default value of property</param>
	/// <param name="Model">Model hosting the property</param>
	public class Property<T>(string Name, T DefaultValue, IModel Model) 
		: IProperty
	{
		protected T @value = DefaultValue;
		private readonly string name = Name;
		private readonly IModel model = Model;

		/// <summary>
		/// Property Name
		/// </summary>
		public string Name => this.name;

		/// <summary>
		/// Model hosting the property.
		/// </summary>
		public IModel Model => this.model;

		/// <summary>
		/// Untyped value of property
		/// </summary>
		public object UntypedValue
		{
			get => this.Value;
			set
			{
				if (value is T Typed)
					this.Value = Typed;
				else
					throw new ArgumentException(nameof(this.UntypedValue), "Expected value of type " + typeof(T).FullName);
			}
		}

		/// <summary>
		/// Current value of the property
		/// </summary>
		public virtual T Value
		{
			get => this.@value;
			set
			{
				if (this.IsCurrentValue(value))
					return;

				this.@value = value;

				PropertyChangedEventHandler h = this.PropertyChanged;
				if (h is not null)
				{
					try
					{
						h.Invoke(this, new PropertyChangedEventArgs(this.name));
					}
					catch (Exception ex)
					{
						Log.Exception(ex);
					}
				}

				this.model.RaisePropertyChanged(this.name);
			}
		}

		/// <summary>
		/// Checks if a value is the same as the current value of the property. A date and time value in UTC is not the same as a
		/// value without time zone, even though .NET considers them equal if they show the same time.
		/// </summary>
		/// <param name="Value">Value</param>
		/// <returns>If the value is the current value.</returns>
		protected bool IsCurrentValue(T Value)
		{
			if (this.@value is null || Value is null)
				return this.@value is null && Value is null;

			if (this.@value is DateTime TP1 && Value is DateTime TP2 && (TP1.Kind == DateTimeKind.Utc) != (TP2.Kind == DateTimeKind.Utc))
				return false;

			return this.@value.Equals(Value);
		}

		/// <summary>
		/// Occurs when the property value changes.
		/// </summary>
		public event PropertyChangedEventHandler PropertyChanged;
	}
}
