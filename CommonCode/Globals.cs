namespace RobinHood70.CommonCode;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using RobinHood70.CommonCode.Properties;

#region Public Delegates

/// <summary>A strongly typed event handler delegate.</summary>
/// <typeparam name="TSender">The type of the sender.</typeparam>
/// <typeparam name="TEventArgs">The type of the event arguments.</typeparam>
/// <param name="sender">The sender.</param>
/// <param name="eventArgs">The event data.</param>
// From: http://stackoverflow.com/questions/1046016/event-signature-in-net-using-a-strong-typed-sender and http://msdn.microsoft.com/en-us/library/sx2bwtw7.aspx. Originally had a TEventArgs : EventArgs constraint, but mirroring EventHandler<TEventArgs>, I removed it.
[Serializable]
public delegate void StrongEventHandler<in TSender, in TEventArgs>(TSender sender, TEventArgs eventArgs);
#endregion

#region Public Enumerations

/// <summary>The hash type to return from the GetHash() functions.</summary>
public enum HashType
{
	/// <summary>Message Digest 5 (MD5) hash.</summary>
	Md5,

	/// <summary>Secure Hash Algorithm 1 (SHA1) hash.</summary>
	Sha1
}
#endregion

/// <summary>Global helper methods that are useful in a variety of scenarios.</summary>
public static class Globals
{
	#region Public Constants

	/// <summary>A good general time to abort Regex operations after.</summary>
	public const int DefaultGeneratedRegexTimeout = 5000;

	/// <summary>Constant text "Unknown" for times when localized text is unwanted/unavailable.</summary>
	public const string Unknown = "Unknown";
	#endregion

	#region Public Properties

	/// <summary>Gets a <see cref="TimeSpan"/> that is a good general time to abort Regex operations after.</summary>
	public static TimeSpan DefaultRegexTimeout { get; } = TimeSpan.FromMilliseconds(DefaultGeneratedRegexTimeout);
	#endregion

	#region Public Methods

	/// <summary>Throws an exception if the input value is null.</summary>
	/// <param name="name">The name of the parameter in the original method.</param>
	/// <exception cref="ArgumentNullException">Always thrown.</exception>
	/// <returns>An <see cref="ArgumentNullException"/> for the specified parameter name.</returns>
	public static ArgumentNullException ArgumentNull(string name) => new(name);

	/// <summary>A CompareTo function that returns null instead of zero.</summary>
	/// <typeparam name="T">The type of the values to compare.</typeparam>
	/// <param name="x">The first value.</param>
	/// <param name="y">The second value.</param>
	/// <returns><see langword="null"/> if the values are identical; otherwise, 1 or -1 as a normal <see cref="IComparable{T}.CompareTo"/> function would.</returns>
	/// <remarks>The purpose of this function is to allow simple comparisons of the form <c>x1.ChainedCompareTo(x2) ?? y1.ChainedCompareTo(y2) ?? 0</c>, such that each CompareTo falls through to the next one if the values are equal. The final value should always be zero in order to correctly return zero (instead of null) if all values are equal.</remarks>
	public static int? ChainedCompareTo<T>(T x, T y)
		where T : IComparable<T>
	{
		var retval = x.CompareTo(y);
		return retval == 0 ? null : retval;
	}

	/// <summary>Convenience method so that CurrentCulture and Invariant are all in the same class for both traditional and formattable strings, and are used the same way.</summary>
	/// <param name="text">The text to format.</param>
	/// <param name="value">The value of the parameter in the <paramref name="text" /> parameter.</param>
	/// <returns>The formatted text.</returns>
	public static string CurrentCulture(string text, object? value) => string.Format(CultureInfo.CurrentCulture, text, value);

	/// <summary>Convenience method so that CurrentCulture and Invariant are all in the same class for both traditional and formattable strings, and are used the same way.</summary>
	/// <param name="text">The text to format.</param>
	/// <param name="value1">The value of the first parameter in the <paramref name="text" /> parameter.</param>
	/// <param name="value2">The value of the second parameter in the <paramref name="text" /> parameter.</param>
	/// <returns>The formatted text.</returns>
	public static string CurrentCulture(string text, object? value1, object? value2) => string.Format(CultureInfo.CurrentCulture, text, value1, value2);

	/// <summary>Convenience method so that CurrentCulture and Invariant are all in the same class for both traditional and formattable strings, and are used the same way.</summary>
	/// <param name="text">The text to format.</param>
	/// <param name="firstValue">The first value of any parameters in the <paramref name="text"/>.</param>
	/// <param name="values">The values of any parameters in the <paramref name="text" /> parameter.</param>
	/// <returns>The formatted text.</returns>
	/// <remarks>The method signature is done this way because calling CurrentCulture with no parameters is nearly unintended, since no parameters require formatting. In the rare event where you're formatting a constant value according via CurrentCulture (e.g., <c>{ 1.0:2 }</c>), use the long-form <c>string.Format(CultureInfo.CurrentCulture, text)</c> to achieve the same effect.</remarks>
	public static string CurrentCulture(string text, object? firstValue, params object?[] values)
	{
		static string ManyValues(string text, object? firstValue, object?[] values)
		{
			List<object?>? combinedValues =
			[
				firstValue, .. values
			];

			return string.Format(CultureInfo.CurrentCulture, text, combinedValues);
		}

		ArgumentNullException.ThrowIfNull(values);
		return values.Length switch
		{
			0 => string.Format(CultureInfo.CurrentCulture, text, firstValue),
			1 => string.Format(CultureInfo.CurrentCulture, text, firstValue, values[0]),
			2 => string.Format(CultureInfo.CurrentCulture, text, firstValue, values[0], values[1]),
			_ => ManyValues(text, firstValue, values)
		};
	}

	/// <summary>Works around Uri.EscapeDataString's length limits.</summary>
	/// <param name="dataString">The string to escape.</param>
	/// <returns>The escaped string.</returns>
	public static string EscapeDataString(string dataString)
	{
		if (string.IsNullOrEmpty(dataString))
		{
			return dataString;
		}

		StringBuilder sb = new(dataString.Length * 2);
		var offset = 0;
		while (offset < dataString.Length)
		{
			var length = 65000;
			if ((offset + length) > dataString.Length)
			{
				length = dataString.Length - offset;
			}

			var chunk = dataString.Substring(offset, length);
			sb.Append(Uri.EscapeDataString(chunk));
			offset += length;
		}

		return sb.ToString();
	}

	/// <summary>Performs a standard comparison for nullable types and if both are non-null, returns the result of the check provided.</summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <param name="x">The value to compare.</param>
	/// <param name="y">The value to compare to.</param>
	/// <param name="nonNull">The value to return if both x and y are non-null.</param>
	/// <returns>A standard <see cref="IComparable.CompareTo(object?)"/> value.</returns>
	public static int GenericComparer<T>(T? x, T? y, Func<T, T, int> nonNull)
	{
		ArgumentNullException.ThrowIfNull(nonNull);
		return (x, y) switch
		{
			(not null, not null) => nonNull(x, y),
			(not null, null) => 1,
			(null, not null) => -1,
			_ => 0
		};
	}

	/// <summary>Attempts to figure out the culture associated with the language code, falling back progressively through parent languages.</summary>
	/// <param name="languageCode">The language code to try.</param>
	/// <returns>The nearest CultureInfo possible to the given <paramref name="languageCode"/> or CurrentCulture if nothing is found.</returns>
	public static CultureInfo GetCulture(string? languageCode)
	{
		// Try to figure out wiki culture; otherwise revert to CurrentCulture.
		if (!string.IsNullOrWhiteSpace(languageCode))
		{
			do
			{
				try
				{
					return new CultureInfo(languageCode);
				}
				catch (CultureNotFoundException)
				{
					var lastDash = languageCode.LastIndexOf('-', StringComparison.Ordinal);
					if (lastDash > -1)
					{
						languageCode = languageCode[..lastDash];
					}
				}
			}
			while (languageCode.Length > 0);
		}

		return CultureInfo.CurrentCulture;
	}

	/// <summary>Hashes a file using a caller-supplied scratch buffer to avoid per-file allocations.</summary>
	/// <param name="filePath">The full path to the file.</param>
	/// <param name="scratchBuffer">The buffer to use.</param>
	/// <param name="algorithm">The hash algorithm to use.</param>
	/// <returns>The hash string.</returns>
	/// <remarks>This method is adaptive, changing strategies when file size is larger than <paramref name="scratchBuffer"/>.</remarks>
	/// <exception cref="ArgumentException">Thrown when the scratch buffer is empty.</exception>
	public static string GetFileHash(string filePath, Span<byte> scratchBuffer, HashAlgorithmName algorithm)
	{
		ArgumentException.ThrowIfNullOrEmpty(filePath);
		if (scratchBuffer.IsEmpty)
		{
			throw new ArgumentException("Scratch buffer cannot be empty.", nameof(scratchBuffer));
		}

		using var handle = File.OpenHandle(
			filePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.Read,
			FileOptions.SequentialScan);

		// Small files
		var bytesRead = RandomAccess.Read(handle, scratchBuffer, fileOffset: 0);
		if (bytesRead < scratchBuffer.Length)
		{
			return GetHash(scratchBuffer[..bytesRead], algorithm);
		}

		// Large files
		using var hasher = IncrementalHash.CreateHash(algorithm);
		hasher.AppendData(scratchBuffer[..bytesRead]);

		long offset = bytesRead;
		while ((bytesRead = RandomAccess.Read(handle, scratchBuffer, offset)) > 0)
		{
			hasher.AppendData(scratchBuffer[..bytesRead]);
			offset += bytesRead;
		}

		Span<byte> hashBuffer = stackalloc byte[64];
		var hashLength = hasher.GetHashAndReset(hashBuffer);
		return Convert.ToHexStringLower(hashBuffer[..hashLength]);
	}

	/// <summary>Gets the requested type of hash for the byte data provided.</summary>
	/// <param name="buffer">The byte data.</param>
	/// <param name="algorithm">The hash algorithm to use.</param>
	/// <returns>The hash, represented as a <see cref="string"/>.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="algorithm"/> is neither Md5 nor Sha1.</exception>
	public static string GetHash(byte[] buffer, HashAlgorithmName algorithm)
	{
		ArgumentNullException.ThrowIfNull(buffer);
		return GetHash(buffer.AsSpan(), algorithm);
	}

#pragma warning disable CA5350 // Do Not Use Weak Cryptographic Algorithms
#pragma warning disable CA5351 // Do Not Use Broken Cryptographic Algorithms
	/// <summary>Gets the requested type of hash for the byte data provided.</summary>
	/// <param name="buffer">The data as a read-only span of bytes.</param>
	/// <param name="algorithm">The hash algorithm to use. This must be one of the HashAlgorithmName predefines (e.g., HashAlgorithmName.SHA1), not a named value.</param>
	/// <returns>The hash, represented as a <see cref="string"/>.</returns>
	public static string GetHash(ReadOnlySpan<byte> buffer, HashAlgorithmName algorithm)
	{
		// 64 bytes fits MD5 (16), SHA1 (20), SHA256/SHA3-256 (32), SHA384/SHA3-384 (48), and SHA512/SHA3-512 (64)
		Span<byte> hashBuffer = stackalloc byte[64];
		var bytesWritten = algorithm.Name switch
		{
			"MD5" => MD5.HashData(buffer, hashBuffer),
			"SHA1" => SHA1.HashData(buffer, hashBuffer),
			"SHA256" => SHA256.HashData(buffer, hashBuffer),
			"SHA384" => SHA384.HashData(buffer, hashBuffer),
			"SHA512" => SHA512.HashData(buffer, hashBuffer),
			"SHA3-256" => SHA3_256.HashData(buffer, hashBuffer),
			"SHA3-384" => SHA3_384.HashData(buffer, hashBuffer),
			"SHA3-512" => SHA3_512.HashData(buffer, hashBuffer),
			_ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
		};

		return Convert.ToHexStringLower(hashBuffer[..bytesWritten]);
	}

	/// <summary>Gets the requested type of hash for the byte data provided.</summary>
	/// <param name="stream">The stream data.</param>
	/// <param name="algorithm">The hash algorithm to use.</param>
	/// <returns>The hash, represented as a <see cref="string"/>.</returns>
	/// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is <see langword="null"/>.</exception>
	public static string GetHash(Stream stream, HashAlgorithmName algorithm)
	{
		ArgumentNullException.ThrowIfNull(stream);

		// 64 bytes fits MD5 (16), SHA1 (20), SHA256/SHA3-256 (32), SHA384/SHA3-384 (48), and SHA512/SHA3-512 (64)
		Span<byte> hashBuffer = stackalloc byte[64];
		var bytesWritten = algorithm.Name switch
		{
			"MD5" => MD5.HashData(stream, hashBuffer),
			"SHA1" => SHA1.HashData(stream, hashBuffer),
			"SHA256" => SHA256.HashData(stream, hashBuffer),
			"SHA384" => SHA384.HashData(stream, hashBuffer),
			"SHA512" => SHA512.HashData(stream, hashBuffer),
			"SHA3-256" => SHA3_256.HashData(stream, hashBuffer),
			"SHA3-384" => SHA3_384.HashData(stream, hashBuffer),
			"SHA3-512" => SHA3_512.HashData(stream, hashBuffer),
			_ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
		};

		return Convert.ToHexStringLower(hashBuffer[..bytesWritten]);
	}
#pragma warning restore CA5351 // Do Not Use Broken Cryptographic Algorithms
#pragma warning restore CA5350 // Do Not Use Weak Cryptographic Algorithms

	/// <summary>Gets the requested type of hash for the byte data provided.</summary>
	/// <param name="data">The byte data.</param>
	/// <param name="algorithm">The hash algorithm to use.</param>
	/// <returns>The hash, represented as a <see cref="string"/>.</returns>
	public static string GetHash(this ReadOnlySpan<char> data, HashAlgorithmName algorithm)
	{
		if (string.IsNullOrEmpty(algorithm.Name))
		{
			throw new ArgumentOutOfRangeException(nameof(algorithm));
		}

		var maxByteCount = Encoding.UTF8.GetMaxByteCount(data.Length);

		byte[]? rentedBuffer = null;
		if (maxByteCount > 512)
		{
			rentedBuffer = ArrayPool<byte>.Shared.Rent(maxByteCount);
		}

		var buffer = maxByteCount <= 512
			? stackalloc byte[512]
			: rentedBuffer;

		try
		{
			var bytesWritten = Encoding.UTF8.GetBytes(data, buffer);
			return GetHash(buffer[..bytesWritten], algorithm);
		}
		finally
		{
			if (rentedBuffer is not null)
			{
				ArrayPool<byte>.Shared.Return(rentedBuffer);
			}
		}
	}

	/// <summary>Convenience method so that CurrentCulture and Invariant are all in the same class for both traditional and formattable strings, and are used the same way.</summary>
	/// <param name="formattable">A formattable string.</param>
	/// <returns>The formatted text.</returns>
	/// <exception cref="ArgumentNullException">Thrown when <paramref name="formattable"/> is null.</exception>
	// Copy of the same-named method from the FormattableString code so that all culture methods are in the same library.
	public static string Invariant(FormattableString formattable)
	{
		ArgumentNullException.ThrowIfNull(formattable);
		return formattable.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>Compares nullable types based only on the nullability of the values provided.</summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <param name="x">The value to compare.</param>
	/// <param name="y">The value to compare to.</param>
	/// <returns>A standard <see cref="IComparable.CompareTo(object?)"/> value based only on the nullability of the values provided.</returns>
	public static int? NullComparer<T>(T? x, T? y) => (x, y) switch
	{
		(not null, not null) => null,
		(not null, null) => 1,
		(null, not null) => -1,
		_ => 0
	};

	/// <summary>Creates an empty read-only dictionary of the specified type.</summary>
	/// <typeparam name="TKey">The key type.</typeparam>
	/// <typeparam name="TValue">The value type.</typeparam>
	/// <returns>An empty read-only dictionary.</returns>
	public static IReadOnlyDictionary<TKey, TValue> ReadOnlyDictionary<TKey, TValue>()
		where TKey : notnull => new ReadOnlyDictionary<TKey, TValue>(new Dictionary<TKey, TValue>());

	/// <summary>Replaces invalid characters in a file name with underscores.</summary>
	/// <param name="filename">The file name to sanitize.</param>
	/// <returns>The sanitized file name.</returns>
	public static string SanitizeFilename(string filename)
	{
		ArgumentNullException.ThrowIfNull(filename);
		var invalidChars = Path.GetInvalidFileNameChars();
		var split = filename.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries);
		return string.Join('_', split).TrimEnd(TextArrays.Period);
	}

	/// <summary>Generic method that throws if a value is null. Intended for properties and method results rather than arguments.</summary>
	/// <param name="value">The value to check.</param>
	/// <param name="names">The path to the value.</param>
	/// <exception cref="InvalidOperationException">Thrown if the value is null.</exception>
	public static void ThrowIfNull([NotNull] object? value, params string[] names)
	{
		if (value is null)
		{
			var msg = (names is null || names.Length == 0)
				? Resources.UnknownNullMessage
				: CurrentCulture(Resources.NullMessage, string.Join('.', names) + " is null.");
			throw new InvalidOperationException(msg);
		}
	}

	#endregion
}