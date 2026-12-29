namespace RobinHood70.CommonCode;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RobinHood70.CommonCode.Properties;

/// <summary>Options class for CSV readers.</summary>
public class CsvReaderOptions
{
	#region Public Properties

	/// <summary>Gets a value indicating whether to trim whitespace surrounding a field.</summary>
	/// <value><see langword="true"/> to trim undelimited whitespace surrounding a field; otherwise, <see langword="false"/>.</value>
	/// <remarks>When this is set to <see langword="true"/>, a row of <c>ABC, DEF</c> will result in values of "ABC" and "DEF"; when false, the second value will be " DEF". Note that a delimited value, <c>"ABC"," DEF"</c> will always return " DEF" for the second value, regardless of this setting.</remarks>
	public bool AutoTrim { get; init; } = true;

	/// <summary>Gets the character that indicates the line is a comment and should be ignored.</summary>
	/// <remarks>Support is currently limited to single-line comments and the line must not have whitespace before the marker. Other delimiter types, such as multi-character ("// Comment"), mid-line ("CSV data # Comment") or point-to-point ("CSV &lt;!-- Comment --&gt; data") are not currently supported.</remarks>
	public char? CommentMarker { get; init; }

	/// <summary>Gets the equality comparer used for field name checks.</summary>
	public IEqualityComparer<string> Comparer { get; init; } = StringComparer.Ordinal;

	/// <summary>Gets a value indicating whether <see cref="TextDelimiter"/>s are doubled up in the file.</summary>
	/// <value><see langword="true"/> if characters are delimited by doubling them up; <see langword="false"/> if they should be escaped instead.</value>
	// CONSIDER: possibly make TextDelimiter a string and get rid of this property altogether.
	public bool DoubleUpDelimiters { get; init; } = true;

	/// <summary>Gets the file encoding to be used for the file.</summary>
	public Encoding? Encoding { get; init; }

	/// <summary>Gets the escape character.</summary>
	/// <value>The escape character.</value>
	public char? EscapeCharacter { get; init; }

	/// <summary>Gets the field separator.</summary>
	/// <value>The field separator. Defaults to a comma (<c>,</c>).</value>
	public char FieldSeparator { get; init; } = ',';

	/// <summary>Gets the format provider to use for numbers and dates.</summary>
	public IFormatProvider FormatProvider { get; init; } = CultureInfo.InvariantCulture;

	/// <summary>Gets a value indicating whether the text file contains a header or not.</summary>
	public bool HasHeaderRow { get; init; } = true;

	/// <summary>Gets a value indicating whether any purely blank lines in the file will be skipped.</summary>
	/// <remarks>Lines that include whitespace before the newline marker will still count as lines with fields.</remarks>
	public bool IgnoreBlankLines { get; init; } = true;

	/// <summary>Gets the characters that represent line breaks.</summary>
	public SearchValues<char> NewLines { get; init; } = SearchValues.Create('\n', '\r', '\u2028', '\u2029');

	/// <summary>Gets the number of lines to skip if the file has rows before the header row or first line of data.</summary>
	public int SkipLines
	{
		get;
		init
		{
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			field = value;
		}
	}

	/// <summary>Gets the text delimiter.</summary>
	/// <value>The text delimiter. Defaults to a double-quote (<c>"</c>).</value>
	public char? TextDelimiter { get; init; } = '"';

	/// <summary>Gets a collection of values that count as <see langword="false"/> when evaluating booleans.</summary>
	public ICollection<string> TreatAsFalse { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "false" };

	/// <summary>Gets a collection of values that count as null (<see cref="DBNull.Value"/>).</summary>
	public ICollection<string> TreatAsNull { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	/// <summary>Gets a collection of values that count as <see langword="true"/> when evaluating booleans.</summary>
	public ICollection<string> TreatAsTrue { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "true" };
	#endregion

	#region Public Methods

	/// <summary>Resets all TreatAs collections to their default values.</summary>
	public void UseDefaultTreatAs()
	{
		this.TreatAsFalse.Clear();
		this.TreatAsNull.Clear();
		this.TreatAsTrue.Clear();
		this.TreatAsFalse.Add("false");
		this.TreatAsTrue.Add("true");
	}

	/// <summary>Resets TreatAs collections to match PHP's filter_var() function. Specifically, in addition to the standard boolean "true"/"false" values, "1", "on", and "yes" will be treated as true and "0", "off", "no", and <see cref="string.Empty"/> will be treated as false.</summary>
	/// <remarks>Nothing will ever evaluate to <see langword="null"/>, so empty fields will be evaluated as <see langword="false"/>. If you add values to <see cref="TreatAsNull"/> after running this method, those values will still throw an <see cref="InvalidCastException"/> as normal; they will not evaluate to <see langword="false"/>.</remarks>
	public void UsePhpBooleans()
	{
		this.TreatAsFalse.Clear();
		this.TreatAsNull.Clear();
		this.TreatAsTrue.Clear();
		this.TreatAsFalse.AddRange("false", "0", "off", "no", string.Empty);
		this.TreatAsTrue.AddRange("true", "1", "on", "yes");
	}

	/// <summary>Ensures that the selected options are valid. Called internally, but made public so options can be validated beforehand.</summary>
	/// <exception cref="InvalidOperationException">Thrown when options conflict or don't make sense.</exception>
	public void Validate()
	{
		if (this.CommentMarker.HasValue)
		{
			var check = this.CommentMarker.Value;
			if (this.NewLines.Contains(check))
			{
				throw new InvalidOperationException(Resources.NoNewLines);
			}

			if (check == this.EscapeCharacter ||
				check == this.FieldSeparator ||
				check == this.TextDelimiter)
			{
				throw new InvalidOperationException(Resources.InvalidConfiguration);
			}
		}

		if (this.EscapeCharacter.HasValue)
		{
			var check = this.EscapeCharacter.Value;
			if (this.NewLines.Contains(check))
			{
				throw new InvalidOperationException(Resources.NoNewLines);
			}

			if (check == this.FieldSeparator ||
				check == this.TextDelimiter)
			{
				throw new InvalidOperationException(Resources.InvalidConfiguration);
			}
		}
		else
		{
			if (this.TextDelimiter.HasValue &&
			!this.DoubleUpDelimiters)
			{
				throw new InvalidOperationException(Resources.NoEscape);
			}
		}

		if (this.NewLines.Contains(this.FieldSeparator))
		{
			throw new InvalidOperationException(Resources.NoNewLines);
		}

		if (this.FieldSeparator == this.TextDelimiter)
		{
			throw new InvalidOperationException(Resources.InvalidConfiguration);
		}

		if (this.TextDelimiter.HasValue && this.NewLines.Contains(this.TextDelimiter.Value))
		{
			throw new InvalidOperationException(Resources.NoNewLines);
		}
	}
	#endregion
}