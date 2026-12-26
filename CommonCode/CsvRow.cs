namespace RobinHood70.CommonCode;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using RobinHood70.CommonCode.Properties;

/// <summary>Represents a single row in a <see cref="CsvFile"/>.</summary>
/// <remarks>Once created, the number of values in a row may not be changed.</remarks>
public sealed class CsvRow : IReadOnlyList<string>, IDataRecord
{
	#region Fields
	private readonly List<string> fields;
	private readonly CsvFile reader;
	#endregion

	#region Constructors
	internal CsvRow(CsvFile reader, IEnumerable<string> fields)
	{
		this.reader = reader;
		this.fields = new List<string>(reader.NameMap.Count);
		this.fields.AddRange(fields);
		var missing = reader.NameMap.Count - this.fields.Count;
		if (missing > 0)
		{
			this.fields.AddRange(Enumerable.Repeat(string.Empty, missing));
		}
	}
	#endregion

	#region Public Properties

	/// <summary>Gets the number of fields in the row.</summary>
	/// <remarks>This is an alias of <see cref="FieldCount"/> kept both for backwards compatibility and because it's the more intuitive name given how many other interfaces use it.</remarks>
	public int Count => this.FieldCount;

	/// <summary>Gets the number of fields in the row.</summary>
	public int FieldCount => this.fields.Count;
	#endregion

	#region Public Indexers

	/// <summary>Gets or sets the field (as a <see cref="string"/>) at the specified index.</summary>
	/// <param name="i">The index of the field.</param>
	/// <returns>The field value, formatted as a <see cref="string"/>.</returns>
	public string this[int i]
	{
		get => this.fields[i];
		set => this.fields[i] = value;
	}

	object IDataRecord.this[int i] => this.GetValue(i);

	/// <summary>Gets or sets the <see cref="string"/> with the specified field name.</summary>
	/// <param name="name">Name of the field.</param>
	/// <returns>The field value, formatted as a <see cref="string"/>.</returns>
	/// <exception cref="KeyNotFoundException">Thrown when there are no columns with the provided field name.</exception>
	public string this[string name]
	{
		get => this.reader.NameMap.TryGetValue(name, out var index) ? this.fields[index] : throw new KeyNotFoundException();
		set
		{
			if (!this.reader.NameMap.TryGetValue(name, out var index))
			{
				throw new KeyNotFoundException();
			}

			this.fields[index] = value;
		}
	}

	object IDataRecord.this[string name] => this.GetValue(this.GetOrdinal(name));
	#endregion

	#region Public Methods

	/// <inheritdoc/>
	[SuppressMessage("Style", "IDE0046:Convert to conditional expression", Justification = "Easier to read.")]
	public bool GetBoolean(int i)
	{
		var field = this.GetValidatedField(i);
		if (this.reader.TreatAsTrue.Contains(field))
		{
			return true;
		}

		if (this.reader.TreatAsFalse.Contains(field))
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
		var field = this.GetValidatedField(i);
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
	public char GetChar(int i) => char.TryParse(this.GetValidatedField(i), out var retval)
		? retval
		: throw new InvalidCastException();

	/// <inheritdoc/>
	public long GetChars(int i, long fieldoffset, char[]? buffer, int bufferoffset, int length)
	{
		var field = this.GetValidatedField(i);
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
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.fields.Count);
		return nameof(String);
	}

	/// <inheritdoc/>
	public DateTime GetDateTime(int i) => DateTime.TryParse(this.GetValidatedField(i), this.reader.FormatProvider, out var retval)
		? retval
		: throw new InvalidCastException();

	/// <inheritdoc/>
	public decimal GetDecimal(int i) => this.ParseField<decimal>(i);

	/// <inheritdoc/>
	public double GetDouble(int i) => this.ParseField<double>(i);

	/// <summary>Returns an enumerator that iterates through the collection.</summary>
	/// <returns>An enumerator that can be used to iterate through the collection.</returns>
	public IEnumerator<string> GetEnumerator() => this.fields.GetEnumerator();

	IEnumerator IEnumerable.GetEnumerator() => this.fields.GetEnumerator();

	/// <inheritdoc/>
	[return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)]
	public Type GetFieldType(int i)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.fields.Count);
		return typeof(string);
	}

	/// <inheritdoc/>
	public float GetFloat(int i) => this.ParseField<float>(i);

	/// <inheritdoc/>
	public Guid GetGuid(int i) => Guid.TryParse(this.GetValidatedField(i), out var retval)
		? retval
		: throw new InvalidCastException();

	/// <inheritdoc/>
	public short GetInt16(int i) => this.ParseField<short>(i);

	/// <inheritdoc/>
	public int GetInt32(int i) => this.ParseField<int>(i);

	/// <inheritdoc/>
	public long GetInt64(int i) => this.ParseField<long>(i);

	/// <inheritdoc/>
	public string GetName(int i)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(i);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(i, this.fields.Count);
		return this.reader.Header is null || i >= this.reader.Header.Count
			? "Column" + i.ToString(this.reader.FormatProvider)
			: this.reader.Header[i];
	}

#pragma warning disable CA2201, MA0012, S112 // Required by the IDataRecord.GetOrdinal contract.
	/// <inheritdoc/>
	public int GetOrdinal(string name) => this.reader.NameMap.TryGetValue(name, out var index)
		? index
		: throw new IndexOutOfRangeException(Globals.CurrentCulture(Resources.ColumnNotFound, name));
#pragma warning restore CA2201, MA0012, S112

	/// <inheritdoc/>
	public string GetString(int i) => this.GetValidatedField(i);

	/// <inheritdoc/>
	public object GetValue(int i) => this.IsDBNull(i)
		? DBNull.Value
		: this.fields[i];

	/// <inheritdoc/>
	public int GetValues(object[] values)
	{
		ArgumentNullException.ThrowIfNull(values);

		var count = Math.Min(values.Length, this.Count);
		for (var i = 0; i < count; i++)
		{
			values[i] = this.GetValue(i);
		}

		return count;
	}

	/// <inheritdoc/>
	public bool IsDBNull(int i) => this.reader.TreatAsNull.Contains(this.fields[i]);

	/// <summary>Returns a dictionary that maps field names to their corresponding values.</summary>
	/// <returns>An <see cref="IReadOnlyDictionary{TKey, TValue}"/> containing the field names as keys and their associated values as strings.</returns>
	/// <remarks>The dictionary is writable in order to allow the user to filter or otherwise modify it, however changes to it will not be reflected in the field values. In the event of a key conflict, only the first value will be included in the dictionary; other columns with the same name will be silently ignored.</remarks>
	public IDictionary<string, string> ToDictionary()
	{
		var nameMap = (Dictionary<string, int>)this.reader.NameMap;
		var dict = new Dictionary<string, string>(nameMap.Count, nameMap.Comparer);
		foreach (var (name, index) in this.reader.NameMap)
		{
			dict[name] = this.fields[index];
		}

		return dict;
	}

	/// <summary>Gets the field associated with the specified key.</summary>
	/// <param name="key">The key to search for.</param>
	/// <param name="value">The value, if the key was found.</param>
	/// <returns><see langword="true"/> if the key was found; otherwise, <see langword="false"/>.</returns>
	public bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
	{
		var retval = this.reader.NameMap.TryGetValue(key, out var index);
		value = retval
			? this.fields[index]
			: default;
		return retval;
	}
	#endregion

	#region Private Methods
	private string GetValidatedField(int i)
	{
		var field = this.fields[i];
		return this.reader.TreatAsNull.Contains(field)
			? throw new InvalidCastException()
			: field;
	}

	private T ParseField<T>(int i)
		where T : struct, ISpanParsable<T> =>
		T.TryParse(this.GetValidatedField(i), this.reader.FormatProvider, out var retval)
			? retval
			: throw new InvalidCastException();
	#endregion
}