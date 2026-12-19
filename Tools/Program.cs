using myoffice;

Console.WriteLine("Hello, World!");



var parseArguments = new ParseArguments();
var customArguments = parseArguments.GetCustomArguments(args);

args.Select(arg => arg.Substring("myoffice://file=".Length)).ToList().ForEach(arg => Console.WriteLine(arg));

System.Diagnostics.Process.Start(customArguments.ProgramPath, customArguments.FilePath);


Console.ReadKey();
