using System;
using System.Text;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>The console around <see cref="BalanceCommand"/>, which is all the rest.</summary>
public static class Program
{
	public static int Main(string[] arguments)
	{
		// The report has a dash and a plus-minus sign that a Windows console would not write.
		Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		return BalanceCommand.Run(arguments, Console.Out, Console.Error);
	}
}
