namespace RobinHood70.CommonCode;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

// TODO: Implement IDataRecord on this class and IDataReader on CsvFile (with a few not supported).

/// <summary>Represents a single row in a <see cref="CsvFile"/>.</summary>
/// <remarks>Once created, the number of values in a row may not be changed.</remarks>
public sealed class CsvRow : IReadOnlyList<string>
{
	#region Fields
	private readonly IReadOnlyDictionary<string, int> nameMap;
	private readonly List<string> fields;
	#endregion

	#region Constructors
	internal CsvRow(IEnumerable<string> fields, IReadOnlyDictionary<string, int> nameMap)
	{
		ArgumentNullException.ThrowIfNull(fields);
		ArgumentNullException.ThrowIfNull(nameMap);
		this.fields = [.. fields];
		this.nameMap = nameMap;
		if (nameMap.Count > this.fields.Count)
		{
			this.fields.Capacity = nameMap.Count;
			this.fields.AddRange(new string[nameMap.Count - this.fields.Count]);
		}
	}
	#endregion

	#region Public Properties

	/// <summary>Gets the number of fields in the row.</summary>
	public int Count => this.fields.Count;
	#endregion

	#region Public Indexers

	/// <summary>Gets or sets the field (as a <see cref="string"/>) at the specified index.</summary>
	/// <param name="index">The index of the field.</param>
	/// <returns>The field value, formatted as a <see cref="string"/>.</returns>
	public string this[int index]
	{
		get => this.fields[index];
		set => this.fields[index] = value;
	}

	/// <summary>Gets or sets the <see cref="string"/> with the specified field name.</summary>
	/// <param name="fieldName">Name of the field.</param>
	/// <returns>The field value, formatted as a <see cref="string"/>.</returns>
	/// <exception cref="KeyNotFoundException">Thrown when there are no columns with the provided field name.</exception>
	public string this[string fieldName]
	{
		get => this.nameMap.TryGetValue(fieldName, out var index) ? this.fields[index] : throw new KeyNotFoundException();

		set
		{
			if (!this.nameMap.TryGetValue(fieldName, out var index))
			{
				throw new KeyNotFoundException();
			}

			this.fields[index] = value;
		}
	}
	#endregion

	#region Public Methods

	/// <summary>Returns an enumerator that iterates through the collection.</summary>
	/// <returns>An enumerator that can be used to iterate through the collection.</returns>
	public IEnumerator<string> GetEnumerator() => this.fields.GetEnumerator();

	IEnumerator IEnumerable.GetEnumerator() => this.fields.GetEnumerator();

	/// <summary>Returns a dictionary that maps field names to their corresponding values.</summary>
	/// <returns>An <see cref="IReadOnlyDictionary{TKey, TValue}"/> containing the field names as keys and their associated values as strings.</returns>
	/// <remarks>The dictionary is writable in order to allow the user to filter or otherwise modify it, however changes to it will not be reflected in the field values. Unnamed columns will be ignored in the resulting dictionary. In the event of a key conflict, only the first value will be included in the dictionary; other columns with the same name will be silently ignored.</remarks>
	public IDictionary<string, string> ToDictionary()
	{
		var dict = new Dictionary<string, string>(this.nameMap.Count, StringComparer.Ordinal);
		foreach (var (name, index) in this.nameMap)
		{
			if (name.Trim().Length != 0 && !dict.ContainsKey(name))
			{
				dict[name] = this.fields[index];
			}
		}

		return dict;
	}

	/// <summary>Gets the field associated with the specified key.</summary>
	/// <param name="key">The key to search for.</param>
	/// <param name="value">The value, if the key was found.</param>
	/// <returns><see langword="true"/> if the key was found; otherwise, <see langword="false"/>.</returns>
	public bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
	{
		var retval = this.nameMap.TryGetValue(key, out var index);
		value = retval
			? this.fields[index]
			: default;
		return retval;
	}
	#endregion
}