namespace RobinHood70.CommonCode.Tests;

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Xunit;

public sealed class CsvDataReaderTests
{
	#region Header & Metadata Tests

	[Fact]
	public void HeaderRow_PopulatesMetadataBeforeFirstRead()
	{
		using var reader = CsvDataReader.FromText("Id,Name,Score\n1,Alice,95.5");

		Assert.Equal(3, reader.FieldCount);
		Assert.Equal(["Id", "Name", "Score"], reader.Header);
		Assert.Equal("Id", reader.GetName(0));
		Assert.Equal(1, reader.GetOrdinal("Name"));
		Assert.Throws<IndexOutOfRangeException>(() => reader.GetOrdinal("Missing"));
	}

	[Fact]
	public void Headerless_ThrowsBeforeRead_GeneratesColumnNamesAfterRead()
	{
		var options = new CsvReaderOptions { HasHeaderRow = false };
		using var reader = CsvDataReader.FromText("1,Alice", options);

		Assert.Equal(0, reader.FieldCount);
		Assert.Throws<ArgumentOutOfRangeException>(() => reader.GetName(0));
		Assert.Throws<InvalidOperationException>(reader.GetSchemaTable);

		Assert.True(reader.Read());
		Assert.Equal(2, reader.FieldCount);
		Assert.Equal("Column0", reader.GetName(0));
		Assert.Equal("Column1", reader.GetName(1));
	}

	[Fact]
	public void UpdateHeader_DuplicateTrimmedName_ThrowsAndPreservesOriginalHeader()
	{
		using var reader = CsvDataReader.FromText("A,B\n1,2");

		Assert.Throws<InvalidOperationException>(() => reader.UpdateHeader(["X", " X "]));
		Assert.Equal(["A", "B"], reader.Header);
	}

	[Fact]
	public void GetSchemaTable_ReturnsExpectedColumns()
	{
		using var reader = CsvDataReader.FromText("Id,Name\n1,Alice");
		using var schema = reader.GetSchemaTable();

		Assert.NotNull(schema);
		Assert.Equal(2, schema.Rows.Count);
		Assert.Equal("Id", schema.Rows[0]["ColumnName"]);
		Assert.Equal(0, schema.Rows[0]["ColumnOrdinal"]);
		Assert.Equal(typeof(string), schema.Rows[0]["DataType"]);
	}

	#endregion

	#region Parsing & Options Tests

	[Theory]
	[InlineData("\"hello, world\"", "hello, world")]
	[InlineData("\"line1\nline2\"", "line1\nline2")]
	[InlineData("\"escaped \"\"quote\"\"\"", "escaped \"quote\"")]
	[InlineData("  padded  ", "padded")]
	public void Read_HandlesQuotesNewlinesAndTrimming(string csvField, string expected)
	{
		var options = new CsvReaderOptions { HasHeaderRow = false };
		using var reader = CsvDataReader.FromText(csvField, options);

		Assert.True(reader.Read());
		Assert.Equal(expected, reader.GetString(0));
	}

	[Fact]
	public void Read_SkipsHeaderLinesCommentsAndBlankLines()
	{
		const string csv = """
			Title Line to Skip
			# Comment before header
			Name,Value

			# Comment between rows
			Alpha,10

			# Trailing comment
			""";
		var options = new CsvReaderOptions
		{
			SkipLines = 1,
			CommentMarker = '#',
			IgnoreBlankLines = true
		};

		using var reader = CsvDataReader.FromText(csv, options);

		Assert.Equal(["Name", "Value"], reader.Header);
		Assert.True(reader.Read());
		Assert.Equal("Alpha", reader.GetString(0));
		Assert.Equal(10, reader.GetInt32(1));
		Assert.False(reader.Read());
		Assert.True(reader.IsClosed);
	}

	[Fact]
	public void Read_WithEscapeCharacter_ParsesEscapedDelimiters()
	{
		var options = new CsvReaderOptions
		{
			HasHeaderRow = false,
			DoubleUpDelimiters = false,
			EscapeCharacter = '\\'
		};

		using var reader = CsvDataReader.FromText("""\"quoted\",plain\,comma""", options);

		Assert.True(reader.Read());
		Assert.Equal("\"quoted\"", reader.GetString(0));
		Assert.Equal("plain,comma", reader.GetString(1));
	}

	#endregion

	#region Type Conversion & Null Handling Tests

	[Fact]
	public void TreatAsNull_ReturnsDBNullInGetValueAndThrowsInTypedGetters()
	{
		var options = new CsvReaderOptions { HasHeaderRow = false };
		options.TreatAsNull.Add("NULL");
		options.TreatAsNull.Add(string.Empty);

		using var reader = CsvDataReader.FromText("NULL,,42", options);
		Assert.True(reader.Read());

		Assert.True(reader.IsDBNull(0));
		Assert.Equal(DBNull.Value, reader.GetValue(0));
		Assert.Throws<InvalidCastException>(() => reader.GetString(0));
		Assert.Throws<InvalidCastException>(() => reader.GetInt32(1));

		var values = new object[3];
		Assert.Equal(3, reader.GetValues(values));
		Assert.Equal(DBNull.Value, values[0]);
		Assert.Equal(DBNull.Value, values[1]);
		Assert.Equal("42", values[2]);
	}

	[Fact]
	public void CultureAndPhpBooleans_ParseAsExpected()
	{
		var options = new CsvReaderOptions
		{
			HasHeaderRow = false,
			FormatProvider = CultureInfo.GetCultureInfo("de-DE")
		};
		options.UsePhpBooleans();

		using var reader = CsvDataReader.FromText("\"12,50\",yes,0", options);
		Assert.True(reader.Read());

		Assert.Equal(12.50m, reader.GetDecimal(0));
		Assert.True(reader.GetBoolean(1));
		Assert.False(reader.GetBoolean(2));
	}

	#endregion

	#region Lifecycle & Disposal Tests

	[Fact]
	public void Dispose_ClosesExternalStream()
	{
		using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Col1\nVal1"));
		var reader = new CsvDataReader(stream);
		Assert.True(reader.Read());

		reader.Dispose();

		Assert.True(reader.IsClosed);
		Assert.False(stream.CanRead);
		Assert.Throws<ObjectDisposedException>(() => reader.Read());
	}

	[Fact]
	public void Close_PreventsSubsequentReadsAndMetadataAccess()
	{
		using var reader = CsvDataReader.FromText("Col1\nVal1");
		reader.Close();

		Assert.True(reader.IsClosed);
		Assert.Throws<InvalidOperationException>(() => reader.Read());
		Assert.Throws<InvalidOperationException>(reader.GetSchemaTable);
		Assert.Throws<InvalidOperationException>(() => reader.GetOrdinal("Col1"));
	}

	#endregion

	#region Binary, Char Buffer & Validation Tests

	[Fact]
	public void GetBytes_DecodesBase64AndSupportsChunkedReads()
	{
		byte[] original = [10, 20, 30, 40, 50];
		var base64 = Convert.ToBase64String(original);
		using var reader = CsvDataReader.FromText(base64, new CsvReaderOptions { HasHeaderRow = false });

		Assert.True(reader.Read());
		Assert.Equal(5, reader.GetBytes(0, 0, null, 0, 0));

		var buffer = new byte[3];
		var read = reader.GetBytes(0, 2, buffer, 0, 3);
		Assert.Equal(3, read);
		Assert.Equal([30, 40, 50], buffer);
	}

	[Fact]
	public void GetBytes_InvalidBase64_ThrowsInvalidCastException()
	{
		using var reader = CsvDataReader.FromText("not-valid-base64!", new CsvReaderOptions { HasHeaderRow = false });
		Assert.True(reader.Read());

		Assert.Throws<InvalidCastException>(() => reader.GetBytes(0, 0, null, 0, 0));
	}

	[Fact]
	public void GetChars_ReadsSubstringsIntoBuffer()
	{
		using var reader = CsvDataReader.FromText("HelloWorld", new CsvReaderOptions { HasHeaderRow = false });
		Assert.True(reader.Read());

		Assert.Equal(10, reader.GetChars(0, 0, null, 0, 0));

		var buffer = new char[5];
		var read = reader.GetChars(0, 5, buffer, 0, 5);
		Assert.Equal(5, read);
		Assert.Equal("World", new string(buffer));
	}

	[Fact]
	public void Options_ConflictingCharacters_ThrowsInvalidOperationException()
	{
		var sameDelimiter = new CsvReaderOptions { FieldSeparator = ',', TextDelimiter = ',' };
		var noEscape = new CsvReaderOptions { DoubleUpDelimiters = false, EscapeCharacter = null };

		Assert.Throws<InvalidOperationException>(sameDelimiter.Validate);
		Assert.Throws<InvalidOperationException>(noEscape.Validate);
	}

	[Fact]
	public void EmptyInput_ReturnsFalseOnFirstRead()
	{
		using var reader = CsvDataReader.FromText(string.Empty);

		Assert.Equal(0, reader.FieldCount);
		Assert.False(reader.Read());
		Assert.True(reader.IsClosed);
	}

	#endregion
}