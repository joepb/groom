using System;
using Groom.Cli;

using var input = Console.OpenStandardInput();
using var output = Console.OpenStandardOutput();
return CliApp.Run(args, new CliContext(input, output, Console.Error, Environment.CurrentDirectory));
