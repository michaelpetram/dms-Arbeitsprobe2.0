using System;
using System.Collections.Generic;
using System.Text;

namespace myoffice
{
    public class ParseArguments
    {

        public ParseArguments()
        {
        }

        public CustomArguments GetCustomArguments(string[] args)
        {

            var customArguments = GetArgumentType(args[0]);

            var s = args.Select(arg => arg.Replace("myoffice://open/?file=", ""));
                
            foreach (var item in s)
            {
                var filePath = "";
                filePath = item.Replace("%5C", "\\");
                Console.WriteLine(filePath);
                customArguments.FilePath = filePath;
            }
                
            //args.AsQueryable().Where(arg => arg.StartsWith("file")).
            //    Select(arg => arg.Substring("file=".Length)).
            //    ToList().
            //    ForEach(arg => customArguments.FilePath = arg);
            return customArguments;
        }

        private CustomArguments GetArgumentType(string arg)
        {
            switch (arg.Split('.').Last().Replace("/", ""))
            {
                case "odt":
                    Console.WriteLine("Opening ODT file");
                    return new Writer();
                case "docx":
                    Console.WriteLine("Opening DOCX file");
                    return new Writer();
                case "doc":
                    Console.WriteLine("Opening DOC file");
                    return new Writer();
                case "ods":
                    Console.WriteLine("Opening ODS file");
                    return new Calc();

                default:
                    Console.WriteLine("Unknown file type");
                    throw new ArgumentException($"Unknown argument type: {arg}");
            }

           
        }
    }
      
}
