using System;
using System.Collections.Generic;
using System.Text;

namespace myoffice
{
    public abstract class CustomArguments
    {
        public string FilePath { get; set ; }
        public string ProgramPath { get; set; }

        public CustomArguments()
        {
            
        }
    }
}
