using LegalLab.Models.Items;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;
using Waher.Events;

namespace LegalLab.Models.Events
{
	/// <summary>
	/// Represents one item in an event log output.
	/// From the IoTGateway project, with permission.
	/// </summary>
	public class LogItem(Event Event) 
		: ColorableItem(CalcForeground(Event), CalcBackground(Event))
	{
		private readonly Event e = Event;
		private readonly string message = GetMessage(Event);

		/// <summary>
		/// Event object
		/// </summary>
		public Event Event => this.e;

		/// <summary>
		/// Timestamp of event.
		/// </summary>
		public DateTime Timestamp { get { return this.e.Timestamp; } }

		/// <summary>
		/// Event type.
		/// </summary>
		public EventType Type { get { return this.e.Type; } }

		/// <summary>
		/// Event level.
		/// </summary>
		public EventLevel Level { get { return this.e.Level; } }

		/// <summary>
		/// Time of day of event, as a string.
		/// </summary>
		public string Time { get { return this.e.Timestamp.ToLongTimeString(); } }

		/// <summary>
		/// Event ID
		/// </summary>
		public string EventId { get { return this.e.EventId; } }

		/// <summary>
		/// Object
		/// </summary>
		public string Object { get { return this.e.Object; } }

		/// <summary>
		/// Actor
		/// </summary>
		public string Actor { get { return this.e.Actor; } }

		/// <summary>
		/// Message, including any additional information (tags) available in the event.
		/// </summary>
		public string Message => this.message;

		private static string GetMessage(Event Event)
		{
			if ((Event.Tags?.Length ?? 0) == 0)
				return Event.Message;

			StringBuilder sb = new();
			sb.Append(Event.Message);

			foreach (KeyValuePair<string, object> P in Event.Tags)
			{
				sb.AppendLine();
				sb.Append(P.Key);
				sb.Append(" = ");
				sb.Append(P.Value?.ToString() ?? string.Empty);
			}

			return sb.ToString();
		}

		private static Brush CalcForeground(Event Event)
		{
			return Event.Type switch
			{
				EventType.Debug => Brushes.White,
				EventType.Informational => Brushes.Black,
				EventType.Notice => Brushes.Black,
				EventType.Warning => Brushes.Black,
				EventType.Error => Brushes.Yellow,
				EventType.Critical => Brushes.White,
				EventType.Alert => Brushes.White,
				EventType.Emergency => Brushes.White,
				_ => Brushes.Black,
			};
		}

		private static Brush CalcBackground(Event Event)
		{
			return Event.Type switch
			{
				EventType.Debug => Brushes.DarkBlue,
				EventType.Informational => Brushes.White,
				EventType.Notice => Brushes.LightYellow,
				EventType.Warning => Brushes.Yellow,
				EventType.Error => ErrorBackground,
				EventType.Critical => Brushes.DarkRed,
				EventType.Alert => Brushes.Purple,
				EventType.Emergency => Brushes.Black,
				_ => Brushes.White,
			};
		}
	}
}
