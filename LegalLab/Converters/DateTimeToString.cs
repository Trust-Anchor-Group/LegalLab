using LegalLab.Extensions;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace LegalLab.Converters
{
	/// <summary>
	/// Converts <see cref="DateTime"/> values to strings.
	/// </summary>
	public class DateTimeToString : MarkupExtension, IValueConverter
	{
		/// <inheritdoc/>
		public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value is DateTime Value)
				return Value.ToStringTZ();
			else
				return value?.ToString();
		}

		/// <inheritdoc/>
		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value is string s)
			{
				int i = s.IndexOf(',');
				DateTime TP = default;
				bool DateFirst = i >= 0 && DateTime.TryParse(s[..i].Trim(), out TP) && TP.TimeOfDay == TimeSpan.Zero;

				if (DateFirst)
					s = s[..i] + ", " + s[(i + 1)..].Trim();	// Without the space, .NET can read the comma as a decimal separator.

				if (s.TryParseTZ(out DateTime Utc) && Utc.Kind == DateTimeKind.Utc)
					return Utc;

				DateTimeKind Kind;

				if (s.EndsWith("z", StringComparison.CurrentCultureIgnoreCase))
				{
					s = s[0..(s.Length - 1)];
					Kind = DateTimeKind.Utc;
				}
				else
					Kind = DateTimeKind.Local;

				if (DateFirst && s[(i + 1)..].Trim().TryParseTime(out TimeSpan TS))
					return new DateTime((TP + TS).Ticks, Kind);
				else if (DateTime.TryParse(s, out TP) && TP.Kind == DateTimeKind.Unspecified)	// Otherwise, there are two time zones.
					return new DateTime(TP.Ticks, Kind);

				if (((string)value).HasTimeZone(culture))
					return DependencyProperty.UnsetValue;	// WPF would convert it to local time.
			}

			return value;
		}

		/// <inheritdoc/>
		public override object ProvideValue(IServiceProvider serviceProvider)
		{
			return this;
		}
	}
}
