namespace RobinHood70.CommonCode;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// TODO: Implement IDataReader

/// <summary>Reads or writes a CSV file, including tab-separated files and similar formats.</summary>
/// <remarks>This class is primarily designed to handle entire files at once. <see cref="TextReader"/>- and <see cref="TextWriter"/>-based methods are also available to support streaming and the like.</remarks>
public sealed class CsvFile : IReadOnlyList<CsvRow>
{
	#region Fields
	private readonly List<string> header = [];
	private readonly Dictionary<string, int> nameMap;
	private readonly List<CsvRow> rows = [];

	/// <summary>Initializes a new instance of the <see cref="CsvFile"/> class.</summary>
	/// <param name="fullPath">The full path of the file.</param>
	public CsvFile(string fullPath)
		: this(fullPath, StringComparer.Ordinal)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvFile"/> class.</summary>
	/// <param name="fullPath">The full path of the file.</param>
	/// <param name="comparer">The equality comparer to use for name lookups.</param>
	public CsvFile(string fullPath, IEqualityComparer<string> comparer)
	{
		ArgumentException.ThrowIfNullOrEmpty(fullPath);
		ArgumentNullException.ThrowIfNull(comparer);
		this.FullPath = fullPath;
		this.nameMap = new Dictionary<string, int>(comparer);
	}
	#endregion

	#region Public Properties

	/// <summary>Gets a value indicating whether fields should always be delimited as text.</summary>
	/// <value><see langword="true"/> if fields should always be delimited; otherwise, <see langword="false"/> (in which case, delimiting is automatic as needed).</value>
	public bool AlwaysDelimitFields { get; init; } // CONSIDER: Replacing (or supplementing) this with a column format scheme. Note, however, that Excel doesn't always respect this in any event, so it should not be a priority.

	/// <summary>Gets a value indicating whether to trim whitespace surrounding a field.</summary>
	/// <value><see langword="true"/> to trim undelimited whitespace surrounding a field; otherwise, <see langword="false"/>.</value>
	/// <remarks>When this is set to <see langword="true"/>, a row of <c>ABC, DEF</c> will result in values of "ABC" and "DEF"; when false, the second value will be " DEF". Note that a delimited value, <c>"ABC"," DEF"</c> will always return " DEF" for the second value, regardless of this setting.</remarks>
	public bool AutoTrim { get; init; } = true;

	/// <summary>Gets the number of rows currently in the file.</summary>
	public int Count => this.rows.Count;

	/// <summary>Gets or sets the format provider to use for numbers and dates.</summary>
	public IFormatProvider FormatProvider { get; set; } = CultureInfo.InvariantCulture;

	/// <summary>Gets a value indicating whether to double up the <see cref="TextDelimiter"/> character if emitted as part of the field value or use the <see cref="EscapeCharacter"/>.</summary>
	/// <value>
	///   <see langword="true"/> if a delimiter character should be emitted twice; <see langword="false"/> if it should be escaped instead.</value>
	public bool DoubleUpDelimiters { get; init; } = true;

	/// <summary>Gets the file encoding.</summary>
	/// <remarks>Currently, this can be specified either in the constructor or in the Load method; in future, it will only be available in the constructor.</remarks>
	public Encoding Encoding { get; init; } = Encoding.UTF8;

	/// <summary>Gets the text to emit if a field is present but is an empty string.</summary>
	/// <value>The text to use for empty fields.</value>
	/// <remarks>If this field is null, empty fields will be treated the same as null fields. If it's an empty string, two field delimiters will be emitted with nothing between them. For any other value, that value will be emitted, with field delimiters emitted (or not) as normal.</remarks>
	public string EmptyFieldText { get; init; } = string.Empty;

	/// <summary>Gets the escape character.</summary>
	/// <value>The escape character.</value>
	public char? EscapeCharacter { get; init; }

	/// <summary>Gets the field separator.</summary>
	/// <value>The field separator. Defaults to a comma (<c>,</c>).</value>
	public char FieldSeparator { get; init; } = ',';

	/// <summary>Gets the full path to the file to load.</summary>
	/// <remarks>Currently, this can be specified either in the constructor or in the Load method; in future, it will only be available in the constructor.</remarks>
	public string FullPath { get; }

	/// <summary>Gets a value indicating whether the text file contains a header or not.</summary>
	public bool IncludeHeader { get; init; } = true;

	/// <summary>Gets the header row.</summary>
	/// <value>The header row. <see langword="null"/> if there is no header row (<c>HasHeader = false</c> or there are no rows in the file).</value>
	public IReadOnlyList<string> Header => this.header;

	/// <summary>Gets the map of field names to column indeces.</summary>
	public IReadOnlyDictionary<string, int> NameMap => this.nameMap;

	/// <summary>Gets the number of lines to skip if the file has rows before the header row or first line of data.</summary>
	public int SkipLines { get; init; }

	/// <summary>Gets the text delimiter.</summary>
	/// <value>The text delimiter. Defaults to a double-quote (<c>"</c>).</value>
	public char? TextDelimiter { get; init; } = '"';

	/// <summary>Gets a collection of values that count as <see langword="false"/> when evaluating booleans.</summary>
	public ICollection<string> TreatAsFalse { get; } = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase) { "false" };

	/// <summary>Gets a collection of values that count as null (<see cref="DBNull.Value"/>).</summary>
	public ICollection<string> TreatAsNull { get; } = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);

	/// <summary>Gets a collection of values that count as <see langword="true"/> when evaluating booleans.</summary>
	public ICollection<string> TreatAsTrue { get; } = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase) { "true" };
	#endregion

	#region Public Indexers

	/// <summary>Gets the <see cref="CsvRow"/> at the specified index.</summary>
	/// <param name="index">The index.</param>
	/// <value>The <see cref="CsvRow"/>.</value>
	/// <returns>The row at the specified index.</returns>
	public CsvRow this[int index] => this.rows[index];
	#endregion

	#region Public Methods

	/// <summary>Adds the specified field values.</summary>
	/// <param name="fields">The field values, converted to strings using the default ToString() method for the object.</param>
	/// <returns>The CsvRow that was added.</returns>
	public CsvRow Add(IEnumerable<object?> fields)
	{
		ArgumentNullException.ThrowIfNull(fields);
		List<string> list = [];
		foreach (var item in fields)
		{
			list.Add(item is null
				? string.Empty
				: item.ToString() ?? string.Empty);
		}

		return this.Add(list);
	}

	/// <summary>Adds the specified field values.</summary>
	/// <param name="fields">The field values.</param>
	/// <returns>The CsvRow that was added.</returns>
	public CsvRow Add(params string[] fields) => this.Add(fields as IEnumerable<string>);

	/// <summary>Adds the specified field values.</summary>
	/// <param name="fields">The field values.</param>
	/// <returns>The CsvRow that was added.</returns>
	public CsvRow Add(IEnumerable<string> fields)
	{
		ArgumentNullException.ThrowIfNull(fields);
		var row = new CsvRow(this, fields);
		this.rows.Add(row);
		return row;
	}

	/// <summary>Adds a header with the specified field names. Existing header, if any, will be replaced.</summary>
	/// <param name="fieldNames">The field names. Set to <see langword="null"/> or an empty list to clear the header.</param>
	/// <remarks>There is no check for duplicate column names. These are allowed, though only the first will be caught by <see cref="NameMap"/>. Any <see langword="null"/> values in the list will be converted to empty strings.</remarks>
	public void AddHeader(IEnumerable<string>? fieldNames)
	{
		this.header.Clear();
		this.nameMap.Clear();
		if (fieldNames is null)
		{
			return;
		}

		var index = 0;
		foreach (var fieldName in fieldNames)
		{
			var trimmed = fieldName is null
				? string.Empty
				: this.AutoTrim
					? fieldName.Trim()
					: fieldName;
			this.header.Add(trimmed);
			this.nameMap.TryAdd(trimmed, index);
			index++;
		}
	}

	/// <summary>Adds a header with the specified field names. Existing header, if any, will be replaced.</summary>
	/// <param name="fieldNames">The field names.</param>
	public void AddHeader(params string[] fieldNames) => this.AddHeader((IEnumerable<string>)fieldNames);

	/// <summary>Removes all items from the file and, optionally, clears the header.</summary>
	public void Clear() => this.Clear(true);

	/// <summary>Removes all items from the file and, optionally, clears the header.</summary>
	/// <param name="clearHeader">Whether or not to clear the header as well as the data rows.</param>
	public void Clear(bool clearHeader)
	{
		this.rows.Clear();
		if (clearHeader)
		{
			this.header.Clear();
			this.nameMap.Clear();
		}
	}

	/// <summary>Copies the rows of the file to an array, starting at a particular array index.</summary>
	/// <param name="array">The one-dimensional array that is the destination of the elements copied from collection. The array must have zero-based indexing.</param>
	/// <param name="arrayIndex">The zero-based index in <paramref name="array" /> at which copying begins.</param>
	public void CopyTo(CsvRow[] array, int arrayIndex) => this.rows.CopyTo(array, arrayIndex);

	/// <summary>Returns an enumerator that iterates through the collection.</summary>
	/// <returns>An enumerator that can be used to iterate through the collection.</returns>
	public IEnumerator<CsvRow> GetEnumerator() => this.rows.GetEnumerator();

	/// <summary>Inserts a row into the file at the specified index.</summary>
	/// <param name="index">The zero-based index at which <paramref name="fields" /> should be inserted.</param>
	/// <param name="fields">The fields to insert into the file.</param>
	public void Insert(int index, IEnumerable<string> fields)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(index, this.rows.Count);
		ArgumentNullException.ThrowIfNull(fields);
		this.rows.Insert(index, new CsvRow(this, fields));
	}

	/// <summary>Reads a CSV file and stores it internally, clearing out any previously loaded information.</summary>
	public void Load()
	{
		foreach (var row in this.ReadRows())
		{
			this.Add(row);
		}
	}

	/// <summary>Reads a single row from a <see cref="TextReader"/>.</summary>
	/// <param name="reader">The <see cref="TextReader"/> to read from.</param>
	/// <returns>A list of the field values as strings or null if the end of the file has been reached.</returns>
	public IReadOnlyList<string>? ReadFields(TextReader reader)
	{
		ArgumentNullException.ThrowIfNull(reader);
		if (reader.Peek() == -1)
		{
			return null;
		}

		// Field length *should* normally be the same length as the header, if there is one.
		var capacity = this.IncludeHeader
			? this.header.Count
			: 0;
		var fields = new List<string>(capacity);
		var endOfLine = false;
		do
		{
			var value = this.ReadField(reader, ref endOfLine);
			fields.Add(value);
		}
		while (!endOfLine);

		return fields;
	}

	/// <summary>Reads a single row from a <see cref="TextReader"/>.</summary>
	/// <param name="reader">The <see cref="TextReader"/> to read from.</param>
	/// <returns>A <see cref="CsvRow"/> with the field values or null if the end of the file has been reached. If names are provided but not enough fields are present to match the name count, the row will be padded with empty strings.</returns>
	public CsvRow? ReadRow(TextReader reader)
	{
		ArgumentNullException.ThrowIfNull(reader);
		var fields = this.ReadFields(reader);
		return fields is null
			? null
			: new CsvRow(this, fields);
	}

	/// <summary>Clears any existing information, then reads the file and returns an enumeration of <see cref="CsvRow"/>s.</summary>
	/// <returns>The <see cref="CsvRow"/>s from the file.</returns>
	public IEnumerable<CsvRow> ReadRows()
	{
		this.Clear(true);
		using StreamReader reader = new(this.FullPath, this.Encoding);
		for (var i = 0; i < this.SkipLines; i++)
		{
			reader.ReadLine();
		}

		if (this.IncludeHeader)
		{
			var headerFields = this.ReadFields(reader);
			if (headerFields is null)
			{
				yield break;
			}

			this.AddHeader(headerFields);
		}

		var row = this.ReadRow(reader);
		while (row is not null)
		{
			yield return row;
			row = this.ReadRow(reader);
		}
	}

	/// <summary>Removes the first occurrence of a specific row from the file.</summary>
	/// <param name="item">The row to remove from the file.</param>
	/// <returns><see langword="true"/> if <paramref name="item" /> was successfully removed from the file; otherwise, <see langword="false"/>. This method also returns <see langword="false"/> if <paramref name="item" /> is not found in the original file.</returns>
	public bool Remove(CsvRow item) => this.rows.Remove(item);

	/// <summary>Removes the row at the specified index.</summary>
	/// <param name="index">The zero-based index of the row to remove.</param>
	public void RemoveAt(int index)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
		this.rows.RemoveAt(index);
	}

	/// <summary>Removes a row based on an exact value match.</summary>
	/// <param name="values">The values to match.</param>
	/// <param name="removeCount">The maximum number of rows to remove. Use -1 to remove all matching rows.</param>
	/// <returns>True if one or more rows were removed.</returns>
	public bool RemoveByValue(IEnumerable<string> values, int removeCount = -1)
	{
		ArgumentNullException.ThrowIfNull(values);
		if (removeCount == 0)
		{
			return false;
		}

		var valueList = new List<string>();
		if (this.AutoTrim)
		{
			foreach (var value in values)
			{
				valueList.Add(value.Trim());
			}
		}
		else
		{
			valueList.AddRange(values);
		}

		var retval = false;
		var index = 0;
		while (index < this.Count)
		{
			var row = this[index];
			if (valueList.SequenceEqual(row, StringComparer.Ordinal))
			{
				retval = true;
				this.RemoveAt(index);
				if (removeCount > 0 && --removeCount == 0)
				{
					break;
				}
			}
			else
			{
				index++;
			}
		}

		return retval;
	}

	/// <summary>Saves a CSV file to the specified file with UTF-8 encoding.</summary>
	public void Save()
	{
		using FileStream fileStream = new(this.FullPath, FileMode.Create, FileAccess.Write, FileShare.None);
		using StreamWriter writeStream = new(fileStream, this.Encoding);
		this.WriteText(writeStream);
	}

	/// <summary>Updates the name of a single column in the header.</summary>
	/// <param name="oldName">The previous name of the column.</param>
	/// <param name="newName">The current name of the column.</param>
	/// <returns><see langword="true"/> if the request column name was updated; <see langword="false"/> if the column was not found.</returns>
	public bool UpdateColumnName(string oldName, string newName)
	{
		ArgumentNullException.ThrowIfNull(oldName);
		ArgumentNullException.ThrowIfNull(newName);
		if (this.AutoTrim)
		{
			oldName = oldName.Trim();
			newName = newName.Trim();
		}

		if (oldName.OrdinalEquals(newName) || this.nameMap.ContainsKey(newName))
		{
			return false;
		}

		if (!this.nameMap.TryGetValue(oldName, out var index))
		{
			return false;
		}

		this.header[index] = newName;
		this.nameMap.Remove(oldName);
		this.nameMap.Add(newName, index);
		return true;
	}

	/// <summary>Resets all TreatAs collections to their default values.</summary>
	public void UseDefaultTreatAs()
	{
		this.TreatAsFalse.Clear();
		this.TreatAsNull.Clear();
		this.TreatAsTrue.Clear();
		this.TreatAsFalse.Add("false");
		this.TreatAsTrue.Add("true");
	}

	/// <summary>Resets <see cref="TreatAsFalse"/> and <see cref="TreatAsTrue"/> to match PHP's filter_var() function. Specifically, in addition to the standard boolean "true/"false" values, "1", "on", and "yes" will be treated as true and "0", "off", "no", <see cref="string.Empty"/>, and <see langword="null"/> will be treated as false.</summary>
	public void UsePhpBooleans()
	{
		this.TreatAsFalse.Clear();
		this.TreatAsTrue.Clear();
		this.TreatAsFalse.AddRange("0", "off", "no", string.Empty);
		this.TreatAsTrue.AddRange("1", "on", "yes");
	}

	/// <summary>Writes a row to the specified <see cref="TextWriter"/> derivative.</summary>
	/// <param name="writer">The <see cref="TextWriter"/> derivative to write to.</param>
	/// <param name="row">The values for the row. This parameter allows for any string enumeration and may thus be either plain data or a <see cref="CsvRow"/>.</param>
	public void WriteRow(TextWriter writer, IEnumerable<string> row)
	{
		ArgumentNullException.ThrowIfNull(writer);
		ArgumentNullException.ThrowIfNull(row);
		this.InternalWriteRow(writer, row, 0, this.GetSpecialCharacters());
	}

	/// <summary>Writes the file to the specified <see cref="TextWriter"/> derivative.</summary>
	/// <param name="writer">The <see cref="TextWriter"/> to write to.</param>
	public void WriteText(TextWriter writer)
	{
		// We're allowing rows to be ragged internally, so figure out the highest column count and use that. If a header is specified, that always takes priority. Count could, of course, just be assumed from the first row, but even in a large list, the scan is very quick, so there's no reason not to.
		ArgumentNullException.ThrowIfNull(writer);
		var specialChars = this.GetSpecialCharacters();
		var columnCount = this.Count > 0
			? this.Max(row => row.Count)
			: 0;
		if (this.IncludeHeader && this.Header.Count != 0)
		{
			columnCount = Math.Max(columnCount, this.Header.Count);
			this.InternalWriteRow(writer, this.Header, columnCount, specialChars);
		}

		foreach (var row in this)
		{
			this.InternalWriteRow(writer, row, columnCount, specialChars);
		}
	}
	#endregion

	#region Interface Methods
	IEnumerator IEnumerable.GetEnumerator() => this.rows.GetEnumerator();
	#endregion

	#region Private Static Methods
	private static bool HasLeadingOrTrailingWhitespace(string value) =>
		value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]));
	#endregion

	#region Private Methods
	private char[] GetSpecialCharacters()
	{
		List<char> specialList = ['\n', '\r', '\u2028', '\u2029', this.FieldSeparator];
		if (this.EscapeCharacter.HasValue)
		{
			specialList.Add(this.EscapeCharacter.Value);
		}

		if (this.TextDelimiter.HasValue)
		{
			specialList.Add(this.TextDelimiter.Value);
		}

		return [.. specialList];
	}

	private void InternalWriteRow(TextWriter textWriter, IEnumerable<string?> row, int columnCount, char[] specialChars)
	{
		var fields = new List<string?>(columnCount == 0
			? row
			: row.Take(columnCount));
		if (fields.Count < columnCount)
		{
			fields.AddRange(Enumerable.Repeat(string.Empty, columnCount - fields.Count));
		}

		var first = true;
		foreach (var field in fields)
		{
			if (!first)
			{
				textWriter.Write(this.FieldSeparator);
			}

			first = false;

			var value = field switch
			{
				null => string.Empty,
				{ Length: 0 } => this.EmptyFieldText ?? string.Empty,
				_ => field
			};

			if (this.AlwaysDelimitFields ||
				HasLeadingOrTrailingWhitespace(value) ||
				value.IndexOfAny(specialChars) >= 0)
			{
				value = this.RewriteField(value);
			}

			textWriter.Write(value);
		}

		textWriter.WriteLine();
	}

	private string ReadField(TextReader reader, ref bool endOfLine)
	{
		StringBuilder field = new();
		var insideDelims = false;
		var outsideValue = true;
		var endOfField = false;
		var protectedLength = 0;

		while (!endOfField)
		{
			var readVal = reader.Read();
			if (readVal == -1)
			{
				endOfLine = true;
				break;
			}

			var character = (char)readVal;
			switch (character)
			{
				case '\n':
				case '\r':
				case '\u2028':
				case '\u2029':
					if (insideDelims)
					{
						field.Append(character);
						protectedLength = field.Length;
					}
					else
					{
						if (character == '\r' && reader.Peek() == '\n')
						{
							_ = reader.Read();
						}

						endOfField = true;
						endOfLine = true;
					}

					break;
				case var _ when character == this.TextDelimiter:
					if (!outsideValue && this.DoubleUpDelimiters && reader.Peek() == this.TextDelimiter)
					{
						_ = reader.Read();
						field.Append(this.TextDelimiter.Value);
						protectedLength = field.Length;
					}
					else
					{
						outsideValue = insideDelims;
						insideDelims = !insideDelims;
						protectedLength = field.Length;
					}

					break;
				case var _ when character == this.FieldSeparator:
					if (insideDelims)
					{
						outsideValue = false;
						field.Append(character);
						protectedLength = field.Length;
					}
					else
					{
						endOfField = true;
					}

					break;
				case var _ when character == this.EscapeCharacter:
					var readByte = reader.Read();
					outsideValue = readByte == -1;
					field.Append(readByte == -1 ? character : (char)readByte);
					protectedLength = field.Length;
					break;
				default:
					if (outsideValue)
					{
						if (!this.AutoTrim || !char.IsWhiteSpace(character))
						{
							outsideValue = false;
							field.Append(character);
							protectedLength = field.Length;
						}
					}
					else
					{
						field.Append(character);
						if (insideDelims || !char.IsWhiteSpace(character))
						{
							protectedLength = field.Length;
						}
					}

					break;
			}
		}

		if (this.AutoTrim && protectedLength < field.Length)
		{
			field.Length = protectedLength;
		}

		return field.ToString();
	}

	private string RewriteField(string field)
	{
		StringBuilder sb = new();
		if (this.TextDelimiter.HasValue)
		{
			var delim = this.TextDelimiter.Value;
			sb.Append(delim);
			foreach (var character in field)
			{
				if (character == delim)
				{
					if (this.DoubleUpDelimiters)
					{
						sb.Append(delim, 2);
					}
					else
					{
						if (this.EscapeCharacter.HasValue)
						{
							sb.Append(this.EscapeCharacter.Value);
						}

						sb.Append(delim);
					}
				}
				else if (character == this.EscapeCharacter)
				{
					sb.Append(this.EscapeCharacter.Value, 2);
				}
				else
				{
					sb.Append(character);
				}
			}

			sb.Append(delim);
		}
		else
		{
			foreach (var character in field)
			{
				if (character == this.EscapeCharacter ||
					character == this.FieldSeparator ||
					character is '\n' or '\r' or '\u2028' or '\u2029')
				{
					if (this.EscapeCharacter.HasValue)
					{
						sb.Append(this.EscapeCharacter.Value);
					}

					sb.Append(character);
				}
				else
				{
					sb.Append(character);
				}
			}
		}

		return sb.ToString();
	}
	#endregion
}