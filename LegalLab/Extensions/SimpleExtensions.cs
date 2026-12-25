using System;
using System.Collections.Generic;
using System.Globalization;
using Waher.Content.Xml;

namespace LegalLab.Extensions
{
	/// <summary>
	/// Static class with simple type extensions.
	/// </summary>
	public static class SimpleExtensions
	{
		private static readonly char[] plusMinusZ = ['+', '-', 'z', 'Z'];
		private static readonly CultureInfo[] otherDateOrders = [CultureInfo.GetCultureInfo("en-GB"), CultureInfo.GetCultureInfo("sv-SE")];  // Day first, year first

		/// <summary>
		/// Converts a boolean value to either "Yes" or "No".
		/// </summary>
		/// <param name="Value">Boolean Value</param>
		/// <returns>"Yes" if true, "No" if false.</returns>
		public static string ToYesNo(this bool Value)
		{
			return Value ? "Yes" : "No";
		}

		/// <summary>
		/// Converts a <see cref="DateTime"/> value to a string, optionally adding a Z if UTC time coordinates are used.
		/// </summary>
		/// <param name="Value">DateTime value</param>
		/// <returns>String</returns>
		public static string ToStringTZ(this DateTime Value)
		{
			if (Value == DateTime.MinValue || Value == DateTime.MaxValue)
				return string.Empty;
			else
			{
				string s = Value.ToShortDateString() + ", " + Value.ToLongTimeString();

				if (Value.Kind == DateTimeKind.Utc)
					s += "Z";

				return s;
			}
		}

		/// <summary>
		/// Tries to parse a date and time value entered by the user. If a time zone is specified (Z or an offset), the same point in
		/// time is returned in UTC. Otherwise, the value is returned as written, without a time zone.
		/// </summary>
		/// <param name="s">String representation of value.</param>
		/// <param name="Value">Parsed value, if successful.</param>
		/// <returns>If the string could be parsed.</returns>
		public static bool TryParseTZ(this string s, out DateTime Value)
		{
			return TryParse(s, CultureInfo.CurrentCulture, false, out Value);
		}

		/// <summary>
		/// Tries to parse a date entered by the user. The date is returned as written, also if a time zone is specified, as it would
		/// be another day in some time zones.
		/// </summary>
		/// <param name="s">String representation of date.</param>
		/// <param name="Value">Parsed value, if successful. Includes the time of day, if the string contains one.</param>
		/// <returns>If the string could be parsed.</returns>
		public static bool TryParseDate(this string s, out DateTime Value)
		{
			return TryParse(s, CultureInfo.CurrentCulture, true, out Value);
		}

		/// <summary>
		/// Tries to parse the XML representation of a date and time value. If a time zone is specified (Z or an offset), the same
		/// point in time is returned in UTC. Otherwise, the value is returned as written, without a time zone.
		/// </summary>
		/// <param name="s">XML representation of value.</param>
		/// <param name="Value">Parsed value, if successful.</param>
		/// <returns>If the string could be parsed.</returns>
		public static bool TryParseXmlTZ(this string s, out DateTime Value)
		{
			return TryParseXml(s, false, out Value);
		}

		/// <summary>
		/// Tries to parse the XML representation of a date. The date is returned as written, also if a time zone is specified, as it
		/// would be another day in some time zones.
		/// </summary>
		/// <param name="s">XML representation of date.</param>
		/// <param name="Value">Parsed value, if successful. Includes the time of day, if the string contains one.</param>
		/// <returns>If the string could be parsed.</returns>
		public static bool TryParseXmlDate(this string s, out DateTime Value)
		{
			return TryParseXml(s, true, out Value);
		}

		/// <summary>
		/// Tries to parse a time of day entered by the user. A number without colons is an hour. .NET reads such numbers, and hours
		/// above 23, as a number of days.
		/// </summary>
		/// <param name="s">String representation of time.</param>
		/// <param name="Value">Parsed value, if successful.</param>
		/// <returns>If the string is a time of day.</returns>
		public static bool TryParseTime(this string s, out TimeSpan Value)
		{
			if (int.TryParse(s, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int Hour))
				s = Hour + ":00";

			return TimeSpan.TryParse(s, out Value) && Value >= TimeSpan.Zero && Value.Days == 0;
		}

		/// <summary>
		/// If a string is a date with a time zone (Z or an offset). WPF converts such strings to local time, if a converter returns
		/// them as they are, and the time zone is lost.
		/// </summary>
		/// <param name="s">String representation of value.</param>
		/// <param name="Culture">Culture</param>
		/// <returns>If a time zone is specified.</returns>
		public static bool HasTimeZone(this string s, CultureInfo Culture)
		{
			return DateTime.TryParse(s, Culture, DateTimeStyles.RoundtripKind, out DateTime Value) && Value.Kind != DateTimeKind.Unspecified;
		}

		/// <summary>
		/// If a string is a date that means different days in different countries, for instance 01-02-2026. WPF reads such strings as
		/// American dates, if a converter returns them as they are.
		/// </summary>
		/// <param name="s">String representation of value.</param>
		/// <param name="Culture">Culture</param>
		/// <returns>If the date can be read in different ways.</returns>
		public static bool IsAmbiguousDate(this string s, CultureInfo Culture)
		{
			if (DateTime.TryParse(s, Culture, DateTimeStyles.None, out DateTime Value))
			{
				foreach (CultureInfo Other in otherDateOrders)
				{
					if (DateTime.TryParse(s, Other, DateTimeStyles.None, out DateTime OtherValue) && OtherValue != Value)
						return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Tries to parse a date and time value. If no time zone is specified, the value is returned as written, without a time zone.
		/// </summary>
		/// <param name="s">String representation of value.</param>
		/// <param name="Culture">Culture</param>
		/// <param name="AsWritten">If values with a time zone are to be returned as written (true), or in UTC (false).</param>
		/// <param name="Value">Parsed value, if successful.</param>
		/// <returns>If the string could be parsed.</returns>
		private static bool TryParse(string s, CultureInfo Culture, bool AsWritten, out DateTime Value)
		{
			if (!DateTime.TryParse(s, Culture, DateTimeStyles.AdjustToUniversal, out Value))
			{
				s = SeparateZ(s, Culture);

				if (!DateTime.TryParse(s, Culture, DateTimeStyles.AdjustToUniversal, out Value))
					return false;
			}

			if (!AsWritten || Value.Kind != DateTimeKind.Utc)
				return true;

			bool Result = DateTimeOffset.TryParse(s, Culture, DateTimeStyles.None, out DateTimeOffset WithOffset);
			Value = WithOffset.DateTime;

			return Result;
		}

		/// <summary>
		/// Inserts a space before a Z that comes directly after an AM/PM designator, as in the strings created by
		/// <see cref="ToStringTZ(DateTime)"/>. .NET does not recognize the Z otherwise.
		/// </summary>
		/// <param name="s">String representation of value.</param>
		/// <param name="Culture">Culture</param>
		/// <returns>String that .NET can parse.</returns>
		private static string SeparateZ(string s, CultureInfo Culture)
		{
			foreach (string Designator in new string[] { Culture.DateTimeFormat.AMDesignator, Culture.DateTimeFormat.PMDesignator })
			{
				if (!string.IsNullOrEmpty(Designator) && s.EndsWith(Designator + "Z", StringComparison.CurrentCultureIgnoreCase))
					return s[..^1] + " Z";
			}

			return s;
		}

		/// <summary>
		/// Tries to parse the XML representation of a date and time value. Only values without a time zone are parsed by
		/// <see cref="XML.TryParse(string, out DateTime)"/>, as it does not recognize all offsets. Values with a time zone must start
		/// with a date in XML format, but the rest does not have to follow the format exactly.
		/// </summary>
		/// <param name="s">XML representation of value.</param>
		/// <param name="AsWritten">If values with a time zone are to be returned as written (true), or in UTC (false).</param>
		/// <param name="Value">Parsed value, if successful.</param>
		/// <returns>If the string could be parsed.</returns>
		private static bool TryParseXml(string s, bool AsWritten, out DateTime Value)
		{
			if (s.IndexOfAny(plusMinusZ, Math.Min(s.Length, 10)) < 0 && XML.TryParse(s, out Value))
				return true;	// No time zone after the date.

			Value = DateTime.MinValue;
			s = s.TrimStart();

			if (s.Length <= 10 || !DateTime.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
				return false;

			if (s[10] == 'T')
				s = s[..10] + " " + s[11..];	// After a T, .NET only recognizes hours with two digits.

			return s.HasTimeZone(CultureInfo.InvariantCulture) && TryParse(s, CultureInfo.InvariantCulture, AsWritten, out Value);
		}

		/// <summary>
		/// Returns an array of values.
		/// </summary>
		/// <typeparam name="Key">Key type</typeparam>
		/// <typeparam name="Value">Value type</typeparam>
		/// <param name="Dictionary">Dictionary</param>
		/// <returns>Value array</returns>
		public static Value[] ToValueArray<Key, Value>(this IDictionary<Key, Value> Dictionary)
		{
			Value[] Result = new Value[Dictionary.Count];
			Dictionary.Values.CopyTo(Result, 0);
			return Result;
		}

		/// <summary>
		/// Returns an array of keys.
		/// </summary>
		/// <typeparam name="Key">Key type</typeparam>
		/// <typeparam name="Value">Value type</typeparam>
		/// <param name="Dictionary">Dictionary</param>
		/// <returns>Key array</returns>
		public static Key[] ToKeyArray<Key, Value>(this IDictionary<Key, Value> Dictionary)
		{
			Key[] Result = new Key[Dictionary.Count];
			Dictionary.Keys.CopyTo(Result, 0);
			return Result;
		}

	}
}
