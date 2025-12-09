using System;
using System.Collections.Generic;

namespace VWare.Calculator.Service.Infrastructure
{
 // Minimal shim to provide Aliases dictionary for the crawler without creating a project reference cycle.
 // Populate with aliases if you want more mapping; an empty dictionary compiles and is safe.
 public static class ColorAliasDictionary
 {
 public static readonly Dictionary<string, List<string>> Aliases = new(StringComparer.OrdinalIgnoreCase);
 }
}
