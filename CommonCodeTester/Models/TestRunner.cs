namespace RobinHood70.CommonCodeTester.Models;

using System.Diagnostics;
using RobinHood70.CommonCode;
using RobinHood70.CommonCodeTester.Views;

public static class TestRunner
{
	public static void OpenFourCC() => new FourCCWindow().ShowDialog();

	public static void RunTests()
	{
		const int numberOfRuns = 1000000;
		var lotsOfSplits = new string('@', 1000);
		var sw = new Stopwatch();
		sw.Start();
		var at = default(SpanArrays).At;
		for (var i = 0; i < numberOfRuns; i++)
		{
			_ = lotsOfSplits.Split(at);
		}

		sw.Stop();
		Debug.WriteLine($"Splitting string with default(SpanArrays).At took {sw.ElapsedMilliseconds} ms");

		sw.Restart();
		var at2 = TextArrays.At;
		for (var i = 0; i < numberOfRuns; i++)
		{
			_ = lotsOfSplits.Split(at2);
		}

		sw.Stop();
		Debug.WriteLine($"Splitting string with TextArrays.At took {sw.ElapsedMilliseconds} ms");
	}
}