namespace RobinHood70.CommonCode.Tests;

using System.IO;
using System.Text;

public class CsvDataReaderTests
{
	[Fact]
	public void Read_WithHeaderRow_ReadsColumnsAndValues()
	{
		using var stream = ToStream("Name,Age\nAlice,30\nBob,25");
		using var reader = new CsvDataReader(stream, null);

		Assert.Equal(2, reader.FieldCount);
		Assert.True(reader.Read());
		Assert.Equal("Alice", reader.GetString(0));
		Assert.Equal(30, reader.GetInt32(reader.GetOrdinal("Age")));
	}

	[Theory]
	[InlineData("\"quoted, comma\"", "quoted, comma")]
	[InlineData("\"doubled \"\"quote\"\"\"", "doubled \"quote\"")]
	[InlineData("  trimmed  ", "trimmed")]
	public void Read_HandlesEscapingAndTrimming(string input, string expected)
	{
		using var stream = ToStream(input);
		using var reader = new CsvDataReader(stream, new CsvReaderOptions { HasHeaderRow = false });

		Assert.True(reader.Read());
		Assert.Equal(expected, reader.GetString(0));
	}

	private static MemoryStream ToStream(string csv) =>
		new(Encoding.UTF8.GetBytes(csv));
}