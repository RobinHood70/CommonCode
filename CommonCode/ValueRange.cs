namespace RobinHood70.CommonCode;

using System;

/// <summary>Represents a range of values.</summary>
/// <typeparam name="T">The data type of the range.</typeparam>
/// <remarks>This type is primarily intended for integer values, though floating-point and <see cref="DateTime"/> values should work too, for the most part. Special values such as <see cref="double.NaN"/> are up to the caller to deal with and may produce unintended results if used here.</remarks>
public sealed class ValueRange<T> : IEquatable<ValueRange<T>>
	where T : struct, IComparable<T>
{
	#region Constructors

	/// <summary>Initializes a new instance of the <see cref="ValueRange{T}"/> class with no minimum or maximum.</summary>
	public ValueRange()
	{
	}

	/// <summary>Initializes a new instance of the <see cref="ValueRange{T}"/> class.</summary>
	/// <param name="min">The minimum value in the range.</param>
	/// <param name="max">The maximum value in the range.</param>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="min"/> is greater than <paramref name="max"/>.</exception>
	public ValueRange(T? min, T? max)
	{
		if (min is T minValue && max is T maxValue && minValue.CompareTo(maxValue) > 0)
		{
			throw new ArgumentOutOfRangeException(nameof(min), min, "The minimum value cannot be greater than the maximum value.");
		}

		this.Max = max;
		this.Min = min;
	}
	#endregion

	#region Public Properties

	/// <summary>Gets or sets the maximum value in the range. <see langword="null"/> signifies that there is no maximum.</summary>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <see langword="value"/> is less than <see cref="Min"/>.</exception>
	public T? Max
	{
		get;
		set
		{
			if (value is T max && this.Min is T min && max.CompareTo(min) < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, "The maximum value cannot be less than the minimum value.");
			}

			field = value;
		}
	}

	/// <summary>Gets or sets the minimum value in the range. <see langword="null"/> signifies that there is no minimum.</summary>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <see langword="value"/> is greater than <see cref="Max"/>.</exception>
	public T? Min
	{
		get;
		set
		{
			if (value is T min && this.Max is T max && min.CompareTo(max) > 0)
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, "The minimum value cannot be greater than the maximum value.");
			}

			field = value;
		}
	}
	#endregion

	#region Public Operators

	/// <summary>Checks if two value ranges are the same.</summary>
	/// <param name="left">The first value range to check.</param>
	/// <param name="right">The second value range to check.</param>
	/// <returns><see langword="true"/> if the value ranges are the same; otherwise, <see langword="false"/>.</returns>
	public static bool operator ==(ValueRange<T>? left, ValueRange<T>? right) => left?.Equals(right) ?? (right is null);

	/// <summary>Checks if two value ranges are different.</summary>
	/// <param name="left">The first value range to check.</param>
	/// <param name="right">The second value range to check.</param>
	/// <returns><see langword="true"/> if the value ranges are different; otherwise, <see langword="false"/>.</returns>
	public static bool operator !=(ValueRange<T>? left, ValueRange<T>? right) => !(left == right);
	#endregion

	#region Public Methods

	/// <summary>Checks whether a value falls within the range.</summary>
	/// <param name="value">The value to check.</param>
	/// <returns><see langword="true"/> if the value is within the range; otherwise, <see langword="false"/>.</returns>
	public bool Contains(T value) =>
		(this.Min is not T min || value.CompareTo(min) >= 0) &&
		(this.Max is not T max || value.CompareTo(max) <= 0);

	/// <inheritdoc/>
	public bool Equals(ValueRange<T>? other) =>
		other is not null &&
		Nullable.Equals(this.Max, other.Max) &&
		Nullable.Equals(this.Min, other.Min);

	/// <summary>Expands the minimum or maximum value of the range to include a new value.</summary>
	/// <param name="value">The value to include in the range.</param>
	public void ExpandToInclude(T value)
	{
		if (this.Min is T min && value.CompareTo(min) < 0)
		{
			this.Min = value;
		}

		if (this.Max is T max && value.CompareTo(max) > 0)
		{
			this.Max = value;
		}
	}

	/// <summary>Checks whether this range shares at least one value with another range.</summary>
	/// <param name="other">The other value range to check.</param>
	/// <returns><see langword="true"/> if the ranges overlap; otherwise, <see langword="false"/>.</returns>
	public bool Overlaps(ValueRange<T>? other) =>
		other is not null &&
		(this.Min is not T min || other.Max is not T otherMax || min.CompareTo(otherMax) <= 0) &&
		(other.Min is not T otherMin || this.Max is not T max || otherMin.CompareTo(max) <= 0);
	#endregion

	#region Public Override Methods

	/// <inheritdoc/>
	public override bool Equals(object? obj) => obj is ValueRange<T> range && this.Equals(range);

	/// <inheritdoc/>
	public override int GetHashCode() => HashCode.Combine(this.Max, this.Min);

	/// <inheritdoc/>
	public override string ToString() => (this.Min, this.Max) switch
	{
		(null, null) => "Unknown",
		(null, T max) => $"<= {max}",
		(T min, null) => $">= {min}",
		(T min, T max) => min.CompareTo(max) == 0
			? $"{min}"
			: $"{min}-{max}"
	};
	#endregion
}