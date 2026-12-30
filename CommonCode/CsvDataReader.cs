namespace RobinHood70.CommonCode;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using RobinHood70.CommonCode.Properties;

/// <summary>Reads a CSV or similar file.</summary>
/// <remarks>This class is intended to read through a file in a forward-only fashion.</remarks>
public class CsvDataReader : IDataReader
{
	#region Fields
	private readonly StringBuilder fieldBuffer = new(); // Prevents constant re-allocation
	private readonly List<string> header = [];
	private readonly bool lfInNewLines;
	private readonly Dictionary<string, int> nameMap;
	private readonly TextReader reader;
	private List<string>? currentRow;
	private bool disposed;
	#endregion

	#region Constructors

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="fileName">The file to read.</param>
	public CsvDataReader(string fileName)
		: this(fileName, new CsvReaderOptions())
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="fileName">The file to read.</param>
	/// <param name="options">The configuration options that control how the CSV is interpreted.</param>
	public CsvDataReader(string fileName, CsvReaderOptions options)
		: this(fileName, CreateFileReader(fileName, options), options)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="stream">The <see cref="Stream"/> to read.</param>
	public CsvDataReader(Stream stream)
		: this(stream, new CsvReaderOptions())
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="stream">The <see cref="Stream"/> to read.</param>
	/// <param name="options">The configuration options that control how the CSV is interpreted.</param>
	public CsvDataReader(Stream stream, CsvReaderOptions options)
		: this(string.Empty, CreateStreamReader(stream, options), options)
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="reader">The <see cref="TextReader"/> to read.</param>
	public CsvDataReader(TextReader reader)
		: this(string.Empty, reader, new CsvReaderOptions())
	{
	}

	/// <summary>Initializes a new instance of the <see cref="CsvDataReader"/> class.</summary>
	/// <param name="reader">The <see cref="TextReader"/> to read.</param>
	/// <param name="options">The configuration options that control how the CSV is interpreted.</param>
	public CsvDataReader(TextReader reader, CsvReaderOptions options)
		: this(string.Empty, reader, options)
	{
	}

	private CsvDataReader(string fileName, TextReader reader, CsvReaderOptions options)
	{
		ArgumentNullException.ThrowIfNull(reader);
		ArgumentNullException.ThrowIfNull(options);
		options.Validate();
		this.FileName = fileName;
		this.Options = options;
		this.lfInNewLines = options.NewLines.Contains('\n');
		this.nameMap = new Dictionary<string, int>(options.Comparer);
		this.reader = reader;
		this.SetupReader();
	}
	#endregion

	#region Public Properties

	/// <summary>Gets the encoding found in the file after examining the byte order mark.</summary>
	/// <remarks>If the underlying stream is a <see cref="StreamReader"/>, this is checked eagerly (unlike StreamReader itself) and should always be accurate. For any other stream type, it will return <see langword="null"/>.</remarks>
	public Encoding? CurrentEncoding => this.reader is StreamReader sr ? sr.CurrentEncoding : null;

	/// <summary>Gets the name of the file specified in the constructor. If this is an empty string, a <see cref="Stream"/> is being used.</summary>
	public string FileName { get; }

	/// <summary>Gets the header row.</summary>
	/// <value>The header row, or an empty list if there is no current header row.</value>
	public IReadOnlyList<string> Header => this.header;

	/// <summary>Gets the map of field names to indices.</summary>
	public IReadOnlyDictionary<string, int> NameMap => this.nameMap;

	/// <summary>Gets the configuration options that control how the file is read.</summary>
	public CsvReaderOptions Options { get; }
	#endregion

	#region IDataReader-Exclusive Properties

	/// <inheritdoc/>
	public int Depth => 0;

	/// <inheritdoc/>
	public bool IsClosed { get; private set; }

	/// <inheritdoc/>
	public int RecordsAffected => 0;
	#endregion

	#region IDataRecord Properties

	/// <inheritdoc/>
	public int FieldCount
	{
		get
		{
			this.CheckClosed();
			return this.currentRow?.Count ?? this.header.Count;
		}
	}
	#endregion

	#region Public Indexers

	/// <inheritdoc/>
	public object this[string name] => this.GetValidRow()[this.GetOrdinal(name)];

	/// <inheritdoc/>
	public object this[int i] => this.GetValidRow()[i];
	#endregion

	#region Public Static Methods

	/// <summary>Creates a new <see cref="CsvDataReader"/> using the provided text.</summary>
	/// <param name="csv">The text to use.</param>
	/// <returns>A new <see cref="CsvDataReader"/> to read through the text.</returns>
	public static CsvDataReader FromText(string csv) => FromText(csv, new CsvReaderOptions());

	/// <summary>Creates a new <see cref="CsvDataReader"/> using the provided text.</summary>
	/// <param name="csv">The text to use.</param>
	/// <param name="options">The CSV options.</param>
	/// <returns>A new <see cref="CsvDataReader"/> to read through the text.</returns>
	public static CsvDataReader FromText(string csv, CsvReaderOptions options)
	{
		ArgumentNullException.ThrowIfNull(csv);
		ArgumentNullException.ThrowIfNull(options);
		var sr = new StringReader(csv);
		return new CsvDataReader(sr, options);
	}
	#endregion

	#region Public Methods

	/// <summary>Allows the caller to alter the header names or set them for convenience if <see cref="CsvReaderOptions.HasHeaderRow"/> is <see langword="false"/>.</summary>
	/// <param name="header">The new header names.</param>
	/// <exception cref="InvalidOperationException">Thrown when the list contains duplicate values.</exception>
	/// <remarks>Any <see langword="null"/> values in the list will be converted to empty strings. Note these are also subject to exceptions caused by duplicate field names.</remarks>
	public void UpdateHeader(IReadOnlyList<string?>? header)
	{
		header ??= [];
		var trimmedHeader = new List<string>(header.Count);
		var trimmedMap = new Dictionary<string, int>(header.Count, this.Options.Comparer);
		var index = 0;
		foreach (var fieldName in header)
		{
			var trimmed = fieldName is null
				? string.Empty
				: this.Options.AutoTrim
					? fieldName.Trim()
					: fieldName;
			if (!trimmedMap.TryAdd(trimmed, index))
			{
				throw new InvalidOperationException(Globals.CurrentCulture(Resources.DuplicateFieldName, fieldName));
			}

			trimmedHeader.Add(trimmed);
			index++;
		}

		this.header.Clear();
		this.header.AddRange(trimmedHeader);
		this.nameMap.Clear();
		this.nameMap.AddRange(trimmedMap);
	}
	#endregion

	#region IDataReader-Exclusive Methods

	/// <inheritdoc/>
	public void Close()
	{
		this.reader.Close();
		this.currentRow = null;
		this.IsClosed = true;
	}

	/// <inheritdoc/>
	public DataTable? GetSchemaTable()
	{
		this.CheckClosed();

		// If headers aren't known yet (e.g., headerless CSV before first Read() or empty CSV), throw InvalidOperationException.
		if (this.header.Count == 0)
		{
			throw new InvalidOperationException("Schema is not available before reading data.");
		}

		var table = new DataTable("SchemaTable");
		table.Columns.Add(SchemaTableColumn.ColumnName, typeof(string));
		table.Columns.Add(SchemaTableColumn.ColumnOrdinal, typeof(int));
		table.Columns.Add(SchemaTableColumn.ColumnSize, typeof(int));
		table.Columns.Add(SchemaTableColumn.DataType, typeof(Type));
		table.Columns.Add(SchemaTableColumn.AllowDBNull, typeof(bool));

		for (var i = 0; i < this.header.Count; i++)
		{
			var row = table.NewRow();
			row[SchemaTableColumn.ColumnName] = this.header[i];
			row[SchemaTableColumn.ColumnOrdinal] = i;
			row[SchemaTableColumn.ColumnSize] = -1; // Standard ADO.NET convention for unbounded text
			row[SchemaTableColumn.DataType] = typeof(string);
			row[SchemaTableColumn.AllowDBNull] = true;
			table.Rows.Add(row);
		}

		return table;
	}

	/// <inheritdoc/>
	public bool NextResult() => throw new NotSupportedException();

	/// <inheritdoc/>
	public bool Read()
	{
		this.CheckClosed();
		this.currentRow = this.ReadFields();
		if (this.currentRow is null)
		{
			this.Close();
			return false;
		}

		return true;
	}
	#endregion

	#region IDataRecord Methods

	/// <inheritdoc/>
	[SuppressMessage("Style", "IDE0046:Convert to conditional expression", Justification = "Easier to read.")]
	public bool GetBoolean(int i)
	{
		var field = this.GetValidField(i);
		if (this.Options.TreatAsTrue.Contains(field))
		{
			return true;
		}

		if (this.Options.TreatAsFalse.Contains(field))
		{
			return false;
		}

		throw new InvalidCastException();
	}

	/// <inheritdoc/>
	public byte GetByte(int i) => this.ParseField<byte>(i);

	/// <inheritdoc/>
	public long GetBytes(int i, long fieldOffset, byte[]? buffer, int bufferoffset, int length)
	{
		byte[] data;
		var field = this.GetValidField(i);
		try
		{
			// While slower, we do the full decode even if buffer is null in order to validate the field data.
			data = Convert.FromBase64String(field);
		}
		catch (FormatException ex)
		{
			throw new InvalidCastException(Resources.InvalidBase64, ex);
		}

		if (buffer is null)
		{
			return data.Length;
		}

		ArgumentOutOfRangeException.ThrowIfNegative(fieldOffset);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(fieldOffset, int.MaxValue);
		ArgumentOutOfRangeException.ThrowIfNegative(bufferoffset);
		ArgumentOutOfRangeException.ThrowIfNegative(length);
		if (length > buffer.Length - bufferoffset)
		{
			throw new ArgumentException(Resources.BufferTooSmall, nameof(buffer));
		}

		if (fieldOffset >= data.Length || length == 0)
		{
			return 0;
		}

		var iFieldOffset = (int)fieldOffset;
		var available = data.Length - iFieldOffset;
		var toCopy = Math.Min(length, available);
		Array.Copy(data, iFieldOffset, buffer, bufferoffset, toCopy);
		return toCopy;
	}

	/// <inheritdoc/>
	public char GetChar(int i) => this.ParseField<char>(i);

	/// <inheritdoc/>
	public long GetChars(int i, long fieldoffset, char[]? buffer, int bufferoffset, int length)
	{
		var field = this.GetValidField(i);
		if (buffer is null)
		{
			return field.Length;
		}

		ArgumentOutOfRangeException.ThrowIfNegative(fieldoffset);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(fieldoffset, int.MaxValue);
		ArgumentOutOfRangeException.ThrowIfNegative(bufferoffset);
		ArgumentOutOfRangeException.ThrowIfNegative(length);
		if (length > buffer.Length - bufferoffset)
		{
			throw new ArgumentException(Resources.BufferTooSmall, nameof(buffer));
		}

		if (fieldoffset >= field.Length || length == 0)
		{
			return 0;
		}

		var iFieldOffset = (int)fieldoffset;
		var available = field.Length - iFieldOffset;
		var toCopy = Math.Min(length, available);
		field.CopyTo(iFieldOffset, buffer, bufferoffset, toCopy);
		return toCopy;
	}

	/// <inheritdoc/>
	public IDataReader GetData(int i) => throw new NotSupportedException();

	/// <inheritdoc/>
	public string GetDataTypeName(int i)
	{
		this.CheckClosed();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.FieldCount);
		return nameof(String);
	}

	/// <inheritdoc/>
	public DateTime GetDateTime(int i) => this.ParseField<DateTime>(i);

	/// <inheritdoc/>
	public decimal GetDecimal(int i) => this.ParseField<decimal>(i);

	/// <inheritdoc/>
	public double GetDouble(int i) => this.ParseField<double>(i);

	/// <inheritdoc/>
	[return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)]
	public Type GetFieldType(int i)
	{
		this.CheckClosed();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.FieldCount);
		return typeof(string);
	}

	/// <inheritdoc/>
	public float GetFloat(int i) => this.ParseField<float>(i);

	/// <inheritdoc/>
	public Guid GetGuid(int i) => this.ParseField<Guid>(i);

	/// <inheritdoc/>
	public short GetInt16(int i) => this.ParseField<short>(i);

	/// <inheritdoc/>
	public int GetInt32(int i) => this.ParseField<int>(i);

	/// <inheritdoc/>
	public long GetInt64(int i) => this.ParseField<long>(i);

	/// <inheritdoc/>
	public string GetName(int i)
	{
		this.CheckClosed();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.FieldCount);
		return i < this.header.Count
			? this.header[i]
			: "Column" + i.ToString(this.Options.FormatProvider);
	}

#pragma warning disable CA2201, MA0012, S112 // Required by the IDataRecord.GetOrdinal contract.
	/// <inheritdoc/>
	public int GetOrdinal(string name)
	{
		this.CheckClosed();
		ArgumentNullException.ThrowIfNull(name);
		return this.NameMap.TryGetValue(name, out var index)
			? index
			: throw new IndexOutOfRangeException(Globals.CurrentCulture(Resources.FieldNotFound, name));
	}
#pragma warning restore CA2201, MA0012, S112

	/// <inheritdoc/>
	public string GetString(int i) => this.GetValidField(i);

	/// <inheritdoc/>
	public object GetValue(int i)
	{
		var row = this.GetValidRow();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, row.Count);
		return this.Options.TreatAsNull.Contains(row[i])
			? DBNull.Value
			: row[i];
	}

	/// <inheritdoc/>
	public int GetValues(object[] values)
	{
		ArgumentNullException.ThrowIfNull(values);
		var row = this.GetValidRow();
		var count = Math.Min(values.Length, row.Count);
		for (var i = 0; i < count; i++)
		{
			var rowValue = row[i];
			values[i] = this.Options.TreatAsNull.Contains(rowValue)
				? DBNull.Value
				: rowValue;
		}

		return count;
	}

	/// <inheritdoc/>
	public bool IsDBNull(int i)
	{
		var row = this.GetValidRow();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, row.Count);
		return this.Options.TreatAsNull.Contains(row[i]);
	}
	#endregion

	#region IDisposable Methods

	/// <summary>Releases all resources used by the current <see cref="CsvDataReader"/>. Note that this includes disposing of any streams passed in the constructor.</summary>
	/// <remarks>Calling this method allows the resources to be released and suppresses finalization of the current
	/// instance.</remarks>
	public void Dispose()
	{
		this.Dispose(true);
		GC.SuppressFinalize(this);
	}
	#endregion

	#region Protected Virtual Methods

	/// <summary>Releases resources used by the current <see cref="CsvDataReader"/>.</summary>
	/// <param name="disposing"><see langword="true"/> to release both managed and unmanaged resources, including any streams passed in the constructor; <see langword="false"/> to release only unmanaged resources.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (!this.disposed)
		{
			if (disposing)
			{
				this.Close();
				this.reader.Dispose();
			}

			this.disposed = true;
		}
	}
	#endregion

	#region Private Static Methods
	private static StreamReader CreateFileReader(string fileName, CsvReaderOptions options)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
		ArgumentNullException.ThrowIfNull(options);
		options.Validate();
		var sequentialReadOptions = new FileStreamOptions()
		{
			Mode = FileMode.Open,
			Access = FileAccess.Read,
			Share = FileShare.Read,
			Options = FileOptions.SequentialScan,
			BufferSize = 64 * 1024
		};

		return new StreamReader(
			path: fileName,
			encoding: options.Encoding,
			detectEncodingFromByteOrderMarks: true,
			options: sequentialReadOptions);
	}

	private static StreamReader CreateStreamReader(Stream stream, CsvReaderOptions options)
	{
		ArgumentNullException.ThrowIfNull(stream);
		ArgumentNullException.ThrowIfNull(options);
		options.Validate();
		return new StreamReader(
			stream,
			options.Encoding,
			detectEncodingFromByteOrderMarks: true,
			bufferSize: -1);
	}
	#endregion

	#region Private Methods
	private void CheckClosed([CallerMemberName] string caller = "")
	{
		ObjectDisposedException.ThrowIf(this.disposed, this);
		if (this.IsClosed)
		{
			throw new InvalidOperationException($"Invalid attempt to call {caller} when the reader is closed.");
		}
	}

	private string GetValidField(int i)
	{
		var row = this.GetValidRow();
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, row.Count);
		var field = row[i];
		return this.Options.TreatAsNull.Contains(field)
			? throw new InvalidCastException()
			: field;
	}

	private List<string> GetValidRow()
	{
		this.CheckClosed();
		return this.currentRow ?? throw new InvalidOperationException("Invalid attempt to read when no data is present.");
	}

	private T ParseField<T>(int i)
		where T : struct, ISpanParsable<T> =>
	T.TryParse(this.GetValidField(i), this.Options.FormatProvider, out var retval)
		? retval
		: throw new InvalidCastException();

	private string ReadField(ref bool endOfLine)
	{
		var field = this.fieldBuffer;
		field.Clear();
		var insideDelims = false;
		var outsideValue = true;
		var endOfField = false;
		var protectedLength = 0;

		while (!endOfField)
		{
			var readVal = this.reader.Read();
			if (readVal == -1)
			{
				endOfLine = true;
				break;
			}

			var ch = (char)readVal;
			if (this.Options.NewLines.Contains(ch))
			{
				if (insideDelims)
				{
					field.Append(ch);
					protectedLength = field.Length;
				}
				else
				{
					if (ch == '\r' && this.lfInNewLines && this.reader.Peek() == '\n')
					{
						_ = this.reader.Read();
					}

					endOfField = true;
					endOfLine = true;
				}
			}
			else
			{
				switch (ch)
				{
					case var _ when ch == this.Options.TextDelimiter:
						if (insideDelims && this.Options.DoubleUpDelimiters && this.reader.Peek() == this.Options.TextDelimiter)
						{
							_ = this.reader.Read();
							field.Append(this.Options.TextDelimiter.Value);
							protectedLength = field.Length;
						}
						else
						{
							outsideValue = insideDelims;
							insideDelims = !insideDelims;
							protectedLength = field.Length;
						}

						break;
					case var _ when ch == this.Options.FieldSeparator:
						if (insideDelims)
						{
							outsideValue = false;
							field.Append(ch);
							protectedLength = field.Length;
						}
						else
						{
							endOfField = true;
						}

						break;
					case var _ when ch == this.Options.EscapeCharacter:
						var readByte = this.reader.Read();
						outsideValue = readByte == -1;
						field.Append(readByte == -1 ? ch : (char)readByte);
						protectedLength = field.Length;
						break;
					default:
						if (outsideValue)
						{
							if (!this.Options.AutoTrim || !char.IsWhiteSpace(ch))
							{
								outsideValue = false;
								field.Append(ch);
								protectedLength = field.Length;
							}
						}
						else
						{
							field.Append(ch);
							if (insideDelims || !char.IsWhiteSpace(ch))
							{
								protectedLength = field.Length;
							}
						}

						break;
				}
			}
		}

		if (this.Options.AutoTrim && protectedLength < field.Length)
		{
			field.Length = protectedLength;
		}

		return field.ToString();
	}

	private List<string>? ReadFields()
	{
		if (this.reader.Peek() is var peek && peek == -1)
		{
			return null;
		}

		var ch = (char)peek;
		while (ch == this.Options.CommentMarker || (this.Options.IgnoreBlankLines && this.Options.NewLines.Contains(ch)))
		{
			this.SkipLine();
			peek = this.reader.Peek();
			if (peek == -1)
			{
				return null;
			}

			ch = (char)peek;
		}

		// Field length *should* normally be the same length as the header, if there is one.
		var fields = new List<string>(this.header.Count);
		var endOfLine = false;
		do
		{
			var value = this.ReadField(ref endOfLine);
			fields.Add(value);
		}
		while (!endOfLine);

		return fields;
	}

	private void SetupReader()
	{
		if (this.Options.SkipLines == 0 && !this.Options.HasHeaderRow)
		{
			// Reads from stream even if nothing else does it below so CurrentEncoding is always accurate.
			_ = this.reader.Peek();
		}

		for (var i = 0; i < this.Options.SkipLines; i++)
		{
			this.SkipLine();
		}

		if (this.Options.HasHeaderRow && this.ReadFields() is IReadOnlyList<string> tryHeader)
		{
			this.UpdateHeader(tryHeader);
		}
	}

	private void SkipLine()
	{
		var ch = this.reader.Read();
		if (ch == -1)
		{
			return;
		}

		while (ch != -1)
		{
			if (this.Options.NewLines.Contains((char)ch))
			{
				// If either \n or \r are not in NewLines, this will fail, so it's safe to hard code those values.
				if (ch == '\r' && this.lfInNewLines && this.reader.Peek() == '\n')
				{
					_ = this.reader.Read();
				}

				return;
			}

			ch = this.reader.Read();
		}
	}
	#endregion
}